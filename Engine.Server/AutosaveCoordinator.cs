// <copyright file="AutosaveCoordinator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Core.Domain;
using Engine.Core.Save;

/// <summary>
/// Background autosave queue that captures immutable GameState references immediately,
/// coalesces multiple dirty triggers into the latest snapshot, and flushes on explicit/shutdown calls.
/// </summary>
public sealed class AutosaveCoordinator : IAsyncDisposable
{
    private readonly ISaveManager saveManager;
    private readonly object gate = new();
    private readonly SemaphoreSlim writeGate = new(1, 1);
    private readonly CancellationTokenSource loopCts = new();
    private readonly TimeSpan? interval;
    private (GameState State, SaveMetadata Metadata)? pending;
    private Task? loopTask;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="AutosaveCoordinator"/> class.
    /// </summary>
    /// <param name="saveManager">Save manager used to persist queued snapshots.</param>
    /// <param name="interval">Optional periodic interval for automatic dirty flushes.</param>
    public AutosaveCoordinator(ISaveManager saveManager, TimeSpan? interval = null)
    {
        this.saveManager = saveManager ?? throw new ArgumentNullException(nameof(saveManager));
        if (interval is not null && interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), "Autosave interval must be positive.");
        }

        this.interval = interval;
        if (interval is not null)
        {
            this.Start();
        }
    }

    /// <summary>Gets number of dirty notifications coalesced into an existing pending snapshot.</summary>
    public int CoalescedCount { get; private set; }

    /// <summary>Gets number of completed save operations.</summary>
    public int SaveCount { get; private set; }

    /// <summary>Gets last save result, if any.</summary>
    public SaveOperationResult? LastResult { get; private set; }

    /// <summary>Gets whether a dirty snapshot is pending.</summary>
    public bool HasPending
    {
        get
        {
            lock (this.gate)
            {
                return this.pending is not null;
            }
        }
    }

    /// <summary>Starts the periodic background flush loop when an interval is configured.</summary>
    public void Start()
    {
        if (this.interval is null)
        {
            return;
        }

        lock (this.gate)
        {
            if (this.loopTask is not null || this.disposed)
            {
                return;
            }

            this.loopTask = this.RunLoopAsync(this.interval.Value, this.loopCts.Token);
        }
    }

    /// <summary>
    /// Captures a dirty GameState reference for autosave, coalescing with any already-pending snapshot.
    /// </summary>
    /// <param name="state">Immutable game state snapshot.</param>
    /// <param name="metadata">Save metadata.</param>
    public void NotifyDirty(GameState state, SaveMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(metadata);
        lock (this.gate)
        {
            if (this.pending is not null)
            {
                this.CoalescedCount++;
            }

            this.pending = (state, metadata);
        }
    }

    /// <summary>Clears any pending snapshot without saving (for example before loading another slot).</summary>
    public void ClearPending()
    {
        lock (this.gate)
        {
            this.pending = null;
        }
    }

    /// <summary>
    /// Saves the latest pending snapshot, waiting for any in-flight save to finish.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True when a pending snapshot was saved; false when nothing was pending.</returns>
    public async Task<bool> FlushAsync(CancellationToken cancellationToken = default)
    {
        var result = await this.FlushCoreAsync(cancellationToken);
        return result.Saved;
    }

    /// <summary>
    /// Flushes the latest pending snapshot and returns a structured save result.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save result; success with no metadata when nothing was pending.</returns>
    public async Task<SaveOperationResult> FlushWithResultAsync(CancellationToken cancellationToken = default)
    {
        var result = await this.FlushCoreAsync(cancellationToken);
        if (result.Saved && result.Result is not null)
        {
            return result.Result;
        }

        return this.LastResult ?? new SaveOperationResult(true, Code: SaveErrorCode.None);
    }

    /// <summary>
    /// Queues a snapshot and immediately flushes it in order with other saves.
    /// </summary>
    /// <param name="state">Game state snapshot.</param>
    /// <param name="metadata">Save metadata.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save operation result.</returns>
    public async Task<SaveOperationResult> TriggerAsync(GameState state, SaveMetadata metadata, CancellationToken cancellationToken = default)
    {
        this.NotifyDirty(state, metadata);
        var result = await this.FlushCoreAsync(cancellationToken);
        return result.Result ?? new SaveOperationResult(false, metadata, SaveErrorCode.Io, "Save did not complete.");
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;
        this.loopCts.Cancel();
        if (this.loopTask is not null)
        {
            try
            {
                await this.loopTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        await this.FlushCoreAsync(CancellationToken.None);
        this.loopCts.Dispose();
        this.writeGate.Dispose();
    }

    private async Task<(bool Saved, SaveOperationResult? Result)> FlushCoreAsync(CancellationToken cancellationToken)
    {
        await this.writeGate.WaitAsync(cancellationToken);
        try
        {
            (GameState State, SaveMetadata Metadata)? request;
            lock (this.gate)
            {
                request = this.pending;
                this.pending = null;
            }

            if (request is null)
            {
                return (false, null);
            }

            var result = await this.saveManager.SaveSlotAsync(request.Value.State, request.Value.Metadata, cancellationToken);
            this.LastResult = result;
            if (result.Success)
            {
                this.SaveCount++;
            }

            return (true, result);
        }
        finally
        {
            this.writeGate.Release();
        }
    }

    private async Task RunLoopAsync(TimeSpan tickInterval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(tickInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await this.FlushCoreAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}

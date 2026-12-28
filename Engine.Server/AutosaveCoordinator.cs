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
    private PendingSave? pending;
    private Task? loopTask;
    private Task? immediateFlushTask;
    private bool immediateFlushRequested;
    private bool disposed;

    /// <summary>Gets or sets an optional pre-save hook that prepares autosave state before persistence (for example vault link sync).</summary>
    internal Func<GameState, SaveMetadata, CancellationToken, Task<PreparedSave>>? PrepareAutoSaveAsync { get; set; }

    /// <summary>Raised when an automatic save attempt starts.</summary>
    public event Action<SaveMetadata>? AutosaveStarted;

    /// <summary>Raised when an automatic save attempt finishes (success or failure).</summary>
    public event Action<SaveOperationResult, SaveMetadata>? AutosaveFinished;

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

            this.pending = new PendingSave(state, metadata, AutoSave: true);
        }
    }

    /// <summary>
    /// Queues an automatic save snapshot and starts an immediate coalesced background flush.
    /// </summary>
    /// <param name="state">Immutable game state snapshot.</param>
    /// <param name="metadata">Save metadata.</param>
    public void QueueAutosave(GameState state, SaveMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(metadata);
        lock (this.gate)
        {
            if (this.disposed)
            {
                return;
            }

            if (this.pending is not null)
            {
                this.CoalescedCount++;
            }

            this.pending = new PendingSave(state, metadata, AutoSave: true);
            this.immediateFlushRequested = true;
            if (this.immediateFlushTask is null)
            {
                this.immediateFlushTask = Task.Run(this.RunImmediateFlushLoopAsync);
            }
        }
    }

    /// <summary>
    /// Ensures a dirty snapshot is pending for periodic autosave without replacing a newer pending snapshot.
    /// </summary>
    /// <param name="state">Immutable game state snapshot.</param>
    /// <param name="metadata">Save metadata.</param>
    public void EnsureDirty(GameState state, SaveMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(metadata);
        lock (this.gate)
        {
            if (!this.disposed && this.pending is null)
            {
                this.pending = new PendingSave(state, metadata, AutoSave: true);
            }
        }
    }

    /// <summary>Updates the display name on a pending snapshot for the specified active save slot.</summary>
    /// <param name="saveId">Active save slot id.</param>
    /// <param name="displayName">New display name.</param>
    internal void UpdatePendingDisplayName(string saveId, string displayName)
    {
        lock (this.gate)
        {
            if (this.pending is { } current &&
                string.Equals(current.Metadata.SaveId, saveId, StringComparison.OrdinalIgnoreCase))
            {
                this.pending = current with { Metadata = current.Metadata with { DisplayName = displayName } };
            }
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
    /// <param name="autoSave">Whether this save is an automatic save (emits autosave events and retries on failure).</param>
    /// <returns>Save operation result.</returns>
    public async Task<SaveOperationResult> TriggerAsync(
        GameState state,
        SaveMetadata metadata,
        CancellationToken cancellationToken = default,
        bool autoSave = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(metadata);
        lock (this.gate)
        {
            if (this.pending is not null)
            {
                this.CoalescedCount++;
            }

            this.pending = new PendingSave(state, metadata, autoSave);
        }

        var result = await this.FlushCoreAsync(cancellationToken);
        return result.Result ?? new SaveOperationResult(false, metadata, SaveErrorCode.Io, "Save did not complete.");
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
        => this.DisposeCoreAsync(flushPending: true);

    internal ValueTask DiscardPendingAndDisposeAsync()
        => this.DisposeCoreAsync(flushPending: false);

    private async ValueTask DisposeCoreAsync(bool flushPending)
    {
        if (this.disposed)
        {
            return;
        }

        lock (this.gate)
        {
            this.disposed = true;
            if (!flushPending)
            {
                this.pending = null;
                this.immediateFlushRequested = false;
            }
        }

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

        Task? immediateTask;
        lock (this.gate)
        {
            immediateTask = this.immediateFlushTask;
        }

        if (immediateTask is not null)
        {
            try
            {
                await immediateTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        if (flushPending)
        {
            await this.FlushCoreAsync(CancellationToken.None);
        }

        this.loopCts.Dispose();
        this.writeGate.Dispose();
    }

    private async Task<(bool Saved, SaveOperationResult? Result)> FlushCoreAsync(CancellationToken cancellationToken)
    {
        await this.writeGate.WaitAsync(cancellationToken);
        try
        {
            PendingSave? request;
            lock (this.gate)
            {
                request = this.pending;
                this.pending = null;
            }

            if (request is null)
            {
                return (false, null);
            }

            var pendingSave = request.Value;
            var saveState = pendingSave.State;
            var saveMetadata = pendingSave.Metadata with { LastSaveWasAutosave = pendingSave.AutoSave };
            if (pendingSave.AutoSave && this.PrepareAutoSaveAsync is not null)
            {
                try
                {
                    var prepared = await this.PrepareAutoSaveAsync(saveState, saveMetadata, cancellationToken);
                    saveState = prepared.State;
                    saveMetadata = prepared.Metadata with { LastSaveWasAutosave = pendingSave.AutoSave };
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    lock (this.gate)
                    {
                        if (this.pending is null)
                        {
                            this.pending = pendingSave;
                        }
                    }

                    throw;
                }
                catch (Exception)
                {
                    // Preserve campaign authority: pre-save preparation failure must not block saving the snapshot.
                }
            }

            if (pendingSave.AutoSave)
            {
                this.RaiseAutosaveStarted(saveMetadata);
            }

            SaveOperationResult result;
            try
            {
                result = await this.saveManager.SaveSlotAsync(saveState, saveMetadata, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                if (pendingSave.AutoSave)
                {
                    lock (this.gate)
                    {
                        if (this.pending is null)
                        {
                            this.pending = pendingSave;
                        }
                    }
                }

                throw;
            }
            catch (Exception ex)
            {
                result = new SaveOperationResult(false, saveMetadata, SaveErrorCode.Io, ex.Message);
            }

            if (!result.Success && pendingSave.AutoSave)
            {
                lock (this.gate)
                {
                    if (this.pending is null)
                    {
                        this.pending = pendingSave;
                    }
                }
            }

            this.LastResult = result;
            if (result.Success)
            {
                this.SaveCount++;
            }

            if (pendingSave.AutoSave)
            {
                this.RaiseAutosaveFinished(result, saveMetadata);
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

    private async Task RunImmediateFlushLoopAsync()
    {
        try
        {
            while (true)
            {
                lock (this.gate)
                {
                    if (!this.immediateFlushRequested)
                    {
                        this.immediateFlushTask = null;
                        return;
                    }

                    this.immediateFlushRequested = false;
                }

                await this.FlushCoreAsync(CancellationToken.None);
            }
        }
        catch (Exception)
        {
            lock (this.gate)
            {
                this.immediateFlushTask = null;
            }
        }
    }

    private void RaiseAutosaveStarted(SaveMetadata metadata)
    {
        try
        {
            this.AutosaveStarted?.Invoke(metadata);
        }
        catch (Exception)
        {
        }
    }

    private void RaiseAutosaveFinished(SaveOperationResult result, SaveMetadata metadata)
    {
        try
        {
            this.AutosaveFinished?.Invoke(result, metadata);
        }
        catch (Exception)
        {
        }
    }

    private readonly record struct PendingSave(GameState State, SaveMetadata Metadata, bool AutoSave);
}

/// <summary>State and metadata produced by the pre-save autosave hook.</summary>
/// <param name="State">Prepared immutable state to persist.</param>
/// <param name="Metadata">Prepared metadata to persist.</param>
internal readonly record struct PreparedSave(GameState State, SaveMetadata Metadata);

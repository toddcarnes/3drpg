// <copyright file="GameSession.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Core.Abstractions;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Engine.Protocol;

/// <summary>
/// Authoritative in-memory game session runtime coordinating immutable GameState updates,
/// manual saves, save restoration, and coalesced autosave triggers.
/// </summary>
public sealed class GameSession : IAsyncDisposable
{
    private readonly ISaveManager saveManager;
    private readonly string contentFingerprint;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameSession"/> class.
    /// </summary>
    /// <param name="sessionId">Runtime session id.</param>
    /// <param name="initialState">Initial authoritative game state.</param>
    /// <param name="saveManager">Save manager.</param>
    /// <param name="saveId">Active save slot id.</param>
    /// <param name="displayName">Display name for saves.</param>
    /// <param name="autosaveInterval">Optional periodic autosave interval.</param>
    /// <param name="contentFingerprint">Optional content fingerprint metadata.</param>
    public GameSession(
        Guid sessionId,
        GameState initialState,
        ISaveManager saveManager,
        string saveId,
        string displayName,
        TimeSpan? autosaveInterval = null,
        string contentFingerprint = "")
    {
        ArgumentNullException.ThrowIfNull(initialState);
        ArgumentNullException.ThrowIfNull(saveManager);
        ArgumentException.ThrowIfNullOrWhiteSpace(saveId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        this.SessionId = sessionId;
        this.State = initialState;
        this.saveManager = saveManager;
        this.SaveId = saveId;
        this.DisplayName = displayName;
        this.contentFingerprint = contentFingerprint ?? string.Empty;
        this.Autosave = new AutosaveCoordinator(saveManager, autosaveInterval);
        this.Autosave.AutosaveStarted += metadata =>
            this.AutoSaveStarted?.Invoke(new AutoSaveStartedEvent { SaveId = metadata.SaveId });
        this.Autosave.AutosaveFinished += (result, metadata) =>
        {
            if (result.Success)
            {
                this.AutoSaveCompleted?.Invoke(new AutoSaveCompletedEvent
                {
                    SaveId = result.Metadata?.SaveId ?? metadata.SaveId,
                    UpdatedAtTicks = (result.Metadata?.UpdatedAt ?? metadata.UpdatedAt).Ticks,
                });
            }
            else
            {
                this.AutoSaveFailed?.Invoke(new SaveFailedEvent
                {
                    Code = result.Code.ToString().ToLowerInvariant(),
                    Message = result.Error ?? "Autosave failed.",
                });
            }
        };
    }

    /// <summary>Gets runtime session id.</summary>
    public Guid SessionId { get; }

    /// <summary>Gets current authoritative game state.</summary>
    public GameState State { get; private set; }

    /// <summary>Gets or sets active save slot id.</summary>
    public string SaveId { get; set; }

    /// <summary>Gets or sets save display name.</summary>
    public string DisplayName { get; set; }

    /// <summary>Gets autosave coordinator.</summary>
    public AutosaveCoordinator Autosave { get; }

    /// <summary>Gets or sets the immutable composed GameContent for this session.</summary>
    public GameContent? EffectiveContent { get; set; }

    /// <summary>Gets or sets bound campaign pack id.</summary>
    public string? CampaignId { get; set; }

    /// <summary>Gets or sets bound campaign version.</summary>
    public string? CampaignVersion { get; set; }

    /// <summary>Gets or sets bound campaign content hash.</summary>
    public string? CampaignHash { get; set; }

    /// <summary>Gets or sets active ordered mod pack ids.</summary>
    public IReadOnlyList<string> ModPackIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets optional worldgen theme id.</summary>
    public string? WorldgenThemeId { get; set; }

    /// <summary>Gets or sets optional procedural world seed.</summary>
    public ulong? WorldSeed { get; set; }

    /// <summary>Gets or sets optional worldgen preset id.</summary>
    public string? WorldgenPresetId { get; set; }

    /// <summary>Gets or sets optional player-facing world name for procedural worlds.</summary>
    public string? WorldName { get; set; }

    /// <summary>Gets or sets host player id for this session.</summary>
    public Guid? HostPlayerId { get; set; }

    /// <summary>Gets or sets whether host-awarded milestone leveling is enabled for this session.</summary>
    public bool MilestoneLeveling { get; set; }

    /// <summary>Gets or sets whether multiclassing is enabled for this session.</summary>
    public bool MulticlassingEnabled { get; set; }

    /// <summary>Gets or sets whether the encumbrance variant is enabled for this session.</summary>
    public bool EncumbranceVariant { get; set; }

    /// <summary>Gets or sets whether coins are weightless for this session.</summary>
    public bool WeightlessCoins { get; set; }

    /// <summary>
    /// Gets or sets an optional decorator applied to every persisted state snapshot.
    /// Used by the server to attach the current mutable world-runtime snapshot before saving/autosaving.
    /// </summary>
    public Func<GameState, GameState>? StateSnapshotDecorator { get; set; }

    /// <summary>Raised whenever the authoritative state is replaced or loaded.</summary>
    public event Action<GameState>? StateChanged;

    /// <summary>Raised when an autosave attempt starts.</summary>
    public event Action<AutoSaveStartedEvent>? AutoSaveStarted;

    /// <summary>Raised when an autosave attempt completes successfully.</summary>
    public event Action<AutoSaveCompletedEvent>? AutoSaveCompleted;

    /// <summary>Raised when an autosave attempt fails.</summary>
    public event Action<SaveFailedEvent>? AutoSaveFailed;

    /// <summary>Updates the active slot display name in memory and on any pending autosave snapshot.</summary>
    /// <param name="displayName">New display name for the active slot.</param>
    internal void SetActiveDisplayName(string displayName)
    {
        this.DisplayName = displayName;
        this.Autosave.UpdatePendingDisplayName(this.SaveId, displayName);
    }

    /// <summary>
    /// Replaces authoritative state and optionally queues a coalesced dirty autosave snapshot.
    /// </summary>
    /// <param name="state">New immutable state.</param>
    /// <param name="markDirty">Whether to notify autosave.</param>
    public void SetState(GameState state, bool markDirty = true)
    {
        ArgumentNullException.ThrowIfNull(state);
        this.ThrowIfDisposed();
        var previous = this.State;
        var decorated = this.ApplySnapshotDecorator(state);
        var defeated = IsPartyDefeatedState(decorated);
        var combatStarted = markDirty &&
                            previous.ActiveCombat is null &&
                            decorated.ActiveCombat is not null &&
                            !IsPartyDefeatedState(previous);
        this.State = decorated;
        if (combatStarted)
        {
            // Capture a pre-combat checkpoint so defeat never destroys the retry point.
            var metadata = this.BuildMetadata(previous, this.SaveId, this.DisplayName);
            _ = this.Autosave.TriggerAsync(previous, metadata, CancellationToken.None, autoSave: true).GetAwaiter().GetResult();
        }

        this.StateChanged?.Invoke(decorated);
        if (defeated)
        {
            // Defeated state is never persisted; keep the latest pre-defeat checkpoint intact.
            this.Autosave.ClearPending();
            return;
        }

        if (markDirty)
        {
            this.Autosave.NotifyDirty(decorated, this.BuildMetadata(decorated, this.SaveId, this.DisplayName));
        }
    }

    /// <summary>
    /// Queues the current or supplied state for autosave without forcing an immediate flush.
    /// </summary>
    /// <param name="state">Optional latest state to adopt first.</param>
    public void MarkDirty(GameState? state = null)
    {
        this.ThrowIfDisposed();
        if (state is not null)
        {
            var decorated = this.ApplySnapshotDecorator(state);
            this.State = decorated;
            this.StateChanged?.Invoke(decorated);
        }
        else
        {
            this.State = this.ApplySnapshotDecorator(this.State);
        }

        if (IsPartyDefeatedState(this.State))
        {
            this.Autosave.ClearPending();
            return;
        }

        this.Autosave.NotifyDirty(this.State, this.BuildMetadata(this.State, this.SaveId, this.DisplayName));
    }

    /// <summary>
    /// Queues an immediate background autosave of the current authoritative state.
    /// </summary>
    public void RequestAutosave()
    {
        this.ThrowIfDisposed();
        var state = this.ApplySnapshotDecorator(this.State);
        this.State = state;
        if (IsPartyDefeatedState(state))
        {
            this.Autosave.ClearPending();
            return;
        }

        this.Autosave.QueueAutosave(state, this.BuildMetadata(state, this.SaveId, this.DisplayName));
    }

    /// <summary>
    /// Immediately triggers an autosave and awaits its result.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save operation result.</returns>
    public async Task<SaveOperationResult> TriggerAutosaveAsync(CancellationToken cancellationToken = default)
    {
        this.ThrowIfDisposed();
        var state = this.ApplySnapshotDecorator(this.State);
        this.State = state;
        if (IsPartyDefeatedState(state))
        {
            this.Autosave.ClearPending();
            return new SaveOperationResult(
                false,
                this.BuildMetadata(state, this.SaveId, this.DisplayName),
                SaveErrorCode.Unavailable,
                "Cannot autosave while the party is defeated.");
        }

        var metadata = this.BuildMetadata(state, this.SaveId, this.DisplayName);
        return await this.Autosave.TriggerAsync(state, metadata, cancellationToken, autoSave: true);
    }

    /// <summary>
    /// Saves a snapshot manually (host save/save-as).
    /// </summary>
    /// <param name="saveId">Optional slot id override.</param>
    /// <param name="displayName">Optional display name override.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="tag">Optional tag override; null preserves any existing tag.</param>
    /// <returns>Save operation result.</returns>
    public async Task<SaveOperationResult> SaveAsync(
        string? saveId = null,
        string? displayName = null,
        CancellationToken cancellationToken = default,
        string? tag = null)
    {
        this.ThrowIfDisposed();
        var targetsActiveSlot = string.IsNullOrWhiteSpace(saveId) ||
                                string.Equals(saveId, this.SaveId, StringComparison.OrdinalIgnoreCase);
        var targetSaveId = string.IsNullOrWhiteSpace(saveId) ? this.SaveId : saveId;
        var targetDisplayName = string.IsNullOrWhiteSpace(displayName) ? this.DisplayName : displayName;
        var state = this.ApplySnapshotDecorator(this.State);
        this.State = state;
        var metadata = this.BuildMetadata(state, targetSaveId, targetDisplayName, tag);
        if (IsPartyDefeatedState(state))
        {
            return new SaveOperationResult(
                false,
                metadata,
                SaveErrorCode.Unavailable,
                "Cannot save while the party is defeated. Retry from the last checkpoint instead.");
        }

        var result = await this.Autosave.TriggerAsync(state, metadata, cancellationToken, autoSave: false);
        if (result.Success && targetsActiveSlot)
        {
            this.SaveId = targetSaveId;
            this.DisplayName = targetDisplayName;
        }
        else
        {
            // Keep the current state pending for autosave to the active slot even when a manual save fails,
            // without overwriting a newer dirty snapshot that arrived while the manual save was in flight.
            this.Autosave.EnsureDirty(state, this.BuildMetadata(state, this.SaveId, this.DisplayName));
        }

        return result;
    }

    /// <summary>
    /// Persists the latest queued autosave snapshot immediately (used by explicit triggers and shutdown).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save operation result, or success when nothing was pending.</returns>
    public async Task<SaveOperationResult> FlushAutosaveAsync(CancellationToken cancellationToken = default)
    {
        this.ThrowIfDisposed();
        if (IsPartyDefeatedState(this.State))
        {
            this.Autosave.ClearPending();
            return new SaveOperationResult(true, Code: SaveErrorCode.None);
        }

        return await this.Autosave.FlushWithResultAsync(cancellationToken);
    }

    /// <summary>
    /// Loads a save slot and replaces the session state.
    /// </summary>
    /// <param name="saveId">Save slot id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Load outcome.</returns>
    public async Task<SaveLoadOutcome> LoadAsync(string saveId, CancellationToken cancellationToken = default)
    {
        this.ThrowIfDisposed();
        var outcome = await this.saveManager.LoadAsync(saveId, cancellationToken);
        if (!outcome.Success || outcome.State is null)
        {
            return outcome;
        }

        this.Autosave.ClearPending();
        this.State = outcome.State;
        this.SaveId = saveId;
        if (!string.IsNullOrWhiteSpace(outcome.Metadata?.DisplayName))
        {
            this.DisplayName = outcome.Metadata!.DisplayName;
        }

        this.StateChanged?.Invoke(this.State);
        return outcome;
    }

    /// <summary>
    /// Flushes pending autosaves and shuts down the session runtime.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing shutdown.</returns>
    public async Task ShutdownAsync(CancellationToken cancellationToken = default)
    {
        if (this.disposed)
        {
            return;
        }

        if (!IsPartyDefeatedState(this.State))
        {
            await this.Autosave.FlushWithResultAsync(cancellationToken);
        }
        else
        {
            this.Autosave.ClearPending();
        }

        this.disposed = true;
        await this.Autosave.DisposeAsync();
    }

    internal async Task ShutdownDiscardingPendingAsync()
    {
        if (this.disposed)
        {
            return;
        }

        this.disposed = true;
        this.Autosave.ClearPending();
        await this.Autosave.DiscardPendingAndDisposeAsync();
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await this.ShutdownAsync();
    }

    private static bool IsPartyDefeatedState(GameState state)
        => ExplorationRules.IsPartyDefeated(state);

    private SaveMetadata BuildMetadata(GameState state, string saveId, string displayName, string? tag = null)
    {
        var now = DateTime.UtcNow;
        var partySummary = string.Join(
            ", ",
            state.Party.Active
                .Where(m => state.Characters.ContainsKey(m.CharacterId))
                .Select(m => $"{state.Characters[m.CharacterId].Name} (L{state.Characters[m.CharacterId].Level} {state.Characters[m.CharacterId].ClassId})"));
        return new SaveMetadata(
            saveId,
            displayName,
            now,
            now,
            state.Clock.ElapsedSeconds,
            state.GameId,
            state.CurrentSceneId,
            partySummary,
            this.contentFingerprint,
            SaveCodec.CurrentSchemaVersion,
            CampaignId: this.CampaignId,
            CampaignVersion: this.CampaignVersion,
            CampaignHash: this.CampaignHash,
            ModPackIds: this.ModPackIds,
            WorldgenThemeId: this.WorldgenThemeId,
            WorldSeed: this.WorldSeed,
            WorldgenPresetId: this.WorldgenPresetId,
            HostPlayerId: this.HostPlayerId,
            WorldName: this.WorldName,
            Tag: tag,
            MilestoneLeveling: this.MilestoneLeveling,
            LinkedVaultCharacterIds: CollectLinkedVaultCharacterIds(state));
    }

    private static IReadOnlyList<Guid> CollectLinkedVaultCharacterIds(GameState state)
        => state.Characters.Values
            .Where(character => character.VaultCharacterId is not null)
            .Select(character => character.VaultCharacterId!.Value)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

    private GameState ApplySnapshotDecorator(GameState state)
        => this.StateSnapshotDecorator is null ? state : this.StateSnapshotDecorator(state);

    private void ThrowIfDisposed()
    {
        if (this.disposed)
        {
            throw new ObjectDisposedException(nameof(GameSession));
        }
    }
}

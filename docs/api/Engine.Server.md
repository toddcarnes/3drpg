# Engine.Server API

[Back to Engine API Reference](README.md)

Generated from XML documentation in `Engine.Server.xml`. Do not edit by hand.

## Types

- [`AutosaveCoordinator`](#autosavecoordinator) - public sealed class
- [`CharacterCreationService`](#charactercreationservice) - public sealed class
- [`CharacterCreationUpdate`](#charactercreationupdate) - public sealed record
- [`CharacterVault`](#charactervault) - public sealed class
- [`FriendRequestInfo`](#friendrequestinfo) - public sealed record
- [`GameServerRuntime`](#gameserverruntime) - public sealed class
- [`GameSession`](#gamesession) - public sealed class
- [`ISaveManager`](#isavemanager) - interface
- [`LobbyChatChannel`](#lobbychatchannel) - enum
- [`LobbyChatMessage`](#lobbychatmessage) - public sealed record
- [`LobbyChatResult`](#lobbychatresult) - public sealed record
- [`LobbyExpiryEvent`](#lobbyexpiryevent) - public sealed record
- [`LobbyOperationResult`](#lobbyoperationresult) - public sealed record
- [`LobbyService`](#lobbyservice) - public sealed class
- [`LobbyStartResult`](#lobbystartresult) - public sealed record
- [`LobbySummary`](#lobbysummary) - public sealed record
- [`MerchantBuybackRuntimeEntry`](#merchantbuybackruntimeentry) - public sealed class
- [`MerchantRuntimeState`](#merchantruntimestate) - public sealed class
- [`PackImportResult`](#packimportresult) - public sealed record
- [`PackRegistry`](#packregistry) - public sealed class
- [`PackUninstallResult`](#packuninstallresult) - public sealed record
- [`PendingTravelState`](#pendingtravelstate) - public sealed record
- [`PlayerPresence`](#playerpresence) - enum
- [`PlayerProfile`](#playerprofile) - public sealed record
- [`PresenceEntry`](#presenceentry) - public sealed record
- [`QuestRuntimeEntry`](#questruntimeentry) - public sealed class
- [`SaveErrorCode`](#saveerrorcode) - enum
- [`SaveGenerationMetadata`](#savegenerationmetadata) - public sealed record
- [`SaveJournalEntry`](#savejournalentry) - public sealed record
- [`SaveLoadOutcome`](#saveloadoutcome) - public sealed record
- [`SaveManager`](#savemanager) - public sealed class
- [`SaveOperationResult`](#saveoperationresult) - public sealed record
- [`ServerOptions`](#serveroptions) - public sealed class
- [`ServerStoragePaths`](#serverstoragepaths) - public sealed class
- [`SessionWorldRuntime`](#sessionworldruntime) - public sealed class
- [`SocialOperationResult`](#socialoperationresult) - public sealed record
- [`SocialService`](#socialservice) - public sealed class
- [`StoragePathSettings`](#storagepathsettings) - public sealed class
- [`TcpGameServer`](#tcpgameserver) - public sealed class
- [`VaultCharacterProvenance`](#vaultcharacterprovenance) - public sealed record
- [`VaultCharacterSummary`](#vaultcharactersummary) - public sealed record
- [`VaultErrorCode`](#vaulterrorcode) - enum
- [`VaultOperationResult`](#vaultoperationresult) - public sealed record

## `AutosaveCoordinator`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`
- **Implements:** `IAsyncDisposable`

Background autosave queue that captures immutable GameState references immediately, coalesces multiple dirty triggers into the latest snapshot, and flushes on explicit/shutdown calls.

### Constructors

#### `public AutosaveCoordinator(ISaveManager saveManager, TimeSpan? interval)`

Initializes a new instance of the `AutosaveCoordinator` class.

**Parameters:**

- `saveManager` (`ISaveManager`): Save manager used to persist queued snapshots.
- `interval` (`TimeSpan?`): Optional periodic interval for automatic dirty flushes.

### Properties

#### `public int CoalescedCount { get; }`

Gets number of dirty notifications coalesced into an existing pending snapshot.

#### `public bool HasPending { get; }`

Gets whether a dirty snapshot is pending.

#### `public SaveOperationResult? LastResult { get; }`

Gets last save result, if any.

#### `public int SaveCount { get; }`

Gets number of completed save operations.

### Methods

#### `public void EnsureDirty(GameState state, SaveMetadata metadata)`

Ensures a dirty snapshot is pending for periodic autosave without replacing a newer pending snapshot.

**Parameters:**

- `state` (`GameState`): Immutable game state snapshot.
- `metadata` (`SaveMetadata`): Save metadata.

#### `public Task<bool> FlushAsync(CancellationToken cancellationToken)`

Saves the latest pending snapshot, waiting for any in-flight save to finish.

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when a pending snapshot was saved; false when nothing was pending.

#### `public Task<SaveOperationResult> FlushWithResultAsync(CancellationToken cancellationToken)`

Flushes the latest pending snapshot and returns a structured save result.

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save result; success with no metadata when nothing was pending.

#### `public void NotifyDirty(GameState state, SaveMetadata metadata)`

Captures a dirty GameState reference for autosave, coalescing with any already-pending snapshot.

**Parameters:**

- `state` (`GameState`): Immutable game state snapshot.
- `metadata` (`SaveMetadata`): Save metadata.

#### `public void QueueAutosave(GameState state, SaveMetadata metadata)`

Queues an automatic save snapshot and starts an immediate coalesced background flush.

**Parameters:**

- `state` (`GameState`): Immutable game state snapshot.
- `metadata` (`SaveMetadata`): Save metadata.

#### `public Task<SaveOperationResult> TriggerAsync(GameState state, SaveMetadata metadata, CancellationToken cancellationToken, bool autoSave)`

Queues a snapshot and immediately flushes it in order with other saves.

**Parameters:**

- `state` (`GameState`): Game state snapshot.
- `metadata` (`SaveMetadata`): Save metadata.
- `cancellationToken` (`CancellationToken`): Cancellation token.
- `autoSave` (`bool`): Whether this save is an automatic save (emits autosave events and retries on failure).

**Returns:** Save operation result.

### Events

#### `public event Action<SaveOperationResult, SaveMetadata> AutosaveFinished`

Raised when an automatic save attempt finishes (success or failure).

#### `public event Action<SaveMetadata> AutosaveStarted`

Raised when an automatic save attempt starts.

## `CharacterCreationService`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Server-authoritative character creation orchestration: per-player in-memory drafts, validation through Core rules, immediate save on completion, and party placement.

### Constructors

#### `public CharacterCreationService(IContentLoader contentLoader, GameState initialState, ISaveManager? saveManager, bool isSolo, RngState? rng)`

Initializes a new instance of the `CharacterCreationService` class.

**Parameters:**

- `contentLoader` (`IContentLoader`): Content loader (read during each request for dev hot reload).
- `initialState` (`GameState`): Initial authoritative game state for the session.
- `saveManager` (`ISaveManager?`): Optional immediate save manager.
- `isSolo` (`bool`): Whether the session is solo (affects party auto-activation).
- `rng` (`RngState?`): Optional deterministic RNG state; random session seed is generated when null.

### Properties

#### `public int DraftCount { get; }`

Gets number of active in-memory drafts.

#### `public bool IsCombatActive { get; }`

Gets whether creation is blocked because combat is active.

#### `public GameState State { get; }`

Gets current authoritative game state.

### Methods

#### `public Task<CharacterCreationUpdate> CancelAsync(Guid playerId, CancellationToken cancellationToken)`

Cancels and discards a player's draft.

**Parameters:**

- `playerId` (`Guid`): Creating player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Creation update with cancellation flag.

#### `public void Disconnect(Guid playerId)`

Discards a player's draft when they disconnect (partial drafts are never persisted).

**Parameters:**

- `playerId` (`Guid`): Disconnecting player id.

#### `public Task<CharacterCreationUpdate> FinalizeAsync(Guid playerId, CancellationToken cancellationToken)`

Explicitly finalizes a reviewed draft, creating, placing, and saving the character.

**Parameters:**

- `playerId` (`Guid`): Creating player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Creation update with created character/party when successful.

#### `public bool HasDraft(Guid playerId)`

Gets whether a player has an active draft.

**Parameters:**

- `playerId` (`Guid`): Player id.

**Returns:** True when a draft exists.

#### `public Task<PreviewCreationResponse> PreviewAsync(Guid playerId, CreationChoice? candidate, CancellationToken cancellationToken)`

Builds a non-mutating preview for the current draft or a candidate choice.

**Parameters:**

- `playerId` (`Guid`): Creating player id.
- `candidate` (`CreationChoice?`): Optional candidate choice.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Preview response.

#### `public Task<CreationRollScoresResponse> RollAbilityScoresAsync(Guid playerId, CancellationToken cancellationToken)`

Rolls a server-side 4d6-drop-lowest ability score set for preview/reroll without changing the draft.

**Parameters:**

- `playerId` (`Guid`): Creating player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Roll response with rolled scores.

#### `public Task<CharacterCreationUpdate> StartCreationAsync(Guid playerId, CancellationToken cancellationToken)`

Starts or resets a player's character creation draft and returns step 1 options.

**Parameters:**

- `playerId` (`Guid`): Creating player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Creation update with current step.

#### `public Task<CharacterCreationUpdate> SubmitChoiceAsync(Guid playerId, CreationChoice choice, CancellationToken cancellationToken)`

Applies a creation choice or navigation command, auto-completing on the final step when named.

**Parameters:**

- `playerId` (`Guid`): Creating player id.
- `choice` (`CreationChoice`): Choice/command.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Creation update, error, or completed character.

#### `public Task<CreationNameSuggestionsResponse> SuggestNamesAsync(Guid playerId, int count, CancellationToken cancellationToken)`

Generates content-aware character name suggestions for the active draft.

**Parameters:**

- `playerId` (`Guid`): Creating player id.
- `count` (`int`): Suggestion count.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Name suggestion response.

## `CharacterCreationUpdate`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<CharacterCreationUpdate>`

Result of a character creation service request.

### Constructors

#### `public CharacterCreationUpdate(bool Success, bool Cancelled, CreationStepResponse? Step, CreationSelectionConfirmed? Confirmed, CharacterCreatedMessage? Created, CreationErrorResponse? Error, PartyUpdatedMessage? Party, GameState State)`

Result of a character creation service request.

**Parameters:**

- `Success` (`bool`): Whether the request succeeded.
- `Cancelled` (`bool`): Whether the request cancelled a draft.
- `Step` (`CreationStepResponse?`): Current step progress/options when applicable.
- `Confirmed` (`CreationSelectionConfirmed?`): Selection confirmation when a choice was accepted.
- `Created` (`CharacterCreatedMessage?`): Completed character message when creation finished.
- `Error` (`CreationErrorResponse?`): Structured error when failed.
- `Party` (`PartyUpdatedMessage?`): Party update broadcast after completion.
- `State` (`GameState`): Authoritative game state after the request.

### Properties

#### `public bool Cancelled { get; init; }`

Whether the request cancelled a draft.

#### `public CreationSelectionConfirmed? Confirmed { get; init; }`

Selection confirmation when a choice was accepted.

#### `public CharacterCreatedMessage? Created { get; init; }`

Completed character message when creation finished.

#### `public CreationErrorResponse? Error { get; init; }`

Structured error when failed.

#### `public PartyUpdatedMessage? Party { get; init; }`

Party update broadcast after completion.

#### `public GameState State { get; init; }`

Authoritative game state after the request.

#### `public CreationStepResponse? Step { get; init; }`

Current step progress/options when applicable.

#### `public bool Success { get; init; }`

Whether the request succeeded.

## `CharacterVault`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Server-level SQLite Character Vault: per-player persistent versioned characters separate from campaign saves, supporting copy-on-join import and versioned sync-back with branch creation on divergence.

### Constructors

#### `public CharacterVault(string databasePath, GameContent? content)`

Initializes a new instance of the `CharacterVault` class.

**Parameters:**

- `databasePath` (`string`): Path to the server profile/vault SQLite database.
- `content` (`GameContent?`): Optional loaded content for fingerprint metadata and legacy kit migration.

### Properties

#### `public string DatabasePath { get; }`

Gets the SQLite database path.

### Methods

#### `public Task<VaultOperationResult> CopyAsync(Guid ownerPlayerId, Guid sourceVaultCharacterId, CancellationToken cancellationToken)`

Creates an independent copy of a vault character's current version.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `sourceVaultCharacterId` (`Guid`): Source vault character id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Copy operation result; summary/version refer to the new copy.

#### `public Task<VaultOperationResult> CreateAsync(Guid ownerPlayerId, Character character, CancellationToken cancellationToken, VaultCharacterProvenance? provenance)`

Creates a new version-1 vault character for a player.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `character` (`Character`): Character to store.
- `cancellationToken` (`CancellationToken`): Cancellation token.
- `provenance` (`VaultCharacterProvenance?`): Optional provenance metadata for copies/recovered rows.

**Returns:** Vault operation result.

#### `public Task<bool> DeleteAsync(Guid ownerPlayerId, Guid vaultCharacterId, CancellationToken cancellationToken)`

Deletes a vault character and all of its versions for its owner.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `vaultCharacterId` (`Guid`): Vault character id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when deleted.

#### `public Task<int> DeleteOrphanedBranchesAsync(IReadOnlyCollection<string> existingSaveIds, IReadOnlyCollection<Guid> linkedVaultCharacterIds, CancellationToken cancellationToken)`

Deletes divergence-branch vault rows whose source save no longer exists and that are not linked by any existing save. Original/standalone vault characters and rows with unknown provenance are never deleted.

**Parameters:**

- `existingSaveIds` (`IReadOnlyCollection<string>`): All remaining campaign save slot ids.
- `linkedVaultCharacterIds` (`IReadOnlyCollection<Guid>`): Vault character ids still referenced by remaining saves.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Number of orphaned branch rows deleted.

#### `public Task<VaultOperationResult> GetAsync(Guid ownerPlayerId, Guid vaultCharacterId, int? version, CancellationToken cancellationToken)`

Gets a vault character snapshot (current or specific version) for its owner.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `vaultCharacterId` (`Guid`): Vault character id.
- `version` (`int?`): Optional specific version; defaults to current.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Vault operation result.

#### `public Task<IReadOnlyList<string>> GetRequiredPackIdsAsync(Guid vaultCharacterId, CancellationToken cancellationToken)`

Gets non-base pack ids required by a Vault character.

**Parameters:**

- `vaultCharacterId` (`Guid`): Vault character id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Required pack ids.

#### `public Task<VaultOperationResult> ImportToCampaignAsync(Guid ownerPlayerId, Guid vaultCharacterId, Guid campaignCharacterId, int? version, CancellationToken cancellationToken)`

Imports a vault character as a campaign-local copy linked to vault id and base version.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `vaultCharacterId` (`Guid`): Vault character id.
- `campaignCharacterId` (`Guid`): New campaign-local character id.
- `version` (`int?`): Optional specific source version; defaults to current.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Campaign-local character copy.

#### `public Task<IReadOnlyList<VaultCharacterSummary>> ListAsync(Guid ownerPlayerId, CancellationToken cancellationToken)`

Lists vault character summaries for a player.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Vault character summaries sorted by last update descending.

#### `public Task<bool> RecordProvenanceAsync(Guid ownerPlayerId, Guid vaultCharacterId, VaultCharacterProvenance provenance, CancellationToken cancellationToken)`

Updates stored provenance metadata for a vault character without changing its version.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `vaultCharacterId` (`Guid`): Vault character id.
- `provenance` (`VaultCharacterProvenance`): Provenance to merge.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when the vault character was found/owned and updated.

#### `public Task SetRequiredPackIdsAsync(Guid vaultCharacterId, IReadOnlyList<string> requiredPackIds, CancellationToken cancellationToken)`

Records non-base pack ids required by a Vault character.

**Parameters:**

- `vaultCharacterId` (`Guid`): Vault character id.
- `requiredPackIds` (`IReadOnlyList<string>`): Pack ids.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** A task representing the update.

#### `public Task<VaultOperationResult> SyncFromCampaignAsync(Guid ownerPlayerId, Guid vaultCharacterId, Character updatedCharacter, int baseVersion, VaultCharacterProvenance? provenance, CancellationToken cancellationToken)`

Syncs campaign-local changes back to the vault with version checks: fast-forwards when base version matches current, otherwise creates a new vault branch/copy.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `vaultCharacterId` (`Guid`): Linked vault character id.
- `updatedCharacter` (`Character`): Updated campaign-local character.
- `baseVersion` (`int`): Vault version the campaign copy was based on.
- `provenance` (`VaultCharacterProvenance?`): Optional campaign/save provenance to record on the vault copy.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Sync result; BranchCreated true when divergence created a new vault copy.

#### `public Task<IReadOnlyList<string>> ValidateForLobbyAsync(Guid ownerPlayerId, Guid vaultCharacterId, GameContent effectiveContent, IReadOnlySet<string> activePackIds, CampaignMetadata? campaign, CancellationToken cancellationToken)`

Validates whether a Vault character can be staged into a Lobby with the given composed content, active packs, and campaign rules.

**Parameters:**

- `ownerPlayerId` (`Guid`): Owning player id.
- `vaultCharacterId` (`Guid`): Vault character id.
- `effectiveContent` (`GameContent`): Composed effective GameContent for the lobby.
- `activePackIds` (`IReadOnlySet<string>`): Pack ids active in the lobby load order.
- `campaign` (`CampaignMetadata?`): Optional campaign metadata (for AllowVaultImport / AllowedImportLevelRange).
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** List of diagnostic errors (empty when compatible).

## `FriendRequestInfo`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<FriendRequestInfo>`

Pending friend request.

### Constructors

#### `public FriendRequestInfo(Guid FromPlayerId, Guid ToPlayerId, DateTime CreatedAtUtc)`

Pending friend request.

**Parameters:**

- `FromPlayerId` (`Guid`): Requester id.
- `ToPlayerId` (`Guid`): Recipient id.
- `CreatedAtUtc` (`DateTime`): Creation UTC time.

### Properties

#### `public DateTime CreatedAtUtc { get; init; }`

Creation UTC time.

#### `public Guid FromPlayerId { get; init; }`

Requester id.

#### `public Guid ToPlayerId { get; init; }`

Recipient id.

## `GameServerRuntime`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Headless server runtime owning loaded content and shared services (save manager, character vault, social profiles/friends/presence, transient lobbies, and running game sessions) plus typed message dispatch.

### Constructors

#### `public GameServerRuntime(IContentLoader contentLoader, string savesDirectory, string profileDatabasePath, Func<DateTime>? utcClock, Func<LobbyState, GameSession?>? sessionFactory, RngState? rng, PackRegistry? packRegistry, ServerStoragePaths? storagePaths)`

Initializes a new instance of the `GameServerRuntime` class.

**Parameters:**

- `contentLoader` (`IContentLoader`): Content loader.
- `savesDirectory` (`string`): Directory for SQLite campaign saves.
- `profileDatabasePath` (`string`): Server profile/social/vault SQLite path.
- `utcClock` (`Func<DateTime>?`): Optional deterministic UTC clock.
- `sessionFactory` (`Func<LobbyState, GameSession?>?`): Optional session factory invoked when a lobby starts.
- `rng` (`RngState?`): Optional deterministic runtime RNG (random session seed when null).
- `packRegistry` (`PackRegistry?`): Optional Content Pack Registry (auto-created from JsonContentLoader when null).
- `storagePaths` (`ServerStoragePaths?`): Optional resolved storage paths.

### Properties

#### `public TimeSpan AutoSaveInterval { get; set; }`

Gets or sets autosave interval applied to new and restored sessions.

#### `public GameContent Content { get; }`

Gets loaded content.

#### `public IContentLoader ContentLoader { get; }`

Gets content loader.

#### `public LobbyService Lobbies { get; }`

Gets transient lobby service.

#### `public PackRegistry PackRegistry { get; }`

Gets Content Pack Registry for built-in and user packs.

#### `public TimeSpan PresenceAwayThreshold { get; set; }`

Gets or sets idle duration before a connected player is shown as Away.

#### `public SaveManager SaveManager { get; }`

Gets SQLite save manager.

#### `public IReadOnlyDictionary<Guid, GameSession> Sessions { get; }`

Gets running game sessions keyed by session id.

#### `public TimeSpan SharedTimeVoteTimeout { get; set; }`

Gets or sets real-time timeout for pending shared-time action votes.

#### `public SocialService Social { get; }`

Gets social/profile/friends service.

#### `public ServerStoragePaths StoragePaths { get; }`

Gets resolved server storage paths.

#### `public CharacterVault Vault { get; }`

Gets Character Vault service.

### Methods

#### `public void AttachSessionWorldRuntime(Guid gameId, SessionWorldRuntime runtime)`

Attaches an explicit runtime (for example a procedural-world runtime created with `CreateForProceduralWorld`) to a running session.

**Parameters:**

- `gameId` (`Guid`): Game id.
- `runtime` (`SessionWorldRuntime`): Session world runtime.

#### `public GameSnapshotResponse? BuildGameSnapshotForPlayer(Guid gameId, Guid playerId, SceneProjectionMode projectionMode, int? activeZ)`

Builds a per-observer game snapshot for a specific session player or spectator.

**Parameters:**

- `gameId` (`Guid`): Game id.
- `playerId` (`Guid`): Receiving player or spectator id.
- `projectionMode` (`SceneProjectionMode`): Scene projection mode.
- `activeZ` (`int?`): Optional active elevation layer.

**Returns:** Tailored snapshot, or null when the session is unavailable.

#### `public GameSessionParticipantMessage[] BuildSessionParticipantMessages(Guid gameId)`

Builds the authoritative participant/presence roster for a game session.

**Parameters:**

- `gameId` (`Guid`): Game id.

**Returns:** Participant DTOs.

#### `public Task<SaveOperationResult?> FlushAutosaveForPlayerAsync(Guid playerId, CancellationToken cancellationToken)`

Flushes pending autosave work for the session containing the given player, if any.

**Parameters:**

- `playerId` (`Guid`): Disconnected or leaving player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save result, or null when the player has no active session.

#### `public IReadOnlyCollection<Guid> GetGameChatRecipientIds(Guid gameId, GameChatMessageEvent message)`

Gets authorized recipient player ids for a chat message push.

**Parameters:**

- `gameId` (`Guid`): Game id.
- `message` (`GameChatMessageEvent`): Chat message.

**Returns:** Recipient player ids.

#### `public LobbyStateMessage? GetLobbyStateForPlayer(Guid lobbyId, Guid playerId)`

Gets the current lobby state tailored for a specific member, or null if not found.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `playerId` (`Guid`): Viewing player id.

**Returns:** Lobby state DTO or null.

#### `public GameSession? GetSession(Guid sessionId)`

Gets a running session by id.

**Parameters:**

- `sessionId` (`Guid`): Session id.

**Returns:** Session or null.

#### `public IReadOnlyCollection<Guid> GetSessionPlayerIds(Guid gameId)`

Gets player ids participating in an active game session (Players and Spectators).

**Parameters:**

- `gameId` (`Guid`): Game id.

**Returns:** Player ids in the session.

#### `public Task<object?> HandleAsync(object message, CancellationToken cancellationToken)`

Dispatches a typed protocol message and returns the corresponding typed response/event, or a structured `LobbyErrorEvent` when validation fails.

**Parameters:**

- `message` (`object`): Protocol request DTO.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Protocol response/event DTO or null for unsupported messages.

#### `public void NotifyLobbyMemberExpired(Guid lobbyId, Guid playerId)`

Handles a lobby member whose rejoin grace expired.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `playerId` (`Guid`): Expired player id.

#### `public void NotifyPlayerConnected(Guid playerId)`

Marks a player connection as active for shared-time voter eligibility.

**Parameters:**

- `playerId` (`Guid`): Connected player id.

#### `public void NotifyPlayerDisconnected(Guid playerId)`

Marks a player disconnected, cancelling initiated votes and removing them from pending electorates.

**Parameters:**

- `playerId` (`Guid`): Disconnected player id.

#### `public void RegisterSession(GameSession session)`

Registers a started game session in the runtime registry.

**Parameters:**

- `session` (`GameSession`): Session to register.

#### `public GameChatMessageEvent TailorGameChatMessage(Guid gameId, Guid viewerId, GameChatMessageEvent message)`

Returns a viewer-specific copy of a game chat message with language content hidden when unknown.

**Parameters:**

- `gameId` (`Guid`): Game id.
- `viewerId` (`Guid`): Viewer player id.
- `message` (`GameChatMessageEvent`): Canonical chat message.

**Returns:** Message safe to show to the viewer.

#### `public SessionWorldRuntime? TryGetWorldRuntime(Guid gameId)`

Gets the attached session world runtime for a game when one exists.

**Parameters:**

- `gameId` (`Guid`): Game session id.

**Returns:** World runtime, or null when not initialized/loaded.

### Events

#### `public event Action<Guid> LobbyStateChanged`

Raised when a lobby's presence/state should be pushed to its members.

#### `public event Action<Guid, object> SessionEventProduced`

Raised when a session produces an unsolicited protocol event (for example autosave status) for its players.

## `GameSession`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`
- **Implements:** `IAsyncDisposable`

Authoritative in-memory game session runtime coordinating immutable GameState updates, manual saves, save restoration, and coalesced autosave triggers.

### Constructors

#### `public GameSession(Guid sessionId, GameState initialState, ISaveManager saveManager, string saveId, string displayName, TimeSpan? autosaveInterval, string contentFingerprint)`

Initializes a new instance of the `GameSession` class.

**Parameters:**

- `sessionId` (`Guid`): Runtime session id.
- `initialState` (`GameState`): Initial authoritative game state.
- `saveManager` (`ISaveManager`): Save manager.
- `saveId` (`string`): Active save slot id.
- `displayName` (`string`): Display name for saves.
- `autosaveInterval` (`TimeSpan?`): Optional periodic autosave interval.
- `contentFingerprint` (`string`): Optional content fingerprint metadata.

### Properties

#### `public AutosaveCoordinator Autosave { get; }`

Gets autosave coordinator.

#### `public string? CampaignHash { get; set; }`

Gets or sets bound campaign content hash.

#### `public string? CampaignId { get; set; }`

Gets or sets bound campaign pack id.

#### `public string? CampaignVersion { get; set; }`

Gets or sets bound campaign version.

#### `public string DisplayName { get; set; }`

Gets or sets save display name.

#### `public GameContent? EffectiveContent { get; set; }`

Gets or sets the immutable composed GameContent for this session.

#### `public bool EncumbranceVariant { get; set; }`

Gets or sets whether the encumbrance variant is enabled for this session.

#### `public Guid? HostPlayerId { get; set; }`

Gets or sets host player id for this session.

#### `public bool MilestoneLeveling { get; set; }`

Gets or sets whether host-awarded milestone leveling is enabled for this session.

#### `public IReadOnlyList<string> ModPackIds { get; set; }`

Gets or sets active ordered mod pack ids.

#### `public bool MulticlassingEnabled { get; set; }`

Gets or sets whether multiclassing is enabled for this session.

#### `public string SaveId { get; set; }`

Gets or sets active save slot id.

#### `public Guid SessionId { get; }`

Gets runtime session id.

#### `public GameState State { get; }`

Gets current authoritative game state.

#### `public Func<GameState, GameState>? StateSnapshotDecorator { get; set; }`

Gets or sets an optional decorator applied to every persisted state snapshot. Used by the server to attach the current mutable world-runtime snapshot before saving/autosaving.

#### `public bool WeightlessCoins { get; set; }`

Gets or sets whether coins are weightless for this session.

#### `public string? WorldName { get; set; }`

Gets or sets optional player-facing world name for procedural worlds.

#### `public ulong? WorldSeed { get; set; }`

Gets or sets optional procedural world seed.

#### `public string? WorldgenPresetId { get; set; }`

Gets or sets optional worldgen preset id.

#### `public string? WorldgenThemeId { get; set; }`

Gets or sets optional worldgen theme id.

### Methods

#### `public Task<SaveOperationResult> FlushAutosaveAsync(CancellationToken cancellationToken)`

Persists the latest queued autosave snapshot immediately (used by explicit triggers and shutdown).

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save operation result, or success when nothing was pending.

#### `public Task<SaveLoadOutcome> LoadAsync(string saveId, CancellationToken cancellationToken)`

Loads a save slot and replaces the session state.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Load outcome.

#### `public void MarkDirty(GameState? state)`

Queues the current or supplied state for autosave without forcing an immediate flush.

**Parameters:**

- `state` (`GameState?`): Optional latest state to adopt first.

#### `public Task<SaveOperationResult> SaveAsync(string? saveId, string? displayName, CancellationToken cancellationToken, string? tag)`

Saves a snapshot manually (host save/save-as).

**Parameters:**

- `saveId` (`string?`): Optional slot id override.
- `displayName` (`string?`): Optional display name override.
- `cancellationToken` (`CancellationToken`): Cancellation token.
- `tag` (`string?`): Optional tag override; null preserves any existing tag.

**Returns:** Save operation result.

#### `public void SetState(GameState state, bool markDirty)`

Replaces authoritative state and optionally queues a coalesced dirty autosave snapshot.

**Parameters:**

- `state` (`GameState`): New immutable state.
- `markDirty` (`bool`): Whether to notify autosave.

#### `public Task ShutdownAsync(CancellationToken cancellationToken)`

Flushes pending autosaves and shuts down the session runtime.

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** A task representing shutdown.

#### `public Task<SaveOperationResult> TriggerAutosaveAsync(CancellationToken cancellationToken)`

Immediately triggers an autosave and awaits its result.

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save operation result.

### Events

#### `public event Action<AutoSaveCompletedEvent> AutoSaveCompleted`

Raised when an autosave attempt completes successfully.

#### `public event Action<SaveFailedEvent> AutoSaveFailed`

Raised when an autosave attempt fails.

#### `public event Action<AutoSaveStartedEvent> AutoSaveStarted`

Raised when an autosave attempt starts.

#### `public event Action<GameState> StateChanged`

Raised whenever the authoritative state is replaced or loaded.

## `ISaveManager`

- **Assembly:** `Engine.Server`
- **Kind:** `interface`

Save-manager seam used by server services. The SQLite implementation is `SaveManager`.

### Methods

#### `public virtual Task<bool> DeleteSaveAsync(string saveId, CancellationToken cancellationToken)`

Deletes a save slot and its SQLite sidecar files.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when a file was removed.

#### `public virtual Task<IReadOnlyList<SaveMetadata>> ListSavesAsync(CancellationToken cancellationToken)`

Lists saves in the saves directory.

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save metadata list.

#### `public virtual Task<SaveLoadOutcome> LoadAsync(string saveId, CancellationToken cancellationToken)`

Loads a save slot (with backup recovery when needed).

**Parameters:**

- `saveId` (`string`): Save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Load outcome.

#### `public abstract Task SaveAsync(GameState state, CancellationToken cancellationToken)`

Persists the authoritative game state immediately.

**Parameters:**

- `state` (`GameState`): Game state to persist.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** A task representing the save.

#### `public virtual Task<SaveOperationResult> SaveSlotAsync(GameState state, SaveMetadata metadata, CancellationToken cancellationToken)`

Persists a save slot with explicit metadata.

**Parameters:**

- `state` (`GameState`): Game state.
- `metadata` (`SaveMetadata`): Save slot metadata.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save operation result.

## `LobbyChatChannel`

- **Assembly:** `Engine.Server`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Lobby chat channels.

### Values

#### `Lobby = 0`

All lobby members (pre-game and InGame).

#### `Observer = 1`

Spectators and Lobby-only members.

#### `Party = 2`

Player-role members in a game session.

## `LobbyChatMessage`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbyChatMessage>`

Server-stamped lobby chat message.

### Constructors

#### `public LobbyChatMessage(Guid MessageId, Guid LobbyId, Guid SenderId, string SenderName, LobbyRole SenderRole, LobbyChatChannel Channel, string Text, long GameElapsedSeconds, DateTime TimestampUtc)`

Server-stamped lobby chat message.

**Parameters:**

- `MessageId` (`Guid`): Message id.
- `LobbyId` (`Guid`): Lobby id.
- `SenderId` (`Guid`): Sender player id.
- `SenderName` (`string`): Sender display name.
- `SenderRole` (`LobbyRole`): Sender role.
- `Channel` (`LobbyChatChannel`): Chat channel.
- `Text` (`string`): Sanitized text.
- `GameElapsedSeconds` (`long`): Game clock elapsed seconds, or 0 pre-game.
- `TimestampUtc` (`DateTime`): Server timestamp.

### Properties

#### `public LobbyChatChannel Channel { get; init; }`

Chat channel.

#### `public long GameElapsedSeconds { get; init; }`

Game clock elapsed seconds, or 0 pre-game.

#### `public Guid LobbyId { get; init; }`

Lobby id.

#### `public Guid MessageId { get; init; }`

Message id.

#### `public Guid SenderId { get; init; }`

Sender player id.

#### `public string SenderName { get; init; }`

Sender display name.

#### `public LobbyRole SenderRole { get; init; }`

Sender role.

#### `public string Text { get; init; }`

Sanitized text.

#### `public DateTime TimestampUtc { get; init; }`

Server timestamp.

## `LobbyChatResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbyChatResult>`

Result of sending a chat message.

### Constructors

#### `public LobbyChatResult(bool Success, LobbyChatMessage? Message, string? Error)`

Result of sending a chat message.

**Parameters:**

- `Success` (`bool`): Whether sent.
- `Message` (`LobbyChatMessage?`): Stamped message.
- `Error` (`string?`): Error message.

### Properties

#### `public string? Error { get; init; }`

Error message.

#### `public LobbyChatMessage? Message { get; init; }`

Stamped message.

#### `public bool Success { get; init; }`

Whether sent.

## `LobbyExpiryEvent`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbyExpiryEvent>`

Result of expiring an offline member after grace.

### Constructors

#### `public LobbyExpiryEvent(Guid LobbyId, Guid PlayerId, LobbyState? Lobby)`

Result of expiring an offline member after grace.

**Parameters:**

- `LobbyId` (`Guid`): Lobby id.
- `PlayerId` (`Guid`): Expired player id.
- `Lobby` (`LobbyState?`): Updated lobby state, or null when closed/removed.

### Properties

#### `public LobbyState? Lobby { get; init; }`

Updated lobby state, or null when closed/removed.

#### `public Guid LobbyId { get; init; }`

Lobby id.

#### `public Guid PlayerId { get; init; }`

Expired player id.

## `LobbyOperationResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbyOperationResult>`

Result of a lobby mutation.

### Constructors

#### `public LobbyOperationResult(bool Success, LobbyState? Lobby, string? ErrorCode, string? Error)`

Result of a lobby mutation.

**Parameters:**

- `Success` (`bool`): Whether the operation succeeded.
- `Lobby` (`LobbyState?`): Updated lobby state.
- `ErrorCode` (`string?`): Structured error code.
- `Error` (`string?`): Error message.

### Properties

#### `public string? Error { get; init; }`

Error message.

#### `public string? ErrorCode { get; init; }`

Structured error code.

#### `public LobbyState? Lobby { get; init; }`

Updated lobby state.

#### `public bool Success { get; init; }`

Whether the operation succeeded.

## `LobbyService`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

In-memory transient lobby service: lobby lifecycle, join codes/invites, disconnect grace/expiry, readiness/roles/staging, spectator follow targets, chat channels/rate limits, and host start.

### Constructors

#### `public LobbyService(TimeSpan? disconnectGrace, Func<DateTime>? utcClock, int chatHistoryLimit, int maxChatLength, int maxMessagesPerMinute, Func<LobbyState, GameSession?>? sessionFactory, Func<LobbySettings, ValueTuple<string, string>?>? settingsValidator)`

Initializes a new instance of the `LobbyService` class.

**Parameters:**

- `disconnectGrace` (`TimeSpan?`): Disconnect grace period (default 90 seconds).
- `utcClock` (`Func<DateTime>?`): Optional deterministic UTC clock.
- `chatHistoryLimit` (`int`): Bounded chat history per lobby.
- `maxChatLength` (`int`): Maximum chat message length.
- `maxMessagesPerMinute` (`int`): Per-player chat rate limit.
- `sessionFactory` (`Func<LobbyState, GameSession?>?`): Optional factory creating a GameSession when the host starts.
- `settingsValidator` (`Func<LobbySettings, ValueTuple<string, string>?>?`): Optional validator for lobby pack/campaign settings; returns (code, message) on error.

### Properties

#### `public int LobbyCount { get; }`

Gets number of active in-memory lobbies.

### Methods

#### `public LobbyOperationResult AssignCharacter(Guid lobbyId, Guid actorId, Guid targetPlayerId, Guid? characterId)`

Assigns a staged character to a Player.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `actorId` (`Guid`): Acting member.
- `targetPlayerId` (`Guid`): Target Player id.
- `characterId` (`Guid?`): Character id or null.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult CreateLobby(Guid hostPlayerId, string hostDisplayName, LobbySettings? settings)`

Creates a new transient lobby hosted by the supplied Player and returns its state.

**Parameters:**

- `hostPlayerId` (`Guid`): Host player id.
- `hostDisplayName` (`string`): Host display name.
- `settings` (`LobbySettings?`): Optional lobby settings.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult DisconnectMember(Guid playerId)`

Marks a disconnected member offline and starts disconnect grace.

**Parameters:**

- `playerId` (`Guid`): Disconnected player id.

**Returns:** Lobby operation result for the affected lobby, or null lobby if not found.

#### `public IReadOnlyList<LobbyExpiryEvent> ExpireDisconnectedMembers(DateTime? utcNow)`

Expires offline members whose grace period elapsed, applying host migration/closing per LobbyRules.

**Parameters:**

- `utcNow` (`DateTime?`): Optional deterministic current UTC time.

**Returns:** Expiry events.

#### `public LobbyState? FindLobbyForPlayer(Guid playerId)`

Finds the active lobby containing a player, if any.

**Parameters:**

- `playerId` (`Guid`): Player id.

**Returns:** Lobby state or null.

#### `public IReadOnlyList<LobbyChatMessage> GetChatHistory(Guid lobbyId, Guid viewerId, LobbyChatChannel? channel)`

Gets chat history visible to a viewer (Players see Lobby+Party; Spectators/Lobby-only see Lobby+Observer).

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `viewerId` (`Guid`): Viewer player id.
- `channel` (`LobbyChatChannel?`): Optional channel filter.

**Returns:** Visible chat messages.

#### `public LobbyState? GetLobby(Guid lobbyId)`

Gets a lobby state by id.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.

**Returns:** Lobby state, or null.

#### `public LobbyState? GetLobbyByCode(string joinCode)`

Gets a lobby state by join code.

**Parameters:**

- `joinCode` (`string`): Join code.

**Returns:** Lobby state, or null.

#### `public LobbyOperationResult InvitePlayer(Guid lobbyId, Guid inviterId, Guid inviteeId)`

Adds an invite for a player to a lobby.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `inviterId` (`Guid`): Inviting member id.
- `inviteeId` (`Guid`): Invitee player id.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult JoinLobby(Guid lobbyId, Guid playerId, string displayName, LobbyRole role, string? password)`

Joins a lobby by id.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `playerId` (`Guid`): Joining player id.
- `displayName` (`string`): Display name.
- `role` (`LobbyRole`): Desired role.
- `password` (`string?`): Optional password.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult JoinLobbyByCode(string joinCode, Guid playerId, string displayName, LobbyRole role, string? password)`

Joins a lobby by short join code.

**Parameters:**

- `joinCode` (`string`): Join code.
- `playerId` (`Guid`): Joining player id.
- `displayName` (`string`): Display name.
- `role` (`LobbyRole`): Desired role.
- `password` (`string?`): Optional password.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult KickMember(Guid lobbyId, Guid actorId, Guid targetPlayerId)`

Kicks and bans a member.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `actorId` (`Guid`): Host id.
- `targetPlayerId` (`Guid`): Target member id.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult LeaveLobby(Guid lobbyId, Guid playerId)`

Leaves a lobby.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `playerId` (`Guid`): Leaving player id.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult ReconnectMember(Guid playerId)`

Reconnects a member during their grace period.

**Parameters:**

- `playerId` (`Guid`): Player id.

**Returns:** Lobby operation result.

#### `public LobbyChatResult SendChat(Guid lobbyId, Guid senderId, LobbyChatChannel channel, string text)`

Sends a sanitized, rate-limited chat message to an authorized channel.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `senderId` (`Guid`): Sender member id.
- `channel` (`LobbyChatChannel`): Chat channel.
- `text` (`string`): Message text.

**Returns:** Chat result.

#### `public LobbyOperationResult SetFollowTarget(Guid lobbyId, Guid actorId, Guid targetPlayerId, Guid? followCharacterId)`

Sets a Spectator's follow target.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `actorId` (`Guid`): Acting member.
- `targetPlayerId` (`Guid`): Spectator member id.
- `followCharacterId` (`Guid?`): Follow target character id or null.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult SetReady(Guid lobbyId, Guid playerId, bool ready)`

Sets Player readiness.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `playerId` (`Guid`): Player id.
- `ready` (`bool`): Ready state.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult SetRole(Guid lobbyId, Guid actorId, Guid targetPlayerId, LobbyRole role)`

Sets a member role.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `actorId` (`Guid`): Acting member.
- `targetPlayerId` (`Guid`): Target member.
- `role` (`LobbyRole`): New role.

**Returns:** Lobby operation result.

#### `public LobbyStartResult StartGame(Guid lobbyId, Guid hostId, IReadOnlyCollection<Guid>? activePartyCharacterIds)`

Starts the game session when the lobby is valid/ready.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `hostId` (`Guid`): Host id.
- `activePartyCharacterIds` (`IReadOnlyCollection<Guid>?`): Optional explicit active party character ids.

**Returns:** Lobby start result.

#### `public LobbyOperationResult TransferHost(Guid lobbyId, Guid actorId, Guid targetPlayerId)`

Transfers host role.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `actorId` (`Guid`): Current host id.
- `targetPlayerId` (`Guid`): Target Player id.

**Returns:** Lobby operation result.

#### `public LobbyOperationResult UpdateSettings(Guid lobbyId, Guid actorId, LobbySettings settings)`

Updates lobby settings.

**Parameters:**

- `lobbyId` (`Guid`): Lobby id.
- `actorId` (`Guid`): Acting host id.
- `settings` (`LobbySettings`): New settings.

**Returns:** Lobby operation result.

## `LobbyStartResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbyStartResult>`

Result of starting a lobby/game session.

### Constructors

#### `public LobbyStartResult(bool Success, LobbyState? Lobby, GameSession? Session, string? ErrorCode, string? Error)`

Result of starting a lobby/game session.

**Parameters:**

- `Success` (`bool`): Whether start succeeded.
- `Lobby` (`LobbyState?`): Updated InGame lobby state.
- `Session` (`GameSession?`): Created game session when a factory is configured.
- `ErrorCode` (`string?`): Structured error code.
- `Error` (`string?`): Error message.

### Properties

#### `public string? Error { get; init; }`

Error message.

#### `public string? ErrorCode { get; init; }`

Structured error code.

#### `public LobbyState? Lobby { get; init; }`

Updated InGame lobby state.

#### `public GameSession? Session { get; init; }`

Created game session when a factory is configured.

#### `public bool Success { get; init; }`

Whether start succeeded.

## `LobbySummary`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<LobbySummary>`

Public lobby browser summary.

### Constructors

#### `public LobbySummary(Guid LobbyId, string JoinCode, string Name, LobbyVisibility Visibility, LobbyStatus Status, int Players, int MaxPlayers, int Spectators, int MaxSpectators)`

Public lobby browser summary.

**Parameters:**

- `LobbyId` (`Guid`): Lobby id.
- `JoinCode` (`string`): Join code.
- `Name` (`string`): Lobby name.
- `Visibility` (`LobbyVisibility`): Visibility.
- `Status` (`LobbyStatus`): Status.
- `Players` (`int`): Current Player count.
- `MaxPlayers` (`int`): Max Players.
- `Spectators` (`int`): Current Spectator count.
- `MaxSpectators` (`int`): Max Spectators.

### Properties

#### `public string JoinCode { get; init; }`

Join code.

#### `public Guid LobbyId { get; init; }`

Lobby id.

#### `public int MaxPlayers { get; init; }`

Max Players.

#### `public int MaxSpectators { get; init; }`

Max Spectators.

#### `public string Name { get; init; }`

Lobby name.

#### `public int Players { get; init; }`

Current Player count.

#### `public int Spectators { get; init; }`

Current Spectator count.

#### `public LobbyStatus Status { get; init; }`

Status.

#### `public LobbyVisibility Visibility { get; init; }`

Visibility.

## `MerchantBuybackRuntimeEntry`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Runtime buyback ledger entry for a merchant.

### Constructors

#### `public MerchantBuybackRuntimeEntry()`

### Properties

#### `public string BuybackId { get; set; }`

Gets or sets stable ledger entry id.

#### `public ItemEntry Entry { get; set; }`

Gets or sets exact sold item entry snapshot.

#### `public int UnitPriceCopper { get; set; }`

Gets or sets buyback price per unit in copper pieces.

## `MerchantRuntimeState`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Per-session runtime state for a merchant's wealth and stock.

### Constructors

#### `public MerchantRuntimeState()`

### Properties

#### `public List<MerchantBuybackRuntimeEntry> Buyback { get; }`

Gets buyback ledger entries preserving exact sold item state.

#### `public int Copper { get; set; }`

Gets or sets remaining merchant copper.

#### `public string MerchantId { get; set; }`

Gets or sets merchant id.

#### `public Dictionary<string, int> Stock { get; }`

Gets current stock quantities keyed by item id.

## `PackImportResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PackImportResult>`

Result of importing a .3drpgpack archive into the Pack Registry.

### Constructors

#### `public PackImportResult(bool Success, PackDescriptor? Pack, string? Code, string Message, IReadOnlyList<string>? Warnings)`

Result of importing a .3drpgpack archive into the Pack Registry.

**Parameters:**

- `Success` (`bool`): Whether import succeeded.
- `Pack` (`PackDescriptor?`): Imported pack descriptor when successful.
- `Code` (`string?`): Structured error code when failed.
- `Message` (`string`): Human-readable status or error message.
- `Warnings` (`IReadOnlyList<string>?`): Non-blocking warnings.

### Properties

#### `public string? Code { get; init; }`

Structured error code when failed.

#### `public string Message { get; init; }`

Human-readable status or error message.

#### `public PackDescriptor? Pack { get; init; }`

Imported pack descriptor when successful.

#### `public bool Success { get; init; }`

Whether import succeeded.

#### `public IReadOnlyList<string>? Warnings { get; init; }`

Non-blocking warnings.

## `PackRegistry`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Server-side Content Pack Registry scanning built-in and user packs by lightweight manifest/hash and caching immutable per-session composed GameContent by load-order fingerprint.

### Constructors

#### `public PackRegistry(string? builtInContentRoot, string? userPacksRoot)`

Initializes a new instance of the `PackRegistry` class.

**Parameters:**

- `builtInContentRoot` (`string?`): Optional path to built-in Content directory (Base/, Campaigns/, Mods/).
- `userPacksRoot` (`string?`): Optional path to user-installed packs directory (campaigns/, mods/).

### Properties

#### `public IReadOnlyList<PackDescriptor> Packs { get; }`

Gets all discovered packs ordered by kind then id.

### Methods

#### `public ModCompatibilityResult CheckModCompatibility(string modId, string? campaignId)`

Checks whether a registered Mod pack is compatible with a given Campaign or Generator Pack.

**Parameters:**

- `modId` (`string`): Mod pack identifier.
- `campaignId` (`string?`): Optional target campaign or generator pack identifier.

**Returns:** Compatibility result.

#### `public IReadOnlyList<PackDescriptor> GetByKind(PackKind kind)`

Gets discovered packs filtered by kind.

**Parameters:**

- `kind` (`PackKind`): Pack kind.

**Returns:** Matching packs.

#### `public IReadOnlyList<PackDescriptor> GetCompatibleMods(string? campaignId)`

Gets all registered Mod packs compatible with the specified Campaign or Generator Pack.

**Parameters:**

- `campaignId` (`string?`): Optional target campaign or generator pack identifier.

**Returns:** Ordered list of compatible mod descriptors.

#### `public PackDescriptor? GetPack(string packId)`

Looks up a pack descriptor by id.

**Parameters:**

- `packId` (`string`): Pack identifier.

**Returns:** Descriptor or null.

#### `public PackImportResult ImportArchive(string fileName, byte[] archiveBytes)`

Validates and installs a .3drpgpack ZIP archive into the user packs directory, then refreshes the registry.

**Parameters:**

- `fileName` (`string`): Source file name (must end in .3drpgpack).
- `archiveBytes` (`byte[]`): Raw ZIP bytes.

**Returns:** Import result.

#### `public PackCompositionResult ResolveAndCompose(string? campaignId, IReadOnlyList<string>? modPackIds, bool validateDomainRules)`

Resolves Base Rules + optional Campaign + ordered Mods and returns cached immutable composed GameContent.

**Parameters:**

- `campaignId` (`string?`): Optional campaign pack id.
- `modPackIds` (`IReadOnlyList<string>?`): Optional ordered mod pack ids.
- `validateDomainRules` (`bool`): Whether to run full domain validators.

**Returns:** Composition result.

#### `public PackUninstallResult UninstallPack(string packId, Func<string, IReadOnlyList<string>> findReferencingSaves, bool force)`

Uninstalls a user-installed Content Pack, checking whether any existing saves reference it.

**Parameters:**

- `packId` (`string`): Pack identifier.
- `findReferencingSaves` (`Func<string, IReadOnlyList<string>>`): Callback returning save IDs that reference this pack.
- `force` (`bool`): Whether to delete even when existing saves reference it.

**Returns:** Uninstall result.

## `PackUninstallResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PackUninstallResult>`

Result of uninstalling a user Content Pack.

### Constructors

#### `public PackUninstallResult(bool Success, string PackId, IReadOnlyList<string> ReferencingSaveIds, string? Code, string Message)`

Result of uninstalling a user Content Pack.

**Parameters:**

- `Success` (`bool`): Whether uninstall succeeded.
- `PackId` (`string`): Target pack id.
- `ReferencingSaveIds` (`IReadOnlyList<string>`): Save ids referencing this pack.
- `Code` (`string?`): Structured status or error code.
- `Message` (`string`): Human-readable status or error message.

### Properties

#### `public string? Code { get; init; }`

Structured status or error code.

#### `public string Message { get; init; }`

Human-readable status or error message.

#### `public string PackId { get; init; }`

Target pack id.

#### `public IReadOnlyList<string> ReferencingSaveIds { get; init; }`

Save ids referencing this pack.

#### `public bool Success { get; init; }`

Whether uninstall succeeded.

## `PendingTravelState`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PendingTravelState>`

Pending interrupted overland travel state stored per game session.

### Constructors

#### `public PendingTravelState(string? TargetSiteId, int? TargetX, int? TargetY, TravelPace Pace, string? EncounterSceneId, string? DestinationLabel)`

Pending interrupted overland travel state stored per game session.

### Properties

#### `public string? DestinationLabel { get; init; }`

#### `public string? EncounterSceneId { get; init; }`

#### `public TravelPace Pace { get; init; }`

#### `public string? TargetSiteId { get; init; }`

#### `public int? TargetX { get; init; }`

#### `public int? TargetY { get; init; }`

## `PlayerPresence`

- **Assembly:** `Engine.Server`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Transient presence states.

### Values

#### `Offline = 0`

Offline/disconnected.

#### `Online = 1`

Online in menus/lobby browser.

#### `InLobby = 2`

In a lobby.

#### `InGame = 3`

In a running game session as Player.

#### `Spectating = 4`

Watching as Spectator.

#### `Away = 5`

Away/idle.

#### `AppearOffline = 6`

Appear offline to friends while connected.

## `PlayerProfile`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PlayerProfile>`

Persistent server-local player profile.

### Constructors

#### `public PlayerProfile(Guid PlayerId, string Username, string DisplayName, string FriendTag, string? Avatar, string? Color, DateTime CreatedAtUtc, DateTime LastLoginUtc)`

Persistent server-local player profile.

**Parameters:**

- `PlayerId` (`Guid`): Stable player id.
- `Username` (`string`): Login username.
- `DisplayName` (`string`): Display name.
- `FriendTag` (`string`): Unique friend tag/discriminator.
- `Avatar` (`string?`): Optional avatar id/url (sanitized).
- `Color` (`string?`): Optional color string (sanitized).
- `CreatedAtUtc` (`DateTime`): Creation UTC time.
- `LastLoginUtc` (`DateTime`): Last login UTC time.

### Properties

#### `public string? Avatar { get; init; }`

Optional avatar id/url (sanitized).

#### `public string? Color { get; init; }`

Optional color string (sanitized).

#### `public DateTime CreatedAtUtc { get; init; }`

Creation UTC time.

#### `public string DisplayName { get; init; }`

Display name.

#### `public string FriendTag { get; init; }`

Unique friend tag/discriminator.

#### `public DateTime LastLoginUtc { get; init; }`

Last login UTC time.

#### `public Guid PlayerId { get; init; }`

Stable player id.

#### `public string Username { get; init; }`

Login username.

## `PresenceEntry`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<PresenceEntry>`

Presence entry for a player.

### Constructors

#### `public PresenceEntry(Guid PlayerId, PlayerPresence Status, DateTime UpdatedAtUtc)`

Presence entry for a player.

**Parameters:**

- `PlayerId` (`Guid`): Player id.
- `Status` (`PlayerPresence`): Presence status.
- `UpdatedAtUtc` (`DateTime`): Last update UTC time.

### Properties

#### `public Guid PlayerId { get; init; }`

Player id.

#### `public PlayerPresence Status { get; init; }`

Presence status.

#### `public DateTime UpdatedAtUtc { get; init; }`

Last update UTC time.

## `QuestRuntimeEntry`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Per-session runtime state for a single quest.

### Constructors

#### `public QuestRuntimeEntry()`

### Properties

#### `public Dictionary<string, int> ObjectiveCounts { get; }`

Gets objective progress counts keyed by objective id.

#### `public string QuestId { get; set; }`

Gets or sets quest id.

#### `public string StageId { get; set; }`

Gets or sets current stage id.

#### `public string Status { get; set; }`

Gets or sets quest status ("Active", "Completed", "Failed").

## `SaveErrorCode`

- **Assembly:** `Engine.Server`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Structured save/load failure codes.

### Values

#### `None = 0`

No error.

#### `NotFound = 1`

Save slot not found.

#### `Corrupt = 2`

Snapshot is corrupt or checksum failed.

#### `VersionTooNew = 3`

Save version is newer than supported.

#### `MissingContent = 4`

Snapshot requires missing content references.

#### `MigrationFailed = 5`

Migration/upcast failed.

#### `Io = 6`

I/O or SQLite failure.

#### `Unavailable = 7`

Persistence is intentionally unavailable for the current state (for example a defeated party).

## `SaveGenerationMetadata`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SaveGenerationMetadata>`

Metadata for one recoverable snapshot generation within a save slot.

### Constructors

#### `public SaveGenerationMetadata(int Index, long Generation, DateTime CreatedAtUtc, long ElapsedSeconds, string? SceneId, bool IsAutosave)`

Metadata for one recoverable snapshot generation within a save slot.

**Parameters:**

- `Index` (`int`): Zero-based generation index ordered newest first.
- `Generation` (`long`): Monotonic snapshot generation number.
- `CreatedAtUtc` (`DateTime`): Snapshot creation time in UTC.
- `ElapsedSeconds` (`long`): Game-clock elapsed seconds captured in the snapshot.
- `SceneId` (`string?`): Current scene id captured in the snapshot.
- `IsAutosave` (`bool`): Whether this generation was written by an autosave.

### Properties

#### `public DateTime CreatedAtUtc { get; init; }`

Snapshot creation time in UTC.

#### `public long ElapsedSeconds { get; init; }`

Game-clock elapsed seconds captured in the snapshot.

#### `public long Generation { get; init; }`

Monotonic snapshot generation number.

#### `public int Index { get; init; }`

Zero-based generation index ordered newest first.

#### `public bool IsAutosave { get; init; }`

Whether this generation was written by an autosave.

#### `public string? SceneId { get; init; }`

Current scene id captured in the snapshot.

## `SaveJournalEntry`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SaveJournalEntry>`

Bounded non-authoritative save journal entry.

### Constructors

#### `public SaveJournalEntry(long Id, long ElapsedSeconds, string Kind, string Summary, DateTime CreatedAtUtc)`

Bounded non-authoritative save journal entry.

**Parameters:**

- `Id` (`long`): Journal entry id.
- `ElapsedSeconds` (`long`): Game clock elapsed seconds.
- `Kind` (`string`): Event kind.
- `Summary` (`string`): Human-readable summary.
- `CreatedAtUtc` (`DateTime`): Creation UTC time.

### Properties

#### `public DateTime CreatedAtUtc { get; init; }`

Creation UTC time.

#### `public long ElapsedSeconds { get; init; }`

Game clock elapsed seconds.

#### `public long Id { get; init; }`

Journal entry id.

#### `public string Kind { get; init; }`

Event kind.

#### `public string Summary { get; init; }`

Human-readable summary.

## `SaveLoadOutcome`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SaveLoadOutcome>`

Result of a load operation.

### Constructors

#### `public SaveLoadOutcome(bool Success, GameState? State, SaveMetadata? Metadata, SaveErrorCode Code, string? Error, bool Recovered, IReadOnlyList<string>? Warnings, IReadOnlyList<Guid>? IncompleteCharacterIds)`

Result of a load operation.

**Parameters:**

- `Success` (`bool`): Whether load succeeded.
- `State` (`GameState?`): Restored game state.
- `Metadata` (`SaveMetadata?`): Loaded save metadata.
- `Code` (`SaveErrorCode`): Failure code.
- `Error` (`string?`): Error message.
- `Recovered` (`bool`): Whether a backup generation was used.
- `Warnings` (`IReadOnlyList<string>?`): Migration/recovery warnings.
- `IncompleteCharacterIds` (`IReadOnlyList<Guid>?`): Character ids requiring interactive repair after load.

### Properties

#### `public SaveErrorCode Code { get; init; }`

Failure code.

#### `public string? Error { get; init; }`

Error message.

#### `public IReadOnlyList<Guid>? IncompleteCharacterIds { get; init; }`

Character ids requiring interactive repair after load.

#### `public SaveMetadata? Metadata { get; init; }`

Loaded save metadata.

#### `public bool Recovered { get; init; }`

Whether a backup generation was used.

#### `public GameState? State { get; init; }`

Restored game state.

#### `public bool Success { get; init; }`

Whether load succeeded.

#### `public IReadOnlyList<string>? Warnings { get; init; }`

Migration/recovery warnings.

## `SaveManager`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`
- **Implements:** `ISaveManager`

SQLite save manager implementing one WAL-mode file per campaign save, queryable metadata, current+backup snapshot generations, checksum validation/recovery, bounded journal, and content validation.

### Constructors

#### `public SaveManager(string savesDirectory, GameContent? content, int backupRetention, int maxJournalEntries, IEnumerable<ISaveUpcaster>? upcasters, bool compressSnapshots)`

Initializes a new instance of the `SaveManager` class.

**Parameters:**

- `savesDirectory` (`string`): Directory containing SQLite save files.
- `content` (`GameContent?`): Optional loaded content for reference validation on save/load.
- `backupRetention` (`int`): Number of previous generations retained in addition to current (default 9, keeping 10 recent checkpoints).
- `maxJournalEntries` (`int`): Maximum journal rows retained per save.
- `upcasters` (`IEnumerable<ISaveUpcaster>?`): Optional snapshot upcasters for older schema versions.
- `compressSnapshots` (`bool`): Whether snapshot payloads are GZip compressed.

### Properties

#### `public int BackupRetention { get; }`

Gets the backup retention count.

#### `public string SavesDirectory { get; }`

Gets the saves directory.

### Methods

#### `public Task AppendJournalAsync(string saveId, long elapsedSeconds, string kind, string summary, CancellationToken cancellationToken)`

Appends a bounded non-authoritative journal entry to a save slot.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `elapsedSeconds` (`long`): Game clock elapsed seconds.
- `kind` (`string`): Event kind.
- `summary` (`string`): Summary text.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** A task representing the write.

#### `public Task<string?> CreateBackupCopyAsync(string saveId, CancellationToken cancellationToken)`

Creates an automatic timestamped backup copy of a save file before modifying its mod list.

**Parameters:**

- `saveId` (`string`): Source save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Path to created backup file, or null if source save does not exist.

#### `public Task<bool> DeleteSaveAsync(string saveId, CancellationToken cancellationToken)`

_Documentation inherited from a base type or interface._

#### `public Task<bool> DetachVaultCharacterAsync(string saveId, Guid vaultCharacterId, CancellationToken cancellationToken)`

Detaches a deleted Vault character link from a save slot's latest snapshot and metadata.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `vaultCharacterId` (`Guid`): Vault character id to detach.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when the save was updated or did not reference the vault id.

#### `public Task<SaveOperationResult> DuplicateSaveAsync(string sourceSaveId, string targetSaveId, string displayName, CancellationToken cancellationToken)`

Duplicates a save slot into a new slot file, copying the latest snapshot and metadata while marking the copy as manual and resetting its timestamps.

**Parameters:**

- `sourceSaveId` (`string`): Source save slot id.
- `targetSaveId` (`string`): New target save slot id.
- `displayName` (`string`): Display name for the copy.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save result containing metadata for the copy.

#### `public Task<bool> HasPreviousGenerationAsync(string saveId, CancellationToken cancellationToken)`

Returns whether a save slot has a previous snapshot generation available for recovery.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when at least one older snapshot generation exists.

#### `public Task<IReadOnlyList<SaveGenerationMetadata>> ListGenerationsAsync(string saveId, CancellationToken cancellationToken)`

Lists recoverable snapshot generations for a save slot, newest first.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Generation metadata ordered newest first.

#### `public Task<IReadOnlyList<SaveMetadata>> ListSavesAsync(CancellationToken cancellationToken)`

_Documentation inherited from a base type or interface._

#### `public Task<SaveLoadOutcome> LoadAsync(string saveId, CancellationToken cancellationToken)`

_Documentation inherited from a base type or interface._

#### `public Task<SaveLoadOutcome> LoadAsync(string saveId, GameContent? contentOverride, CancellationToken cancellationToken)`

Loads a save slot validating content references against a specific composed GameContent.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `contentOverride` (`GameContent?`): Composed per-session GameContent.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Load outcome.

#### `public Task<SaveLoadOutcome> LoadBackupAsync(string saveId, CancellationToken cancellationToken)`

Explicitly loads the previous generation backup snapshot for a save slot.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Load outcome.

#### `public Task<SaveLoadOutcome> LoadBackupAsync(string saveId, GameContent contentOverride, CancellationToken cancellationToken)`

Explicitly loads the previous generation backup snapshot for a save slot using explicit session content.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `contentOverride` (`GameContent`): Session composed content.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Load outcome.

#### `public Task<SaveLoadOutcome> LoadGenerationAsync(string saveId, int generationIndex, GameContent? contentOverride, CancellationToken cancellationToken)`

Loads a specific snapshot generation for a save slot (0 = newest, 1 = one checkpoint older, ...).

**Parameters:**

- `saveId` (`string`): Save slot id.
- `generationIndex` (`int`): Zero-based generation index ordered newest first.
- `contentOverride` (`GameContent?`): Optional composed session content.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Load outcome.

#### `public Task<IReadOnlyList<SaveJournalEntry>> ReadJournalAsync(string saveId, CancellationToken cancellationToken)`

Reads journal entries in chronological order.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Journal entries.

#### `public Task<bool> RenameSaveAsync(string saveId, string displayName, CancellationToken cancellationToken)`

Renames a save slot's display name without changing its snapshot, tag, or updated timestamp.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `displayName` (`string`): Validated display name.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when the slot was updated.

#### `public Task SaveAsync(GameState state, CancellationToken cancellationToken)`

_Documentation inherited from a base type or interface._

#### `public Task<SaveOperationResult> SaveSlotAsync(GameState state, SaveMetadata metadata, CancellationToken cancellationToken)`

_Documentation inherited from a base type or interface._

#### `public Task<SaveOperationResult> SaveSlotAsync(GameState state, SaveMetadata metadata, GameContent? contentOverride, CancellationToken cancellationToken)`

Persists a save slot using an explicit per-session GameContent for reference validation.

**Parameters:**

- `state` (`GameState`): Game state.
- `metadata` (`SaveMetadata`): Save slot metadata.
- `contentOverride` (`GameContent?`): Optional per-session composed content (falls back to default content).
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Save operation result.

#### `public Task<bool> SetSaveTagAsync(string saveId, string? tag, CancellationToken cancellationToken)`

Sets or clears a save slot's player tag without changing its snapshot or updated timestamp.

**Parameters:**

- `saveId` (`string`): Save slot id.
- `tag` (`string?`): Normalized tag, or null/blank to clear.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when the slot was updated.

## `SaveOperationResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SaveOperationResult>`

Result of a save operation.

### Constructors

#### `public SaveOperationResult(bool Success, SaveMetadata? Metadata, SaveErrorCode Code, string? Error)`

Result of a save operation.

**Parameters:**

- `Success` (`bool`): Whether the operation succeeded.
- `Metadata` (`SaveMetadata?`): Saved metadata when available.
- `Code` (`SaveErrorCode`): Failure code.
- `Error` (`string?`): Error message.

### Properties

#### `public SaveErrorCode Code { get; init; }`

Failure code.

#### `public string? Error { get; init; }`

Error message.

#### `public SaveMetadata? Metadata { get; init; }`

Saved metadata when available.

#### `public bool Success { get; init; }`

Whether the operation succeeded.

## `ServerOptions`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Server startup options (ADR 0007/0015/0016).

### Constructors

#### `public ServerOptions()`

### Properties

#### `public TimeSpan AutoSaveInterval { get; set; }`

Gets or sets autosave interval.

#### `public string BindAddress { get; set; }`

Gets or sets TCP bind address (default loopback; use 0.0.0.0 for LAN/Tailscale).

#### `public string ContentPath { get; set; }`

Gets or sets content directory path.

#### `public string? DataDirectory { get; set; }`

Gets or sets optional data root directory override.

#### `public int HandshakeMaxFrameBytes { get; set; }`

Gets or sets the maximum accepted first handshake frame payload size (default and maximum 64 KiB).

#### `public TimeSpan HandshakeTimeout { get; set; }`

Gets or sets the time allowed for the first protocol handshake frame (default 10 seconds).

#### `public TimeSpan IdleShutdownTimeout { get; set; }`

Gets or sets optional idle shutdown timeout after the last client disconnects (Zero disables).

#### `public Action<string>? LogMessage { get; set; }`

Gets or sets optional server log sink for diagnostics such as accepted/rejected handshakes; defaults to console output.

#### `public int MaxFrameBytes { get; set; }`

Gets or sets the maximum accepted normal protocol frame payload size (advertised in the handshake limits map).

#### `public string? PacksPath { get; set; }`

Gets or sets optional user packs directory path.

#### `public int Port { get; set; }`

Gets or sets TCP port.

#### `public string ProfileDatabasePath { get; set; }`

Gets or sets server profile/social/vault SQLite path.

#### `public string SavesPath { get; set; }`

Gets or sets saves directory path.

#### `public TimeSpan SharedTimeVoteTimeout { get; set; }`

Gets or sets real-time timeout for pending shared-time action votes.

## `ServerStoragePaths`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Resolves OS-standard user data, saves, profiles, and user packs directories with persistent user overrides (settings.json) and CLI flag precedence (--data-dir, --saves, --packs, --profiles).

### Constructors

#### `public ServerStoragePaths(string dataDirectory, string savesDirectory, string packsDirectory, string profileDatabasePath, string settingsFilePath)`

Initializes a new instance of the `ServerStoragePaths` class.

**Parameters:**

- `dataDirectory` (`string`): Resolved data root directory.
- `savesDirectory` (`string`): Resolved saves directory.
- `packsDirectory` (`string`): Resolved user packs root directory.
- `profileDatabasePath` (`string`): Resolved profiles.db path.
- `settingsFilePath` (`string`): Path to settings.json.

### Properties

#### `public string DataDirectory { get; }`

Gets resolved data root directory.

#### `public string ExportsDirectory { get; }`

Gets resolved procedural world exports directory.

#### `public string PacksDirectory { get; }`

Gets resolved user packs directory.

#### `public string ProfileDatabasePath { get; }`

Gets resolved profiles SQLite database path.

#### `public string SavesDirectory { get; }`

Gets resolved saves directory.

#### `public string SettingsFilePath { get; }`

Gets path to persistent settings.json.

#### `public string UserCampaignsDirectory { get; }`

Gets resolved user campaigns directory.

#### `public string UserModsDirectory { get; }`

Gets resolved user mods directory.

### Methods

#### `public static StoragePathSettings LoadSettings(string? settingsFilePath)`

Loads persisted storage settings from settings.json if present.

**Parameters:**

- `settingsFilePath` (`string?`): Optional settings file path; defaults to OS data dir settings.json.

**Returns:** Loaded settings or empty defaults.

#### `public static ServerStoragePaths Resolve(string? cliDataDir, string? cliSavesDir, string? cliPacksDir, string? cliProfileDbPath, string? settingsFilePath)`

Resolves effective storage paths from OS defaults, persisted settings.json, and CLI overrides.

**Parameters:**

- `cliDataDir` (`string?`): Optional --data-dir override.
- `cliSavesDir` (`string?`): Optional --saves override.
- `cliPacksDir` (`string?`): Optional --packs override.
- `cliProfileDbPath` (`string?`): Optional --profiles override.
- `settingsFilePath` (`string?`): Optional settings.json path (for tests).

**Returns:** Resolved storage paths.

#### `public static void SaveSettings(StoragePathSettings settings, string? settingsFilePath)`

Saves user directory overrides to settings.json.

**Parameters:**

- `settings` (`StoragePathSettings`): Settings to persist.
- `settingsFilePath` (`string?`): Optional settings file path; defaults to OS data dir settings.json.

## `SessionWorldRuntime`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Per-session runtime state and evaluators for world variables, NPC attitudes, faction reputations, quests, dialogues, merchants, and jurisdiction law status.

### Constructors

#### `public SessionWorldRuntime()`

### Properties

#### `public Dictionary<Guid, ValueTuple<string, string>> ActiveDialogues { get; }`

Gets active dialogue state per player id.

#### `public IReadOnlyDictionary<string, FactionDefinition> ActiveFactions { get; }`

Gets active factions for this session (generated roster in procedural worlds; static content otherwise).

#### `public IReadOnlyDictionary<string, JurisdictionDefinition> ActiveJurisdictions { get; }`

Gets active jurisdictions for this session (generated per settlement in procedural worlds; static content otherwise).

#### `public HashSet<string> Discoveries { get; }`

Gets unlocked discovery ids.

#### `public Dictionary<string, int> FactionReputations { get; }`

Gets faction reputations keyed by faction id.

#### `public WorldCivics? GeneratedCivics { get; }`

Gets generated world civic roster when this runtime belongs to a procedural world.

#### `public Dictionary<string, ValueTuple<int, int>> Jurisdictions { get; }`

Gets jurisdiction heat and bounty keyed by jurisdiction id.

#### `public Dictionary<string, MerchantRuntimeState> Merchants { get; }`

Gets merchant runtime states keyed by merchant id.

#### `public NameUniquenessRegistry NameRegistry { get; }`

Gets the shared procedural name uniqueness registry for this runtime.

#### `public Dictionary<string, NpcAttitude> NpcAttitudes { get; }`

Gets NPC attitudes keyed by NPC id.

#### `public OverlandMap? OverlandMap { get; }`

Gets the generated overland map associated with this runtime, when set.

#### `public IReadOnlyDictionary<string, RadiantQuestInstance> PendingRadiantOffers { get; }`

Gets pending (unaccepted) radiant quest offers keyed by giver NPC id.

#### `public Dictionary<string, QuestRuntimeEntry> Quests { get; }`

Gets active/completed/failed quests keyed by quest id.

#### `public IReadOnlyDictionary<string, RadiantQuestInstance> RadiantQuests { get; }`

Gets all instantiated radiant quests (active, completed, failed, expired, reassigned) keyed by quest id.

#### `public Dictionary<string, string> RegionStates { get; }`

Gets region states keyed by region id.

#### `public IReadOnlyDictionary<string, RolledLoot> RolledContainerLoot { get; }`

Gets lazily rolled container/site loot keyed by "siteId|lootId".

#### `public IReadOnlyDictionary<string, RolledEncounter> RolledSiteEncounters { get; }`

Gets lazily rolled site encounter compositions keyed by "siteId|zoneId".

#### `public IReadOnlyDictionary<string, SceneMutationState> SceneMutations { get; }`

Gets per-scene mutation overlays keyed by scene id.

#### `public IReadOnlySet<string> UnlockedRadiantTemplates { get; }`

Gets templates unlocked by completed radiant quest rewards and follow-ups.

#### `public Dictionary<string, string> Variables { get; }`

Gets string/enum world variables.

### Methods

#### `public ValueTuple<GameState, bool, string> AbandonRadiantQuest(GameState state, string questId, GameContent content)`

Voluntarily abandons an active radiant quest and revokes acceptance-time reputation grants.

**Parameters:**

- `state` (`GameState`): Current game state.
- `questId` (`string`): Quest id.
- `content` (`GameContent`): Composed content.

**Returns:** Updated state, success flag, and result message.

#### `public ValueTuple<GameState, RadiantQuestInstance?> AcceptRadiantOffer(GameState state, Character actor, GameContent content, string giverNpcId, List<string> feedback)`

Accepts the pending radiant quest offer for a giver and reveals its bound site target.

**Parameters:**

- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `giverNpcId` (`string`): Generated giver NPC id (or template id hint resolved against pending offers).
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and accepted quest instance when successful.

#### `public ValueTuple<GameState, Character> ApplyEffects(IReadOnlyList<EffectAction>? effects, GameState state, Character actor, GameContent content, List<string> feedback)`

Applies a sequence of typed EffectActions to game state, character, and world runtime.

**Parameters:**

- `effects` (`IReadOnlyList<EffectAction>?`): Effects to apply.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed session content.
- `feedback` (`List<string>`): Feedback message sink.

**Returns:** Updated game state and actor.

#### `public ValueTuple<GameState, Character> ApplyRadiantEvent(RadiantQuestEvent ev, GameState state, Character actor, GameContent content, List<string> feedback)`

Applies expiry and a typed radiant quest event across active quests.

**Parameters:**

- `ev` (`RadiantQuestEvent`): Progress event.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and actor.

#### `public GameState ApplySceneMutation(string sceneId, GameState state)`

Applies a stored per-scene mutation overlay to an entered scene's exploration state.

**Parameters:**

- `sceneId` (`string`): Scene id.
- `state` (`GameState`): State after entering the scene.

**Returns:** State with persisted door/trap mutations applied.

#### `public bool CaptureSceneMutation(string sceneId, ExplorationState? exploration)`

Captures the mutable door/trap state of a scene into its compact mutation overlay.

**Parameters:**

- `sceneId` (`string`): Scene id being left or saved.
- `exploration` (`ExplorationState?`): Exploration state for that scene.

**Returns:** True when the scene has persisted mutations after capture.

#### `public ValueTuple<GameState, Character, RadiantQuestInstance?> CompleteRadiantQuestTurnIn(RadiantQuestInstance quest, GameState state, Character actor, GameContent content, List<string> feedback)`

Turns in a ready radiant quest, granting its pre-rolled reward bundle exactly once.

**Parameters:**

- `quest` (`RadiantQuestInstance`): Ready quest instance.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character receiving rewards.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state, actor, and completed quest instance.

#### `public static SessionWorldRuntime Create(GameContent content, NameUniquenessRegistry? nameRegistry)`

Initializes defaults from the session's composed GameContent (hand-crafted campaigns).

**Parameters:**

- `content` (`GameContent`): Composed GameContent.
- `nameRegistry` (`NameUniquenessRegistry?`): Optional shared name uniqueness registry.

**Returns:** Initialized runtime state.

#### `public static SessionWorldRuntime CreateForProceduralWorld(GameContent content, WorldCivics worldCivics, NameUniquenessRegistry? nameRegistry)`

Initializes runtime state for a procedural world using generated-only active factions and jurisdictions. Static pack factions remain resolvable for content references but are not seeded as active world factions.

**Parameters:**

- `content` (`GameContent`): Composed GameContent.
- `worldCivics` (`WorldCivics`): Generated world civic roster.
- `nameRegistry` (`NameUniquenessRegistry?`): Optional shared name uniqueness registry.

**Returns:** Initialized procedural-world runtime state.

#### `public NameGenerationContext CreateNamingContext(GameContent content)`

Creates a naming context bound to this runtime's world seed, overland map, culture roster, and name registry.

**Parameters:**

- `content` (`GameContent`): Composed game content.

**Returns:** Shared naming context for deterministic name generation.

#### `public bool EvaluateCondition(ConditionExpression? condition, GameState state, Character actor)`

Evaluates a typed ConditionExpression AST against current world, game, and actor state.

**Parameters:**

- `condition` (`ConditionExpression?`): Optional condition AST (null returns true).
- `state` (`GameState`): Authoritative game state.
- `actor` (`Character`): Acting character.

**Returns:** True if the condition is satisfied.

#### `public FactionDefinition? FindFaction(string factionId, GameContent? content)`

Resolves a faction definition by id across active factions and fallback static content.

**Parameters:**

- `factionId` (`string`): Faction id.
- `content` (`GameContent?`): Optional composed content for static fallback lookup.

**Returns:** Resolved faction definition or null.

#### `public GeneratedDialogue? FindGeneratedDialogue(string dialogueOrNpcId)`

Finds a generated dialogue by dialogue id or bound NPC id.

**Parameters:**

- `dialogueOrNpcId` (`string`): Generated dialogue id or bound generated NPC id.

**Returns:** Generated dialogue or null when not generated/found.

#### `public GeneratedMerchant? FindGeneratedMerchant(string merchantId)`

Finds a generated merchant by id.

**Parameters:**

- `merchantId` (`string`): Generated merchant id.

**Returns:** Generated merchant or null when not generated/found.

#### `public GeneratedNpc? FindGeneratedNpc(string npcId)`

Finds a generated NPC by id.

**Parameters:**

- `npcId` (`string`): Generated NPC id.

**Returns:** Generated NPC or null when not generated/found.

#### `public RadiantQuestInstance? GetActiveRadiantQuestForGiver(string giverNpcId)`

Gets the active (or ready) radiant quest for a giver, if any.

**Parameters:**

- `giverNpcId` (`string`): Generated giver NPC id.

**Returns:** Active quest or null.

#### `public EconomyPolicyDefinition? GetEconomyPolicyForSite(string siteId)`

Gets the cached generated economy policy for a settlement site.

**Parameters:**

- `siteId` (`string`): Settlement site id.

**Returns:** Generated economy policy or null when not yet generated.

#### `public IEnumerable<GeneratedMerchant> GetGeneratedMerchantsForScene(string sceneId)`

Gets generated merchants located in a scene.

**Parameters:**

- `sceneId` (`string`): Scene id.

**Returns:** Generated merchants in the scene.

#### `public IEnumerable<GeneratedNpc> GetGeneratedNpcsForScene(string sceneId)`

Gets generated NPCs located in a scene.

**Parameters:**

- `sceneId` (`string`): Scene id.

**Returns:** Generated NPCs in the scene.

#### `public JurisdictionDefinition? GetJurisdictionForSite(string siteId)`

Gets the cached generated jurisdiction for a settlement site.

**Parameters:**

- `siteId` (`string`): Settlement site id.

**Returns:** Generated jurisdiction or null when not yet generated.

#### `public MerchantRuntimeState GetOrCreateMerchantState(MerchantDefinition merchant)`

Gets or lazily seeds runtime wealth/stock state for a merchant definition.

**Parameters:**

- `merchant` (`MerchantDefinition`): Merchant definition.

**Returns:** Runtime merchant state.

#### `public SettlementCivics GetOrGenerateSettlementCivics(OverlandSite site, GameContent content, bool isStartingSite)`

Lazily generates and caches settlement civics for a procedural-world settlement, seeding jurisdiction state.

**Parameters:**

- `site` (`OverlandSite`): Settlement overland site.
- `content` (`GameContent`): Composed GameContent.
- `isStartingSite` (`bool`): Whether this is the party's starting settlement.

**Returns:** Cached or newly generated settlement civics.

#### `public SettlementPopulace GetOrGenerateSettlementPopulace(OverlandSite site, OverlandMap map, GameContent content, bool isStartingSite, GeneratedSettlement? settlement)`

Lazily generates and caches a settlement populace (NPCs, merchants, and dialogue graphs) for a procedural-world settlement, seeding generated NPC attitudes and merchant runtime state.

**Parameters:**

- `site` (`OverlandSite`): Settlement overland site.
- `map` (`OverlandMap`): Generated overland map.
- `content` (`GameContent`): Composed GameContent.
- `isStartingSite` (`bool`): Whether this is the party's starting settlement.
- `settlement` (`GeneratedSettlement?`): Optional pre-generated settlement; generated from the map when null.

**Returns:** Cached or newly generated settlement populace.

#### `public RolledEncounter GetOrRollSiteEncounter(GameContent content, GeneratedSite site, SiteEncounterZone zone, int partyLevel, int partySize)`

Lazily rolls and caches a deterministic encounter composition for a generated site encounter zone.

**Parameters:**

- `content` (`GameContent`): Composed content.
- `site` (`GeneratedSite`): Generated site.
- `zone` (`SiteEncounterZone`): Encounter zone within the site.
- `partyLevel` (`int`): Average party level.
- `partySize` (`int`): Party size.

**Returns:** Deterministic rolled encounter composition.

#### `public RolledLoot GetOrRollSiteLoot(GameContent content, GeneratedSite site, SiteLootPlacement placement, int partyLevel)`

Lazily rolls and caches loot for a generated site loot placement.

**Parameters:**

- `content` (`GameContent`): Composed content.
- `site` (`GeneratedSite`): Generated site.
- `placement` (`SiteLootPlacement`): Loot placement within the site.
- `partyLevel` (`int`): Party level for table filters.

**Returns:** Deterministic rolled loot for the placement.

#### `public IEnumerable<RadiantQuestInstance> GetRadiantQuestsForGiver(string giverNpcId)`

Gets radiant quests associated with a giver NPC.

**Parameters:**

- `giverNpcId` (`string`): Generated giver NPC id.

**Returns:** Quests ordered by quest id.

#### `public RadiantQuestInstance? GetReadyRadiantQuestForGiver(string giverNpcId)`

Gets the ready-to-turn-in radiant quest for a giver, if any.

**Parameters:**

- `giverNpcId` (`string`): Generated giver NPC id.

**Returns:** Ready quest or null.

#### `public void ImportState(WorldRuntimeState? state)`

Imports a previously persisted runtime snapshot into this runtime, replacing mutable state. Deterministic content caches (civics, populace, generated definitions) are regenerated separately.

**Parameters:**

- `state` (`WorldRuntimeState?`): Runtime snapshot to import, or null for no-op.

#### `public static string InterpolateText(string template, Character actor, GameContent content, GameState? state)`

Interpolates template tokens like {speaker.name}, {speaker.class}, and {counter.key}.

**Parameters:**

- `template` (`string`): Raw text.
- `actor` (`Character`): Active speaker.
- `content` (`GameContent`): Composed content.
- `state` (`GameState?`): Optional game state for counter/flag token interpolation.

**Returns:** Interpolated text.

#### `public bool IsSceneMarkerCleared(string sceneId, string markerId)`

Checks whether a cleared-marker id has been recorded for a scene.

**Parameters:**

- `sceneId` (`string`): Scene id.
- `markerId` (`string`): Marker id (for example a generated site encounter zone id).

**Returns:** True when the marker is cleared.

#### `public void MarkSceneMarkerCleared(string sceneId, string markerId)`

Records a cleared marker id for a scene, preserving existing door/trap mutation state.

**Parameters:**

- `sceneId` (`string`): Scene id.
- `markerId` (`string`): Marker id to mark cleared.

#### `public GameState MarkSiteCleared(GameState state, string sceneId)`

Marks the realized procedural site matching a scene or site id as cleared.

**Parameters:**

- `state` (`GameState`): Current game state.
- `sceneId` (`string`): Scene id or site id cleared by the party.

**Returns:** Updated state.

#### `public GameState MarkSiteMutated(GameState state, string sceneId)`

Marks a realized procedural site as mutated when its scene mapping matches the given scene id.

**Parameters:**

- `state` (`GameState`): Current game state.
- `sceneId` (`string`): Scene id whose site should be marked mutated.

**Returns:** Updated state.

#### `public GameState MarkSiteVisited(GameState state, string sceneId)`

Marks the realized procedural site matching a scene or site id as visited.

**Parameters:**

- `state` (`GameState`): Current game state.
- `sceneId` (`string`): Scene id or site id entered by the party.

**Returns:** Updated state.

#### `public RadiantQuestInstance? PrepareRadiantOffer(GameState state, Character actor, GameContent content, string giverNpcId, List<string>? feedback)`

Lazily selects and instantiates the current deterministic radiant quest offer for a generated giver NPC, caching it until accepted or eligibility changes.

**Parameters:**

- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character (used for conditions).
- `content` (`GameContent`): Composed content.
- `giverNpcId` (`string`): Generated giver NPC id.
- `feedback` (`List<string>?`): Optional feedback sink.

**Returns:** Pending offer or null when no eligible template exists.

#### `public ValueTuple<GameState, Character> RecordDialogueChoice(string choiceId, GameState state, Character actor, GameContent content, List<string> feedback)`

Records a chosen dialogue option id and progresses matching DialogueChoice objectives.

**Parameters:**

- `choiceId` (`string`): Dialogue choice id.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated game state and actor.

#### `public ValueTuple<GameState, Character> RecordInvestigation(string targetId, GameState state, Character actor, GameContent content, List<string> feedback)`

Records an investigation interaction for radiant Investigate objectives.

**Parameters:**

- `targetId` (`string`): Investigated site/scene id.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and actor.

#### `public ValueTuple<GameState, Character> RecordMonsterKill(string monsterId, GameState state, Character actor, GameContent content, List<string> feedback)`

Records a defeated monster id and progresses matching Kill objectives across active quests.

**Parameters:**

- `monsterId` (`string`): Defeated monster content id.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated game state and actor.

#### `public ValueTuple<GameState, Character> RecordNpcInteracted(string targetId, GameState state, Character actor, GameContent content, List<string> feedback)`

Records an NPC or merchant interaction for radiant Talk and Deliver objectives.

**Parameters:**

- `targetId` (`string`): NPC or merchant id interacted with.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and actor.

#### `public ValueTuple<GameState, Character> RecordSceneVisited(string sceneId, GameState state, Character actor, GameContent content, List<string> feedback)`

Records a scene/site visit for radiant Visit and Investigate objectives.

**Parameters:**

- `sceneId` (`string`): Entered scene or site id.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and actor.

#### `public ValueTuple<GameState, Character> RecordSiteCleared(string siteOrSceneId, GameState state, Character actor, GameContent content, List<string> feedback)`

Records a site-cleared event for radiant Clear objectives.

**Parameters:**

- `siteOrSceneId` (`string`): Cleared site or scene id.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and actor.

#### `public DialogueDefinition ResolveGeneratedDialogueForTalk(GeneratedDialogue generated, GameState state, Character actor, GameContent content, List<string>? feedback)`

Resolves talk-time quest tokens in a generated dialogue using the giver's active radiant quest or a freshly prepared deterministic pending offer.

**Parameters:**

- `generated` (`GeneratedDialogue`): Generated dialogue.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>?`): Optional feedback sink.

**Returns:** Resolved dialogue definition.

#### `public GameState RevealQuestTargetScene(GameState state, string? sceneId)`

Reveals a quest target scene/site on the procedural overland map without changing party position or clock.

**Parameters:**

- `state` (`GameState`): Current game state.
- `sceneId` (`string?`): Target scene id or site id.

**Returns:** Updated state.

#### `public void SetOverlandMap(OverlandMap map)`

Associates the procedural overland map with this runtime for quest target binding and reveal.

**Parameters:**

- `map` (`OverlandMap`): Generated overland map.

#### `public ValueTuple<GameState, Character> SyncQuestProgress(GameState state, Character actor, GameContent content, List<string> feedback)`

Synchronizes authored world-flag objectives and evaluates quest stage transitions.

**Parameters:**

- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and actor.

#### `public ValueTuple<GameState, Character> SyncRadiantInventory(GameState state, Character actor, GameContent content, List<string> feedback)`

Synchronizes radiant Collect objectives against current party inventories.

**Parameters:**

- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state and actor.

#### `public void SyncWorldFlagObjectives(GameState state, GameContent content)`

Syncs all WorldFlag quest objectives against current GameState.WorldState.Flags.

**Parameters:**

- `state` (`GameState`): Current game state.
- `content` (`GameContent`): Composed content.

#### `public bool TryGetSettlementCivics(string siteId, out SettlementCivics civics)`

Attempts to retrieve cached settlement civics for a site.

**Parameters:**

- `siteId` (`string`): Settlement site id.
- `civics` (`SettlementCivics`): Cached civics when present.

**Returns:** True when settlement civics have been generated.

#### `public bool TryGetSettlementPopulace(string siteId, out SettlementPopulace populace)`

Attempts to retrieve cached settlement populace for a site.

**Parameters:**

- `siteId` (`string`): Settlement site id.
- `populace` (`SettlementPopulace`): Cached populace when present.

**Returns:** True when settlement populace has been generated.

#### `public ValueTuple<GameState, Character, RadiantQuestInstance?> TurnInRadiantQuestForGiver(string giverNpcId, GameState state, Character actor, GameContent content, List<string> feedback)`

Finds and turns in the ready radiant quest for a giver NPC.

**Parameters:**

- `giverNpcId` (`string`): Generated giver NPC id.
- `state` (`GameState`): Current game state.
- `actor` (`Character`): Acting character.
- `content` (`GameContent`): Composed content.
- `feedback` (`List<string>`): Feedback sink.

**Returns:** Updated state, actor, and completed quest when present.

## `SocialOperationResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<SocialOperationResult>`

Result of a profile/social operation.

### Constructors

#### `public SocialOperationResult(bool Success, PlayerProfile? Profile, string? ErrorCode, string? Error)`

Result of a profile/social operation.

**Parameters:**

- `Success` (`bool`): Whether the operation succeeded.
- `Profile` (`PlayerProfile?`): Profile when applicable.
- `ErrorCode` (`string?`): Structured error code.
- `Error` (`string?`): Error message.

### Properties

#### `public string? Error { get; init; }`

Error message.

#### `public string? ErrorCode { get; init; }`

Structured error code.

#### `public PlayerProfile? Profile { get; init; }`

Profile when applicable.

#### `public bool Success { get; init; }`

Whether the operation succeeded.

## `SocialService`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Server-local persistent profiles (username/password), friends, blocks, invite requests, plus in-memory friend-visible presence derived from server activity.

### Constructors

#### `public SocialService(string databasePath, Func<DateTime>? utcClock, int maxFriends, int maxPendingRequests)`

Initializes a new instance of the `SocialService` class.

**Parameters:**

- `databasePath` (`string`): Server profile/social SQLite database path.
- `utcClock` (`Func<DateTime>?`): Optional deterministic UTC clock.
- `maxFriends` (`int`): Maximum friends per player (default 100).
- `maxPendingRequests` (`int`): Maximum pending friend requests per player (default 50).

### Properties

#### `public string DatabasePath { get; }`

Gets the SQLite database path.

### Methods

#### `public Task<SocialOperationResult> AuthenticateAsync(string username, string password, CancellationToken cancellationToken)`

Authenticates a username/password pair, updating last-login time.

**Parameters:**

- `username` (`string`): Login username.
- `password` (`string`): Plain password.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Profile result when valid.

#### `public Task<SocialOperationResult> BlockPlayerAsync(Guid playerId, Guid targetId, CancellationToken cancellationToken)`

Blocks another player, removing friendship and pending requests in both directions.

**Parameters:**

- `playerId` (`Guid`): Blocking player id.
- `targetId` (`Guid`): Blocked player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Operation result.

#### `public Task<SocialOperationResult> ChangePasswordAsync(Guid playerId, string currentPassword, string newPassword, CancellationToken cancellationToken)`

Changes a player's password after verifying the current password.

**Parameters:**

- `playerId` (`Guid`): Player id.
- `currentPassword` (`string`): Current password.
- `newPassword` (`string`): New password.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Operation result.

#### `public void ClearPresence(Guid playerId)`

Removes presence on disconnect.

**Parameters:**

- `playerId` (`Guid`): Player id.

#### `public Task<SocialOperationResult> CreateProfileAsync(string username, string password, string? avatar, string? color, CancellationToken cancellationToken)`

Creates a new server-local profile with unique username and PBKDF2 password hash.

**Parameters:**

- `username` (`string`): Unique login username (3-24 letters/digits/_.-).
- `password` (`string`): Password (4-128 characters).
- `avatar` (`string?`): Optional avatar id/url.
- `color` (`string?`): Optional color string.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Created profile result.

#### `public Task<IReadOnlyList<PlayerProfile>> FindProfilesAsync(string query, CancellationToken cancellationToken)`

Finds profiles by friend tag or display name fragment.

**Parameters:**

- `query` (`string`): Search query.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Matching profiles (max 25).

#### `public Task<IReadOnlyList<PresenceEntry>> GetFriendPresencesAsync(Guid playerId, CancellationToken cancellationToken)`

Gets friend-visible presence entries for a player's friends (AppearOffline shown as Offline; only friends visible).

**Parameters:**

- `playerId` (`Guid`): Requesting player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Friend presence entries.

#### `public Task<PlayerProfile?> GetProfileAsync(Guid playerId, CancellationToken cancellationToken)`

Gets a profile by player id.

**Parameters:**

- `playerId` (`Guid`): Player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Profile or null.

#### `public Task<bool> HasBlockBetweenAsync(Guid a, Guid b, CancellationToken cancellationToken)`

Checks whether either player has blocked the other.

**Parameters:**

- `a` (`Guid`): First player id.
- `b` (`Guid`): Second player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when a block exists in either direction.

#### `public Task<IReadOnlyList<FriendRequestInfo>> ListFriendRequestsAsync(Guid playerId, CancellationToken cancellationToken)`

Lists pending friend requests involving a player (incoming and outgoing).

**Parameters:**

- `playerId` (`Guid`): Player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Pending requests.

#### `public Task<IReadOnlyList<PlayerProfile>> ListFriendsAsync(Guid playerId, CancellationToken cancellationToken)`

Lists a player's mutual friends.

**Parameters:**

- `playerId` (`Guid`): Player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Friend profiles sorted by name.

#### `public Task<bool> RemoveFriendAsync(Guid playerId, Guid friendId, CancellationToken cancellationToken)`

Removes a friendship symmetrically.

**Parameters:**

- `playerId` (`Guid`): Player id.
- `friendId` (`Guid`): Friend id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when a friendship row was removed.

#### `public Task<SocialOperationResult> RespondToFriendRequestAsync(Guid playerId, Guid fromPlayerId, bool accept, CancellationToken cancellationToken)`

Accepts or declines a pending friend request.

**Parameters:**

- `playerId` (`Guid`): Recipient/responder id.
- `fromPlayerId` (`Guid`): Requester id.
- `accept` (`bool`): Whether to accept.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Operation result.

#### `public Task<SocialOperationResult> SendFriendRequestAsync(Guid fromPlayerId, Guid toPlayerId, CancellationToken cancellationToken)`

Sends a friend request (auto-accepts if reverse request already pending).

**Parameters:**

- `fromPlayerId` (`Guid`): Requester id.
- `toPlayerId` (`Guid`): Recipient id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Operation result.

#### `public void SetPresence(Guid playerId, PlayerPresence status)`

Sets in-memory presence for a connected player.

**Parameters:**

- `playerId` (`Guid`): Player id.
- `status` (`PlayerPresence`): Presence status.

#### `public Task<bool> UnblockPlayerAsync(Guid playerId, Guid targetId, CancellationToken cancellationToken)`

Removes a block relationship.

**Parameters:**

- `playerId` (`Guid`): Blocking player id.
- `targetId` (`Guid`): Blocked player id.
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** True when removed.

#### `public Task<SocialOperationResult> UpdateDisplayNameAsync(Guid playerId, string displayName, CancellationToken cancellationToken)`

Updates a profile's display name while preserving login username and friend tag.

**Parameters:**

- `playerId` (`Guid`): Profile/player id.
- `displayName` (`string`): New display name (trimmed, 1-32 printable characters).
- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Updated profile result.

## `StoragePathSettings`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`

Persisted user storage directory overrides stored in settings.json.

### Constructors

#### `public StoragePathSettings()`

### Properties

#### `public string? DataDirectory { get; set; }`

Gets or sets optional custom data root directory.

#### `public string? PacksDirectory { get; set; }`

Gets or sets optional custom user packs directory.

#### `public string? SavesDirectory { get; set; }`

Gets or sets optional custom saves directory.

## `TcpGameServer`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed class`
- **Implements:** `IAsyncDisposable`

Length-prefixed MessagePack TCP game server dispatching typed requests through GameServerRuntime.

### Constructors

#### `public TcpGameServer(GameServerRuntime runtime, ServerOptions options)`

Initializes a new instance of the `TcpGameServer` class.

**Parameters:**

- `runtime` (`GameServerRuntime`): Server runtime handling requests.
- `options` (`ServerOptions`): Server options (port/bind address).

### Properties

#### `public bool IsRunning { get; }`

Gets whether the server is running.

#### `public int Port { get; }`

Gets bound port after startup.

### Methods

#### `public Task<int> StartAsync(CancellationToken cancellationToken)`

Starts listening for TCP connections.

**Parameters:**

- `cancellationToken` (`CancellationToken`): Optional external cancellation token.

**Returns:** Bound port.

### Events

#### `public event Action IdleShutdownTriggered`

Raised when the server's idle shutdown timeout elapses after the last client disconnects.

## `VaultCharacterProvenance`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<VaultCharacterProvenance>`

Optional provenance metadata describing where a vault character copy came from.

### Constructors

#### `public VaultCharacterProvenance(string? CampaignId, string? CampaignName, string? WorldName, string? SourceSaveId, string? SourceSaveName, Guid? OriginVaultCharacterId, bool IsBranch, bool IsCopy, bool IsOriginal)`

Optional provenance metadata describing where a vault character copy came from.

**Parameters:**

- `CampaignId` (`string?`): Campaign pack id associated with the copy.
- `CampaignName` (`string?`): Human-readable campaign name associated with the copy.
- `WorldName` (`string?`): Optional player-facing procedural world name.
- `SourceSaveId` (`string?`): Most recent campaign save slot id that synced this copy.
- `SourceSaveName` (`string?`): Most recent campaign save display name.
- `OriginVaultCharacterId` (`Guid?`): Original vault character id when this row was created as a divergence branch or explicit copy.
- `IsBranch` (`bool`): Whether this row was created as a divergence branch/copy.
- `IsCopy` (`bool`): Whether this row was created as an explicit independent copy of another vault row.
- `IsOriginal` (`bool`): Whether this row is positively recorded as an original/master vault character.

### Properties

#### `public string? CampaignId { get; init; }`

Campaign pack id associated with the copy.

#### `public string? CampaignName { get; init; }`

Human-readable campaign name associated with the copy.

#### `public bool IsBranch { get; init; }`

Whether this row was created as a divergence branch/copy.

#### `public bool IsCopy { get; init; }`

Whether this row was created as an explicit independent copy of another vault row.

#### `public bool IsOriginal { get; init; }`

Whether this row is positively recorded as an original/master vault character.

#### `public Guid? OriginVaultCharacterId { get; init; }`

Original vault character id when this row was created as a divergence branch or explicit copy.

#### `public string? SourceSaveId { get; init; }`

Most recent campaign save slot id that synced this copy.

#### `public string? SourceSaveName { get; init; }`

Most recent campaign save display name.

#### `public string? WorldName { get; init; }`

Optional player-facing procedural world name.

## `VaultCharacterSummary`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<VaultCharacterSummary>`

Queryable vault character metadata.

### Constructors

#### `public VaultCharacterSummary(Guid VaultCharacterId, Guid OwnerPlayerId, string Name, string ClassId, string SpeciesId, int Level, int CurrentVersion, DateTime CreatedAtUtc, DateTime UpdatedAtUtc, IReadOnlyList<string>? RequiredPackIds, VaultCharacterProvenance? Provenance)`

Queryable vault character metadata.

**Parameters:**

- `VaultCharacterId` (`Guid`): Vault character id.
- `OwnerPlayerId` (`Guid`): Owning player id.
- `Name` (`string`): Character name.
- `ClassId` (`string`): Class id.
- `SpeciesId` (`string`): Species id.
- `Level` (`int`): Character level.
- `CurrentVersion` (`int`): Current vault version.
- `CreatedAtUtc` (`DateTime`): Creation UTC time.
- `UpdatedAtUtc` (`DateTime`): Update UTC time.
- `RequiredPackIds` (`IReadOnlyList<string>?`): Optional non-base Content Pack ids required by this character.
- `Provenance` (`VaultCharacterProvenance?`): Optional campaign/branch provenance metadata.

### Properties

#### `public string ClassId { get; init; }`

Class id.

#### `public DateTime CreatedAtUtc { get; init; }`

Creation UTC time.

#### `public int CurrentVersion { get; init; }`

Current vault version.

#### `public int Level { get; init; }`

Character level.

#### `public string Name { get; init; }`

Character name.

#### `public Guid OwnerPlayerId { get; init; }`

Owning player id.

#### `public VaultCharacterProvenance? Provenance { get; init; }`

Optional campaign/branch provenance metadata.

#### `public IReadOnlyList<string>? RequiredPackIds { get; init; }`

Optional non-base Content Pack ids required by this character.

#### `public string SpeciesId { get; init; }`

Species id.

#### `public DateTime UpdatedAtUtc { get; init; }`

Update UTC time.

#### `public Guid VaultCharacterId { get; init; }`

Vault character id.

## `VaultErrorCode`

- **Assembly:** `Engine.Server`
- **Kind:** `enum`
- **Implements:** `IComparable`, `IConvertible`, `IFormattable`, `ISpanFormattable`

Vault operation error codes.

### Values

#### `None = 0`

No error.

#### `NotFound = 1`

Vault character not found.

#### `Forbidden = 2`

Character belongs to another player.

#### `Conflict = 3`

Duplicate/conflict error.

#### `Corrupt = 4`

Payload/version validation failed.

#### `Io = 5`

I/O error.

## `VaultOperationResult`

- **Assembly:** `Engine.Server`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<VaultOperationResult>`

Result of a Character Vault operation.

### Constructors

#### `public VaultOperationResult(bool Success, VaultErrorCode Code, string? Error, Character? Character, VaultCharacterSummary? Summary, int? Version, bool BranchCreated)`

Result of a Character Vault operation.

**Parameters:**

- `Success` (`bool`): Whether the operation succeeded.
- `Code` (`VaultErrorCode`): Error code.
- `Error` (`string?`): Error message.
- `Character` (`Character?`): Character snapshot when applicable.
- `Summary` (`VaultCharacterSummary?`): Summary metadata when applicable.
- `Version` (`int?`): Version number when applicable.
- `BranchCreated` (`bool`): Whether diverged sync created a new vault branch copy.

### Properties

#### `public bool BranchCreated { get; init; }`

Whether diverged sync created a new vault branch copy.

#### `public Character? Character { get; init; }`

Character snapshot when applicable.

#### `public VaultErrorCode Code { get; init; }`

Error code.

#### `public string? Error { get; init; }`

Error message.

#### `public bool Success { get; init; }`

Whether the operation succeeded.

#### `public VaultCharacterSummary? Summary { get; init; }`

Summary metadata when applicable.

#### `public int? Version { get; init; }`

Version number when applicable.


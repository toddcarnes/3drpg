// <copyright file="GameServerRuntime.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Collections.Concurrent;
using System.Security.Cryptography;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Engine.Protocol;

/// <summary>Pending interrupted overland travel state stored per game session.</summary>
public sealed record PendingTravelState(
    string? TargetSiteId,
    int? TargetX,
    int? TargetY,
    TravelPace Pace,
    string? EncounterSceneId,
    string? DestinationLabel);

/// <summary>Server startup options (ADR 0007/0015/0016).</summary>
public sealed class ServerOptions
{
    /// <summary>Gets or sets TCP bind address (default loopback; use 0.0.0.0 for LAN/Tailscale).</summary>
    public string BindAddress { get; set; } = "127.0.0.1";

    /// <summary>Gets or sets TCP port.</summary>
    public int Port { get; set; } = 7777;

    /// <summary>Gets or sets content directory path.</summary>
    public string ContentPath { get; set; } = "Content";

    /// <summary>Gets or sets optional data root directory override.</summary>
    public string? DataDirectory { get; set; }

    /// <summary>Gets or sets saves directory path.</summary>
    public string SavesPath { get; set; } = "saves";

    /// <summary>Gets or sets optional user packs directory path.</summary>
    public string? PacksPath { get; set; }

    /// <summary>Gets or sets server profile/social/vault SQLite path.</summary>
    public string ProfileDatabasePath { get; set; } = "profiles.db";

    /// <summary>Gets or sets autosave interval.</summary>
    public TimeSpan AutoSaveInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Gets or sets optional idle shutdown timeout after the last client disconnects (Zero disables).</summary>
    public TimeSpan IdleShutdownTimeout { get; set; } = TimeSpan.Zero;

    /// <summary>Gets or sets real-time timeout for pending shared-time action votes.</summary>
    public TimeSpan SharedTimeVoteTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Gets or sets the time allowed for the first protocol handshake frame (default 10 seconds).</summary>
    public TimeSpan HandshakeTimeout { get; set; } = HandshakeProtocol.DefaultTimeout;

    /// <summary>Gets or sets the maximum accepted first handshake frame payload size (default and maximum 64 KiB).</summary>
    public int HandshakeMaxFrameBytes { get; set; } = HandshakeProtocol.MaxFrameBytes;

    /// <summary>Gets or sets the maximum accepted normal protocol frame payload size (advertised in the handshake limits map).</summary>
    public int MaxFrameBytes { get; set; } = MessageFraming.DefaultMaxFrameBytes;

    /// <summary>Gets or sets optional server log sink for diagnostics such as accepted/rejected handshakes; defaults to console output.</summary>
    public Action<string>? LogMessage { get; set; }
}

internal enum SessionParticipantRole
{
    Player,
    Spectator,
}

internal enum SharedTimeVoteStatus
{
    Pending,
    Approve,
    Reject,
}

internal enum SharedTimeActionKind
{
    ShortRest,
    LongRest,
    Attune,
    EndAttunement,
}

internal sealed class PendingSharedTimeVoter
{
    public PendingSharedTimeVoter(Guid playerId, string displayName)
    {
        this.PlayerId = playerId;
        this.DisplayName = displayName;
    }

    public Guid PlayerId { get; }

    public string DisplayName { get; }

    public SharedTimeVoteStatus Status { get; set; } = SharedTimeVoteStatus.Pending;

    public List<RestCharacterChoiceMessage> RestChoices { get; set; } = new();

    public string? ChoiceSummary { get; set; }
}

internal sealed class PendingSharedTimeAction
{
    public Guid ActionId { get; init; }

    public Guid GameId { get; init; }

    public SharedTimeActionKind Kind { get; init; }

    public string KindKey { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public Guid InitiatorPlayerId { get; init; }

    public Guid InitiatorCharacterId { get; init; }

    public string InitiatorName { get; init; } = string.Empty;

    public List<PendingSharedTimeVoter> Voters { get; init; } = new();

    public long ExpiresAtUtcTicks { get; init; }

    public string? EntryId { get; init; }

    public CancellationTokenSource? Timer { get; set; }
}

/// <summary>
/// Headless server runtime owning loaded content and shared services (save manager, character vault,
/// social profiles/friends/presence, transient lobbies, and running game sessions) plus typed message dispatch.
/// </summary>
public sealed class GameServerRuntime
{
    private const string DismissedQuestFlagPrefix = "quest.dismissed.";

    private readonly IContentLoader contentLoader;
    private readonly SaveManager saveManager;
    private readonly Func<LobbyState, GameSession?>? sessionFactory;
    private readonly ConcurrentDictionary<Guid, GameSession> sessions = new();
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, SessionParticipantRole>> sessionParticipants = new();
    private readonly ConcurrentDictionary<Guid, byte> offlinePlayers = new();
    private readonly ConcurrentDictionary<Guid, PendingSharedTimeAction> pendingSharedTimeActions = new();
    private readonly object sharedTimeLock = new();
    private readonly ConcurrentDictionary<Guid, Guid> lobbyGameIds = new();
    private readonly ConcurrentDictionary<Guid, List<SessionLogEntry>> sessionLogs = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> vaultSyncLocks = new();
    private readonly ConcurrentDictionary<(Guid GameId, Guid CharacterId), VaultSyncCacheEntry> vaultSyncSignatures = new();
    private readonly ConcurrentDictionary<Guid, Guid> loggedCombatIds = new();
    private readonly object sessionLogLock = new();
    private readonly ConcurrentDictionary<Guid, SessionWorldRuntime> sessionWorlds = new();
    private readonly ConcurrentDictionary<Guid, PendingTravelState> pendingOverlandTravel = new();
    private readonly ConcurrentDictionary<Guid, byte> sessionEventsWired = new();
    private readonly Dictionary<Guid, CreationState> creationDrafts = new();
    private readonly Dictionary<(Guid PlayerId, Guid VaultCharacterId), (Character Draft, int BaseVersion, string[] AutoSummaries)> repairDrafts = new();
    private readonly SessionCommunicationStore sessionCommunication = new();
    private readonly PresenceTracker presenceTracker;
    private readonly Func<DateTime> utcClock;
    private RngState rng;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameServerRuntime"/> class.
    /// </summary>
    /// <param name="contentLoader">Content loader.</param>
    /// <param name="savesDirectory">Directory for SQLite campaign saves.</param>
    /// <param name="profileDatabasePath">Server profile/social/vault SQLite path.</param>
    /// <param name="utcClock">Optional deterministic UTC clock.</param>
    /// <param name="sessionFactory">Optional session factory invoked when a lobby starts.</param>
    /// <param name="rng">Optional deterministic runtime RNG (random session seed when null).</param>
    /// <param name="packRegistry">Optional Content Pack Registry (auto-created from JsonContentLoader when null).</param>
    /// <param name="storagePaths">Optional resolved storage paths.</param>
    public GameServerRuntime(
        IContentLoader contentLoader,
        string savesDirectory,
        string profileDatabasePath,
        Func<DateTime>? utcClock = null,
        Func<LobbyState, GameSession?>? sessionFactory = null,
        RngState? rng = null,
        PackRegistry? packRegistry = null,
        ServerStoragePaths? storagePaths = null)
    {
        this.contentLoader = contentLoader ?? throw new ArgumentNullException(nameof(contentLoader));
        this.sessionFactory = sessionFactory;
        this.rng = rng ?? CreateRandomRng();
        this.Content = contentLoader.LoadAsync().GetAwaiter().GetResult();
        var defaultPacksDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(savesDirectory)) ?? ".", "packs");
        this.StoragePaths = storagePaths ?? new ServerStoragePaths(
            Path.GetDirectoryName(Path.GetFullPath(savesDirectory)) ?? ".",
            Path.GetFullPath(savesDirectory),
            defaultPacksDir,
            Path.GetFullPath(profileDatabasePath),
            Path.Combine(ServerStoragePaths.GetDefaultDataDirectory(), "settings.json"));
        this.PackRegistry = packRegistry ?? new PackRegistry(
            contentLoader is JsonContentLoader jcl ? jcl.ContentRoot : null,
            this.StoragePaths.PacksDirectory);
        this.saveManager = new SaveManager(savesDirectory, this.Content);
        this.Vault = new CharacterVault(profileDatabasePath, this.Content);
        this.utcClock = utcClock ?? (() => DateTime.UtcNow);
        this.presenceTracker = new PresenceTracker(this.utcClock);
        this.Social = new SocialService(profileDatabasePath, this.utcClock);
        this.Lobbies = new LobbyService(
            utcClock: this.utcClock,
            sessionFactory: this.CreateSessionFromLobby,
            settingsValidator: this.ValidateLobbyPackSettings);
    }

    /// <summary>Gets or sets autosave interval applied to new and restored sessions.</summary>
    public TimeSpan AutoSaveInterval { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Gets or sets real-time timeout for pending shared-time action votes.</summary>
    public TimeSpan SharedTimeVoteTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Gets or sets idle duration before a connected player is shown as Away.</summary>
    public TimeSpan PresenceAwayThreshold
    {
        get => this.presenceTracker.AwayThreshold;
        set => this.presenceTracker.AwayThreshold = value > TimeSpan.Zero ? value : TimeSpan.FromMinutes(5);
    }

    /// <summary>Gets loaded content.</summary>
    public GameContent Content { get; }

    /// <summary>Gets Content Pack Registry for built-in and user packs.</summary>
    public PackRegistry PackRegistry { get; }

    /// <summary>Gets resolved server storage paths.</summary>
    public ServerStoragePaths StoragePaths { get; }

    /// <summary>Gets content loader.</summary>
    public IContentLoader ContentLoader => this.contentLoader;

    /// <summary>Gets SQLite save manager.</summary>
    public SaveManager SaveManager => this.saveManager;

    /// <summary>Gets Character Vault service.</summary>
    public CharacterVault Vault { get; }

    /// <summary>Gets social/profile/friends service.</summary>
    public SocialService Social { get; }

    /// <summary>Gets transient lobby service.</summary>
    public LobbyService Lobbies { get; }

    /// <summary>Raised when a session produces an unsolicited protocol event (for example autosave status) for its players.</summary>
    public event Action<Guid, object>? SessionEventProduced;

    /// <summary>Raised when a lobby's presence/state should be pushed to its members.</summary>
    public event Action<Guid>? LobbyStateChanged;

    /// <summary>Gets running game sessions keyed by session id.</summary>
    public IReadOnlyDictionary<Guid, GameSession> Sessions => this.sessions;

    /// <summary>Gets player ids participating in an active game session (Players and Spectators).</summary>
    /// <param name="gameId">Game id.</param>
    /// <returns>Player ids in the session.</returns>
    public IReadOnlyCollection<Guid> GetSessionPlayerIds(Guid gameId)
        => this.sessionParticipants.TryGetValue(gameId, out var participants)
            ? participants.Keys.ToArray()
            : Array.Empty<Guid>();

    /// <summary>
    /// Builds a per-observer game snapshot for a specific session player or spectator.
    /// </summary>
    /// <param name="gameId">Game id.</param>
    /// <param name="playerId">Receiving player or spectator id.</param>
    /// <param name="projectionMode">Scene projection mode.</param>
    /// <param name="activeZ">Optional active elevation layer.</param>
    /// <returns>Tailored snapshot, or null when the session is unavailable.</returns>
    public GameSnapshotResponse? BuildGameSnapshotForPlayer(
        Guid gameId,
        Guid playerId,
        SceneProjectionMode projectionMode = SceneProjectionMode.LayerSlice2D,
        int? activeZ = null)
    {
        var session = this.sessions.Values.FirstOrDefault(candidate => candidate.State.GameId == gameId);
        return session is null
            ? null
            : this.BuildGameSnapshot(session.State, projectionMode, activeZ, playerId);
    }

    /// <summary>Marks a player connection as active for shared-time voter eligibility.</summary>
    /// <param name="playerId">Connected player id.</param>
    public void NotifyPlayerConnected(Guid playerId)
    {
        if (playerId == Guid.Empty)
        {
            return;
        }

        this.offlinePlayers.TryRemove(playerId, out _);
        var transition = this.presenceTracker.MarkConnected(playerId);
        if (transition.WasDisconnected)
        {
            var gameId = this.FindGameIdForPlayer(playerId);
            if (gameId != Guid.Empty)
            {
                var lobby = this.FindLobbyForGame(gameId);
                this.AddGameSystemNotice(gameId, $"{this.GetPlayerDisplayName(playerId, lobby)} reconnected.");
            }
        }

        this.PublishPresenceChanged(playerId);
    }

    /// <summary>Marks a player disconnected, cancelling initiated votes and removing them from pending electorates.</summary>
    /// <param name="playerId">Disconnected player id.</param>
    public void NotifyPlayerDisconnected(Guid playerId)
    {
        if (playerId == Guid.Empty)
        {
            return;
        }

        this.offlinePlayers[playerId] = 1;
        var transition = this.presenceTracker.MarkDisconnected(playerId);
        Guid[] gameIds;
        lock (this.sharedTimeLock)
        {
            gameIds = this.pendingSharedTimeActions.Values
                .Where(action => action.Voters.Any(voter => voter.PlayerId == playerId) || action.InitiatorPlayerId == playerId)
                .Select(action => action.GameId)
                .Distinct()
                .ToArray();
        }

        foreach (var gameId in gameIds)
        {
            this.HandleSharedTimeParticipantUnavailable(gameId, playerId, notify: true);
        }

        if (transition.Previous != GamePresenceStatus.Disconnected)
        {
            var gameId = this.FindGameIdForPlayer(playerId);
            if (gameId != Guid.Empty)
            {
                var lobby = this.FindLobbyForGame(gameId);
                this.AddGameSystemNotice(gameId, $"{this.GetPlayerDisplayName(playerId, lobby)} disconnected. Their slot is held for 90 seconds.");
            }
        }

        this.PublishPresenceChanged(playerId);
    }

    /// <summary>Recomputes idle presence and publishes auto-Away transitions.</summary>
    /// <returns>Number of status transitions applied.</returns>
    public int RefreshPresenceStates()
    {
        var transitions = this.presenceTracker.RefreshStatuses();
        foreach (var (playerId, _) in transitions)
        {
            this.PublishPresenceChanged(playerId);
        }

        return transitions.Count;
    }

    /// <summary>Handles a lobby member whose rejoin grace expired.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="playerId">Expired player id.</param>
    public void NotifyLobbyMemberExpired(Guid lobbyId, Guid playerId)
    {
        if (!this.lobbyGameIds.TryGetValue(lobbyId, out var gameId))
        {
            return;
        }

        if (!this.sessionParticipants.TryGetValue(gameId, out var participants) ||
            !participants.TryRemove(playerId, out _))
        {
            return;
        }

        var lobby = this.Lobbies.GetLobby(lobbyId);
        this.AddGameSystemNotice(gameId, $"{this.GetPlayerDisplayName(playerId, lobby)}'s reconnection grace expired and they were removed from the session.");
        this.NotifyGameSnapshot(gameId);
    }

    /// <summary>Gets the current lobby state tailored for a specific member, or null if not found.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="playerId">Viewing player id.</param>
    /// <returns>Lobby state DTO or null.</returns>
    public LobbyStateMessage? GetLobbyStateForPlayer(Guid lobbyId, Guid playerId)
    {
        var lobby = this.Lobbies.GetLobby(lobbyId);
        if (lobby is null || !lobby.Members.Any(m => m.PlayerId == playerId))
        {
            return null;
        }

        return this.ToMessage(lobby, playerId);
    }

    /// <summary>Gets a running session by id.</summary>
    /// <param name="sessionId">Session id.</param>
    /// <returns>Session or null.</returns>
    public GameSession? GetSession(Guid sessionId)
        => this.sessions.TryGetValue(sessionId, out var session) ? session : null;

    /// <summary>Registers a started game session in the runtime registry.</summary>
    /// <param name="session">Session to register.</param>
    public void RegisterSession(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.AttachSessionEvents(session);
        this.sessions[session.SessionId] = session;
    }

    /// <summary>
    /// Flushes pending autosave work for the session containing the given player, if any.
    /// </summary>
    /// <param name="playerId">Disconnected or leaving player id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Save result, or null when the player has no active session.</returns>
    public async Task<SaveOperationResult?> FlushAutosaveForPlayerAsync(Guid playerId, CancellationToken cancellationToken = default)
    {
        var gameId = this.FindGameIdForPlayer(playerId);
        if (gameId == Guid.Empty)
        {
            return null;
        }

        var session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == gameId);
        return session is null ? null : await session.FlushAutosaveAsync(cancellationToken);
    }

    /// <summary>
    /// Dispatches a typed protocol message and returns the corresponding typed response/event,
    /// or a structured <see cref="LobbyErrorEvent"/> when validation fails.
    /// </summary>
    /// <param name="message">Protocol request DTO.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Protocol response/event DTO or null for unsupported messages.</returns>
    public async Task<object?> HandleAsync(object message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var activityPlayerId = GetRequestPlayerId(message);
        if (activityPlayerId != Guid.Empty && !IsReadOnlyPresenceRequest(message))
        {
            this.RecordPlayerActivity(activityPlayerId);
        }

        if (this.TryBuildPreDispatchRejection(message, out var rejection))
        {
            return rejection;
        }

        var response = message switch
        {
            CreateProfileRequest request => await this.HandleCreateProfileAsync(request, cancellationToken),
            CreationStartRequest request => this.HandleCreationStart(request),
            CreationChoiceRequest request => await this.HandleCreationChoiceAsync(request, cancellationToken),
            CreationCancelRequest request => this.HandleCreationCancel(request),
            PreviewCreationRequest request => this.HandleCreationPreview(request),
            CreationRollScoresRequest request => this.HandleCreationRollScores(request),
            CreationNameSuggestionsRequest request => this.HandleCreationNameSuggestions(request),
            CreationFinalizeRequest request => await this.HandleCreationFinalizeAsync(request, cancellationToken),
            AuthenticateProfileRequest request => await this.HandleAuthenticateProfileAsync(request, cancellationToken),
            UpdateDisplayNameRequest request => await this.HandleUpdateDisplayNameAsync(request, cancellationToken),
            SendFriendRequestMessage request => await this.HandleSendFriendRequestAsync(request, cancellationToken),
            RespondFriendRequestMessage request => await this.HandleRespondFriendRequestAsync(request, cancellationToken),
            RemoveFriendMessage request => await this.HandleRemoveFriendAsync(request, cancellationToken),
            BlockPlayerMessage request => await this.HandleBlockPlayerAsync(request, cancellationToken),
            ListFriendsRequest request => await this.HandleListFriendsAsync(request, cancellationToken),
            SearchProfilesRequest request => await this.HandleSearchProfilesAsync(request, cancellationToken),
            ListPendingFriendRequestsRequest request => await this.HandleListPendingFriendRequestsAsync(request, cancellationToken),
            CreateLobbyRequest request => this.HandleCreateLobby(request),
            JoinLobbyRequest request => this.HandleJoinLobby(request),
            ListPublicLobbiesRequest request => this.HandleListPublicLobbies(request),
            LeaveLobbyRequest request => this.HandleLeaveLobby(request),
            UpdateLobbySettingsRequest request => this.HandleUpdateLobbySettings(request),
            SetLobbyRoleRequest request => this.HandleSetLobbyRole(request),
            SetLobbyReadyRequest request => this.HandleSetLobbyReady(request),
            AssignLobbyCharacterRequest request => await this.HandleAssignLobbyCharacterAsync(request, cancellationToken),
            SetFollowTargetRequest request => this.HandleSetFollowTarget(request),
            PreviewProceduralWorldRequest request => this.HandlePreviewProceduralWorld(request),
            StartLobbyRequest request => this.HandleStartLobby(request),
            GetLobbyStateRequest request => this.HandleGetLobbyState(request),
            GetGameSnapshotRequest request => this.HandleGetGameSnapshot(request),
            PingRequest request => this.HandlePing(request),
            GameChatRequest request => await this.HandleGameChatAsync(request, cancellationToken),
            GetGameChatRequest request => this.HandleGetGameChat(request),
            SetPresenceRequest request => this.HandleSetPresence(request),
            ExplorationMoveRequest request => this.HandleExplorationMove(request),
            ExplorationSearchRequest request => this.HandleExplorationSearch(request),
            ExplorationHideRequest request => this.HandleExplorationHide(request),
            ExplorationDoorActionRequest request => this.HandleExplorationDoorAction(request),
            ExplorationDisarmTrapRequest request => this.HandleExplorationDisarmTrap(request),
            ExplorationRecoverStableRequest request => this.HandleExplorationRecoverStable(request),
            ExplorationRestRequest request => this.HandleExplorationRest(request),
            VoteSharedTimeActionRequest request => this.HandleVoteSharedTimeAction(request),
            CancelSharedTimeActionRequest request => this.HandleCancelSharedTimeAction(request),
            LeaveGameRequest request => await this.HandleLeaveGameAsync(request, cancellationToken),
            CombatAttackRequest request => this.HandleCombatAttack(request),
            CombatMoveRequest request => this.HandleCombatMove(request),
            CombatEndTurnRequest request => this.HandleCombatEndTurn(request),
            CombatSpecialActionRequest request => this.HandleCombatSpecialAction(request),
            CombatBonusActionRequest request => this.HandleCombatBonusAction(request),
            CombatCastSpellRequest request => this.HandleCombatCastSpell(request),
            CombatReadyRequest request => this.HandleCombatReady(request),
            CombatReactionRequest request => this.HandleCombatReaction(request),
            UseCharacterOptionRequest request => this.HandleUseCharacterOption(request),
            UseClassFeatureRequest request => this.HandleUseClassFeature(request),
            GetPickpocketOptionsRequest request => this.HandleGetPickpocketOptions(request),
            ExplorationPickpocketRequest request => this.HandleExplorationPickpocket(request),
            UseItemRequest request => this.HandleUseItem(request),
            PickupLootRequest request => this.HandlePickupLoot(request),
            GetLevelUpOptionsRequest request => this.HandleGetLevelUpOptions(request),
            PreviewLevelUpRequest request => this.HandlePreviewLevelUp(request),
            LevelUpCharacterRequest request => this.HandleLevelUpCharacter(request),
            GetCharacterDetailRequest request => this.HandleGetCharacterDetail(request),
            EquipInventoryItemRequest request => this.HandleEquipInventoryItem(request),
            UnequipInventoryItemRequest request => this.HandleUnequipInventoryItem(request),
            InsertIntoContainerRequest request => this.HandleInsertIntoContainer(request),
            ExtractFromContainerRequest request => this.HandleExtractFromContainer(request),
            PrepareSpellsRequest request => this.HandlePrepareSpells(request),
            AttuneInventoryItemRequest request => this.HandleAttuneInventoryItem(request),
            EndAttunementInventoryItemRequest request => this.HandleEndAttunementInventoryItem(request),
            DropInventoryItemRequest request => this.HandleDropInventoryItem(request),
            KickLobbyMemberRequest request => this.HandleKickLobbyMember(request),
            TransferLobbyHostRequest request => this.HandleTransferHost(request),
            InviteToLobbyRequest request => this.HandleInviteToLobby(request),
            LobbyChatRequest request => this.HandleLobbyChat(request),
            ListVaultCharactersRequest request => await this.HandleListVaultAsync(request, cancellationToken),
            DeleteVaultCharacterRequest request => await this.HandleDeleteVaultAsync(request, cancellationToken),
            CopyVaultCharacterRequest request => await this.HandleCopyVaultAsync(request, cancellationToken),
            ListRecoverableVaultCharactersRequest request => await this.HandleListRecoverableVaultCharactersAsync(request, cancellationToken),
            RecoverVaultCharacterRequest request => await this.HandleRecoverVaultCharacterAsync(request, cancellationToken),
            ImportVaultCharacterRequest request => await this.HandleImportVaultAsync(request, cancellationToken),
            SyncVaultCharacterRequest request => await this.HandleSyncVaultCharacterAsync(request, cancellationToken),
            StartCharacterRepairRequest request => await this.HandleStartCharacterRepairAsync(request, cancellationToken),
            SubmitCharacterRepairChoiceRequest request => await this.HandleSubmitCharacterRepairChoiceAsync(request, cancellationToken),
            ListContentPacksRequest request => this.HandleListContentPacks(request),
            ImportContentPackRequest request => this.HandleImportContentPack(request),
            UninstallContentPackRequest request => await this.HandleUninstallContentPackAsync(request, cancellationToken),
            ExportProceduralWorldRequest request => await this.HandleExportProceduralWorldAsync(request, cancellationToken),
            ValidateLoadOrderRequest request => this.HandleValidateLoadOrder(request),
            ListSavesRequest request => await this.HandleListSavesAsync(request, cancellationToken),
            SaveGameRequest request => await this.HandleSaveGameAsync(request, cancellationToken),
            LoadGameRequest request => await this.HandleLoadGameAsync(request, cancellationToken),
            DeleteSaveRequest request => await this.HandleDeleteSaveAsync(request, cancellationToken),
            ListOrphanedSavesRequest request => await this.HandleListOrphanedSavesAsync(request, cancellationToken),
            DeleteOrphanedSavesRequest request => await this.HandleDeleteOrphanedSavesAsync(request, cancellationToken),
            RenameSaveRequest request => await this.HandleRenameSaveAsync(request, cancellationToken),
            TagSaveRequest request => await this.HandleTagSaveAsync(request, cancellationToken),
            DuplicateSaveRequest request => await this.HandleDuplicateSaveAsync(request, cancellationToken),
            ExplorationTravelRequest request => this.HandleExplorationTravel(request),
            GetOverlandMapRequest request => this.HandleGetOverlandMap(request),
            GetRunDiagnosticsRequest request => this.HandleGetRunDiagnostics(request),
            OverlandTravelRequest request => this.HandleOverlandTravel(request),
            OverlandTravelPreviewRequest request => this.HandleOverlandTravelPreview(request),
            OverlandAbandonTravelRequest request => this.HandleOverlandAbandonTravel(request),
            OverlandExploreRequest request => this.HandleOverlandExplore(request),
            OverlandContinueTravelRequest request => this.HandleOverlandContinueTravel(request),
            OverlandEnterSiteRequest request => this.HandleOverlandEnterSite(request),
            OverlandDropInRequest request => this.HandleOverlandDropIn(request),
            OverlandLeaveToOverlandRequest request => this.HandleOverlandLeaveToOverland(request),
            StartDialogueRequest request => this.HandleStartDialogue(request),
            ChooseDialogueOptionRequest request => this.HandleChooseDialogueOption(request),
            GetQuestJournalRequest request => this.HandleGetQuestJournal(request),
            SetTrackedQuestRequest request => this.HandleSetTrackedQuest(request),
            DismissQuestRequest request => this.HandleDismissQuest(request),
            AbandonQuestRequest request => this.HandleAbandonQuest(request),
            GetMerchantInventoryRequest request => this.HandleGetMerchantInventory(request),
            MerchantTradeRequest request => this.HandleMerchantTrade(request),
            DismissActiveServiceRequest request => this.HandleDismissActiveService(request),
            UseToolRequest request => this.HandleUseTool(request),
            GetFactionsAndBountyRequest request => this.HandleGetFactionsAndBounty(request),
            _ => new LobbyErrorEvent { Code = "unsupported_message", Message = $"Unsupported message '{message.GetType().Name}'." },
        };
        return this.TailorSnapshotResponseForRequester(message, response);
    }

    private object? TailorSnapshotResponseForRequester(object request, object? response)
    {
        if (response is null)
        {
            return null;
        }

        var playerId = GetRequestPlayerId(request);
        if (playerId == Guid.Empty)
        {
            return response;
        }

        switch (response)
        {
            case GameActionResponse action:
                action.Snapshot = this.RebuildSnapshotForPlayer(action.Snapshot, playerId);
                return action;
            case GameCharacterManagementResponse management:
                management.Snapshot = this.RebuildSnapshotForPlayer(management.Snapshot, playerId);
                return management;
            case DialogueStateResponse dialogue when dialogue.Snapshot is not null:
                dialogue.Snapshot = this.RebuildSnapshotForPlayer(dialogue.Snapshot, playerId);
                return dialogue;
            case QuestJournalResponse quest when quest.Snapshot is not null:
                quest.Snapshot = this.RebuildSnapshotForPlayer(quest.Snapshot, playerId);
                return quest;
            case OverlandActionResponse overland when overland.Snapshot is not null:
                overland.Snapshot = this.RebuildSnapshotForPlayer(overland.Snapshot, playerId);
                return overland;
            case PickpocketActionResponse pickpocket when pickpocket.Snapshot is not null:
                pickpocket.Snapshot = this.RebuildSnapshotForPlayer(pickpocket.Snapshot, playerId);
                return pickpocket;
            default:
                return response;
        }
    }

    private GameSnapshotResponse RebuildSnapshotForPlayer(GameSnapshotResponse existing, Guid playerId)
    {
        if (existing.GameId == Guid.Empty)
        {
            return existing;
        }

        var session = this.sessions.Values.FirstOrDefault(candidate => candidate.State.GameId == existing.GameId);
        if (session is null)
        {
            return existing;
        }

        return this.BuildGameSnapshot(session.State, existing.ProjectionMode, existing.ActiveZ, playerId);
    }

    private GameSession? CreateSessionFromLobby(LobbyState lobby)
    {
        var session = this.sessionFactory?.Invoke(lobby);
        if (session is not null)
        {
            this.AttachSessionEvents(session);
            this.sessions[session.SessionId] = session;
            this.RegisterLobbyParticipants(session.State.GameId, lobby);
            return session;
        }

        if (!string.IsNullOrWhiteSpace(lobby.Settings.ResumeSaveId))
        {
            return this.CreateResumedSessionFromLobby(lobby);
        }

        // Resolve campaign & ordered mods into immutable per-session EffectiveGameContent.
        var worldCreation = lobby.Settings.EffectiveWorldCreation;
        var campaignId = worldCreation.CampaignId;
        if (string.IsNullOrWhiteSpace(campaignId) &&
            this.PackRegistry.GetPack(CoreProtectedContent.DefaultCampaignId) is not null)
        {
            campaignId = CoreProtectedContent.DefaultCampaignId;
        }

        var modPackIds = worldCreation.ModPackIds ?? Array.Empty<string>();
        var effectiveContent = this.Content;
        PackDescriptor? campaignPack = null;
        string fingerprint = this.Content.Version.Hash;

        if (this.PackRegistry.Packs.Count > 0)
        {
            var composed = this.PackRegistry.ResolveAndCompose(campaignId, modPackIds, validateDomainRules: false);
            if (!composed.Success || composed.Content is null)
            {
                return null;
            }

            effectiveContent = composed.Content;
            campaignPack = composed.AppliedPacks.FirstOrDefault(p => p.Kind == PackKind.Campaign);
            fingerprint = composed.LoadOrderFingerprint ?? effectiveContent.Version.Hash;
        }

        var active = new List<PartyMember>();
        var characters = new Dictionary<Guid, Character>();
        foreach (var player in lobby.Players)
        {
            if (player.StagedCharacterId is not { } vaultId)
            {
                return null;
            }

            var imported = this.Vault.ImportToCampaignAsync(player.PlayerId, vaultId, Guid.NewGuid()).GetAwaiter().GetResult();
            if (!imported.Success || imported.Character is null)
            {
                return null;
            }

            var character = imported.Character;
            characters[character.Id] = character;
            active.Add(new PartyMember(character.Id, player.PlayerId));
        }

        if (active.Count == 0)
        {
            return null;
        }

        var campaignMeta = campaignPack?.Manifest.Campaign;
        var isProcedural = campaignMeta?.WorldMode == WorldMode.Procedural;
        var preset = !string.IsNullOrWhiteSpace(worldCreation.WorldgenPresetId)
            ? campaignMeta?.WorldgenPresets?.FirstOrDefault(p => string.Equals(p.Id, worldCreation.WorldgenPresetId, StringComparison.OrdinalIgnoreCase))
            : null;
        var worldgenThemeId = worldCreation.WorldgenThemeId
            ?? preset?.ThemeId
            ?? campaignMeta?.WorldgenThemeIds?.FirstOrDefault();
        var worldSeed = worldCreation.WorldSeed
            ?? preset?.Seed
            ?? (isProcedural ? (ulong)Random.Shared.NextInt64(1, long.MaxValue) : (ulong?)null);
        var sessionRng = worldSeed.HasValue ? new RngState(worldSeed.Value, 0) : CreateRandomRng();
        var initialWorldState = SeedWorldState(effectiveContent, campaignMeta?.InitialWorldStateId);
        SessionWorldRuntime? proceduralRuntime = null;
        SessionWorldRuntime? authoredRuntime = null;
        var initialQuestFeedback = new List<string>();
        OverlandMap? proceduralMap = null;
        GameState state;
        string? startingSceneId;

        if (isProcedural)
        {
            if (string.IsNullOrWhiteSpace(worldgenThemeId) || !effectiveContent.WorldgenThemes.ContainsKey(worldgenThemeId))
            {
                worldgenThemeId = campaignMeta?.WorldgenThemeIds?.FirstOrDefault(id => effectiveContent.WorldgenThemes.ContainsKey(id))
                    ?? effectiveContent.WorldgenThemes.Keys.OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault();
            }

            if (string.IsNullOrWhiteSpace(worldgenThemeId) || !effectiveContent.WorldgenThemes.ContainsKey(worldgenThemeId))
            {
                return null;
            }

            var effectiveSeed = worldSeed!.Value;
            var baseOptions = worldCreation.GenerationOptions ?? WorldGenerationOptions.Default;
            var options = baseOptions with { Size = worldCreation.WorldSize };
            options = options.Normalize();
            var nameRegistry = new NameUniquenessRegistry();
            proceduralMap = OverlandGenerator.Generate(
                effectiveSeed,
                effectiveContent,
                worldgenThemeId,
                options,
                worldCreation.WorldgenPresetId,
                worldCreation.WorldName,
                nameRegistry);
            if (!string.IsNullOrWhiteSpace(worldCreation.StartingSiteId) &&
                proceduralMap.Sites.TryGetValue(worldCreation.StartingSiteId, out var chosenStart) &&
                chosenStart.IsSettlement)
            {
                proceduralMap = proceduralMap.WithStartingSite(chosenStart.SiteId);
            }

            var worldCivics = CivicsGenerator.GenerateWorldCivics(effectiveSeed, proceduralMap, effectiveContent, nameRegistry);
            proceduralRuntime = SessionWorldRuntime.CreateForProceduralWorld(effectiveContent, worldCivics, nameRegistry);
            proceduralRuntime.SetOverlandMap(proceduralMap);
            var startingSite = proceduralMap.GetStartingSite();
            var startingNaming = proceduralRuntime.CreateNamingContext(effectiveContent);
            var settlement = SettlementGenerator.GenerateForSite(proceduralMap, startingSite, effectiveContent, startingNaming).Value;
            _ = proceduralRuntime.GetOrGenerateSettlementCivics(startingSite, effectiveContent, isStartingSite: true);
            _ = proceduralRuntime.GetOrGenerateSettlementPopulace(
                startingSite,
                proceduralMap,
                effectiveContent,
                isStartingSite: true,
                settlement: settlement);
            effectiveContent = WithGeneratedScenes(effectiveContent, settlement.Scene);
            startingSceneId = settlement.Scene.Id;
            var proceduralState = OverlandTravelRules.InitializeOverlandState(
                proceduralMap,
                new ProceduralWorldState(
                    WorldSeed: effectiveSeed,
                    ThemeId: worldgenThemeId,
                    PresetId: worldCreation.WorldgenPresetId,
                    GenerationOptions: options,
                    StartingSiteId: proceduralMap.StartingSiteId));
            state = new GameState(
                Guid.NewGuid(),
                new Party(active.ToArray(), active.ToArray()),
                characters,
                GameClock.Zero,
                sessionRng,
                startingSceneId,
                WorldState: initialWorldState,
                Timestamp: DateTime.UtcNow,
                ProceduralWorld: proceduralState);
            var startingPositions = BuildPartyPositionsAround(settlement.Scene, active, settlement.SpawnPosition);
            var entered = ExplorationRules.EnterScene(state, effectiveContent, startingSceneId, startingPositions);
            state = entered.State;
        }
        else
        {
            startingSceneId = !string.IsNullOrWhiteSpace(lobby.Settings.SceneId)
                ? lobby.Settings.SceneId
                : campaignMeta?.StartingSceneId;
            state = new GameState(
                Guid.NewGuid(),
                new Party(active.ToArray(), active.ToArray()),
                characters,
                GameClock.Zero,
                sessionRng,
                startingSceneId,
                WorldState: initialWorldState,
                Timestamp: DateTime.UtcNow);
            if (!string.IsNullOrWhiteSpace(startingSceneId) && effectiveContent.Scenes.TryGetValue(startingSceneId, out var scene))
            {
                var freeCells = new List<GridPosition>();
                for (var y = 0; y < scene.Height; y++)
                {
                    for (var x = 0; x < scene.Width; x++)
                    {
                        if (!ExplorationRules.IsBlockingTerrain(scene, x, y))
                        {
                            freeCells.Add(new GridPosition(x, y));
                        }
                    }
                }

                var positions = new Dictionary<Guid, GridPosition>();
                for (var i = 0; i < active.Count && i < freeCells.Count; i++)
                {
                    positions[active[i].CharacterId] = freeCells[i];
                }

                var entered = ExplorationRules.EnterScene(state, effectiveContent, startingSceneId, positions);
                state = entered.State;
                var spawns = BuildEncounterSpawns(entered.Events, scene, positions);
                if (spawns.Count > 0)
                {
                    var combat = this.StartCombatWithSurprise(state, effectiveContent, spawns);
                    if (combat.Success)
                    {
                        state = ExplorationRules.ClearSpellPreparationWindows(state with { ActiveCombat = combat.Combat, Rng = combat.Rng });
                        state = this.RunAutomaticMonsterTurns(state, new List<string>());
                    }
                }
            }

            if (campaignMeta?.StartingQuestIds is { Count: > 0 } startingQuestIds)
            {
                authoredRuntime = SessionWorldRuntime.Create(effectiveContent);
                var questActor = active
                    .Select(member => characters.GetValueOrDefault(member.CharacterId))
                    .FirstOrDefault(character => character is not null);
                if (questActor is not null)
                {
                    foreach (var questId in startingQuestIds.Where(id => effectiveContent.Quests.ContainsKey(id)))
                    {
                        (state, questActor) = authoredRuntime.ApplyEffects(
                            new[] { new EffectAction(EffectKind.StartQuest, TargetId: questId) },
                            state,
                            questActor,
                            effectiveContent,
                            initialQuestFeedback);
                    }

                    if (!string.IsNullOrWhiteSpace(startingSceneId))
                    {
                        (state, questActor) = authoredRuntime.RecordSceneVisited(
                            startingSceneId,
                            state,
                            questActor,
                            effectiveContent,
                            initialQuestFeedback);
                    }
                }
            }
        }

        var hostPlayerId = lobby.Members.FirstOrDefault(m => m.IsHost)?.PlayerId;
        var created = new GameSession(
            Guid.NewGuid(),
            state,
            this.saveManager,
            state.GameId.ToString("N"),
            lobby.Settings.Name,
            autosaveInterval: this.AutoSaveInterval,
            contentFingerprint: fingerprint)
        {
            EffectiveContent = effectiveContent,
            CampaignId = campaignPack?.Id ?? campaignId,
            CampaignVersion = campaignPack?.Version,
            CampaignHash = campaignPack?.ComputedHash,
            ModPackIds = modPackIds.ToArray(),
            WorldgenThemeId = worldgenThemeId,
            WorldSeed = worldSeed,
            WorldgenPresetId = worldCreation.WorldgenPresetId,
            WorldName = proceduralMap?.WorldName,
            HostPlayerId = hostPlayerId,
            MilestoneLeveling = lobby.Settings.MilestoneLeveling,
            MulticlassingEnabled = lobby.Settings.MulticlassingEnabled,
            EncumbranceVariant = lobby.Settings.EncumbranceVariant,
            WeightlessCoins = lobby.Settings.WeightlessCoins,
        };
        if (proceduralRuntime is not null)
        {
            this.sessionWorlds[created.State.GameId] = proceduralRuntime;
        }
        else if (authoredRuntime is not null)
        {
            this.sessionWorlds[created.State.GameId] = authoredRuntime;
        }

        this.AttachRuntimePersistence(created);
        this.RecordSessionVaultProvenanceAsync(created, logLink: true).GetAwaiter().GetResult();
        _ = created.SaveAsync().GetAwaiter().GetResult();
        this.sessions[created.SessionId] = created;
        this.RegisterLobbyParticipants(created.State.GameId, lobby);
        foreach (var line in initialQuestFeedback)
        {
            this.AppendSessionLog(created.State.GameId, line);
        }

        return created;
    }

    private static GameContent WithGeneratedScenes(GameContent content, params SceneDefinition[] scenes)
    {
        var merged = new Dictionary<string, SceneDefinition>(content.Scenes, StringComparer.OrdinalIgnoreCase);
        foreach (var scene in scenes)
        {
            merged[scene.Id] = scene;
        }

        return content with { Scenes = merged };
    }

    private static Dictionary<Guid, GridPosition> BuildPartyPositionsAround(
        SceneDefinition scene,
        IReadOnlyList<PartyMember> active,
        GridPosition preferred)
    {
        var used = new HashSet<GridPosition>();
        var positions = new Dictionary<Guid, GridPosition>();
        if (active.Count == 0)
        {
            return positions;
        }

        var preferredFree = !ExplorationRules.IsBlockingTerrain(scene, preferred.X, preferred.Y, preferred.Z);
        var freeCells = new List<GridPosition>();
        for (var y = 0; y < scene.Height; y++)
        {
            for (var x = 0; x < scene.Width; x++)
            {
                if (!ExplorationRules.IsBlockingTerrain(scene, x, y, preferred.Z))
                {
                    freeCells.Add(new GridPosition(x, y, preferred.Z));
                }
            }
        }

        var ordered = freeCells
            .OrderBy(cell => Math.Max(Math.Abs(cell.X - preferred.X), Math.Abs(cell.Y - preferred.Y)))
            .ThenBy(cell => cell.Y)
            .ThenBy(cell => cell.X)
            .ToList();
        if (preferredFree)
        {
            positions[active[0].CharacterId] = preferred;
            used.Add(preferred);
            ordered.Remove(preferred);
        }

        var next = 0;
        for (var i = positions.Count; i < active.Count; i++)
        {
            if (next < ordered.Count)
            {
                while (next < ordered.Count && used.Contains(ordered[next]))
                {
                    next++;
                }

                if (next < ordered.Count)
                {
                    positions[active[i].CharacterId] = ordered[next];
                    used.Add(ordered[next]);
                    next++;
                    continue;
                }
            }

            positions[active[i].CharacterId] = preferred;
        }

        return positions;
    }

    internal CombatStartResult StartCombatWithSurprise(
        GameState state,
        GameContent content,
        IReadOnlyList<MonsterSpawn> spawns)
    {
        var scene = !string.IsNullOrWhiteSpace(state.CurrentSceneId) && content.Scenes.TryGetValue(state.CurrentSceneId, out var foundScene)
            ? foundScene
            : null;
        var determination = StealthRules.DetermineSurprise(state, content, scene, spawns);
        var adjustedSpawns = spawns
            .Select((spawn, index) => spawn with
            {
                Surprised = spawn.Surprised ?? (index < determination.MonsterSurprised.Count && determination.MonsterSurprised[index]),
            })
            .ToArray();
        return CombatRules.StartCombat(state, content, adjustedSpawns, determination.PlayerSurprised);
    }

    private static List<MonsterSpawn> BuildEncounterSpawns(
        IReadOnlyList<ExplorationEvent>? events,
        SceneDefinition scene,
        IReadOnlyDictionary<Guid, GridPosition> partyPositions)
    {
        var spawns = new List<MonsterSpawn>();
        if (events is null)
        {
            return spawns;
        }

        var used = partyPositions.Values.ToHashSet();
        var origin = partyPositions.Values.FirstOrDefault();
        var freeCells = new List<GridPosition>();
        for (var y = 0; y < scene.Height; y++)
        {
            for (var x = 0; x < scene.Width; x++)
            {
                var cell = new GridPosition(x, y);
                if (!ExplorationRules.IsBlockingTerrain(scene, x, y) && !used.Contains(cell))
                {
                    freeCells.Add(cell);
                }
            }
        }

        var orderedCells = freeCells
            .OrderBy(cell => Math.Max(Math.Abs(cell.X - origin.X), Math.Abs(cell.Y - origin.Y)))
            .ToList();
        foreach (var encounter in events.Where(ev => ev.Kind == "encounter_rolled" && !string.IsNullOrWhiteSpace(ev.SubjectId)))
        {
            var count = 1;
            if (!string.IsNullOrWhiteSpace(encounter.Message))
            {
                var prefix = encounter.Message.Split('x')[0];
                _ = int.TryParse(prefix, out count);
            }

            for (var i = 0; i < Math.Max(1, count) && orderedCells.Count > 0; i++)
            {
                var cell = orderedCells[0];
                orderedCells.RemoveAt(0);
                spawns.Add(new MonsterSpawn(encounter.SubjectId!, cell));
            }
        }

        return spawns;
    }

    private static RngState CreateRandomRng()
    {
        var bytes = RandomNumberGenerator.GetBytes(sizeof(ulong));
        return RngState.Create(BitConverter.ToUInt64(bytes, 0));
    }

    private object HandleCreationStart(CreationStartRequest request)
    {
        var draft = CharacterCreationRules.CreateDraft(request.PlayerId);
        this.creationDrafts[request.PlayerId] = draft;
        return this.BuildCreationStepResponse(request.PlayerId, draft);
    }

    private async Task<object> HandleCreationChoiceAsync(CreationChoiceRequest request, CancellationToken cancellationToken)
    {
        if (!this.creationDrafts.TryGetValue(request.PlayerId, out var draft))
        {
            return new CreationErrorResponse { Code = "no_active_creation", Message = "No active character creation draft." };
        }

        var choice = CreationPreviewMapper.ToChoice(request);
        var applied = CharacterCreationRules.ApplyChoice(draft, choice, this.Content, this.rng);
        this.rng = applied.Rng;
        if (!applied.Success)
        {
            return new CreationErrorResponse
            {
                Code = applied.Error?.Code ?? "invalid_selection",
                Message = applied.Error?.Message ?? "Invalid creation choice.",
            };
        }

        this.creationDrafts[request.PlayerId] = applied.State;
        return this.BuildCreationStepResponse(request.PlayerId, applied.State);
    }

    private object HandleCreationPreview(PreviewCreationRequest request)
    {
        if (!this.creationDrafts.TryGetValue(request.PlayerId, out var draft))
        {
            return new PreviewCreationResponse { Success = false, Code = "no_active_creation", Message = "No active character creation draft." };
        }

        var state = draft;
        if (request.Choice is not null)
        {
            var candidate = CreationPreviewMapper.ToChoice(request.Choice);
            var applied = CharacterCreationRules.ApplyChoice(draft, candidate, this.Content, this.rng);
            if (!applied.Success)
            {
                return new PreviewCreationResponse
                {
                    Success = false,
                    Code = applied.Error?.Code ?? "invalid_selection",
                    Message = applied.Error?.Message ?? "Invalid creation choice.",
                };
            }

            state = applied.State;
        }

        return new PreviewCreationResponse
        {
            Success = true,
            Preview = CreationPreviewMapper.ToMessage(CharacterCreationRules.BuildPreview(state, this.Content)),
        };
    }

    private object HandleCreationRollScores(CreationRollScoresRequest request)
    {
        if (!this.creationDrafts.TryGetValue(request.PlayerId, out var draft))
        {
            return new CreationRollScoresResponse { Success = false, Code = "no_active_creation", Message = "No active character creation draft." };
        }

        if (draft.CurrentStep != CreationStep.AbilityScores)
        {
            return new CreationRollScoresResponse { Success = false, Code = "invalid_step", Message = "Ability score rolling is only available during ability score selection." };
        }

        var rolled = CharacterCreationRules.RollAbilityScores(this.rng);
        this.rng = rolled.Rng;
        return new CreationRollScoresResponse
        {
            Success = true,
            Scores = rolled.Scores.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value),
        };
    }

    private object HandleCreationNameSuggestions(CreationNameSuggestionsRequest request)
    {
        if (!this.creationDrafts.TryGetValue(request.PlayerId, out var draft))
        {
            return new CreationNameSuggestionsResponse { Success = false, Code = "no_active_creation", Message = "No active character creation draft." };
        }

        var namingContent = this.ResolveCreationNamingContent();
        var (seedValue, nextRng) = this.rng.NextInt(0, int.MaxValue);
        this.rng = nextRng;
        var names = CreationPreviewMapper.SuggestNames(draft, namingContent, 6, (ulong)(uint)seedValue);
        return new CreationNameSuggestionsResponse { Success = true, Names = names };
    }

    private GameContent ResolveCreationNamingContent()
    {
        if (this.PackRegistry.Packs.Count > 0)
        {
            var campaignPacks = this.PackRegistry.Packs
                .Where(pack => pack.Kind == PackKind.Campaign)
                .ToArray();
            var preferred = campaignPacks.FirstOrDefault(pack =>
                    pack.Manifest.Campaign?.Tags?.Any(tag => string.Equals(tag, "tutorial", StringComparison.OrdinalIgnoreCase)) != true)
                ?? campaignPacks.FirstOrDefault();
            if (preferred is not null)
            {
                var composed = this.PackRegistry.ResolveAndCompose(preferred.Id, Array.Empty<string>(), validateDomainRules: false);
                if (composed.Success && composed.Content is not null)
                {
                    return composed.Content;
                }
            }
        }

        return this.Content;
    }

    private async Task<object> HandleCreationFinalizeAsync(CreationFinalizeRequest request, CancellationToken cancellationToken)
    {
        if (!this.creationDrafts.TryGetValue(request.PlayerId, out var draft))
        {
            return new CreationErrorResponse { Code = "no_active_creation", Message = "No active character creation draft." };
        }

        if (!draft.IsReadyToComplete || draft.CurrentStep != CreationStep.Review || string.IsNullOrWhiteSpace(draft.CharacterName))
        {
            return new CreationErrorResponse { Code = "review_required", Message = "Complete the review step before creating the character." };
        }

        var completed = CharacterCreationRules.Complete(draft, this.Content, this.rng, Guid.NewGuid());
        if (!completed.Success || completed.Character is null || completed.Sheet is null)
        {
            return new CreationErrorResponse
            {
                Code = completed.Error?.Code ?? "completion_failed",
                Message = completed.Error?.Message ?? "Creation could not be completed.",
            };
        }

        var stored = await this.Vault.CreateAsync(request.PlayerId, completed.Character, cancellationToken);
        if (!stored.Success || stored.Character is null || stored.Summary is null)
        {
            return new CreationErrorResponse
            {
                Code = stored.Code.ToString().ToLowerInvariant(),
                Message = stored.Error ?? "Could not store created character in vault.",
            };
        }

        this.creationDrafts.Remove(request.PlayerId);
        return BuildCreatedMessage(completed.Sheet, stored.Character);
    }

    private object HandleCreationCancel(CreationCancelRequest request)
    {
        this.creationDrafts.Remove(request.PlayerId);
        return new CreationCancelledMessage { PlayerId = request.PlayerId };
    }

    private CreationStepResponse BuildCreationStepResponse(Guid playerId, CreationState state)
    {
        var options = CharacterCreationRules.GetStepOptions(state, this.Content);
        return new CreationStepResponse
        {
            PlayerId = playerId,
            Step = (int)options.Step,
            StepNumber = options.StepNumber,
            StepName = options.StepName,
            Options = options.Options.Select(o => new CreationOptionMessage
            {
                Id = o.Id,
                Label = o.Label,
                Description = o.Description,
                Metadata = o.Metadata is null ? null : new Dictionary<string, string>(o.Metadata),
            }).ToArray(),
            CompletedSteps = options.CompletedSteps.Select(s => (int)s).ToArray(),
            IsComplete = state.IsReadyToComplete,
            Prompt = options.Prompt,
            MinSelections = options.MinSelections,
            MaxSelections = options.MaxSelections,
            Metadata = options.Metadata is null ? null : new Dictionary<string, string>(options.Metadata),
            Preview = CreationPreviewMapper.ToMessage(CharacterCreationRules.BuildPreview(state, this.Content)),
        };
    }

    private static CharacterCreatedMessage BuildCreatedMessage(CharacterSheet sheet, Character character)
    {
        var abilities = new Dictionary<string, int>
        {
            [nameof(Ability.Strength)] = sheet.AbilityScores.Strength,
            [nameof(Ability.Dexterity)] = sheet.AbilityScores.Dexterity,
            [nameof(Ability.Constitution)] = sheet.AbilityScores.Constitution,
            [nameof(Ability.Intelligence)] = sheet.AbilityScores.Intelligence,
            [nameof(Ability.Wisdom)] = sheet.AbilityScores.Wisdom,
            [nameof(Ability.Charisma)] = sheet.AbilityScores.Charisma,
        };
        return new CharacterCreatedMessage
        {
            CharacterId = sheet.CharacterId,
            OwnerId = sheet.OwnerId,
            Name = sheet.Name,
            Level = sheet.Level,
            ClassId = sheet.ClassId,
            SpeciesId = sheet.SpeciesId,
            LineageId = sheet.LineageId,
            BackgroundId = sheet.BackgroundId,
            AbilityScores = abilities,
            HitDie = sheet.HitDie ?? 0,
            MaxHp = sheet.MaxHp,
            CurrentHp = sheet.CurrentHp,
            ProficiencyBonus = sheet.ProficiencyBonus,
            ArmorClass = sheet.ArmorClass ?? 10,
            Initiative = sheet.Initiative ?? 0,
            SpellSaveDC = sheet.SpellSaveDC,
            SpellAttackBonus = sheet.SpellAttackBonus,
            SpellSlots = sheet.SpellSlots is null ? null : new Dictionary<int, int>(sheet.SpellSlots),
            Cantrips = sheet.Cantrips?.ToArray(),
            PreparedSpells = sheet.PreparedSpells?.ToArray(),
            Spellbook = sheet.Spellbook?.ToArray(),
            EquipmentItemIds = sheet.EquipmentItemIds?.ToArray() ?? Array.Empty<string>(),
            CurrencyCopper = sheet.CurrencyCopper ?? 0,
            FeatureIds = sheet.FeatureIds?.ToArray() ?? Array.Empty<string>(),
            TraitIds = sheet.TraitIds?.ToArray() ?? Array.Empty<string>(),
            FeatIds = character.Progression.FeatIds.ToArray(),
        };
    }

    private async Task<object> HandleCreateProfileAsync(CreateProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await this.Social.CreateProfileAsync(request.Username, request.Password, request.Avatar, request.Color, cancellationToken);
        if (!result.Success || result.Profile is null)
        {
            return Error(result.ErrorCode ?? "invalid_profile", result.Error);
        }

        return new CreateProfileResponse
        {
            PlayerId = result.Profile.PlayerId,
            Username = result.Profile.Username,
            DisplayName = result.Profile.DisplayName,
            FriendTag = result.Profile.FriendTag,
        };
    }

    private async Task<object> HandleAuthenticateProfileAsync(AuthenticateProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await this.Social.AuthenticateAsync(request.Username, request.Password, cancellationToken);
        if (!result.Success || result.Profile is null)
        {
            return Error(result.ErrorCode ?? "invalid_credentials", result.Error);
        }

        return new ProfileAuthenticatedResponse
        {
            PlayerId = result.Profile.PlayerId,
            Username = result.Profile.Username,
            DisplayName = result.Profile.DisplayName,
            FriendTag = result.Profile.FriendTag,
        };
    }

    private async Task<object> HandleUpdateDisplayNameAsync(UpdateDisplayNameRequest request, CancellationToken cancellationToken)
    {
        var result = await this.Social.UpdateDisplayNameAsync(request.PlayerId, request.DisplayName, cancellationToken);
        if (!result.Success || result.Profile is null)
        {
            return new UpdateDisplayNameResponse
            {
                Success = false,
                DisplayName = string.Empty,
                Message = result.Error ?? "Could not update display name.",
            };
        }

        var profile = result.Profile;
        return new UpdateDisplayNameResponse
        {
            Success = true,
            DisplayName = profile.DisplayName,
            Message = $"Display name updated to '{profile.DisplayName}'. Future lobbies and chats will use it (username and friend tag unchanged).",
            Username = profile.Username,
            FriendTag = profile.FriendTag,
        };
    }

    private async Task<object> HandleSendFriendRequestAsync(SendFriendRequestMessage request, CancellationToken cancellationToken)
    {
        var result = await this.Social.SendFriendRequestAsync(request.PlayerId, request.TargetPlayerId, cancellationToken);
        return result.Success
            ? new FriendRequestReceivedEvent { FromPlayerId = request.PlayerId, ToPlayerId = request.TargetPlayerId, CreatedAtTicks = DateTime.UtcNow.Ticks }
            : Error(result.ErrorCode ?? "friend_error", result.Error);
    }

    private async Task<object> HandleRespondFriendRequestAsync(RespondFriendRequestMessage request, CancellationToken cancellationToken)
    {
        var result = await this.Social.RespondToFriendRequestAsync(request.PlayerId, request.FromPlayerId, request.Accept, cancellationToken);
        return result.Success
            ? await this.BuildFriendListAsync(request.PlayerId, cancellationToken)
            : Error(result.ErrorCode ?? "friend_error", result.Error);
    }

    private async Task<object> HandleRemoveFriendAsync(RemoveFriendMessage request, CancellationToken cancellationToken)
    {
        await this.Social.RemoveFriendAsync(request.PlayerId, request.FriendId, cancellationToken);
        return await this.BuildFriendListAsync(request.PlayerId, cancellationToken);
    }

    private async Task<object> HandleBlockPlayerAsync(BlockPlayerMessage request, CancellationToken cancellationToken)
    {
        var result = await this.Social.BlockPlayerAsync(request.PlayerId, request.TargetPlayerId, cancellationToken);
        return result.Success
            ? await this.BuildFriendListAsync(request.PlayerId, cancellationToken)
            : Error(result.ErrorCode ?? "social_error", result.Error);
    }

    private async Task<object> HandleListFriendsAsync(ListFriendsRequest request, CancellationToken cancellationToken)
        => await this.BuildFriendListAsync(request.PlayerId, cancellationToken);

    private async Task<object> HandleSearchProfilesAsync(SearchProfilesRequest request, CancellationToken cancellationToken)
    {
        var query = (request.Query ?? string.Empty).Trim();
        if (query.Length == 0)
        {
            return new ProfileSearchResponse { PlayerId = request.PlayerId };
        }

        if (query.Length > 64)
        {
            query = query[..64];
        }

        var profiles = await this.Social.FindProfilesAsync(query, cancellationToken);
        return new ProfileSearchResponse
        {
            PlayerId = request.PlayerId,
            Results = profiles
                .Where(profile => profile.PlayerId != request.PlayerId)
                .Select(profile => new ProfileSearchResultMessage
                {
                    PlayerId = profile.PlayerId,
                    DisplayName = profile.DisplayName,
                    FriendTag = profile.FriendTag,
                })
                .ToArray(),
        };
    }

    private async Task<object> HandleListPendingFriendRequestsAsync(ListPendingFriendRequestsRequest request, CancellationToken cancellationToken)
    {
        var requests = await this.Social.ListFriendRequestsAsync(request.PlayerId, cancellationToken);
        var incoming = new List<PendingFriendRequestMessage>();
        foreach (var pending in requests.Where(r => r.ToPlayerId == request.PlayerId))
        {
            var profile = await this.Social.GetProfileAsync(pending.FromPlayerId, cancellationToken);
            incoming.Add(new PendingFriendRequestMessage
            {
                FromPlayerId = pending.FromPlayerId,
                DisplayName = profile?.DisplayName ?? "Unknown player",
                FriendTag = profile?.FriendTag ?? string.Empty,
                CreatedAtTicks = pending.CreatedAtUtc.Ticks,
            });
        }

        return new PendingFriendRequestsResponse
        {
            PlayerId = request.PlayerId,
            Requests = incoming.ToArray(),
        };
    }

    private async Task<FriendListUpdatedEvent> BuildFriendListAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var friends = await this.Social.ListFriendsAsync(playerId, cancellationToken);
        var presence = (await this.Social.GetFriendPresencesAsync(playerId, cancellationToken))
            .ToDictionary(p => p.PlayerId, p => (int)p.Status);
        return new FriendListUpdatedEvent
        {
            PlayerId = playerId,
            Friends = friends.Select(f => new FriendProfileMessage
            {
                PlayerId = f.PlayerId,
                DisplayName = f.DisplayName,
                FriendTag = f.FriendTag,
                Presence = presence.GetValueOrDefault(f.PlayerId, 0),
            }).ToArray(),
        };
    }

    private object HandleCreateLobby(CreateLobbyRequest request)
    {
        var result = this.Lobbies.CreateLobby(request.PlayerId, request.DisplayName, ToDomainSettings(request.Settings));
        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private object HandleJoinLobby(JoinLobbyRequest request)
    {
        var role = (LobbyRole)request.Role;
        var result = request.LobbyId is { } lobbyId && lobbyId != Guid.Empty
            ? this.Lobbies.JoinLobby(lobbyId, request.PlayerId, request.DisplayName, role, request.Password)
            : this.Lobbies.JoinLobbyByCode(request.JoinCode ?? string.Empty, request.PlayerId, request.DisplayName, role, request.Password);
        if (result.Success && result.Lobby is not null &&
            result.Lobby.Status == LobbyStatus.InGame &&
            this.lobbyGameIds.TryGetValue(result.Lobby.LobbyId, out var gameId) &&
            this.sessionParticipants.TryGetValue(gameId, out var participants))
        {
            if (role == LobbyRole.Spectator)
            {
                participants[request.PlayerId] = SessionParticipantRole.Spectator;
            }
            else if (role == LobbyRole.LobbyOnly)
            {
                participants.TryRemove(request.PlayerId, out _);
            }

            var member = result.Lobby.Members.FirstOrDefault(candidate => candidate.PlayerId == request.PlayerId);
            if (member is not null)
            {
                this.AddGameSystemNotice(gameId, $"{member.DisplayName} joined the session as {(member.Role == LobbyRole.Spectator ? "Spectator" : member.Role.ToString())}.");
                this.NotifyGameSnapshot(gameId);
            }
        }

        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby, request.PlayerId) }
            : Error(result.ErrorCode ?? "join_rejected", result.Error);
    }

    private object HandleListPublicLobbies(ListPublicLobbiesRequest request)
    {
        var lobbies = this.Lobbies.ListPublicLobbies();
        return new PublicLobbyListResponse
        {
            PlayerId = request.PlayerId,
            Lobbies = lobbies.Select(lobby => new PublicLobbySummaryMessage
            {
                LobbyId = lobby.LobbyId,
                JoinCode = lobby.JoinCode,
                Name = lobby.Name,
                Visibility = (int)lobby.Visibility,
                Status = (int)lobby.Status,
                PlayerCount = lobby.Players,
                MaxPlayers = lobby.MaxPlayers,
                SpectatorCount = lobby.Spectators,
                MaxSpectators = lobby.MaxSpectators,
            }).ToArray(),
        };
    }

    private object HandleLeaveLobby(LeaveLobbyRequest request)
    {
        var result = this.Lobbies.LeaveLobby(request.LobbyId, request.PlayerId);
        if (!result.Success)
        {
            return Error(result.ErrorCode ?? "lobby_error", result.Error);
        }

        return result.Lobby is null
            ? new LobbyClosedEvent { LobbyId = request.LobbyId }
            : new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) };
    }

    private object HandleUpdateLobbySettings(UpdateLobbySettingsRequest request)
    {
        var result = this.Lobbies.UpdateSettings(request.LobbyId, request.PlayerId, ToDomainSettings(request.Settings));
        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private object HandleSetLobbyRole(SetLobbyRoleRequest request)
    {
        var result = this.Lobbies.SetRole(request.LobbyId, request.PlayerId, request.TargetPlayerId, (LobbyRole)request.Role);
        if (result.Success && result.Lobby is not null && result.Lobby.Status == LobbyStatus.InGame)
        {
            var target = result.Lobby.Members.FirstOrDefault(m => m.PlayerId == request.TargetPlayerId);
            if (target?.Role == LobbyRole.Spectator &&
                this.lobbyGameIds.TryGetValue(result.Lobby.LobbyId, out var gameId) &&
                this.sessionParticipants.TryGetValue(gameId, out var participants))
            {
                participants[target.PlayerId] = SessionParticipantRole.Spectator;
            }
        }

        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private object HandleSetLobbyReady(SetLobbyReadyRequest request)
    {
        var result = this.Lobbies.SetReady(request.LobbyId, request.PlayerId, request.Ready);
        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private async Task<object> HandleAssignLobbyCharacterAsync(AssignLobbyCharacterRequest request, CancellationToken cancellationToken)
    {
        if (request.CharacterId is { } characterId)
        {
            var vaultCheck = await this.Vault.GetAsync(request.TargetPlayerId, characterId, cancellationToken: cancellationToken);
            if (vaultCheck.Success && vaultCheck.Character is not null && vaultCheck.Summary is not null)
            {
                var audit = CharacterAuditRules.Audit(vaultCheck.Character, this.Content);
                if (audit.NeedsPlayerInput)
                {
                    return Error(
                        "character_incomplete",
                        $"Character '{vaultCheck.Character.Name}' is missing required fields ({audit.MissingChoices.Count} choice(s) needed). Repair the character before staging.");
                }

                if (audit.HasDeterministicRepairs)
                {
                    var repaired = CharacterAuditRules.ApplyDeterministicRepairs(vaultCheck.Character, this.Content);
                    await this.Vault.SyncFromCampaignAsync(
                        request.TargetPlayerId,
                        characterId,
                        repaired,
                        vaultCheck.Summary.CurrentVersion,
                        cancellationToken: cancellationToken);
                }

                // Validate Vault character against the lobby's active Campaign & Mod stack.
                var lobbyForCheck = this.Lobbies.GetLobby(request.LobbyId);
                if (lobbyForCheck is not null && this.PackRegistry.Packs.Count > 0)
                {
                    var activeWorld = lobbyForCheck.Settings.EffectiveWorldCreation;
                    var activeCampaignId = activeWorld.CampaignId ?? CoreProtectedContent.DefaultCampaignId;
                    var activeMods = activeWorld.ModPackIds ?? Array.Empty<string>();
                    var composed = this.PackRegistry.ResolveAndCompose(activeCampaignId, activeMods, validateDomainRules: false);
                    if (composed.Success && composed.Content is not null)
                    {
                        var activePackIds = composed.AppliedPacks.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
                        var campaignMeta = composed.AppliedPacks.FirstOrDefault(p => p.Kind == PackKind.Campaign)?.Manifest.Campaign;
                        var compatErrors = await this.Vault.ValidateForLobbyAsync(
                            request.TargetPlayerId,
                            characterId,
                            composed.Content,
                            activePackIds,
                            campaignMeta,
                            cancellationToken);
                        if (compatErrors.Count > 0)
                        {
                            return Error("vault_character_incompatible", string.Join("; ", compatErrors));
                        }
                    }
                }
            }
        }

        var result = this.Lobbies.AssignCharacter(request.LobbyId, request.PlayerId, request.TargetPlayerId, request.CharacterId);
        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private async Task<object> HandleStartCharacterRepairAsync(StartCharacterRepairRequest request, CancellationToken cancellationToken)
    {
        Character targetCharacter;
        var baseVersion = 0;
        if (request.GameId is { } gameId)
        {
            if (!this.sessions.TryGetValue(gameId, out var session))
            {
                return Error("session_not_found", $"Game session '{gameId}' was not found.");
            }

            if (!session.State.Characters.TryGetValue(request.VaultCharacterId, out var sessionChar))
            {
                return Error("character_not_found", $"Character '{request.VaultCharacterId}' was not found in session.");
            }

            targetCharacter = sessionChar;
        }
        else
        {
            var loaded = await this.Vault.GetAsync(request.PlayerId, request.VaultCharacterId, cancellationToken: cancellationToken);
            if (!loaded.Success || loaded.Character is null || loaded.Summary is null)
            {
                return Error("vault_not_found", loaded.Error ?? "Vault character was not found.");
            }

            targetCharacter = loaded.Character;
            baseVersion = loaded.Summary.CurrentVersion;
        }

        var initialAudit = CharacterAuditRules.Audit(targetCharacter, this.Content);
        var autoSummaries = initialAudit.DeterministicRepairSummaries.ToArray();
        var repaired = initialAudit.HasDeterministicRepairs
            ? CharacterAuditRules.ApplyDeterministicRepairs(targetCharacter, this.Content)
            : targetCharacter;
        var postAudit = CharacterAuditRules.Audit(repaired, this.Content);

        if (postAudit.IsComplete)
        {
            if (initialAudit.HasDeterministicRepairs)
            {
                if (request.GameId is { } gid && this.sessions.TryGetValue(gid, out var session))
                {
                    await this.UpdateSessionCharacterAsync(session, repaired, cancellationToken);
                }
                else
                {
                    await this.Vault.SyncFromCampaignAsync(
                        request.PlayerId,
                        request.VaultCharacterId,
                        repaired,
                        baseVersion,
                        cancellationToken: cancellationToken);
                }
            }

            this.repairDrafts.Remove((request.PlayerId, request.VaultCharacterId));
            return new CharacterRepairStepResponse
            {
                VaultCharacterId = request.VaultCharacterId,
                CharacterName = repaired.Name,
                IsComplete = true,
                AutoAppliedSummaries = autoSummaries,
                RemainingChoices = 0,
                Options = Array.Empty<CreationOptionMessage>(),
            };
        }

        this.repairDrafts[(request.PlayerId, request.VaultCharacterId)] = (repaired, baseVersion, autoSummaries);
        return BuildRepairStepResponse(request.VaultCharacterId, repaired.Name, postAudit, autoSummaries);
    }

    private async Task<object> HandleSubmitCharacterRepairChoiceAsync(SubmitCharacterRepairChoiceRequest request, CancellationToken cancellationToken)
    {
        var key = (request.PlayerId, request.VaultCharacterId);
        if (!this.repairDrafts.TryGetValue(key, out var entry))
        {
            if (request.GameId is { } gameId &&
                this.sessions.TryGetValue(gameId, out var session) &&
                session.State.Characters.TryGetValue(request.VaultCharacterId, out var sessionChar))
            {
                var initialAudit = CharacterAuditRules.Audit(sessionChar, this.Content);
                entry = (
                    CharacterAuditRules.ApplyDeterministicRepairs(sessionChar, this.Content),
                    0,
                    initialAudit.DeterministicRepairSummaries.ToArray());
            }
            else
            {
                var loaded = await this.Vault.GetAsync(request.PlayerId, request.VaultCharacterId, cancellationToken: cancellationToken);
                if (!loaded.Success || loaded.Character is null || loaded.Summary is null)
                {
                    return Error("vault_not_found", loaded.Error ?? "Vault character was not found.");
                }

                var initialAudit = CharacterAuditRules.Audit(loaded.Character, this.Content);
                entry = (
                    CharacterAuditRules.ApplyDeterministicRepairs(loaded.Character, this.Content),
                    loaded.Summary.CurrentVersion,
                    initialAudit.DeterministicRepairSummaries.ToArray());
            }
        }

        var result = CharacterAuditRules.ApplyRepairChoice(
            entry.Draft,
            request.ChoiceKey,
            request.Ids ?? Array.Empty<string>(),
            this.Content);
        if (!result.Success)
        {
            return Error(result.ErrorCode ?? "invalid_selection", result.ErrorMessage ?? "Invalid repair choice.");
        }

        if (result.Audit.IsComplete)
        {
            if (request.GameId is { } gid && this.sessions.TryGetValue(gid, out var session))
            {
                await this.UpdateSessionCharacterAsync(session, result.Character, cancellationToken);
            }
            else
            {
                var sync = await this.Vault.SyncFromCampaignAsync(
                    request.PlayerId,
                    request.VaultCharacterId,
                    result.Character,
                    entry.BaseVersion,
                    cancellationToken: cancellationToken);
                if (!sync.Success)
                {
                    return Error("vault_sync_failed", sync.Error ?? "Failed to save repaired character.");
                }
            }

            this.repairDrafts.Remove(key);
            return new CharacterRepairStepResponse
            {
                VaultCharacterId = request.VaultCharacterId,
                CharacterName = result.Character.Name,
                IsComplete = true,
                AutoAppliedSummaries = entry.AutoSummaries,
                RemainingChoices = 0,
                Options = Array.Empty<CreationOptionMessage>(),
            };
        }

        this.repairDrafts[key] = (result.Character, entry.BaseVersion, entry.AutoSummaries);
        return BuildRepairStepResponse(request.VaultCharacterId, result.Character.Name, result.Audit, Array.Empty<string>());
    }

    private async Task UpdateSessionCharacterAsync(GameSession session, Character updatedCharacter, CancellationToken cancellationToken)
    {
        var updatedCharacters = new Dictionary<Guid, Character>(session.State.Characters)
        {
            [updatedCharacter.Id] = updatedCharacter,
        };
        session.SetState(session.State with { Characters = updatedCharacters }, markDirty: true);
        await session.SaveAsync("character_repair", $"Repaired character '{updatedCharacter.Name}'.", cancellationToken);
    }

    private static CharacterRepairStepResponse BuildRepairStepResponse(
        Guid vaultCharacterId,
        string characterName,
        CharacterAuditReport audit,
        string[] autoSummaries)
    {
        var next = audit.MissingChoices[0];
        return new CharacterRepairStepResponse
        {
            VaultCharacterId = vaultCharacterId,
            CharacterName = characterName,
            IsComplete = false,
            AutoAppliedSummaries = autoSummaries,
            ChoiceKey = next.Key,
            ChoiceTitle = next.Title,
            ChoiceKind = next.ChoiceKind,
            Prompt = next.Prompt,
            MinSelections = next.Count,
            MaxSelections = next.Count,
            RemainingChoices = audit.MissingChoices.Count,
            Options = next.Options.Select(o => new CreationOptionMessage
            {
                Id = o.Id,
                Label = o.Label,
                Description = o.Description,
                Metadata = o.Metadata is null ? null : new Dictionary<string, string>(o.Metadata),
            }).ToArray(),
        };
    }

    private object HandleSetFollowTarget(SetFollowTargetRequest request)
    {
        var result = this.Lobbies.SetFollowTarget(request.LobbyId, request.PlayerId, request.TargetPlayerId, request.FollowCharacterId);
        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private object HandlePreviewProceduralWorld(PreviewProceduralWorldRequest request)
    {
        var worldCreation = ToDomainWorldCreation(request.WorldCreation ?? new WorldCreationSettingsMessage());
        var validation = this.ValidateLobbyPackSettings(new LobbySettings("Preview", WorldCreation: worldCreation));
        if (validation is not null)
        {
            return new PreviewProceduralWorldResponse
            {
                Success = false,
                ErrorCode = validation.Value.Code,
                Message = validation.Value.Message,
            };
        }

        var campaignId = worldCreation.CampaignId;
        if (string.IsNullOrWhiteSpace(campaignId) &&
            this.PackRegistry.GetPack(CoreProtectedContent.DefaultCampaignId) is not null)
        {
            campaignId = CoreProtectedContent.DefaultCampaignId;
        }

        var effectiveContent = this.Content;
        PackDescriptor? campaignPack = null;
        if (this.PackRegistry.Packs.Count > 0)
        {
            var modPackIds = worldCreation.ModPackIds ?? Array.Empty<string>();
            var composed = this.PackRegistry.ResolveAndCompose(campaignId, modPackIds, validateDomainRules: false);
            if (!composed.Success || composed.Content is null)
            {
                return new PreviewProceduralWorldResponse
                {
                    Success = false,
                    ErrorCode = "content_compose_failed",
                    Message = "Could not compose the selected campaign and mods for preview.",
                };
            }

            effectiveContent = composed.Content;
            campaignPack = composed.AppliedPacks.FirstOrDefault(pack => pack.Kind == PackKind.Campaign);
        }

        var campaignMeta = campaignPack?.Manifest.Campaign;
        if (campaignMeta?.WorldMode != WorldMode.Procedural)
        {
            return new PreviewProceduralWorldResponse
            {
                Success = false,
                ErrorCode = "not_procedural",
                Message = "Starting-location preview is only available for procedural generator packs.",
            };
        }

        var preset = !string.IsNullOrWhiteSpace(worldCreation.WorldgenPresetId)
            ? campaignMeta.WorldgenPresets?.FirstOrDefault(p => string.Equals(p.Id, worldCreation.WorldgenPresetId, StringComparison.OrdinalIgnoreCase))
            : null;
        var worldgenThemeId = worldCreation.WorldgenThemeId
            ?? preset?.ThemeId
            ?? campaignMeta.WorldgenThemeIds?.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(worldgenThemeId) || !effectiveContent.WorldgenThemes.ContainsKey(worldgenThemeId))
        {
            worldgenThemeId = campaignMeta.WorldgenThemeIds?.FirstOrDefault(id => effectiveContent.WorldgenThemes.ContainsKey(id))
                ?? effectiveContent.WorldgenThemes.Keys.OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault();
        }

        if (string.IsNullOrWhiteSpace(worldgenThemeId) || !effectiveContent.WorldgenThemes.ContainsKey(worldgenThemeId))
        {
            return new PreviewProceduralWorldResponse
            {
                Success = false,
                ErrorCode = "missing_worldgen_theme",
                Message = "No usable worldgen theme was found for the selected generator pack.",
            };
        }

        var effectiveSeed = worldCreation.WorldSeed
            ?? preset?.Seed
            ?? (ulong)Random.Shared.NextInt64(1, long.MaxValue);
        var baseOptions = worldCreation.GenerationOptions ?? WorldGenerationOptions.Default;
        var options = baseOptions with { Size = worldCreation.WorldSize };
        options = options.Normalize();
        var map = OverlandGenerator.Generate(
            effectiveSeed,
            effectiveContent,
            worldgenThemeId!,
            options,
            worldCreation.WorldgenPresetId,
            worldCreation.WorldName,
            new NameUniquenessRegistry());
        var candidates = StartingSiteRules.RankCandidates(map, effectiveContent);
        return new PreviewProceduralWorldResponse
        {
            Success = true,
            Message = "World preview generated.",
            WorldSeed = effectiveSeed,
            WorldName = map.WorldName,
            ThemeId = worldgenThemeId!,
            PresetId = worldCreation.WorldgenPresetId,
            Width = map.Width,
            Height = map.Height,
            Candidates = candidates.Select(candidate => new StartingSiteOptionMessage
            {
                SiteId = candidate.SiteId,
                Name = candidate.Name,
                TemplateId = candidate.TemplateId,
                SiteKind = candidate.SiteKind.ToString(),
                ThemeId = candidate.ThemeId,
                BiomeId = candidate.BiomeId,
                X = candidate.X,
                Y = candidate.Y,
                SettlementTier = candidate.SettlementTier,
                DangerTier = candidate.DangerTier,
                IsEligible = candidate.IsEligible,
                DifficultyTier = candidate.DifficultyTier,
                DifficultyScore = candidate.DifficultyScore,
                Reasons = candidate.Reasons.ToArray(),
            }).ToArray(),
        };
    }

    private object HandleStartLobby(StartLobbyRequest request)
    {
        var result = this.Lobbies.StartGame(request.LobbyId, request.PlayerId, request.ActivePartyCharacterIds);
        if (!result.Success || result.Lobby is null)
        {
            return Error(result.ErrorCode ?? "lobby_error", result.Error);
        }

        if (result.Session is not null)
        {
            this.sessions[result.Session.SessionId] = result.Session;
            this.lobbyGameIds[request.LobbyId] = result.Session.State.GameId;
        }

        return new LobbyStartedEvent
        {
            Lobby = this.ToMessage(result.Lobby),
            GameId = result.Session?.State.GameId ?? Guid.Empty,
            SaveId = result.Session?.SaveId ?? string.Empty,
        };
    }

    private object HandleGetLobbyState(GetLobbyStateRequest request)
    {
        var lobby = this.Lobbies.GetLobby(request.LobbyId);
        if (lobby is null)
        {
            return Error("lobby_not_found", "Lobby was not found.");
        }

        if (!lobby.Members.Any(m => m.PlayerId == request.PlayerId))
        {
            return Error("not_a_member", "You are not a member of this lobby.");
        }

        return new LobbyStateUpdatedEvent { Lobby = this.ToMessage(lobby, request.PlayerId) };
    }

    private void RecordPlayerActivity(Guid playerId)
    {
        var transition = this.presenceTracker.RecordActivity(playerId);
        if (transition.Changed)
        {
            this.PublishPresenceChanged(playerId);
        }
    }

    private void PublishPresenceChanged(Guid playerId)
    {
        var gameId = this.FindGameIdForPlayer(playerId);
        if (gameId != Guid.Empty)
        {
            this.NotifyGameSnapshot(gameId);
        }

        var lobby = this.Lobbies.FindLobbyForPlayer(playerId);
        if (lobby is not null)
        {
            this.LobbyStateChanged?.Invoke(lobby.LobbyId);
        }
    }

    private GamePresenceStatus GetPresenceStatusForPlayer(Guid playerId, bool? fallbackOnline = null)
        => this.presenceTracker.GetStatus(playerId, fallbackOnline);

    private static bool IsReadOnlyPresenceRequest(object message)
        => message is GetGameSnapshotRequest
            or GetCharacterDetailRequest
            or GetPickpocketOptionsRequest
            or GetQuestJournalRequest
            or GetOverlandMapRequest
            or OverlandTravelPreviewRequest
            or GetMerchantInventoryRequest
            or GetFactionsAndBountyRequest
            or GetLevelUpOptionsRequest
            or PreviewLevelUpRequest
            or GetLobbyStateRequest
            or GetGameChatRequest
            or PingRequest
            or SetPresenceRequest;

    private object HandlePing(PingRequest request)
    {
        if (request.GameId != Guid.Empty &&
            (!this.sessionParticipants.TryGetValue(request.GameId, out var participants) ||
             !participants.ContainsKey(request.PlayerId)))
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        return new PingResponse
        {
            PlayerId = request.PlayerId,
            ClientUtcTicks = request.ClientUtcTicks,
            ServerUtcTicks = this.utcClock().Ticks,
        };
    }

    private async Task<object> HandleGameChatAsync(GameChatRequest request, CancellationToken cancellationToken)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null ||
            !this.sessionParticipants.TryGetValue(request.GameId, out var participants) ||
            !participants.TryGetValue(request.PlayerId, out var senderRole))
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        if (request.Channel == GameChatChannel.System)
        {
            return Error("chat_rejected", "System messages are server-generated.");
        }

        var lobby = this.FindLobbyForGame(request.GameId);
        var senderName = this.GetPlayerDisplayName(request.PlayerId, lobby);
        Guid? recipientId = null;
        string? recipientName = null;
        if (request.Channel == GameChatChannel.Party)
        {
            if (senderRole != SessionParticipantRole.Player)
            {
                return Error("chat_rejected", "Spectators cannot send Party chat.");
            }
        }
        else if (request.Channel == GameChatChannel.Whisper)
        {
            var resolved = await this.ResolveWhisperRecipientAsync(request.GameId, request.PlayerId, request.RecipientName, cancellationToken);
            if (resolved.ErrorCode is not null)
            {
                return Error(resolved.ErrorCode, resolved.Error);
            }

            recipientId = resolved.RecipientId;
            recipientName = resolved.RecipientName;
        }
        else
        {
            return Error("chat_rejected", $"Unsupported chat channel '{request.Channel}'.");
        }

        var text = SessionCommunicationStore.SanitizeText(request.Text);
        if (text.Length == 0)
        {
            return Error("chat_rejected", "Message cannot be empty.");
        }

        if (text.Length > SessionCommunicationStore.MaxChatLength)
        {
            return Error("chat_rejected", $"Message exceeds {SessionCommunicationStore.MaxChatLength} characters.");
        }

        string? languageId = null;
        string? languageName = null;
        if (!string.IsNullOrWhiteSpace(request.LanguageId))
        {
            var requestedLanguage = request.LanguageId.Trim();
            var sessionContent = session.EffectiveContent ?? this.Content;
            if (!sessionContent.Languages.TryGetValue(requestedLanguage, out var language))
            {
                return Error("language_unknown", $"Unknown language '{requestedLanguage}'.");
            }

            if (!PlayerKnowsLanguage(session.State, request.PlayerId, language.Id))
            {
                return Error("language_not_known", $"Your active character does not know {language.Name}.");
            }

            languageId = language.Id;
            languageName = language.Name;
        }

        var now = this.utcClock();
        if (!this.sessionCommunication.TryConsumeRate(request.GameId, request.PlayerId, now))
        {
            return Error("chat_rejected", "Chat rate limit exceeded.");
        }

        var message = new GameChatMessageEvent
        {
            MessageId = Guid.NewGuid(),
            GameId = request.GameId,
            SenderId = request.PlayerId,
            SenderName = senderName,
            SenderRole = senderRole == SessionParticipantRole.Player ? 0 : 1,
            Channel = request.Channel,
            RecipientId = recipientId,
            RecipientName = recipientName,
            Text = text,
            GameElapsedSeconds = session.State.Clock.ElapsedSeconds,
            TimestampUtcTicks = now.Ticks,
            IsSystem = false,
            LanguageId = languageId,
            LanguageName = languageName,
        };
        this.sessionCommunication.AddMessage(request.GameId, message);
        return message;
    }

    private async Task<(Guid? RecipientId, string? RecipientName, string? ErrorCode, string? Error)> ResolveWhisperRecipientAsync(
        Guid gameId,
        Guid senderId,
        string? requestedName,
        CancellationToken cancellationToken)
    {
        var name = requestedName?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            return (null, null, "whisper_target_not_found", "Whisper requires a session participant display name.");
        }

        var participants = this.sessionParticipants.TryGetValue(gameId, out var map)
            ? map.Keys.ToArray()
            : Array.Empty<Guid>();
        var lobby = this.FindLobbyForGame(gameId);
        var matches = participants
            .Select(id => (Id: id, Name: this.GetPlayerDisplayName(id, lobby)))
            .Where(candidate => string.Equals(candidate.Name.Trim(), name, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (matches.Length == 0)
        {
            return (null, null, "whisper_target_not_found", $"No session participant named '{name}'.");
        }

        if (matches.Length > 1)
        {
            var candidates = string.Join(", ", matches.Select(match => $"{match.Name} ({match.Id.ToString()[..8]})"));
            return (null, null, "whisper_target_ambiguous", $"Multiple session participants match '{name}': {candidates}.");
        }

        var target = matches[0];
        if (target.Id == senderId)
        {
            return (null, null, "whisper_self", "You cannot whisper yourself.");
        }

        if (await this.Social.HasBlockBetweenAsync(senderId, target.Id, cancellationToken))
        {
            return (null, null, "whisper_blocked", "Cannot whisper that player.");
        }

        return (target.Id, target.Name, null, null);
    }

    private object HandleGetGameChat(GetGameChatRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null ||
            !this.sessionParticipants.TryGetValue(request.GameId, out var participants) ||
            !participants.TryGetValue(request.PlayerId, out var viewerRole))
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var messages = this.sessionCommunication.GetVisibleHistory(
                request.GameId,
                request.PlayerId,
                viewerRole == SessionParticipantRole.Player)
            .Select(message => this.TailorGameChatMessage(request.GameId, request.PlayerId, message))
            .ToArray();
        return new GameChatHistoryResponse { Messages = messages };
    }

    /// <summary>Returns a viewer-specific copy of a game chat message with language content hidden when unknown.</summary>
    /// <param name="gameId">Game id.</param>
    /// <param name="viewerId">Viewer player id.</param>
    /// <param name="message">Canonical chat message.</param>
    /// <returns>Message safe to show to the viewer.</returns>
    public GameChatMessageEvent TailorGameChatMessage(Guid gameId, Guid viewerId, GameChatMessageEvent message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (string.IsNullOrWhiteSpace(message.LanguageId) ||
            message.SenderId == viewerId ||
            !this.sessionParticipants.TryGetValue(gameId, out var participants) ||
            !participants.ContainsKey(viewerId))
        {
            return message;
        }

        var session = this.sessions.Values.FirstOrDefault(candidate => candidate.State.GameId == gameId);
        if (session is null || PlayerKnowsLanguage(session.State, viewerId, message.LanguageId!))
        {
            return message;
        }

        var label = string.IsNullOrWhiteSpace(message.LanguageName) ? message.LanguageId! : message.LanguageName!;
        return new GameChatMessageEvent
        {
            MessageId = message.MessageId,
            GameId = message.GameId,
            SenderId = message.SenderId,
            SenderName = message.SenderName,
            SenderRole = message.SenderRole,
            Channel = message.Channel,
            RecipientId = message.RecipientId,
            RecipientName = message.RecipientName,
            Text = $"(you do not understand {label})",
            GameElapsedSeconds = message.GameElapsedSeconds,
            TimestampUtcTicks = message.TimestampUtcTicks,
            IsSystem = message.IsSystem,
            LanguageId = message.LanguageId,
            LanguageName = message.LanguageName,
        };
    }

    private static bool PlayerKnowsLanguage(GameState state, Guid playerId, string languageId)
    {
        foreach (var member in state.Party.Active)
        {
            if (member.OwnerId != playerId ||
                !state.Characters.TryGetValue(member.CharacterId, out var character))
            {
                continue;
            }

            if (character.Languages.Any(language => string.Equals(language, languageId, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    private object HandleSetPresence(SetPresenceRequest request)
    {
        if (!this.sessionParticipants.TryGetValue(request.GameId, out var participants) ||
            !participants.ContainsKey(request.PlayerId))
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var transition = this.presenceTracker.SetManualAway(request.PlayerId, request.Away);
        if (transition.Changed)
        {
            this.PublishPresenceChanged(request.PlayerId);
        }

        var lobby = this.FindLobbyForGame(request.GameId);
        return new GamePresenceUpdatedEvent
        {
            PlayerId = request.PlayerId,
            GameId = request.GameId,
            DisplayName = this.GetPlayerDisplayName(request.PlayerId, lobby),
            PresenceStatus = this.presenceTracker.GetStatus(request.PlayerId),
            UpdatedAtTicks = this.utcClock().Ticks,
        };
    }

    private void AddGameSystemNotice(Guid gameId, string text)
    {
        if (gameId == Guid.Empty || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var session = this.sessions.Values.FirstOrDefault(candidate => candidate.State.GameId == gameId);
        var message = new GameChatMessageEvent
        {
            MessageId = Guid.NewGuid(),
            GameId = gameId,
            SenderId = Guid.Empty,
            SenderName = "System",
            SenderRole = 2,
            Channel = GameChatChannel.System,
            Text = text,
            GameElapsedSeconds = session?.State.Clock.ElapsedSeconds ?? 0,
            TimestampUtcTicks = this.utcClock().Ticks,
            IsSystem = true,
        };
        this.sessionCommunication.AddMessage(gameId, message);
        this.SessionEventProduced?.Invoke(gameId, message);
    }

    /// <summary>Gets authorized recipient player ids for a chat message push.</summary>
    /// <param name="gameId">Game id.</param>
    /// <param name="message">Chat message.</param>
    /// <returns>Recipient player ids.</returns>
    public IReadOnlyCollection<Guid> GetGameChatRecipientIds(Guid gameId, GameChatMessageEvent message)
    {
        if (!this.sessionParticipants.TryGetValue(gameId, out var participants))
        {
            return Array.Empty<Guid>();
        }

        return message.Channel switch
        {
            GameChatChannel.System => participants.Keys.ToArray(),
            GameChatChannel.Party => participants
                .Where(pair => pair.Value == SessionParticipantRole.Player)
                .Select(pair => pair.Key)
                .ToArray(),
            GameChatChannel.Whisper => message.RecipientId is { } recipientId &&
                                       recipientId != message.SenderId &&
                                       participants.ContainsKey(recipientId)
                ? new[] { recipientId }
                : Array.Empty<Guid>(),
            _ => Array.Empty<Guid>(),
        };
    }

    /// <summary>Builds the authoritative participant/presence roster for a game session.</summary>
    /// <param name="gameId">Game id.</param>
    /// <returns>Participant DTOs.</returns>
    public GameSessionParticipantMessage[] BuildSessionParticipantMessages(Guid gameId)
    {
        if (!this.sessionParticipants.TryGetValue(gameId, out var participants))
        {
            return Array.Empty<GameSessionParticipantMessage>();
        }

        var lobby = this.FindLobbyForGame(gameId);
        var session = this.sessions.Values.FirstOrDefault(candidate => candidate.State.GameId == gameId);
        var lobbyOrder = lobby?.Members
            .Select((member, index) => (member.PlayerId, Order: index))
            .ToDictionary(item => item.PlayerId, item => item.Order) ?? new Dictionary<Guid, int>();
        return participants
            .Select(pair =>
            {
                var member = lobby?.Members.FirstOrDefault(candidate => candidate.PlayerId == pair.Key);
                return new GameSessionParticipantMessage
                {
                    PlayerId = pair.Key,
                    DisplayName = member?.DisplayName ?? this.GetPlayerDisplayName(pair.Key, lobby),
                    Role = pair.Value == SessionParticipantRole.Player ? 0 : 1,
                    PresenceStatus = this.GetPresenceStatusForPlayer(pair.Key, member?.IsOnline),
                    IsHost = member?.IsHost == true || session?.HostPlayerId == pair.Key,
                };
            })
            .OrderBy(participant => participant.Role)
            .ThenBy(participant => lobbyOrder.GetValueOrDefault(participant.PlayerId, int.MaxValue))
            .ThenBy(participant => participant.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private object HandleGetGameSnapshot(GetGameSnapshotRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null && this.TryRegisterFromLobby(request.GameId, request.PlayerId))
        {
            session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        }

        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var activeZ = request.ActiveZ;
        if (activeZ is null)
        {
            var controlledId = GetControlledCharacterId(session.State, request.PlayerId);
            if (controlledId != Guid.Empty && session.State.Exploration is not null &&
                session.State.Exploration.Positions.TryGetValue(controlledId, out var pos))
            {
                activeZ = pos.Z;
            }
        }

        return this.BuildGameSnapshot(session.State, request.ProjectionMode, activeZ, request.PlayerId);
    }

    private object HandleExplorationMove(ExplorationMoveRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var snapshot = this.BuildGameSnapshot(state);
        var absDx = Math.Abs(request.Dx);
        var absDy = Math.Abs(request.Dy);
        var absDz = Math.Abs(request.Dz);
        var horizontalStep = request.Dz == 0 && absDx <= 1 && absDy <= 1 && (absDx > 0 || absDy > 0);
        var verticalStep = request.Dz != 0 && absDz == 1 && request.Dx == 0 && request.Dy == 0;
        if (!horizontalStep && !verticalStep)
        {
            return this.ActionResult(false, "Move one grid step at a time.", snapshot);
        }

        var characterId = GetControlledCharacterId(state, request.PlayerId);
        if (characterId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to move.", snapshot);
        }

        if (TryGetIncapacitatedError(state, characterId, out var downedError))
        {
            return this.ActionResult(false, downedError, snapshot);
        }

        if (state.Exploration is null || !state.Exploration.Positions.TryGetValue(characterId, out var current))
        {
            return this.ActionResult(false, "No active exploration scene position.", snapshot);
        }

        var target = new GridPosition(current.X + request.Dx, current.Y + request.Dy, current.Z + request.Dz);
        var sessionContent = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        var blockingOccupant = FindSceneOccupantAt(sessionContent, world, state, target);
        var landingNote = string.Empty;
        if (blockingOccupant is not null && request.Dz != 0)
        {
            if (!string.IsNullOrWhiteSpace(state.CurrentSceneId) && sessionContent.Scenes.TryGetValue(state.CurrentSceneId, out var landingScene))
            {
                var alternate = FindFreeLanding(landingScene, state, sessionContent, world, target, characterId);
                if (alternate is not null)
                {
                    landingNote = $"{blockingOccupant} occupied the landing at ({target.X},{target.Y},{target.Z}); landed at ({alternate.Value.X},{alternate.Value.Y},{alternate.Value.Z}).";
                    target = alternate.Value;
                    blockingOccupant = null;
                }
            }
        }

        if (blockingOccupant is not null)
        {
            return this.ActionResult(false, $"{blockingOccupant} is standing at ({target.X},{target.Y},{target.Z}).", snapshot);
        }

        var result = ExplorationRules.MoveCharacter(state, sessionContent, characterId, new[] { target });
        if (!result.Success)
        {
            return this.ActionResult(false, result.Error ?? "Cannot move there.", snapshot);
        }

        var updatedState = result.State;
        var trapMessages = new List<string>();
        var scene = this.GetScene(updatedState);
        if (scene?.TrapPlacements is not null)
        {
            foreach (var placement in scene.TrapPlacements.Where(item => item.X == target.X && item.Y == target.Y && item.Z == target.Z))
            {
                if (!this.Content.Traps.TryGetValue(placement.TrapId, out var trap))
                {
                    continue;
                }

                var triggered = ExplorationRules.TriggerTrap(updatedState, this.Content, placement.TrapId, characterId);
                if (triggered.Success && triggered.Events?.Any(ev => ev.Kind == "trap_triggered") == true)
                {
                    updatedState = triggered.State;
                    trapMessages.Add($"Triggered {trap.Name}! {string.Join("; ", trap.Effects)}");
                }
            }
        }

        if (updatedState.ProceduralWorld is not null && scene is not null)
        {
            updatedState = this.TryTriggerGeneratedSiteEncounter(
                updatedState,
                scene,
                sessionContent,
                world,
                target,
                trapMessages);
            if (updatedState.ActiveCombat is not null)
            {
                session.SetState(updatedState);
                return this.ActionResult(true, string.Join(" ", trapMessages.Distinct()), this.BuildGameSnapshot(updatedState));
            }
        }

        if (updatedState.ProceduralWorld is not null &&
            scene?.Triggers.Any(t => IsOverlandExitTrigger(t) && t.X == target.X && t.Y == target.Y && (t.Z ?? 0) == target.Z) == true)
        {
            updatedState = this.CaptureSceneMutationForState(updatedState, world);
            updatedState = updatedState with { CurrentSceneId = null, Exploration = null };
            session.SetState(updatedState);
            session.RequestAutosave();
            var exitMessage = "Returned to the overland map.";
            this.AppendSessionLog(updatedState.GameId, exitMessage);
            return this.ActionResult(true, exitMessage, this.BuildGameSnapshot(updatedState));
        }

        session.SetState(updatedState);
        var message = trapMessages.Count > 0 ? string.Join(" ", trapMessages) : string.Empty;
        if (!string.IsNullOrWhiteSpace(landingNote))
        {
            message = string.IsNullOrWhiteSpace(message) ? landingNote : $"{landingNote} {message}";
        }

        return this.ActionResult(true, message, this.BuildGameSnapshot(updatedState));
    }

    private static GridPosition? FindFreeLanding(
        SceneDefinition scene,
        GameState state,
        GameContent content,
        SessionWorldRuntime world,
        GridPosition blockedTarget,
        Guid characterId)
    {
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                var candidate = new GridPosition(blockedTarget.X + dx, blockedTarget.Y + dy, blockedTarget.Z);
                if (ExplorationRules.IsBlockingTerrain(scene, candidate.X, candidate.Y, candidate.Z))
                {
                    continue;
                }

                if (state.Exploration is not null &&
                    state.Exploration.Positions.Any(kvp => kvp.Key != characterId && kvp.Value == candidate))
                {
                    continue;
                }

                if (FindSceneOccupantAt(content, world, state, candidate) is not null)
                {
                    continue;
                }

                return candidate;
            }
        }

        return null;
    }

    private GameState TryTriggerGeneratedSiteEncounter(
        GameState state,
        SceneDefinition scene,
        GameContent content,
        SessionWorldRuntime world,
        GridPosition target,
        List<string> messages)
    {
        if (state.ActiveCombat is not null ||
            state.ProceduralWorld is null ||
            world.OverlandMap is null ||
            string.IsNullOrWhiteSpace(state.CurrentSceneId))
        {
            return state;
        }

        if (!world.OverlandMap.Sites.TryGetValue(state.CurrentSceneId, out var site) || site.IsSettlement)
        {
            return state;
        }

        var generated = DungeonGenerator.GenerateForSite(world.OverlandMap, site, content).Value;
        if (generated is null)
        {
            return state;
        }

        foreach (var zone in generated.EncounterZones)
        {
            if (world.IsSceneMarkerCleared(scene.Id, zone.ZoneId))
            {
                continue;
            }

            var room = generated.Rooms.FirstOrDefault(r =>
                string.Equals(r.RoomId, zone.RoomId, StringComparison.OrdinalIgnoreCase));
            var inZoneRoom = room is not null
                ? target.Z == room.Z &&
                  target.X >= room.X && target.X < room.X + room.Width &&
                  target.Y >= room.Y && target.Y < room.Y + room.Height
                : target == zone.SpawnPosition;
            if (!inZoneRoom)
            {
                continue;
            }

            var livingLevels = state.Party.Active
                .Select(member => state.Characters.GetValueOrDefault(member.CharacterId))
                .Where(character => character is not null && !character.IsDead)
                .Select(character => character!.Level)
                .ToArray();
            var partySize = Math.Max(1, livingLevels.Length);
            var partyLevel = livingLevels.Length == 0
                ? 1
                : Math.Max(1, (int)Math.Round(livingLevels.Average()));
            var rolled = world.GetOrRollSiteEncounter(content, generated, zone, partyLevel, partySize);
            if (rolled.IsEmpty)
            {
                world.MarkSceneMarkerCleared(scene.Id, zone.ZoneId);
                continue;
            }

            var positions = state.Exploration?.Positions ?? new Dictionary<Guid, GridPosition>();
            var spawns = BuildSiteEncounterSpawns(scene, rolled.Groups, zone, room, positions);
            if (spawns.Count == 0)
            {
                world.MarkSceneMarkerCleared(scene.Id, zone.ZoneId);
                continue;
            }

            var combat = this.StartCombatWithSurprise(state, content, spawns);
            if (!combat.Success)
            {
                continue;
            }

            world.MarkSceneMarkerCleared(scene.Id, zone.ZoneId);
            var updated = ExplorationRules.ClearSpellPreparationWindows(state with { ActiveCombat = combat.Combat, Rng = combat.Rng });
            var automaticMessages = new List<string>();
            updated = this.RunAutomaticMonsterTurns(updated, automaticMessages);
            var summary = string.Join(", ", rolled.Groups
                .Where(group => group.Count > 0)
                .Select(group => $"{group.Count}x {group.Name}"));
            messages.Add($"Encounter in {scene.Name}: {summary}. Roll for initiative!");
            messages.AddRange(automaticMessages);
            return updated;
        }

        return state;
    }

    private static List<MonsterSpawn> BuildSiteEncounterSpawns(
        SceneDefinition scene,
        IReadOnlyList<RolledEncounterGroup> groups,
        SiteEncounterZone zone,
        SiteRoom? room,
        IReadOnlyDictionary<Guid, GridPosition> partyPositions)
    {
        var used = partyPositions.Values.ToHashSet();
        var z = room?.Z ?? zone.SpawnPosition.Z;
        var candidates = new List<GridPosition>();
        if (room is not null)
        {
            for (var y = room.Y; y < room.Y + room.Height; y++)
            {
                for (var x = room.X; x < room.X + room.Width; x++)
                {
                    var cell = new GridPosition(x, y, z);
                    if (scene.Width > x && scene.Height > y && scene.Height > 0 && scene.Width > 0 &&
                        !ExplorationRules.IsBlockingTerrain(scene, x, y, z) &&
                        !used.Contains(cell))
                    {
                        candidates.Add(cell);
                    }
                }
            }
        }

        var required = groups.Where(group => !string.IsNullOrWhiteSpace(group.MonsterId) && group.Count > 0)
            .Sum(group => group.Count);
        if (candidates.Count < required)
        {
            for (var y = 0; y < scene.Height; y++)
            {
                for (var x = 0; x < scene.Width; x++)
                {
                    var cell = new GridPosition(x, y, z);
                    if (candidates.Contains(cell) || used.Contains(cell))
                    {
                        continue;
                    }

                    if (!ExplorationRules.IsBlockingTerrain(scene, x, y, z))
                    {
                        candidates.Add(cell);
                    }
                }
            }
        }

        var ordered = candidates
            .OrderBy(cell => Math.Max(Math.Abs(cell.X - zone.SpawnPosition.X), Math.Abs(cell.Y - zone.SpawnPosition.Y)))
            .ThenBy(cell => cell.Y)
            .ThenBy(cell => cell.X)
            .ToList();
        var spawns = new List<MonsterSpawn>();
        var next = 0;
        foreach (var group in groups)
        {
            if (string.IsNullOrWhiteSpace(group.MonsterId) || group.Count <= 0)
            {
                continue;
            }

            for (var i = 0; i < group.Count && next < ordered.Count; i++)
            {
                spawns.Add(new MonsterSpawn(group.MonsterId, ordered[next], Team: "monsters"));
                next++;
            }
        }

        return spawns;
    }

    private sealed record SessionLogEntry(string Text, Guid? OwnerPlayerId = null);

    private GameActionResponse ActionResult(bool success, string message, GameSnapshotResponse snapshot)
    {
        if (success && !string.IsNullOrWhiteSpace(message))
        {
            this.AppendSessionLog(snapshot.GameId, message);
            snapshot.RecentLog = this.GetSessionLogSnapshot(snapshot.GameId);
        }

        return new GameActionResponse { Success = success, Message = message, Snapshot = snapshot };
    }

    private void AppendSessionLog(Guid gameId, string message, Guid? ownerPlayerId = null)
    {
        if (gameId == Guid.Empty || string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        lock (this.sessionLogLock)
        {
            if (!this.sessionLogs.TryGetValue(gameId, out var list))
            {
                list = new List<SessionLogEntry>();
                this.sessionLogs[gameId] = list;
            }

            list.Add(new SessionLogEntry(message, ownerPlayerId));
            if (list.Count > 100)
            {
                list.RemoveRange(0, list.Count - 100);
            }
        }
    }

    private string[] GetSessionLogSnapshot(Guid gameId, Guid? observerPlayerId = null)
    {
        lock (this.sessionLogLock)
        {
            if (!this.sessionLogs.TryGetValue(gameId, out var list))
            {
                return Array.Empty<string>();
            }

            return list
                .Where(entry => entry.OwnerPlayerId is null || (observerPlayerId is { } owner && entry.OwnerPlayerId == owner))
                .Select(entry => entry.Text)
                .ToArray();
        }
    }

    private string[] GetOrInitSessionLog(
        GameState state,
        string sceneName,
        string sceneDescription,
        GameCombatSnapshotMessage? combat,
        Guid? observerPlayerId = null)
    {
        lock (this.sessionLogLock)
        {
            if (!this.sessionLogs.TryGetValue(state.GameId, out var list))
            {
                list = new List<SessionLogEntry>
                {
                    new(string.IsNullOrWhiteSpace(sceneDescription)
                        ? "Session started. No active scene."
                        : $"Entered {sceneName}: {sceneDescription}"),
                };
                this.sessionLogs[state.GameId] = list;
            }

            if (state.ActiveCombat is { } activeCombat &&
                (!this.loggedCombatIds.TryGetValue(state.GameId, out var loggedCombatId) || loggedCombatId != activeCombat.CombatId))
            {
                this.loggedCombatIds[state.GameId] = activeCombat.CombatId;
                list.Add(new SessionLogEntry("Combat started!"));
                this.AppendCombatStartVisibilityLogEntries(state, activeCombat, list);
            }

            return list
                .Where(entry => entry.OwnerPlayerId is null || (observerPlayerId is { } owner && entry.OwnerPlayerId == owner))
                .Select(entry => entry.Text)
                .ToArray();
        }
    }

    private void AppendCombatStartVisibilityLogEntries(
        GameState state,
        CombatState combat,
        List<SessionLogEntry> list)
    {
        var content = this.GetContentForGame(state.GameId);
        var scene = this.GetScene(state);
        var playerIds = new HashSet<Guid>(this.GetSessionPlayerIds(state.GameId));
        foreach (var member in state.Party.Active)
        {
            playerIds.Add(member.OwnerId);
        }

        foreach (var playerId in playerIds)
        {
            var controlledId = GetControlledCharacterId(state, playerId);
            var observerIds = controlledId != Guid.Empty
                ? new[] { controlledId }
                : state.Party.Active.Select(member => member.CharacterId).ToArray();
            foreach (var member in state.Party.Active.Where(member => member.OwnerId == playerId))
            {
                if (combat.SurprisedCombatantIds.Contains(member.CharacterId))
                {
                    list.Add(new SessionLogEntry("You are surprised - Initiative rolled with Disadvantage.", playerId));
                }
            }

            foreach (var combatant in combat.Combatants.Values
                .Where(c => !c.IsPlayerCharacter && combat.SurprisedCombatantIds.Contains(c.Id))
                .OrderBy(c => c.Name, StringComparer.Ordinal))
            {
                if (this.IsCombatantVisibleToObservers(state, content, scene, combat, observerIds, combatant.Id))
                {
                    list.Add(new SessionLogEntry($"{combatant.Name} is surprised.", playerId));
                }
            }
        }
    }

    private object HandleExplorationHide(ExplorationHideRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var characterId = GetControlledCharacterId(state, request.PlayerId);
        if (characterId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to hide.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, characterId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        var sessionContent = session.EffectiveContent ?? this.Content;
        var result = ExplorationRules.AttemptHide(state, sessionContent, characterId);
        if (!result.Success)
        {
            return this.ActionResult(false, result.Error ?? "Could not hide.", this.BuildGameSnapshot(state));
        }

        session.SetState(result.State);
        var hideEvent = result.Events?.FirstOrDefault(ev => ev.Kind == "hide_succeeded" || ev.Kind == "hide_failed");
        if (hideEvent is not null)
        {
            var total = int.TryParse(hideEvent.Message, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : 0;
            var message = hideEvent.Kind == "hide_succeeded"
                ? $"Hidden (Stealth {total})."
                : $"Hide failed (Stealth {total} vs DC {StealthRules.HideDc}).";
            this.AppendSessionLog(result.State.GameId, message, request.PlayerId);
            var hideSnapshot = this.BuildGameSnapshot(result.State, observerPlayerId: request.PlayerId);
            hideSnapshot.RecentLog = this.GetSessionLogSnapshot(result.State.GameId, request.PlayerId);
            return new GameActionResponse { Success = true, Message = message, Snapshot = hideSnapshot };
        }

        return this.ActionResult(true, "Hide attempted.", this.BuildGameSnapshot(result.State));
    }

    private object HandleExplorationSearch(ExplorationSearchRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var characterId = GetControlledCharacterId(state, request.PlayerId);
        if (characterId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to search.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, characterId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        var sessionContent = session.EffectiveContent ?? this.Content;
        var result = ExplorationRules.SearchHiddenFeatures(state, sessionContent, characterId);
        if (!result.Success)
        {
            return this.ActionResult(false, result.Error ?? "Search failed.", this.BuildGameSnapshot(state));
        }

        var updatedState = result.State;
        var searchFeedback = new List<string>();
        if (updatedState.CurrentSceneId is { Length: > 0 } searchSceneId &&
            updatedState.Characters.TryGetValue(characterId, out var searchActor))
        {
            var searchWorld = this.GetWorldRuntime(updatedState.GameId, sessionContent);
            (updatedState, _) = searchWorld.RecordInvestigation(searchSceneId, updatedState, searchActor, sessionContent, searchFeedback);
        }

        var foundItems = (result.Events ?? Array.Empty<ExplorationEvent>())
            .Select(ev => ev.Kind == "trap_detected"
                ? $"trap {ev.SubjectId}"
                : ev.Kind == "secret_door_discovered" ? $"secret door {ev.SubjectId}" : ev.Kind)
            .ToList();

        // Optional quest item discovery in Collapsed Watchtower: recover the Garrison Ledger.
        if (string.Equals(updatedState.CurrentSceneId, "collapsed-watchtower", StringComparison.OrdinalIgnoreCase))
        {
            var alreadyRecovered = updatedState.WorldState?.Flags.TryGetValue("watchtower.ledger_recovered", out var rec) == true && rec;
            if (!alreadyRecovered)
            {
                var flags = new Dictionary<string, bool>(updatedState.WorldState?.Flags ?? new Dictionary<string, bool>(), StringComparer.OrdinalIgnoreCase)
                {
                    ["watchtower.ledger_recovered"] = true,
                };
                updatedState = updatedState with
                {
                    WorldState = (updatedState.WorldState ?? new WorldState()) with { Flags = flags },
                };
                var world = this.GetWorldRuntime(updatedState.GameId, sessionContent);
                if (updatedState.Characters.TryGetValue(characterId, out var ledgerActor))
                {
                    (updatedState, _) = world.SyncQuestProgress(updatedState, ledgerActor, sessionContent, searchFeedback);
                }

                foundItems.Add("Watchtower Garrison Ledger (quest objective completed)");
            }
        }

        session.SetState(updatedState);
        var message = foundItems.Count == 0
            ? "You search the area and find nothing new."
            : "Search found: " + string.Join(", ", foundItems);
        if (searchFeedback.Count > 0)
        {
            message = $"{message} {string.Join(' ', searchFeedback)}";
            foreach (var line in searchFeedback)
            {
                this.AppendSessionLog(updatedState.GameId, line);
            }
        }

        return this.ActionResult(true, message, this.BuildGameSnapshot(updatedState));
    }

    private object HandleExplorationDoorAction(ExplorationDoorActionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var sessionContent = session.EffectiveContent ?? this.Content;
        if (state.Exploration is null ||
            string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !sessionContent.Scenes.TryGetValue(state.Exploration.SceneId, out var scene))
        {
            return this.ActionResult(false, "No active scene.", this.BuildGameSnapshot(state));
        }

        var sceneDoor = scene.Doors.FirstOrDefault(door => string.Equals(door.Id, request.DoorId, StringComparison.OrdinalIgnoreCase));
        if (sceneDoor is null || !state.Exploration.Doors.TryGetValue(sceneDoor.Id, out var doorState))
        {
            return this.ActionResult(false, "Unknown door.", this.BuildGameSnapshot(state));
        }

        if (sceneDoor.Secret && !doorState.Discovered)
        {
            return this.ActionResult(false, "You have not discovered that door.", this.BuildGameSnapshot(state));
        }

        var characterId = GetControlledCharacterId(state, request.PlayerId);
        if (characterId != Guid.Empty && TryGetIncapacitatedError(state, characterId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        if (characterId == Guid.Empty ||
            !state.Exploration.Positions.TryGetValue(characterId, out var position) ||
            position.Z != sceneDoor.Z ||
            Math.Max(Math.Abs(position.X - sceneDoor.X), Math.Abs(position.Y - sceneDoor.Y)) > 1)
        {
            return this.ActionResult(false, "Move next to the door first.", this.BuildGameSnapshot(state));
        }

        var action = request.Action.Trim().ToLowerInvariant();
        var dc = sceneDoor.UnlockDC ?? 12;
        if (action == "pick")
        {
            if (!sceneDoor.Locked || doorState.Unlocked)
            {
                return this.ActionResult(false, "The door is already unlocked.", this.BuildGameSnapshot(state));
            }

            var character = state.Characters[characterId];
            if (!InventoryRules.GetCarriedToolProficiencyIds(character.Inventory, sessionContent.Items).Contains("thieves-tools"))
            {
                return this.ActionResult(false, "You need Thieves' Tools to pick this lock.", this.BuildGameSnapshot(state));
            }

            var context = ClassFeatureRules.CreateCheckContext(character, sessionContent);
            var modifiers = CharacterEffectRules.GetCheckModifiers(character, sessionContent, null, Ability.Dexterity);
            var check = SkillRules.RollToolCheck(context, Ability.Dexterity, "thieves-tools", dc, modifiers, state.Rng);
            var advanced = state with { Rng = check.NextRngState };
            if (!check.Success)
            {
                session.SetState(advanced);
                return this.ActionResult(false, $"Lockpick failed (Thieves' Tools {check.Total} vs DC {dc}).", this.BuildGameSnapshot(advanced));
            }

            var unlocked = ExplorationRules.UnlockDoor(advanced, sessionContent, sceneDoor.Id);
            if (!unlocked.Success)
            {
                return this.ActionResult(false, unlocked.Error ?? "Could not unlock door.", this.BuildGameSnapshot(advanced));
            }

            session.SetState(unlocked.State);
            session.RequestAutosave();
            return this.ActionResult(true, $"Picked the lock (Thieves' Tools {check.Total} vs DC {dc}).", this.BuildGameSnapshot(unlocked.State));
        }

        if (action == "bash")
        {
            if (!sceneDoor.Locked || doorState.Unlocked)
            {
                return this.ActionResult(false, "The door is already unlocked.", this.BuildGameSnapshot(state));
            }

            var character = state.Characters[characterId];
            var context = ClassFeatureRules.CreateCheckContext(character, sessionContent);
            var check = SkillRules.RollAbilityCheck(context, Ability.Strength, dc, null, state.Rng);
            var advanced = state with { Rng = check.NextRngState };
            if (!check.Success)
            {
                session.SetState(advanced);
                return this.ActionResult(false, $"Failed to bash the door open (Strength {check.Total} vs DC {dc}).", this.BuildGameSnapshot(advanced));
            }

            var unlocked = ExplorationRules.UnlockDoor(advanced, sessionContent, sceneDoor.Id);
            var opened = unlocked.Success ? ExplorationRules.OpenDoor(unlocked.State, sessionContent, sceneDoor.Id) : unlocked;
            if (!opened.Success)
            {
                return this.ActionResult(false, opened.Error ?? "Could not bash the door open.", this.BuildGameSnapshot(advanced));
            }

            session.SetState(opened.State);
            session.RequestAutosave();
            return this.ActionResult(true, $"Bashed the door open (Strength {check.Total} vs DC {dc}).", this.BuildGameSnapshot(opened.State));
        }

        if (action == "pry")
        {
            if (!sceneDoor.Locked || doorState.Unlocked)
            {
                return this.ActionResult(false, "The door is already unlocked.", this.BuildGameSnapshot(state));
            }

            var character = state.Characters[characterId];
            if (InventoryRules.CountItem(character.Inventory, sessionContent.Items, "smiths-tools") <= 0)
            {
                return this.ActionResult(false, "You need Smith's Tools to pry this door open.", this.BuildGameSnapshot(state));
            }

            var context = ClassFeatureRules.CreateCheckContext(character, sessionContent);
            var modifiers = CharacterEffectRules.GetCheckModifiers(character, sessionContent, null, Ability.Strength);
            var check = SkillRules.RollToolCheck(context, Ability.Strength, "smiths-tools", 20, modifiers, state.Rng);
            var advanced = state with { Rng = check.NextRngState };
            if (!check.Success)
            {
                session.SetState(advanced);
                return this.ActionResult(false, $"Pry attempt failed (Smith's Tools {check.Total} vs DC 20).", this.BuildGameSnapshot(advanced));
            }

            var unlocked = ExplorationRules.UnlockDoor(advanced, sessionContent, sceneDoor.Id);
            var opened = unlocked.Success ? ExplorationRules.OpenDoor(unlocked.State, sessionContent, sceneDoor.Id) : unlocked;
            if (!opened.Success)
            {
                return this.ActionResult(false, opened.Error ?? "Could not pry the door open.", this.BuildGameSnapshot(advanced));
            }

            session.SetState(opened.State);
            session.RequestAutosave();
            return this.ActionResult(true, $"Pried the door open with Smith's Tools (Strength {check.Total} vs DC 20).", this.BuildGameSnapshot(opened.State));
        }

        if (action == "open")
        {
            var opened = ExplorationRules.OpenDoor(state, sessionContent, sceneDoor.Id);
            if (!opened.Success)
            {
                return this.ActionResult(false, opened.Error ?? "Could not open door.", this.BuildGameSnapshot(state));
            }

            session.SetState(opened.State);
            session.RequestAutosave();
            return this.ActionResult(true, "Opened the door.", this.BuildGameSnapshot(opened.State));
        }

        if (action == "close")
        {
            var world = this.GetWorldRuntime(state.GameId, sessionContent);
            var blockingOccupant = FindSceneOccupantAt(
                sessionContent,
                world,
                state,
                new GridPosition(sceneDoor.X, sceneDoor.Y, sceneDoor.Z));
            if (blockingOccupant is not null)
            {
                return this.ActionResult(
                    false,
                    $"{blockingOccupant} is standing in the doorway; move clear before closing the door.",
                    this.BuildGameSnapshot(state));
            }

            var closed = ExplorationRules.CloseDoor(state, sessionContent, sceneDoor.Id);
            if (!closed.Success)
            {
                return this.ActionResult(false, closed.Error ?? "Could not close door.", this.BuildGameSnapshot(state));
            }

            session.SetState(closed.State);
            session.RequestAutosave();
            return this.ActionResult(true, "Closed the door.", this.BuildGameSnapshot(closed.State));
        }

        return this.ActionResult(false, $"Unsupported door action '{request.Action}'.", this.BuildGameSnapshot(state));
    }

    private object HandleCombatAttack(CombatAttackRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is null)
        {
            return this.ActionResult(false, "No active combat.", this.BuildGameSnapshot(state));
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to attack.", this.BuildGameSnapshot(state));
        }

        var (updated, message, success) = this.ApplyCombatAndAdvance(
            state,
            new CombatAction(
                CombatActionKind.Attack,
                actorId,
                TargetId: request.TargetId == Guid.Empty ? null : request.TargetId,
                OnHitOptions: request.OnHitOptions,
                OptionDamageType: request.OptionDamageType));
        session.SetState(updated);
        return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
    }

    private object HandleCombatMove(CombatMoveRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is null)
        {
            return this.ActionResult(false, "No active combat.", this.BuildGameSnapshot(state));
        }

        if (Math.Abs(request.Dx) > 1 || Math.Abs(request.Dy) > 1 || (request.Dx == 0 && request.Dy == 0))
        {
            return this.ActionResult(false, "Move one grid step at a time.", this.BuildGameSnapshot(state));
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.ActiveCombat.Combatants.TryGetValue(actorId, out var actor))
        {
            return this.ActionResult(false, "No active character available to move.", this.BuildGameSnapshot(state));
        }

        var destination = new GridPosition(actor.Position.X + request.Dx, actor.Position.Y + request.Dy, actor.Position.Z);
        var (updated, message, success) = this.ApplyCombatAndAdvance(
            state,
            new CombatAction(CombatActionKind.Move, actorId, Destination: destination));
        session.SetState(updated);
        return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
    }

    private object HandleCombatEndTurn(CombatEndTurnRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is null)
        {
            return this.ActionResult(false, "No active combat.", this.BuildGameSnapshot(state));
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to end turn.", this.BuildGameSnapshot(state));
        }

        var (updated, message, success) = this.ApplyCombatAndAdvance(
            state,
            new CombatAction(CombatActionKind.EndTurn, actorId));
        session.SetState(updated);
        return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
    }

    private object HandleGetCharacterDetail(GetCharacterDetailRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var character = ResolveOwnedCharacter(session.State, request.PlayerId, request.CharacterId);
        return character is null
            ? Error("character_not_found", "Character was not found.")
            : this.BuildCharacterDetail(session.State, character);
    }

    private object HandleEquipInventoryItem(EquipInventoryItemRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = "Cannot change equipment during combat.",
                Detail = this.BuildCharacterDetail(state, character),
            };
        }

        try
        {
            string itemId;
            EquipmentSlot slot;
            var entry = character.Inventory.Items.FirstOrDefault(item => string.Equals(item.InstanceId, request.EntryId, StringComparison.Ordinal));
            if (entry is null || entry.InstanceId is null)
            {
                return new GameInventoryActionResponse
                {
                    Success = false,
                    Message = "Inventory entry was not found.",
                    Detail = this.BuildCharacterDetail(state, character),
                };
            }

            itemId = entry.ItemId;
            var definition = this.Content.Items[itemId];
            var allowed = InventoryRules.GetAllowedEquipmentSlots(definition);
            if (request.Slot is { } requestedSlot)
            {
                slot = (EquipmentSlot)requestedSlot;
            }
            else if (allowed.Count == 0)
            {
                slot = EquipmentSlot.Container;
            }
            else
            {
                slot = allowed.FirstOrDefault(candidate => !character.Inventory.Equipped.Any(equipped => equipped.Slot == candidate && candidate != EquipmentSlot.Container));
                if (!allowed.Contains(slot))
                {
                    slot = allowed[0];
                }
            }

            var equipResult = InventoryRules.EquipReplacing(character.Inventory, this.Content.Items, entry.InstanceId, slot);
            var updatedCharacter = character with { Inventory = equipResult.Inventory };
            var characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updatedCharacter };
            var updatedState = state with { Characters = characters };
            session.SetState(updatedState);
            var message = $"Equipped {definition.Name} ({slot}).";
            if (equipResult.Displaced.Count > 0)
            {
                var displacedNames = equipResult.Displaced
                    .Select(displaced => character.Inventory.Items.FirstOrDefault(item => string.Equals(item.InstanceId, displaced.EntryId, StringComparison.Ordinal)))
                    .Where(item => item is not null)
                    .Select(item => this.Content.Items.TryGetValue(item!.ItemId, out var displacedDefinition) ? displacedDefinition.Name : item.ItemId)
                    .ToArray();
                if (displacedNames.Length > 0)
                {
                    message = $"Equipped {definition.Name} ({slot}); unequipped {string.Join(", ", displacedNames)}.";
                }
            }

            return new GameInventoryActionResponse
            {
                Success = true,
                Message = message,
                Detail = this.BuildCharacterDetail(updatedState, updatedCharacter),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = ex.Message,
                Detail = this.BuildCharacterDetail(state, character),
            };
        }
    }

    private object HandleUnequipInventoryItem(UnequipInventoryItemRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = "Cannot change equipment during combat.",
                Detail = this.BuildCharacterDetail(state, character),
            };
        }

        try
        {
            var updatedInventory = InventoryRules.Unequip(
                character.Inventory,
                request.EntryId,
                request.Slot is { } slot ? (EquipmentSlot)slot : null);
            var updatedCharacter = character with { Inventory = updatedInventory };
            var characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updatedCharacter };
            var updatedState = state with { Characters = characters };
            session.SetState(updatedState);
            return new GameInventoryActionResponse
            {
                Success = true,
                Message = "Unequipped item.",
                Detail = this.BuildCharacterDetail(updatedState, updatedCharacter),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = ex.Message,
                Detail = this.BuildCharacterDetail(state, character),
            };
        }
    }

    private object HandleInsertIntoContainer(InsertIntoContainerRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = "Cannot rearrange inventory during combat.",
                Detail = this.BuildCharacterDetail(state, character),
            };
        }

        try
        {
            var updatedInventory = InventoryRules.InsertIntoContainer(
                character.Inventory,
                this.Content.Items,
                request.ContainerEntryId,
                request.ItemEntryId,
                Math.Max(1, request.Quantity));
            var updatedCharacter = character with { Inventory = updatedInventory };
            var characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updatedCharacter };
            var updatedState = state with { Characters = characters };
            session.SetState(updatedState);
            return new GameInventoryActionResponse
            {
                Success = true,
                Message = "Moved item into container.",
                Detail = this.BuildCharacterDetail(updatedState, updatedCharacter),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = ex.Message,
                Detail = this.BuildCharacterDetail(state, character),
            };
        }
    }

    private object HandleExtractFromContainer(ExtractFromContainerRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = "Cannot rearrange inventory during combat.",
                Detail = this.BuildCharacterDetail(state, character),
            };
        }

        try
        {
            var updatedInventory = InventoryRules.ExtractFromContainer(
                character.Inventory,
                this.Content.Items,
                request.ContainerEntryId,
                request.ContainedEntryId,
                Math.Max(1, request.Quantity));
            var updatedCharacter = character with { Inventory = updatedInventory };
            var characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updatedCharacter };
            var updatedState = state with { Characters = characters };
            session.SetState(updatedState);
            return new GameInventoryActionResponse
            {
                Success = true,
                Message = "Moved item out of container.",
                Detail = this.BuildCharacterDetail(updatedState, updatedCharacter),
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            return new GameInventoryActionResponse
            {
                Success = false,
                Message = ex.Message,
                Detail = this.BuildCharacterDetail(state, character),
            };
        }
    }

    private object HandlePrepareSpells(PrepareSpellsRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.ManagementResponse(false, "Cannot prepare spells during combat.", state, character);
        }

        if (character.IsDead)
        {
            return this.ManagementResponse(false, "Dead characters cannot prepare spells.", state, character);
        }

        if (character.CurrentHp <= 0)
        {
            return this.ManagementResponse(false, "You must be conscious to prepare spells.", state, character);
        }

        if (!ExplorationRules.HasSpellPreparationWindow(state, character.Id))
        {
            return this.ManagementResponse(false, "Prepared spells can only be changed when you finish a Long Rest.", state, character);
        }

        var casterClass = this.ResolveCasterClass(character);
        if (casterClass is null)
        {
            return this.ManagementResponse(false, "Character is not a spellcaster.", state, character);
        }

        Character updatedCharacter;
        try
        {
            updatedCharacter = SpellRules.PrepareSpells(
                character,
                this.Content,
                casterClass.Id,
                request.PreparedSpellIds ?? Array.Empty<string>(),
                inCombat: false,
                completedLongRest: true);
        }
        catch (InvalidOperationException ex)
        {
            return this.ManagementResponse(false, ex.Message, state, character);
        }

        if (SameSpellSet(character.Spellcasting.PreparedSpells, updatedCharacter.Spellcasting.PreparedSpells))
        {
            return this.ManagementResponse(true, "Prepared spells unchanged.", state, character);
        }

        var updatedState = state with
        {
            Characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updatedCharacter },
        };
        updatedState = ExplorationRules.ConsumeSpellPreparationWindow(updatedState, character.Id);
        session.SetState(updatedState);
        return this.ManagementResponse(true, $"{character.Name} updated prepared spells.", updatedState, updatedCharacter);
    }

    private object HandleAttuneInventoryItem(AttuneInventoryItemRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.ManagementResponse(false, "Cannot attune items during combat.", state, character);
        }

        if (!state.Party.Active.Any(member => member.CharacterId == character.Id))
        {
            return this.ManagementResponse(false, "Character must be in the active party to attune items.", state, character);
        }

        if (TryGetIncapacitatedError(state, character.Id, out var downedError))
        {
            return this.ManagementResponse(false, downedError, state, character);
        }

        var entry = character.Inventory.Items.FirstOrDefault(item => string.Equals(item.InstanceId, request.EntryId, StringComparison.Ordinal));
        if (entry is null || entry.InstanceId is null)
        {
            return this.ManagementResponse(false, "Inventory entry was not found.", state, character);
        }

        if (!this.Content.Items.TryGetValue(entry.ItemId, out var definition))
        {
            return this.ManagementResponse(false, $"Unknown item '{entry.ItemId}'.", state, character);
        }

        if (!InventoryRules.MeetsAttunementPrerequisites(character, definition, this.Content))
        {
            var prerequisite = InventoryRules.DescribeAttunementPrerequisites(definition, this.Content) ?? "its prerequisites";
            return this.ManagementResponse(false, $"Cannot attune to {definition.Name}: requires {prerequisite}.", state, character);
        }

        try
        {
            var attuneInventory = character.Inventory with
            {
                Settings = character.Inventory.EffectiveSettings with
                {
                    MaxAttunedItems = ClassFeatureRules.GetMaxAttunedItems(character, this.Content),
                },
            };
            _ = InventoryRules.Attune(
                attuneInventory,
                this.Content.Items,
                entry.InstanceId,
                item => InventoryRules.MeetsAttunementPrerequisites(character, item, this.Content));
        }
        catch (InvalidOperationException ex)
        {
            return this.ManagementResponse(false, ex.Message, state, character);
        }

        var restCheck = ExplorationRules.StartRest(state, this.Content, RestKind.ShortRest);
        if (!restCheck.Success)
        {
            return this.ManagementResponse(false, restCheck.Error ?? "Could not start focused Short Rest.", state, character);
        }

        var description = $"{character.Name} proposes to attune to {definition.Name} during a focused Short Rest (1h, whole party recovery).";
        var action = this.CreatePendingSharedTimeAction(
            session,
            state,
            request.PlayerId,
            character.Id,
            character.Name,
            SharedTimeActionKind.Attune,
            description,
            entryId: entry.InstanceId);
        if (!this.HasOtherEligibleVoter(action))
        {
            var (success, message, finalState) = this.ExecutePendingSharedTimeAction(state, action);
            if (!success || finalState is null)
            {
                return this.ManagementResponse(false, message, state, character);
            }

            var finalCharacter = finalState.Characters[character.Id];
            session.SetState(finalState);
            return this.ManagementResponse(true, message, finalState, finalCharacter);
        }

        this.QueueSharedTimeAction(action);
        var proposalMessage = $"{description} Awaiting party approval (1/{action.Voters.Count} approved).";
        return this.ManagementResponse(true, proposalMessage, state, character);
    }

    private object HandleEndAttunementInventoryItem(EndAttunementInventoryItemRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.ManagementResponse(false, "Cannot end attunement during combat.", state, character);
        }

        if (!state.Party.Active.Any(member => member.CharacterId == character.Id))
        {
            return this.ManagementResponse(false, "Character must be in the active party to end attunement.", state, character);
        }

        if (TryGetIncapacitatedError(state, character.Id, out var downedError))
        {
            return this.ManagementResponse(false, downedError, state, character);
        }

        try
        {
            _ = InventoryRules.EndAttunement(character.Inventory, this.Content.Items, request.EntryId);
        }
        catch (InvalidOperationException ex)
        {
            return this.ManagementResponse(false, ex.Message, state, character);
        }

        var restCheck = ExplorationRules.StartRest(state, this.Content, RestKind.ShortRest);
        if (!restCheck.Success)
        {
            return this.ManagementResponse(false, restCheck.Error ?? "Could not start focused Short Rest.", state, character);
        }

        var entry = character.Inventory.Items.FirstOrDefault(item => string.Equals(item.InstanceId, request.EntryId, StringComparison.Ordinal));
        var itemName = entry is not null && this.Content.Items.TryGetValue(entry.ItemId, out var definition)
            ? definition.Name
            : request.EntryId;
        var description = $"{character.Name} proposes ending attunement to {itemName} during a focused Short Rest (1h, whole party recovery).";
        var action = this.CreatePendingSharedTimeAction(
            session,
            state,
            request.PlayerId,
            character.Id,
            character.Name,
            SharedTimeActionKind.EndAttunement,
            description,
            entryId: request.EntryId);
        if (!this.HasOtherEligibleVoter(action))
        {
            var (success, message, finalState) = this.ExecutePendingSharedTimeAction(state, action);
            if (!success || finalState is null)
            {
                return this.ManagementResponse(false, message, state, character);
            }

            var finalCharacter = finalState.Characters[character.Id];
            session.SetState(finalState);
            return this.ManagementResponse(true, message, finalState, finalCharacter);
        }

        this.QueueSharedTimeAction(action);
        var proposalMessage = $"{description} Awaiting party approval (1/{action.Voters.Count} approved).";
        return this.ManagementResponse(true, proposalMessage, state, character);
    }

    private object HandleDropInventoryItem(DropInventoryItemRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var character = ResolveOwnedCharacter(state, request.PlayerId, request.CharacterId);
        if (character is null)
        {
            return Error("character_not_found", "Character was not found.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.ManagementResponse(false, "Cannot drop items during combat.", state, character);
        }

        if (!state.Party.Active.Any(member => member.CharacterId == character.Id))
        {
            return this.ManagementResponse(false, "Character must be in the active party to drop items.", state, character);
        }

        if (TryGetIncapacitatedError(state, character.Id, out var downedError))
        {
            return this.ManagementResponse(false, downedError, state, character);
        }

        if (string.IsNullOrWhiteSpace(state.CurrentSceneId) ||
            state.Exploration is null ||
            !string.Equals(state.Exploration.SceneId, state.CurrentSceneId, StringComparison.OrdinalIgnoreCase) ||
            !state.Exploration.Positions.TryGetValue(character.Id, out var position))
        {
            return this.ManagementResponse(false, "Items can only be dropped while exploring a local scene.", state, character);
        }

        var entry = character.Inventory.Items.FirstOrDefault(item => string.Equals(item.InstanceId, request.EntryId, StringComparison.Ordinal));
        if (entry is null || entry.InstanceId is null)
        {
            return this.ManagementResponse(false, "Inventory entry was not found.", state, character);
        }

        if (!this.Content.Items.TryGetValue(entry.ItemId, out var definition))
        {
            return this.ManagementResponse(false, $"Unknown item '{entry.ItemId}'.", state, character);
        }

        if (InventoryRules.IsAttuned(character.Inventory, entry.InstanceId) && InventoryRules.IsCursedItem(definition))
        {
            return this.ManagementResponse(false, "Attunement to a cursed item cannot be ended voluntarily, so it cannot be dropped.", state, character);
        }

        if (request.Quantity < 1 || request.Quantity > entry.Quantity)
        {
            return this.ManagementResponse(false, $"Quantity must be between 1 and {entry.Quantity}.", state, character);
        }

        try
        {
            var dropped = InventoryRules.DropItem(character.Inventory, this.Content.Items, entry.InstanceId, request.Quantity);
            var updatedCharacter = character with { Inventory = dropped.Inventory };
            var label = request.Quantity > 1 ? $"{definition.Name} x{request.Quantity}" : definition.Name;
            var groundLoot = new GroundLoot(
                Guid.NewGuid(),
                state.CurrentSceneId,
                label,
                dropped.Dropped,
                0,
                position.X,
                position.Y,
                position.Z);
            var updatedState = state with
            {
                Characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updatedCharacter },
                GroundLoot = state.GroundLootItems.Append(groundLoot).ToArray(),
            };
            session.SetState(updatedState);
            return this.ManagementResponse(
                true,
                $"{character.Name} dropped {label}.",
                updatedState,
                updatedCharacter);
        }
        catch (InvalidOperationException ex)
        {
            return this.ManagementResponse(false, ex.Message, state, character);
        }
    }

    private GameCharacterManagementResponse ManagementResponse(bool success, string message, GameState state, Character character)
    {
        var snapshot = this.BuildGameSnapshot(state);
        if (success && !string.IsNullOrWhiteSpace(message))
        {
            this.AppendSessionLog(state.GameId, message);
            snapshot.RecentLog = this.GetSessionLogSnapshot(state.GameId);
        }

        return new GameCharacterManagementResponse
        {
            Success = success,
            Message = message,
            Detail = this.BuildCharacterDetail(state, character),
            Snapshot = snapshot,
        };
    }

    private bool TryCompleteFocusedShortRest(GameState state, out GameState? restedState, out string? error)
    {
        restedState = null;
        var started = ExplorationRules.StartRest(state, this.Content, RestKind.ShortRest);
        if (!started.Success)
        {
            error = started.Error ?? "Could not start Short Rest.";
            return false;
        }

        var working = ExplorationRules.AdvanceTime(started.State, 3600L);
        var completed = ExplorationRules.CompleteRest(working, this.Content);
        if (!completed.Success)
        {
            error = completed.Error ?? "Could not complete Short Rest.";
            return false;
        }

        restedState = completed.State;
        error = null;
        return true;
    }

    private static bool SameSpellSet(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        var set = new HashSet<string>(first, StringComparer.OrdinalIgnoreCase);
        return set.SetEquals(second);
    }

    private static Character? ResolveOwnedCharacter(GameState state, Guid playerId, Guid? requestedCharacterId)
    {
        if (requestedCharacterId is { } requested && requested != Guid.Empty)
        {
            if (state.Characters.TryGetValue(requested, out var found) &&
                found.OwnerId == playerId &&
                state.Party.Active.Any(member => member.CharacterId == requested))
            {
                return found;
            }

            return null;
        }

        var controlledId = GetControlledCharacterId(state, playerId);
        return controlledId != Guid.Empty && state.Characters.TryGetValue(controlledId, out var controlled) ? controlled : null;
    }

    private GameCharacterDetailResponse BuildCharacterDetail(GameState state, Character character)
    {
        var sheet = CharacterSheet.FromCharacter(character, this.Content);
        var effects = CharacterEffectRules.Derive(character, this.Content);
        var className = this.Content.Classes.TryGetValue(character.ClassId, out var classDefinition) ? classDefinition.Name : character.ClassId;
        var species = this.Content.Species.GetValueOrDefault(character.SpeciesId);
        var backgroundName = this.Content.Backgrounds.TryGetValue(character.BackgroundId, out var background) ? background.Name : character.BackgroundId;
        var resourceStates = ProgressionRules.GetFeatureResourceStates(character, this.Content);
        var resources = new Dictionary<string, FeatureResourceState>(StringComparer.OrdinalIgnoreCase);
        foreach (var resourceState in resourceStates)
        {
            resources[resourceState.FeatureId] = resourceState;
            if (this.Content.Classes.TryGetValue(resourceState.ClassId, out var resourceClass) &&
                resourceClass.Resources?.FirstOrDefault(r => string.Equals(r.Id, resourceState.FeatureId, StringComparison.OrdinalIgnoreCase)) is { FeatureId: { } owningFeatureId } &&
                !string.IsNullOrWhiteSpace(owningFeatureId))
            {
                resources[owningFeatureId] = resourceState;
            }
        }

        var features = ProgressionRules.GetUnlockedFeatures(character, this.Content)
            .Select(unlocked => new GameFeatureSummaryMessage
            {
                Id = unlocked.Feature.Id,
                Name = unlocked.Feature.Name,
                Description = this.FormatFeatureDescription(character, sheet, unlocked.Feature),
                RemainingUses = resources.TryGetValue(unlocked.Feature.Id, out var resource) ? resource.RemainingUses : null,
                MaxUses = resources.TryGetValue(unlocked.Feature.Id, out var maxResource) ? maxResource.MaxUses : null,
            })
            .ToArray();
        var effectiveCantrips = SpellRules.GetEffectiveCantrips(character, this.Content);
        var effectivePrepared = new HashSet<string>(character.Spellcasting.PreparedSpells, StringComparer.OrdinalIgnoreCase);
        effectivePrepared.UnionWith(SpellRules.GetEffectiveAlwaysPrepared(character, this.Content));
        var effectiveSpellbook = SpellRules.GetEffectiveSpellbook(character, this.Content);
        var castableSpellIds = new HashSet<string>(effectiveCantrips, StringComparer.OrdinalIgnoreCase);
        castableSpellIds.UnionWith(effectivePrepared);
        castableSpellIds.UnionWith(character.Spellcasting.Innate);
        castableSpellIds.UnionWith(effects.InnateSpells);
        castableSpellIds.UnionWith(effects.AtWillSpells);
        foreach (var grant in effects.FreeCastSpells)
        {
            castableSpellIds.Add(grant.SpellId);
        }

        if (character.Spellcasting.FreeCastUses is not null)
        {
            foreach (var key in character.Spellcasting.FreeCastUses.Keys)
            {
                var spellId = key.StartsWith("spell:", StringComparison.OrdinalIgnoreCase) ? key["spell:".Length..] : key;
                if (this.Content.Spells.ContainsKey(spellId))
                {
                    castableSpellIds.Add(spellId);
                }
            }
        }

        var knownSpellIds = new HashSet<string>(castableSpellIds, StringComparer.OrdinalIgnoreCase);
        knownSpellIds.UnionWith(effectiveSpellbook);
        var grantedFeatIds = character.Progression.FeatIds
            .Concat(effects.GrantedFeats)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var equippedByEntry = character.Inventory.Equipped
            .GroupBy(item => item.EntryId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Slot, StringComparer.Ordinal);
        var entries = new List<GameInventoryEntryMessage>();
        for (var i = 0; i < character.Inventory.Items.Count; i++)
        {
            var item = character.Inventory.Items[i];
            entries.Add(this.BuildInventoryEntryMessage(item, item.InstanceId ?? $"entry-{i}", equippedByEntry, character.Inventory.AttunedIds, character));
        }

        var equipped = character.Inventory.Equipped
            .Select(equippedItem =>
            {
                var entry = character.Inventory.Items.FirstOrDefault(item => string.Equals(item.InstanceId, equippedItem.EntryId, StringComparison.Ordinal));
                var itemId = entry?.ItemId ?? string.Empty;
                var definition = this.Content.Items.GetValueOrDefault(itemId);
                return new GameEquippedItemMessage
                {
                    Slot = (int)equippedItem.Slot,
                    EntryId = equippedItem.EntryId,
                    ItemId = itemId,
                    Name = definition?.Name ?? itemId,
                    Detail = definition is null ? null : this.BuildItemDetailMessage(definition, entry ?? new ItemEntry(itemId)),
                };
            })
            .ToArray();
        var carrying = InventoryRules.GetCarryingCapacity(character.AbilityScores, species?.Size ?? Size.Medium);
        var abilities = Enum.GetValues<Ability>().ToDictionary(
            ability => ability.ToString(),
            ability => character.AbilityScores[ability]);
        var currency = character.Inventory.Currency;
        var casterClass = this.ResolveCasterClass(character);
        var concentrationSpellId = character.Spellcasting.ActiveConcentrationSpellId;
        var concentrationSpellName = concentrationSpellId is not null && this.Content.Spells.TryGetValue(concentrationSpellId, out var concentrationSpell)
            ? concentrationSpell.Name
            : concentrationSpellId;
        var canPrepareSpells = casterClass is not null &&
                               state.ActiveCombat is null &&
                               !character.IsDead &&
                               character.CurrentHp > 0 &&
                               ExplorationRules.HasSpellPreparationWindow(state, character.Id);
        return new GameCharacterDetailResponse
        {
            CharacterId = character.Id,
            Name = character.Name,
            ClassId = character.ClassId,
            ClassName = className,
            SpeciesId = character.SpeciesId,
            SpeciesName = species?.Name ?? character.SpeciesId,
            LineageId = character.LineageId,
            BackgroundId = character.BackgroundId,
            BackgroundName = backgroundName,
            Level = character.Level,
            CurrentHp = sheet.CurrentHp,
            MaxHp = sheet.MaxHp,
            TemporaryHp = sheet.TemporaryHp,
            ArmorClass = sheet.ArmorClass ?? 10,
            Initiative = sheet.Initiative ?? 0,
            Speed = species?.Speed ?? 30,
            ProficiencyBonus = sheet.ProficiencyBonus,
            HitDie = sheet.HitDie ?? classDefinition?.HitDie ?? 0,
            AbilityScores = abilities,
            SavingThrows = sheet.Proficiencies.SavingThrows.Select(ability => ability.ToString()).ToArray(),
            Skills = sheet.Proficiencies.Skills.ToArray(),
            Features = features,
            Cantrips = effectiveCantrips
                .OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => this.Content.Spells.TryGetValue(id, out var spell) ? spell.Name : id)
                .ToArray(),
            PreparedSpells = effectivePrepared
                .OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => this.Content.Spells.TryGetValue(id, out var spell) ? spell.Name : id)
                .ToArray(),
            Spellbook = effectiveSpellbook
                .OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => this.Content.Spells.TryGetValue(id, out var spell) ? spell.Name : id)
                .ToArray(),
            Inventory = entries.ToArray(),
            Equipped = equipped,
            Currency = new Dictionary<string, int>
            {
                ["cp"] = currency.Copper,
                ["sp"] = currency.Silver,
                ["ep"] = currency.Electrum,
                ["gp"] = currency.Gold,
                ["pp"] = currency.Platinum,
            },
            TotalWeight = InventoryRules.GetTotalWeight(character.Inventory, this.Content.Items, character.Inventory.EffectiveSettings),
            CarryCapacity = carrying.CarryPounds,
            Languages = character.Languages
                .Select(id => this.Content.Languages.TryGetValue(id, out var lang) ? lang.Name : id)
                .ToArray(),
            WeaponMasteries = character.WeaponMasteries
                .Select(id =>
                {
                    if (!this.Content.Items.TryGetValue(id, out var weapon))
                    {
                        return id;
                    }

                    var mastery = weapon.Mechanics?.Weapon?.MasteryProperty;
                    return mastery is not null ? $"{weapon.Name} ({mastery})" : weapon.Name;
                })
                .ToArray(),
            WeaponMasteryReplaceOptions = this.BuildWeaponMasteryReplaceOptions(character),
            WeaponMasteryLearnOptions = this.BuildWeaponMasteryLearnOptions(character),
            ExpertiseSkills = sheet.Proficiencies.ExpertiseSkills.OrderBy(s => s, StringComparer.Ordinal).ToArray(),
            Alignment = character.Alignment is { } alignment ? CharacterAlignmentFormatting.ToDisplayName(alignment) : null,
            PassivePerception = sheet.PassivePerception,
            SpellSaveDC = sheet.SpellSaveDC,
            SpellAttackBonus = sheet.SpellAttackBonus,
            ToolProficiencies = sheet.Proficiencies.Tools
                .Select(id => this.Content.Items.TryGetValue(id, out var tool) ? tool.Name : id)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray(),
            WeaponProficiencies = sheet.Proficiencies.Weapons.OrderBy(w => w, StringComparer.Ordinal).ToArray(),
            ArmorTraining = sheet.Proficiencies.Armor.OrderBy(a => a, StringComparer.Ordinal).ToArray(),
            Feats = grantedFeatIds
                .Select(id => this.Content.Feats.TryGetValue(id, out var feat) ? feat.Name : id)
                .ToArray(),
            Traits = (species?.Traits ?? Array.Empty<TraitDefinition>())
                .Concat(species?.Lineages?.FirstOrDefault(l => string.Equals(l.Id, character.LineageId, StringComparison.OrdinalIgnoreCase))?.Traits ?? Array.Empty<TraitDefinition>())
                .Select(t => t.Name)
                .ToArray(),
            WeaponAttacks = sheet.WeaponAttacks
                .Select(a => $"{a.WeaponName}: {a.AttackBonus:+0;-0;0} to hit, {a.DamageSummary}" + (a.MasteryProperty is not null ? $" [{a.MasteryProperty}]" : string.Empty))
                .ToArray(),
            ExtraSheetRows = this.BuildExtraSheetRows(character, state),
            SpellSlots = new Dictionary<int, int>(character.Spellcasting.SlotsRemaining),
            MaxSpellSlots = sheet.SpellSlots is not null ? new Dictionary<int, int>(sheet.SpellSlots) : new Dictionary<int, int>(),
            InCombat = state.ActiveCombat is not null,
            IsStable = state.ActiveCombat is not null && state.ActiveCombat.Combatants.TryGetValue(character.Id, out var detailCombatant)
                ? detailCombatant.IsStable
                : !character.IsDead && character.CurrentHp <= 0 && state.ActiveCombat is null,
            DeathSaveSuccesses = state.ActiveCombat is not null && state.ActiveCombat.Combatants.TryGetValue(character.Id, out var detailSaves)
                ? detailSaves.DeathSaveSuccesses
                : 0,
            DeathSaveFailures = state.ActiveCombat is not null && state.ActiveCombat.Combatants.TryGetValue(character.Id, out var detailFails)
                ? detailFails.DeathSaveFailures
                : 0,
            CastableSpells = castableSpellIds
                .Where(id => this.Content.Spells.ContainsKey(id))
                .Select(id => BuildSpellOptionMessage(this.Content.Spells[id], isPrepared: true))
                .OrderBy(s => s.Level)
                .ThenBy(s => s.Name, StringComparer.Ordinal)
                .ToArray(),
            KnownSpells = knownSpellIds
                .Where(id => this.Content.Spells.ContainsKey(id))
                .Select(id =>
                {
                    var isPrepared = effectiveCantrips.Contains(id) ||
                                     effectivePrepared.Contains(id) ||
                                     effects.InnateSpells.Contains(id, StringComparer.OrdinalIgnoreCase) ||
                                     effects.AtWillSpells.Contains(id) ||
                                     effects.FreeCastSpells.Any(g => string.Equals(g.SpellId, id, StringComparison.OrdinalIgnoreCase));
                    return BuildSpellOptionMessage(this.Content.Spells[id], isPrepared);
                })
                .OrderBy(s => s.Level)
                .ThenBy(s => s.Name, StringComparer.Ordinal)
                .ToArray(),
            ExperiencePoints = character.Progression.ExperiencePoints,
            NextLevelXp = character.Level < 20 ? ProgressionRules.GetXpThreshold(character.Level + 1) : character.Progression.ExperiencePoints,
            PendingLevelUps = ProgressionRules.GetPendingLevelUps(character.Progression),
            Exhaustion = character.Exhaustion,
            IsDead = character.IsDead,
            ConcentrationSpellId = concentrationSpellId,
            ConcentrationSpellName = concentrationSpellName,
            ActiveEffects = this.BuildActiveEffectMessages(character.ActiveEffects, state),
            CanPrepareSpells = canPrepareSpells,
            PreparedSpellLimit = casterClass is null ? 0 : SpellRules.GetMaxPreparedSpells(character, this.Content, casterClass.Id),
            PrepareSpellCandidates = this.BuildPrepareSpellCandidates(character, casterClass),
            AttunedCount = character.Inventory.AttunedIds.Count,
            MaxAttuned = ClassFeatureRules.GetMaxAttunedItems(character, this.Content),
            ConcentrationDurationText = character.Spellcasting.ActiveConcentrationDuration is { } concentrationDuration
                ? FormatEffectDuration(concentrationDuration)
                : null,
            OptionActions = OptionMechanicsRules.GetOptionActions(character, this.Content)
                .Select(action => new GameOptionActionMessage
                {
                    Id = action.Id,
                    Name = action.Name,
                    Description = action.Description,
                    Kind = action.Kind,
                    Activation = action.Activation,
                    Trigger = action.Trigger,
                    Resource = action.Resource,
                    Cost = action.Cost,
                    PerTurn = action.PerTurn,
                    Recharge = action.Recharge,
                    RemainingUses = action.RemainingUses,
                    MaxUses = action.MaxUses,
                    SelectedValues = action.SelectedValues.ToArray(),
                })
                .ToArray(),
            ShortRestSwapGroups = this.BuildRestSwapGroupMessages(character, ProgressionRestKind.ShortRest),
            LongRestSwapGroups = this.BuildRestSwapGroupMessages(character, ProgressionRestKind.LongRest),
            ClassFeatures = ClassFeatureRules.GetFeatureActions(character, this.Content)
                .Select(feature => new GameClassFeatureMessage
                {
                    Id = feature.Id,
                    Name = feature.Name,
                    Description = feature.Description,
                    Activation = feature.Activation,
                    Recharge = feature.Recharge,
                    ResourceKey = feature.ResourceKey,
                    RemainingUses = feature.RemainingUses,
                    MaxUses = feature.MaxUses,
                    OptionIds = feature.OptionIds.ToArray(),
                    RequiresTarget = feature.RequiresTarget,
                    CombatOnly = feature.CombatOnly,
                })
                .ToArray(),
        };
    }

    private GameRestSwapGroupMessage[] BuildRestSwapGroupMessages(Character character, ProgressionRestKind restKind)
        => OptionMechanicsRules.GetRestSwapGroups(character, this.Content, restKind)
            .Select(group => new GameRestSwapGroupMessage
            {
                Key = group.Key,
                Title = group.Title,
                Prompt = group.Prompt,
                MinPicks = group.MinPicks,
                MaxPicks = group.MaxPicks,
                CurrentOptionIds = group.CurrentOptionIds.ToArray(),
                Options = group.Options
                    .Select(option => new GameRestSwapOptionMessage
                    {
                        Id = option.Id,
                        Name = option.Name,
                        Description = option.Description,
                    })
                    .ToArray(),
            })
            .ToArray();

    private Dictionary<string, string> BuildExtraSheetRows(Character character, GameState state)
    {
        var rows = character.CustomChoices
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .ToDictionary(
                kvp => System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(kvp.Key.Replace('-', ' ').Replace(':', ' ')),
                kvp => string.Join(", ", kvp.Value),
                StringComparer.Ordinal);
        var optionState = character.OptionState;
        if (!string.IsNullOrWhiteSpace(optionState.PactWeaponItemId))
        {
            var itemName = this.Content.Items.TryGetValue(optionState.PactWeaponItemId, out var weapon) ? weapon.Name : optionState.PactWeaponItemId;
            rows["Pact Weapon"] = string.IsNullOrWhiteSpace(optionState.PactWeaponDamageType)
                ? itemName
                : $"{itemName} ({optionState.PactWeaponDamageType})";
        }

        if (!string.IsNullOrWhiteSpace(optionState.FamiliarFormId))
        {
            var formName = this.Content.Monsters.TryGetValue(optionState.FamiliarFormId, out var monster) ? monster.Name : optionState.FamiliarFormId;
            rows["Familiar"] = formName;
        }

        if (optionState.GazeTargetId is { } gazeTargetId)
        {
            var targetName = state.Characters.TryGetValue(gazeTargetId, out var linked) ? linked.Name : gazeTargetId.ToString();
            rows["Gaze of Two Minds"] = targetName;
        }

        if (optionState.ProtectorWardIds.Count > 0)
        {
            rows["Gift of the Protectors Wards"] = string.Join(", ", optionState.ProtectorWardIds
                .Select(id => state.Characters.TryGetValue(id, out var ward) ? ward.Name : id.ToString()));
        }

        if (!string.IsNullOrWhiteSpace(optionState.FamiliarResistanceDamageType))
        {
            rows["Familiar Resistance"] = optionState.FamiliarResistanceDamageType;
        }

        return rows;
    }

    private ClassDefinition? ResolveCasterClass(Character character)
    {
        if (this.Content.Classes.TryGetValue(character.ClassId, out var direct) && direct.Spellcasting is not null)
        {
            return direct;
        }

        return character.Progression.ClassLevels
            .Where(level => level.Value > 0)
            .OrderBy(level => level.Key, StringComparer.OrdinalIgnoreCase)
            .Select(level => this.Content.Classes.GetValueOrDefault(level.Key))
            .FirstOrDefault(cls => cls?.Spellcasting is not null);
    }

    private GameWeaponMasteryOptionMessage[] BuildWeaponMasteryReplaceOptions(Character character)
        => character.WeaponMasteries
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(id =>
            {
                var definition = this.Content.Items.GetValueOrDefault(id);
                return new GameWeaponMasteryOptionMessage
                {
                    ItemId = id,
                    Name = definition?.Name ?? id,
                    MasteryProperty = definition?.Mechanics?.Weapon?.MasteryProperty?.ToString() ?? string.Empty,
                };
            })
            .OrderBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(option => option.ItemId, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    private GameWeaponMasteryOptionMessage[] BuildWeaponMasteryLearnOptions(Character character)
    {
        var proficiencies = SkillRules.DeriveProficiencies(character.ProficiencyGrants);
        var mastered = character.WeaponMasteries.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return this.Content.Items.Values
            .Where(item =>
                item.Type == ItemType.Weapon &&
                item.Mechanics?.Weapon?.MasteryProperty is not null &&
                !mastered.Contains(item.Id) &&
                SkillRules.IsProficientWithWeapon(proficiencies, item))
            .Select(item => new GameWeaponMasteryOptionMessage
            {
                ItemId = item.Id,
                Name = item.Name,
                MasteryProperty = item.Mechanics?.Weapon?.MasteryProperty?.ToString() ?? string.Empty,
            })
            .OrderBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(option => option.ItemId, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private GameSpellOptionMessage[] BuildPrepareSpellCandidates(Character character, ClassDefinition? casterClass)
    {
        if (casterClass is null)
        {
            return Array.Empty<GameSpellOptionMessage>();
        }

        var maxCastable = SpellRules.GetMaxCastableSpellLevel(character, this.Content, casterClass.Id);
        if (maxCastable <= 0)
        {
            return Array.Empty<GameSpellOptionMessage>();
        }

        IEnumerable<string> ids = SpellRules.UsesSpellbook(casterClass)
            ? character.Spellcasting.Spellbook
            : SpellRules.GetSpellList(character, this.Content, casterClass.Id).Select(spell => spell.Id);
        return ids
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(id => this.Content.Spells.TryGetValue(id, out var spell) &&
                         spell.Level >= 1 &&
                         spell.Level <= maxCastable &&
                         !character.Spellcasting.AlwaysPrepared.Contains(id, StringComparer.OrdinalIgnoreCase))
            .Select(id => BuildSpellOptionMessage(
                this.Content.Spells[id],
                character.Spellcasting.PreparedSpells.Contains(id, StringComparer.OrdinalIgnoreCase)))
            .OrderBy(spell => spell.Level)
            .ThenBy(spell => spell.Name, StringComparer.Ordinal)
            .ToArray();
    }

    private GameActiveEffectMessage[] BuildActiveEffectMessages(IReadOnlyList<ActiveEffect> effects, GameState state)
        => effects.Select(effect => this.BuildActiveEffectMessage(effect, state)).ToArray();

    private GameActiveEffectMessage BuildActiveEffectMessage(ActiveEffect effect, GameState state)
    {
        ConditionDefinition? condition = effect.ConditionId is not null && this.Content.Conditions.TryGetValue(effect.ConditionId, out var found)
            ? found
            : null;
        var name = condition?.Name ?? HumanizeIdentifier(effect.Id);
        return new GameActiveEffectMessage
        {
            Id = effect.Id,
            Name = name,
            ConditionId = effect.ConditionId,
            Description = condition?.Description ?? string.Empty,
            DurationType = (int)effect.Duration.Type,
            DurationValue = effect.Duration.Value,
            DurationBoundary = (int)effect.Duration.Boundary,
            DurationText = FormatEffectDuration(effect.Duration),
            RequiresConcentration = effect.Duration.RequiresConcentration,
            SourceName = ResolveEffectSourceName(effect.SourceId, state),
        };
    }

    private static string FormatEffectDuration(EffectDuration duration)
    {
        return duration.Type switch
        {
            Engine.Core.Domain.DurationType.Instantaneous => "Instantaneous",
            Engine.Core.Domain.DurationType.UntilDispelled => "Until dispelled",
            Engine.Core.Domain.DurationType.UntilTriggered => "Until triggered",
            Engine.Core.Domain.DurationType.Special => duration.Value > 0 ? $"Special ({duration.Value})" : "Special",
            _ => duration.Value <= 0
                ? duration.Type.ToString()
                : duration.Value == 1
                    ? $"1 {duration.Type.ToString().TrimEnd('s').ToLowerInvariant()}"
                    : $"{duration.Value} {duration.Type.ToString().ToLowerInvariant()}",
        };
    }

    private static string? ResolveEffectSourceName(string sourceId, GameState state)
    {
        if (string.IsNullOrWhiteSpace(sourceId))
        {
            return null;
        }

        if (Guid.TryParse(sourceId, out var id))
        {
            if (state.Characters.TryGetValue(id, out var character))
            {
                return character.Name;
            }

            if (state.ActiveCombat?.Combatants.TryGetValue(id, out var combatant) == true)
            {
                return combatant.Name;
            }

            return null;
        }

        return sourceId.Equals("combat", StringComparison.OrdinalIgnoreCase) ||
               sourceId.Equals("environment", StringComparison.OrdinalIgnoreCase) ||
               sourceId.Equals("trap", StringComparison.OrdinalIgnoreCase) ||
               sourceId.Equals("hazard", StringComparison.OrdinalIgnoreCase) ||
               sourceId.Equals("world", StringComparison.OrdinalIgnoreCase)
            ? "Environment"
            : null;
    }

    private static string HumanizeIdentifier(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return "Effect";
        }

        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(
            id.Replace('-', ' ').Replace('_', ' '));
    }

    private static GameSpellOptionMessage BuildSpellOptionMessage(SpellDefinition spell, bool isPrepared)
    {
        var selfOrHeal = spell.Mechanics?.Targeting.Kind is SpellTargetKind.Self ||
                         (spell.Mechanics?.Effects.Any(e => string.Equals(e.Kind, "healing", StringComparison.OrdinalIgnoreCase)) == true) ||
                         (spell.Mechanics?.Effects.All(e => !string.Equals(e.Kind, "damage", StringComparison.OrdinalIgnoreCase)) == true);
        var components = new List<string>();
        if (spell.Components.Verbal)
        {
            components.Add("V");
        }

        if (spell.Components.Somatic)
        {
            components.Add("S");
        }

        if (spell.Components.Material)
        {
            components.Add("M");
        }

        var range = spell.Range.Type switch
        {
            RangeType.Self => "Self",
            RangeType.Touch => "Touch",
            RangeType.Feet => $"{spell.Range.Value} ft",
            RangeType.Miles => $"{spell.Range.Value} mi",
            _ => spell.Range.Type.ToString(),
        };
        int? rangeFeet = spell.Range.Type switch
        {
            RangeType.Self => 0,
            RangeType.Touch => 5,
            RangeType.Feet => spell.Range.Value,
            RangeType.Miles => spell.Range.Value * 5280,
            _ => null,
        };
        var targeting = spell.Mechanics?.Targeting;
        var duration = spell.Duration.Type switch
        {
            Engine.Core.Content.DurationType.Instantaneous => "Instantaneous",
            Engine.Core.Content.DurationType.UntilDispelled => "Until dispelled",
            _ => $"{(spell.Concentration ? "Concentration, " : string.Empty)}{spell.Duration.Value} {spell.Duration.Type}",
        };
        return new GameSpellOptionMessage
        {
            SpellId = spell.Id,
            Name = spell.Name,
            Level = spell.Level,
            CastingTime = spell.CastingTime.Type.ToString(),
            TargetsSelfOrAlly = selfOrHeal,
            School = spell.School.ToString(),
            Range = range,
            Duration = duration,
            Components = string.Join(", ", components),
            Description = spell.Description,
            IsPrepared = isPrepared,
            Concentration = spell.Concentration,
            Ritual = spell.Ritual,
            Unsupported = spell.Mechanics?.Unsupported ?? false,
            UnsupportedReason = spell.Mechanics?.UnsupportedReason,
            RangeKind = spell.Range.Type.ToString(),
            RangeFeet = rangeFeet,
            TargetingKind = targeting?.Kind.ToString() ?? string.Empty,
            AreaShape = targeting?.Shape,
            AreaSizeFeet = targeting?.SizeFeet,
            MaxTargets = targeting?.MaxTargets,
        };
    }

    private GameInventoryEntryMessage BuildInventoryEntryMessage(
        ItemEntry item,
        string entryId,
        IReadOnlyDictionary<string, EquipmentSlot> equippedByEntry,
        IReadOnlyList<string> attunedIds,
        Character? attunementViewer = null)
    {
        var definition = this.Content.Items.GetValueOrDefault(item.ItemId);
        var allowedSlots = definition is null
            ? Array.Empty<int>()
            : InventoryRules.GetAllowedEquipmentSlots(definition).Select(slot => (int)slot).ToArray();
        var contents = (item.Contents ?? Array.Empty<ItemEntry>())
            .Select((content, index) => this.BuildInventoryEntryMessage(content, content.InstanceId ?? $"{entryId}-content-{index}", equippedByEntry, attunedIds, attunementViewer))
            .ToArray();
        var (isUsable, targetsEnemy) = ClassifyUsableItem(definition, item.Charges);
        return new GameInventoryEntryMessage
        {
            EntryId = entryId,
            ItemId = item.ItemId,
            Name = definition?.Name ?? item.ItemId,
            Quantity = item.Quantity,
            Weight = definition is null ? 0.0 : definition.Weight * item.Quantity,
            Description = definition?.Description ?? string.Empty,
            EquippedSlot = equippedByEntry.TryGetValue(entryId, out var slot) ? (int)slot : null,
            Attuned = attunedIds.Contains(entryId, StringComparer.Ordinal),
            Charges = item.Charges,
            IsContainer = definition?.Mechanics?.Container is not null,
            Contents = contents,
            AllowedSlots = allowedSlots,
            IsUsable = isUsable,
            TargetsEnemy = targetsEnemy,
            RequiresAttunement = definition is not null && InventoryRules.RequiresAttunement(definition),
            AttunementPrerequisite = definition is null ? null : InventoryRules.DescribeAttunementPrerequisites(definition, this.Content),
            IsCursed = definition is not null && InventoryRules.IsCursedItem(definition),
            Detail = definition is null ? null : this.BuildItemDetailMessage(definition, item),
            AttunementPrerequisitesMet = definition is null || attunementViewer is null || InventoryRules.MeetsAttunementPrerequisites(attunementViewer, definition, this.Content),
        };
    }

    private GameItemDetailMessage BuildItemDetailMessage(ItemDefinition definition, ItemEntry entry)
    {
        var weapon = definition.Mechanics?.Weapon;
        var armor = definition.Mechanics?.Armor;
        var properties = definition.Properties;
        var container = definition.Mechanics?.Container;
        var magic = definition.Mechanics?.Magic;
        var containerUsage = container is not null
            ? InventoryRules.GetContainerUsage(entry, this.Content.Items)
            : new ContainerUsage(0, 0);
        DiceExpression? damage = weapon?.Damage ?? properties?.Damage;
        var damageType = weapon?.DamageType ?? properties?.DamageType;
        var armorType = armor?.ArmorType ?? properties?.ArmorType?.ToString();
        var baseArmorClass = armor?.BaseArmorClass ?? properties?.ArmorClass;
        var strengthRequirement = armor?.StrengthRequirement ?? properties?.StrengthRequirement;
        var stealthDisadvantage = armor?.StealthDisadvantage ?? properties?.StealthDisadvantage ?? false;
        var weaponProperties = weapon?.Properties
            ?? properties?.WeaponProperties
            ?? Array.Empty<WeaponProperty>();
        var category = !string.IsNullOrWhiteSpace(weapon?.Category)
            ? weapon!.Category
            : armorType ?? definition.Type.ToString();
        return new GameItemDetailMessage
        {
            Type = definition.Type.ToString(),
            Category = category,
            Rarity = definition.Rarity.ToString(),
            ValueCopper = Math.Max(0, definition.Value),
            Weight = Math.Max(0, definition.Weight),
            Size = InventoryRules.GetItemSize(definition).ToString(),
            AllowedSlots = InventoryRules.GetAllowedEquipmentSlots(definition).Select(slot => (int)slot).ToArray(),
            Damage = damage.HasValue ? FormatDiceExpression(damage.Value) : null,
            DamageType = damageType?.ToString(),
            VersatileDamage = weapon?.VersatileDamage,
            WeaponProperties = weaponProperties.Select(property => property.ToString()).ToArray(),
            MasteryProperty = weapon?.MasteryProperty?.ToString(),
            RangeNormalFeet = weapon?.RangeNormalFeet,
            RangeLongFeet = weapon?.RangeLongFeet,
            AmmunitionType = weapon?.AmmunitionType,
            ArmorType = armorType,
            BaseArmorClass = baseArmorClass,
            ArmorClassBonus = armor?.ArmorClassBonus,
            StrengthRequirement = strengthRequirement,
            StealthDisadvantage = stealthDisadvantage,
            Effects = (definition.Mechanics?.Effects ?? Array.Empty<string>()).ToArray(),
            RequiresAttunement = InventoryRules.RequiresAttunement(definition),
            AttunementPrerequisite = InventoryRules.DescribeAttunementPrerequisites(definition, this.Content),
            MaxCharges = magic?.MaxCharges,
            Recharge = magic?.Recharge,
            ToolCategory = definition.Mechanics?.ToolCategory,
            ToolAbility = ResolveToolAbility(definition).ToString(),
            ToolUse = definition.Mechanics?.ToolUse,
            ToolProficiencyId = string.IsNullOrWhiteSpace(definition.Mechanics?.ToolProficiencyId)
                ? (definition.Type == ItemType.Tool ? definition.Id : null)
                : definition.Mechanics!.ToolProficiencyId,
            IsContainer = container is not null,
            ContainerCapacityWeightLb = container?.CapacityWeightLb,
            ContainerUsedWeightLb = containerUsage.UsedWeightLb,
            ContainerCapacityCount = container?.CapacityCount,
            ContainerUsedCount = containerUsage.UsedCount,
            ContainerAllowedItemType = container?.AllowedItemType,
            ContainerMaxItemSize = container?.MaxItemSize?.ToString(),
            ContainerExtradimensional = container?.Extradimensional ?? false,
            ContainerWeightlessContents = container?.WeightlessContents ?? false,
            SpellId = magic?.SpellId,
            ChargesPerCast = magic?.ChargesPerCast,
            SpellCastLevel = magic?.SpellCastLevel,
            Unsupported = definition.Mechanics?.Unsupported ?? false,
            UnsupportedReason = definition.Mechanics?.UnsupportedReason,
            Description = definition.Description,
        };
    }

    private static Ability ResolveToolAbility(ItemDefinition item)
    {
        if (!string.IsNullOrWhiteSpace(item.Mechanics?.ToolAbility) &&
            Enum.TryParse<Ability>(item.Mechanics.ToolAbility, ignoreCase: true, out var parsed))
        {
            return parsed;
        }

        return item.Mechanics?.ToolCategory switch
        {
            "GamingSet" => Ability.Intelligence,
            "MusicalInstrument" => Ability.Charisma,
            "ArtisansTools" => Ability.Intelligence,
            "Tools" => Ability.Dexterity,
            _ => Ability.Charisma,
        };
    }

    private static string FormatDiceExpression(DiceExpression expression)
    {
        var text = expression.ToString();
        return text.EndsWith("+0", StringComparison.Ordinal) ? text[..^2] : text;
    }

    private static (bool IsUsable, bool TargetsEnemy) ClassifyUsableItem(ItemDefinition? item, int charges)
    {
        if (item is null)
        {
            return (false, false);
        }

        var id = item.Id.ToLowerInvariant();
        if (id is "acid" or "alchemists-fire" or "holy-water" or "oil" or "caltrops" or "ball-bearings")
        {
            return (true, true);
        }

        if (id is "healers-kit" or "antitoxin" or "torch" or "candle" or "lantern-hooded" or "lantern-bullseye")
        {
            return (true, false);
        }

        if (item.Type is ItemType.Potion or ItemType.Food ||
            id is "waterskin" or "rations" or "ale-mug" or "bread-loaf" ||
            (item.Mechanics?.Effects?.Any(effect => effect.StartsWith("consumable:", StringComparison.OrdinalIgnoreCase)) == true))
        {
            return (true, false);
        }

        if (item.Type == ItemType.Scroll)
        {
            return (true, false);
        }

        if (item.Type == ItemType.Wand || charges > 0 || item.Mechanics?.Magic?.MaxCharges is > 0)
        {
            var offensiveWand = id.Contains("fireball", StringComparison.Ordinal) ||
                                id.Contains("lightning", StringComparison.Ordinal) ||
                                id.Contains("fear", StringComparison.Ordinal) ||
                                id.Contains("binding", StringComparison.Ordinal) ||
                                id.Contains("magic-missile", StringComparison.Ordinal);
            return (true, offensiveWand);
        }

        return (false, false);
    }

    private object HandleCombatSpecialAction(CombatSpecialActionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is null)
        {
            return this.ActionResult(false, "No active combat.", this.BuildGameSnapshot(state));
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to act.", this.BuildGameSnapshot(state));
        }

        var requestedAction = request.Action.Trim().ToLowerInvariant();
        var isStand = requestedAction == "stand";
        var kind = requestedAction switch
        {
            "dash" => CombatActionKind.Dash,
            "dodge" => CombatActionKind.Dodge,
            "disengage" => CombatActionKind.Disengage,
            "hide" => CombatActionKind.Hide,
            "help" => CombatActionKind.Help,
            "shove" => CombatActionKind.Shove,
            "grapple" => CombatActionKind.Grapple,
            "search" => CombatActionKind.Search,
            "study" => CombatActionKind.Study,
            "utilize" => CombatActionKind.Utilize,
            "flee" => CombatActionKind.Flee,
            "stand" => CombatActionKind.Move,
            _ => (CombatActionKind?)null,
        };
        if (kind is null)
        {
            return this.ActionResult(false, $"Unsupported combat action '{request.Action}'.", this.BuildGameSnapshot(state));
        }

        GridPosition? standDestination = isStand && state.ActiveCombat.Combatants.TryGetValue(actorId, out var standActor)
            ? standActor.Position
            : null;
        var (updated, message, success) = this.ApplyCombatAndAdvance(
            state,
            new CombatAction(
                kind.Value,
                actorId,
                TargetId: request.TargetId,
                ActionName: request.Operation,
                SkillId: request.SkillId,
                ObjectId: request.ObjectId,
                Destination: standDestination));
        session.SetState(updated);
        if (kind == CombatActionKind.Hide && success)
        {
            this.AppendSessionLog(updated.GameId, message, request.PlayerId);
            var hideSnapshot = this.BuildGameSnapshot(updated, observerPlayerId: request.PlayerId);
            hideSnapshot.RecentLog = this.GetSessionLogSnapshot(updated.GameId, request.PlayerId);
            return new GameActionResponse { Success = true, Message = message, Snapshot = hideSnapshot };
        }

        return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
    }

    private object HandleCombatBonusAction(CombatBonusActionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var combat = state.ActiveCombat;
        if (combat is null)
        {
            return this.ActionResult(false, "No active combat.", this.BuildGameSnapshot(state));
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !combat.Combatants.TryGetValue(actorId, out var combatant) || !state.Characters.TryGetValue(actorId, out var character))
        {
            return this.ActionResult(false, "No active character available for a bonus action.", this.BuildGameSnapshot(state));
        }

        if (combat.CurrentActorId != actorId)
        {
            return this.ActionResult(false, "It is not this combatant's turn.", this.BuildGameSnapshot(state));
        }

        var allowance = combat.Allowances.TryGetValue(actorId, out var found) ? found : CombatantAllowances.None;
        if (allowance.BonusActions < 1)
        {
            return this.ActionResult(false, "No Bonus Action remaining.", this.BuildGameSnapshot(state));
        }

        var action = request.Action.Trim().ToLowerInvariant();
        if (action == "offhand-attack")
        {
            if (request.TargetId is not { } targetId || targetId == Guid.Empty)
            {
                return this.ActionResult(false, "Off-hand attack requires a target.", this.BuildGameSnapshot(state));
            }

            var (updated, message, success) = this.ApplyCombatAndAdvance(
                state,
                new CombatAction(CombatActionKind.OffhandAttack, actorId, TargetId: targetId));
            session.SetState(updated);
            return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
        }

        if (action == "second-wind")
        {
            var resources = ProgressionRules.GetFeatureResourceStates(character, this.Content);
            var secondWind = resources.FirstOrDefault(item => string.Equals(item.FeatureId, "second-wind-1", StringComparison.OrdinalIgnoreCase));
            if (secondWind is null || secondWind.RemainingUses <= 0)
            {
                return this.ActionResult(false, "Second Wind has no uses remaining.", this.BuildGameSnapshot(state));
            }

            var used = ProgressionRules.UseFeatureResource(character, this.Content, secondWind.FeatureId);
            var (healRoll, nextRng) = state.Rng.Roll(DiceExpression.Parse($"1d10+{character.Level}"));
            var healed = Math.Min(combatant.MaxHp, combatant.Hp + Math.Max(0, healRoll.Total));
            var updatedCharacter = used.Character with { CurrentHp = healed };
            var updatedCombatant = combatant with { Hp = healed, Character = updatedCharacter };
            var updatedCombat = combat.WithCombatant(updatedCombatant);
            var allowances = new Dictionary<Guid, CombatantAllowances>(updatedCombat.Allowances)
            {
                [actorId] = allowance with { BonusActions = allowance.BonusActions - 1 },
            };
            updatedCombat = updatedCombat with { Allowances = allowances };
            var updatedCharacters = new Dictionary<Guid, Character>(state.Characters) { [actorId] = updatedCharacter };
            var updatedState = state with { ActiveCombat = updatedCombat, Characters = updatedCharacters, Rng = nextRng };
            session.SetState(updatedState);
            return this.ActionResult(true, $"Second Wind heals {healed - combatant.Hp} HP ({secondWind.RemainingUses - 1} use(s) left).", this.BuildGameSnapshot(updatedState));
        }

        if (action is "cunning-hide" or "steady-aim")
        {
            var featureId = action == "cunning-hide" ? "cunning-action-2" : "steady-aim-3";
            var featureOption = action == "cunning-hide" ? "hide" : null;
            var (updated, message, success) = this.ApplyCombatAndAdvance(
                state,
                new CombatAction(
                    CombatActionKind.UseFeature,
                    actorId,
                    FeatureId: featureId,
                    FeatureOptionId: featureOption));
            session.SetState(updated);
            return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
        }

        if (action == "cunning-dash" || action == "cunning-disengage")
        {
            var hasCunningAction = ProgressionRules.GetUnlockedFeatures(character, this.Content)
                .Any(feature => string.Equals(feature.Feature.Name, "Cunning Action", StringComparison.OrdinalIgnoreCase));
            if (!hasCunningAction)
            {
                return this.ActionResult(false, "Cunning Action is not available to this character.", this.BuildGameSnapshot(state));
            }

            var updatedCombat = combat;
            if (action == "cunning-dash")
            {
                var allowances = new Dictionary<Guid, CombatantAllowances>(combat.Allowances)
                {
                    [actorId] = allowance with
                    {
                        BonusActions = allowance.BonusActions - 1,
                        MovementFeet = allowance.MovementFeet + combatant.Speed,
                    },
                };
                updatedCombat = combat with { Allowances = allowances };
            }
            else
            {
                var allowances = new Dictionary<Guid, CombatantAllowances>(combat.Allowances)
                {
                    [actorId] = allowance with { BonusActions = allowance.BonusActions - 1 },
                };
                updatedCombat = combat.WithCombatant(combatant with { IsDisengaged = true }) with { Allowances = allowances };
            }

            var updatedState = state with { ActiveCombat = updatedCombat };
            session.SetState(updatedState);
            var verb = action == "cunning-dash" ? "Dashes as a Bonus Action" : "Disengages as a Bonus Action";
            return this.ActionResult(true, $"{combatant.Name} {verb}.", this.BuildGameSnapshot(updatedState));
        }

        return this.ActionResult(false, $"Unsupported bonus action '{request.Action}'.", this.BuildGameSnapshot(state));
    }

    private string? ValidateCombatActionTargets(GameState state, GameContent content, CombatAction action)
    {
        var combat = state.ActiveCombat;
        if (combat is null || !combat.Combatants.TryGetValue(action.ActorId, out var actor))
        {
            return null;
        }

        if (action.Kind == CombatActionKind.CastSpell &&
            action.Origin is not null)
        {
            return null;
        }

        if (action.Kind == CombatActionKind.CastSpell &&
            !string.IsNullOrWhiteSpace(action.SpellId) &&
            content.Spells.TryGetValue(action.SpellId, out var spell) &&
            spell.Mechanics?.Targeting.Kind == SpellTargetKind.Area)
        {
            return null;
        }

        var targetIds = new List<Guid>();
        if (action.TargetId is { } singleTarget)
        {
            targetIds.Add(singleTarget);
        }

        if (action.TargetIds is not null)
        {
            targetIds.AddRange(action.TargetIds);
        }

        foreach (var targetId in targetIds.Distinct())
        {
            if (!combat.Combatants.TryGetValue(targetId, out var target) ||
                target.Id == actor.Id ||
                string.Equals(target.Team, actor.Team, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!this.IsActorAwareOfCombatant(state, content, combat, actor, target))
            {
                return "Target is not visible.";
            }
        }

        return null;
    }

    private bool IsActorAwareOfCombatant(
        GameState state,
        GameContent content,
        CombatState combat,
        CombatantState actor,
        CombatantState target)
    {
        if (combat.HiddenStates.ContainsKey(target.Id))
        {
            return false;
        }

        var scene = !string.IsNullOrWhiteSpace(state.CurrentSceneId) && content.Scenes.TryGetValue(state.CurrentSceneId, out var foundScene)
            ? foundScene
            : null;
        if (scene is null || !IsValidVisibilityCell(scene, target.Position))
        {
            return true;
        }

        var doors = state.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
        CreatureVision vision;
        int passive;
        if (actor.Character is not null)
        {
            vision = ExplorationRules.GetCharacterVision(actor.Character, content);
            passive = StealthRules.GetCharacterPassivePerception(actor.Character, content);
        }
        else if (!string.IsNullOrWhiteSpace(actor.MonsterId) && content.Monsters.TryGetValue(actor.MonsterId, out var monster))
        {
            vision = ExplorationRules.GetMonsterVision(monster);
            passive = StealthRules.GetMonsterPassivePerception(monster);
        }
        else
        {
            return true;
        }

        return StealthRules.IsAwareOfCreature(
            scene,
            content,
            doors,
            actor.Position,
            vision,
            passive,
            target.Position,
            targetHidden: false);
    }

    private (GameState State, string Message, bool Success) ApplyCombatAndAdvance(GameState state, CombatAction action)
    {
        if (state.ActiveCombat is null)
        {
            return (state, "No active combat.", false);
        }

        var sessionContent = this.GetContentForGame(state.GameId);
        var targetError = this.ValidateCombatActionTargets(state, sessionContent, action);
        if (targetError is not null)
        {
            return (state, targetError, false);
        }

        var result = CombatRules.Apply(state.ActiveCombat, action, this.BuildCombatContext(state, sessionContent), state.Rng);
        if (!result.Success)
        {
            return (state, result.Error ?? "Combat action failed.", false);
        }

        var messages = new List<string>();
        messages.AddRange(this.DescribeCombatEvents(result.Events, result.State, state));
        var updated = ApplyCombatResult(state, result.State, result.Rng);
        updated = this.ApplyCombatObjectEvents(updated, result.Events);
        updated = this.ResolveAutomaticCombatReactions(updated, messages);
        if (updated.ActiveCombat is not null && updated.ActiveCombat.Phase == CombatPhase.Active)
        {
            updated = this.RunAutomaticMonsterTurns(updated, messages);
            updated = this.ResolveAutomaticCombatReactions(updated, messages);
        }

        if (state.ActiveCombat is not null && updated.ActiveCombat is null)
        {
            messages.Add("Combat ended.");
            updated = this.AwardPostCombatXpAndLoot(updated, state.ActiveCombat, result.State, messages);
            var world = this.GetWorldRuntime(updated.GameId, sessionContent);
            var leader = updated.Party.Active
                .Select(m => updated.Characters.GetValueOrDefault(m.CharacterId))
                .FirstOrDefault(c => c is not null);
            var livingOpponents = result.State.Combatants.Values.Any(c =>
                !c.IsPlayerCharacter && !c.IsDead && c.Hp > 0);
            if (livingOpponents)
            {
                messages.Add("You escaped from combat.");
            }

            if (leader is not null && !livingOpponents)
            {
                foreach (var deadEnemy in result.State.Combatants.Values.Where(c => !c.IsPlayerCharacter && (c.IsDead || c.Hp <= 0)))
                {
                    var monsterId = deadEnemy.MonsterId ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(monsterId))
                    {
                        (updated, leader) = world.RecordMonsterKill(monsterId, updated, leader, sessionContent, messages);
                    }
                }

                if (updated.CurrentSceneId is { Length: > 0 } clearedSceneId)
                {
                    (updated, leader) = world.RecordSiteCleared(clearedSceneId, updated, leader, sessionContent, messages);
                }
            }
        }

        return (updated, messages.Count == 0 ? "Action resolved." : string.Join(" ", messages.Distinct()), true);
    }

    private GameState ApplyCombatResult(GameState state, CombatState combat, RngState rng)
    {
        var updates = CombatRules.GetCharacterUpdates(combat);
        var characters = new Dictionary<Guid, Character>(state.Characters);
        foreach (var update in updates)
        {
            characters[update.Key] = update.Value;
        }

        var exploration = state.Exploration;
        if (exploration is not null)
        {
            var positions = new Dictionary<Guid, GridPosition>(exploration.Positions);
            var hidden = new Dictionary<Guid, HiddenCreatureState>(exploration.HiddenStates);
            foreach (var combatant in combat.Combatants.Values.Where(c => c.IsPlayerCharacter))
            {
                positions[combatant.Id] = combatant.Position;
                if (combat.HiddenStates.TryGetValue(combatant.Id, out var hiddenState))
                {
                    hidden[combatant.Id] = hiddenState;
                }
                else
                {
                    hidden.Remove(combatant.Id);
                }
            }

            exploration = exploration with { Positions = positions, HiddenCreatures = hidden };
        }

        var updated = state with
        {
            ActiveCombat = combat.Phase == CombatPhase.Ended ? null : combat,
            Rng = rng,
            Characters = characters,
            Exploration = exploration,
        };
        if (combat.Phase == CombatPhase.Ended)
        {
            updated = StealthRules.RefreshExplorationHidden(updated, this.GetContentForGame(state.GameId));
        }

        return ExplorationRules.ClearSpellPreparationWindows(updated);
    }

    private CombatContext BuildCombatContext(GameState state, GameContent content)
    {
        var scene = !string.IsNullOrWhiteSpace(state.CurrentSceneId) && content.Scenes.TryGetValue(state.CurrentSceneId, out var found)
            ? found
            : null;
        return new CombatContext(content, scene, state.Exploration, state.GroundLootItems);
    }

    private GameState ResolveAutomaticCombatReactions(GameState state, List<string> messages)
    {
        var sessionContent = this.GetContentForGame(state.GameId);
        for (var guard = 0; guard < 64; guard++)
        {
            var combat = state.ActiveCombat;
            if (combat is null ||
                combat.Phase != CombatPhase.AwaitingReaction ||
                combat.TopPendingReaction is not { } pending ||
                pending.ReactorId is not { } reactorId)
            {
                break;
            }

            var combatant = combat.Combatants.GetValueOrDefault(reactorId);
            if (combatant is null)
            {
                break;
            }

            bool accept;
            if (!combatant.IsPlayerCharacter)
            {
                accept = true;
            }
            else
            {
                var owner = state.Party.Active.FirstOrDefault(member => member.CharacterId == reactorId);
                if (owner is null || !this.offlinePlayers.ContainsKey(owner.OwnerId))
                {
                    break;
                }

                accept = false;
            }

            var result = CombatRules.Apply(
                combat,
                new CombatAction(
                    CombatActionKind.ReactionResponse,
                    reactorId,
                    PendingReactionId: pending.Id,
                    AcceptReaction: accept),
                this.BuildCombatContext(state, sessionContent),
                state.Rng);
            if (!result.Success)
            {
                break;
            }

            messages.AddRange(this.DescribeCombatEvents(result.Events, result.State, state));
            state = this.ApplyCombatResult(state, result.State, result.Rng);
            state = this.ApplyCombatObjectEvents(state, result.Events);
        }

        return state;
    }

    private GameState ApplyCombatObjectEvents(GameState state, IReadOnlyList<CombatEvent>? events)
    {
        if (events is null || events.Count == 0)
        {
            return state;
        }

        var exploration = state.Exploration ?? ExplorationState.Empty;
        var traps = new Dictionary<string, TrapRuntimeState>(exploration.Traps, StringComparer.OrdinalIgnoreCase);
        var doors = new Dictionary<string, DoorRuntimeState>(exploration.Doors, StringComparer.OrdinalIgnoreCase);
        var explorationChanged = false;
        var groundLoot = state.GroundLootItems.ToList();
        var lootChanged = false;
        Dictionary<Guid, Character>? characters = null;
        var combat = state.ActiveCombat;
        var combatChanged = false;
        foreach (var ev in events)
        {
            switch (ev.Kind)
            {
                case "trap_detected":
                    if (!string.IsNullOrWhiteSpace(ev.Message))
                    {
                        var existing = traps.GetValueOrDefault(ev.Message) ?? new TrapRuntimeState(ev.Message);
                        traps[ev.Message] = existing with { Detected = true };
                        explorationChanged = true;
                    }

                    break;
                case "secret_door_discovered":
                    if (!string.IsNullOrWhiteSpace(ev.Message))
                    {
                        var existing = doors.GetValueOrDefault(ev.Message) ?? new DoorRuntimeState(ev.Message);
                        doors[ev.Message] = existing with { Discovered = true };
                        explorationChanged = true;
                    }

                    break;
                case "door_opened":
                    if (!string.IsNullOrWhiteSpace(ev.Message))
                    {
                        var existing = doors.GetValueOrDefault(ev.Message) ?? new DoorRuntimeState(ev.Message);
                        doors[ev.Message] = existing with { Open = true };
                        explorationChanged = true;
                    }

                    break;
                case "door_closed":
                    if (!string.IsNullOrWhiteSpace(ev.Message))
                    {
                        var existing = doors.GetValueOrDefault(ev.Message) ?? new DoorRuntimeState(ev.Message);
                        doors[ev.Message] = existing with { Open = false };
                        explorationChanged = true;
                    }

                    break;
                case "door_unlocked":
                    if (!string.IsNullOrWhiteSpace(ev.Message))
                    {
                        var existing = doors.GetValueOrDefault(ev.Message) ?? new DoorRuntimeState(ev.Message);
                        doors[ev.Message] = existing with { Unlocked = true };
                        explorationChanged = true;
                    }

                    break;
                case "trap_disarmed":
                    if (!string.IsNullOrWhiteSpace(ev.Message))
                    {
                        var existing = traps.GetValueOrDefault(ev.Message) ?? new TrapRuntimeState(ev.Message);
                        traps[ev.Message] = existing with { Disarmed = true };
                        explorationChanged = true;
                    }

                    break;
                case "loot_picked_up":
                    if (ev.ActorId is { } looterId &&
                        Guid.TryParse(ev.Message, out var lootId) &&
                        state.Characters.TryGetValue(looterId, out var looter))
                    {
                        var index = groundLoot.FindIndex(loot => loot.LootId == lootId);
                        if (index >= 0)
                        {
                            var drop = groundLoot[index];
                            groundLoot.RemoveAt(index);
                            lootChanged = true;
                            var inventory = looter.Inventory;
                            if (drop.CurrencyCopper > 0)
                            {
                                inventory = InventoryRules.AddCurrency(inventory, Currency.FromCopper(drop.CurrencyCopper));
                            }

                            if (drop.Item is not null && drop.Item.Quantity > 0 && this.Content.Items.ContainsKey(drop.Item.ItemId))
                            {
                                inventory = InventoryRules.PickUpItem(inventory, this.Content.Items, drop.Item).Inventory;
                            }

                            looter = looter with { Inventory = inventory };
                            characters ??= new Dictionary<Guid, Character>(state.Characters);
                            characters[looterId] = looter;
                            if (combat is not null && combat.Combatants.TryGetValue(looterId, out var looterCombatant))
                            {
                                combat = combat.WithCombatant(looterCombatant with { Character = looter });
                                combatChanged = true;
                            }
                        }
                    }

                    break;
            }
        }

        if (explorationChanged)
        {
            state = state with { Exploration = exploration with { Traps = traps, Doors = doors } };
        }

        if (lootChanged)
        {
            state = state with { GroundLoot = groundLoot.ToArray() };
        }

        if (characters is not null)
        {
            state = state with { Characters = characters };
        }

        if (combatChanged)
        {
            state = state with { ActiveCombat = combat };
        }

        return state;
    }

    private GameState RunAutomaticMonsterTurns(GameState state, List<string> messages)
    {
        var content = this.GetContentForGame(state.GameId);
        for (var guard = 0; guard < 24; guard++)
        {
            var combat = state.ActiveCombat;
            if (combat is null || combat.Phase != CombatPhase.Active)
            {
                break;
            }

            var actorId = combat.CurrentActorId;
            if (actorId is null || !combat.Combatants.TryGetValue(actorId.Value, out var actor) || actor.IsPlayerCharacter || actor.IsDead || actor.Hp <= 0)
            {
                break;
            }

            if (actor.ActiveEffects.Any(effect => string.Equals(effect.ConditionId, "prone", StringComparison.OrdinalIgnoreCase)))
            {
                var standResult = CombatRules.Apply(
                    combat,
                    new CombatAction(CombatActionKind.Move, actor.Id, Destination: actor.Position),
                    this.BuildCombatContext(state, content),
                    state.Rng);
                if (standResult.Success)
                {
                    messages.AddRange(this.DescribeCombatEvents(standResult.Events, standResult.State, state));
                    state = this.ApplyCombatResult(state, standResult.State, standResult.Rng);
                    combat = state.ActiveCombat!;
                    actor = combat.Combatants[actorId.Value];
                }
            }

            var target = this.SelectAwarePlayerTarget(state, content, combat, actor);
            if (target is null)
            {
                if (combat.Allowances.TryGetValue(actor.Id, out var searchAllowance) && searchAllowance.Actions > 0)
                {
                    var searchResult = CombatRules.Apply(
                        combat,
                        new CombatAction(CombatActionKind.Search, actor.Id, SkillId: SkillIds.Perception),
                        this.BuildCombatContext(state, content),
                        state.Rng);
                    if (searchResult.Success)
                    {
                        messages.AddRange(this.DescribeCombatEvents(searchResult.Events, searchResult.State, state));
                        state = this.ApplyCombatResult(state, searchResult.State, searchResult.Rng);
                        state = this.ApplyCombatObjectEvents(state, searchResult.Events);
                    }
                }
            }
            else if (GridDistance(actor.Position, target.Position) > 1)
            {
                var dx = Math.Sign(target.Position.X - actor.Position.X);
                var dy = Math.Sign(target.Position.Y - actor.Position.Y);
                var candidates = new[]
                {
                    new GridPosition(actor.Position.X + dx, actor.Position.Y + dy),
                    new GridPosition(actor.Position.X + dx, actor.Position.Y),
                    new GridPosition(actor.Position.X, actor.Position.Y + dy),
                };
                foreach (var candidate in candidates)
                {
                    var moveResult = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Move, actor.Id, Destination: candidate), this.BuildCombatContext(state, content), state.Rng);
                    if (moveResult.Success)
                    {
                        messages.AddRange(this.DescribeCombatEvents(moveResult.Events, moveResult.State, state));
                        state = this.ApplyCombatResult(state, moveResult.State, moveResult.Rng);
                        state = this.ApplyCombatObjectEvents(state, moveResult.Events);
                        break;
                    }
                }
            }

            combat = state.ActiveCombat;
            if (combat is null || combat.Phase != CombatPhase.Active || combat.CurrentActorId != actorId)
            {
                if (state.ActiveCombat is null)
                {
                    break;
                }

                if (combat?.Phase == CombatPhase.AwaitingReaction)
                {
                    break;
                }

                continue;
            }

            actor = combat.Combatants[actorId.Value];
            target = this.SelectAwarePlayerTarget(state, content, combat, actor);
            if (target is not null && GridDistance(actor.Position, target.Position) <= 1 && combat.Allowances.TryGetValue(actor.Id, out var allowances) && allowances.Actions > 0)
            {
                var actionId = actor.MonsterId is not null && content.Monsters.TryGetValue(actor.MonsterId, out var monster)
                    ? (monster.Actions.FirstOrDefault(a => a.Mechanics?.AttackBonus is not null || a.Mechanics?.SaveDC is not null)?.Id ?? monster.Actions.FirstOrDefault()?.Id)
                    : null;
                if (!string.IsNullOrWhiteSpace(actionId))
                {
                    var attackResult = CombatRules.Apply(
                        combat,
                        new CombatAction(CombatActionKind.Attack, actor.Id, TargetId: target.Id, ActionName: actionId),
                        this.BuildCombatContext(state, content),
                        state.Rng);
                    if (attackResult.Success)
                    {
                        messages.AddRange(this.DescribeCombatEvents(attackResult.Events, attackResult.State, state));
                        state = this.ApplyCombatResult(state, attackResult.State, attackResult.Rng);
                        state = this.ApplyCombatObjectEvents(state, attackResult.Events);
                    }
                }
            }

            combat = state.ActiveCombat;
            if (combat is null || combat.Phase != CombatPhase.Active)
            {
                break;
            }

            var endTurn = CombatRules.Apply(combat, new CombatAction(CombatActionKind.EndTurn, actorId.Value), this.BuildCombatContext(state, content), state.Rng);
            if (!endTurn.Success)
            {
                break;
            }

            messages.AddRange(this.DescribeCombatEvents(endTurn.Events, endTurn.State, state));
            state = this.ApplyCombatResult(state, endTurn.State, endTurn.Rng);
            state = this.ApplyCombatObjectEvents(state, endTurn.Events);
            if (state.ActiveCombat is null || state.ActiveCombat.Phase == CombatPhase.AwaitingReaction)
            {
                break;
            }
        }

        return state;
    }

    private CombatantState? SelectAwarePlayerTarget(
        GameState state,
        GameContent content,
        CombatState combat,
        CombatantState actor)
    {
        return combat.Combatants.Values
            .Where(candidate => candidate.IsPlayerCharacter && !candidate.IsDead && candidate.Hp > 0)
            .Where(candidate => this.IsMonsterAwareOfCombatant(state, content, combat, actor, candidate))
            .OrderBy(candidate => GridDistance(candidate.Position, actor.Position))
            .ThenBy(candidate => candidate.Id)
            .FirstOrDefault();
    }

    private bool IsMonsterAwareOfCombatant(
        GameState state,
        GameContent content,
        CombatState combat,
        CombatantState monster,
        CombatantState candidate)
    {
        if (combat.HiddenStates.ContainsKey(candidate.Id))
        {
            return false;
        }

        var scene = !string.IsNullOrWhiteSpace(state.CurrentSceneId) && content.Scenes.TryGetValue(state.CurrentSceneId, out var foundScene)
            ? foundScene
            : null;
        if (scene is null || !IsValidVisibilityCell(scene, candidate.Position))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(monster.MonsterId) || !content.Monsters.TryGetValue(monster.MonsterId, out var definition))
        {
            return true;
        }

        var doors = state.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
        return StealthRules.IsAwareOfCreature(
            scene,
            content,
            doors,
            monster.Position,
            ExplorationRules.GetMonsterVision(definition),
            StealthRules.GetMonsterPassivePerception(definition),
            candidate.Position,
            targetHidden: false);
    }

    private GameContent GetContentForGame(Guid gameId)
        => this.sessions.Values.FirstOrDefault(s => s.State.GameId == gameId)?.EffectiveContent ?? this.Content;

    private SceneDefinition? GetScene(GameState state)
        => !string.IsNullOrWhiteSpace(state.CurrentSceneId) && this.GetContentForGame(state.GameId).Scenes.TryGetValue(state.CurrentSceneId, out var scene)
            ? scene
            : null;

    private static bool IsValidVisibilityCell(SceneDefinition scene, GridPosition position)
    {
        var layer = scene.GetLayer(position.Z);
        if (layer is null ||
            position.X < 0 ||
            position.Y < 0 ||
            position.Y >= layer.TerrainRows.Count ||
            position.X >= layer.TerrainRows[position.Y].Length)
        {
            return false;
        }

        return !ExplorationRules.IsBlockingTerrain(scene, position.X, position.Y, position.Z);
    }

    private static int GridDistance(GridPosition a, GridPosition b)
        => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private IEnumerable<string> DescribeCombatEvents(
        IReadOnlyList<CombatEvent>? events,
        CombatState combat,
        GameState? contextState = null)
    {
        if (events is null)
        {
            yield break;
        }

        foreach (var ev in events)
        {
            var actor = ev.ActorId is { } actorId && combat.Combatants.TryGetValue(actorId, out var foundActor) ? foundActor : null;
            var target = ev.TargetId is { } targetId && combat.Combatants.TryGetValue(targetId, out var foundTarget) ? foundTarget : null;
            var actorVisible = contextState is null || actor is null || this.IsCombatantVisibleToParty(contextState, combat, actor.Id);
            var targetVisible = contextState is null || target is null || this.IsCombatantVisibleToParty(contextState, combat, target.Id);
            var actorName = actor is null ? "Someone" : actorVisible ? actor.Name : "An unseen creature";
            var targetName = target is null ? "target" : targetVisible ? target.Name : "an unseen creature";
            var message = ev.Kind switch
            {
                "attack_roll" => $"{actorName} attacks {targetName}: {ev.Message ?? "resolved"}{(ev.Amount is null ? string.Empty : $" ({ev.Amount})")}.",
                "spell_cast" => actorVisible ? $"{actorName} casts {ev.Message ?? "a spell"}." : "An unseen creature casts a spell.",
                "spell_attack_roll" => $"{actorName} casts at {targetName}: {ev.Message ?? "resolved"}{(ev.Amount is null ? string.Empty : $" ({ev.Amount})")}.",
                "damage" => $"{targetName} takes {ev.Amount} {ev.Message} damage.",
                "moved" => actorVisible ? $"{actorName} moves to {ev.Message}." : "An unseen creature moves.",
                "stood_up" => actorVisible ? $"{actorName} stands up." : "An unseen creature stands up.",
                "turn_started" => $"{actorName}'s turn.",
                "round_started" => $"Round {ev.Amount}.",
                "saving_throw" => $"{actorName} {(ev.Message == "success" ? "succeeds" : "fails")} save ({ev.Amount}).",
                "healed" => $"{targetName} regains {ev.Amount} HP.",
                "dodging" => $"{actorName} takes the Dodge action.",
                "dashed" => $"{actorName} Dashes.",
                "disengaged" => $"{actorName} Disengages.",
                "fled" => ev.Message == "no visible pursuers"
                    ? $"{actorName} withdraws from the encounter (no visible pursuers)."
                    : $"{actorName} flees the encounter ({ev.Amount} vs DC 12).",
                "flee_failed" => $"{actorName} fails to flee ({ev.Amount} vs DC 12) and wastes the action.",
                "shove" => $"{actorName} attempts to shove {targetName} (DC {ev.Amount} {ev.Message} save).",
                "grapple" => $"{actorName} attempts to grapple {targetName} (DC {ev.Amount} {ev.Message} save).",
                "helped" => $"{actorName} helps {targetName}.",
                "death_save" => ev.Amount == 20
                    ? $"{actorName} rolled a Natural 20 on Death Save and regained 1 HP!"
                    : $"{actorName} rolled Death Save ({ev.Amount}): {ev.Message} (successes/failures).",
                "weapon_mastery" => $"{actorName} [{ev.Message}].",
                "option_damage" => $"{actorName} deals extra {ev.Amount} damage to {targetName} ({ev.Message}).",
                "feature_damage" => $"{actorName} deals extra {ev.Amount} damage to {targetName} ({ev.Message}).",
                "feature_activated" => actorVisible
                    ? $"{actorName} uses {ev.Message ?? "a class feature"}{(ev.Amount is null ? string.Empty : $" ({ev.Amount})")}."
                    : "An unseen creature uses a class feature.",
                "condition_applied" => $"{targetName} is now {ev.Message}.",
                "combat_started" => "Combat started!",
                "concentration_started" => $"{actorName} concentrates on {ev.Message}.",
                "concentration_ended" => $"{actorName} loses concentration on {ev.Message}.",
                "ready" => $"{actorName} readies {ev.Message}.",
                "reaction_requested" => $"{actorName} may take a reaction ({ev.Message}) targeting {targetName}.",
                "reaction_used" => $"{actorName} uses a reaction ({ev.Message}) against {targetName}.",
                "reaction_passed" => $"{actorName} passes on the reaction ({ev.Message}).",
                "reaction_auto_passed" => $"{actorName} automatically passes on the reaction.",
                "readied_action_expired" => $"{actorName}'s readied action expires ({ev.Message}).",
                "readied_action_lost" => $"{actorName} loses readied spell {ev.Message}.",
                "move_cancelled" => $"{actorName}'s movement is cancelled{(ev.Message is null ? "." : $": {ev.Message}")}",
                "skill_check" => FormatSkillCheckMessage(actorName, ev.Amount, ev.Message),
                "studied" => string.Equals(ev.Message, "failure", StringComparison.OrdinalIgnoreCase)
                    ? $"{actorName} studies {targetName} but learns nothing."
                    : $"{actorName} studies {targetName}: {ev.Message}.",
                "search_complete" => ev.Message == "nothing_new"
                    ? $"{actorName} finds nothing new to search for."
                    : $"{actorName} searches but finds nothing.",
                "hidden" => $"{actorName} hides (Stealth {ev.Amount}).",
                "hide_failed" => string.Equals(ev.Message, "noticed", StringComparison.OrdinalIgnoreCase)
                    ? $"{actorName} tries to hide but is noticed (Stealth {ev.Amount})."
                    : $"{actorName} fails to hide (Stealth {ev.Amount} vs DC {StealthRules.HideDc}).",
                "hidden_ended" => $"{actorName} is no longer hidden ({ev.Message}).",
                "hidden_revealed" => $"{actorName} spots {targetName}.",
                "trap_detected" => $"{actorName} detects trap {ev.Message}.",
                "secret_door_discovered" => $"{actorName} discovers secret door {ev.Message}.",
                "door_opened" => $"{actorName} opens door {ev.Message}.",
                "door_closed" => $"{actorName} closes door {ev.Message}.",
                "door_unlocked" => $"{actorName} unlocks door {ev.Message}.",
                "door_pick_failed" => $"{actorName} fails to pick door {ev.Message}.",
                "trap_disarmed" => $"{actorName} disarms trap {ev.Message}.",
                "loot_picked_up" => $"{actorName} picks up loot.",
                _ => $"{actorName}: {ev.Kind}{(ev.Amount is null ? string.Empty : $" ({ev.Amount})")}.",
            };
            yield return message;
        }
    }

    private bool IsCombatantVisibleToParty(GameState state, CombatState combat, Guid targetCombatantId)
    {
        if (!combat.Combatants.TryGetValue(targetCombatantId, out var target) || target.IsPlayerCharacter)
        {
            return true;
        }

        if (combat.HiddenStates.ContainsKey(targetCombatantId))
        {
            return false;
        }

        var content = this.GetContentForGame(state.GameId);
        var scene = !string.IsNullOrWhiteSpace(state.CurrentSceneId) && content.Scenes.TryGetValue(state.CurrentSceneId, out var foundScene)
            ? foundScene
            : null;
        if (scene is null || !IsValidVisibilityCell(scene, target.Position))
        {
            return true;
        }

        var doors = state.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
        foreach (var member in state.Party.Active)
        {
            if (!state.Characters.TryGetValue(member.CharacterId, out var observerCharacter))
            {
                continue;
            }

            var observerPosition = combat.Combatants.TryGetValue(member.CharacterId, out var observerCombatant)
                ? observerCombatant.Position
                : state.Exploration is not null && state.Exploration.Positions.TryGetValue(member.CharacterId, out var located)
                    ? located
                    : default(GridPosition);
            if (!StealthRules.IsAwareOfCreature(
                scene,
                content,
                doors,
                observerPosition,
                ExplorationRules.GetCharacterVision(observerCharacter, content),
                StealthRules.GetCharacterPassivePerception(observerCharacter, content),
                target.Position,
                targetHidden: false))
            {
                return false;
            }
        }

        return true;
    }

    private static string FormatSkillCheckMessage(string actorName, int? total, string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return $"{actorName} makes a skill check ({total}).";
        }

        var parts = message.Split(':', StringSplitOptions.RemoveEmptyEntries);
        var skill = parts.Length > 0 ? parts[0] : "skill";
        var dc = parts.Length > 1 ? parts[1] : "?";
        var outcome = parts.Length > 2 ? parts[2] : "resolved";
        return $"{actorName} makes a {skill} check: {total} vs DC {dc} ({outcome}).";
    }

    private object HandleExplorationDisarmTrap(ExplorationDisarmTrapRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var characterId = GetControlledCharacterId(state, request.PlayerId);
        if (characterId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to disarm traps.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, characterId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        var result = ExplorationRules.DisarmTrap(state, this.Content, characterId, request.TrapId);
        if (!result.Success)
        {
            return this.ActionResult(false, result.Error ?? "Could not disarm trap.", this.BuildGameSnapshot(state));
        }

        session.SetState(result.State);
        var events = result.Events ?? Array.Empty<ExplorationEvent>();
        var disarmed = events.Any(ev => ev.Kind == "trap_disarmed");
        var message = disarmed ? $"Disarmed {request.TrapId}." : $"Failed to disarm {request.TrapId}.";
        return this.ActionResult(disarmed, message, this.BuildGameSnapshot(result.State));
    }

    private GameSession? FindAuthorizedSession(Guid playerId, Guid gameId)
    {
        if (!this.sessionParticipants.TryGetValue(gameId, out var participants) || !participants.ContainsKey(playerId))
        {
            return null;
        }

        return this.sessions.Values.FirstOrDefault(session => session.State.GameId == gameId);
    }

    private static Guid GetControlledCharacterId(GameState state, Guid playerId)
    {
        var owned = state.Party.Active.FirstOrDefault(member => member.OwnerId == playerId);
        return owned?.CharacterId ?? Guid.Empty;
    }

    private void RegisterLobbyParticipants(Guid gameId, LobbyState lobby)
    {
        var participants = new ConcurrentDictionary<Guid, SessionParticipantRole>();
        foreach (var member in lobby.Members)
        {
            if (member.Role == LobbyRole.Player)
            {
                participants[member.PlayerId] = SessionParticipantRole.Player;
            }
            else if (member.Role == LobbyRole.Spectator)
            {
                participants[member.PlayerId] = SessionParticipantRole.Spectator;
            }
        }

        this.sessionParticipants[gameId] = participants;
        this.lobbyGameIds[lobby.LobbyId] = gameId;
    }

    private Guid FindGameIdForPlayer(Guid playerId)
        => this.sessionParticipants.FirstOrDefault(kvp => kvp.Value.ContainsKey(playerId)).Key;

    private bool TryRegisterFromLobby(Guid gameId, Guid playerId)
    {
        var lobby = this.FindLobbyForGame(gameId);
        var member = lobby?.Members.FirstOrDefault(m => m.PlayerId == playerId);
        if (lobby is null || lobby.Status != LobbyStatus.InGame || member is null)
        {
            return false;
        }

        SessionParticipantRole role;
        if (member.Role == LobbyRole.Player)
        {
            role = SessionParticipantRole.Player;
        }
        else if (member.Role == LobbyRole.Spectator)
        {
            role = SessionParticipantRole.Spectator;
        }
        else
        {
            return false;
        }

        if (this.sessionParticipants.TryGetValue(gameId, out var participants))
        {
            if (participants.ContainsKey(playerId))
            {
                return true;
            }

            participants[playerId] = role;
            this.offlinePlayers.TryRemove(playerId, out _);
            return true;
        }

        return false;
    }

    private LobbyState? FindLobbyForGame(Guid gameId)
    {
        foreach (var pair in this.lobbyGameIds)
        {
            if (pair.Value == gameId)
            {
                return this.Lobbies.GetLobby(pair.Key);
            }
        }

        return null;
    }

    private string GetPlayerDisplayName(Guid playerId, LobbyState? lobby = null)
    {
        var member = lobby?.Members.FirstOrDefault(m => m.PlayerId == playerId);
        if (member is not null)
        {
            return member.DisplayName;
        }

        return this.Social.GetProfileAsync(playerId).GetAwaiter().GetResult()?.DisplayName ?? "Player";
    }

    private List<Guid> GetEligibleVoterIds(GameState state, LobbyState? lobby)
    {
        if (!this.sessionParticipants.TryGetValue(state.GameId, out var participants))
        {
            return new List<Guid>();
        }

        var eligible = new List<Guid>();
        var seenOwners = new HashSet<Guid>();
        foreach (var member in state.Party.Active)
        {
            var ownerId = member.OwnerId;
            if (ownerId == Guid.Empty ||
                !seenOwners.Add(ownerId) ||
                !participants.TryGetValue(ownerId, out var role) ||
                role != SessionParticipantRole.Player ||
                this.offlinePlayers.ContainsKey(ownerId))
            {
                continue;
            }

            if (lobby is not null && lobby.Members.Any(m => m.PlayerId == ownerId && !m.IsOnline))
            {
                continue;
            }

            eligible.Add(ownerId);
        }

        return eligible;
    }

    private bool TryBuildPreDispatchRejection(object message, out LobbyErrorEvent? rejection)
    {
        rejection = null;
        if (!TryGetRequestGameId(message, out var gameId) || gameId == Guid.Empty)
        {
            return false;
        }

        var playerId = GetRequestPlayerId(message);
        if (playerId == Guid.Empty ||
            !this.sessionParticipants.TryGetValue(gameId, out var participants) ||
            !participants.TryGetValue(playerId, out var role))
        {
            return false;
        }

        if (role == SessionParticipantRole.Spectator && !IsSpectatorAllowedRequest(message))
        {
            rejection = Error("not_a_player", "Spectators are read-only observers and cannot perform that action.");
            return true;
        }

        if (!IsAllowedWhileSharedTimePending(message) && this.HasPendingSharedTimeAction(gameId))
        {
            rejection = Error("shared_time_pending", "A shared-time action is awaiting party approval.");
            return true;
        }

        if (role == SessionParticipantRole.Player && !IsControlledCharacterOptionalRequest(message))
        {
            var session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == gameId);
            if (session is not null && GetControlledCharacterId(session.State, playerId) == Guid.Empty)
            {
                rejection = Error("no_controlled_character", "You do not control an active party character.");
                return true;
            }
        }

        return false;
    }

    private static bool IsSpectatorAllowedRequest(object message)
        => message is GetGameSnapshotRequest
            or GetRunDiagnosticsRequest
            or LeaveGameRequest
            or PingRequest
            or GameChatRequest
            or GetGameChatRequest
            or SetPresenceRequest;

    private static bool IsAllowedWhileSharedTimePending(object message)
        => message is GetGameSnapshotRequest
            or GetCharacterDetailRequest
            or GetPickpocketOptionsRequest
            or VoteSharedTimeActionRequest
            or CancelSharedTimeActionRequest
            or LeaveGameRequest
            or SaveGameRequest
            or GetQuestJournalRequest
            or SetTrackedQuestRequest
            or GetOverlandMapRequest
            or GetRunDiagnosticsRequest
            or OverlandTravelPreviewRequest
            or GetMerchantInventoryRequest
            or GetFactionsAndBountyRequest
            or GetLevelUpOptionsRequest
            or PreviewLevelUpRequest
            or PingRequest
            or GameChatRequest
            or GetGameChatRequest
            or SetPresenceRequest;

    private static bool IsControlledCharacterOptionalRequest(object message)
        => message is GetGameSnapshotRequest
            or GetCharacterDetailRequest
            or GetPickpocketOptionsRequest
            or SaveGameRequest
            or VoteSharedTimeActionRequest
            or CancelSharedTimeActionRequest
            or LeaveGameRequest
            or GetQuestJournalRequest
            or SetTrackedQuestRequest
            or GetOverlandMapRequest
            or GetRunDiagnosticsRequest
            or OverlandTravelPreviewRequest
            or GetMerchantInventoryRequest
            or GetFactionsAndBountyRequest
            or GetLevelUpOptionsRequest
            or PreviewLevelUpRequest
            or PingRequest
            or GameChatRequest
            or GetGameChatRequest
            or SetPresenceRequest;

    private static Guid GetRequestPlayerId(object message)
    {
        var property = message.GetType().GetProperty("PlayerId");
        return property?.PropertyType == typeof(Guid) && property.GetValue(message) is Guid playerId
            ? playerId
            : Guid.Empty;
    }

    private static bool TryGetRequestGameId(object message, out Guid gameId)
    {
        var property = message.GetType().GetProperty("GameId");
        if (property?.PropertyType == typeof(Guid) && property.GetValue(message) is Guid value)
        {
            gameId = value;
            return true;
        }

        gameId = Guid.Empty;
        return false;
    }

    private bool HasPendingSharedTimeAction(Guid gameId)
    {
        lock (this.sharedTimeLock)
        {
            return this.pendingSharedTimeActions.ContainsKey(gameId);
        }
    }

    private GamePendingSharedTimeActionMessage? BuildPendingSharedTimeActionMessage(Guid gameId)
    {
        lock (this.sharedTimeLock)
        {
            if (!this.pendingSharedTimeActions.TryGetValue(gameId, out var action))
            {
                return null;
            }

            return new GamePendingSharedTimeActionMessage
            {
                ActionId = action.ActionId,
                Kind = action.KindKey,
                Description = action.Description,
                InitiatorPlayerId = action.InitiatorPlayerId,
                InitiatorCharacterId = action.InitiatorCharacterId,
                InitiatorName = action.InitiatorName,
                Voters = action.Voters.Select(voter => new GamePendingSharedTimeVoterMessage
                {
                    PlayerId = voter.PlayerId,
                    DisplayName = voter.DisplayName,
                    Status = (int)voter.Status,
                    HitDiceToSpend = voter.RestChoices.Sum(choice => Math.Max(0, choice.HitDiceToSpend)),
                    ChoiceSummary = voter.ChoiceSummary,
                }).ToArray(),
                EligibleCount = action.Voters.Count,
                YesVotes = action.Voters.Count(voter => voter.Status == SharedTimeVoteStatus.Approve),
                ExpiresAtUtcTicks = action.ExpiresAtUtcTicks,
            };
        }
    }

    private void NotifyGameSnapshot(Guid gameId)
    {
        var session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == gameId);
        if (session is not null)
        {
            this.SessionEventProduced?.Invoke(gameId, this.BuildGameSnapshot(session.State));
        }
    }

    private void ScheduleSharedTimeExpiry(PendingSharedTimeAction action)
    {
        var timeout = this.SharedTimeVoteTimeout <= TimeSpan.Zero ? TimeSpan.FromSeconds(60) : this.SharedTimeVoteTimeout;
        var cts = new CancellationTokenSource();
        action.Timer = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(timeout, cts.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            this.ExpirePendingSharedTimeAction(action.GameId, action.ActionId);
        });
    }

    private void CancelSharedTimeTimer(PendingSharedTimeAction action)
    {
        try
        {
            action.Timer?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void ExpirePendingSharedTimeAction(Guid gameId, Guid actionId)
    {
        var expired = false;
        lock (this.sharedTimeLock)
        {
            if (this.pendingSharedTimeActions.TryGetValue(gameId, out var action) && action.ActionId == actionId)
            {
                this.pendingSharedTimeActions.TryRemove(gameId, out _);
                this.CancelSharedTimeTimer(action);
                expired = true;
            }
        }

        if (expired)
        {
            this.AppendSessionLog(gameId, "Shared-time proposal expired without a majority. No changes were made.");
            this.NotifyGameSnapshot(gameId);
        }
    }

    private bool HandleSharedTimeParticipantUnavailable(Guid gameId, Guid playerId, bool notify)
    {
        var changed = false;
        var notifySnapshot = false;
        lock (this.sharedTimeLock)
        {
            if (!this.pendingSharedTimeActions.TryGetValue(gameId, out var action))
            {
                return false;
            }

            if (action.InitiatorPlayerId == playerId)
            {
                this.pendingSharedTimeActions.TryRemove(gameId, out _);
                this.CancelSharedTimeTimer(action);
                this.AppendSessionLog(gameId, $"{action.InitiatorName}'s shared-time proposal was cancelled because the initiator left.");
                changed = true;
                notifySnapshot = notify;
            }
            else
            {
                var voter = action.Voters.FirstOrDefault(v => v.PlayerId == playerId);
                if (voter is null)
                {
                    return false;
                }

                action.Voters.Remove(voter);
                changed = true;
                notifySnapshot = notify;
                var yes = action.Voters.Count(v => v.Status == SharedTimeVoteStatus.Approve);
                var undecided = action.Voters.Count(v => v.Status == SharedTimeVoteStatus.Pending);
                var count = action.Voters.Count;
                if (count > 0 && yes > count / 2)
                {
                    this.pendingSharedTimeActions.TryRemove(gameId, out _);
                    this.CancelSharedTimeTimer(action);
                    var session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == gameId);
                    if (session is not null)
                    {
                        var (success, message, finalState) = this.ExecutePendingSharedTimeAction(session.State, action);
                        if (success && finalState is not null)
                        {
                            session.SetState(finalState);
                            if (action.Kind == SharedTimeActionKind.LongRest)
                            {
                                session.RequestAutosave();
                            }

                            this.AppendSessionLog(gameId, message);
                        }
                        else
                        {
                            this.AppendSessionLog(gameId, message);
                        }
                    }
                }
                else if (count == 0 || yes + undecided <= count / 2)
                {
                    this.pendingSharedTimeActions.TryRemove(gameId, out _);
                    this.CancelSharedTimeTimer(action);
                    this.AppendSessionLog(gameId, "Shared-time proposal failed after voter departures. No changes were made.");
                }
                else
                {
                    this.AppendSessionLog(gameId, $"{voter.DisplayName} left; removed from the shared-time vote.");
                }
            }
        }

        if (notify && notifySnapshot)
        {
            this.NotifyGameSnapshot(gameId);
        }

        return changed;
    }

    private static string DescribeSharedTimeActionKind(SharedTimeActionKind kind)
        => kind switch
        {
            SharedTimeActionKind.ShortRest => "short_rest",
            SharedTimeActionKind.LongRest => "long_rest",
            SharedTimeActionKind.Attune => "attune",
            SharedTimeActionKind.EndAttunement => "end_attunement",
            _ => "shared_time",
        };

    private GameSnapshotResponse BuildGameSnapshot(
        GameState state,
        SceneProjectionMode projectionMode = SceneProjectionMode.LayerSlice2D,
        int? activeZ = null,
        Guid? observerPlayerId = null)
    {
        var sessionContent = this.GetContentForGame(state.GameId);
        var observerCharacterIds = this.GetObserverCharacterIds(state, observerPlayerId);
        var activeScene = !string.IsNullOrWhiteSpace(state.CurrentSceneId) &&
            sessionContent.Scenes.TryGetValue(state.CurrentSceneId, out var resolvedScene)
            ? resolvedScene
            : null;
        var snapshot = new GameSnapshotResponse
        {
            GameId = state.GameId,
            SceneId = state.CurrentSceneId,
            ElapsedSeconds = state.Clock.ElapsedSeconds,
            InCombat = state.ActiveCombat is not null,
            Combat = this.BuildCombatSnapshot(state.ActiveCombat, state, sessionContent, activeScene, observerCharacterIds, observerPlayerId),
            ProjectionMode = projectionMode,
            PendingSharedTimeAction = this.BuildPendingSharedTimeActionMessage(state.GameId),
            Rest = this.BuildRestStatusMessage(state),
            PartyDefeated = ExplorationRules.IsPartyDefeated(state),
            PartyAllIncapacitated = ExplorationRules.IsPartyAllIncapacitated(state),
            IsTutorialCampaign = this.IsTutorialCampaignSession(state.GameId),
            RuleVariants = this.sessions.Values.FirstOrDefault(session => session.State.GameId == state.GameId) is { } rulesSession
                ? new GameRuleVariantsMessage
                {
                    MulticlassingEnabled = rulesSession.MulticlassingEnabled,
                    MilestoneLeveling = rulesSession.MilestoneLeveling,
                    EncumbranceVariant = rulesSession.EncumbranceVariant,
                    WeightlessCoins = rulesSession.WeightlessCoins,
                }
                : new GameRuleVariantsMessage(),
        };
        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        snapshot.TrackedQuest = this.BuildTrackedQuestMessage(state, sessionContent, world);
        snapshot.ActiveServices = this.BuildActiveServiceMessages(state, sessionContent);
        snapshot.SessionParticipants = this.BuildSessionParticipantMessages(state.GameId);
        if (state.ProceduralWorld is not null)
        {
            snapshot.ViewMode = string.IsNullOrWhiteSpace(state.CurrentSceneId) ? GameViewMode.Overland : GameViewMode.LocalScene;
            if (state.ProceduralWorld.PartyOverlandPosition is { } overlandPosition)
            {
                snapshot.OverlandPosition = new OverlandCoordinateMessage { X = overlandPosition.X, Y = overlandPosition.Y };
            }

            snapshot.PendingTravel = this.BuildPendingTravelMessage(state.GameId);
            if (snapshot.ViewMode == GameViewMode.Overland)
            {
                snapshot.SceneName = "Overland Map";
                snapshot.SceneDescription = world.OverlandMap?.WorldName ?? "Endless Frontier";
            }
        }
        else
        {
            snapshot.ViewMode = GameViewMode.LocalScene;
        }

        if (activeScene is not null)
        {
            var scene = activeScene;
            var resolvedZ = activeZ ?? state.Exploration?.Positions.Values.FirstOrDefault().Z ?? (scene.Layers.Count > 0 ? scene.Layers[0].Z : 0);
            var slice = SceneProjection.ProjectLayerSlice(scene, resolvedZ);
            snapshot.SceneName = scene.Name;
            snapshot.SceneDescription = scene.Description;
            snapshot.Width = scene.Width;
            snapshot.Height = scene.Height;
            snapshot.ActiveZ = slice.Z;
            snapshot.ElevationFeet = slice.ElevationFeet;
            snapshot.CeilingHeightFeet = slice.CeilingHeightFeet;
            snapshot.LayerCount = scene.Layers.Count;
            snapshot.LowestZ = scene.Layers.Count > 0 ? scene.Layers.Min(layer => layer.Z) : slice.Z;
            snapshot.HighestZ = scene.Layers.Count > 0 ? scene.Layers.Max(layer => layer.Z) : slice.Z;
            snapshot.Lights = slice.Lights.Select(light =>
            {
                var hasSource = sessionContent.LightSources.TryGetValue(light.LightSourceId, out var source);
                return new GameSceneLightMessage
                {
                    X = light.X,
                    Y = light.Y,
                    Z = light.Z,
                    LightSourceId = light.LightSourceId,
                    Name = hasSource ? source!.Name : light.LightSourceId,
                    IsLit = light.IsLit,
                    BrightRadiusFeet = hasSource ? source!.BrightRadiusFeet : 0,
                    DimRadiusFeet = hasSource ? source!.DimRadiusFeet : 0,
                };
            }).ToArray();
            var lightFocusId = observerPlayerId is { } lightObserver
                ? GetControlledCharacterId(state, lightObserver)
                : Guid.Empty;
            if (lightFocusId == Guid.Empty)
            {
                lightFocusId = state.Party.Active.FirstOrDefault()?.CharacterId ?? Guid.Empty;
            }

            if (lightFocusId != Guid.Empty && state.Exploration is not null)
            {
                GridPosition? lightFocusPosition = state.ActiveCombat is not null &&
                    state.ActiveCombat.Combatants.TryGetValue(lightFocusId, out var lightCombatant)
                        ? lightCombatant.Position
                        : state.Exploration.Positions.TryGetValue(lightFocusId, out var lightLocated)
                            ? lightLocated
                            : null;
                if (lightFocusPosition is { } focusCell)
                {
                    var focusLight = ExplorationRules.GetLightLevel(scene, sessionContent, state.Exploration, focusCell);
                    snapshot.CurrentLightLevel = focusLight switch
                    {
                        LightLevel.BrightLight => "Bright",
                        LightLevel.DimLight => "Dim",
                        _ => "Darkness",
                    };
                }
            }

            if (projectionMode == SceneProjectionMode.TopDown2D)
            {
                var topDown = SceneProjection.ProjectTopDown(scene);
                snapshot.TerrainRows = topDown.TerrainRows.ToArray();
                snapshot.TerrainCodes = BuildTopDownTerrainCodes(scene, topDown);
            }
            else
            {
                snapshot.TerrainRows = slice.DisplayRows.ToArray();
                snapshot.TerrainCodes = BuildSliceTerrainCodes(scene, slice.Z);
                snapshot.DepthHints = slice.DepthHints.Select(h => new SceneDepthHintSnapshotMessage
                {
                    X = h.X,
                    Y = h.Y,
                    BelowZ = h.BelowZ,
                    DropFeet = h.DropFeet,
                    BelowGlyph = h.BelowGlyph.ToString(),
                }).ToArray();
            }

            if (projectionMode == SceneProjectionMode.Full3D)
            {
                snapshot.Layers = scene.Layers.Select(l => new SceneLayerSnapshotMessage
                {
                    Z = l.Z,
                    ElevationFeet = l.ElevationFeet,
                    CeilingHeightFeet = l.CeilingHeightFeet,
                    TerrainRows = l.TerrainRows.ToArray(),
                }).ToArray();
                snapshot.VerticalConnectors = (scene.VerticalConnectors ?? Array.Empty<VerticalConnector>()).Select(c => new SceneVerticalConnectorSnapshotMessage
                {
                    ConnectorId = c.Id,
                    Kind = c.Kind.ToString(),
                    FromX = c.From.X,
                    FromY = c.From.Y,
                    FromZ = c.From.Z,
                    ToX = c.To.X,
                    ToY = c.To.Y,
                    ToZ = c.To.Z,
                    Bidirectional = c.Bidirectional,
                    ClimbDC = c.ClimbDC,
                    Glyph = string.Empty,
                }).ToArray();
            }
            else
            {
                snapshot.VerticalConnectors = slice.Connectors.Select(c => new SceneVerticalConnectorSnapshotMessage
                {
                    ConnectorId = c.ConnectorId,
                    Kind = c.Kind.ToString(),
                    FromX = c.X,
                    FromY = c.Y,
                    FromZ = slice.Z,
                    ToX = c.X,
                    ToY = c.Y,
                    ToZ = c.TargetZ,
                    Bidirectional = c.Bidirectional,
                    ClimbDC = c.ClimbDC,
                    Glyph = c.Glyph.ToString(),
                }).ToArray();
            }

            var doorStates = state.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
            var visibleDoors = projectionMode == SceneProjectionMode.LayerSlice2D ? slice.Doors : scene.Doors;
            snapshot.Doors = visibleDoors.Select(door =>
            {
                var runtime = doorStates.TryGetValue(door.Id, out var existing) ? existing : new DoorRuntimeState(door.Id);
                return new GameDoorSnapshotMessage
                {
                    DoorId = door.Id,
                    X = door.X,
                    Y = door.Y,
                    Z = door.Z,
                    Secret = door.Secret,
                    Locked = door.Locked,
                    Unlocked = runtime.Unlocked,
                    Open = runtime.Open,
                    Discovered = runtime.Discovered,
                    UnlockDC = door.UnlockDC ?? 0,
                };
            }).ToArray();
            var trapStates = state.Exploration?.Traps ?? new Dictionary<string, TrapRuntimeState>();
            snapshot.Traps = scene.TrapIds
                .Where(id => sessionContent.Traps.ContainsKey(id))
                .Select(id =>
                {
                    var definition = sessionContent.Traps[id];
                    var runtime = trapStates.TryGetValue(id, out var existing) ? existing : new TrapRuntimeState(id);
                    var placement = scene.TrapPlacements?.FirstOrDefault(item => string.Equals(item.TrapId, id, StringComparison.OrdinalIgnoreCase));
                    return new GameTrapSnapshotMessage
                    {
                        TrapId = id,
                        Name = definition.Name,
                        Detected = runtime.Detected,
                        Disarmed = runtime.Disarmed,
                        Triggered = runtime.Triggered,
                        DisarmDC = definition.DisarmDC,
                        DisarmSkill = definition.DisarmSkill,
                        X = placement?.X ?? -1,
                        Y = placement?.Y ?? -1,
                        Z = placement?.Z ?? 0,
                    };
                })
                .ToArray();

            snapshot.Exits = scene.Triggers
                .Where(t => (!string.IsNullOrWhiteSpace(t.Effect) && t.Effect.StartsWith("travel-scene:", StringComparison.OrdinalIgnoreCase)) ||
                            IsOverlandExitTrigger(t))
                .Select(t =>
                {
                    var overlandExit = IsOverlandExitTrigger(t);
                    var targetId = overlandExit ? "overland" : t.Effect!["travel-scene:".Length..].Trim();
                    var targetName = overlandExit
                        ? "Overland Map"
                        : sessionContent.Scenes.TryGetValue(targetId, out var targetScene) ? targetScene.Name : targetId;
                    return new SceneExitSnapshotMessage
                    {
                        TriggerId = t.Id,
                        TargetSceneId = targetId,
                        TargetSceneName = targetName,
                        X = t.X ?? -1,
                        Y = t.Y ?? -1,
                        Z = t.Z ?? 0,
                    };
                })
                .ToArray();

            var isProceduralWorld = world.GeneratedCivics is not null;
            var staticNpcMessages = isProceduralWorld
                ? Array.Empty<SceneNpcSnapshotMessage>()
                : sessionContent.WorldStates.Values
                    .SelectMany(ws => ws.Npcs ?? Array.Empty<WorldNpcDefinition>())
                    .Where(npc => string.Equals(npc.SceneId, scene.Id, StringComparison.OrdinalIgnoreCase))
                    .Select(npc => new SceneNpcSnapshotMessage
                    {
                        NpcId = npc.Id,
                        Name = npc.Name,
                        Title = npc.Title,
                        Attitude = world.NpcAttitudes.GetValueOrDefault(npc.Id, npc.DefaultAttitude).ToString(),
                        DialogueId = npc.DefaultDialogueId,
                        X = npc.X ?? -1,
                        Y = npc.Y ?? -1,
                        Z = npc.Z ?? 0,
                    })
                    .ToArray();
            var generatedNpcMessages = world.GetGeneratedNpcsForScene(scene.Id)
                .OrderBy(n => n.NpcId, StringComparer.Ordinal)
                .Select(npc =>
                {
                    var scheduled = NpcScheduleRules.ResolvePosition(npc, scene, state.Clock.ElapsedSeconds);
                    return new SceneNpcSnapshotMessage
                    {
                        NpcId = npc.NpcId,
                        Name = npc.Name,
                        Title = npc.Definition.Title,
                        Attitude = world.NpcAttitudes.GetValueOrDefault(npc.NpcId, npc.Attitude).ToString(),
                        DialogueId = npc.Definition.DefaultDialogueId,
                        X = scheduled.X,
                        Y = scheduled.Y,
                        Z = scheduled.Z,
                    };
                })
                .ToArray();
            snapshot.Npcs = staticNpcMessages.Concat(generatedNpcMessages).ToArray();

            var staticMerchantMessages = isProceduralWorld
                ? Array.Empty<SceneMerchantSnapshotMessage>()
                : sessionContent.Merchants.Values
                    .Where(m => string.Equals(m.SceneId, scene.Id, StringComparison.OrdinalIgnoreCase))
                    .Select(m => new SceneMerchantSnapshotMessage
                    {
                        MerchantId = m.Id,
                        Name = m.Name,
                        MerchantType = m.MerchantType.ToString(),
                        X = m.X ?? -1,
                        Y = m.Y ?? -1,
                        Z = m.Z ?? 0,
                    })
                    .ToArray();
            var generatedMerchantMessages = world.GetGeneratedMerchantsForScene(scene.Id)
                .OrderBy(m => m.MerchantId, StringComparer.Ordinal)
                .Select(m => new SceneMerchantSnapshotMessage
                {
                    MerchantId = m.MerchantId,
                    Name = m.Definition.Name,
                    MerchantType = m.Definition.MerchantType.ToString(),
                    X = m.Position.X,
                    Y = m.Position.Y,
                    Z = m.Position.Z,
                })
                .ToArray();
            snapshot.Merchants = staticMerchantMessages.Concat(generatedMerchantMessages).ToArray();
        }

        var positions = state.Exploration?.Positions ?? new Dictionary<Guid, GridPosition>();
        var hiddenStates = state.ActiveCombat?.HiddenStates ?? state.Exploration?.HiddenStates ?? new Dictionary<Guid, HiddenCreatureState>();
        var party = new List<GamePartyMemberSnapshotMessage>();
        foreach (var member in state.Party.Active)
        {
            if (!state.Characters.TryGetValue(member.CharacterId, out var character))
            {
                continue;
            }

            var sheet = state.GetCharacterSheet(character.Id);
            var combatant = state.ActiveCombat is not null && state.ActiveCombat.Combatants.TryGetValue(member.CharacterId, out var activeCombatant)
                ? activeCombatant
                : null;
            var position = combatant?.Position ?? (positions.TryGetValue(member.CharacterId, out var located) ? located : default(GridPosition));
            var effectiveCharacter = combatant?.Character ?? character;
            var concentrationId = effectiveCharacter.Spellcasting.ActiveConcentrationSpellId;
            var concentrationName = concentrationId is not null && this.Content.Spells.TryGetValue(concentrationId, out var concentrationSpell)
                ? concentrationSpell.Name
                : concentrationId;
            var isHidden = hiddenStates.TryGetValue(member.CharacterId, out var hiddenPartyMember);
            var ownerCanSeeHiddenTotal = observerPlayerId is { } observerOwner && member.OwnerId == observerOwner;
            party.Add(new GamePartyMemberSnapshotMessage
            {
                CharacterId = member.CharacterId,
                OwnerId = member.OwnerId,
                Name = character.Name,
                ClassId = character.ClassId,
                Level = character.Level,
                CurrentHp = combatant?.Hp ?? sheet.CurrentHp,
                MaxHp = combatant?.MaxHp ?? sheet.MaxHp,
                ArmorClass = combatant?.ArmorClass ?? sheet.ArmorClass ?? 10,
                X = position.X,
                Y = position.Y,
                Z = position.Z,
                IsDead = combatant?.IsDead ?? character.IsDead,
                HitDiceTotal = character.Progression.TotalLevel,
                HitDiceRemaining = Math.Max(0, character.Progression.TotalLevel - character.Progression.HitDiceSpent.Values.Sum()),
                ExperiencePoints = character.Progression.ExperiencePoints,
                NextLevelXp = character.Level < 20 ? ProgressionRules.GetXpThreshold(character.Level + 1) : character.Progression.ExperiencePoints,
                PendingLevelUps = ProgressionRules.GetPendingLevelUps(character.Progression),
                ActiveEffects = this.BuildActiveEffectMessages(combatant?.ActiveEffects ?? character.ActiveEffects, state),
                Exhaustion = combatant?.Exhaustion ?? character.Exhaustion,
                ConcentrationSpellId = concentrationId,
                ConcentrationSpellName = concentrationName,
                TemporaryHp = combatant?.TempHp ?? sheet.TemporaryHp,
                IsStable = combatant?.IsStable ?? (!character.IsDead && character.CurrentHp <= 0 && state.ActiveCombat is null),
                DeathSaveSuccesses = combatant?.DeathSaveSuccesses ?? 0,
                DeathSaveFailures = combatant?.DeathSaveFailures ?? 0,
                IsHidden = isHidden,
                HiddenCheckTotal = isHidden && ownerCanSeeHiddenTotal ? hiddenPartyMember?.CheckTotal : null,
            });
        }

        snapshot.ActiveParty = party.ToArray();
        snapshot.Loot = this.BuildGroundLootSnapshot(state);
        snapshot.RecentLog = this.GetOrInitSessionLog(state, snapshot.SceneName, snapshot.SceneDescription, snapshot.Combat, observerPlayerId);
        return snapshot;
    }

    private IReadOnlyList<Guid> GetObserverCharacterIds(GameState state, Guid? observerPlayerId)
    {
        var activeIds = state.Party.Active.Select(member => member.CharacterId).ToArray();
        if (observerPlayerId is not { } playerId)
        {
            return activeIds;
        }

        var controlled = GetControlledCharacterId(state, playerId);
        return controlled != Guid.Empty ? new[] { controlled } : activeIds;
    }

    private bool IsCombatantVisibleToObservers(
        GameState state,
        GameContent content,
        SceneDefinition? scene,
        CombatState combat,
        IReadOnlyList<Guid> observerCharacterIds,
        Guid targetCombatantId)
    {
        if (!combat.Combatants.TryGetValue(targetCombatantId, out var target))
        {
            return false;
        }

        if (target.IsPlayerCharacter)
        {
            return true;
        }

        if (combat.HiddenStates.ContainsKey(targetCombatantId))
        {
            return false;
        }

        if (scene is null || !IsValidVisibilityCell(scene, target.Position))
        {
            return true;
        }

        var doors = state.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>();
        foreach (var observerId in observerCharacterIds)
        {
            if (!state.Characters.TryGetValue(observerId, out var observerCharacter))
            {
                continue;
            }

            var observerPosition = combat.Combatants.TryGetValue(observerId, out var observerCombatant)
                ? observerCombatant.Position
                : state.Exploration is not null && state.Exploration.Positions.TryGetValue(observerId, out var located)
                    ? located
                    : default(GridPosition);
            var vision = ExplorationRules.GetCharacterVision(observerCharacter, content);
            if (StealthRules.IsAwareOfCreature(
                scene,
                content,
                doors,
                observerPosition,
                vision,
                StealthRules.GetCharacterPassivePerception(observerCharacter, content),
                target.Position,
                targetHidden: false))
            {
                return true;
            }
        }

        return false;
    }

    private GameRestStatusMessage BuildRestStatusMessage(GameState state)
    {
        var exploration = state.Exploration ?? ExplorationState.Empty;
        var activeRest = exploration.ActiveRest;
        var nextAvailable = ExplorationRules.GetNextLongRestAvailableSeconds(state);
        return new GameRestStatusMessage
        {
            ActiveRestKind = activeRest?.Kind.ToString(),
            ActiveRestStartedSeconds = activeRest?.StartElapsedSeconds ?? 0,
            ActiveRestInterruptions = activeRest?.Interruptions ?? 0,
            ActiveRestShortRestBenefitsApplied = activeRest?.ShortRestBenefitsApplied ?? false,
            LastLongRestCompletedSeconds = exploration.LastLongRestCompletedSeconds,
            NextLongRestAvailableSeconds = nextAvailable,
            LongRestCooldownSeconds = ExplorationRules.LongRestWaitSeconds,
        };
    }

    private GameActiveServiceMessage[] BuildActiveServiceMessages(GameState state, GameContent content)
    {
        var counters = state.WorldState?.Counters;
        if (counters is null || counters.Count == 0)
        {
            return Array.Empty<GameActiveServiceMessage>();
        }

        var now = state.Clock.ElapsedSeconds;
        var result = new List<GameActiveServiceMessage>();
        foreach (var (key, expiresAt) in counters)
        {
            const string prefix = "service.active.";
            if (!key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || expiresAt <= now)
            {
                continue;
            }

            var serviceId = key[prefix.Length..];
            if (!content.Services.TryGetValue(serviceId, out var definition))
            {
                continue;
            }

            result.Add(new GameActiveServiceMessage
            {
                ServiceId = definition.Id,
                Name = definition.Name,
                Description = definition.Description,
                ExpiresAtSeconds = expiresAt,
                RemainingSeconds = expiresAt - now,
            });
        }

        return result.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private GameCombatSnapshotMessage? BuildCombatSnapshot(
        CombatState? combat,
        GameState state,
        GameContent content,
        SceneDefinition? scene,
        IReadOnlyList<Guid> observerCharacterIds,
        Guid? observerPlayerId)
    {
        if (combat is null)
        {
            return null;
        }

        var bonusActions = new List<string>();
        if (combat.CurrentActorId is { } currentActorId &&
            combat.Combatants.TryGetValue(currentActorId, out var currentActor) &&
            currentActor.IsPlayerCharacter &&
            state.Characters.TryGetValue(currentActorId, out var currentCharacter))
        {
            var resources = ProgressionRules.GetFeatureResourceStates(currentCharacter, this.Content);
            var secondWind = resources.FirstOrDefault(item => string.Equals(item.FeatureId, "second-wind-1", StringComparison.OrdinalIgnoreCase));
            if (secondWind is not null && secondWind.RemainingUses > 0)
            {
                bonusActions.Add("second-wind");
            }

            if (ProgressionRules.GetUnlockedFeatures(currentCharacter, this.Content)
                .Any(feature => string.Equals(feature.Feature.Name, "Cunning Action", StringComparison.OrdinalIgnoreCase)))
            {
                bonusActions.Add("cunning-dash");
                bonusActions.Add("cunning-disengage");
                bonusActions.Add("cunning-hide");
            }

            if (ClassFeatureRules.HasFeature(currentCharacter, this.Content, "steady-aim-3"))
            {
                bonusActions.Add("steady-aim");
            }

            var mainHand = InventoryRules.GetEquippedWeapon(currentCharacter.Inventory, content.Items, EquipmentSlot.MainHand);
            var offHand = InventoryRules.GetEquippedWeapon(currentCharacter.Inventory, content.Items, EquipmentSlot.OffHand);
            if (mainHand is not null &&
                offHand is not null &&
                !string.Equals(mainHand.Entry.InstanceId, offHand.Entry.InstanceId, StringComparison.Ordinal) &&
                mainHand.Definition.Mechanics?.Weapon?.Properties?.Contains(WeaponProperty.Light) == true &&
                offHand.Definition.Mechanics?.Weapon?.Properties?.Contains(WeaponProperty.Light) == true)
            {
                bonusActions.Add("offhand-attack");
            }
        }

        var visibleIds = new HashSet<Guid>();
        var combatants = new List<GameCombatantSnapshotMessage>();
        foreach (var id in combat.InitiativeOrder)
        {
            if (!combat.Combatants.TryGetValue(id, out var combatant))
            {
                continue;
            }

            if (!this.IsCombatantVisibleToObservers(state, content, scene, combat, observerCharacterIds, id))
            {
                continue;
            }

            visibleIds.Add(id);
            var allowance = combat.Allowances.TryGetValue(id, out var foundAllowance) ? foundAllowance : CombatantAllowances.None;
            var concentrationId = combatant.Character?.Spellcasting.ActiveConcentrationSpellId;
            var concentrationName = concentrationId is not null && content.Spells.TryGetValue(concentrationId, out var concentrationSpell)
                ? concentrationSpell.Name
                : concentrationId;
            var isHidden = combat.HiddenStates.TryGetValue(id, out var hiddenState);
            var observerOwnsCombatant = observerPlayerId is { } observerOwner &&
                state.Party.Active.Any(member => member.CharacterId == id && member.OwnerId == observerOwner);
            combatants.Add(new GameCombatantSnapshotMessage
            {
                Id = combatant.Id,
                Name = combatant.Name,
                Team = combatant.Team,
                IsPlayerCharacter = combatant.IsPlayerCharacter,
                MonsterId = combatant.MonsterId,
                Hp = combatant.Hp,
                MaxHp = combatant.MaxHp,
                ArmorClass = combatant.ArmorClass,
                Initiative = combatant.Initiative,
                X = combatant.Position.X,
                Y = combatant.Position.Y,
                Z = combatant.Position.Z,
                IsCurrentTurn = combat.CurrentActorId == id,
                Actions = allowance.Actions,
                BonusActions = allowance.BonusActions,
                Reactions = allowance.Reactions,
                MovementFeet = allowance.MovementFeet,
                IsDead = combatant.IsDead,
                IsDodging = combatant.IsDodging,
                ActiveEffects = this.BuildActiveEffectMessages(combatant.ActiveEffects, state),
                Exhaustion = combatant.Exhaustion,
                ConcentrationSpellId = concentrationId,
                ConcentrationSpellName = concentrationName,
                TemporaryHp = combatant.TempHp,
                IsStable = combatant.IsStable,
                IsDisengaged = combatant.IsDisengaged,
                HasHelpAdvantage = combatant.HasHelpAdvantage,
                DeathSaveSuccesses = combatant.DeathSaveSuccesses,
                DeathSaveFailures = combatant.DeathSaveFailures,
                AttackRangeFeet = this.GetCombatantAttackRangeFeet(combatant),
                ReadiedAction = combatant.ReadiedAction is null ? null : BuildReadiedActionMessage(combatant.ReadiedAction),
                IsHidden = isHidden,
                HiddenCheckTotal = isHidden && observerOwnsCombatant ? hiddenState?.CheckTotal : null,
            });
        }

        var pendingReaction = BuildPendingReactionMessage(combat);
        if (pendingReaction is not null &&
            (!visibleIds.Contains(pendingReaction.ReactorId) || !visibleIds.Contains(pendingReaction.TriggerSubjectId)))
        {
            pendingReaction = null;
        }

        var visibleCurrentActorId = combat.CurrentActorId is { } resolvedCurrentActorId && visibleIds.Contains(resolvedCurrentActorId)
            ? resolvedCurrentActorId
            : (Guid?)null;
        return new GameCombatSnapshotMessage
        {
            CombatId = combat.CombatId,
            Round = combat.Round,
            Phase = (int)combat.Phase,
            CurrentActorId = visibleCurrentActorId,
            Combatants = combatants.ToArray(),
            AvailableBonusActions = bonusActions.ToArray(),
            PendingReaction = pendingReaction,
        };
    }

    private static GameReadiedActionMessage BuildReadiedActionMessage(ReadiedAction readied) => new()
    {
        TriggerKind = (int)readied.Trigger.Kind,
        TriggerSummary = DescribeTriggerSpec(readied.Trigger),
        PayloadKind = (int)readied.Payload.Kind,
        PayloadSummary = DescribeReadiedPayload(readied.Payload),
        SpellId = readied.Payload.SpellId,
    };

    private static GamePendingReactionMessage? BuildPendingReactionMessage(CombatState combat)
    {
        if (combat.TopPendingReaction is not { } pending || pending.ReactorId is not { } reactorId)
        {
            return null;
        }

        var subjectName = combat.Combatants.TryGetValue(pending.TriggerSubjectId, out var subject) ? subject.Name : "target";
        var reactorName = combat.Combatants.TryGetValue(reactorId, out var reactor) ? reactor.Name : "combatant";
        string? payloadSummary = null;
        if (pending.Kind == PendingReactionKind.ReadiedAction &&
            combat.Combatants.TryGetValue(reactorId, out var reactorCombatant) &&
            reactorCombatant.ReadiedAction is { } readied)
        {
            payloadSummary = DescribeReadiedPayload(readied.Payload);
        }

        return new GamePendingReactionMessage
        {
            PendingReactionId = pending.Id,
            Kind = (int)pending.Kind,
            Summary = pending.Summary,
            TriggerSubjectId = pending.TriggerSubjectId,
            TriggerSubjectName = subjectName,
            ReactorId = reactorId,
            ReactorName = reactorName,
            ReadiedPayloadSummary = payloadSummary,
        };
    }

    private static string DescribeTriggerSpec(TriggerSpec trigger)
    {
        var subject = trigger.Subject switch
        {
            CombatTriggerSubject.Self => "self",
            CombatTriggerSubject.Ally => "ally",
            CombatTriggerSubject.Hostile => "hostile",
            CombatTriggerSubject.Specific => trigger.SubjectId?.ToString() ?? "creature",
            _ => "any creature",
        };
        return trigger.Kind switch
        {
            CombatTriggerKind.EnteredRange => $"{subject} enters {trigger.RangeFeet} ft",
            CombatTriggerKind.LeftRange => $"{subject} leaves {trigger.RangeFeet} ft",
            CombatTriggerKind.Attacked => $"{subject} is attacked",
            CombatTriggerKind.Damaged => $"{subject} takes damage",
            CombatTriggerKind.SpellCast => $"{subject} casts a spell",
            CombatTriggerKind.ConditionApplied => $"{subject} gains a condition",
            CombatTriggerKind.Dropped => $"{subject} drops",
            CombatTriggerKind.TurnStarted => $"{subject} turn starts",
            CombatTriggerKind.TurnEnded => $"{subject} turn ends",
            _ => trigger.Kind.ToString(),
        };
    }

    private static string DescribeReadiedPayload(ReadiedPayload payload) => payload.Kind switch
    {
        CombatActionKind.Attack => "Attack",
        CombatActionKind.Grapple => "Grapple",
        CombatActionKind.Shove => "Shove",
        CombatActionKind.Help => "Help",
        CombatActionKind.CastSpell => $"Cast {payload.SpellId ?? "spell"}",
        CombatActionKind.Move => payload.Destination is { } destination ? $"Move to ({destination.X},{destination.Y})" : "Move",
        CombatActionKind.Search => $"Search ({payload.SkillId ?? "perception"})",
        CombatActionKind.Study => $"Study ({payload.SkillId ?? "investigation"})",
        CombatActionKind.Utilize => $"Utilize {payload.ObjectId ?? "object"}",
        _ => payload.Kind.ToString(),
    };

    private int GetCombatantAttackRangeFeet(CombatantState combatant)
    {
        if (combatant.Character is { } character)
        {
            var weapon = InventoryRules.GetEquippedWeapon(character.Inventory, this.Content.Items);
            if (weapon?.Definition.Mechanics?.Weapon is { } weaponMechanics)
            {
                if (weaponMechanics.RangeNormalFeet is > 0)
                {
                    return weaponMechanics.RangeNormalFeet.Value;
                }

                if (weaponMechanics.Properties?.Contains(WeaponProperty.Reach) == true)
                {
                    return 10;
                }
            }

            return 5;
        }

        if (!string.IsNullOrWhiteSpace(combatant.MonsterId) &&
            this.Content.Monsters.TryGetValue(combatant.MonsterId, out var monster) &&
            monster.Actions is { Count: > 0 })
        {
            var maxRange = 0;
            foreach (var action in monster.Actions)
            {
                var range = action.Mechanics?.RangeNormalFeet ?? action.Mechanics?.ReachFeet ?? 0;
                if (range > maxRange)
                {
                    maxRange = range;
                }
            }

            return maxRange > 0 ? maxRange : 5;
        }

        return 5;
    }

    private static string[] BuildSliceTerrainCodes(SceneDefinition scene, int z)
    {
        var rows = new string[scene.Height];
        for (var y = 0; y < scene.Height; y++)
        {
            var chars = new char[scene.Width];
            for (var x = 0; x < scene.Width; x++)
            {
                chars[x] = TerrainMovementCode(ExplorationRules.GetCellTerrainRule(scene, x, y, z), ExplorationRules.GetCellTerrain(scene, x, y, z));
            }

            rows[y] = new string(chars);
        }

        return rows;
    }

    private static string[] BuildTopDownTerrainCodes(SceneDefinition scene, ProjectedTopDownMap topDown)
    {
        var grid = new char[topDown.Height][];
        for (var y = 0; y < topDown.Height; y++)
        {
            grid[y] = new string('.', topDown.Width).ToCharArray();
        }

        foreach (var cell in topDown.Cells)
        {
            if (cell.Y >= 0 && cell.Y < topDown.Height && cell.X >= 0 && cell.X < topDown.Width)
            {
                var rule = ExplorationRules.GetCellTerrainRule(scene, cell.X, cell.Y, cell.Z);
                grid[cell.Y][cell.X] = TerrainMovementCode(rule, cell.Terrain);
            }
        }

        return grid.Select(row => new string(row)).ToArray();
    }

    private static char TerrainMovementCode(TerrainRuleDefinition rule, string terrain)
    {
        if (rule.BlocksMovement)
        {
            return '#';
        }

        return ExplorationRules.IsDifficultTerrain(terrain) ? '~' : '.';
    }

    private object HandleKickLobbyMember(KickLobbyMemberRequest request)
    {
        var previousLobby = this.Lobbies.GetLobby(request.LobbyId);
        var kickedName = previousLobby?.Members
            .FirstOrDefault(member => member.PlayerId == request.TargetPlayerId)?.DisplayName;
        var result = this.Lobbies.KickMember(request.LobbyId, request.PlayerId, request.TargetPlayerId);
        if (result.Success && result.Lobby is not null &&
            result.Lobby.Status == LobbyStatus.InGame &&
            this.lobbyGameIds.TryGetValue(result.Lobby.LobbyId, out var gameId) &&
            this.sessionParticipants.TryGetValue(gameId, out var participants))
        {
            participants.TryRemove(request.TargetPlayerId, out _);
            this.HandleSharedTimeParticipantUnavailable(gameId, request.TargetPlayerId, notify: false);
            this.AddGameSystemNotice(gameId, $"{kickedName ?? "A player"} was removed from the session.");
            this.NotifyGameSnapshot(gameId);
        }

        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private object HandleTransferHost(TransferLobbyHostRequest request)
    {
        var result = this.Lobbies.TransferHost(request.LobbyId, request.PlayerId, request.TargetPlayerId);
        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private object HandleInviteToLobby(InviteToLobbyRequest request)
    {
        var result = this.Lobbies.InvitePlayer(request.LobbyId, request.PlayerId, request.InviteeId);
        return result.Success && result.Lobby is not null
            ? new LobbyStateUpdatedEvent { Lobby = this.ToMessage(result.Lobby) }
            : Error(result.ErrorCode ?? "lobby_error", result.Error);
    }

    private object HandleLobbyChat(LobbyChatRequest request)
    {
        var result = this.Lobbies.SendChat(request.LobbyId, request.PlayerId, (LobbyChatChannel)request.Channel, request.Text);
        if (!result.Success || result.Message is null)
        {
            return Error("chat_rejected", result.Error);
        }

        var message = result.Message;
        return new LobbyChatMessageEvent
        {
            MessageId = message.MessageId,
            LobbyId = message.LobbyId,
            SenderId = message.SenderId,
            SenderName = message.SenderName,
            SenderRole = (int)message.SenderRole,
            Channel = (int)message.Channel,
            Text = message.Text,
            GameElapsedSeconds = message.GameElapsedSeconds,
            TimestampUtcTicks = message.TimestampUtc.Ticks,
        };
    }

    private async Task<object> HandleListVaultAsync(ListVaultCharactersRequest request, CancellationToken cancellationToken)
    {
        var summaries = await this.Vault.ListAsync(request.PlayerId, cancellationToken);
        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var linksByVaultId = new Dictionary<Guid, List<SaveMetadata>>();
        foreach (var save in saves)
        {
            foreach (var vaultId in save.LinkedVaultCharacterIds ?? Array.Empty<Guid>())
            {
                if (!linksByVaultId.TryGetValue(vaultId, out var linkedSaves))
                {
                    linkedSaves = new List<SaveMetadata>();
                    linksByVaultId[vaultId] = linkedSaves;
                }

                linkedSaves.Add(save);
            }
        }

        return new VaultListResponse
        {
            PlayerId = request.PlayerId,
            Characters = summaries
                .Select(summary => this.ToVaultSummaryMessage(
                    summary,
                    linksByVaultId.TryGetValue(summary.VaultCharacterId, out var linked) ? linked : Array.Empty<SaveMetadata>()))
                .ToArray(),
        };
    }

    private static IReadOnlyList<Guid> CollectLinkedVaultCharacterIds(GameState state)
        => state.Characters.Values
            .Where(character => character.VaultCharacterId is not null)
            .Select(character => character.VaultCharacterId!.Value)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

    private string? ResolveCampaignDisplayName(string? campaignId)
    {
        if (string.IsNullOrWhiteSpace(campaignId))
        {
            return null;
        }

        var pack = this.PackRegistry.GetPack(campaignId);
        return pack?.Manifest.Name ?? campaignId;
    }

    private VaultCharacterProvenance BuildVaultProvenance(GameSession session)
        => new(
            CampaignId: string.IsNullOrWhiteSpace(session.CampaignId) ? null : session.CampaignId,
            CampaignName: ResolveCampaignDisplayName(session.CampaignId),
            WorldName: string.IsNullOrWhiteSpace(session.WorldName) ? null : session.WorldName,
            SourceSaveId: string.IsNullOrWhiteSpace(session.SaveId) ? null : session.SaveId,
            SourceSaveName: string.IsNullOrWhiteSpace(session.DisplayName) ? null : session.DisplayName);

    private async Task RecordSessionVaultProvenanceAsync(
        GameSession session,
        bool logLink,
        CancellationToken cancellationToken = default)
    {
        var provenance = this.BuildVaultProvenance(session);
        var seen = new HashSet<Guid>();
        foreach (var character in session.State.Characters.Values)
        {
            if (character.VaultCharacterId is not { } vaultId || !seen.Add(vaultId))
            {
                continue;
            }

            await this.Vault.RecordProvenanceAsync(character.OwnerId, vaultId, provenance, cancellationToken);
            if (logLink)
            {
                var loaded = await this.Vault.GetAsync(character.OwnerId, vaultId, cancellationToken: cancellationToken);
                var row = loaded.Summary?.Provenance;
                var linkKind = row?.IsBranch == true
                    ? "a Branch copy (its own Vault history; the original remains separate)"
                    : row?.IsCopy == true
                        ? "a Copy (the original remains untouched)"
                        : "its Original Vault character (campaign progress will update that Vault row)";
                this.AppendSessionLog(
                    session.State.GameId,
                    $"Vault link: '{character.Name}' is linked to {linkKind}.");
            }
        }
    }

    private VaultCharacterSummaryMessage ToVaultSummaryMessage(
        VaultCharacterSummary summary,
        IReadOnlyList<SaveMetadata> linkedSaves)
    {
        var orderedSaves = linkedSaves.OrderByDescending(save => save.UpdatedAt).ToArray();
        var primarySave = orderedSaves.FirstOrDefault();
        var provenance = summary.Provenance;
        var campaignId = primarySave?.CampaignId ?? provenance?.CampaignId;
        var campaignName = ResolveCampaignDisplayName(campaignId) ?? provenance?.CampaignName;
        var worldName = primarySave?.WorldName ?? provenance?.WorldName;
        var sourceSaveId = primarySave?.SaveId ?? provenance?.SourceSaveId;
        var sourceSaveName = primarySave?.DisplayName ?? provenance?.SourceSaveName;
        var isBranch = provenance?.IsBranch == true;
        var isCopy = provenance?.IsCopy == true;
        var isLinked = linkedSaves.Count > 0;
        return new VaultCharacterSummaryMessage
        {
            VaultCharacterId = summary.VaultCharacterId,
            OwnerPlayerId = summary.OwnerPlayerId,
            Name = summary.Name,
            ClassId = summary.ClassId,
            SpeciesId = summary.SpeciesId,
            Level = summary.Level,
            CurrentVersion = summary.CurrentVersion,
            CreatedAtTicks = summary.CreatedAtUtc.Ticks,
            UpdatedAtTicks = summary.UpdatedAtUtc.Ticks,
            CampaignId = campaignId,
            CampaignName = campaignName,
            WorldName = worldName,
            SourceSaveId = sourceSaveId,
            SourceSaveName = sourceSaveName,
            OriginVaultCharacterId = provenance?.OriginVaultCharacterId,
            IsBranch = isBranch,
            IsOrphaned = (isBranch || isCopy) && !isLinked && !string.IsNullOrWhiteSpace(provenance?.SourceSaveId),
            IsLinked = isLinked,
            IsCopy = isCopy,
            IsOriginal = provenance?.IsOriginal == true,
            LinkedSaveNames = orderedSaves
                .Select(save => string.IsNullOrWhiteSpace(save.DisplayName) ? save.SaveId : save.DisplayName)
                .Distinct(StringComparer.Ordinal)
                .ToArray(),
        };
    }

    private async Task<object> HandleCopyVaultAsync(CopyVaultCharacterRequest request, CancellationToken cancellationToken)
    {
        var copied = await this.Vault.CopyAsync(request.PlayerId, request.VaultCharacterId, cancellationToken);
        if (!copied.Success || copied.Summary is null)
        {
            return new LobbyErrorEvent
            {
                Code = copied.Code.ToString().ToLowerInvariant(),
                Message = copied.Error ?? "Could not copy vault character.",
            };
        }

        return new VaultCharacterCopiedEvent
        {
            PlayerId = request.PlayerId,
            SourceVaultCharacterId = request.VaultCharacterId,
            Character = this.ToVaultSummaryMessage(copied.Summary, Array.Empty<SaveMetadata>()),
        };
    }

    private async Task<object> HandleListRecoverableVaultCharactersAsync(
        ListRecoverableVaultCharactersRequest request,
        CancellationToken cancellationToken)
    {
        var candidates = new List<RecoverableVaultCharacterMessage>();
        var vaultExists = new Dictionary<Guid, bool>();

        async Task<bool> VaultExistsAsync(Guid vaultId)
        {
            if (!vaultExists.TryGetValue(vaultId, out var exists))
            {
                var loaded = await this.Vault.GetAsync(request.PlayerId, vaultId, cancellationToken: cancellationToken);
                exists = loaded.Success;
                vaultExists[vaultId] = exists;
            }

            return exists;
        }

        foreach (var session in this.sessions.Values)
        {
            GameState state;
            try
            {
                state = session.State;
            }
            catch (ObjectDisposedException)
            {
                continue;
            }

            foreach (var character in state.Characters.Values.Where(c => c.OwnerId == request.PlayerId))
            {
                if (character.VaultCharacterId is { } linkedId && await VaultExistsAsync(linkedId))
                {
                    continue;
                }

                candidates.Add(new RecoverableVaultCharacterMessage
                {
                    SourceKind = "session",
                    SourceId = state.GameId.ToString(),
                    SourceLabel = session.DisplayName,
                    CampaignCharacterId = character.Id,
                    Name = character.Name,
                    ClassId = character.ClassId,
                    SpeciesId = character.SpeciesId,
                    Level = character.Level,
                    PreviousVaultCharacterId = character.VaultCharacterId,
                    PreviousVaultBaseVersion = character.VaultBaseVersion,
                    CampaignId = session.CampaignId,
                    CampaignName = ResolveCampaignDisplayName(session.CampaignId),
                    WorldName = session.WorldName,
                });
            }
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        foreach (var save in saves.Where(save => save.HostPlayerId == request.PlayerId && !save.Corrupt))
        {
            var loaded = await this.saveManager.LoadAsync(save.SaveId, cancellationToken);
            if (!loaded.Success || loaded.State is null)
            {
                continue;
            }

            foreach (var character in loaded.State.Characters.Values.Where(c => c.OwnerId == request.PlayerId))
            {
                if (character.VaultCharacterId is { } linkedId && await VaultExistsAsync(linkedId))
                {
                    continue;
                }

                candidates.Add(new RecoverableVaultCharacterMessage
                {
                    SourceKind = "save",
                    SourceId = save.SaveId,
                    SourceLabel = save.DisplayName,
                    CampaignCharacterId = character.Id,
                    Name = character.Name,
                    ClassId = character.ClassId,
                    SpeciesId = character.SpeciesId,
                    Level = character.Level,
                    PreviousVaultCharacterId = character.VaultCharacterId,
                    PreviousVaultBaseVersion = character.VaultBaseVersion,
                    CampaignId = save.CampaignId,
                    CampaignName = ResolveCampaignDisplayName(save.CampaignId),
                    WorldName = save.WorldName,
                });
            }
        }

        return new ListRecoverableVaultCharactersResponse
        {
            PlayerId = request.PlayerId,
            Candidates = candidates.ToArray(),
        };
    }

    private async Task<object> HandleRecoverVaultCharacterAsync(
        RecoverVaultCharacterRequest request,
        CancellationToken cancellationToken)
    {
        var sourceKind = (request.SourceKind ?? string.Empty).Trim().ToLowerInvariant();
        Character? character = null;
        string? campaignId = null;
        string? campaignName = null;
        string? worldName = null;
        string? sourceLabel = null;
        GameSession? sourceSession = null;
        SaveMetadata? sourceSave = null;
        SaveLoadOutcome? loadedSave = null;
        if (sourceKind == "session")
        {
            if (!Guid.TryParse(request.SourceId, out var gameId))
            {
                return Error("invalid_source", "Session source id must be a game id.");
            }

            sourceSession = this.sessions.Values.FirstOrDefault(candidate => candidate.State.GameId == gameId);
            if (sourceSession is null)
            {
                return Error("source_not_found", "Source campaign session was not found.");
            }

            if (!sourceSession.State.Characters.TryGetValue(request.CampaignCharacterId, out character) ||
                character.OwnerId != request.PlayerId)
            {
                return Error("character_not_found", "Campaign character was not found in the source session.");
            }

            campaignId = sourceSession.CampaignId;
            campaignName = ResolveCampaignDisplayName(campaignId);
            worldName = sourceSession.WorldName;
            sourceLabel = sourceSession.DisplayName;
        }
        else if (sourceKind == "save")
        {
            var saves = await this.saveManager.ListSavesAsync(cancellationToken);
            sourceSave = saves.FirstOrDefault(save => string.Equals(save.SaveId, request.SourceId, StringComparison.OrdinalIgnoreCase));
            if (sourceSave is null || sourceSave.HostPlayerId != request.PlayerId)
            {
                return Error("source_not_found", "Source campaign save was not found.");
            }

            loadedSave = await this.saveManager.LoadAsync(sourceSave.SaveId, cancellationToken);
            if (!loadedSave.Success || loadedSave.State is null ||
                !loadedSave.State.Characters.TryGetValue(request.CampaignCharacterId, out character) ||
                character.OwnerId != request.PlayerId)
            {
                return Error("character_not_found", "Campaign character was not found in the source save.");
            }

            campaignId = sourceSave.CampaignId;
            campaignName = ResolveCampaignDisplayName(campaignId);
            worldName = sourceSave.WorldName;
            sourceLabel = sourceSave.DisplayName;
        }
        else
        {
            return Error("invalid_source", "SourceKind must be 'session' or 'save'.");
        }

        if (character.VaultCharacterId is { } existingVaultId)
        {
            var existing = await this.Vault.GetAsync(request.PlayerId, existingVaultId, cancellationToken: cancellationToken);
            if (existing.Success)
            {
                return Error("vault_character_exists", "This campaign character is already linked to an existing Vault character.");
            }
        }

        var provenance = new VaultCharacterProvenance(
            CampaignId: string.IsNullOrWhiteSpace(campaignId) ? null : campaignId,
            CampaignName: campaignName,
            WorldName: string.IsNullOrWhiteSpace(worldName) ? null : worldName,
            SourceSaveId: sourceKind == "save" ? sourceSave!.SaveId : null,
            SourceSaveName: sourceKind == "save" ? sourceLabel : null,
            IsOriginal: true);
        var recoveredCharacter = character with
        {
            Id = Guid.NewGuid(),
            OwnerId = request.PlayerId,
            VaultCharacterId = null,
            VaultBaseVersion = null,
        };
        var created = await this.Vault.CreateAsync(request.PlayerId, recoveredCharacter, cancellationToken, provenance);
        if (!created.Success || created.Summary is null)
        {
            return Error(created.Code.ToString().ToLowerInvariant(), created.Error ?? "Could not restore character to Vault.");
        }

        var restoredVaultId = created.Summary.VaultCharacterId;
        if (sourceSession is not null)
        {
            var state = sourceSession.State;
            var characters = new Dictionary<Guid, Character>(state.Characters)
            {
                [character.Id] = character with { VaultCharacterId = restoredVaultId, VaultBaseVersion = 1 },
            };
            sourceSession.SetState(state with { Characters = characters }, markDirty: true);
            sourceSession.RequestAutosave();
        }
        else if (loadedSave?.State is not null && sourceSave is not null)
        {
            var state = loadedSave.State;
            var characters = new Dictionary<Guid, Character>(state.Characters)
            {
                [character.Id] = character with { VaultCharacterId = restoredVaultId, VaultBaseVersion = 1 },
            };
            var metadata = sourceSave with
            {
                UpdatedAt = DateTime.UtcNow,
                LinkedVaultCharacterIds = null,
            };
            var saved = await this.saveManager.SaveSlotAsync(state with { Characters = characters }, metadata, cancellationToken);
            if (!saved.Success)
            {
                return Error("save_failed", saved.Error ?? "Restored the Vault character, but could not update the campaign save link.");
            }
        }

        var allSaves = await this.saveManager.ListSavesAsync(cancellationToken);
        var linkedSaves = allSaves.Where(save => (save.LinkedVaultCharacterIds ?? Array.Empty<Guid>()).Contains(restoredVaultId)).ToArray();
        return new VaultCharacterRecoveredEvent
        {
            PlayerId = request.PlayerId,
            CampaignCharacterId = character.Id,
            SourceKind = sourceKind,
            SourceId = request.SourceId,
            Character = this.ToVaultSummaryMessage(created.Summary, linkedSaves),
        };
    }

    private async Task<int> CleanupOrphanedVaultBranchesAsync(CancellationToken cancellationToken)
    {
        var remainingSaves = await this.saveManager.ListSavesAsync(cancellationToken);
        var saveIds = remainingSaves.Select(save => save.SaveId).ToArray();
        var linkedVaultIds = remainingSaves
            .SelectMany(save => save.LinkedVaultCharacterIds ?? Array.Empty<Guid>())
            .Distinct()
            .ToArray();
        return await this.Vault.DeleteOrphanedBranchesAsync(saveIds, linkedVaultIds, cancellationToken);
    }

    private async Task<object> HandleDeleteVaultAsync(DeleteVaultCharacterRequest request, CancellationToken cancellationToken)
    {
        var linkedSessionCharacters = new List<(GameSession Session, Guid CharacterId)>();
        foreach (var session in this.sessions.Values)
        {
            try
            {
                foreach (var character in session.State.Characters.Values.Where(c => c.VaultCharacterId == request.VaultCharacterId))
                {
                    linkedSessionCharacters.Add((session, character.Id));
                }
            }
            catch (ObjectDisposedException)
            {
            }
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var linkedSaves = saves
            .Where(save => (save.LinkedVaultCharacterIds ?? Array.Empty<Guid>()).Contains(request.VaultCharacterId))
            .ToArray();
        var inUse = linkedSessionCharacters.Count > 0 || linkedSaves.Length > 0;
        if (inUse && !request.Unlink)
        {
            var details = linkedSaves
                .Select(save => $"'{save.DisplayName}' ({ResolveCampaignDisplayName(save.CampaignId) ?? save.CampaignId ?? "campaign"})")
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (linkedSessionCharacters.Count > 0)
            {
                details.Insert(0, $"{linkedSessionCharacters.Select(item => item.Session.DisplayName).Distinct(StringComparer.Ordinal).Count()} active campaign session(s)");
            }

            return new LobbyErrorEvent
            {
                Code = "vault_character_in_use",
                Message = $"This Vault character is still used by {string.Join(", ", details)}. Campaign copies remain playable, but deleting will unlink them so they stop syncing to the Vault. Confirm Delete and Unlink to continue.",
            };
        }

        var unlinkedCount = 0;
        if (request.Unlink)
        {
            foreach (var group in linkedSessionCharacters.GroupBy(item => item.Session))
            {
                var session = group.Key;
                var state = session.State;
                var characters = new Dictionary<Guid, Character>(state.Characters);
                foreach (var characterId in group.Select(item => item.CharacterId).Distinct())
                {
                    if (characters.TryGetValue(characterId, out var character))
                    {
                        characters[characterId] = character with { VaultCharacterId = null, VaultBaseVersion = null };
                        unlinkedCount++;
                    }
                }

                session.SetState(state with { Characters = characters }, markDirty: true);
                session.RequestAutosave();
            }

            foreach (var save in linkedSaves)
            {
                if (this.IsSaveInUse(save.SaveId))
                {
                    continue;
                }

                if (await this.saveManager.DetachVaultCharacterAsync(save.SaveId, request.VaultCharacterId, cancellationToken))
                {
                    unlinkedCount++;
                }
            }
        }

        var deleted = await this.Vault.DeleteAsync(request.PlayerId, request.VaultCharacterId, cancellationToken);
        return new VaultCharacterDeletedEvent
        {
            PlayerId = request.PlayerId,
            VaultCharacterId = request.VaultCharacterId,
            Deleted = deleted,
            UnlinkedCampaignCopies = unlinkedCount,
        };
    }

    private async Task<object> HandleImportVaultAsync(ImportVaultCharacterRequest request, CancellationToken cancellationToken)
    {
        var result = await this.Vault.ImportToCampaignAsync(
            request.PlayerId,
            request.VaultCharacterId,
            request.CampaignCharacterId,
            request.Version,
            cancellationToken);
        if (!result.Success || result.Character is null)
        {
            return Error(result.Code.ToString().ToLowerInvariant(), result.Error);
        }

        return new ImportVaultCharacterResponse
        {
            PlayerId = request.PlayerId,
            CampaignCharacterId = request.CampaignCharacterId,
            VaultCharacterId = request.VaultCharacterId,
            BaseVersion = result.Character.VaultBaseVersion ?? result.Version ?? 1,
        };
    }

    private (string Code, string Message)? ValidateLobbyPackSettings(LobbySettings settings)
    {
        var world = settings.EffectiveWorldCreation;
        if (!Enum.IsDefined(world.WorldSize))
        {
            return ("invalid_world_size", $"World size '{world.WorldSize}' is invalid.");
        }

        if (world.GenerationOptions is { } options)
        {
            var normalized = options.Normalize();
            if (options.WaterCoverage is < 0.0 or > 0.70 ||
                options.TemperatureBias is < -1.0 or > 1.0 ||
                options.MoistureBias is < -1.0 or > 1.0 ||
                options.Ruggedness is < 0.0 or > 1.0 ||
                options.RiverDensity is < 0.0 or > 1.0 ||
                options.SettlementDensity is < 0.0 or > 1.0 ||
                options.SiteDensity is < 0.0 or > 1.0 ||
                options.RoadDensity is < 0.0 or > 1.0 ||
                options.MonsterAbundance is < 0.0 or > 1.0 ||
                options.WildlifeAbundance is < 0.0 or > 1.0 ||
                options.HazardIntensity is < 0.0 or > 1.0 ||
                options.MaxDangerTier is < 1 or > 20 ||
                (options.FactionCount is { } count && (count < WorldGenerationOptions.MinFactionCount || count > WorldGenerationOptions.MaxFactionCount)))
            {
                return ("invalid_worldgen_options", "World generation options are outside valid bounds.");
            }

            _ = normalized;
        }

        if (this.PackRegistry.Packs.Count == 0)
        {
            return null;
        }

        var campaignId = world.CampaignId;
        PackDescriptor? campaign = null;
        if (!string.IsNullOrWhiteSpace(campaignId))
        {
            campaign = this.PackRegistry.GetPack(campaignId);
            if (campaign is null)
            {
                return ("missing_campaign", $"Campaign pack '{campaignId}' is not installed.");
            }

            if (campaign.Kind != PackKind.Campaign)
            {
                return ("invalid_campaign_kind", $"Pack '{campaignId}' is kind '{campaign.Kind}', not 'campaign'.");
            }

            var campaignMeta = campaign.Manifest.Campaign;
            if (!string.IsNullOrWhiteSpace(world.WorldgenThemeId))
            {
                var allowedThemes = campaignMeta?.WorldgenThemeIds;
                if (allowedThemes is { Count: > 0 } &&
                    !allowedThemes.Contains(world.WorldgenThemeId, StringComparer.OrdinalIgnoreCase))
                {
                    return ("invalid_worldgen_theme", $"Worldgen theme '{world.WorldgenThemeId}' is not supported by generator pack '{campaignId}'.");
                }
            }

            if (!string.IsNullOrWhiteSpace(world.WorldgenPresetId))
            {
                var presets = campaignMeta?.WorldgenPresets;
                if (presets is null || !presets.Any(p => string.Equals(p.Id, world.WorldgenPresetId, StringComparison.OrdinalIgnoreCase)))
                {
                    return ("invalid_worldgen_preset", $"Worldgen preset '{world.WorldgenPresetId}' is not defined by generator pack '{campaignId}'.");
                }
            }
        }

        var modPackIds = world.ModPackIds;
        if (modPackIds is { Count: > 0 })
        {
            var effectiveCampaignId = !string.IsNullOrWhiteSpace(campaignId)
                ? campaignId
                : this.PackRegistry.GetPack(CoreProtectedContent.DefaultCampaignId) is not null
                    ? CoreProtectedContent.DefaultCampaignId
                    : null;

            foreach (var modId in modPackIds.Where(id => !string.IsNullOrWhiteSpace(id)))
            {
                var compat = this.PackRegistry.CheckModCompatibility(modId, effectiveCampaignId);
                if (!compat.IsCompatible)
                {
                    return (
                        compat.ErrorCode ?? "incompatible_mod",
                        compat.Reason ?? $"Mod '{modId}' is incompatible with campaign '{effectiveCampaignId ?? "none"}'.");
                }
            }
        }

        return null;
    }

    private static WorldGenerationOptions? ToDomainGenerationOptions(WorldGenerationOptionsMessage? message, WorldSize size)
    {
        if (message is null)
        {
            return null;
        }

        var defaults = WorldGenerationOptions.Default;
        return new WorldGenerationOptions(
            Size: size,
            WaterCoverage: message.WaterCoverage ?? defaults.WaterCoverage,
            TemperatureBias: message.TemperatureBias ?? defaults.TemperatureBias,
            MoistureBias: message.MoistureBias ?? defaults.MoistureBias,
            Ruggedness: message.Ruggedness ?? defaults.Ruggedness,
            RiverDensity: message.RiverDensity ?? defaults.RiverDensity,
            SettlementDensity: message.SettlementDensity ?? defaults.SettlementDensity,
            SiteDensity: message.SiteDensity ?? defaults.SiteDensity,
            RoadDensity: message.RoadDensity ?? defaults.RoadDensity,
            MonsterAbundance: message.MonsterAbundance ?? defaults.MonsterAbundance,
            WildlifeAbundance: message.WildlifeAbundance ?? defaults.WildlifeAbundance,
            HazardIntensity: message.HazardIntensity ?? defaults.HazardIntensity,
            MaxDangerTier: message.MaxDangerTier ?? defaults.MaxDangerTier,
            MultiClimateWorld: message.MultiClimateWorld ?? defaults.MultiClimateWorld,
            FactionCount: message.FactionCount ?? defaults.FactionCount);
    }

    private static WorldGenerationOptionsMessage ToMessageGenerationOptions(WorldGenerationOptions options)
        => new()
        {
            WaterCoverage = options.WaterCoverage,
            TemperatureBias = options.TemperatureBias,
            MoistureBias = options.MoistureBias,
            Ruggedness = options.Ruggedness,
            RiverDensity = options.RiverDensity,
            SettlementDensity = options.SettlementDensity,
            SiteDensity = options.SiteDensity,
            RoadDensity = options.RoadDensity,
            MonsterAbundance = options.MonsterAbundance,
            WildlifeAbundance = options.WildlifeAbundance,
            HazardIntensity = options.HazardIntensity,
            MaxDangerTier = options.MaxDangerTier,
            MultiClimateWorld = options.MultiClimateWorld,
            FactionCount = options.FactionCount,
        };

    private static LobbySettings ToDomainSettings(LobbySettingsMessage message)
    {
        var world = message.WorldCreation ?? new WorldCreationSettingsMessage();
        return new(
            message.Name,
            (LobbyVisibility)message.Visibility,
            message.MaxPlayers,
            message.MaxSpectators,
            message.Password,
            message.SceneId,
            message.MulticlassingEnabled,
            message.MilestoneLeveling,
            message.EncumbranceVariant,
            message.WeightlessCoins,
            ToDomainWorldCreation(world),
            message.ResumeSaveId);
    }

    private static WorldCreationSettings ToDomainWorldCreation(WorldCreationSettingsMessage world)
    {
        var worldSize = (WorldSize)world.WorldSize;
        return new WorldCreationSettings(
            CampaignId: world.CampaignId,
            ModPackIds: world.ModPackIds,
            WorldName: world.WorldName,
            WorldgenThemeId: world.WorldgenThemeId,
            WorldSeed: world.WorldSeed,
            WorldgenPresetId: world.WorldgenPresetId,
            WorldSize: worldSize,
            GenerationOptions: ToDomainGenerationOptions(world.Options, worldSize),
            StartingSiteId: world.StartingSiteId);
    }

    private static LobbySettingsMessage ToMessageSettings(LobbySettings settings)
    {
        var world = settings.EffectiveWorldCreation;
        return new()
        {
            Name = settings.Name,
            Visibility = (int)settings.Visibility,
            MaxPlayers = settings.MaxPlayers,
            MaxSpectators = settings.MaxSpectators,
            Password = settings.Password,
            SceneId = settings.SceneId,
            MulticlassingEnabled = settings.MulticlassingEnabled,
            MilestoneLeveling = settings.MilestoneLeveling,
            EncumbranceVariant = settings.EncumbranceVariant,
            WeightlessCoins = settings.WeightlessCoins,
            ResumeSaveId = settings.ResumeSaveId,
            WorldCreation = new WorldCreationSettingsMessage
            {
                CampaignId = world.CampaignId,
                ModPackIds = world.ModPackIds?.ToArray(),
                WorldName = world.WorldName,
                WorldgenThemeId = world.WorldgenThemeId,
                WorldSeed = world.WorldSeed,
                WorldgenPresetId = world.WorldgenPresetId,
                WorldSize = (int)world.WorldSize,
                Options = world.GenerationOptions is null ? null : ToMessageGenerationOptions(world.GenerationOptions),
                StartingSiteId = world.StartingSiteId,
            },
        };
    }

    private LobbyStateMessage ToMessage(LobbyState lobby, Guid? viewerId = null)
    {
        var effectiveViewerId = viewerId ?? lobby.Members.FirstOrDefault()?.PlayerId;
        var recentChat = effectiveViewerId is { } vid
            ? this.Lobbies.GetChatHistory(lobby.LobbyId, vid)
                .TakeLast(20)
                .Select(message => new LobbyChatMessageEvent
                {
                    MessageId = message.MessageId,
                    LobbyId = message.LobbyId,
                    SenderId = message.SenderId,
                    SenderName = message.SenderName,
                    SenderRole = (int)message.SenderRole,
                    Channel = (int)message.Channel,
                    Text = message.Text,
                    TimestampUtcTicks = message.TimestampUtc.Ticks,
                })
                .ToArray()
            : Array.Empty<LobbyChatMessageEvent>();

        return new LobbyStateMessage
        {
            LobbyId = lobby.LobbyId,
            JoinCode = lobby.JoinCode,
            Status = (int)lobby.Status,
            Settings = ToMessageSettings(lobby.Settings),
            Members = lobby.Members.Select(m =>
            {
                string? charName = null;
                string? charClass = null;
                string? charSpecies = null;
                int? charLevel = null;
                if (m.StagedCharacterId is { } charId)
                {
                    var vaultResult = this.Vault.GetAsync(m.PlayerId, charId).GetAwaiter().GetResult();
                    if (vaultResult.Success && vaultResult.Summary is not null)
                    {
                        charName = vaultResult.Summary.Name;
                        charClass = vaultResult.Summary.ClassId;
                        charSpecies = vaultResult.Summary.SpeciesId;
                        charLevel = vaultResult.Summary.Level;
                    }
                }

                return new LobbyMemberMessage
                {
                    PlayerId = m.PlayerId,
                    DisplayName = m.DisplayName,
                    Role = (int)m.Role,
                    IsReady = m.IsReady,
                    IsHost = m.IsHost,
                    IsOnline = m.IsOnline,
                    JoinOrder = m.JoinOrder,
                    StagedCharacterId = m.StagedCharacterId,
                    FollowCharacterId = m.FollowCharacterId,
                    StagedCharacterName = charName,
                    StagedCharacterClassId = charClass,
                    StagedCharacterSpeciesId = charSpecies,
                    StagedCharacterLevel = charLevel,
                    PresenceStatus = this.GetPresenceStatusForPlayer(m.PlayerId, m.IsOnline),
                };
            }).ToArray(),
            ActiveGameId = this.lobbyGameIds.TryGetValue(lobby.LobbyId, out var gameId) ? gameId : null,
            RecentChat = recentChat,
        };
    }

    private object HandleExplorationRecoverStable(ExplorationRecoverStableRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var characterId = GetControlledCharacterId(state, request.PlayerId);
        if (characterId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to recover.", this.BuildGameSnapshot(state));
        }

        var result = ExplorationRules.RecoverFromStable(state, characterId);
        if (!result.Success)
        {
            return this.ActionResult(false, result.Error ?? "Could not recover.", this.BuildGameSnapshot(state));
        }

        session.SetState(result.State);
        var message = result.Events?.FirstOrDefault()?.Message ?? "Regained consciousness with 1 HP.";
        return this.ActionResult(true, message, this.BuildGameSnapshot(result.State));
    }

    private object HandleExplorationRest(ExplorationRestRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is not null)
        {
            return this.ActionResult(false, "Cannot rest during combat.", this.BuildGameSnapshot(state));
        }

        var characterId = GetControlledCharacterId(state, request.PlayerId);
        if (characterId == Guid.Empty || !state.Characters.TryGetValue(characterId, out var restCharacter))
        {
            return this.ActionResult(false, "No active character available to rest.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, characterId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        if (!Enum.IsDefined(typeof(RestKind), request.RestKind))
        {
            return this.ActionResult(false, "Invalid rest kind.", this.BuildGameSnapshot(state));
        }

        var kind = (RestKind)request.RestKind;
        var requestedChoices = request.CharacterChoices ?? Array.Empty<RestCharacterChoiceMessage>();
        var seenCharacters = new HashSet<Guid>();
        foreach (var choice in requestedChoices)
        {
            if (!seenCharacters.Add(choice.CharacterId))
            {
                return this.ActionResult(false, "Duplicate rest choice for the same character.", this.BuildGameSnapshot(state));
            }

            if (!this.TryValidateRestCharacterChoice(state, request.PlayerId, kind, choice, out var choiceError))
            {
                return this.ActionResult(false, choiceError, this.BuildGameSnapshot(state));
            }
        }

        var restPrecheck = ExplorationRules.StartRest(state, this.Content, kind);
        if (!restPrecheck.Success)
        {
            return this.ActionResult(false, restPrecheck.Error ?? "Could not start rest.", this.BuildGameSnapshot(state));
        }

        var label = kind == RestKind.ShortRest ? "Short Rest (1h)" : "Long Rest (8h)";
        var choiceSummary = this.FormatRestChoiceSummary(state, kind, requestedChoices);
        var description = $"{restCharacter.Name} proposes a {label}" +
            (string.IsNullOrWhiteSpace(choiceSummary) ? string.Empty : $" ({choiceSummary})") + ".";
        var action = this.CreatePendingSharedTimeAction(
            session,
            state,
            request.PlayerId,
            characterId,
            restCharacter.Name,
            kind == RestKind.ShortRest ? SharedTimeActionKind.ShortRest : SharedTimeActionKind.LongRest,
            description,
            requestedChoices,
            choiceSummary,
            entryId: null);
        if (!this.HasOtherEligibleVoter(action))
        {
            var (success, message, finalState) = this.ExecutePendingSharedTimeAction(state, action);
            if (!success || finalState is null)
            {
                return this.ActionResult(false, message, this.BuildGameSnapshot(state));
            }

            session.SetState(finalState);
            if (kind == RestKind.LongRest)
            {
                session.RequestAutosave();
            }

            return this.ActionResult(true, message, this.BuildGameSnapshot(finalState));
        }

        this.QueueSharedTimeAction(action);
        var proposalMessage = $"{description} Awaiting party approval (1/{action.Voters.Count} approved).";
        this.AppendSessionLog(state.GameId, proposalMessage);
        return this.ActionResult(true, proposalMessage, this.BuildGameSnapshot(state));
    }

    private bool TryValidateRestCharacterChoice(
        GameState state,
        Guid ownerPlayerId,
        RestKind kind,
        RestCharacterChoiceMessage choice,
        out string error)
    {
        error = string.Empty;
        if (choice.CharacterId == Guid.Empty ||
            !state.Characters.TryGetValue(choice.CharacterId, out var character) ||
            !state.Party.Active.Any(member => member.CharacterId == choice.CharacterId && member.OwnerId == ownerPlayerId))
        {
            error = "Rest choice references a character you do not control in the active party.";
            return false;
        }

        if (character.IsDead)
        {
            error = $"{character.Name} is dead and cannot choose rest benefits.";
            return false;
        }

        if (character.CurrentHp <= 0)
        {
            error = $"{character.Name} must be conscious to spend Hit Dice or change rest choices.";
            return false;
        }

        if (kind == RestKind.ShortRest)
        {
            if (choice.PreparedSpellIds is not null ||
                !string.IsNullOrWhiteSpace(choice.SwapOutWeaponMasteryId) ||
                !string.IsNullOrWhiteSpace(choice.SwapInWeaponMasteryId))
            {
                error = "Prepared spells and Weapon Mastery changes require a Long Rest.";
                return false;
            }

            if (choice.HitDiceToSpend < 0)
            {
                error = "Hit Dice to spend cannot be negative.";
                return false;
            }

            if (choice.HitDiceToSpend > 0)
            {
                if (!this.Content.Classes.TryGetValue(character.ClassId, out var restClass))
                {
                    error = "Unknown character class.";
                    return false;
                }

                var classLevel = character.Progression.ClassLevels.GetValueOrDefault(restClass.Id);
                var spentDice = character.Progression.HitDiceSpent.GetValueOrDefault(restClass.Id);
                var available = Math.Max(0, classLevel - spentDice);
                if (choice.HitDiceToSpend > available)
                {
                    error = $"Not enough Hit Dice remaining for {character.Name}.";
                    return false;
                }
            }

            if (!this.TryValidateRestChoiceUpdates(character, ProgressionRestKind.ShortRest, choice.ChoiceUpdates, out error))
            {
                return false;
            }

            return true;
        }

        if (choice.HitDiceToSpend != 0)
        {
            error = "Hit Dice can only be spent during a Short Rest.";
            return false;
        }

        if (choice.PreparedSpellIds is not null)
        {
            var casterClass = this.ResolveCasterClass(character);
            if (casterClass is null)
            {
                error = $"{character.Name} is not a spellcaster.";
                return false;
            }

            try
            {
                _ = SpellRules.PrepareSpells(
                    character,
                    this.Content,
                    casterClass.Id,
                    choice.PreparedSpellIds,
                    inCombat: false,
                    completedLongRest: true);
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        if (string.IsNullOrWhiteSpace(choice.SwapOutWeaponMasteryId) != string.IsNullOrWhiteSpace(choice.SwapInWeaponMasteryId))
        {
            error = "Both swap-out and swap-in Weapon Mastery ids are required.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(choice.SwapOutWeaponMasteryId) &&
            !string.IsNullOrWhiteSpace(choice.SwapInWeaponMasteryId))
        {
            var swapCheck = ExplorationRules.SwapWeaponMastery(
                character,
                choice.SwapOutWeaponMasteryId,
                choice.SwapInWeaponMasteryId,
                this.Content);
            if (!swapCheck.Success)
            {
                error = swapCheck.Error ?? "Could not swap Weapon Mastery.";
                return false;
            }
        }

        if (!this.TryValidateRestChoiceUpdates(character, ProgressionRestKind.LongRest, choice.ChoiceUpdates, out error))
        {
            return false;
        }

        return true;
    }

    private bool TryValidateRestChoiceUpdates(
        Character character,
        ProgressionRestKind restKind,
        Dictionary<string, string[]>? updates,
        out string error)
    {
        error = string.Empty;
        if (updates is null || updates.Count == 0)
        {
            return true;
        }

        var converted = updates.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<string>)(pair.Value ?? Array.Empty<string>()),
            StringComparer.OrdinalIgnoreCase);
        if (!OptionMechanicsRules.ValidateAndApplyRestSwaps(character, this.Content, restKind, converted, out _, out var errors, out _))
        {
            error = string.Join(" ", errors);
            return false;
        }

        return true;
    }

    private string FormatRestChoiceSummary(GameState state, RestKind kind, IEnumerable<RestCharacterChoiceMessage> choices)
    {
        var lines = new List<string>();
        foreach (var choice in choices)
        {
            if (!state.Characters.TryGetValue(choice.CharacterId, out var character))
            {
                continue;
            }

            var details = new List<string>();
            if (kind == RestKind.ShortRest && choice.HitDiceToSpend > 0)
            {
                details.Add($"{choice.HitDiceToSpend} Hit {(choice.HitDiceToSpend == 1 ? "Die" : "Dice")}");
            }

            if (kind == RestKind.LongRest && choice.PreparedSpellIds is not null &&
                !SameSpellSet(character.Spellcasting.PreparedSpells, choice.PreparedSpellIds))
            {
                details.Add("changes prepared spells");
            }

            if (kind == RestKind.LongRest &&
                !string.IsNullOrWhiteSpace(choice.SwapOutWeaponMasteryId) &&
                !string.IsNullOrWhiteSpace(choice.SwapInWeaponMasteryId))
            {
                details.Add($"Weapon Mastery {this.FormatRestWeaponLabel(choice.SwapOutWeaponMasteryId)} -> {this.FormatRestWeaponLabel(choice.SwapInWeaponMasteryId)}");
            }

            if (choice.ChoiceUpdates is { Count: > 0 })
            {
                details.Add("rest feature choices updated");
            }

            if (details.Count > 0)
            {
                lines.Add($"{character.Name}: {string.Join("; ", details)}");
            }
        }

        return string.Join(" | ", lines);
    }

    private string FormatRestWeaponLabel(string itemId)
    {
        if (!this.Content.Items.TryGetValue(itemId, out var item))
        {
            return itemId;
        }

        var mastery = item.Mechanics?.Weapon?.MasteryProperty?.ToString();
        return string.IsNullOrWhiteSpace(mastery) ? item.Name : $"{item.Name} ({mastery})";
    }

    private PendingSharedTimeAction CreatePendingSharedTimeAction(
        GameSession session,
        GameState state,
        Guid initiatorPlayerId,
        Guid initiatorCharacterId,
        string initiatorName,
        SharedTimeActionKind kind,
        string description,
        IReadOnlyList<RestCharacterChoiceMessage>? restChoices = null,
        string? choiceSummary = null,
        string? entryId = null)
    {
        var lobby = this.FindLobbyForGame(state.GameId);
        var eligible = this.GetEligibleVoterIds(state, lobby);
        if (!eligible.Contains(initiatorPlayerId))
        {
            eligible.Insert(0, initiatorPlayerId);
        }

        var voters = eligible.Select(id => new PendingSharedTimeVoter(id, this.GetPlayerDisplayName(id, lobby))).ToList();
        var initiatorVoter = voters.FirstOrDefault(voter => voter.PlayerId == initiatorPlayerId);
        if (initiatorVoter is not null)
        {
            initiatorVoter.Status = SharedTimeVoteStatus.Approve;
            initiatorVoter.RestChoices = restChoices?.ToList() ?? new List<RestCharacterChoiceMessage>();
            initiatorVoter.ChoiceSummary = choiceSummary;
        }

        var timeout = this.SharedTimeVoteTimeout <= TimeSpan.Zero ? TimeSpan.FromSeconds(60) : this.SharedTimeVoteTimeout;
        return new PendingSharedTimeAction
        {
            ActionId = Guid.NewGuid(),
            GameId = state.GameId,
            Kind = kind,
            KindKey = DescribeSharedTimeActionKind(kind),
            Description = description,
            InitiatorPlayerId = initiatorPlayerId,
            InitiatorCharacterId = initiatorCharacterId,
            InitiatorName = initiatorName,
            Voters = voters,
            ExpiresAtUtcTicks = DateTime.UtcNow.Ticks + timeout.Ticks,
            EntryId = entryId,
        };
    }

    private bool HasOtherEligibleVoter(PendingSharedTimeAction action)
        => action.Voters.Count > 1;

    private void QueueSharedTimeAction(PendingSharedTimeAction action)
    {
        lock (this.sharedTimeLock)
        {
            this.pendingSharedTimeActions[action.GameId] = action;
            this.ScheduleSharedTimeExpiry(action);
        }
    }

    private object HandleVoteSharedTimeAction(VoteSharedTimeActionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        lock (this.sharedTimeLock)
        {
            if (!this.pendingSharedTimeActions.TryGetValue(request.GameId, out var action) || action.ActionId != request.ActionId)
            {
                return Error("no_pending_shared_time_action", "That shared-time proposal is no longer pending.");
            }

            var voter = action.Voters.FirstOrDefault(v => v.PlayerId == request.PlayerId);
            if (voter is null)
            {
                return Error("not_eligible_voter", "You are not eligible to vote on this proposal.");
            }

            if (request.Approve && action.Kind is SharedTimeActionKind.ShortRest or SharedTimeActionKind.LongRest)
            {
                var restKind = action.Kind == SharedTimeActionKind.ShortRest ? RestKind.ShortRest : RestKind.LongRest;
                var choices = request.CharacterChoices ?? Array.Empty<RestCharacterChoiceMessage>();
                var seen = new HashSet<Guid>();
                foreach (var choice in choices)
                {
                    if (!seen.Add(choice.CharacterId))
                    {
                        return Error("invalid_rest_choice", "Duplicate rest choice for the same character.");
                    }

                    if (!this.TryValidateRestCharacterChoice(session.State, request.PlayerId, restKind, choice, out var choiceError))
                    {
                        return Error("invalid_rest_choice", choiceError);
                    }
                }

                voter.RestChoices = choices.ToList();
                voter.ChoiceSummary = this.FormatRestChoiceSummary(session.State, restKind, choices);
            }
            else
            {
                voter.RestChoices = new List<RestCharacterChoiceMessage>();
                voter.ChoiceSummary = null;
            }

            voter.Status = request.Approve ? SharedTimeVoteStatus.Approve : SharedTimeVoteStatus.Reject;
            var count = action.Voters.Count;
            var yes = action.Voters.Count(v => v.Status == SharedTimeVoteStatus.Approve);
            var pending = action.Voters.Count(v => v.Status == SharedTimeVoteStatus.Pending);
            if (yes > count / 2)
            {
                this.pendingSharedTimeActions.TryRemove(request.GameId, out _);
                this.CancelSharedTimeTimer(action);
                var (success, message, finalState) = this.ExecutePendingSharedTimeAction(session.State, action);
                if (!success || finalState is null)
                {
                    this.AppendSessionLog(request.GameId, message);
                    return this.ActionResult(false, message, this.BuildGameSnapshot(session.State));
                }

                session.SetState(finalState);
                if (action.Kind == SharedTimeActionKind.LongRest)
                {
                    session.RequestAutosave();
                }

                this.AppendSessionLog(request.GameId, message);
                return this.ActionResult(true, message, this.BuildGameSnapshot(finalState));
            }

            if (yes + pending <= count / 2)
            {
                this.pendingSharedTimeActions.TryRemove(request.GameId, out _);
                this.CancelSharedTimeTimer(action);
                var rejected = $"Party rejected {action.InitiatorName}'s shared-time proposal ({yes}/{count} yes). No changes were made.";
                this.AppendSessionLog(request.GameId, rejected);
                return this.ActionResult(true, rejected, this.BuildGameSnapshot(session.State));
            }

            var voteMessage = $"{voter.DisplayName} voted {(request.Approve ? "yes" : "no")} ({yes}/{count} yes).";
            return this.ActionResult(true, voteMessage, this.BuildGameSnapshot(session.State));
        }
    }

    private object HandleCancelSharedTimeAction(CancelSharedTimeActionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        lock (this.sharedTimeLock)
        {
            if (!this.pendingSharedTimeActions.TryGetValue(request.GameId, out var action) || action.ActionId != request.ActionId)
            {
                return Error("no_pending_shared_time_action", "That shared-time proposal is no longer pending.");
            }

            if (action.InitiatorPlayerId != request.PlayerId)
            {
                return Error("not_initiator", "Only the initiating player can cancel this proposal.");
            }

            this.pendingSharedTimeActions.TryRemove(request.GameId, out _);
            this.CancelSharedTimeTimer(action);
            var cancelled = $"{action.InitiatorName}'s shared-time proposal was cancelled. No changes were made.";
            this.AppendSessionLog(request.GameId, cancelled);
            return this.ActionResult(true, cancelled, this.BuildGameSnapshot(session.State));
        }
    }

    private async Task<object> HandleLeaveGameAsync(LeaveGameRequest request, CancellationToken cancellationToken)
    {
        if (!this.sessionParticipants.TryGetValue(request.GameId, out var participants) ||
            !participants.TryRemove(request.PlayerId, out _))
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var pendingChanged = this.HandleSharedTimeParticipantUnavailable(request.GameId, request.PlayerId, notify: false);
        var lobby = this.FindLobbyForGame(request.GameId);
        var session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == request.GameId);
        var leavingIsHost = lobby?.Members.Any(member => member.PlayerId == request.PlayerId && member.IsHost) == true ||
                            session?.HostPlayerId == request.PlayerId;
        var endsSession = participants.IsEmpty || leavingIsHost;
        var hostEndedForParty = leavingIsHost && session is not null;
        if (endsSession)
        {
            if (hostEndedForParty)
            {
                foreach (var remainingPlayerId in participants.Keys.ToArray())
                {
                    participants.TryRemove(remainingPlayerId, out _);
                }

                this.sessionParticipants.TryRemove(request.GameId, out _);
            }

            if (lobby is not null)
            {
                foreach (var member in lobby.Members.ToArray())
                {
                    this.Lobbies.LeaveLobby(lobby.LobbyId, member.PlayerId);
                }
            }
            lock (this.sharedTimeLock)
            {
                if (this.pendingSharedTimeActions.TryRemove(request.GameId, out var action))
                {
                    this.CancelSharedTimeTimer(action);
                }
            }

            if (session is not null)
            {
                if (request.SkipSave)
                {
                    await session.ShutdownDiscardingPendingAsync();
                }
                else
                {
                    await this.SyncSessionVaultCharactersAsync(session, cancellationToken);
                    await session.ShutdownAsync(cancellationToken);
                }

                this.sessions.TryRemove(session.SessionId, out _);
            }

            this.sessionWorlds.TryRemove(request.GameId, out _);
            foreach (var pair in this.lobbyGameIds.Where(pair => pair.Value == request.GameId).ToArray())
            {
                this.lobbyGameIds.TryRemove(pair.Key, out _);
            }
        }
        else
        {
            this.sessionParticipants[request.GameId] = participants;
            this.AddGameSystemNotice(request.GameId, $"{this.GetPlayerDisplayName(request.PlayerId, lobby)} left the session.");
            _ = pendingChanged;
            this.NotifyGameSnapshot(request.GameId);
        }

        if (endsSession)
        {
            this.sessionCommunication.Clear(request.GameId);
        }

        var sessionEnded = endsSession || !this.sessionParticipants.TryGetValue(request.GameId, out var remaining) || remaining.IsEmpty;
        return new LeaveGameResponse
        {
            GameId = request.GameId,
            Success = true,
            Message = hostEndedForParty ? "Host ended the game session for all players." : "Left the game session.",
            SessionEnded = sessionEnded,
        };
    }

    private (bool Success, string Message, GameState? State) ExecutePendingSharedTimeAction(GameState state, PendingSharedTimeAction action)
    {
        if (action.Kind is SharedTimeActionKind.ShortRest or SharedTimeActionKind.LongRest)
        {
            var restKind = action.Kind == SharedTimeActionKind.ShortRest ? RestKind.ShortRest : RestKind.LongRest;
            var choices = action.Voters
                .Where(voter => voter.Status == SharedTimeVoteStatus.Approve)
                .SelectMany(voter => voter.RestChoices)
                .ToArray();
            return this.ExecuteRestAction(state, action.InitiatorCharacterId, restKind, choices);
        }

        if (!state.Characters.TryGetValue(action.InitiatorCharacterId, out var character) ||
            string.IsNullOrWhiteSpace(action.EntryId))
        {
            return (false, "The initiating character or item was not found.", null);
        }

        try
        {
            var entry = character.Inventory.Items.FirstOrDefault(item => string.Equals(item.InstanceId, action.EntryId, StringComparison.Ordinal));
            var itemName = entry is not null && this.Content.Items.TryGetValue(entry.ItemId, out var definition)
                ? definition.Name
                : action.EntryId;
            InventoryState updatedInventory;
            if (action.Kind == SharedTimeActionKind.Attune)
            {
                var attuneInventory = character.Inventory with
                {
                    Settings = character.Inventory.EffectiveSettings with
                    {
                        MaxAttunedItems = ClassFeatureRules.GetMaxAttunedItems(character, this.Content),
                    },
                };
                updatedInventory = InventoryRules.Attune(
                    attuneInventory,
                    this.Content.Items,
                    action.EntryId,
                    item => InventoryRules.MeetsAttunementPrerequisites(character, item, this.Content));
            }
            else
            {
                updatedInventory = InventoryRules.EndAttunement(character.Inventory, this.Content.Items, action.EntryId);
            }

            var updatedCharacter = character with { Inventory = updatedInventory };
            var preRestState = state with
            {
                Characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updatedCharacter },
            };
            if (!this.TryCompleteFocusedShortRest(preRestState, out var restedState, out var restError) || restedState is null)
            {
                return (false, restError ?? "Could not complete focused Short Rest.", null);
            }

            var cursed = action.Kind == SharedTimeActionKind.Attune &&
                         entry is not null &&
                         this.Content.Items.TryGetValue(entry.ItemId, out var itemDefinition) &&
                         InventoryRules.IsCursedItem(itemDefinition);
            var message = action.Kind == SharedTimeActionKind.Attune
                ? (cursed
                    ? $"{character.Name} attuned to {itemName} during a focused Short Rest. A curse takes hold!"
                    : $"{character.Name} attuned to {itemName} during a focused Short Rest.")
                : $"{character.Name} ended attunement to {itemName} during a focused Short Rest.";
            return (true, message, restedState);
        }
        catch (InvalidOperationException ex)
        {
            return (false, ex.Message, null);
        }
    }

    private (bool Success, string Message, GameState? State) ExecuteRestAction(
        GameState state,
        Guid initiatorCharacterId,
        RestKind kind,
        IReadOnlyList<RestCharacterChoiceMessage> choices)
    {
        _ = initiatorCharacterId;
        var seenChoices = new HashSet<Guid>();
        foreach (var choice in choices)
        {
            if (!seenChoices.Add(choice.CharacterId))
            {
                return (false, "Duplicate rest choice for the same character.", null);
            }

            var member = state.Party.Active.FirstOrDefault(candidate => candidate.CharacterId == choice.CharacterId);
            if (member is null)
            {
                return (false, "Rest choice references a character not in the active party.", null);
            }

            if (!this.TryValidateRestCharacterChoice(state, member.OwnerId, kind, choice, out var choiceError))
            {
                return (false, choiceError, null);
            }
        }

        var started = ExplorationRules.StartRest(state, this.Content, kind);
        if (!started.Success)
        {
            return (false, started.Error ?? "Could not start rest.", null);
        }

        var working = started.State;
        var notes = new List<string>();
        if (kind == RestKind.ShortRest)
        {
            foreach (var choice in choices.Where(choice => choice.HitDiceToSpend > 0))
            {
                var characterBefore = working.Characters[choice.CharacterId];
                var remainingBefore = Math.Max(0, characterBefore.Progression.TotalLevel - characterBefore.Progression.HitDiceSpent.Values.Sum());
                var dieNotes = new List<string>();
                var spentCount = 0;
                for (var i = 0; i < choice.HitDiceToSpend; i++)
                {
                    var spent = ExplorationRules.SpendHitDie(working, this.Content, choice.CharacterId);
                    if (!spent.Success)
                    {
                        break;
                    }

                    working = spent.State;
                    spentCount++;
                    var detail = spent.Events?.FirstOrDefault()?.Message;
                    if (!string.IsNullOrWhiteSpace(detail))
                    {
                        dieNotes.Add(detail);
                    }
                }

                var characterAfter = working.Characters[choice.CharacterId];
                var remainingAfter = Math.Max(0, characterAfter.Progression.TotalLevel - characterAfter.Progression.HitDiceSpent.Values.Sum());
                var dieLabel = spentCount == 1 ? "Hit Die" : "Hit Dice";
                notes.Add(
                    $"{characterAfter.Name}: {spentCount} {dieLabel} [{string.Join(", ", dieNotes)}]; " +
                    $"HP {characterBefore.CurrentHp}/{characterBefore.MaxHp} -> {characterAfter.CurrentHp}/{characterAfter.MaxHp}; " +
                    $"Hit Dice {remainingBefore}->{remainingAfter}");
            }

            working = ExplorationRules.AdvanceTime(working, ExplorationRules.ShortRestSeconds);
        }
        else
        {
            working = ExplorationRules.AdvanceTime(working, ExplorationRules.LongRestSeconds);
        }

        var completed = ExplorationRules.CompleteRest(working, this.Content);
        if (!completed.Success)
        {
            return (false, completed.Error ?? "Could not complete rest.", null);
        }

        var finalState = completed.State;
        var progressionRestKind = kind == RestKind.ShortRest ? ProgressionRestKind.ShortRest : ProgressionRestKind.LongRest;
        foreach (var choice in choices)
        {
            if (choice.ChoiceUpdates is not { Count: > 0 } ||
                !finalState.Characters.TryGetValue(choice.CharacterId, out var restSwapCharacter))
            {
                continue;
            }

            var converted = choice.ChoiceUpdates.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyList<string>)(pair.Value ?? Array.Empty<string>()),
                StringComparer.OrdinalIgnoreCase);
            if (!OptionMechanicsRules.ValidateAndApplyRestSwaps(restSwapCharacter, this.Content, progressionRestKind, converted, out var swappedCharacter, out var swapErrors, out var swapSummaries))
            {
                return (false, string.Join(" ", swapErrors), null);
            }

            finalState = finalState with
            {
                Characters = new Dictionary<Guid, Character>(finalState.Characters)
                {
                    [choice.CharacterId] = swappedCharacter,
                },
            };
            foreach (var swapSummary in swapSummaries)
            {
                notes.Add($"{restSwapCharacter.Name}: {swapSummary}");
            }
        }

        if (kind == RestKind.LongRest)
        {
            foreach (var choice in choices)
            {
                if (!finalState.Characters.TryGetValue(choice.CharacterId, out var selectedCharacter))
                {
                    continue;
                }

                if (choice.PreparedSpellIds is not null &&
                    !SameSpellSet(selectedCharacter.Spellcasting.PreparedSpells, choice.PreparedSpellIds))
                {
                    var updatedPreparedCharacter = selectedCharacter with
                    {
                        Spellcasting = selectedCharacter.Spellcasting with { PreparedSpells = choice.PreparedSpellIds },
                    };
                    finalState = finalState with
                    {
                        Characters = new Dictionary<Guid, Character>(finalState.Characters) { [choice.CharacterId] = updatedPreparedCharacter },
                    };
                    finalState = ExplorationRules.ConsumeSpellPreparationWindow(finalState, choice.CharacterId);
                    notes.Add($"{selectedCharacter.Name}: prepared spells updated");
                }

                if (!string.IsNullOrWhiteSpace(choice.SwapOutWeaponMasteryId) &&
                    !string.IsNullOrWhiteSpace(choice.SwapInWeaponMasteryId) &&
                    finalState.Characters.TryGetValue(choice.CharacterId, out var swapTarget))
                {
                    var swapped = ExplorationRules.SwapWeaponMastery(
                        swapTarget,
                        choice.SwapOutWeaponMasteryId,
                        choice.SwapInWeaponMasteryId,
                        this.Content);
                    if (!swapped.Success)
                    {
                        return (false, swapped.Error ?? "Could not swap Weapon Mastery.", null);
                    }

                    var updatedChars = new Dictionary<Guid, Character>(finalState.Characters)
                    {
                        [choice.CharacterId] = swapped.Character,
                    };
                    finalState = finalState with { Characters = updatedChars };
                    notes.Add($"{selectedCharacter.Name}: Weapon Mastery {this.FormatRestWeaponLabel(choice.SwapOutWeaponMasteryId)} -> {this.FormatRestWeaponLabel(choice.SwapInWeaponMasteryId)}");
                }
            }

            foreach (var member in finalState.Party.Active)
            {
                if (finalState.Characters.TryGetValue(member.CharacterId, out var character) &&
                    character.CurrentHp <= 0 &&
                    !character.IsDead)
                {
                    var wake = ExplorationRules.RecoverFromStable(finalState, member.CharacterId);
                    if (wake.Success)
                    {
                        finalState = wake.State;
                        var message = wake.Events?.FirstOrDefault()?.Message;
                        if (!string.IsNullOrWhiteSpace(message))
                        {
                            notes.Add(message);
                        }
                    }
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(finalState.CurrentSceneId) &&
            this.Content.Scenes.TryGetValue(finalState.CurrentSceneId, out var restScene))
        {
            var restTrigger = restScene.Triggers?.FirstOrDefault(trigger =>
                string.Equals(trigger.Event, "interact-rest", StringComparison.OrdinalIgnoreCase) &&
                trigger.Condition is not null &&
                trigger.Condition.StartsWith("location:", StringComparison.OrdinalIgnoreCase));
            if (restTrigger?.Condition is { } restCondition)
            {
                var restTarget = restCondition["location:".Length..];
                var restActor = finalState.Party.Active
                    .Select(member => finalState.Characters.GetValueOrDefault(member.CharacterId))
                    .FirstOrDefault(character => character is not null);
                if (restActor is not null && !string.IsNullOrWhiteSpace(restTarget))
                {
                    var restWorld = this.GetWorldRuntime(finalState.GameId, this.Content);
                    (finalState, _) = restWorld.RecordNpcInteracted(restTarget, finalState, restActor, this.Content, notes);
                }
            }
        }

        var label = kind == RestKind.ShortRest ? "Short Rest (1h)" : "Long Rest (8h)";
        var summary = notes.Count > 0
            ? $"{label} completed: {string.Join("; ", notes)}."
            : $"{label} completed.";
        return (true, summary, finalState);
    }

    private static SpellCastSource? ResolveRequestedSpellSource(CombatCastSpellRequest request)
    {
        if (request.CastSourceKind is { } kindValue && Enum.IsDefined(typeof(SpellCastSourceKind), kindValue))
        {
            var kind = (SpellCastSourceKind)kindValue;
            return new SpellCastSource(kind, request.SlotLevel, request.CastSourceId);
        }

        return request.SlotLevel is { } level
            ? new SpellCastSource(SpellCastSourceKind.SpellSlot, level)
            : null;
    }

    private object HandleUseCharacterOption(UseCharacterOptionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var character))
        {
            return this.ActionResult(false, "No active character available.", this.BuildGameSnapshot(state));
        }

        if (state.ActiveCombat is not null)
        {
            var (updated, message, success) = this.ApplyCombatAndAdvance(
                state,
                new CombatAction(
                    CombatActionKind.UseOption,
                    actorId,
                    TargetId: request.TargetId,
                    TargetIds: request.TargetIds,
                    OptionId: request.OptionId,
                    ItemId: request.ItemId,
                    OptionDamageType: request.DamageType));
            session.SetState(updated);
            return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
        }

        Character updatedCharacter;
        string error;
        string actionMessage;
        var optionId = request.OptionId.Trim().ToLowerInvariant();
        if (optionId == "pact-of-the-blade")
        {
            if (!OptionMechanicsRules.TryConfigurePactWeapon(character, this.Content, request.ItemId, request.DamageType, out updatedCharacter, out error))
            {
                return this.ActionResult(false, error, this.BuildGameSnapshot(state));
            }

            actionMessage = $"{character.Name} bonds {updatedCharacter.OptionState.PactWeaponItemId} as a pact weapon" +
                            (string.IsNullOrWhiteSpace(updatedCharacter.OptionState.PactWeaponDamageType)
                                ? "."
                                : $" ({updatedCharacter.OptionState.PactWeaponDamageType}).");
        }
        else if (optionId == "gaze-of-two-minds")
        {
            if (!OptionMechanicsRules.HasOption(character, this.Content, "gaze-of-two-minds"))
            {
                return this.ActionResult(false, "Gaze of Two Minds is not known.", this.BuildGameSnapshot(state));
            }

            if (request.TargetId is not { } gazeId ||
                gazeId == character.Id ||
                !state.Party.Active.Any(m => m.CharacterId == gazeId && state.Characters.ContainsKey(gazeId)))
            {
                return this.ActionResult(false, "Gaze of Two Minds requires a willing allied character.", this.BuildGameSnapshot(state));
            }

            updatedCharacter = character with
            {
                OptionState = character.OptionState with { GazeTargetId = gazeId },
            };
            actionMessage = $"{character.Name} links senses with an ally through Gaze of Two Minds.";
        }
        else if (optionId == "gift-of-the-protectors")
        {
            var wardIds = request.TargetIds ?? (request.TargetId is { } singleWard ? new[] { singleWard } : new[] { character.Id });
            if (wardIds.Any(id => !state.Party.Active.Any(m => m.CharacterId == id && state.Characters.ContainsKey(id))))
            {
                return this.ActionResult(false, "Gift of the Protectors can only name active-party characters.", this.BuildGameSnapshot(state));
            }

            if (!OptionMechanicsRules.TryNameProtectorWards(character, this.Content, wardIds, out updatedCharacter, out error))
            {
                return this.ActionResult(false, error, this.BuildGameSnapshot(state));
            }

            actionMessage = $"{character.Name} names {wardIds.Length} creature(s) on the Book of Shadows page.";
        }
        else if (optionId == "investment-resistance")
        {
            if (!OptionMechanicsRules.TryActivateFamiliarResistance(character, this.Content, request.DamageType, round: null, out updatedCharacter, out error))
            {
                return this.ActionResult(false, error, this.BuildGameSnapshot(state));
            }

            actionMessage = $"{character.Name}'s familiar gains resistance to {updatedCharacter.OptionState.FamiliarResistanceDamageType}.";
        }
        else
        {
            return this.ActionResult(false, $"Unsupported exploration option activation '{request.OptionId}'.", this.BuildGameSnapshot(state));
        }

        var characters = new Dictionary<Guid, Character>(state.Characters)
        {
            [actorId] = updatedCharacter,
        };
        var updatedState = state with { Characters = characters };
        session.SetState(updatedState);
        return this.ActionResult(true, actionMessage, this.BuildGameSnapshot(updatedState));
    }

    private object HandleUseClassFeature(UseClassFeatureRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var sessionContent = session.EffectiveContent ?? this.Content;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.ContainsKey(actorId))
        {
            return this.ActionResult(false, "No active character available.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, actorId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        Ability? ability = !string.IsNullOrWhiteSpace(request.Ability) &&
                           Enum.TryParse<Ability>(request.Ability, ignoreCase: true, out var parsedAbility)
            ? parsedAbility
            : null;
        var activation = new ClassFeatureActivation(
            request.FeatureId ?? string.Empty,
            TargetId: request.TargetId,
            TargetIds: request.TargetIds,
            OptionId: request.OptionId,
            SpellId: request.SpellId,
            ItemId: request.ItemId,
            DamageType: request.DamageType,
            Ability: ability,
            Amount: request.Amount,
            SlotLevels: request.SlotLevels,
            SkillId: request.SkillId,
            ObjectId: request.ObjectId);

        if (state.ActiveCombat is not null)
        {
            var (updated, message, success) = this.ApplyCombatAndAdvance(
                state,
                new CombatAction(
                    CombatActionKind.UseFeature,
                    actorId,
                    TargetId: request.TargetId,
                    TargetIds: request.TargetIds,
                    ItemId: request.ItemId,
                    OptionDamageType: request.DamageType,
                    FeatureId: request.FeatureId,
                    FeatureOptionId: request.OptionId,
                    FeatureAmount: request.Amount,
                    FeatureSlotLevels: request.SlotLevels));
            session.SetState(updated);
            return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
        }

        var result = ClassFeatureRules.TryActivateExploration(state, sessionContent, actorId, activation);
        if (result.Success)
        {
            session.SetState(result.State);
            session.RequestAutosave();
            this.AppendSessionLog(result.State.GameId, result.Message, request.PlayerId);
        }
        else if (result.State.Rng != state.Rng)
        {
            session.SetState(result.State);
        }

        var snapshot = this.BuildGameSnapshot(result.State);
        return this.ActionResult(result.Success, result.Success ? result.Message : result.Error ?? result.Message, snapshot);
    }

    private object HandleGetPickpocketOptions(GetPickpocketOptionsRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var sessionContent = session.EffectiveContent ?? this.Content;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return new PickpocketOptionsResponse();
        }

        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        var targets = this.ResolvePickpocketTargets(state, sessionContent, world, actor).ToArray();
        return new PickpocketOptionsResponse
        {
            Targets = targets.Select(target => new PickpocketTargetMessage
            {
                TargetId = target.TargetId,
                Name = target.Name,
                Kind = target.Kind,
                X = target.X,
                Y = target.Y,
                Z = target.Z,
                Dc = target.Dc,
                Copper = target.Copper,
                JurisdictionId = target.JurisdictionId,
                Items = target.Items.Select(item => new PickpocketItemMessage
                {
                    ItemId = item.ItemId,
                    Name = item.Name,
                    Quantity = item.Quantity,
                }).ToArray(),
            }).ToArray(),
        };
    }

    private object HandleExplorationPickpocket(ExplorationPickpocketRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var sessionContent = session.EffectiveContent ?? this.Content;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return this.PickpocketResponse(state, false, false, "No active character available.", targetId: request.TargetId);
        }

        if (TryGetIncapacitatedError(state, actorId, out var downedError))
        {
            return this.PickpocketResponse(state, false, false, downedError, targetId: request.TargetId);
        }

        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        var targets = this.ResolvePickpocketTargets(state, sessionContent, world, actor).ToArray();
        var target = targets.FirstOrDefault(candidate => string.Equals(candidate.TargetId, request.TargetId, StringComparison.OrdinalIgnoreCase));
        if (target is null)
        {
            return this.PickpocketResponse(state, false, false, "No nearby pickpocket target with that id was found.", targetId: request.TargetId);
        }

        var result = PickpocketRules.TryPickpocket(
            state,
            sessionContent,
            actorId,
            target,
            request.ItemId,
            request.Quantity,
            request.CurrencyCopper);
        if (result.Check is null)
        {
            return this.PickpocketResponse(state, false, false, result.Error ?? result.Message, targetId: target.TargetId);
        }

        var updatedState = result.State;
        var message = result.Message;
        if (result.Success)
        {
            if (string.Equals(target.Kind, "merchant", StringComparison.OrdinalIgnoreCase))
            {
                MerchantDefinition? merchantDefinition = world.FindGeneratedMerchant(target.TargetId)?.Definition;
                if (merchantDefinition is null)
                {
                    sessionContent.Merchants.TryGetValue(target.TargetId, out merchantDefinition);
                }

                if (merchantDefinition is not null)
                {
                    var merchantState = world.GetOrCreateMerchantState(merchantDefinition);
                    if (result.TransferredItemId is { } itemId && result.TransferredQuantity > 0)
                    {
                        var remaining = Math.Max(0, merchantState.Stock.GetValueOrDefault(itemId) - result.TransferredQuantity);
                        merchantState.Stock[itemId] = remaining;
                    }

                    if (result.TransferredCurrencyCopper > 0)
                    {
                        merchantState.Copper = Math.Max(0, merchantState.Copper - result.TransferredCurrencyCopper);
                    }
                }
            }
            else
            {
                var flags = new Dictionary<string, bool>(updatedState.WorldState?.Flags ?? new Dictionary<string, bool>(), StringComparer.OrdinalIgnoreCase)
                {
                    [$"pickpocketed:{target.TargetId}"] = true,
                };
                updatedState = updatedState with
                {
                    WorldState = (updatedState.WorldState ?? new WorldState()) with { Flags = flags },
                };
            }

            this.AppendSessionLog(updatedState.GameId, message, request.PlayerId);
        }
        else if (result.Detected)
        {
            var crime = sessionContent.Crimes.Values.FirstOrDefault(c => c.Category == CrimeCategory.Pickpocket)
                ?? sessionContent.Crimes.Values.FirstOrDefault(c => c.Category == CrimeCategory.Theft);
            var jurisdictionId = target.JurisdictionId
                ?? world.ActiveJurisdictions.Keys.FirstOrDefault()
                ?? sessionContent.Jurisdictions.Keys.FirstOrDefault();
            if (crime is not null && !string.IsNullOrWhiteSpace(jurisdictionId))
            {
                var (heat, bounty) = world.Jurisdictions.GetValueOrDefault(jurisdictionId, (0, 0));
                var newHeat = heat + Math.Max(0, crime.BaseHeat);
                var newBounty = bounty + Math.Max(0, crime.BaseBountyCopper);
                world.Jurisdictions[jurisdictionId] = (newHeat, newBounty);
                message = $"{message} Crime reported: {crime.Name} (+{crime.BaseHeat} heat, +{crime.BaseBountyCopper} cp bounty).";
            }

            world.NpcAttitudes[target.TargetId] = NpcAttitude.Hostile;
            this.AppendSessionLog(updatedState.GameId, message, request.PlayerId);
        }

        session.SetState(updatedState);
        session.RequestAutosave();
        return this.PickpocketResponse(updatedState, result.Success, result.Detected, message, target.TargetId, result);
    }

    private PickpocketActionResponse PickpocketResponse(
        GameState state,
        bool success,
        bool detected,
        string message,
        string targetId,
        PickpocketResult? result = null)
        => new()
        {
            Success = success,
            Detected = detected,
            Message = message,
            TargetId = targetId ?? string.Empty,
            CheckTotal = result?.Check?.Total,
            Dc = result?.Check?.Dc,
            TransferredItemId = result?.TransferredItemId,
            TransferredQuantity = result?.TransferredQuantity ?? 0,
            TransferredCurrencyCopper = result?.TransferredCurrencyCopper ?? 0,
            Snapshot = this.BuildGameSnapshot(state),
        };

    private IEnumerable<PickpocketTarget> ResolvePickpocketTargets(
        GameState state,
        GameContent content,
        SessionWorldRuntime world,
        Character actor)
    {
        if (state.ActiveCombat is not null ||
            state.Exploration is null ||
            string.IsNullOrWhiteSpace(state.Exploration.SceneId) ||
            !state.Exploration.Positions.TryGetValue(actor.Id, out var actorPosition) ||
            !content.Scenes.TryGetValue(state.Exploration.SceneId, out var scene))
        {
            yield break;
        }

        var sceneId = state.Exploration.SceneId;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var merchant in content.Merchants.Values.Where(m => string.Equals(m.SceneId, sceneId, StringComparison.OrdinalIgnoreCase)))
        {
            if (!merchant.X.HasValue || !merchant.Y.HasValue ||
                !IsAdjacent(actorPosition, merchant.X.Value, merchant.Y.Value, merchant.Z ?? 0) ||
                !seen.Add(merchant.Id))
            {
                continue;
            }

            var merchantState = world.GetOrCreateMerchantState(merchant);
            var items = merchantState.Stock
                .Where(pair => pair.Value > 0 && content.Items.ContainsKey(pair.Key))
                .Select(pair => new PickpocketItem(pair.Key, content.Items[pair.Key].Name, pair.Value))
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (items.Length == 0 && merchantState.Copper <= 0)
            {
                continue;
            }

            yield return new PickpocketTarget(
                merchant.Id,
                merchant.Name,
                "merchant",
                merchant.X.Value,
                merchant.Y.Value,
                merchant.Z ?? 0,
                PickpocketRules.GetTargetDc(2),
                merchantState.Copper,
                items,
                merchant.JurisdictionId);
        }

        foreach (var generated in world.GetGeneratedMerchantsForScene(sceneId))
        {
            if (!IsAdjacent(actorPosition, generated.Position.X, generated.Position.Y, generated.Position.Z) ||
                !seen.Add(generated.MerchantId))
            {
                continue;
            }

            var merchantState = world.GetOrCreateMerchantState(generated.Definition);
            var items = merchantState.Stock
                .Where(pair => pair.Value > 0 && content.Items.ContainsKey(pair.Key))
                .Select(pair => new PickpocketItem(pair.Key, content.Items[pair.Key].Name, pair.Value))
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (items.Length == 0 && merchantState.Copper <= 0)
            {
                continue;
            }

            yield return new PickpocketTarget(
                generated.MerchantId,
                generated.Definition.Name,
                "merchant",
                generated.Position.X,
                generated.Position.Y,
                generated.Position.Z,
                PickpocketRules.GetTargetDc(2),
                merchantState.Copper,
                items,
                generated.Definition.JurisdictionId);
        }

        foreach (var npc in content.WorldStates.Values
            .SelectMany(workspace => workspace.Npcs ?? Array.Empty<WorldNpcDefinition>())
            .Where(npc => string.Equals(npc.SceneId, sceneId, StringComparison.OrdinalIgnoreCase) && npc.X.HasValue && npc.Y.HasValue))
        {
            if (!IsAdjacent(actorPosition, npc.X!.Value, npc.Y!.Value, npc.Z ?? 0) || !seen.Add(npc.Id))
            {
                continue;
            }

            if (state.WorldState?.Flags.TryGetValue($"pickpocketed:{npc.Id}", out var alreadyRobbed) == true && alreadyRobbed)
            {
                continue;
            }

            var copper = 5 + (npc.Id.Aggregate(0, (total, ch) => total + ch) % 20);
            yield return new PickpocketTarget(
                npc.Id,
                npc.Name,
                "npc",
                npc.X.Value,
                npc.Y.Value,
                npc.Z ?? 0,
                PickpocketRules.GetTargetDc(2),
                copper,
                Array.Empty<PickpocketItem>());
        }

        foreach (var npc in world.GetGeneratedNpcsForScene(sceneId))
        {
            var position = NpcScheduleRules.ResolvePosition(npc, scene, state.Clock.ElapsedSeconds);
            if (!IsAdjacent(actorPosition, position.X, position.Y, position.Z) || !seen.Add(npc.NpcId))
            {
                continue;
            }

            if (state.WorldState?.Flags.TryGetValue($"pickpocketed:{npc.NpcId}", out var alreadyRobbed) == true && alreadyRobbed)
            {
                continue;
            }

            var items = npc.StartingItemIds
                .Where(content.Items.ContainsKey)
                .GroupBy(id => id, StringComparer.OrdinalIgnoreCase)
                .Select(group => new PickpocketItem(group.Key, content.Items[group.Key].Name, group.Count()))
                .ToArray();
            if (items.Length == 0 && npc.CurrencyCp <= 0)
            {
                continue;
            }

            var wisdomModifier = (int)Math.Floor((npc.AbilityScores.Wisdom - 10) / 2.0);
            yield return new PickpocketTarget(
                npc.NpcId,
                npc.Name,
                "npc",
                position.X,
                position.Y,
                position.Z,
                PickpocketRules.GetTargetDc(wisdomModifier),
                Math.Max(0, npc.CurrencyCp),
                items);
        }
    }

    private object HandleCombatCastSpell(CombatCastSpellRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is null)
        {
            return this.HandleExplorationCastSpell(session, state, request);
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to cast spells.", this.BuildGameSnapshot(state));
        }

        if (string.IsNullOrWhiteSpace(request.SpellId))
        {
            return this.ActionResult(false, "Spell id is required.", this.BuildGameSnapshot(state));
        }

        var castingActor = state.Characters.GetValueOrDefault(actorId);
        SpellCastSource? source = ResolveRequestedSpellSource(request);
        if (source is null && request.UseFeatureCast && castingActor is not null)
        {
            var featureOptions = SpellRules.GetCastOptions(
                castingActor,
                this.Content,
                request.SpellId,
                new SpellCastEnvironment(InCombat: true, FreeHands: 2, HasSpellFocus: true));
            source = featureOptions.Options.FirstOrDefault(o => o.Source.Kind is SpellCastSourceKind.Innate or SpellCastSourceKind.AtWill or SpellCastSourceKind.FreeCast)?.Source;
            if (source is null)
            {
                return this.ActionResult(false, $"{request.SpellId} has no innate, at-will, or free-cast source available.", this.BuildGameSnapshot(state));
            }
        }

        GridPosition? origin = request.OriginX is not null || request.OriginY is not null || request.OriginZ is not null
            ? new GridPosition(request.OriginX ?? 0, request.OriginY ?? 0, request.OriginZ ?? 0)
            : null;
        var (updated, message, success) = this.ApplyCombatAndAdvance(
            state,
            new CombatAction(
                CombatActionKind.CastSpell,
                actorId,
                TargetId: request.TargetId,
                SpellId: request.SpellId,
                SpellSource: source,
                TargetIds: request.TargetIds,
                Origin: origin,
                MetamagicOptions: request.MetamagicOptions,
                MetamagicDamageType: request.MetamagicDamageType,
                MetamagicTargetId: request.MetamagicTargetId,
                SummonFormId: request.SummonFormId));
        session.SetState(updated);
        return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
    }

    private object HandleCombatReady(CombatReadyRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is null)
        {
            return this.ActionResult(false, "No active combat.", this.BuildGameSnapshot(state));
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty)
        {
            return this.ActionResult(false, "No active character available to ready an action.", this.BuildGameSnapshot(state));
        }

        var trigger = new TriggerSpec(
            (CombatTriggerKind)request.TriggerKind,
            (CombatTriggerSubject)request.TriggerSubject,
            request.TriggerSubjectId,
            request.TriggerRangeFeet,
            request.TriggerConditionId,
            (CombatAttackOutcome)request.TriggerAttackOutcome);
        GridPosition? origin = request.OriginX is not null || request.OriginY is not null || request.OriginZ is not null
            ? new GridPosition(request.OriginX ?? 0, request.OriginY ?? 0, request.OriginZ ?? 0)
            : null;
        GridPosition? destination = request.DestinationX is not null || request.DestinationY is not null || request.DestinationZ is not null
            ? new GridPosition(request.DestinationX ?? 0, request.DestinationY ?? 0, request.DestinationZ ?? 0)
            : null;
        SpellCastSource? spellSource = request.SlotLevel is { } slotLevel
            ? new SpellCastSource(SpellCastSourceKind.SpellSlot, slotLevel)
            : null;
        var payload = new ReadiedPayload(
            (CombatActionKind)request.PayloadKind,
            request.TargetId,
            request.TargetIds,
            origin,
            destination,
            request.SpellId,
            spellSource,
            request.SkillId,
            request.ObjectId);
        var (updated, message, success) = this.ApplyCombatAndAdvance(
            state,
            new CombatAction(
                CombatActionKind.Ready,
                actorId,
                Trigger: trigger,
                ReadiedPayload: payload));
        session.SetState(updated);
        return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
    }

    private object HandleCombatReaction(CombatReactionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var combat = state.ActiveCombat;
        if (combat is null || combat.Phase != CombatPhase.AwaitingReaction || combat.TopPendingReaction is not { } pending || pending.ReactorId is not { } reactorId)
        {
            return this.ActionResult(false, "No pending reaction window.", this.BuildGameSnapshot(state));
        }

        if (request.PendingReactionId != Guid.Empty && request.PendingReactionId != pending.Id)
        {
            return this.ActionResult(false, "Pending reaction window is no longer active.", this.BuildGameSnapshot(state));
        }

        var ownsReactor = state.Party.Active.Any(member => member.CharacterId == reactorId && member.OwnerId == request.PlayerId);
        if (!ownsReactor)
        {
            return this.ActionResult(false, "You do not control the reacting combatant.", this.BuildGameSnapshot(state));
        }

        var (updated, message, success) = this.ApplyCombatAndAdvance(
            state,
            new CombatAction(
                CombatActionKind.ReactionResponse,
                reactorId,
                PendingReactionId: pending.Id,
                AcceptReaction: request.Accept));
        session.SetState(updated);
        return this.ActionResult(success, message, this.BuildGameSnapshot(updated));
    }

    private object HandleExplorationCastSpell(GameSession session, GameState state, CombatCastSpellRequest request)
    {
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return this.ActionResult(false, "No active character available to cast spells.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, actorId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        if (string.IsNullOrWhiteSpace(request.SpellId) || !this.Content.Spells.TryGetValue(request.SpellId, out var spell))
        {
            return this.ActionResult(false, $"Unknown spell '{request.SpellId}'.", this.BuildGameSnapshot(state));
        }

        var effects = spell.Mechanics?.Effects ?? Array.Empty<StructuredSpellEffect>();
        var isOffensiveOnly = effects.Count > 0 &&
            effects.All(e => string.Equals(e.Kind, "damage", StringComparison.OrdinalIgnoreCase));
        if (isOffensiveOnly)
        {
            return this.ActionResult(false, $"There are no hostile targets to cast {spell.Name} on.", this.BuildGameSnapshot(state));
        }

        var metamagicCharacter = actor;
        var modifiers = SpellCastModifiers.None;
        if ((request.MetamagicOptions is { Length: > 0 }) || !string.IsNullOrWhiteSpace(request.MetamagicDamageType))
        {
            if (!OptionMechanicsRules.ResolveMetamagic(
                    actor,
                    this.Content,
                    spell,
                    request.MetamagicOptions,
                    request.MetamagicDamageType,
                    out metamagicCharacter,
                    out modifiers,
                    out var metamagicError))
            {
                return this.ActionResult(false, metamagicError, this.BuildGameSnapshot(state));
            }
        }

        var freeHands = InventoryRules.GetFreeHands(metamagicCharacter.Inventory, this.Content.Items);
        var derivedEffects = CharacterEffectRules.Derive(metamagicCharacter, this.Content);
        var hasFocus = InventoryRules.HasSpellFocusOrComponentPouch(metamagicCharacter.Inventory, this.Content.Items) ||
                       (!string.IsNullOrWhiteSpace(metamagicCharacter.OptionState.PactWeaponItemId) && derivedEffects.PactWeaponSpellcastingFocus);
        var environment = new SpellCastEnvironment(
            InCombat: false,
            FreeHands: freeHands,
            HasSpellFocus: hasFocus,
            Subtle: modifiers.Has("subtle-spell"));
        SpellCastSource? source = ResolveRequestedSpellSource(request);
        if (source is null)
        {
            var options = SpellRules.GetCastOptions(metamagicCharacter, this.Content, spell.Id, environment);
            if (!options.CanCast)
            {
                return this.ActionResult(false, options.Errors.FirstOrDefault() ?? $"Cannot cast {spell.Name}.", this.BuildGameSnapshot(state));
            }

            if (request.UseFeatureCast)
            {
                source = options.Options.FirstOrDefault(o => o.Source.Kind is SpellCastSourceKind.Innate or SpellCastSourceKind.AtWill or SpellCastSourceKind.FreeCast)?.Source;
                if (source is null)
                {
                    return this.ActionResult(false, $"{spell.Name} has no innate, at-will, or free-cast source available.", this.BuildGameSnapshot(state));
                }
            }
            else
            {
                source = options.Options.FirstOrDefault(o => spell.Level == 0 || o.Source.Kind == SpellCastSourceKind.SpellSlot)?.Source ?? options.Options[0].Source;
            }
        }

        string? familiarForm = null;
        if (string.Equals(spell.Id, "find-familiar", StringComparison.OrdinalIgnoreCase))
        {
            if (!OptionMechanicsRules.TryResolveFamiliarForm(metamagicCharacter, this.Content, request.SummonFormId, out var resolvedForm, out var formError))
            {
                return this.ActionResult(false, formError, this.BuildGameSnapshot(state));
            }

            familiarForm = resolvedForm;
        }

        SpellCastResult cast;
        try
        {
            cast = SpellRules.CastSpell(metamagicCharacter, this.Content, spell.Id, source, environment, modifiers);
        }
        catch (InvalidOperationException ex)
        {
            return this.ActionResult(false, ex.Message, this.BuildGameSnapshot(state));
        }

        var castCharacter = familiarForm is null
            ? cast.Character
            : cast.Character with
            {
                OptionState = cast.Character.OptionState with { FamiliarFormId = familiarForm },
            };
        var characters = new Dictionary<Guid, Character>(state.Characters)
        {
            [actorId] = castCharacter,
        };
        var rng = state.Rng;
        var rolled = SpellRules.RollSpellEffects(spell, cast.EffectiveSlotLevel, actor.Level, rng);
        rng = rolled.Rng;

        var totalHealing = rolled.Effects
            .Where(e => string.Equals(e.Kind, "healing", StringComparison.OrdinalIgnoreCase) && e.Roll is not null)
            .Sum(e => e.Roll!.Value.Total);
        var tempHpEffect = rolled.Effects.FirstOrDefault(e =>
            string.Equals(e.Kind, "temp-hp", StringComparison.OrdinalIgnoreCase) && e.Dice is not null);
        var totalTempHp = 0;
        if (tempHpEffect is not null && tempHpEffect.Dice is { } tempDice)
        {
            var maximize = derivedEffects.MaximizeTempHpSpells.Contains(spell.Id);
            totalTempHp = maximize
                ? (tempDice.Count * tempDice.Sides) + tempDice.Modifier
                : tempHpEffect.Roll?.Total ?? 0;
        }

        string message;
        if (totalHealing > 0)
        {
            var castAbility = SpellRules.GetSpellcastingAbility(cast.Character, this.Content);
            var abilityMod = castAbility is { } ab ? Math.Max(0, cast.Character.AbilityScores.Modifier(ab)) : 0;
            var healingAmount = Math.Max(1, totalHealing + abilityMod);
            var targetId = request.TargetId is { } requestedTarget && characters.ContainsKey(requestedTarget)
                ? requestedTarget
                : actorId;
            var target = characters[targetId];
            if (target.IsDead)
            {
                return this.ActionResult(false, $"{target.Name} is dead and cannot be healed by {spell.Name}.", this.BuildGameSnapshot(state));
            }

            var newHp = Math.Min(target.MaxHp, target.CurrentHp + healingAmount);
            var restored = newHp - target.CurrentHp;
            var activeEffects = target.ActiveEffects;
            if (newHp > 0 && activeEffects.Any(e => string.Equals(e.ConditionId, "unconscious", StringComparison.OrdinalIgnoreCase)))
            {
                activeEffects = activeEffects
                    .Where(e => !string.Equals(e.ConditionId, "unconscious", StringComparison.OrdinalIgnoreCase))
                    .ToArray();
            }

            characters[targetId] = target with { CurrentHp = newHp, ActiveEffects = activeEffects };
            message = targetId == actorId
                ? $"{actor.Name} casts {spell.Name}, restoring {restored} HP ({newHp}/{target.MaxHp})."
                : $"{actor.Name} casts {spell.Name} on {target.Name}, restoring {restored} HP ({newHp}/{target.MaxHp}).";
        }
        else if (totalTempHp > 0)
        {
            var updatedActor = characters[actorId];
            var newTempHp = Math.Max(updatedActor.TemporaryHp, totalTempHp);
            characters[actorId] = updatedActor with { TemporaryHp = newTempHp };
            message = $"{actor.Name} casts {spell.Name}, gaining {newTempHp - updatedActor.TemporaryHp} Temporary HP ({newTempHp}).";
        }
        else
        {
            message = cast.StartedConcentration
                ? $"{actor.Name} casts {spell.Name} (Concentrating)."
                : $"{actor.Name} casts {spell.Name}.";
        }

        var updated = state with { Characters = characters, Rng = rng };
        session.SetState(updated);
        return this.ActionResult(true, message, this.BuildGameSnapshot(updated));
    }

    private object HandleUseItem(UseItemRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return this.ActionResult(false, "No active character available to use items.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, actorId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        if (string.IsNullOrWhiteSpace(request.ItemId) ||
            !this.Content.Items.TryGetValue(request.ItemId, out var item))
        {
            return this.ActionResult(false, $"Unknown item '{request.ItemId}'.", this.BuildGameSnapshot(state));
        }

        var ownedEntry = actor.Inventory.Items.FirstOrDefault(i =>
            string.Equals(i.ItemId, item.Id, StringComparison.OrdinalIgnoreCase) && i.Quantity > 0);
        if (ownedEntry is null)
        {
            return this.ActionResult(false, $"{actor.Name} does not have '{item.Name}'.", this.BuildGameSnapshot(state));
        }

        var (isUsable, targetsEnemy) = ClassifyUsableItem(item, ownedEntry.Charges);
        if (!isUsable)
        {
            return this.ActionResult(false, $"'{item.Name}' cannot be used directly right now.", this.BuildGameSnapshot(state));
        }

        var effects = item.Mechanics?.Effects ?? Array.Empty<string>();
        var healingTag = effects.FirstOrDefault(e => e.StartsWith("healing:", StringComparison.OrdinalIgnoreCase));
        var usesBonusAction = effects.Any(e => string.Equals(e, "consume:bonus-action", StringComparison.OrdinalIgnoreCase)) ||
                              item.Type == ItemType.Potion;
        var inCombat = state.ActiveCombat is not null;
        if (inCombat)
        {
            var combat = state.ActiveCombat!;
            if (combat.CurrentActorId != actorId)
            {
                return this.ActionResult(false, "It is not your turn.", this.BuildGameSnapshot(state));
            }

            if (!combat.Allowances.TryGetValue(actorId, out var allowances))
            {
                return this.ActionResult(false, "No action allowances available.", this.BuildGameSnapshot(state));
            }

            if (usesBonusAction && allowances.BonusActions < 1)
            {
                return this.ActionResult(false, "No Bonus Action remaining.", this.BuildGameSnapshot(state));
            }

            if (!usesBonusAction && allowances.Actions < 1)
            {
                return this.ActionResult(false, "No Action remaining.", this.BuildGameSnapshot(state));
            }
        }

        if (healingTag is null)
        {
            return this.HandleNonHealingUseItem(session, state, actorId, actor, item, ownedEntry, targetsEnemy, usesBonusAction, request.TargetId);
        }

        var targetId = request.TargetId ?? actorId;
        if (!state.Characters.TryGetValue(targetId, out var target))
        {
            return this.ActionResult(false, "Invalid item target.", this.BuildGameSnapshot(state));
        }

        if (target.IsDead)
        {
            return this.ActionResult(false, $"{target.Name} is dead and cannot be healed by '{item.Name}'.", this.BuildGameSnapshot(state));
        }

        var diceRaw = healingTag["healing:".Length..].Trim();
        var expr = DiceExpression.Parse(diceRaw);
        var (roll, nextRng) = state.Rng.Roll(expr);
        var healAmount = Math.Max(1, roll.Total);

        var entryId = ownedEntry.InstanceId ?? item.Id;
        var updatedInventory = InventoryRules.RemoveItem(actor.Inventory, this.Content.Items, entryId, 1);
        var updatedActor = actor with { Inventory = updatedInventory };
        var targetBase = targetId == actorId ? updatedActor : target;
        var newHp = Math.Min(targetBase.MaxHp, targetBase.CurrentHp + healAmount);
        var actualHealed = newHp - targetBase.CurrentHp;
        var clearedEffects = newHp > 0
            ? targetBase.ActiveEffects
                .Where(e => !string.Equals(e.ConditionId, "unconscious", StringComparison.OrdinalIgnoreCase))
                .ToArray()
            : targetBase.ActiveEffects;
        var updatedTarget = targetBase with
        {
            CurrentHp = newHp,
            ActiveEffects = clearedEffects,
        };

        var updatedCharacters = new Dictionary<Guid, Character>(state.Characters)
        {
            [actorId] = targetId == actorId ? updatedTarget : updatedActor,
            [targetId] = updatedTarget,
        };

        CombatState? updatedCombat = state.ActiveCombat;
        if (updatedCombat is not null)
        {
            var allowances = updatedCombat.Allowances[actorId];
            var nextAllowances = new Dictionary<Guid, CombatantAllowances>(updatedCombat.Allowances)
            {
                [actorId] = usesBonusAction
                    ? allowances with { BonusActions = allowances.BonusActions - 1 }
                    : allowances with { Actions = allowances.Actions - 1 },
            };
            var nextCombatants = new Dictionary<Guid, CombatantState>(updatedCombat.Combatants);
            if (nextCombatants.TryGetValue(actorId, out var actorCombatant))
            {
                nextCombatants[actorId] = actorCombatant with { Character = updatedCharacters[actorId] };
            }

            if (nextCombatants.TryGetValue(targetId, out var targetCombatant))
            {
                nextCombatants[targetId] = targetCombatant with
                {
                    Hp = newHp,
                    IsStable = false,
                    DeathSaveSuccesses = 0,
                    DeathSaveFailures = 0,
                    ActiveEffects = clearedEffects,
                    Character = updatedTarget,
                };
            }

            updatedCombat = updatedCombat with
            {
                Allowances = nextAllowances,
                Combatants = nextCombatants,
            };
        }

        var updatedState = state with
        {
            Characters = updatedCharacters,
            ActiveCombat = updatedCombat,
            Rng = nextRng,
        };
        session.SetState(updatedState);
        var msg = targetId == actorId
            ? $"{actor.Name} used {item.Name} and regained {actualHealed} HP ({newHp}/{updatedTarget.MaxHp} HP)."
            : $"{actor.Name} used {item.Name} on {updatedTarget.Name}, restoring {actualHealed} HP ({newHp}/{updatedTarget.MaxHp} HP).";
        return this.ActionResult(true, msg, this.BuildGameSnapshot(updatedState));
    }

    private object HandleNonHealingUseItem(
        GameSession session,
        GameState state,
        Guid actorId,
        Character actor,
        ItemDefinition item,
        ItemEntry ownedEntry,
        bool targetsEnemy,
        bool usesBonusAction,
        Guid? requestedTargetId)
    {
        var id = item.Id.ToLowerInvariant();
        var entryId = ownedEntry.InstanceId ?? item.Id;
        var nextRng = state.Rng;
        var updatedCombat = state.ActiveCombat;
        var updatedCharacters = new Dictionary<Guid, Character>(state.Characters);
        var updatedInventory = actor.Inventory;
        string msg;

        if (id == "healers-kit")
        {
            var allyId = requestedTargetId ?? actorId;
            if (!updatedCharacters.TryGetValue(allyId, out var ally))
            {
                return this.ActionResult(false, "Invalid target for Healer's Kit.", this.BuildGameSnapshot(state));
            }

            if (ally.IsDead)
            {
                return this.ActionResult(false, $"{ally.Name} is dead and cannot be stabilized.", this.BuildGameSnapshot(state));
            }

            if (ally.CurrentHp > 0)
            {
                return this.ActionResult(false, $"{ally.Name} is not at 0 HP and does not need stabilization.", this.BuildGameSnapshot(state));
            }

            if (updatedCombat is not null && updatedCombat.Combatants.TryGetValue(allyId, out var allyCombatant))
            {
                var nextCombatants = new Dictionary<Guid, CombatantState>(updatedCombat.Combatants)
                {
                    [allyId] = allyCombatant with { IsStable = true },
                };
                updatedCombat = updatedCombat with { Combatants = nextCombatants };
            }

            if (ownedEntry.Charges > 1)
            {
                updatedInventory = InventoryRules.UseCharge(updatedInventory, this.Content.Items, entryId, 1).Inventory;
            }
            else
            {
                updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
            }

            msg = $"{actor.Name} uses {item.Name} to stabilize {ally.Name}.";
        }
        else if (id == "waterskin")
        {
            updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
            var remaining = InventoryRules.CountItem(updatedInventory, this.Content.Items, item.Id);
            var refreshedEffects = actor.ActiveEffects
                .Where(effect => !string.Equals(effect.Id, "hydrated", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var hydrated = new ActiveEffect
            {
                Id = "hydrated",
                SourceId = item.Id,
                ConditionId = "hydrated",
                Duration = new EffectDuration(Engine.Core.Domain.DurationType.Hours, 8, DurationBoundary.ExplorationClock),
                Stacking = EffectStacking.NoStack,
            };
            var previousExhaustion = actor.Exhaustion;
            var updatedExhaustion = Math.Max(0, actor.Exhaustion - 1);
            var updatedActor = actor with
            {
                Inventory = updatedInventory,
                Exhaustion = updatedExhaustion,
                ActiveEffects = ActiveEffectRules.Apply(refreshedEffects, hydrated),
            };
            updatedCharacters[actorId] = updatedActor;
            var exhaustionNote = updatedExhaustion < previousExhaustion
                ? $"Exhaustion reduced from {previousExhaustion} to {updatedExhaustion}."
                : "You were not Exhausted.";
            msg = $"{actor.Name} drinks from {item.Name} (Hydrated for 8 hours; {exhaustionNote} {remaining} {item.Name} remaining).";
        }
        else if (id == "rations")
        {
            updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
            var remaining = InventoryRules.CountItem(updatedInventory, this.Content.Items, item.Id);
            var refreshedEffects = actor.ActiveEffects
                .Where(effect => !string.Equals(effect.Id, "nourished", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var nourished = new ActiveEffect
            {
                Id = "nourished",
                SourceId = item.Id,
                ConditionId = "nourished",
                Duration = new EffectDuration(Engine.Core.Domain.DurationType.Hours, 16, DurationBoundary.ExplorationClock),
                Stacking = EffectStacking.NoStack,
            };
            var previousTempHp = actor.TemporaryHp;
            var updatedTempHp = Math.Max(actor.TemporaryHp, 2);
            var updatedActor = actor with
            {
                Inventory = updatedInventory,
                TemporaryHp = updatedTempHp,
                ActiveEffects = ActiveEffectRules.Apply(refreshedEffects, nourished),
            };
            updatedCharacters[actorId] = updatedActor;
            var tempHpNote = updatedTempHp > previousTempHp
                ? $"Temporary HP increased from {previousTempHp} to {updatedTempHp}."
                : $"Temporary HP remains {updatedTempHp}.";
            msg = $"{actor.Name} eats {item.Name} (Well Fed for 16 hours; {tempHpNote} {remaining} {item.Name} remaining).";
        }
        else if (item.Type == ItemType.Food || id is "ale-mug" or "bread-loaf")
        {
            updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
            var remaining = InventoryRules.CountItem(updatedInventory, this.Content.Items, item.Id);
            msg = $"{actor.Name} consumes {item.Name} ({remaining} {item.Name} remaining).";
        }
        else if (id is "acid" or "alchemists-fire" or "holy-water" or "oil")
        {
            if (updatedCombat is null)
            {
                return this.ActionResult(false, $"There are no hostile targets to use {item.Name} on.", this.BuildGameSnapshot(state));
            }

            if (requestedTargetId is not { } enemyId ||
                !updatedCombat.Combatants.TryGetValue(enemyId, out var enemy) ||
                enemy.IsDead ||
                enemy.Hp <= 0)
            {
                return this.ActionResult(false, $"Select a living enemy target for {item.Name}.", this.BuildGameSnapshot(state));
            }

            var dc = 8 + ProficiencyBonus.ForLevel(actor.Level) + actor.AbilityScores.Modifier(Ability.Dexterity);
            var (saveDie, rngAfterSave) = nextRng.NextDie(20);
            nextRng = rngAfterSave;
            var saveMod = enemy.SavingThrowBonuses.GetValueOrDefault(Ability.Dexterity);
            var saveTotal = saveDie + saveMod;
            updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);

            if (saveTotal >= dc)
            {
                msg = $"{actor.Name} throws {item.Name} at {enemy.Name} (DC {dc} Dex save): {enemy.Name} succeeds ({saveTotal}) and avoids it.";
            }
            else
            {
                var (diceStr, dmgType) = id switch
                {
                    "acid" => ("2d6", "Acid"),
                    "alchemists-fire" => ("1d4", "Fire"),
                    "holy-water" => ("2d6", "Radiant"),
                    _ => ("1d4+2", "Fire"),
                };
                var (dmgRoll, rngAfterDmg) = nextRng.Roll(DiceExpression.Parse(diceStr));
                nextRng = rngAfterDmg;
                var damage = Math.Max(1, dmgRoll.Total);
                var newEnemyHp = Math.Max(0, enemy.Hp - damage);
                var killed = newEnemyHp <= 0;
                var nextCombatants = new Dictionary<Guid, CombatantState>(updatedCombat.Combatants)
                {
                    [enemyId] = enemy with { Hp = newEnemyHp, IsDead = killed },
                };
                updatedCombat = updatedCombat with { Combatants = nextCombatants };
                if (updatedCombat.Combatants.Values.Where(c => !c.IsPlayerCharacter).All(c => c.IsDead || c.Hp <= 0))
                {
                    updatedCombat = null;
                }

                msg = $"{actor.Name} throws {item.Name} at {enemy.Name} (DC {dc} Dex save): {enemy.Name} fails ({saveTotal}) and takes {damage} {dmgType} damage" +
                      (killed ? " and falls!" : ".");
            }
        }
        else if (id == "antitoxin")
        {
            var allyId = requestedTargetId ?? actorId;
            if (!updatedCharacters.TryGetValue(allyId, out var ally))
            {
                return this.ActionResult(false, "Invalid target for Antitoxin.", this.BuildGameSnapshot(state));
            }

            var cleaned = ally.ActiveEffects
                .Where(e => !string.Equals(e.ConditionId, "poisoned", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            updatedCharacters[allyId] = ally with { ActiveEffects = cleaned };
            updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
            msg = allyId == actorId
                ? $"{actor.Name} drinks {item.Name} (clears Poisoned and grants Advantage on Poison saves for 1 hour)."
                : $"{actor.Name} administers {item.Name} to {ally.Name} (clears Poisoned and grants Advantage on Poison saves for 1 hour).";
        }
        else if (id is "caltrops" or "ball-bearings")
        {
            updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
            msg = $"{actor.Name} scatters {item.Name} across the area, creating a hazard.";
        }
        else if (id is "torch" or "candle" or "lantern-hooded" or "lantern-bullseye")
        {
            if (id is "torch" or "candle")
            {
                updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
            }

            msg = $"{actor.Name} lights a {item.Name}, illuminating the area.";
        }
        else
        {
            if (targetsEnemy && updatedCombat is null)
            {
                return this.ActionResult(false, $"There are no hostile targets to use {item.Name} on.", this.BuildGameSnapshot(state));
            }

            var preservedCharge = false;
            if (ownedEntry.Charges > 0)
            {
                var chargeRoll = 0;
                if (ClassFeatureRules.HasFeature(actor, this.Content, "use-magic-device"))
                {
                    var (roll, afterRoll) = nextRng.NextDie(6);
                    nextRng = afterRoll;
                    chargeRoll = roll;
                    preservedCharge = ClassFeatureRules.PreservesMagicItemCharge(actor, this.Content, roll);
                }

                if (!preservedCharge)
                {
                    updatedInventory = InventoryRules.UseCharge(updatedInventory, this.Content.Items, entryId, 1).Inventory;
                }

                msg = preservedCharge
                    ? $"{actor.Name} uses {item.Name} (Use Magic Device roll {chargeRoll}: no charge expended)."
                    : $"{actor.Name} uses {item.Name}.";
            }
            else if (item.Type is ItemType.Potion or ItemType.Scroll)
            {
                updatedInventory = InventoryRules.RemoveItem(updatedInventory, this.Content.Items, entryId, 1);
                msg = $"{actor.Name} uses {item.Name}.";
            }
            else
            {
                msg = $"{actor.Name} uses {item.Name}.";
            }
        }

        updatedCharacters[actorId] = updatedCharacters[actorId] with { Inventory = updatedInventory };
        if (updatedCombat is not null)
        {
            var allowances = updatedCombat.Allowances[actorId];
            var nextAllowances = new Dictionary<Guid, CombatantAllowances>(updatedCombat.Allowances)
            {
                [actorId] = usesBonusAction
                    ? allowances with { BonusActions = allowances.BonusActions - 1 }
                    : allowances with { Actions = allowances.Actions - 1 },
            };
            var nextCombatants = new Dictionary<Guid, CombatantState>(updatedCombat.Combatants);
            if (nextCombatants.TryGetValue(actorId, out var actorCombatant))
            {
                var updatedActorCharacter = updatedCharacters[actorId];
                nextCombatants[actorId] = actorCombatant with
                {
                    Character = updatedActorCharacter,
                    ActiveEffects = updatedActorCharacter.ActiveEffects,
                    TempHp = updatedActorCharacter.TemporaryHp,
                    Exhaustion = updatedActorCharacter.Exhaustion,
                };
            }

            updatedCombat = updatedCombat with
            {
                Allowances = nextAllowances,
                Combatants = nextCombatants,
            };
        }

        var updatedState = state with
        {
            Characters = updatedCharacters,
            ActiveCombat = updatedCombat,
            Rng = nextRng,
        };
        session.SetState(updatedState);
        return this.ActionResult(true, msg, this.BuildGameSnapshot(updatedState));
    }

    private GameLootDropMessage[] BuildGroundLootSnapshot(GameState state)
    {
        if (string.IsNullOrWhiteSpace(state.CurrentSceneId))
        {
            return Array.Empty<GameLootDropMessage>();
        }

        return state.GroundLootItems
            .Where(loot => string.Equals(loot.SceneId, state.CurrentSceneId, StringComparison.OrdinalIgnoreCase))
            .Select(loot => new GameLootDropMessage
            {
                LootId = loot.LootId,
                Label = loot.Label,
                ItemId = loot.Item?.ItemId,
                Quantity = loot.Item?.Quantity ?? 0,
                CurrencyCopper = loot.CurrencyCopper,
                X = loot.X,
                Y = loot.Y,
                Z = loot.Z,
            })
            .ToArray();
    }

    private GameState AwardPostCombatXpAndLoot(GameState state, CombatState initialCombat, CombatState finalCombat, List<string> messages)
    {
        var defeatedEnemies = finalCombat.Combatants.Values
            .Where(c => !c.IsPlayerCharacter && (c.IsDead || c.Hp <= 0))
            .ToArray();
        if (defeatedEnemies.Length == 0)
        {
            _ = initialCombat;
            return state;
        }

        var totalXp = 0;
        var rng = state.Rng;
        var newDrops = new List<GroundLoot>();
        var sceneId = state.CurrentSceneId ?? state.Exploration?.SceneId ?? string.Empty;
        foreach (var enemy in defeatedEnemies)
        {
            var cr = enemy.MonsterId is not null && this.Content.Monsters.TryGetValue(enemy.MonsterId, out var def)
                ? def.ChallengeRating
                : "1/4";
            var enemyXp = ProgressionRules.GetExperienceForChallengeRating(cr);
            totalXp += enemyXp;

            var (coinRoll, afterCoin) = rng.NextDie(6);
            rng = afterCoin;
            var copper = Math.Max(10, (enemyXp / 5) + (coinRoll * 10));
            var (itemRoll, afterItem) = rng.NextDie(10);
            rng = afterItem;
            string? dropItemId = null;
            var dropQty = 0;
            if (itemRoll >= 6 && this.Content.Items.ContainsKey("potion-of-healing"))
            {
                dropItemId = "potion-of-healing";
                dropQty = 1;
            }
            else if (itemRoll <= 2 && this.Content.Items.ContainsKey("torch"))
            {
                dropItemId = "torch";
                dropQty = 1;
            }

            var itemName = dropItemId is not null && this.Content.Items.TryGetValue(dropItemId, out var itemDef)
                ? itemDef.Name
                : null;
            var coinLabel = FormatCopperLabel(copper);
            var label = itemName is not null
                ? $"{enemy.Name}'s Spoils: {itemName} + {coinLabel}"
                : $"{enemy.Name}'s Spoils: {coinLabel}";
            newDrops.Add(new GroundLoot(
                Guid.NewGuid(),
                sceneId,
                label,
                dropItemId is not null && dropQty > 0 ? new ItemEntry(dropItemId, dropQty) : null,
                copper,
                enemy.Position.X,
                enemy.Position.Y,
                enemy.Position.Z));
        }

        var groundLoot = state.GroundLootItems.ToList();
        if (newDrops.Count > 0)
        {
            groundLoot.AddRange(newDrops);
            messages.Add($"Loot dropped ({newDrops.Count} pile{(newDrops.Count == 1 ? string.Empty : "s")}) - press [G] to collect.");
        }

        var livingRecipients = state.Party.Active
            .Where(m => state.Characters.TryGetValue(m.CharacterId, out var c) && !c.IsDead)
            .Select(m => m.CharacterId)
            .ToArray();
        var updatedCharacters = new Dictionary<Guid, Character>(state.Characters);
        if (totalXp > 0 && livingRecipients.Length > 0)
        {
            var share = ProgressionRules.SplitExperience(totalXp, livingRecipients.Length);
            if (share > 0)
            {
                messages.Add($"Victory! Party gains {totalXp} XP ({share} XP each).");
                foreach (var recipientId in livingRecipients)
                {
                    var ch = updatedCharacters[recipientId];
                    var awarded = ProgressionRules.AwardExperience(ch.Progression, share);
                    updatedCharacters[recipientId] = ch with { Progression = awarded.Progression };
                    if (awarded.PendingLevelUps > 0)
                    {
                        messages.Add($"{ch.Name} has enough XP to level up! Press [L] to level up.");
                    }
                }
            }
        }

        return state with
        {
            Characters = updatedCharacters,
            Rng = rng,
            GroundLoot = newDrops.Count > 0 ? groundLoot.ToArray() : state.GroundLoot,
        };
    }

    private static string FormatCopperLabel(int copper)
    {
        var gp = copper / 100;
        var sp = (copper % 100) / 10;
        var cp = copper % 10;
        var parts = new List<string>();
        if (gp > 0)
        {
            parts.Add($"{gp} gp");
        }

        if (sp > 0)
        {
            parts.Add($"{sp} sp");
        }

        if (cp > 0 || parts.Count == 0)
        {
            parts.Add($"{cp} cp");
        }

        return string.Join(" ", parts);
    }

    private object HandlePickupLoot(PickupLootRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return this.ActionResult(false, "No active character available to pick up loot.", this.BuildGameSnapshot(state));
        }

        if (TryGetIncapacitatedError(state, actorId, out var downedError))
        {
            return this.ActionResult(false, downedError, this.BuildGameSnapshot(state));
        }

        var groundLoot = state.GroundLootItems.ToList();
        var lootIndex = groundLoot.FindIndex(loot =>
            loot.LootId == request.LootId &&
            string.Equals(loot.SceneId, state.CurrentSceneId ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        if (lootIndex < 0)
        {
            return this.ActionResult(false, "That loot is not in this area or has already been claimed.", this.BuildGameSnapshot(state));
        }

        var drop = groundLoot[lootIndex];
        groundLoot.RemoveAt(lootIndex);
        var inventory = actor.Inventory;
        if (drop.CurrencyCopper > 0)
        {
            inventory = InventoryRules.AddCurrency(inventory, Currency.FromCopper(drop.CurrencyCopper));
        }

        if (drop.Item is not null && drop.Item.Quantity > 0 && this.Content.Items.ContainsKey(drop.Item.ItemId))
        {
            inventory = InventoryRules.PickUpItem(inventory, this.Content.Items, drop.Item).Inventory;
        }

        var updatedActor = actor with { Inventory = inventory };
        var updatedCharacters = new Dictionary<Guid, Character>(state.Characters)
        {
            [actorId] = updatedActor,
        };
        var updatedState = state with
        {
            Characters = updatedCharacters,
            GroundLoot = groundLoot.ToArray(),
        };
        var sessionContent = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(updatedState.GameId, sessionContent);
        var radiantFeedback = new List<string>();
        (updatedState, updatedActor) = world.SyncRadiantInventory(updatedState, updatedActor, sessionContent, radiantFeedback);
        if (!Equals(updatedActor, actor))
        {
            var chars = new Dictionary<Guid, Character>(updatedState.Characters) { [updatedActor.Id] = updatedActor };
            updatedState = updatedState with { Characters = chars };
        }

        session.SetState(updatedState);
        foreach (var line in radiantFeedback)
        {
            this.AppendSessionLog(updatedState.GameId, line);
        }

        var pickupMessage = radiantFeedback.Count > 0
            ? $"{actor.Name} collected {drop.Label}. {string.Join(' ', radiantFeedback)}"
            : $"{actor.Name} collected {drop.Label}.";
        return this.ActionResult(true, pickupMessage, this.BuildGameSnapshot(updatedState));
    }

    private object HandleGetLevelUpOptions(GetLevelUpOptionsRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return Error("level_up_unavailable", "No active character available to level up.");
        }

        var milestoneAllowed = session.MilestoneLeveling && session.HostPlayerId == request.PlayerId && actor.Level < 20;
        var progressionSettings = milestoneAllowed ? new ProgressionSettings(MilestoneLeveling: true) : null;
        var pending = ProgressionRules.GetPendingLevelUps(actor.Progression, progressionSettings);
        if (pending <= 0)
        {
            var nextXp = actor.Level < 20 ? ProgressionRules.GetXpThreshold(actor.Level + 1) : actor.Progression.ExperiencePoints;
            return Error("level_up_unavailable", $"{actor.Name} needs {Math.Max(0, nextXp - actor.Progression.ExperiencePoints)} more XP to reach level {actor.Level + 1}.");
        }

        var content = session.EffectiveContent ?? this.Content;
        try
        {
            var options = ProgressionRules.GetLevelUpOptions(actor, content, progressionSettings, inCombat: state.ActiveCombat is not null);
            return new LevelUpOptionsResponse
            {
                CharacterId = options.CharacterId,
                CharacterName = options.CharacterName,
                ClassId = options.ClassId,
                ClassName = options.ClassName,
                CurrentLevel = options.CurrentLevel,
                NextLevel = options.NextLevel,
                PendingLevelUps = options.PendingLevelUps,
                HitDie = options.HitDie,
                ConstitutionModifier = options.ConstitutionModifier,
                FixedAverageHpGain = options.FixedAverageHpGain,
                MinRolledHpGain = options.MinRolledHpGain,
                MaxRolledHpGain = options.MaxRolledHpGain,
                AbilityOptions = options.AbilityOptions
                    .Select(option => new LevelUpAbilityOptionMessage
                    {
                        Ability = option.Ability.ToString(),
                        CurrentScore = option.CurrentScore,
                        Cap = option.Cap,
                    })
                    .ToArray(),
                PendingGroups = MapChoiceGroups(options.PendingGroups),
                SkippedChoiceNotes = options.SkippedChoiceNotes.ToArray(),
            };
        }
        catch (InvalidOperationException ex)
        {
            return Error("level_up_unavailable", ex.Message);
        }
    }

    private object HandlePreviewLevelUp(PreviewLevelUpRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return Error("level_up_unavailable", "No active character available to level up.");
        }

        var content = session.EffectiveContent ?? this.Content;
        if (!TryBuildLevelUpChoices(request.Selection, actor.ClassId, out var choices, out var conversionError))
        {
            return Error("invalid_level_up_selection", conversionError);
        }

        var milestoneAllowed = session.MilestoneLeveling && session.HostPlayerId == request.PlayerId && actor.Level < 20;
        var progressionSettings = milestoneAllowed ? new ProgressionSettings(MilestoneLeveling: true) : null;
        var evaluation = ProgressionRules.EvaluateLevelUp(actor, content, choices, progressionSettings, inCombat: state.ActiveCombat is not null);
        if (evaluation.Preview is null)
        {
            return Error("level_up_unavailable", evaluation.Errors.FirstOrDefault()?.Message ?? "Cannot level up.");
        }

        var classDefinition = content.Classes[actor.ClassId];
        return new LevelUpPreviewResponse
        {
            CanCommit = evaluation.CanCommit,
            PendingGroups = MapChoiceGroups(evaluation.PendingGroups),
            Errors = evaluation.Errors
                .Select(error => new LevelUpValidationErrorMessage
                {
                    Code = error.Code,
                    Message = error.Message,
                    GroupKey = error.GroupKey,
                })
                .ToArray(),
            Preview = MapLevelUpPreview(evaluation.Preview, choices, content, classDefinition),
            SkippedChoiceNotes = evaluation.SkippedChoiceNotes.ToArray(),
        };
    }

    private object HandleLevelUpCharacter(LevelUpCharacterRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is not null)
        {
            return this.ActionResult(false, "Cannot level up during combat.", this.BuildGameSnapshot(state));
        }

        var actorId = GetControlledCharacterId(state, request.PlayerId);
        if (actorId == Guid.Empty || !state.Characters.TryGetValue(actorId, out var actor))
        {
            return this.ActionResult(false, "No active character available to level up.", this.BuildGameSnapshot(state));
        }

        if (actor.IsDead)
        {
            return this.ActionResult(false, $"{actor.Name} is dead and cannot level up.", this.BuildGameSnapshot(state));
        }

        var milestoneAllowed = session.MilestoneLeveling && session.HostPlayerId == request.PlayerId && actor.Level < 20;
        var progressionSettings = milestoneAllowed ? new ProgressionSettings(MilestoneLeveling: true) : null;
        var pending = ProgressionRules.GetPendingLevelUps(actor.Progression, progressionSettings);
        if (pending <= 0)
        {
            var nextXp = actor.Level < 20 ? ProgressionRules.GetXpThreshold(actor.Level + 1) : actor.Progression.ExperiencePoints;
            return this.ActionResult(false, $"{actor.Name} needs {Math.Max(0, nextXp - actor.Progression.ExperiencePoints)} more XP to reach level {actor.Level + 1}.", this.BuildGameSnapshot(state));
        }

        if (!TryBuildLevelUpChoices(request.Selection, actor.ClassId, out var choices, out var conversionError))
        {
            return this.ActionResult(false, conversionError, this.BuildGameSnapshot(state));
        }

        var content = session.EffectiveContent ?? this.Content;
        LevelUpResult levelUp;
        try
        {
            levelUp = ProgressionRules.LevelUp(actor, content, choices, state.Rng, progressionSettings);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return this.ActionResult(false, ex.Message, this.BuildGameSnapshot(state));
        }

        var updatedCharacters = new Dictionary<Guid, Character>(state.Characters)
        {
            [actorId] = levelUp.Character,
        };
        var updatedState = state with
        {
            Characters = updatedCharacters,
            Rng = levelUp.Rng,
        };
        session.SetState(updatedState);
        this.SyncSessionVaultCharactersAsync(session).GetAwaiter().GetResult();
        session.RequestAutosave();
        var hpGained = levelUp.Character.MaxHp - actor.MaxHp;
        var unlockedNames = levelUp.UnlockedFeatures.Select(f => f.Feature.Name).Distinct().ToArray();
        var unlockedText = unlockedNames.Length > 0
            ? $" Unlocked: {string.Join(", ", unlockedNames)}."
            : string.Empty;
        var choiceSummary = BuildLevelUpChoiceSummary(actor, levelUp.Character, content);
        var summaryText = string.IsNullOrWhiteSpace(choiceSummary) ? string.Empty : $" {choiceSummary}";
        var msg = $"{actor.Name} reached Level {levelUp.Character.Level}! Max HP +{hpGained} ({levelUp.Character.MaxHp} HP).{unlockedText}{summaryText}";
        return this.ActionResult(true, msg, this.BuildGameSnapshot(updatedState));
    }

    private static bool TryBuildLevelUpChoices(
        LevelUpSelectionMessage selection,
        string classId,
        out LevelUpChoices choices,
        out string error)
    {
        choices = new LevelUpChoices(classId);
        error = string.Empty;
        HitPointGainMode? hpMode = null;
        if (selection.HitPointGainMode is { } rawHpMode)
        {
            hpMode = rawHpMode switch
            {
                0 => HitPointGainMode.FixedAverage,
                1 => HitPointGainMode.Rolled,
                _ => (HitPointGainMode)rawHpMode,
            };
        }

        Dictionary<Ability, int>? asi = null;
        if (selection.AbilityScoreIncreases is not null)
        {
            asi = new Dictionary<Ability, int>();
            foreach (var kvp in selection.AbilityScoreIncreases)
            {
                if (!Enum.TryParse<Ability>(kvp.Key, ignoreCase: true, out var ability))
                {
                    error = $"Unknown ability '{kvp.Key}'.";
                    return false;
                }

                asi[ability] = kvp.Value;
            }
        }

        Ability? featAbilityIncrease = null;
        if (!string.IsNullOrWhiteSpace(selection.FeatAbilityIncrease))
        {
            if (!Enum.TryParse<Ability>(selection.FeatAbilityIncrease, ignoreCase: true, out var featAbility))
            {
                error = $"Unknown ability '{selection.FeatAbilityIncrease}'.";
                return false;
            }

            featAbilityIncrease = featAbility;
        }

        Dictionary<string, IReadOnlyList<string>>? featureChoices = null;
        if (selection.FeatureChoices is not null)
        {
            featureChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in selection.FeatureChoices)
            {
                featureChoices[kvp.Key] = kvp.Value.ToArray();
            }
        }

        Dictionary<string, IReadOnlyList<string>>? subChoices = null;
        if (selection.SubChoices is not null)
        {
            subChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in selection.SubChoices)
            {
                subChoices[kvp.Key] = kvp.Value.ToArray();
            }
        }

        choices = new LevelUpChoices(
            ClassId: classId,
            HitPointGainMode: hpMode,
            SubclassId: selection.SubclassId,
            AbilityScoreIncreases: asi,
            FeatId: selection.FeatId,
            FeatAbilityIncrease: featAbilityIncrease,
            FeatureChoiceGroups: featureChoices,
            SubChoices: subChoices,
            CantripChoices: selection.CantripChoices,
            PreparedSpellChoices: selection.PreparedSpellChoices,
            SpellbookChoices: selection.SpellbookChoices,
            InvocationChoices: selection.InvocationChoices);
        return true;
    }

    private static LevelUpChoiceGroupMessage[] MapChoiceGroups(IReadOnlyList<LevelUpChoiceGroup> groups)
    {
        return groups
            .Select(group => new LevelUpChoiceGroupMessage
            {
                Key = group.Key,
                Kind = (int)group.Kind,
                Title = group.Title,
                Prompt = group.Prompt,
                MinPicks = group.MinPicks,
                MaxPicks = group.MaxPicks,
                Options = group.Options
                    .Select(option => new LevelUpChoiceOptionMessage
                    {
                        Id = option.Id,
                        Label = option.Label,
                        Description = option.Description,
                        Metadata = option.Metadata is null ? null : new Dictionary<string, string>(option.Metadata),
                    })
                    .ToArray(),
            })
            .ToArray();
    }

    private static LevelUpPreviewMessage MapLevelUpPreview(
        LevelUpPreview preview,
        LevelUpChoices choices,
        GameContent content,
        ClassDefinition classDefinition)
    {
        var subclassName = preview.SubclassId is not null && classDefinition.Subclasses is not null
            ? classDefinition.Subclasses.FirstOrDefault(s => string.Equals(s.Id, preview.SubclassId, StringComparison.OrdinalIgnoreCase))?.Name ?? preview.SubclassId
            : preview.SubclassId;
        var featName = preview.FeatId is not null && content.Feats.TryGetValue(preview.FeatId, out var feat)
            ? feat.Name
            : preview.FeatId;
        return new LevelUpPreviewMessage
        {
            MaxHpBefore = preview.MaxHpBefore,
            MaxHpAfterMin = preview.MaxHpAfterMin,
            MaxHpAfterMax = preview.MaxHpAfterMax,
            HpGainMin = preview.HpGainMin,
            HpGainMax = preview.HpGainMax,
            RolledHp = choices.HitPointGainMode == HitPointGainMode.Rolled,
            AbilityScoresBefore = preview.AbilityScoresBefore.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value),
            AbilityScoresAfter = preview.AbilityScoresAfter.ToDictionary(kvp => kvp.Key.ToString(), kvp => kvp.Value),
            SubclassId = preview.SubclassId,
            SubclassName = subclassName,
            FeatId = preview.FeatId,
            FeatName = featName,
            FeatAbilityIncrease = preview.FeatAbilityIncrease?.ToString(),
            NewFeatureNames = preview.NewFeatures.Select(f => f.Feature.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            ChosenFeatures = preview.ChosenFeatureChoices
                .Select(chosen => new LevelUpChosenFeatureMessage
                {
                    GroupKey = chosen.GroupKey,
                    FeatureName = chosen.SubChoiceSummary ?? chosen.FeatureName,
                    OptionId = chosen.OptionId,
                    OptionLabel = chosen.OptionLabel ?? ResolveChoiceOptionLabel(content, chosen.OptionId),
                    GrantsExpertise = chosen.GrantsExpertise,
                })
                .ToArray(),
            NewCantripNames = preview.NewCantrips.Select(spell => spell.Name).ToArray(),
            NewPreparedSpellNames = preview.NewPreparedSpells.Select(spell => spell.Name).ToArray(),
            NewSpellbookSpellNames = preview.NewSpellbookSpells.Select(spell => spell.Name).ToArray(),
            NewInvocationNames = preview.NewInvocations
                .Select(id => ResolveOptionSetLabel(classDefinition, id))
                .ToArray(),
            SpellSlotsBefore = new Dictionary<int, int>(preview.SlotsBefore),
            SpellSlotsAfter = new Dictionary<int, int>(preview.SlotsAfter),
            MaxSpellSlotsBefore = new Dictionary<int, int>(preview.MaxSlotsBefore),
            MaxSpellSlotsAfter = new Dictionary<int, int>(preview.MaxSlotsAfter),
        };
    }

    private static string ResolveOptionSetLabel(ClassDefinition classDefinition, string optionId)
    {
        IEnumerable<IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>> sets =
            (classDefinition.ChoiceOptionSets is null
                ? Array.Empty<IReadOnlyDictionary<string, IReadOnlyList<ChoiceOptionDefinition>>>()
                : new[] { classDefinition.ChoiceOptionSets })
            .Concat((classDefinition.Subclasses ?? Array.Empty<SubclassDefinition>())
                .Where(sc => sc.ChoiceOptionSets is not null)
                .Select(sc => sc.ChoiceOptionSets!));
        foreach (var set in sets)
        {
            foreach (var options in set.Values)
            {
                var match = options.FirstOrDefault(o => string.Equals(o.Id, optionId, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    return match.Name;
                }
            }
        }

        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(optionId.Replace('-', ' '));
    }

    private static string ResolveChoiceOptionLabel(GameContent content, string optionId)
    {
        if (content.Skills.TryGetValue(optionId, out var skill))
        {
            return skill.Name;
        }

        if (SkillCatalog.BuiltIn.TryGetValue(optionId, out var builtIn))
        {
            return builtIn.Name;
        }

        if (content.Spells.TryGetValue(optionId, out var spell))
        {
            return spell.Name;
        }

        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(optionId.Replace('-', ' '));
    }

    private static string BuildLevelUpChoiceSummary(Character before, Character after, GameContent content)
    {
        var parts = new List<string>();
        var newSubclasses = after.Progression.SubclassByClass
            .Where(kvp => !before.Progression.SubclassByClass.TryGetValue(kvp.Key, out var oldValue) ||
                          !string.Equals(oldValue, kvp.Value, StringComparison.OrdinalIgnoreCase))
            .Select(kvp =>
            {
                var subclassName = content.Classes.TryGetValue(kvp.Key, out var cls) && cls.Subclasses is not null
                    ? cls.Subclasses.FirstOrDefault(s => string.Equals(s.Id, kvp.Value, StringComparison.OrdinalIgnoreCase))?.Name ?? kvp.Value
                    : kvp.Value;
                return $"Subclass: {subclassName}";
            })
            .ToArray();
        if (newSubclasses.Length > 0)
        {
            parts.AddRange(newSubclasses);
        }

        var feats = after.Progression.FeatIds
            .Where(id => !before.Progression.FeatIds.Contains(id, StringComparer.OrdinalIgnoreCase))
            .Select(id => content.Feats.TryGetValue(id, out var feat) ? feat.Name : id)
            .ToArray();
        if (feats.Length > 0)
        {
            parts.Add($"Feat: {string.Join(", ", feats)}");
        }

        var cantrips = after.Spellcasting.Cantrips
            .Where(id => !before.Spellcasting.Cantrips.Contains(id, StringComparer.OrdinalIgnoreCase))
            .Select(id => content.Spells.TryGetValue(id, out var spell) ? spell.Name : id)
            .ToArray();
        if (cantrips.Length > 0)
        {
            parts.Add($"Cantrips: {string.Join(", ", cantrips)}");
        }

        var prepared = after.Spellcasting.PreparedSpells
            .Where(id => !before.Spellcasting.PreparedSpells.Contains(id, StringComparer.OrdinalIgnoreCase))
            .Select(id => content.Spells.TryGetValue(id, out var spell) ? spell.Name : id)
            .ToArray();
        if (prepared.Length > 0)
        {
            parts.Add($"Spells: {string.Join(", ", prepared)}");
        }

        var spellbook = after.Spellcasting.Spellbook
            .Where(id => !before.Spellcasting.Spellbook.Contains(id, StringComparer.OrdinalIgnoreCase))
            .Select(id => content.Spells.TryGetValue(id, out var spell) ? spell.Name : id)
            .ToArray();
        if (spellbook.Length > 0)
        {
            parts.Add($"Spellbook: {string.Join(", ", spellbook)}");
        }

        return parts.Count > 0 ? string.Join(". ", parts) + "." : string.Empty;
    }

    private static bool TryGetIncapacitatedError(GameState state, Guid characterId, out string message)
    {
        if (state.Characters.TryGetValue(characterId, out var character) && character.CurrentHp <= 0)
        {
            message = character.IsDead
                ? $"{character.Name} is dead and cannot act."
                : $"{character.Name} is unconscious at 0 HP and cannot act.";
            return true;
        }

        message = string.Empty;
        return false;
    }

    private string FormatFeatureDescription(Character character, CharacterSheet sheet, FeatureDefinition feature)
    {
        var baseDescription = feature.Description;
        var mechanics = feature.Mechanics;
        if (mechanics is null)
        {
            return baseDescription;
        }

        var specs = ChoiceRules.GetSpecs(mechanics);
        var pieces = new List<string>();
        if (specs.Count > 0)
        {
            var classLevel = character.Progression.ClassLevels.TryGetValue(character.ClassId, out var level) ? level : 1;
            var context = new ChoiceRuleContext
            {
                Character = character,
                Content = this.Content,
                ClassId = character.ClassId,
                ClassLevel = classLevel,
                KnownOptionIds = ChoiceRules.CollectOptionIds(character.Progression.FeatureChoices),
                KnownInvocations = character.Spellcasting.Invocations,
                ProficiencyGrants = character.ProficiencyGrants,
                WeaponMasteries = character.WeaponMasteries,
                Languages = character.Languages,
                ToolProficiencies = SkillRules.DeriveProficiencies(character.ProficiencyGrants).Tools.ToArray(),
            };
            var baseKey = $"class:{character.ClassId}:{feature.Id}";
            var showedWeaponMasteries = false;
            for (var index = 0; index < specs.Count; index++)
            {
                var spec = specs[index];
                var groupKey = ChoiceRules.GetGroupKey(baseKey, character.ClassId, spec, index, specs.Count);
                IReadOnlyList<string>? selected;
                if (string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))
                {
                    selected = character.Spellcasting.Invocations;
                }
                else if (!character.Progression.FeatureChoices.TryGetValue(groupKey, out selected))
                {
                    selected = null;
                }

                if (selected is null || selected.Count == 0)
                {
                    continue;
                }

                if (string.Equals(spec.Kind, ChoiceSpecKinds.WeaponMastery, StringComparison.OrdinalIgnoreCase))
                {
                    if (!showedWeaponMasteries && character.WeaponMasteries.Count > 0)
                    {
                        var names = character.WeaponMasteries.Select(id => FormatWeaponMasteryLabel(this.Content, id));
                        pieces.Add($"Chosen: {string.Join(", ", names)}");
                        showedWeaponMasteries = true;
                    }

                    continue;
                }

                var definitions = spec.Kind is ChoiceSpecKinds.OptionSet or ChoiceSpecKinds.Invocations or ChoiceSpecKinds.FixedOptions
                    ? ChoiceRules.ResolveOptionDefinitions(spec, context).ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase)
                    : null;
                var labels = new List<string>();
                for (var instance = 0; instance < selected.Count; instance++)
                {
                    var id = selected[instance];
                    string label;
                    ChoiceOptionDefinition? definition = null;
                    if (definitions is not null && definitions.TryGetValue(id, out definition))
                    {
                        label = definition.Name;
                    }
                    else if (string.Equals(spec.Kind, ChoiceSpecKinds.Skill, StringComparison.OrdinalIgnoreCase))
                    {
                        label = ResolveChoiceOptionLabel(this.Content, id) + (string.Equals(spec.Grant, "expertise", StringComparison.OrdinalIgnoreCase) ? " (Expertise)" : string.Empty);
                    }
                    else if (string.Equals(spec.Kind, ChoiceSpecKinds.Feat, StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(spec.Kind, ChoiceSpecKinds.OriginFeat, StringComparison.OrdinalIgnoreCase))
                    {
                        label = this.Content.Feats.TryGetValue(id, out var feat) ? feat.Name : id;
                    }
                    else if (string.Equals(spec.Kind, ChoiceSpecKinds.Language, StringComparison.OrdinalIgnoreCase))
                    {
                        label = this.Content.Languages.TryGetValue(id, out var language) ? language.Name : id;
                    }
                    else
                    {
                        label = ResolveChoiceOptionLabel(this.Content, id);
                    }

                    if (definition?.SubChoices is { Count: > 0 } subSpecs)
                    {
                        var subParts = new List<string>();
                        for (var subIndex = 0; subIndex < subSpecs.Count; subIndex++)
                        {
                            var subSpec = subSpecs[subIndex];
                            var subKey = ChoiceRules.GetSubChoiceKey(groupKey, definition.Id, instance, string.IsNullOrWhiteSpace(subSpec.Key) ? $"value{subIndex}" : subSpec.Key!);
                            if (character.Progression.ChoiceSubSelections.TryGetValue(subKey, out var subValues) && subValues.Count > 0)
                            {
                                var subLabels = subValues.Select(v => ResolveChoiceOptionLabel(this.Content, v));
                                subParts.Add(string.Join(", ", subLabels));
                            }
                        }

                        if (subParts.Count > 0)
                        {
                            label += $" ({string.Join("; ", subParts)})";
                        }
                    }

                    labels.Add(label);
                }

                if (labels.Count > 0)
                {
                    var labelText = string.Join(", ", labels);
                    if (string.Equals(spec.Kind, ChoiceSpecKinds.Language, StringComparison.OrdinalIgnoreCase))
                    {
                        pieces.Add($"Languages: {labelText}");
                    }
                    else if (string.Equals(spec.Kind, ChoiceSpecKinds.Invocations, StringComparison.OrdinalIgnoreCase))
                    {
                        pieces.Add($"Invocations: {labelText}");
                    }
                    else
                    {
                        pieces.Add($"Chosen: {labelText}");
                    }
                }
            }
        }

        if (specs.All(s => !string.Equals(s.Kind, ChoiceSpecKinds.Language, StringComparison.OrdinalIgnoreCase)) &&
            mechanics.GrantedLanguages is { Count: > 0 } &&
            character.Languages.Count > 0)
        {
            var langNames = character.Languages
                .Select(id => this.Content.Languages.TryGetValue(id, out var l) ? l.Name : id);
            pieces.Add($"Languages: {string.Join(", ", langNames)}");
        }
        else if (specs.Count == 0 && mechanics.GrantedLanguages is { Count: > 0 } && character.Languages.Count > 0)
        {
            var langNames = character.Languages
                .Select(id => this.Content.Languages.TryGetValue(id, out var l) ? l.Name : id);
            pieces.Add($"Languages: {string.Join(", ", langNames)}");
        }

        var optionMechanics = OptionMechanicsRules.GetChosenOptions(character, this.Content)
            .Where(option => string.Equals(option.Feature.Id, feature.Id, StringComparison.OrdinalIgnoreCase) &&
                             option.Mechanics is not null)
            .Select(option => OptionMechanicsRules.FormatMechanics(option.Mechanics))
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (optionMechanics.Length > 0)
        {
            pieces.Add(string.Join(" ", optionMechanics).Trim('[', ']'));
        }

        return pieces.Count == 0
            ? baseDescription
            : $"{baseDescription} [{string.Join("; ", pieces)}]";
    }

    private static string FormatWeaponMasteryLabel(GameContent content, string weaponId)
    {
        if (!content.Items.TryGetValue(weaponId, out var item))
        {
            return weaponId;
        }

        var mastery = item.Mechanics?.Weapon?.MasteryProperty;
        return mastery is not null ? $"{item.Name} ({mastery})" : item.Name;
    }

    private static WorldState SeedWorldState(GameContent content, string? initialWorldStateId)
    {
        if (string.IsNullOrWhiteSpace(initialWorldStateId) ||
            !content.WorldStates.TryGetValue(initialWorldStateId, out var catalog))
        {
            return new WorldState();
        }

        var flags = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        if (catalog.Flags is not null)
        {
            foreach (var flag in catalog.Flags)
            {
                flags[flag.Key] = flag.DefaultValue;
            }
        }

        var counters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (catalog.Counters is not null)
        {
            foreach (var counter in catalog.Counters)
            {
                counters[counter.Key] = counter.DefaultValue;
            }
        }

        return new WorldState
        {
            Flags = flags,
            Counters = counters,
        };
    }

    private static ContentPackSummaryMessage ToPackSummaryMessage(PackDescriptor descriptor)
    {
        var manifest = descriptor.Manifest;
        var campaign = manifest.Campaign;
        var mod = manifest.Mod;
        return new ContentPackSummaryMessage
        {
            Id = descriptor.Id,
            Name = manifest.Name,
            Description = manifest.Description,
            Kind = descriptor.Kind.ToString().ToLowerInvariant(),
            Version = descriptor.Version,
            MinEngineVersion = manifest.MinEngineVersion,
            ContentHash = descriptor.ComputedHash,
            Author = manifest.Author,
            IsBuiltIn = descriptor.IsBuiltIn,
            IsCompiled = descriptor.IsCompiled,
            WorldMode = campaign?.WorldMode.ToString().ToLowerInvariant(),
            StartingSceneId = campaign?.StartingSceneId,
            InitialWorldStateId = campaign?.InitialWorldStateId,
            WorldgenThemeIds = campaign?.WorldgenThemeIds?.ToArray() ?? Array.Empty<string>(),
            RecommendedLevelMin = campaign?.RecommendedLevelRange?.Min,
            RecommendedLevelMax = campaign?.RecommendedLevelRange?.Max,
            AllowVaultImport = campaign?.AllowVaultImport ?? true,
            Tags = campaign?.Tags?.ToArray() ?? Array.Empty<string>(),
            DependencyIds = manifest.Dependencies?.Select(d => d.Id).ToArray() ?? Array.Empty<string>(),
            CompatibleWorldModes = mod?.CompatibleWorldModes?.Select(m => m.ToString().ToLowerInvariant()).ToArray() ?? Array.Empty<string>(),
            TargetCampaignIds = mod?.TargetCampaignIds?.ToArray() ?? Array.Empty<string>(),
            WorldgenPresets = campaign?.WorldgenPresets?.Select(p => new WorldgenPresetMessage
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                ThemeId = p.ThemeId,
                Seed = p.Seed,
            }).ToArray() ?? Array.Empty<WorldgenPresetMessage>(),
        };
    }

    private static SaveSlotMessage ToSaveSlotMessage(SaveMetadata meta)
        => new()
        {
            SaveId = meta.SaveId,
            DisplayName = meta.DisplayName,
            CreatedAtTicks = meta.CreatedAt.Ticks,
            UpdatedAtTicks = meta.UpdatedAt.Ticks,
            ElapsedSeconds = meta.ElapsedSeconds,
            GameId = meta.GameId,
            SceneId = meta.SceneId,
            PartySummary = meta.PartySummary,
            ContentFingerprint = meta.ContentFingerprint,
            SchemaVersion = meta.SchemaVersion,
            Corrupt = meta.Corrupt,
            Recovered = meta.Recovered,
            NeedsMigration = meta.NeedsMigration,
            CampaignId = meta.CampaignId,
            CampaignVersion = meta.CampaignVersion,
            ModPackIds = meta.ModPackIds?.ToArray(),
            WorldSeed = meta.WorldSeed,
            WorldgenThemeId = meta.WorldgenThemeId,
            HostPlayerId = meta.HostPlayerId,
            WorldName = meta.WorldName,
            LastSaveWasAutosave = meta.LastSaveWasAutosave,
            Tag = meta.Tag,
        };

    private ListContentPacksResponse HandleListContentPacks(ListContentPacksRequest request)
    {
        var packs = this.PackRegistry.Packs.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(request.KindFilter))
        {
            packs = packs.Where(p => string.Equals(p.Kind.ToString(), request.KindFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(request.CompatibleWithCampaignId))
        {
            packs = packs.Where(p =>
                p.Kind != PackKind.Mod ||
                this.PackRegistry.CheckModCompatibility(p.Id, request.CompatibleWithCampaignId).IsCompatible);
        }

        return new ListContentPacksResponse
        {
            Packs = packs.Select(ToPackSummaryMessage).ToArray(),
            DataDirectory = this.StoragePaths.DataDirectory,
            SavesDirectory = this.StoragePaths.SavesDirectory,
            PacksDirectory = this.StoragePaths.PacksDirectory,
            ExportsDirectory = this.StoragePaths.ExportsDirectory,
        };
    }

    private ImportContentPackResponse HandleImportContentPack(ImportContentPackRequest request)
    {
        if (request.PlayerId == Guid.Empty)
        {
            return new ImportContentPackResponse { Success = false, Code = "unauthorized", Message = "A valid host/admin player id is required to import packs." };
        }

        var result = this.PackRegistry.ImportArchive(request.FileName, request.ArchiveBytes);
        return new ImportContentPackResponse
        {
            Success = result.Success,
            Pack = result.Pack is not null ? ToPackSummaryMessage(result.Pack) : null,
            Code = result.Code,
            Message = result.Message,
            Warnings = result.Warnings?.ToArray() ?? Array.Empty<string>(),
        };
    }

    private async Task<UninstallContentPackResponse> HandleUninstallContentPackAsync(UninstallContentPackRequest request, CancellationToken cancellationToken)
    {
        if (request.PlayerId == Guid.Empty)
        {
            return new UninstallContentPackResponse { Success = false, PackId = request.PackId, Code = "unauthorized", Message = "A valid host/admin player id is required to uninstall packs." };
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var result = this.PackRegistry.UninstallPack(
            request.PackId,
            packId => saves
                .Where(s => string.Equals(s.CampaignId, packId, StringComparison.Ordinal) ||
                            (s.ModPackIds?.Contains(packId, StringComparer.Ordinal) ?? false))
                .Select(s => s.SaveId)
                .ToArray(),
            request.Force);

        return new UninstallContentPackResponse
        {
            Success = result.Success,
            PackId = result.PackId,
            ReferencingSaveIds = result.ReferencingSaveIds.ToArray(),
            Code = result.Code,
            Message = result.Message,
        };
    }

    private async Task<ExportProceduralWorldResponse> HandleExportProceduralWorldAsync(
        ExportProceduralWorldRequest request,
        CancellationToken cancellationToken)
    {
        if (request.PlayerId == Guid.Empty)
        {
            return ExportFailure("unauthorized", "A valid player id is required to export procedural worlds.");
        }

        var hasGame = request.GameId != Guid.Empty;
        var hasSave = !string.IsNullOrWhiteSpace(request.SaveId);
        if (hasGame && hasSave)
        {
            return ExportFailure("ambiguous_source", "Specify either GameId or SaveId, not both.");
        }

        ProceduralExportSource? source;
        if (hasSave)
        {
            var resolved = await this.ResolveSavedExportSourceAsync(request.SaveId!.Trim(), cancellationToken);
            if (resolved.Failure is not null)
            {
                return resolved.Failure;
            }

            source = resolved.Source!;
        }
        else
        {
            var gameId = request.GameId;
            if (gameId == Guid.Empty)
            {
                gameId = this.FindGameIdForPlayer(request.PlayerId);
            }

            if (gameId == Guid.Empty)
            {
                return ExportFailure("session_not_found", "No active game session was found to export.");
            }

            var session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == gameId || s.SessionId == gameId);
            if (session is null)
            {
                return ExportFailure("session_not_found", $"Game session '{gameId}' was not found.");
            }

            if (session.HostPlayerId != request.PlayerId)
            {
                return ExportFailure("forbidden", "Only the host may export an active procedural world.");
            }

            if (session.State.ProceduralWorld is null)
            {
                return ExportFailure("not_procedural_world", "The selected game session is not a procedural world.");
            }

            var worldName = session.WorldName;
            if (string.IsNullOrWhiteSpace(worldName) &&
                this.sessionWorlds.TryGetValue(session.State.GameId, out var worldRuntime))
            {
                worldName = worldRuntime.OverlandMap?.WorldName;
            }

            source = new ProceduralExportSource(
                SourceKind: "active",
                GameId: session.State.GameId,
                SaveId: null,
                WorldState: session.State.ProceduralWorld,
                Content: session.EffectiveContent ?? this.Content,
                WorldName: string.IsNullOrWhiteSpace(worldName) ? "Generated World" : worldName,
                SourceGeneratorPackId: session.CampaignId,
                Warnings: new List<string>());
        }

        string? packId = null;
        if (!string.IsNullOrWhiteSpace(request.PackId))
        {
            packId = request.PackId.Trim();
            if (!IsValidExportPackId(packId))
            {
                return ExportFailure(
                    "invalid_pack_id",
                    "PackId must be 1-64 lowercase ASCII letters, digits, or hyphens and start with a letter or digit.");
            }
        }

        string? packVersion = null;
        if (!string.IsNullOrWhiteSpace(request.PackVersion))
        {
            packVersion = request.PackVersion.Trim();
            if (!SemVer.TryParse(packVersion, out _))
            {
                return ExportFailure("invalid_version", $"PackVersion '{packVersion}' is not a valid SemVer string.");
            }
        }

        string? requestedFileName = null;
        if (!string.IsNullOrWhiteSpace(request.FileName))
        {
            if (!TryNormalizeExportFileName(request.FileName, out requestedFileName, out var fileNameError))
            {
                return ExportFailure("invalid_file_name", fileNameError);
            }
        }

        ProceduralWorldExportResult exportResult;
        try
        {
            exportResult = ProceduralWorldExporter.Export(new ProceduralWorldExportRequest(
                source.WorldState,
                source.Content,
                source.WorldName,
                packId,
                packVersion,
                source.SourceGeneratorPackId));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return ExportFailure("export_failed", ex.Message, source.Warnings);
        }

        if (!exportResult.Success)
        {
            var issues = exportResult.Errors
                .Select(error => new ExportProceduralWorldIssue { Code = error.Code, Message = error.Message })
                .ToArray();
            var failure = ExportFailure(
                issues.FirstOrDefault()?.Code ?? "export_failed",
                issues.FirstOrDefault()?.Message ?? "Procedural world export failed.",
                source.Warnings.Concat(exportResult.Warnings).ToArray(),
                issues);
            failure.SourceKind = source.SourceKind;
            failure.GameId = source.GameId;
            failure.SaveId = source.SaveId;
            failure.WorldName = source.WorldName;
            failure.PackId = exportResult.PackId ?? string.Empty;
            failure.PackVersion = packVersion ?? "1.0.0";
            return failure;
        }

        var fileName = requestedFileName ?? $"{exportResult.PackId}{ContentPackLoader.ArchiveExtension}";
        var exportsDirectory = Path.GetFullPath(this.StoragePaths.ExportsDirectory);
        string archivePath;
        try
        {
            archivePath = ResolveExportArchivePath(exportsDirectory, fileName);
        }
        catch (ArgumentException ex)
        {
            return ExportFailure("invalid_file_name", ex.Message, source.Warnings);
        }

        if (File.Exists(archivePath) && !request.Overwrite)
        {
            return ExportFailure(
                "already_exists",
                $"Archive '{fileName}' already exists in the exports directory. Set Overwrite to replace it.",
                source.Warnings);
        }

        try
        {
            Directory.CreateDirectory(exportsDirectory);
            var tempPath = Path.Combine(exportsDirectory, $".export-{Guid.NewGuid():N}.tmp");
            try
            {
                await File.WriteAllBytesAsync(tempPath, exportResult.ArchiveBytes, cancellationToken);
                File.Move(tempPath, archivePath, overwrite: request.Overwrite);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch (IOException)
                    {
                    }
                }
            }
        }
        catch (IOException ex)
        {
            if (!request.Overwrite && File.Exists(archivePath))
            {
                return ExportFailure(
                    "already_exists",
                    $"Archive '{fileName}' already exists in the exports directory. Set Overwrite to replace it.",
                    source.Warnings);
            }

            return ExportFailure("write_failed", $"Could not write export archive: {ex.Message}", source.Warnings);
        }
        catch (UnauthorizedAccessException ex)
        {
            return ExportFailure("write_failed", $"Could not write export archive: {ex.Message}", source.Warnings);
        }

        var warnings = source.Warnings.Concat(exportResult.Warnings).ToList();
        var manifestVersion = exportResult.Manifest?.Version ?? packVersion ?? "1.0.0";
        var response = new ExportProceduralWorldResponse
        {
            Success = true,
            Code = null,
            Message = $"Exported procedural world '{source.WorldName}' to '{archivePath}' as pack '{exportResult.PackId}' v{manifestVersion}.",
            SourceKind = source.SourceKind,
            GameId = source.GameId,
            SaveId = source.SaveId,
            WorldName = source.WorldName,
            PackId = exportResult.PackId ?? string.Empty,
            PackVersion = manifestVersion,
            ArchivePath = archivePath,
            ArchiveFileName = Path.GetFileName(archivePath),
            ArchiveHash = exportResult.ArchiveHash ?? string.Empty,
            ArchiveSizeBytes = exportResult.ArchiveBytes.LongLength,
            ArchiveBytes = exportResult.ArchiveBytes,
            ManifestName = exportResult.Manifest?.Name ?? string.Empty,
            ManifestDescription = exportResult.Manifest?.Description ?? string.Empty,
            SceneCount = exportResult.SceneCount,
            FactionCount = exportResult.FactionCount,
            JurisdictionCount = exportResult.JurisdictionCount,
            EconomyPolicyCount = exportResult.EconomyPolicyCount,
            MerchantCount = exportResult.MerchantCount,
            DialogueCount = exportResult.DialogueCount,
            WorldNpcCount = exportResult.WorldNpcCount,
            EncounterTableCount = exportResult.EncounterTableCount,
            Warnings = warnings.ToArray(),
        };

        if (request.InstallInPackRegistry)
        {
            var install = this.PackRegistry.ImportArchive(response.ArchiveFileName, exportResult.ArchiveBytes);
            if (install.Warnings is not null)
            {
                warnings.AddRange(install.Warnings);
            }

            if (install.Success)
            {
                response.Installed = true;
                response.InstalledPack = install.Pack is not null ? ToPackSummaryMessage(install.Pack) : null;
                response.InstallMessage = install.Message;
            }
            else
            {
                response.Installed = false;
                response.InstallCode = install.Code;
                response.InstallMessage = install.Message;
                warnings.Add($"Install failed ({install.Code}): {install.Message}");
            }

            response.Warnings = warnings.ToArray();
        }

        return response;
    }

    private async Task<(ProceduralExportSource? Source, ExportProceduralWorldResponse? Failure)> ResolveSavedExportSourceAsync(
        string saveId,
        CancellationToken cancellationToken)
    {
        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var meta = saves.FirstOrDefault(slot => string.Equals(slot.SaveId, saveId, StringComparison.OrdinalIgnoreCase));
        if (meta is null)
        {
            return (null, ExportFailure("save_not_found", $"Save slot '{saveId}' was not found."));
        }

        var warnings = new List<string>();
        var effectiveContent = this.Content;
        var campaignId = meta.CampaignId;
        PackDescriptor? campaignPack = null;
        if (this.PackRegistry.Packs.Count > 0)
        {
            var effectiveCampaignId = campaignId ?? CoreProtectedContent.DefaultCampaignId;
            var modPackIds = meta.ModPackIds ?? Array.Empty<string>();
            var composed = this.PackRegistry.ResolveAndCompose(effectiveCampaignId, modPackIds, validateDomainRules: false);
            if (!composed.Success || composed.Content is null)
            {
                return (null, ExportFailure(
                    "pack_composition_failed",
                    string.Join("; ", composed.Errors.Select(error => error.Message)),
                    warnings));
            }

            effectiveContent = composed.Content;
            campaignPack = composed.AppliedPacks.FirstOrDefault(pack => pack.Kind == PackKind.Campaign);
            campaignId = campaignPack?.Id ?? effectiveCampaignId;
        }

        var loaded = await this.saveManager.LoadAsync(meta.SaveId, effectiveContent, cancellationToken);
        if (!loaded.Success || loaded.State is null)
        {
            return (null, ExportFailure(
                loaded.Code.ToString().ToLowerInvariant(),
                loaded.Error ?? "Failed to load save.",
                warnings));
        }

        if (loaded.Warnings is not null)
        {
            warnings.AddRange(loaded.Warnings);
        }

        if (loaded.State.ProceduralWorld is null)
        {
            return (null, ExportFailure(
                "not_procedural_world",
                $"Save slot '{meta.SaveId}' is not a procedural world.",
                warnings));
        }

        var worldState = loaded.State.ProceduralWorld;
        if (string.IsNullOrWhiteSpace(worldState.ThemeId) ||
            !effectiveContent.WorldgenThemes.ContainsKey(worldState.ThemeId))
        {
            var fallbackTheme = campaignPack?.Manifest.Campaign?.WorldgenThemeIds?
                .FirstOrDefault(id => effectiveContent.WorldgenThemes.ContainsKey(id))
                ?? effectiveContent.WorldgenThemes.Keys.OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(fallbackTheme))
            {
                warnings.Add($"Saved worldgen theme '{worldState.ThemeId}' was not found in composed content; using fallback theme '{fallbackTheme}'.");
                worldState = worldState with { ThemeId = fallbackTheme };
            }
        }

        var loadedMeta = loaded.Metadata ?? meta;
        var worldName = !string.IsNullOrWhiteSpace(loadedMeta.WorldName)
            ? loadedMeta.WorldName!
            : !string.IsNullOrWhiteSpace(meta.WorldName)
                ? meta.WorldName!
                : loadedMeta.DisplayName;
        var source = new ProceduralExportSource(
            SourceKind: "save",
            GameId: meta.GameId,
            SaveId: loadedMeta.SaveId,
            WorldState: worldState,
            Content: effectiveContent,
            WorldName: string.IsNullOrWhiteSpace(worldName) ? "Generated World" : worldName,
            SourceGeneratorPackId: campaignId,
            Warnings: warnings);
        return (source, null);
    }

    private static ExportProceduralWorldResponse ExportFailure(
        string code,
        string message,
        IReadOnlyList<string>? warnings = null,
        IReadOnlyList<ExportProceduralWorldIssue>? errors = null)
        => new()
        {
            Success = false,
            Code = code,
            Message = message,
            Warnings = warnings?.ToArray() ?? Array.Empty<string>(),
            Errors = errors?.ToArray() ?? Array.Empty<ExportProceduralWorldIssue>(),
        };

    private static bool IsValidExportPackId(string packId)
    {
        if (packId.Length is < 1 or > 64)
        {
            return false;
        }

        for (var i = 0; i < packId.Length; i++)
        {
            var ch = packId[i];
            var isLowerOrDigit = ch is >= 'a' and <= 'z' or >= '0' and <= '9';
            if (isLowerOrDigit)
            {
                continue;
            }

            if (i > 0 && ch == '-')
            {
                continue;
            }

            return false;
        }

        return true;
    }

    private static bool TryNormalizeExportFileName(string raw, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;
        var trimmed = raw.Trim();
        var invalidChars = Path.GetInvalidFileNameChars();
        if (string.IsNullOrWhiteSpace(trimmed) ||
            trimmed is "." or ".." ||
            trimmed.Contains("..", StringComparison.Ordinal) ||
            trimmed.IndexOfAny(invalidChars) >= 0 ||
            trimmed.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
        {
            error = "FileName must be a plain filename inside the exports directory (no directory separators, traversal, or invalid characters).";
            return false;
        }

        if (!trimmed.EndsWith(ContentPackLoader.ArchiveExtension, StringComparison.OrdinalIgnoreCase))
        {
            trimmed += ContentPackLoader.ArchiveExtension;
        }

        if (trimmed.Length <= ContentPackLoader.ArchiveExtension.Length || trimmed.Length > 180)
        {
            error = "FileName must include a base name and be no longer than 180 characters.";
            return false;
        }

        if (!string.Equals(Path.GetFileName(trimmed), trimmed, StringComparison.Ordinal))
        {
            error = "FileName must be a plain filename inside the exports directory.";
            return false;
        }

        normalized = trimmed;
        return true;
    }

    private static string ResolveExportArchivePath(string exportsDirectory, string fileName)
    {
        var fullExports = Path.GetFullPath(exportsDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(fullExports, fileName));
        var parent = Path.GetDirectoryName(fullPath)?
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!string.Equals(parent, fullExports, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("FileName must resolve directly inside the exports directory.");
        }

        return fullPath;
    }

    private sealed record ProceduralExportSource(
        string SourceKind,
        Guid GameId,
        string? SaveId,
        ProceduralWorldState WorldState,
        GameContent Content,
        string WorldName,
        string? SourceGeneratorPackId,
        List<string> Warnings);

    private ValidateLoadOrderResponse HandleValidateLoadOrder(ValidateLoadOrderRequest request)
    {
        var result = this.PackRegistry.ResolveAndCompose(request.CampaignId, request.ModPackIds, validateDomainRules: true);
        return new ValidateLoadOrderResponse
        {
            Valid = result.Success,
            Fingerprint = result.LoadOrderFingerprint,
            Warnings = result.Warnings.Select(w => w.IsRemoval
                ? $"{w.OverridingPackId} removes {w.ContentType}/{w.RecordId} from {w.OverriddenPackId}."
                : $"{w.OverridingPackId} overrides {w.ContentType}/{w.RecordId} from {w.OverriddenPackId}.").ToArray(),
            Errors = result.Errors.Select(e => $"{e.Code}: {e.Message}").ToArray(),
        };
    }

    private bool IsSaveInUse(string saveId)
        => this.sessions.Values.Any(session => string.Equals(session.SaveId, saveId, StringComparison.OrdinalIgnoreCase));

    private async Task<SaveListResponse> HandleListSavesAsync(ListSavesRequest request, CancellationToken cancellationToken)
    {
        return new SaveListResponse
        {
            Saves = await this.BuildOwnedSaveSlotsAsync(request.PlayerId, cancellationToken),
        };
    }

    private async Task<SaveSlotMessage[]> BuildOwnedSaveSlotsAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var owned = new List<SaveSlotMessage>();
        foreach (var save in saves.Where(save => save.HostPlayerId.HasValue && save.HostPlayerId.Value == playerId))
        {
            var message = ToSaveSlotMessage(save);
            message.InUse = this.IsSaveInUse(save.SaveId);
            var generations = await this.saveManager.ListGenerationsAsync(save.SaveId, cancellationToken);
            message.HasPreviousGeneration = generations.Count > 1;
            message.Generations = generations
                .Select(generation => new SaveGenerationMessage
                {
                    Index = generation.Index,
                    CreatedAtTicks = generation.CreatedAtUtc.Ticks,
                    ElapsedSeconds = generation.ElapsedSeconds,
                    SceneId = generation.SceneId,
                    IsAutosave = generation.IsAutosave,
                })
                .ToArray();
            owned.Add(message);
        }

        return owned.ToArray();
    }

    private async Task<object> HandleSaveGameAsync(SaveGameRequest request, CancellationToken cancellationToken)
    {
        GameSession? session = null;
        if (request.GameId != Guid.Empty)
        {
            session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == request.GameId || s.SessionId == request.GameId);
        }
        else
        {
            var gameId = this.FindGameIdForPlayer(request.PlayerId);
            if (gameId != Guid.Empty)
            {
                session = this.sessions.Values.FirstOrDefault(s => s.State.GameId == gameId);
            }
        }

        if (session is null)
        {
            return new SaveFailedEvent { Code = "session_not_found", Message = "No active game session was found to save." };
        }

        if (session.HostPlayerId is null ||
            session.HostPlayerId != request.PlayerId ||
            !this.sessionParticipants.TryGetValue(session.State.GameId, out var participants) ||
            !participants.TryGetValue(request.PlayerId, out var role) ||
            role != SessionParticipantRole.Player)
        {
            return new SaveFailedEvent { Code = "not_host", Message = "Only the session host can save this game." };
        }

        if (ExplorationRules.IsPartyDefeated(session.State))
        {
            return new SaveFailedEvent
            {
                Code = "party_defeated",
                Message = "Cannot save while the party is defeated. Retry from the last checkpoint instead.",
            };
        }

        if (!string.IsNullOrWhiteSpace(request.SaveId))
        {
            var existingSaves = await this.saveManager.ListSavesAsync(cancellationToken);
            var existingTarget = existingSaves.FirstOrDefault(save => string.Equals(save.SaveId, request.SaveId, StringComparison.OrdinalIgnoreCase));
            if (existingTarget is not null && existingTarget.HostPlayerId != request.PlayerId)
            {
                return new SaveFailedEvent { Code = "not_owner", Message = "That save slot belongs to another profile." };
            }
        }

        string? normalizedTag = null;
        if (request.Tag is not null)
        {
            normalizedTag = request.Tag.Trim();
            if (normalizedTag.Length > 32)
            {
                return new SaveFailedEvent { Code = "invalid_tag", Message = "Save tag must be 32 characters or fewer." };
            }
        }

        // Sync linked vault characters before persisting the campaign save so the saved
        // VaultCharacterId/VaultBaseVersion linkage matches the vault record just written.
        await this.SyncSessionVaultCharactersAsync(session, cancellationToken);
        var result = await session.SaveAsync(
            string.IsNullOrWhiteSpace(request.SaveId) ? null : request.SaveId,
            string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName,
            cancellationToken,
            normalizedTag);
        if (!result.Success || result.Metadata is null)
        {
            return new SaveFailedEvent { Code = result.Code.ToString().ToLowerInvariant(), Message = result.Error ?? "Save failed." };
        }

        return new SaveCompletedEvent
        {
            SaveId = result.Metadata.SaveId,
            DisplayName = result.Metadata.DisplayName,
            ElapsedSeconds = result.Metadata.ElapsedSeconds,
            UpdatedAtTicks = result.Metadata.UpdatedAt.Ticks,
            AutoSave = false,
        };
    }

    private async Task<object> HandleLoadGameAsync(LoadGameRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SaveId))
        {
            return new SaveFailedEvent { Code = "invalid_save_id", Message = "SaveId is required." };
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var meta = saves.FirstOrDefault(s => string.Equals(s.SaveId, request.SaveId, StringComparison.OrdinalIgnoreCase));
        if (meta is null)
        {
            return new SaveFailedEvent { Code = "not_found", Message = $"Save slot '{request.SaveId}' was not found." };
        }

        if (!meta.HostPlayerId.HasValue || meta.HostPlayerId.Value != request.PlayerId)
        {
            return new SaveFailedEvent { Code = "not_owner", Message = "That save slot belongs to another profile." };
        }

        if (this.IsSaveInUse(request.SaveId))
        {
            return new SaveFailedEvent { Code = "save_in_use", Message = "That save slot is currently in use by a live session." };
        }

        var savedMods = meta.ModPackIds ?? Array.Empty<string>();
        var requestedMods = request.OverrideModPackIds ?? savedMods.ToArray();
        var modsChanged = !savedMods.SequenceEqual(requestedMods, StringComparer.Ordinal);
        if (modsChanged && !request.ConfirmModChanges)
        {
            return new SaveFailedEvent
            {
                Code = "mod_changes_confirmation_required",
                Message = "Active mods differ from the saved mod list. Confirm mod changes to create an automatic backup and validate compatibility.",
            };
        }

        // Compose effective content for the save's locked Campaign + requested Mods.
        var effectiveContent = this.Content;
        var warnings = new List<string>();
        PackDescriptor? campaignPack = null;
        string fingerprint = meta.ContentFingerprint;

        if (this.PackRegistry.Packs.Count > 0)
        {
            var campaignId = meta.CampaignId ?? CoreProtectedContent.DefaultCampaignId;
            var composed = this.PackRegistry.ResolveAndCompose(campaignId, requestedMods, validateDomainRules: false);
            if (!composed.Success || composed.Content is null)
            {
                return new SaveFailedEvent
                {
                    Code = "pack_composition_failed",
                    Message = string.Join("; ", composed.Errors.Select(e => e.Message)),
                };
            }

            effectiveContent = composed.Content;
            campaignPack = composed.AppliedPacks.FirstOrDefault(p => p.Kind == PackKind.Campaign);
            fingerprint = composed.LoadOrderFingerprint ?? effectiveContent.Version.Hash;
            if (!string.IsNullOrWhiteSpace(meta.CampaignVersion) &&
                campaignPack is not null &&
                !string.Equals(meta.CampaignVersion, campaignPack.Version, StringComparison.Ordinal))
            {
                warnings.Add($"Campaign '{campaignPack.Id}' updated from v{meta.CampaignVersion} to v{campaignPack.Version}.");
            }
        }

        if (modsChanged)
        {
            var backupPath = await this.saveManager.CreateBackupCopyAsync(request.SaveId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(backupPath))
            {
                warnings.Add($"Created automatic pre-mod-change backup: {Path.GetFileName(backupPath)}");
            }
        }

        var generationIndex = request.GenerationIndex > 0
            ? request.GenerationIndex
            : (request.UsePreviousGeneration ? 1 : 0);
        if (generationIndex > 0 && request.ResumeAsLobby)
        {
            return new SaveFailedEvent { Code = "checkpoint_solo_only", Message = "Loading an older checkpoint is only supported for solo resume." };
        }

        var loaded = generationIndex > 0
            ? await this.saveManager.LoadGenerationAsync(request.SaveId, generationIndex, effectiveContent, cancellationToken)
            : await this.saveManager.LoadAsync(request.SaveId, effectiveContent, cancellationToken);
        if (!loaded.Success || loaded.State is null)
        {
            return new SaveFailedEvent
            {
                Code = loaded.Code.ToString().ToLowerInvariant(),
                Message = loaded.Error ?? "Failed to load save.",
            };
        }

        if (loaded.Warnings is not null)
        {
            warnings.AddRange(loaded.Warnings);
        }

        // Co-op Resume Lobby: pre-lock Campaign, Mods, and ResumeSaveId so friends can join and ready up.
        if (request.ResumeAsLobby)
        {
            var profile = await this.Social.GetProfileAsync(request.PlayerId, cancellationToken);
            var displayName = profile?.DisplayName ?? "Host";
            var resumeSettings = new LobbySettings(
                Name: $"Resume: {meta.DisplayName}",
                Visibility: LobbyVisibility.FriendsOrInvite,
                MaxPlayers: Math.Max(1, loaded.State.Party.Active.Count),
                SceneId: loaded.State.CurrentSceneId,
                WorldCreation: new WorldCreationSettings(
                    CampaignId: meta.CampaignId ?? campaignPack?.Id,
                    ModPackIds: requestedMods,
                    WorldName: meta.WorldName,
                    WorldgenThemeId: meta.WorldgenThemeId,
                    WorldSeed: meta.WorldSeed,
                    WorldgenPresetId: meta.WorldgenPresetId),
                ResumeSaveId: request.SaveId);
            var lobbyResult = this.Lobbies.CreateLobby(request.PlayerId, displayName, resumeSettings);
            if (!lobbyResult.Success || lobbyResult.Lobby is null)
            {
                return new SaveFailedEvent { Code = lobbyResult.ErrorCode ?? "lobby_error", Message = lobbyResult.Error ?? "Could not create Resume Lobby." };
            }

            return new LobbyStateUpdatedEvent { Lobby = this.ToMessage(lobbyResult.Lobby, request.PlayerId) };
        }

        // Solo direct-resume: register restored session immediately.
        SessionWorldRuntime? loadedProceduralRuntime = null;
        if (loaded.State.ProceduralWorld is { } loadedProcedural)
        {
            var themeId = string.IsNullOrWhiteSpace(loadedProcedural.ThemeId)
                ? campaignPack?.Manifest.Campaign?.WorldgenThemeIds?.FirstOrDefault()
                : loadedProcedural.ThemeId;
            if (string.IsNullOrWhiteSpace(themeId) || !effectiveContent.WorldgenThemes.ContainsKey(themeId))
            {
                themeId = campaignPack?.Manifest.Campaign?.WorldgenThemeIds?.FirstOrDefault(id => effectiveContent.WorldgenThemes.ContainsKey(id))
                    ?? effectiveContent.WorldgenThemes.Keys.OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault();
            }

            if (!string.IsNullOrWhiteSpace(themeId) && effectiveContent.WorldgenThemes.ContainsKey(themeId))
            {
                var loadedNameRegistry = new NameUniquenessRegistry(loaded.State.WorldRuntime?.NameUniqueness);
                var map = OverlandGenerator.Generate(
                    loadedProcedural.WorldSeed,
                    effectiveContent,
                    themeId,
                    loadedProcedural.GenerationOptions,
                    loadedProcedural.PresetId,
                    meta.WorldName,
                    loadedNameRegistry);
                if (!string.IsNullOrWhiteSpace(loadedProcedural.StartingSiteId) &&
                    map.Sites.TryGetValue(loadedProcedural.StartingSiteId, out var savedChosenStart) &&
                    savedChosenStart.IsSettlement)
                {
                    map = map.WithStartingSite(savedChosenStart.SiteId);
                }

                var civics = CivicsGenerator.GenerateWorldCivics(loadedProcedural.WorldSeed, map, effectiveContent, loadedNameRegistry);
                loadedProceduralRuntime = SessionWorldRuntime.CreateForProceduralWorld(effectiveContent, civics, loadedNameRegistry);
                loadedProceduralRuntime.SetOverlandMap(map);
                loadedProceduralRuntime.ImportState(loaded.State.WorldRuntime);
                RestoreRealizedProceduralSettlements(loaded.State, map, effectiveContent, loadedProceduralRuntime);
                effectiveContent = RebuildCurrentProceduralScene(loaded.State, map, effectiveContent, loadedProceduralRuntime);
            }
        }

        var restoredRuntime = loadedProceduralRuntime;
        if (restoredRuntime is null)
        {
            restoredRuntime = SessionWorldRuntime.Create(effectiveContent);
            restoredRuntime.ImportState(loaded.State.WorldRuntime);
        }

        var restoredSession = new GameSession(
            Guid.NewGuid(),
            loaded.State,
            this.saveManager,
            request.SaveId,
            meta.DisplayName,
            autosaveInterval: this.AutoSaveInterval,
            contentFingerprint: fingerprint)
        {
            EffectiveContent = effectiveContent,
            CampaignId = meta.CampaignId ?? campaignPack?.Id,
            CampaignVersion = campaignPack?.Version ?? meta.CampaignVersion,
            CampaignHash = campaignPack?.ComputedHash ?? meta.CampaignHash,
            ModPackIds = requestedMods,
            WorldgenThemeId = meta.WorldgenThemeId,
            WorldSeed = meta.WorldSeed,
            WorldgenPresetId = meta.WorldgenPresetId,
            WorldName = meta.WorldName,
            HostPlayerId = meta.HostPlayerId,
            MilestoneLeveling = meta.MilestoneLeveling,
        };
        this.sessionWorlds[restoredSession.State.GameId] = restoredRuntime;
        this.RestorePendingTravel(loaded.State);
        this.AttachRuntimePersistence(restoredSession);
        this.RecordSessionVaultProvenanceAsync(restoredSession, logLink: false).GetAwaiter().GetResult();

        if (modsChanged)
        {
            _ = await restoredSession.SaveAsync(cancellationToken: cancellationToken);
        }

        // Replace any prior in-memory session sharing the same GameId so lookups are deterministic.
        foreach (var stale in this.sessions.Where(kvp => kvp.Value.State.GameId == restoredSession.State.GameId).Select(kvp => kvp.Key).ToArray())
        {
            this.sessions.TryRemove(stale, out _);
        }

        this.sessions[restoredSession.SessionId] = restoredSession;
        this.sessionParticipants[restoredSession.State.GameId] = new ConcurrentDictionary<Guid, SessionParticipantRole>(
            new[] { new KeyValuePair<Guid, SessionParticipantRole>(request.PlayerId, SessionParticipantRole.Player) });
        return new GameRestoredEvent
        {
            GameId = restoredSession.State.GameId,
            SaveId = request.SaveId,
            ElapsedSeconds = restoredSession.State.Clock.ElapsedSeconds,
            SceneId = restoredSession.State.CurrentSceneId,
            Recovered = loaded.Recovered,
            Warnings = warnings.ToArray(),
        };
    }

    private async Task<object> HandleDeleteSaveAsync(DeleteSaveRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SaveId))
        {
            return new SaveFailedEvent { Code = "invalid_save_id", Message = "SaveId is required." };
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var meta = saves.FirstOrDefault(save => string.Equals(save.SaveId, request.SaveId, StringComparison.OrdinalIgnoreCase));
        if (meta is null)
        {
            return new SaveFailedEvent { Code = "not_found", Message = $"Save slot '{request.SaveId}' was not found." };
        }

        if (!meta.HostPlayerId.HasValue || meta.HostPlayerId.Value != request.PlayerId)
        {
            return new SaveFailedEvent { Code = "not_owner", Message = "That save slot belongs to another profile." };
        }

        if (this.IsSaveInUse(request.SaveId))
        {
            return new SaveFailedEvent { Code = "save_in_use", Message = "That save slot is currently in use by a live session." };
        }

        var deleted = await this.saveManager.DeleteSaveAsync(request.SaveId, cancellationToken);
        if (!deleted)
        {
            return new SaveFailedEvent { Code = "not_found", Message = $"Save slot '{request.SaveId}' was not found." };
        }

        await this.CleanupOrphanedVaultBranchesAsync(cancellationToken);
        return await this.HandleListSavesAsync(new ListSavesRequest { PlayerId = request.PlayerId }, cancellationToken);
    }

    private async Task<object> HandleListOrphanedSavesAsync(ListOrphanedSavesRequest request, CancellationToken cancellationToken)
    {
        _ = request;
        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var orphaned = saves.Where(save => !save.HostPlayerId.HasValue && !this.IsSaveInUse(save.SaveId)).ToArray();
        long totalBytes = 0;
        foreach (var save in orphaned)
        {
            var path = Path.Combine(this.saveManager.SavesDirectory, $"{save.SaveId}.db");
            if (File.Exists(path))
            {
                totalBytes += new FileInfo(path).Length;
            }
        }

        return new OrphanedSavesResponse
        {
            Files = orphaned.Select(save => $"{save.SaveId}.db").ToArray(),
            TotalBytes = totalBytes,
            SavesDirectory = this.saveManager.SavesDirectory,
        };
    }

    private async Task<object> HandleDeleteOrphanedSavesAsync(DeleteOrphanedSavesRequest request, CancellationToken cancellationToken)
    {
        if (!request.Confirm)
        {
            return new SaveFailedEvent { Code = "confirmation_required", Message = "Explicit confirmation is required to delete legacy/orphaned saves." };
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var deleted = 0;
        foreach (var save in saves.Where(save => !save.HostPlayerId.HasValue && !this.IsSaveInUse(save.SaveId)))
        {
            if (await this.saveManager.DeleteSaveAsync(save.SaveId, cancellationToken))
            {
                deleted++;
            }
        }

        if (deleted > 0)
        {
            await this.CleanupOrphanedVaultBranchesAsync(cancellationToken);
        }

        var owned = await this.BuildOwnedSaveSlotsAsync(request.PlayerId, cancellationToken);
        return new SaveSlotOperationResponse
        {
            Success = true,
            Message = deleted == 0 ? "No legacy/orphaned saves were found to remove." : $"Removed {deleted} legacy/orphaned save file(s).",
            Saves = owned,
        };
    }

    private async Task<object> HandleRenameSaveAsync(RenameSaveRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SaveId))
        {
            return new SaveFailedEvent { Code = "invalid_save_id", Message = "SaveId is required." };
        }

        var displayName = (request.DisplayName ?? string.Empty).Trim();
        if (displayName.Length == 0 || displayName.Length > 80)
        {
            return new SaveFailedEvent { Code = "invalid_display_name", Message = "Save display name must be between 1 and 80 characters." };
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var meta = saves.FirstOrDefault(save => string.Equals(save.SaveId, request.SaveId, StringComparison.OrdinalIgnoreCase));
        if (meta is null)
        {
            return new SaveFailedEvent { Code = "not_found", Message = $"Save slot '{request.SaveId}' was not found." };
        }

        if (!meta.HostPlayerId.HasValue || meta.HostPlayerId.Value != request.PlayerId)
        {
            return new SaveFailedEvent { Code = "not_owner", Message = "That save slot belongs to another profile." };
        }

        if (!await this.saveManager.RenameSaveAsync(meta.SaveId, displayName, cancellationToken))
        {
            return new SaveFailedEvent { Code = "io_error", Message = "Could not rename the save slot." };
        }

        foreach (var session in this.sessions.Values.Where(session => string.Equals(session.SaveId, meta.SaveId, StringComparison.OrdinalIgnoreCase)))
        {
            session.SetActiveDisplayName(displayName);
        }

        var owned = await this.BuildOwnedSaveSlotsAsync(request.PlayerId, cancellationToken);
        var updated = owned.FirstOrDefault(slot => string.Equals(slot.SaveId, meta.SaveId, StringComparison.OrdinalIgnoreCase));
        return new SaveSlotOperationResponse
        {
            Success = true,
            Message = $"Renamed save to '{displayName}'.",
            Slot = updated,
            Saves = owned,
        };
    }

    private async Task<object> HandleTagSaveAsync(TagSaveRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SaveId))
        {
            return new SaveFailedEvent { Code = "invalid_save_id", Message = "SaveId is required." };
        }

        var tag = (request.Tag ?? string.Empty).Trim();
        if (tag.Length > 32)
        {
            return new SaveFailedEvent { Code = "invalid_tag", Message = "Save tag must be 32 characters or fewer." };
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var meta = saves.FirstOrDefault(save => string.Equals(save.SaveId, request.SaveId, StringComparison.OrdinalIgnoreCase));
        if (meta is null)
        {
            return new SaveFailedEvent { Code = "not_found", Message = $"Save slot '{request.SaveId}' was not found." };
        }

        if (!meta.HostPlayerId.HasValue || meta.HostPlayerId.Value != request.PlayerId)
        {
            return new SaveFailedEvent { Code = "not_owner", Message = "That save slot belongs to another profile." };
        }

        var normalizedTag = tag.Length == 0 ? null : tag;
        if (!await this.saveManager.SetSaveTagAsync(meta.SaveId, normalizedTag, cancellationToken))
        {
            return new SaveFailedEvent { Code = "io_error", Message = "Could not update the save tag." };
        }

        var owned = await this.BuildOwnedSaveSlotsAsync(request.PlayerId, cancellationToken);
        var updated = owned.FirstOrDefault(slot => string.Equals(slot.SaveId, meta.SaveId, StringComparison.OrdinalIgnoreCase));
        return new SaveSlotOperationResponse
        {
            Success = true,
            Message = normalizedTag is null ? "Cleared save tag." : $"Tagged save as '{normalizedTag}'.",
            Slot = updated,
            Saves = owned,
        };
    }

    private async Task<object> HandleDuplicateSaveAsync(DuplicateSaveRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SaveId))
        {
            return new SaveFailedEvent { Code = "invalid_save_id", Message = "SaveId is required." };
        }

        var saves = await this.saveManager.ListSavesAsync(cancellationToken);
        var meta = saves.FirstOrDefault(save => string.Equals(save.SaveId, request.SaveId, StringComparison.OrdinalIgnoreCase));
        if (meta is null)
        {
            return new SaveFailedEvent { Code = "not_found", Message = $"Save slot '{request.SaveId}' was not found." };
        }

        if (!meta.HostPlayerId.HasValue || meta.HostPlayerId.Value != request.PlayerId)
        {
            return new SaveFailedEvent { Code = "not_owner", Message = "That save slot belongs to another profile." };
        }

        if (this.IsSaveInUse(meta.SaveId))
        {
            return new SaveFailedEvent { Code = "save_in_use", Message = "That save slot is currently in use by a live session." };
        }

        if (meta.Corrupt)
        {
            return new SaveFailedEvent { Code = "corrupt", Message = "Corrupt save slots cannot be duplicated." };
        }

        var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? this.BuildCopyDisplayName(meta.DisplayName)
            : request.DisplayName.Trim();
        if (displayName.Length == 0 || displayName.Length > 80)
        {
            return new SaveFailedEvent { Code = "invalid_display_name", Message = "Save display name must be between 1 and 80 characters." };
        }

        var existingIds = saves.Select(save => save.SaveId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targetSaveId = this.GenerateCopySaveSlotId(displayName, existingIds);
        var duplicate = await this.saveManager.DuplicateSaveAsync(meta.SaveId, targetSaveId, displayName, cancellationToken);
        if (!duplicate.Success || duplicate.Metadata is null)
        {
            return new SaveFailedEvent
            {
                Code = duplicate.Code == SaveErrorCode.NotFound ? "not_found" : duplicate.Code.ToString().ToLowerInvariant(),
                Message = duplicate.Error ?? "Could not duplicate the save slot.",
            };
        }

        var owned = await this.BuildOwnedSaveSlotsAsync(request.PlayerId, cancellationToken);
        var copied = owned.FirstOrDefault(slot => string.Equals(slot.SaveId, targetSaveId, StringComparison.OrdinalIgnoreCase));
        return new SaveSlotOperationResponse
        {
            Success = true,
            Message = $"Duplicated '{meta.DisplayName}' as '{displayName}'.",
            Slot = copied,
            Saves = owned,
        };
    }

    private string BuildCopyDisplayName(string sourceDisplayName)
    {
        var trimmed = string.IsNullOrWhiteSpace(sourceDisplayName) ? "Save" : sourceDisplayName.Trim();
        const string prefix = "Copy of ";
        var maxSourceLength = 80 - prefix.Length;
        if (trimmed.Length > maxSourceLength)
        {
            trimmed = trimmed[..maxSourceLength];
        }

        return prefix + trimmed;
    }

    private string GenerateCopySaveSlotId(string displayName, IReadOnlySet<string> existingIds)
    {
        var slugBuilder = new System.Text.StringBuilder();
        foreach (var character in displayName.Trim().ToLowerInvariant())
        {
            if (character is >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-')
            {
                slugBuilder.Append(character);
            }
            else if (slugBuilder.Length > 0 && slugBuilder[^1] != '-')
            {
                slugBuilder.Append('-');
            }
        }

        var slug = slugBuilder.ToString().Trim('-', '.', '_');
        if (slug.Length == 0)
        {
            slug = "save";
        }

        if (slug.Length > 32)
        {
            slug = slug[..32].Trim('-', '.', '_');
        }

        for (var attempt = 0; attempt < 10; attempt++)
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            var unique = Guid.NewGuid().ToString("N")[..6];
            var candidate = $"{slug}-{stamp}-{unique}";
            if (!existingIds.Contains(candidate))
            {
                return candidate;
            }
        }

        return Guid.NewGuid().ToString("N");
    }

    private GameSession? CreateResumedSessionFromLobby(LobbyState lobby)
    {
        var saveId = lobby.Settings.ResumeSaveId;
        if (string.IsNullOrWhiteSpace(saveId))
        {
            return null;
        }

        var worldCreation = lobby.Settings.EffectiveWorldCreation;
        var modPackIds = worldCreation.ModPackIds ?? Array.Empty<string>();
        var effectiveContent = this.Content;
        PackDescriptor? campaignPack = null;
        string fingerprint = this.Content.Version.Hash;
        if (this.PackRegistry.Packs.Count > 0)
        {
            var composed = this.PackRegistry.ResolveAndCompose(
                worldCreation.CampaignId ?? CoreProtectedContent.DefaultCampaignId,
                modPackIds,
                validateDomainRules: false);
            if (!composed.Success || composed.Content is null)
            {
                return null;
            }

            effectiveContent = composed.Content;
            campaignPack = composed.AppliedPacks.FirstOrDefault(p => p.Kind == PackKind.Campaign);
            fingerprint = composed.LoadOrderFingerprint ?? effectiveContent.Version.Hash;
        }

        if (this.IsSaveInUse(saveId))
        {
            return null;
        }

        var lobbyHostId = lobby.Members.FirstOrDefault(m => m.IsHost)?.PlayerId;
        var loaded = this.saveManager.LoadAsync(saveId, effectiveContent).GetAwaiter().GetResult();
        if (!loaded.Success || loaded.State is null || !lobbyHostId.HasValue || loaded.Metadata?.HostPlayerId != lobbyHostId)
        {
            return null;
        }

        SessionWorldRuntime? proceduralRuntime = null;
        if (loaded.State.ProceduralWorld is { } procedural)
        {
            var themeId = string.IsNullOrWhiteSpace(procedural.ThemeId)
                ? campaignPack?.Manifest.Campaign?.WorldgenThemeIds?.FirstOrDefault()
                : procedural.ThemeId;
            if (string.IsNullOrWhiteSpace(themeId) || !effectiveContent.WorldgenThemes.ContainsKey(themeId))
            {
                themeId = campaignPack?.Manifest.Campaign?.WorldgenThemeIds?.FirstOrDefault(id => effectiveContent.WorldgenThemes.ContainsKey(id))
                    ?? effectiveContent.WorldgenThemes.Keys.OrderBy(key => key, StringComparer.Ordinal).FirstOrDefault();
            }

            if (string.IsNullOrWhiteSpace(themeId) || !effectiveContent.WorldgenThemes.ContainsKey(themeId))
            {
                return null;
            }

            var worldName = loaded.Metadata?.WorldName ?? worldCreation.WorldName;
            var loadedNameRegistry = new NameUniquenessRegistry(loaded.State.WorldRuntime?.NameUniqueness);
            var map = OverlandGenerator.Generate(
                procedural.WorldSeed,
                effectiveContent,
                themeId,
                procedural.GenerationOptions,
                procedural.PresetId,
                worldName,
                loadedNameRegistry);
            if (!string.IsNullOrWhiteSpace(procedural.StartingSiteId) &&
                map.Sites.TryGetValue(procedural.StartingSiteId, out var resumeChosenStart) &&
                resumeChosenStart.IsSettlement)
            {
                map = map.WithStartingSite(resumeChosenStart.SiteId);
            }

            var civics = CivicsGenerator.GenerateWorldCivics(procedural.WorldSeed, map, effectiveContent, loadedNameRegistry);
            proceduralRuntime = SessionWorldRuntime.CreateForProceduralWorld(effectiveContent, civics, loadedNameRegistry);
            proceduralRuntime.SetOverlandMap(map);
            proceduralRuntime.ImportState(loaded.State.WorldRuntime);
            RestoreRealizedProceduralSettlements(loaded.State, map, effectiveContent, proceduralRuntime);
            effectiveContent = RebuildCurrentProceduralScene(loaded.State, map, effectiveContent, proceduralRuntime);
            this.sessionWorlds[loaded.State.GameId] = proceduralRuntime;
        }

        if (proceduralRuntime is null)
        {
            proceduralRuntime = SessionWorldRuntime.Create(effectiveContent);
            proceduralRuntime.ImportState(loaded.State.WorldRuntime);
            this.sessionWorlds[loaded.State.GameId] = proceduralRuntime;
        }

        var hostPlayerId = lobby.Members.FirstOrDefault(m => m.IsHost)?.PlayerId;
        var session = new GameSession(
            Guid.NewGuid(),
            loaded.State,
            this.saveManager,
            saveId,
            loaded.Metadata?.DisplayName ?? lobby.Settings.Name,
            autosaveInterval: this.AutoSaveInterval,
            contentFingerprint: fingerprint)
        {
            EffectiveContent = effectiveContent,
            CampaignId = loaded.Metadata?.CampaignId ?? worldCreation.CampaignId ?? campaignPack?.Id,
            CampaignVersion = campaignPack?.Version,
            CampaignHash = campaignPack?.ComputedHash,
            ModPackIds = (loaded.Metadata?.ModPackIds ?? modPackIds).ToArray(),
            WorldgenThemeId = loaded.Metadata?.WorldgenThemeId ?? loaded.State.ProceduralWorld?.ThemeId ?? worldCreation.WorldgenThemeId,
            WorldSeed = loaded.Metadata?.WorldSeed ?? loaded.State.ProceduralWorld?.WorldSeed ?? worldCreation.WorldSeed,
            WorldgenPresetId = loaded.Metadata?.WorldgenPresetId ?? loaded.State.ProceduralWorld?.PresetId ?? worldCreation.WorldgenPresetId,
            WorldName = loaded.Metadata?.WorldName ?? worldCreation.WorldName,
            HostPlayerId = hostPlayerId,
            MilestoneLeveling = lobby.Settings.MilestoneLeveling || loaded.Metadata?.MilestoneLeveling == true,
            MulticlassingEnabled = lobby.Settings.MulticlassingEnabled,
            EncumbranceVariant = lobby.Settings.EncumbranceVariant,
            WeightlessCoins = lobby.Settings.WeightlessCoins,
        };
        this.RestorePendingTravel(loaded.State);
        this.AttachRuntimePersistence(session);
        this.RecordSessionVaultProvenanceAsync(session, logLink: false).GetAwaiter().GetResult();
        this.sessions[session.SessionId] = session;
        this.RegisterLobbyParticipants(session.State.GameId, lobby);
        return session;
    }

    private static GameContent RebuildCurrentProceduralScene(
        GameState state,
        OverlandMap map,
        GameContent content,
        SessionWorldRuntime runtime)
    {
        var sceneId = state.CurrentSceneId;
        if (string.IsNullOrWhiteSpace(sceneId))
        {
            return content;
        }

        if (sceneId.StartsWith("scene-", StringComparison.OrdinalIgnoreCase))
        {
            var siteId = sceneId["scene-".Length..];
            if (map.Sites.TryGetValue(siteId, out var site))
            {
                var naming = runtime.CreateNamingContext(content);
                var settlement = SettlementGenerator.GenerateForSite(map, site, content, naming).Value;
                _ = runtime.GetOrGenerateSettlementCivics(site, content, site.IsStartingSite);
                _ = runtime.GetOrGenerateSettlementPopulace(site, map, content, site.IsStartingSite, settlement);
                return WithGeneratedScenes(content, settlement.Scene);
            }
        }

        if (map.Sites.TryGetValue(sceneId, out var adventureSite))
        {
            var generated = DungeonGenerator.GenerateForSite(map, adventureSite, content).Value;
            return WithGeneratedScenes(content, generated.Scene);
        }

        if (sceneId.StartsWith("wilderness-", StringComparison.OrdinalIgnoreCase))
        {
            var parts = sceneId["wilderness-".Length..].Split('-');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], out var x) &&
                int.TryParse(parts[1], out var y) &&
                map.InBounds(x, y) &&
                map.GetTile(x, y).IsPassableOnFoot)
            {
                var dropIn = OverlandTravelRules.GenerateWildernessDropIn(map, content, x, y);
                return WithGeneratedScenes(content, dropIn.Scene);
            }
        }

        return content;
    }

    /// <summary>Gets the attached session world runtime for a game when one exists.</summary>
    /// <param name="gameId">Game session id.</param>
    /// <returns>World runtime, or null when not initialized/loaded.</returns>
    public SessionWorldRuntime? TryGetWorldRuntime(Guid gameId)
        => this.sessionWorlds.TryGetValue(gameId, out var runtime) ? runtime : null;

    private SessionWorldRuntime GetWorldRuntime(Guid gameId, GameContent content)
        => this.sessionWorlds.GetOrAdd(gameId, _ => SessionWorldRuntime.Create(content));

    private bool IsTutorialCampaignSession(Guid gameId)
    {
        var session = this.sessions.Values.FirstOrDefault(candidate => candidate.State.GameId == gameId);
        if (session?.CampaignId is not { Length: > 0 } campaignId)
        {
            return false;
        }

        var pack = this.PackRegistry.GetPack(campaignId);
        return pack?.Manifest.Campaign?.Tags?.Any(tag => string.Equals(tag, "tutorial", StringComparison.OrdinalIgnoreCase)) == true;
    }

    private async Task<object> HandleSyncVaultCharacterAsync(SyncVaultCharacterRequest request, CancellationToken cancellationToken)
    {
        var session = this.sessions.Values.FirstOrDefault(candidate =>
            candidate.State.Characters.Values.Any(character =>
                character.OwnerId == request.PlayerId &&
                character.VaultCharacterId == request.VaultCharacterId));
        if (session is null)
        {
            return new LobbyErrorEvent
            {
                Code = "vault_character_not_linked",
                Message = "No active campaign character is linked to that vault character.",
            };
        }

        var character = session.State.Characters.Values.First(candidate =>
            candidate.OwnerId == request.PlayerId &&
            candidate.VaultCharacterId == request.VaultCharacterId);
        var baseVersion = request.BaseVersion > 0 ? request.BaseVersion : character.VaultBaseVersion ?? 1;
        VaultOperationResult sync;
        try
        {
            sync = await this.Vault.SyncFromCampaignAsync(
                request.PlayerId,
                request.VaultCharacterId,
                character,
                baseVersion,
                this.BuildVaultProvenance(session),
                cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return new LobbyErrorEvent { Code = "io", Message = ex.Message };
        }

        if (!sync.Success)
        {
            return new LobbyErrorEvent
            {
                Code = sync.Code.ToString().ToLowerInvariant(),
                Message = sync.Error ?? "Vault sync failed.",
            };
        }

        var updated = character with
        {
            VaultCharacterId = sync.BranchCreated && sync.Summary is not null
                ? sync.Summary.VaultCharacterId
                : request.VaultCharacterId,
            VaultBaseVersion = sync.Version ?? sync.Summary?.CurrentVersion ?? baseVersion,
        };
        var state = session.State;
        var characters = new Dictionary<Guid, Character>(state.Characters) { [character.Id] = updated };
        session.SetState(state with { Characters = characters }, markDirty: false);
        var contentFingerprint = session.EffectiveContent?.Version.Hash ?? this.Content.Version.Hash;
        var signature = Convert.ToHexString(SHA256.HashData(SaveCodec.SerializeCharacter(
            character with { VaultCharacterId = null, VaultBaseVersion = null },
            contentFingerprint)));
        this.vaultSyncSignatures[(state.GameId, character.Id)] = new VaultSyncCacheEntry(
            signature,
            updated.VaultCharacterId ?? request.VaultCharacterId,
            updated.VaultBaseVersion ?? baseVersion);

        if (sync.BranchCreated)
        {
            var branchNotice = $"{character.Name}'s vault progress was saved as a new branch ({sync.Summary?.Name ?? character.Name}).";
            this.AppendSessionLog(state.GameId, branchNotice);
        }

        return new VaultCharacterSyncedEvent
        {
            VaultCharacterId = request.VaultCharacterId,
            ResultVaultCharacterId = updated.VaultCharacterId ?? request.VaultCharacterId,
            Version = updated.VaultBaseVersion ?? baseVersion,
            BranchCreated = sync.BranchCreated,
        };
    }

    private async Task SyncSessionVaultCharactersAsync(GameSession session, CancellationToken cancellationToken = default)
    {
        Guid gameId;
        try
        {
            gameId = session.State.GameId;
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        var gate = this.vaultSyncLocks.GetOrAdd(gameId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            await this.SyncSessionVaultCharactersCoreAsync(session, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task SyncSessionVaultCharactersCoreAsync(GameSession session, CancellationToken cancellationToken)
    {
        GameState stateSnapshot;
        try
        {
            stateSnapshot = session.State;
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        var updatedState = await this.SyncVaultCharactersStateCoreAsync(session, stateSnapshot, cancellationToken);
        if (ReferenceEquals(updatedState, stateSnapshot))
        {
            return;
        }

        this.ApplyVaultLinkUpdatesToSession(session, stateSnapshot, updatedState);
    }

    private sealed record VaultSyncCacheEntry(string Signature, Guid VaultCharacterId, int VaultBaseVersion);

    private async Task<GameState> SyncVaultCharactersForPreSaveAsync(
        GameSession session,
        GameState state,
        CancellationToken cancellationToken)
    {
        var gate = this.vaultSyncLocks.GetOrAdd(state.GameId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            IReadOnlyDictionary<Guid, Character>? currentCharacters = null;
            try
            {
                currentCharacters = session.State.Characters;
            }
            catch (ObjectDisposedException)
            {
            }

            var updatedState = await this.SyncVaultCharactersStateCoreAsync(session, state, cancellationToken, currentCharacters);
            if (!ReferenceEquals(updatedState, state))
            {
                this.ApplyVaultLinkUpdatesToSession(session, state, updatedState);
            }

            return updatedState;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<GameState> SyncVaultCharactersStateCoreAsync(
        GameSession session,
        GameState stateSnapshot,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<Guid, Character>? currentCharacters = null)
    {
        var snapshot = stateSnapshot.Characters;
        var updatedCharacters = new Dictionary<Guid, Character>(snapshot);
        var changed = false;
        var contentFingerprint = session.EffectiveContent?.Version.Hash ?? this.Content.Version.Hash;
        var provenance = this.BuildVaultProvenance(session);
        foreach (var character in snapshot.Values)
        {
            if (character.VaultCharacterId is not { } vaultCharacterId)
            {
                continue;
            }

            var signature = Convert.ToHexString(SHA256.HashData(SaveCodec.SerializeCharacter(
                character with { VaultCharacterId = null, VaultBaseVersion = null },
                contentFingerprint)));
            if (currentCharacters is not null &&
                currentCharacters.TryGetValue(character.Id, out var currentCharacter))
            {
                var currentSignature = Convert.ToHexString(SHA256.HashData(SaveCodec.SerializeCharacter(
                    currentCharacter with { VaultCharacterId = null, VaultBaseVersion = null },
                    contentFingerprint)));
                if (!string.Equals(currentSignature, signature, StringComparison.Ordinal))
                {
                    // Pending snapshot is older than the live session state (for example a pre-combat
                    // checkpoint). Do not sync stale content back to the vault or create a divergence branch.
                    continue;
                }
            }
            var signatureKey = (stateSnapshot.GameId, character.Id);
            if (this.vaultSyncSignatures.TryGetValue(signatureKey, out var cached) &&
                string.Equals(cached.Signature, signature, StringComparison.Ordinal))
            {
                if (character.VaultCharacterId != cached.VaultCharacterId ||
                    character.VaultBaseVersion != cached.VaultBaseVersion)
                {
                    updatedCharacters[character.Id] = character with
                    {
                        VaultCharacterId = cached.VaultCharacterId,
                        VaultBaseVersion = cached.VaultBaseVersion,
                    };
                    changed = true;
                }

                continue;
            }

            var baseVersion = character.VaultBaseVersion ?? 1;
            VaultOperationResult sync;
            try
            {
                sync = await this.Vault.SyncFromCampaignAsync(
                    character.OwnerId,
                    vaultCharacterId,
                    character,
                    baseVersion,
                    provenance,
                    cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                this.AppendSessionLog(stateSnapshot.GameId, $"Vault sync failed for {character.Name}: {ex.Message}. Progress remains in the campaign save and will retry at the next checkpoint.");
                continue;
            }

            if (!sync.Success)
            {
                if (sync.Code == VaultErrorCode.NotFound)
                {
                    updatedCharacters[character.Id] = character with { VaultCharacterId = null, VaultBaseVersion = null };
                    changed = true;
                    this.vaultSyncSignatures.TryRemove(signatureKey, out _);
                    this.AppendSessionLog(
                        stateSnapshot.GameId,
                        $"Vault character for {character.Name} no longer exists; the campaign copy is now standalone.");
                    continue;
                }

                this.AppendSessionLog(stateSnapshot.GameId, $"Vault sync failed for {character.Name}: {sync.Error ?? "unknown error"}. Progress remains in the campaign save and will retry at the next checkpoint.");
                continue;
            }

            var updated = character with
            {
                VaultCharacterId = sync.BranchCreated && sync.Summary is not null ? sync.Summary.VaultCharacterId : vaultCharacterId,
                VaultBaseVersion = sync.Version ?? sync.Summary?.CurrentVersion ?? baseVersion,
            };
            this.vaultSyncSignatures[signatureKey] = new VaultSyncCacheEntry(
                signature,
                updated.VaultCharacterId!.Value,
                updated.VaultBaseVersion!.Value);
            if (updated.VaultCharacterId != character.VaultCharacterId || updated.VaultBaseVersion != character.VaultBaseVersion)
            {
                updatedCharacters[character.Id] = updated;
                changed = true;
            }

            if (sync.BranchCreated)
            {
                this.AppendSessionLog(stateSnapshot.GameId, $"{character.Name}'s vault progress was saved as a new branch ({sync.Summary?.Name ?? character.Name}).");
            }
        }

        return changed ? stateSnapshot with { Characters = updatedCharacters } : stateSnapshot;
    }

    private void ApplyVaultLinkUpdatesToSession(GameSession session, GameState snapshotState, GameState updatedState)
    {
        try
        {
            var latest = session.State;
            var latestCharacters = new Dictionary<Guid, Character>(latest.Characters);
            foreach (var (characterId, updated) in updatedState.Characters)
            {
                if (snapshotState.Characters.TryGetValue(characterId, out var before) &&
                    latestCharacters.TryGetValue(characterId, out var current) &&
                    string.Equals(current.Name, before.Name, StringComparison.Ordinal) &&
                    current.VaultCharacterId == before.VaultCharacterId &&
                    current.VaultBaseVersion == before.VaultBaseVersion)
                {
                    latestCharacters[characterId] = current with
                    {
                        VaultCharacterId = updated.VaultCharacterId,
                        VaultBaseVersion = updated.VaultBaseVersion,
                    };
                }
            }

            session.SetState(latest with { Characters = latestCharacters }, markDirty: false);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void AttachSessionEvents(GameSession session)
    {
        if (!this.sessionEventsWired.TryAdd(session.SessionId, 0))
        {
            return;
        }

        session.AutoSaveStarted += evt => this.SessionEventProduced?.Invoke(session.State.GameId, evt);
        session.AutoSaveCompleted += evt => this.SessionEventProduced?.Invoke(session.State.GameId, evt);
        session.AutoSaveFailed += evt => this.SessionEventProduced?.Invoke(session.State.GameId, evt);
    }

    private void AttachRuntimePersistence(GameSession session)
    {
        this.AttachSessionEvents(session);
        session.Autosave.PrepareAutoSaveAsync = async (state, metadata, cancellationToken) =>
        {
            try
            {
                var preparedState = await this.SyncVaultCharactersForPreSaveAsync(session, state, cancellationToken);
                var preparedMetadata = metadata with
                {
                    LinkedVaultCharacterIds = CollectLinkedVaultCharacterIds(preparedState),
                };
                return new PreparedSave(preparedState, preparedMetadata);
            }
            catch (Exception)
            {
                return new PreparedSave(state, metadata);
            }
        };
        session.Autosave.AutosaveFinished += (result, meta) =>
        {
            if (result.Success)
            {
                _ = this.SyncSessionVaultCharactersAsync(session);
            }
        };
        session.StateSnapshotDecorator = state =>
        {
            var content = session.EffectiveContent ?? this.Content;
            var runtime = this.GetWorldRuntime(state.GameId, content);
            var persistedState = this.CaptureSceneMutationForState(state, runtime);
            var snapshot = runtime.ExportState();
            if (this.pendingOverlandTravel.TryGetValue(state.GameId, out var pending))
            {
                snapshot = snapshot with
                {
                    PendingTravel = new PendingTravelSnapshot(
                        pending.TargetSiteId,
                        pending.TargetX,
                        pending.TargetY,
                        pending.Pace,
                        pending.EncounterSceneId,
                        pending.DestinationLabel),
                };
            }

            return persistedState with { WorldRuntime = snapshot };
        };
    }

    private void RestorePendingTravel(GameState state)
    {
        if (state.WorldRuntime?.PendingTravel is { } pending)
        {
            this.pendingOverlandTravel[state.GameId] = new PendingTravelState(
                pending.TargetSiteId,
                pending.TargetX,
                pending.TargetY,
                pending.Pace,
                pending.EncounterSceneId,
                pending.DestinationLabel);
        }
        else
        {
            this.pendingOverlandTravel.TryRemove(state.GameId, out _);
        }
    }

    private static void RestoreRealizedProceduralSettlements(
        GameState state,
        OverlandMap map,
        GameContent content,
        SessionWorldRuntime runtime)
    {
        if (state.ProceduralWorld is null)
        {
            return;
        }

        foreach (var record in state.ProceduralWorld.RealizedSites.Values.OrderBy(r => r.SiteId, StringComparer.Ordinal))
        {
            if (!map.Sites.TryGetValue(record.SiteId, out var site) || !site.IsSettlement)
            {
                continue;
            }

            var naming = runtime.CreateNamingContext(content);
            var settlement = SettlementGenerator.GenerateForSite(map, site, content, naming).Value;
            _ = runtime.GetOrGenerateSettlementCivics(site, content, site.IsStartingSite);
            if (site.IsStartingSite || record.RealizedAtSeconds > 0 || record.Mutated)
            {
                _ = runtime.GetOrGenerateSettlementPopulace(site, map, content, site.IsStartingSite, settlement);
            }
        }
    }

    private GameState CaptureSceneMutationForState(GameState state, SessionWorldRuntime world)
    {
        if (string.IsNullOrWhiteSpace(state.CurrentSceneId) || state.Exploration is null)
        {
            return state;
        }

        return world.CaptureSceneMutation(state.CurrentSceneId, state.Exploration)
            ? world.MarkSiteMutated(state, state.CurrentSceneId)
            : state;
    }

    /// <summary>
    /// Attaches an explicit runtime (for example a procedural-world runtime created with
    /// <see cref="SessionWorldRuntime.CreateForProceduralWorld"/>) to a running session.
    /// </summary>
    /// <param name="gameId">Game id.</param>
    /// <param name="runtime">Session world runtime.</param>
    public void AttachSessionWorldRuntime(Guid gameId, SessionWorldRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        this.sessionWorlds[gameId] = runtime;
    }

    private object HandleGetOverlandMap(GetOverlandMapRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(session.State.GameId, content);
        if (world.OverlandMap is null || session.State.ProceduralWorld is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        return new OverlandMapResponse
        {
            Overland = this.BuildOverlandSnapshot(session.State, content, world),
        };
    }

    private object HandleGetRunDiagnostics(GetRunDiagnosticsRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return new RunDiagnosticsResponse
            {
                Success = false,
                Code = "game_not_found",
                Message = "Game session was not found or you are not a member.",
            };
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        var isHost = session.HostPlayerId == request.PlayerId &&
            this.sessionParticipants.TryGetValue(state.GameId, out var participants) &&
            participants.TryGetValue(request.PlayerId, out var role) &&
            role == SessionParticipantRole.Player;
        var response = new RunDiagnosticsResponse
        {
            Success = true,
            Message = "Diagnostics ready.",
            IsHost = isHost,
            IsProceduralWorld = state.ProceduralWorld is not null,
            InCombat = state.ActiveCombat is not null,
            ViewMode = state.ProceduralWorld is not null && string.IsNullOrWhiteSpace(state.CurrentSceneId)
                ? GameViewMode.Overland
                : GameViewMode.LocalScene,
        };

        var map = world.OverlandMap;
        if (state.ProceduralWorld is { } procedural && map is not null)
        {
            var position = procedural.PartyOverlandPosition ?? new OverlandCoordinate(map.GetStartingSite().X, map.GetStartingSite().Y);
            response.WorldName = map.WorldName;
            response.ThemeId = map.PrimaryThemeId;
            response.PresetId = map.PresetId;
            response.GeneratorVersion = procedural.GeneratorVersion;
            response.Width = map.Width;
            response.Height = map.Height;
            response.TileMiles = map.TileMiles;
            response.PartyPosition = new OverlandCoordinateMessage { X = position.X, Y = position.Y };
            if (map.InBounds(position.X, position.Y))
            {
                var tile = map.GetTile(position.X, position.Y);
                response.TileBiomeId = tile.BiomeId;
                response.TileBiomeName = ResolveOverlandTileBiomeName(content, tile);
                response.TileDangerTier = tile.DangerTier;
                response.TileRoadKind = tile.Road.ToString();
                response.TileIsWater = tile.IsWater;
                response.TileHasRiver = tile.HasRiver;
                response.TileHasBridge = tile.HasBridge;
                response.TileElevation = tile.Elevation;
                response.RegionKey = NameGenerator.GetRegionKey(position.X, position.Y);
                var cultureId = world.CreateNamingContext(content).ResolveDominantCulture(position.X, position.Y);
                response.RegionCultureId = cultureId;
                if (!string.IsNullOrWhiteSpace(cultureId) &&
                    content.NameCultures.TryGetValue(cultureId, out var culture))
                {
                    response.RegionCultureName = culture.Name;
                }
            }

            var discoveredIds = procedural.RealizedSites.Values
                .Where(record => record.Discovered && map.Sites.ContainsKey(record.SiteId))
                .Select(record => record.SiteId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            response.RevealedTileCount = procedural.RevealedTiles.Distinct().Count();
            response.VisitedTileCount = procedural.VisitedTiles.Distinct().Count();
            response.DiscoveredSiteCount = discoveredIds.Count;
            response.KnownRouteCount = map.Routes.Count(route =>
                discoveredIds.Contains(route.FromSiteId) && discoveredIds.Contains(route.ToSiteId));
            if (isHost)
            {
                response.WorldSeed = map.WorldSeed;
                response.TotalSiteCount = map.Sites.Count;
                response.UndiscoveredSiteCount = map.Sites.Keys.Count(id => !discoveredIds.Contains(id));
                response.RealizedSiteCount = procedural.RealizedSites.Count;
            }
        }

        if (!string.IsNullOrWhiteSpace(state.CurrentSceneId) &&
            content.Scenes.TryGetValue(state.CurrentSceneId, out var scene))
        {
            response.CurrentSceneId = scene.Id;
            response.CurrentSceneName = scene.Name;
            response.SceneWidth = scene.Width;
            response.SceneHeight = scene.Height;
            response.SceneLayerCount = scene.Layers.Count;
            var controlledId = GetControlledCharacterId(state, request.PlayerId);
            var focusId = controlledId != Guid.Empty
                ? controlledId
                : state.Party.Active.FirstOrDefault()?.CharacterId ?? Guid.Empty;
            GridPosition? focusPosition = null;
            if (focusId != Guid.Empty)
            {
                if (state.ActiveCombat is not null && state.ActiveCombat.Combatants.TryGetValue(focusId, out var focusCombatant))
                {
                    focusPosition = focusCombatant.Position;
                }
                else if (state.Exploration is not null && state.Exploration.Positions.TryGetValue(focusId, out var explorationPosition))
                {
                    focusPosition = explorationPosition;
                }
            }

            var requestedZ = focusPosition?.Z ??
                state.Exploration?.Positions.Values.FirstOrDefault().Z ??
                (scene.Layers.Count > 0 ? scene.Layers[0].Z : 0);
            var layer = scene.GetLayer(requestedZ) ?? (scene.Layers.Count > 0 ? scene.Layers[0] : null);
            var activeZ = layer?.Z ?? requestedZ;
            response.ActiveZ = activeZ;
            response.ActiveElevationFeet = layer?.ElevationFeet ?? 0;
            response.ActiveCeilingHeightFeet = layer?.CeilingHeightFeet ?? 0;
            response.SceneDoorCount = scene.Doors.Count(door => door.Z == activeZ);
            response.SceneTrapCount = (scene.TrapPlacements ?? Array.Empty<SceneTrapPlacement>()).Count(trap => trap.Z == activeZ);
            response.SceneDetectedTrapCount = state.Exploration?.Traps.Values.Count(trap => trap.Detected) ?? 0;
            response.SceneLightCount = (scene.Lights ?? Array.Empty<SceneLight>()).Count(light => light.Z == activeZ);
            response.SceneConnectorCount = (scene.VerticalConnectors ?? Array.Empty<VerticalConnector>()).Count(connector =>
                connector.From.Z == activeZ || (connector.Bidirectional && connector.To.Z == activeZ));
            if (focusPosition is { } focus)
            {
                response.FocusX = focus.X;
                response.FocusY = focus.Y;
                response.FocusZ = focus.Z;
            }
        }

        var pending = this.BuildPendingTravelMessage(state.GameId);
        if (pending is not null)
        {
            response.PendingTravelLabel = !string.IsNullOrWhiteSpace(pending.DestinationLabel)
                ? pending.DestinationLabel
                : !string.IsNullOrWhiteSpace(pending.TargetSiteId)
                    ? pending.TargetSiteId
                    : pending.TargetX.HasValue && pending.TargetY.HasValue
                        ? $"({pending.TargetX},{pending.TargetY})"
                        : "unknown";
            response.PendingTravelEncounterSceneId = pending.EncounterSceneId;
            response.PendingTravelPace = pending.TravelPace.ToString();
        }

        return response;
    }

    private static string ResolveOverlandTileBiomeName(GameContent content, OverlandTile tile)
    {
        if (tile.IsWater)
        {
            return "Ocean";
        }

        return content.WorldgenThemes.TryGetValue(tile.ThemeId, out var theme)
            ? theme.Biomes.FirstOrDefault(biome => string.Equals(biome.Id, tile.BiomeId, StringComparison.OrdinalIgnoreCase))?.Name ?? tile.BiomeId
            : tile.BiomeId;
    }

    private object HandleOverlandTravel(OverlandTravelRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        var map = world.OverlandMap;
        if (state.ProceduralWorld is null || map is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "travel", false, "in_combat", "Cannot travel while in combat.", null, null);
        }

        if (state.CurrentSceneId is { Length: > 0 })
        {
            return this.BuildOverlandActionResponse(session, content, world, "travel", false, "must_be_on_overland", "Leave the local scene before traveling on the overland map.", null, null);
        }

        var pace = ToCoreTravelPace(request.TravelPace);
        string? targetSiteId = null;
        int? targetX = request.TargetX;
        int? targetY = request.TargetY;
        string? destinationLabel = null;
        OverlandTravelResult result;
        if (!string.IsNullOrWhiteSpace(request.TargetSiteId))
        {
            targetSiteId = request.TargetSiteId;
            if (!map.Sites.TryGetValue(targetSiteId, out var site))
            {
                return this.BuildOverlandActionResponse(session, content, world, "travel", false, "unknown_site", $"Unknown overland site '{targetSiteId}'.", null, null);
            }

            if (!state.ProceduralWorld.RealizedSites.TryGetValue(targetSiteId, out var record) || !record.Discovered)
            {
                return this.BuildOverlandActionResponse(session, content, world, "travel", false, "site_not_discovered", $"Site '{site.Name}' has not been discovered.", null, null);
            }

            targetX = site.X;
            targetY = site.Y;
            destinationLabel = site.Name;
            this.pendingOverlandTravel.TryRemove(state.GameId, out _);
            result = OverlandTravelRules.TravelToDestination(state, map, content, targetSiteId, pace);
        }
        else if (request.TargetX.HasValue && request.TargetY.HasValue)
        {
            destinationLabel = $"({request.TargetX.Value},{request.TargetY.Value})";
            this.pendingOverlandTravel.TryRemove(state.GameId, out _);
            result = OverlandTravelRules.TravelToDestination(state, map, content, request.TargetX.Value, request.TargetY.Value, pace);
        }
        else
        {
            return this.BuildOverlandActionResponse(session, content, world, "travel", false, "invalid_destination", "Provide TargetSiteId or both TargetX and TargetY.", null, null);
        }

        return this.ApplyOverlandTravelResult(session, content, world, "travel", result, targetSiteId, targetX, targetY, pace, destinationLabel);
    }

    private object HandleOverlandTravelPreview(OverlandTravelPreviewRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        var map = world.OverlandMap;
        if (state.ProceduralWorld is null || map is null)
        {
            return PreviewFailure("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return PreviewFailure("in_combat", "Cannot preview travel while in combat.");
        }

        if (state.CurrentSceneId is { Length: > 0 })
        {
            return PreviewFailure("must_be_on_overland", "Return to the overland map before previewing travel.");
        }

        int targetX;
        int targetY;
        string targetLabel;
        if (!string.IsNullOrWhiteSpace(request.TargetSiteId))
        {
            if (!map.Sites.TryGetValue(request.TargetSiteId, out var site))
            {
                return PreviewFailure("unknown_site", $"Unknown overland site '{request.TargetSiteId}'.");
            }

            if (!state.ProceduralWorld.RealizedSites.TryGetValue(site.SiteId, out var record) || !record.Discovered)
            {
                return PreviewFailure("site_not_discovered", $"Site '{site.Name}' has not been discovered.");
            }

            targetX = site.X;
            targetY = site.Y;
            targetLabel = site.Name;
        }
        else if (request.TargetX.HasValue && request.TargetY.HasValue)
        {
            targetX = request.TargetX.Value;
            targetY = request.TargetY.Value;
            targetLabel = $"({targetX},{targetY})";
        }
        else
        {
            return PreviewFailure("invalid_destination", "Provide TargetSiteId or both TargetX and TargetY.");
        }

        var preview = OverlandTravelRules.PreviewTravel(state, map, content, targetX, targetY);
        if (!preview.Success)
        {
            return PreviewFailure("travel_preview_failed", preview.Error ?? "Travel preview failed.");
        }

        return new OverlandTravelPreviewResponse
        {
            Success = true,
            Message = $"Preview ready: {targetLabel}.",
            TargetLabel = targetLabel,
            SelectedPace = request.TravelPace,
            DistanceMiles = preview.DistanceMiles,
            HighwayMiles = preview.HighwayMiles,
            RoadMiles = preview.RoadMiles,
            TrailMiles = preview.TrailMiles,
            OffRoadMiles = preview.OffRoadMiles,
            BridgeCrossings = preview.BridgeCrossings,
            RiverCrossings = preview.RiverCrossings,
            RouteSummary = preview.RouteSummary,
            RoutePath = BuildSafePreviewRoutePath(state, preview, targetX, targetY),
            Paces = preview.PaceOptions.Select(p => new OverlandPacePreviewMessage
            {
                Pace = ToProtocolTravelPace(p.Pace),
                ElapsedSeconds = p.ElapsedSeconds,
                ArrivalClockSeconds = p.ArrivalClockSeconds,
                EncounterRiskChance = p.EncounterRiskChance,
                EncounterRiskLabel = p.EncounterRiskLabel,
                HazardRiskChance = p.HazardRiskChance,
                HazardRiskLabel = p.HazardRiskLabel,
                DifficultyLabel = p.DifficultyLabel,
                EffectsSummary = p.EffectsSummary,
            }).ToArray(),
            MaxEncounterInterruptions = 1,
        };
    }

    private static OverlandCoordinateMessage[] BuildSafePreviewRoutePath(
        GameState state,
        OverlandTravelPreview preview,
        int targetX,
        int targetY)
    {
        if (state.ProceduralWorld is null || preview.RoutePath.Count == 0)
        {
            return Array.Empty<OverlandCoordinateMessage>();
        }

        var procedural = state.ProceduralWorld;
        var start = procedural.PartyOverlandPosition;
        return preview.RoutePath
            .Where(c => procedural.GetTileVisibility(c.X, c.Y) != OverlandTileVisibility.Unexplored ||
                        (c.X == targetX && c.Y == targetY) ||
                        (start is { } party && c.X == party.X && c.Y == party.Y))
            .Select(c => new OverlandCoordinateMessage { X = c.X, Y = c.Y })
            .ToArray();
    }

    private static OverlandTravelPreviewResponse PreviewFailure(string code, string message) => new()
    {
        Success = false,
        Code = code,
        Message = message,
    };

    private object HandleOverlandAbandonTravel(OverlandAbandonTravelRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        if (state.ProceduralWorld is null || world.OverlandMap is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "abandon-travel", false, "in_combat", "Cannot abandon pending travel while in combat.", null, null);
        }

        if (!this.pendingOverlandTravel.TryRemove(state.GameId, out _))
        {
            return this.BuildOverlandActionResponse(session, content, world, "abandon-travel", false, "no_pending_travel", "There is no interrupted travel to abandon.", null, null);
        }

        session.RequestAutosave();
        const string message = "Abandoned pending travel.";
        this.AppendSessionLog(state.GameId, message);
        return this.BuildOverlandActionResponse(session, content, world, "abandon-travel", true, null, message, null, null);
    }

    private object HandleOverlandExplore(OverlandExploreRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        var map = world.OverlandMap;
        if (state.ProceduralWorld is null || map is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "explore", false, "in_combat", "Cannot explore while in combat.", null, null);
        }

        if (state.CurrentSceneId is { Length: > 0 })
        {
            return this.BuildOverlandActionResponse(session, content, world, "explore", false, "must_be_on_overland", "Leave the local scene before exploring on the overland map.", null, null);
        }

        var pace = ToCoreTravelPace(request.TravelPace);
        var result = OverlandTravelRules.ExploreStep(state, map, content, request.Dx, request.Dy, pace);
        var pos = state.ProceduralWorld.PartyOverlandPosition;
        int? targetX = pos is { } position ? position.X + request.Dx : null;
        int? targetY = pos is { } position2 ? position2.Y + request.Dy : null;
        var destinationLabel = targetX.HasValue && targetY.HasValue ? $"({targetX},{targetY})" : null;
        return this.ApplyOverlandTravelResult(session, content, world, "explore", result, null, targetX, targetY, pace, destinationLabel);
    }

    private object HandleOverlandContinueTravel(OverlandContinueTravelRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        var map = world.OverlandMap;
        if (state.ProceduralWorld is null || map is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "continue-travel", false, "in_combat", "Cannot continue travel while in combat.", null, null);
        }

        if (!this.pendingOverlandTravel.TryGetValue(state.GameId, out var pending))
        {
            return this.BuildOverlandActionResponse(session, content, world, "continue-travel", false, "no_pending_travel", "There is no interrupted travel to continue.", null, null);
        }

        var workingState = state;
        if (workingState.CurrentSceneId is { Length: > 0 } currentScene)
        {
            if (!string.Equals(pending.EncounterSceneId, currentScene, StringComparison.OrdinalIgnoreCase))
            {
                return this.BuildOverlandActionResponse(session, content, world, "continue-travel", false, "must_return_to_overland", "Return to the overland map before continuing travel.", null, null);
            }

            workingState = this.CaptureSceneMutationForState(workingState, world);
            workingState = workingState with { CurrentSceneId = null, Exploration = null };
            session.SetState(workingState);
            session.RequestAutosave();
        }

        OverlandTravelResult result;
        if (!string.IsNullOrWhiteSpace(pending.TargetSiteId))
        {
            result = OverlandTravelRules.TravelToDestination(workingState, map, content, pending.TargetSiteId, pending.Pace);
        }
        else if (pending.TargetX.HasValue && pending.TargetY.HasValue)
        {
            result = OverlandTravelRules.TravelToDestination(workingState, map, content, pending.TargetX.Value, pending.TargetY.Value, pending.Pace);
        }
        else
        {
            return this.BuildOverlandActionResponse(session, content, world, "continue-travel", false, "invalid_pending_travel", "Pending travel has no destination.", null, null);
        }

        return this.ApplyOverlandTravelResult(
            session,
            content,
            world,
            "continue-travel",
            result,
            pending.TargetSiteId,
            pending.TargetX,
            pending.TargetY,
            pending.Pace,
            pending.DestinationLabel);
    }

    private object HandleOverlandEnterSite(OverlandEnterSiteRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        var map = world.OverlandMap;
        if (state.ProceduralWorld is null || map is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "enter-site", false, "in_combat", "Cannot enter a site while in combat.", null, null);
        }

        if (state.CurrentSceneId is { Length: > 0 })
        {
            return this.BuildOverlandActionResponse(session, content, world, "enter-site", false, "must_be_on_overland", "Leave the local scene before entering another site.", null, null);
        }

        if (string.IsNullOrWhiteSpace(request.SiteId) || !map.Sites.TryGetValue(request.SiteId, out var site))
        {
            return this.BuildOverlandActionResponse(session, content, world, "enter-site", false, "unknown_site", $"Unknown overland site '{request.SiteId}'.", null, null);
        }

        if (!state.ProceduralWorld.RealizedSites.TryGetValue(site.SiteId, out var siteRecord) || !siteRecord.Discovered)
        {
            return this.BuildOverlandActionResponse(session, content, world, "enter-site", false, "site_not_discovered", $"Site '{site.Name}' has not been discovered.", null, null);
        }

        var overlandPosition = state.ProceduralWorld.PartyOverlandPosition;
        if (overlandPosition is null || overlandPosition.Value.X != site.X || overlandPosition.Value.Y != site.Y)
        {
            return this.BuildOverlandActionResponse(session, content, world, "enter-site", false, "not_at_site", $"Travel to {site.Name} ({site.X},{site.Y}) before entering.", null, null);
        }

        SceneDefinition scene;
        GridPosition spawn;
        if (site.IsSettlement)
        {
            var naming = world.CreateNamingContext(content);
            var settlement = SettlementGenerator.GenerateForSite(map, site, content, naming).Value;
            scene = settlement.Scene;
            spawn = settlement.SpawnPosition;
            _ = world.GetOrGenerateSettlementCivics(site, content, site.IsStartingSite);
            _ = world.GetOrGenerateSettlementPopulace(site, map, content, site.IsStartingSite, settlement);
        }
        else
        {
            var generated = DungeonGenerator.GenerateForSite(map, site, content).Value;
            scene = generated.Scene;
            spawn = generated.EntrancePosition;
        }

        var contentWithScene = WithGeneratedScenes(session.EffectiveContent ?? content, scene);
        session.EffectiveContent = contentWithScene;
        var positions = BuildPartyPositionsAround(scene, state.Party.Active, spawn);
        var entered = ExplorationRules.EnterScene(state, contentWithScene, scene.Id, positions);
        var updated = world.ApplySceneMutation(scene.Id, entered.State);
        updated = world.MarkSiteVisited(updated, site.SiteId);
        if (updated.ProceduralWorld is { } proceduralState &&
            proceduralState.RealizedSites.TryGetValue(site.SiteId, out var realized))
        {
            var records = new Dictionary<string, RealizedSiteRecord>(proceduralState.RealizedSites, StringComparer.OrdinalIgnoreCase)
            {
                [site.SiteId] = realized with
                {
                    RealizedAtSeconds = realized.RealizedAtSeconds == 0 ? updated.Clock.ElapsedSeconds : realized.RealizedAtSeconds,
                },
            };
            updated = updated with { ProceduralWorld = proceduralState with { RealizedSites = records } };
        }

        session.SetState(updated);
        session.RequestAutosave();
        var message = $"Entered {site.Name}.";
        this.AppendSessionLog(updated.GameId, message);
        return this.BuildOverlandActionResponse(session, contentWithScene, world, "enter-site", true, null, message, null, scene.Id);
    }

    private object HandleOverlandDropIn(OverlandDropInRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        var map = world.OverlandMap;
        if (state.ProceduralWorld is null || map is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "drop-in", false, "in_combat", "Cannot drop in while in combat.", null, null);
        }

        if (state.CurrentSceneId is { Length: > 0 })
        {
            return this.BuildOverlandActionResponse(session, content, world, "drop-in", false, "must_be_on_overland", "Leave the local scene before dropping into the wilds.", null, null);
        }

        var pos = state.ProceduralWorld.PartyOverlandPosition;
        if (pos is null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "drop-in", false, "overland_not_initialized", "Overland state is not initialized.", null, null);
        }

        if ((request.X.HasValue && request.X.Value != pos.Value.X) || (request.Y.HasValue && request.Y.Value != pos.Value.Y))
        {
            return this.BuildOverlandActionResponse(session, content, world, "drop-in", false, "invalid_dropin_position", "Wilderness drop-in must be on the party's current overland tile.", null, null);
        }

        if (!map.GetTile(pos.Value.X, pos.Value.Y).IsPassableOnFoot)
        {
            return this.BuildOverlandActionResponse(session, content, world, "drop-in", false, "impassable_tile", "Cannot drop into impassable water.", null, null);
        }

        var dropIn = OverlandTravelRules.GenerateWildernessDropIn(map, content, pos.Value.X, pos.Value.Y);
        var contentWithScene = WithGeneratedScenes(session.EffectiveContent ?? content, dropIn.Scene);
        session.EffectiveContent = contentWithScene;
        var positions = BuildPartyPositionsAround(dropIn.Scene, state.Party.Active, dropIn.SpawnPosition);
        var entered = ExplorationRules.EnterScene(state, contentWithScene, dropIn.Scene.Id, positions);
        var enteredState = world.ApplySceneMutation(dropIn.Scene.Id, entered.State);
        session.SetState(enteredState);
        session.RequestAutosave();
        var message = $"Dropped into the wilderness clearing at ({pos.Value.X},{pos.Value.Y}).";
        this.AppendSessionLog(entered.State.GameId, message);
        return this.BuildOverlandActionResponse(session, contentWithScene, world, "drop-in", true, null, message, null, dropIn.Scene.Id);
    }

    private object HandleOverlandLeaveToOverland(OverlandLeaveToOverlandRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, content);
        if (state.ProceduralWorld is null || world.OverlandMap is null)
        {
            return Error("not_procedural_world", "This session does not have a procedural overland map.");
        }

        if (state.ActiveCombat is not null)
        {
            return this.BuildOverlandActionResponse(session, content, world, "leave-to-overland", false, "in_combat", "Cannot leave while in combat.", null, null);
        }

        if (string.IsNullOrWhiteSpace(state.CurrentSceneId))
        {
            return this.BuildOverlandActionResponse(session, content, world, "leave-to-overland", false, "not_in_scene", "Party is already on the overland map.", null, null);
        }

        var updated = this.CaptureSceneMutationForState(state, world);
        updated = updated with { CurrentSceneId = null, Exploration = null };
        session.SetState(updated);
        session.RequestAutosave();
        var message = "Returned to the overland map.";
        this.AppendSessionLog(updated.GameId, message);
        return this.BuildOverlandActionResponse(session, content, world, "leave-to-overland", true, null, message, null, null);
    }

    private object ApplyOverlandTravelResult(
        GameSession session,
        GameContent content,
        SessionWorldRuntime world,
        string action,
        OverlandTravelResult result,
        string? targetSiteId,
        int? targetX,
        int? targetY,
        TravelPace pace,
        string? destinationLabel)
    {
        if (!result.Success)
        {
            return this.BuildOverlandActionResponse(
                session,
                content,
                world,
                action,
                false,
                "travel_failed",
                result.Error ?? "Travel failed.",
                null,
                null);
        }

        var map = world.OverlandMap;
        if (result.EncounterTriggered && map is not null && result.State.ProceduralWorld?.PartyOverlandPosition is { } encounterPos)
        {
            var dropIn = OverlandTravelRules.GenerateWildernessDropIn(map, content, encounterPos.X, encounterPos.Y);
            var contentWithScene = WithGeneratedScenes(session.EffectiveContent ?? content, dropIn.Scene);
            session.EffectiveContent = contentWithScene;
            var positions = BuildPartyPositionsAround(dropIn.Scene, result.State.Party.Active, dropIn.SpawnPosition);
            var entered = ExplorationRules.EnterScene(result.State, contentWithScene, dropIn.Scene.Id, positions);
            var encounterState = world.ApplySceneMutation(dropIn.Scene.Id, entered.State);
            var spawns = BuildEncounterClearingSpawns(dropIn.Scene, result.EncounterGroups, positions);
            if (spawns.Count > 0)
            {
                var combat = this.StartCombatWithSurprise(encounterState, contentWithScene, spawns);
                if (combat.Success)
                {
                    encounterState = ExplorationRules.ClearSpellPreparationWindows(encounterState with { ActiveCombat = combat.Combat, Rng = combat.Rng });
                    var automaticMessages = new List<string>();
                    encounterState = this.RunAutomaticMonsterTurns(encounterState, automaticMessages);
                    if (automaticMessages.Count > 0)
                    {
                        this.AppendSessionLog(encounterState.GameId, string.Join(' ', automaticMessages));
                    }
                }
            }

            this.pendingOverlandTravel[encounterState.GameId] = new PendingTravelState(targetSiteId, targetX, targetY, pace, dropIn.Scene.Id, destinationLabel);
            session.SetState(encounterState);
            session.RequestAutosave();
            var encounterMessage = $"Travel interrupted by an encounter at ({encounterPos.X},{encounterPos.Y}). Roll for initiative!";
            this.AppendSessionLog(encounterState.GameId, encounterMessage);
            return this.BuildOverlandActionResponse(session, contentWithScene, world, action, true, null, encounterMessage, result, dropIn.Scene.Id);
        }

        this.pendingOverlandTravel.TryRemove(result.State.GameId, out _);
        session.SetState(result.State);
        session.RequestAutosave();
        var message = result.Arrived
            ? $"Arrived at {destinationLabel ?? "destination"}."
            : result.Error ?? "Traveled across the overland map.";
        if (result.DiscoveredSiteIds.Count > 0)
        {
            message = $"{message} Discovered {result.DiscoveredSiteIds.Count} site(s).";
        }

        this.AppendSessionLog(result.State.GameId, message);
        return this.BuildOverlandActionResponse(session, content, world, action, true, null, message, result, null);
    }

    private static List<MonsterSpawn> BuildEncounterClearingSpawns(
        SceneDefinition scene,
        IReadOnlyList<EncounterGroup> groups,
        IReadOnlyDictionary<Guid, GridPosition> partyPositions)
    {
        var used = new HashSet<GridPosition>(partyPositions.Values);
        var anchorX = Math.Clamp(scene.Width - 4, 1, Math.Max(1, scene.Width - 2));
        var anchorY = Math.Clamp(scene.Height / 2, 1, Math.Max(1, scene.Height - 2));
        var freeCells = new List<GridPosition>();
        var fallbackCells = new List<GridPosition>();
        for (var y = 0; y < scene.Height; y++)
        {
            for (var x = 0; x < scene.Width; x++)
            {
                var cell = new GridPosition(x, y);
                if (ExplorationRules.IsBlockingTerrain(scene, x, y) || used.Contains(cell))
                {
                    continue;
                }

                // Never spawn on the overland exit trigger cell.
                var isExit = scene.Triggers is not null && scene.Triggers.Any(trigger =>
                    trigger.X == x && trigger.Y == y && (trigger.Z ?? 0) == 0 &&
                    string.Equals(trigger.Effect, "exit_to_overland", StringComparison.OrdinalIgnoreCase));
                if (isExit)
                {
                    continue;
                }

                fallbackCells.Add(cell);
                if (x >= 1 && y >= 1 && x < scene.Width - 1 && y < scene.Height - 1)
                {
                    freeCells.Add(cell);
                }
            }
        }

        if (freeCells.Count == 0)
        {
            freeCells = fallbackCells;
        }

        freeCells = freeCells
            .OrderBy(cell => Math.Max(Math.Abs(cell.X - anchorX), Math.Abs(cell.Y - anchorY)))
            .ThenBy(cell => Math.Abs(cell.Y - anchorY))
            .ThenBy(cell => cell.Y)
            .ThenBy(cell => cell.X)
            .ToList();

        var spawns = new List<MonsterSpawn>();
        var nextCell = 0;
        foreach (var group in groups)
        {
            if (string.IsNullOrWhiteSpace(group.MonsterId) || group.Count <= 0)
            {
                continue;
            }

            for (var i = 0; i < group.Count && nextCell < freeCells.Count; i++)
            {
                spawns.Add(new MonsterSpawn(group.MonsterId, freeCells[nextCell], Team: "monsters"));
                nextCell++;
            }
        }

        return spawns;
    }

    private OverlandActionResponse BuildOverlandActionResponse(
        GameSession session,
        GameContent content,
        SessionWorldRuntime world,
        string action,
        bool success,
        string? code,
        string message,
        OverlandTravelResult? travel,
        string? enteredSceneId)
    {
        var state = session.State;
        return new OverlandActionResponse
        {
            Success = success,
            Code = code,
            Message = message,
            Action = action,
            Arrived = travel?.Arrived ?? false,
            PathTaken = travel?.PathTaken.Select(c => new OverlandCoordinateMessage { X = c.X, Y = c.Y }).ToArray() ?? Array.Empty<OverlandCoordinateMessage>(),
            ElapsedSeconds = travel?.ElapsedSeconds ?? 0,
            DistanceMiles = travel?.DistanceMiles ?? 0.0,
            EncounterTriggered = travel?.EncounterTriggered ?? false,
            EncounterGroups = travel?.EncounterGroups.Select(g => new OverlandEncounterGroupMessage
            {
                MonsterId = g.MonsterId,
                Name = content.Monsters.TryGetValue(g.MonsterId, out var monster) ? monster.Name : g.MonsterId,
                Count = g.Count,
                Weight = g.Weight,
            }).ToArray() ?? Array.Empty<OverlandEncounterGroupMessage>(),
            EncounterTableId = travel?.EncounterTableId,
            DiscoveredSiteIds = travel?.DiscoveredSiteIds.ToArray() ?? Array.Empty<string>(),
            Events = travel?.Events.Select(ev => new OverlandEventMessage
            {
                Kind = ev.Kind,
                SubjectId = ev.SubjectId,
                Message = ev.Message,
            }).ToArray() ?? Array.Empty<OverlandEventMessage>(),
            PendingTravel = this.BuildPendingTravelMessage(state.GameId),
            Overland = world.OverlandMap is not null && state.ProceduralWorld is not null
                ? this.BuildOverlandSnapshot(state, content, world)
                : null,
            Snapshot = this.BuildGameSnapshot(state),
            EnteredSceneId = enteredSceneId,
        };
    }

    private PendingTravelMessage? BuildPendingTravelMessage(Guid gameId)
    {
        if (!this.pendingOverlandTravel.TryGetValue(gameId, out var pending))
        {
            return null;
        }

        return new PendingTravelMessage
        {
            TargetSiteId = pending.TargetSiteId,
            TargetX = pending.TargetX,
            TargetY = pending.TargetY,
            TravelPace = ToProtocolTravelPace(pending.Pace),
            EncounterSceneId = pending.EncounterSceneId,
            DestinationLabel = pending.DestinationLabel,
        };
    }

    private OverlandMapSnapshotMessage BuildOverlandSnapshot(GameState state, GameContent content, SessionWorldRuntime world)
    {
        var map = world.OverlandMap;
        if (map is null || state.ProceduralWorld is null)
        {
            return new OverlandMapSnapshotMessage();
        }

        var procedural = state.ProceduralWorld;
        var position = procedural.PartyOverlandPosition ?? new OverlandCoordinate(map.GetStartingSite().X, map.GetStartingSite().Y);
        var coordinates = procedural.RevealedTiles
            .Concat(procedural.VisitedTiles)
            .Distinct()
            .Where(c => map.InBounds(c.X, c.Y))
            .OrderBy(c => c.Y)
            .ThenBy(c => c.X)
            .ToList();
        var tiles = new List<OverlandTileMessage>(coordinates.Count);
        foreach (var coordinate in coordinates)
        {
            var tile = map.GetTile(coordinate.X, coordinate.Y);
            var biomeName = ResolveOverlandTileBiomeName(content, tile);
            tiles.Add(new OverlandTileMessage
            {
                X = coordinate.X,
                Y = coordinate.Y,
                Visibility = procedural.GetTileVisibility(coordinate.X, coordinate.Y).ToString(),
                Elevation = tile.Elevation,
                BiomeId = tile.BiomeId,
                BiomeName = biomeName,
                ThemeId = tile.ThemeId,
                IsWater = tile.IsWater,
                HasRiver = tile.HasRiver,
                RoadKind = tile.Road.ToString(),
                HasBridge = tile.HasBridge,
                DangerTier = tile.DangerTier,
                IsPassable = tile.IsPassableOnFoot,
            });
        }

        var discoveredSites = procedural.RealizedSites.Values
            .Where(record => record.Discovered && map.Sites.ContainsKey(record.SiteId))
            .Select(record => map.Sites[record.SiteId])
            .OrderBy(site => site.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(site => site.SiteId, StringComparer.Ordinal)
            .ToList();
        var discoveredIds = discoveredSites.Select(s => s.SiteId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (activeQuestSites, trackedSiteId) = this.BuildQuestSiteIndex(state, content, world);
        var sites = discoveredSites.Select(site => new OverlandSiteMessage
        {
            SiteId = site.SiteId,
            Name = site.Name,
            SiteKind = site.SiteKind.ToString(),
            TemplateId = site.TemplateId,
            X = site.X,
            Y = site.Y,
            SettlementTier = site.SettlementTier,
            DangerTier = site.DangerTier,
            ThemeId = site.ThemeId,
            BiomeId = site.BiomeId,
            IsStartingSite = site.IsStartingSite,
            IsSettlement = site.IsSettlement,
            IsVisited = procedural.RealizedSites.TryGetValue(site.SiteId, out var record) && record.Visited,
            IsCleared = procedural.RealizedSites.TryGetValue(site.SiteId, out var clearRecord) && clearRecord.Cleared,
            ActiveQuestIds = activeQuestSites.TryGetValue(site.SiteId, out var questIds)
                ? questIds.OrderBy(id => id, StringComparer.Ordinal).ToArray()
                : Array.Empty<string>(),
            IsTrackedQuestTarget = string.Equals(trackedSiteId, site.SiteId, StringComparison.OrdinalIgnoreCase),
        }).ToArray();
        var routes = map.Routes
            .Where(route => discoveredIds.Contains(route.FromSiteId) && discoveredIds.Contains(route.ToSiteId))
            .Select(route =>
            {
                var endpointKeys = new HashSet<(int X, int Y)>();
                if (map.Sites.TryGetValue(route.FromSiteId, out var fromSite))
                {
                    endpointKeys.Add((fromSite.X, fromSite.Y));
                }

                if (map.Sites.TryGetValue(route.ToSiteId, out var toSite))
                {
                    endpointKeys.Add((toSite.X, toSite.Y));
                }

                var safePath = route.Path
                    .Where(c => procedural.GetTileVisibility(c.X, c.Y) != OverlandTileVisibility.Unexplored ||
                                endpointKeys.Contains((c.X, c.Y)))
                    .Select(c => new OverlandCoordinateMessage { X = c.X, Y = c.Y })
                    .ToArray();
                return new OverlandRouteMessage
                {
                    FromSiteId = route.FromSiteId,
                    ToSiteId = route.ToSiteId,
                    RoadKind = route.RoadKind.ToString(),
                    DistanceMiles = route.DistanceMiles,
                    Path = safePath,
                };
            })
            .ToArray();

        return new OverlandMapSnapshotMessage
        {
            WorldName = map.WorldName,
            ThemeId = map.PrimaryThemeId,
            PresetId = map.PresetId,
            Width = map.Width,
            Height = map.Height,
            TileMiles = map.TileMiles,
            PartyPosition = new OverlandCoordinateMessage { X = position.X, Y = position.Y },
            Tiles = tiles.ToArray(),
            Sites = sites,
            Routes = routes,
            PendingTravel = this.BuildPendingTravelMessage(state.GameId),
        };
    }

    private static bool IsOverlandExitTrigger(SceneTrigger trigger)
    {
        return string.Equals(trigger.Effect, SettlementGenerator.OverlandExitEffect, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trigger.Effect, "exit_to_overland", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trigger.Event, SettlementGenerator.OverlandExitEvent, StringComparison.OrdinalIgnoreCase);
    }

    private static TravelPace ToCoreTravelPace(OverlandTravelPace pace) => pace switch
    {
        OverlandTravelPace.Fast => TravelPace.Fast,
        OverlandTravelPace.Slow => TravelPace.Slow,
        _ => TravelPace.Normal,
    };

    private static OverlandTravelPace ToProtocolTravelPace(TravelPace pace) => pace switch
    {
        TravelPace.Fast => OverlandTravelPace.Fast,
        TravelPace.Slow => OverlandTravelPace.Slow,
        _ => OverlandTravelPace.Normal,
    };

    private Character? ResolveControlledCharacter(GameState state, Guid playerId)
    {
        var member = state.Party.Active.FirstOrDefault(m => m.OwnerId == playerId)
            ?? state.Party.Active.FirstOrDefault();
        return member is not null && state.Characters.TryGetValue(member.CharacterId, out var character)
            ? character
            : null;
    }

    private object HandleExplorationTravel(ExplorationTravelRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        if (state.ActiveCombat is not null)
        {
            return this.ActionResult(false, "Cannot travel to another scene while in combat.", this.BuildGameSnapshot(state));
        }

        var sessionContent = session.EffectiveContent ?? this.Content;
        if (string.Equals(request.TargetSceneId, "overland", StringComparison.OrdinalIgnoreCase) &&
            state.ProceduralWorld is not null)
        {
            var overlandWorld = this.GetWorldRuntime(state.GameId, sessionContent);
            var returnedState = this.CaptureSceneMutationForState(state, overlandWorld);
            returnedState = returnedState with { CurrentSceneId = null, Exploration = null };
            session.SetState(returnedState);
            session.RequestAutosave();
            const string overlandMessage = "Returned to the overland map.";
            this.AppendSessionLog(returnedState.GameId, overlandMessage);
            return this.ActionResult(true, overlandMessage, this.BuildGameSnapshot(returnedState));
        }

        if (string.IsNullOrWhiteSpace(request.TargetSceneId) || !sessionContent.Scenes.TryGetValue(request.TargetSceneId, out var targetScene))
        {
            return this.ActionResult(false, $"Destination scene '{request.TargetSceneId}' was not found.", this.BuildGameSnapshot(state));
        }

        var freeCells = new List<GridPosition>();
        for (var y = 0; y < targetScene.Height; y++)
        {
            for (var x = 0; x < targetScene.Width; x++)
            {
                if (!ExplorationRules.IsBlockingTerrain(targetScene, x, y))
                {
                    freeCells.Add(new GridPosition(x, y));
                }
            }
        }

        var positions = new Dictionary<Guid, GridPosition>();
        for (var i = 0; i < state.Party.Active.Count && i < freeCells.Count; i++)
        {
            positions[state.Party.Active[i].CharacterId] = freeCells[i];
        }

        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        var stateBeforeEnter = this.CaptureSceneMutationForState(state, world);
        var entered = ExplorationRules.EnterScene(stateBeforeEnter, sessionContent, targetScene.Id, positions);
        var updated = world.ApplySceneMutation(targetScene.Id, entered.State);
        var travelFeedback = new List<string>();
        var travelActor = this.ResolveControlledCharacter(updated, request.PlayerId)
            ?? updated.Party.Active.Select(m => updated.Characters.GetValueOrDefault(m.CharacterId)).FirstOrDefault(c => c is not null);
        if (travelActor is not null)
        {
            (updated, travelActor) = world.RecordSceneVisited(targetScene.Id, updated, travelActor, sessionContent, travelFeedback);
            (updated, travelActor) = world.SyncRadiantInventory(updated, travelActor, sessionContent, travelFeedback);
        }

        var patrolCleared = updated.WorldState?.Flags.TryGetValue("watchtower.goblin_patrol_cleared", out var cleared) == true && cleared;
        var msg = $"Traveled to {targetScene.Name}.";

        if (!patrolCleared)
        {
            var spawns = BuildEncounterSpawns(entered.Events, targetScene, positions);
            if (spawns.Count > 0)
            {
                var combat = this.StartCombatWithSurprise(updated, sessionContent, spawns);
                if (combat.Success)
                {
                    updated = ExplorationRules.ClearSpellPreparationWindows(updated with { ActiveCombat = combat.Combat, Rng = combat.Rng });
                    var monsterMessages = new List<string>();
                    updated = this.RunAutomaticMonsterTurns(updated, monsterMessages);
                    msg = $"Traveled to {targetScene.Name}. Hostiles spotted — combat started!";
                }
            }
        }

        session.SetState(updated);
        session.RequestAutosave();
        this.AppendSessionLog(updated.GameId, msg);
        foreach (var line in travelFeedback)
        {
            this.AppendSessionLog(updated.GameId, line);
        }

        if (travelFeedback.Count > 0)
        {
            msg = $"{msg} {string.Join(' ', travelFeedback)}";
        }

        return this.ActionResult(true, msg, this.BuildGameSnapshot(updated));
    }

    private object HandleStartDialogue(StartDialogueRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var sessionContent = session.EffectiveContent ?? this.Content;
        var actor = this.ResolveControlledCharacter(state, request.PlayerId);
        if (actor is null)
        {
            return Error("character_not_found", "Controlled character not found.");
        }

        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        DialogueDefinition? dialogue = null;
        var generatedDialogue = world.FindGeneratedDialogue(request.NpcId);
        if (generatedDialogue is not null)
        {
            dialogue = generatedDialogue.Definition;
        }
        else if (sessionContent.Dialogues.TryGetValue(request.NpcId, out var direct))
        {
            dialogue = direct;
        }
        else
        {
            dialogue = sessionContent.Dialogues.Values.FirstOrDefault(d => string.Equals(d.NpcId, request.NpcId, StringComparison.OrdinalIgnoreCase));
        }

        if (dialogue is null)
        {
            return Error("dialogue_not_found", $"No dialogue found for '{request.NpcId}'.");
        }

        var generatedNpc = world.FindGeneratedNpc(dialogue.NpcId);
        var npcDef = generatedNpc?.Definition
            ?? sessionContent.WorldStates.Values
                .SelectMany(ws => ws.Npcs ?? Array.Empty<WorldNpcDefinition>())
                .FirstOrDefault(n => string.Equals(n.Id, dialogue.NpcId, StringComparison.OrdinalIgnoreCase));
        if (npcDef is not null && npcDef.X.HasValue && npcDef.Y.HasValue &&
            state.Exploration is not null &&
            state.Exploration.Positions.TryGetValue(actor.Id, out var actorPos))
        {
            var npcZ = npcDef.Z ?? 0;
            var npcX = npcDef.X.Value;
            var npcY = npcDef.Y.Value;
            if (generatedNpc is not null &&
                !string.IsNullOrWhiteSpace(state.CurrentSceneId) &&
                sessionContent.Scenes.TryGetValue(state.CurrentSceneId, out var talkScene))
            {
                var current = NpcScheduleRules.ResolvePosition(generatedNpc, talkScene, state.Clock.ElapsedSeconds);
                npcX = current.X;
                npcY = current.Y;
                npcZ = current.Z;
            }

            if (!IsAdjacent(actorPos, npcX, npcY, npcZ))
            {
                return Error("too_far", $"Move next to {npcDef.Name} ({npcX},{npcY},{npcZ}) to talk.");
            }
        }

        var feedback = new List<string>();
        if (generatedDialogue is not null)
        {
            dialogue = world.ResolveGeneratedDialogueForTalk(generatedDialogue, state, actor, sessionContent, feedback);
        }

        (state, actor) = world.RecordNpcInteracted(dialogue.NpcId, state, actor, sessionContent, feedback);
        (state, actor) = world.ApplyEffects(dialogue.OnEnterEffects, state, actor, sessionContent, feedback);
        var entryNode = dialogue.Nodes.FirstOrDefault(n => string.Equals(n.Id, dialogue.EntryNodeId, StringComparison.OrdinalIgnoreCase));
        if (entryNode is null)
        {
            return Error("dialogue_node_not_found", $"Dialogue '{dialogue.Id}' entry node '{dialogue.EntryNodeId}' not found.");
        }

        (state, actor) = world.ApplyEffects(entryNode.OnEnterEffects, state, actor, sessionContent, feedback);
        world.ActiveDialogues[request.PlayerId] = (dialogue.Id, entryNode.Id);
        session.SetState(state);
        foreach (var line in feedback)
        {
            this.AppendSessionLog(state.GameId, line);
        }

        return this.BuildDialogueResponse(dialogue, entryNode, world, state, actor, sessionContent, feedback, entryNode.EndsDialogue);
    }

    private object HandleChooseDialogueOption(ChooseDialogueOptionRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var sessionContent = session.EffectiveContent ?? this.Content;
        var actor = this.ResolveControlledCharacter(state, request.PlayerId);
        if (actor is null)
        {
            return Error("character_not_found", "Controlled character not found.");
        }

        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        if (!world.ActiveDialogues.TryGetValue(request.PlayerId, out var active))
        {
            return Error("no_active_dialogue", "No active dialogue.");
        }

        DialogueDefinition? dialogue = null;
        if (sessionContent.Dialogues.TryGetValue(active.DialogueId, out var staticDialogue))
        {
            dialogue = staticDialogue;
        }
        else if (world.FindGeneratedDialogue(active.DialogueId) is { } generatedActive)
        {
            dialogue = world.ResolveGeneratedDialogueForTalk(generatedActive, state, actor, sessionContent);
        }

        if (dialogue is null)
        {
            return Error("no_active_dialogue", "No active dialogue.");
        }

        var currentNode = dialogue.Nodes.FirstOrDefault(n => string.Equals(n.Id, active.NodeId, StringComparison.OrdinalIgnoreCase));
        if (string.Equals(request.ChoiceId, "radiant-turn-in", StringComparison.OrdinalIgnoreCase))
        {
            var ready = world.GetReadyRadiantQuestForGiver(dialogue.NpcId);
            if (ready is null)
            {
                return Error("choice_not_found", "No ready radiant quest to turn in.");
            }

            var turnInFeedback = new List<string>();
            (state, actor, _) = world.CompleteRadiantQuestTurnIn(ready, state, actor, sessionContent, turnInFeedback);
            world.ActiveDialogues.Remove(request.PlayerId);
            session.SetState(state);
            foreach (var line in turnInFeedback)
            {
                this.AppendSessionLog(state.GameId, line);
            }

            return new DialogueStateResponse
            {
                DialogueId = dialogue.Id,
                NodeId = currentNode?.Id ?? active.NodeId,
                Speaker = currentNode?.Speaker ?? string.Empty,
                Text = ready.CompletionText,
                Choices = Array.Empty<DialogueChoiceMessage>(),
                Ended = true,
                Feedback = turnInFeedback.ToArray(),
                Snapshot = this.BuildGameSnapshot(state),
            };
        }

        var choice = currentNode?.Choices?.FirstOrDefault(c => string.Equals(c.Id, request.ChoiceId, StringComparison.OrdinalIgnoreCase));
        if (choice is null)
        {
            return Error("choice_not_found", $"Dialogue choice '{request.ChoiceId}' is not available.");
        }

        if (!world.EvaluateCondition(choice.Condition, state, actor))
        {
            return Error("choice_unavailable", choice.DisabledReason ?? "Choice requirements are not met.");
        }

        var feedback = new List<string>();
        string? nextNodeId = choice.NextNodeId;
        var ended = choice.EndsDialogue;

        if (choice.SkillCheck is { } check)
        {
            var score = check.Ability switch
            {
                Ability.Strength => actor.AbilityScores.Strength,
                Ability.Dexterity => actor.AbilityScores.Dexterity,
                Ability.Constitution => actor.AbilityScores.Constitution,
                Ability.Intelligence => actor.AbilityScores.Intelligence,
                Ability.Wisdom => actor.AbilityScores.Wisdom,
                _ => actor.AbilityScores.Charisma,
            };
            var mod = (int)Math.Floor((score - 10) / 2.0);
            if (!string.IsNullOrWhiteSpace(check.SkillId))
            {
                var grants = actor.ProficiencyGrants.Where(g => string.Equals(g.Id, check.SkillId, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (grants.Length > 0)
                {
                    var pb = ProficiencyBonus.ForLevel(actor.Level);
                    mod += grants.Any(g => g.GrantsExpertise) ? pb * 2 : pb;
                }
            }

            var (r1, rng1) = state.Rng.NextInt(1, 21);
            var roll = r1;
            var nextRng = rng1;
            if (check.Advantage && !check.Disadvantage)
            {
                var (r2, rng2) = rng1.NextInt(1, 21);
                roll = Math.Max(r1, r2);
                nextRng = rng2;
            }
            else if (check.Disadvantage && !check.Advantage)
            {
                var (r2, rng2) = rng1.NextInt(1, 21);
                roll = Math.Min(r1, r2);
                nextRng = rng2;
            }

            state = state with { Rng = nextRng };
            var total = roll + mod;
            var passed = total >= check.Dc;
            var label = string.IsNullOrWhiteSpace(check.SkillId) ? check.Ability.ToString() : check.SkillId;
            feedback.Add($"[{label} Check DC {check.Dc}] Rolled {roll} {(mod >= 0 ? "+" : string.Empty)}{mod} = {total} -> {(passed ? "SUCCESS" : "FAILURE")}");
            nextNodeId = passed ? check.SuccessNodeId : check.FailureNodeId;
            (state, actor) = world.ApplyEffects(passed ? check.SuccessEffects : check.FailureEffects, state, actor, sessionContent, feedback);
        }

        (state, actor) = world.ApplyEffects(choice.Effects, state, actor, sessionContent, feedback);
        (state, actor) = world.RecordDialogueChoice(choice.Id, state, actor, sessionContent, feedback);

        DialogueNodeDefinition? nextNode = null;
        if (!ended && !string.IsNullOrWhiteSpace(nextNodeId))
        {
            nextNode = dialogue.Nodes.FirstOrDefault(n => string.Equals(n.Id, nextNodeId, StringComparison.OrdinalIgnoreCase));
        }

        if (nextNode is null || nextNode.EndsDialogue)
        {
            if (nextNode is not null)
            {
                (state, actor) = world.ApplyEffects(nextNode.OnEnterEffects, state, actor, sessionContent, feedback);
            }

            (state, actor) = world.ApplyEffects(dialogue.OnExitEffects, state, actor, sessionContent, feedback);
            world.ActiveDialogues.Remove(request.PlayerId);
            session.SetState(state);
            foreach (var line in feedback)
            {
                this.AppendSessionLog(state.GameId, line);
            }

            return new DialogueStateResponse
            {
                DialogueId = dialogue.Id,
                NodeId = nextNode?.Id ?? currentNode!.Id,
                Speaker = nextNode?.Speaker ?? currentNode!.Speaker,
                Text = nextNode is not null ? SessionWorldRuntime.InterpolateText(nextNode.Text, actor, sessionContent, state) : "Conversation ended.",
                Choices = Array.Empty<DialogueChoiceMessage>(),
                Ended = true,
                Feedback = feedback.ToArray(),
                Snapshot = this.BuildGameSnapshot(state),
            };
        }

        (state, actor) = world.ApplyEffects(nextNode.OnEnterEffects, state, actor, sessionContent, feedback);
        world.ActiveDialogues[request.PlayerId] = (dialogue.Id, nextNode.Id);
        session.SetState(state);
        foreach (var line in feedback)
        {
            this.AppendSessionLog(state.GameId, line);
        }

        return this.BuildDialogueResponse(dialogue, nextNode, world, state, actor, sessionContent, feedback, ended: false);
    }

    private DialogueStateResponse BuildDialogueResponse(
        DialogueDefinition dialogue,
        DialogueNodeDefinition node,
        SessionWorldRuntime world,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback,
        bool ended)
    {
        var choices = new List<DialogueChoiceMessage>();
        if (node.Choices is not null)
        {
            foreach (var c in node.Choices)
            {
                var available = world.EvaluateCondition(c.Condition, state, actor);
                if (!available && c.VisibilityWhenUnavailable == ChoiceUnavailableVisibility.Hide)
                {
                    continue;
                }

                choices.Add(new DialogueChoiceMessage
                {
                    ChoiceId = c.Id,
                    Text = SessionWorldRuntime.InterpolateText(c.Text, actor, content),
                    Available = available,
                    DisabledReason = available ? null : c.DisabledReason,
                    EndsDialogue = c.EndsDialogue,
                });
            }
        }

        if (string.Equals(node.Id, dialogue.EntryNodeId, StringComparison.OrdinalIgnoreCase) &&
            world.GetReadyRadiantQuestForGiver(dialogue.NpcId) is { } readyTurnIn)
        {
            choices.Add(new DialogueChoiceMessage
            {
                ChoiceId = "radiant-turn-in",
                Text = $"Turn in: {readyTurnIn.Title}",
                Available = true,
                EndsDialogue = true,
            });
        }

        return new DialogueStateResponse
        {
            DialogueId = dialogue.Id,
            NodeId = node.Id,
            Speaker = node.Speaker,
            Text = SessionWorldRuntime.InterpolateText(node.Text, actor, content, state),
            Choices = choices.ToArray(),
            Ended = ended || choices.Count == 0,
            Feedback = feedback.ToArray(),
            Snapshot = this.BuildGameSnapshot(state),
        };
    }

    private object HandleGetQuestJournal(GetQuestJournalRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var sessionContent = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(session.State.GameId, sessionContent);
        var journalState = session.State;
        var journalActor = this.ResolveControlledCharacter(journalState, request.PlayerId);
        var journalNotices = new List<string>();
        if (journalActor is not null)
        {
            var syncFeedback = new List<string>();
            (journalState, journalActor) = world.SyncRadiantInventory(journalState, journalActor, sessionContent, syncFeedback);
            journalNotices.AddRange(syncFeedback);
        }

        if (journalActor is not null)
        {
            var journalFeedback = new List<string>();
            (journalState, _) = world.SyncQuestProgress(journalState, journalActor, sessionContent, journalFeedback);
            journalNotices.AddRange(journalFeedback);
        }

        foreach (var notice in journalNotices.Distinct(StringComparer.Ordinal))
        {
            this.AppendSessionLog(journalState.GameId, notice);
        }

        foreach (var entry in world.Quests.Values.Where(q => string.Equals(q.Status, "Active", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            if (sessionContent.Quests.TryGetValue(entry.QuestId, out var questDef))
            {
                var stage = questDef.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
                journalState = world.RevealQuestTargetScene(journalState, stage?.LocationSceneId);
            }
        }

        if (!ReferenceEquals(journalState, session.State))
        {
            session.SetState(journalState);
        }

        return this.BuildQuestJournalResponse(session, journalState, sessionContent, world);
    }

    private object HandleSetTrackedQuest(SetTrackedQuestRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(session.State.GameId, content);
        string? trackedQuestId = null;
        if (!string.IsNullOrWhiteSpace(request.QuestId))
        {
            var requestedId = request.QuestId.Trim();
            if (IsQuestDismissed(session.State, requestedId))
            {
                return Error("quest_not_trackable", "That quest was dismissed from the journal.");
            }

            if (world.Quests.TryGetValue(requestedId, out var authored) &&
                (string.Equals(authored.Status, "Active", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(authored.Status, "ReadyToTurnIn", StringComparison.OrdinalIgnoreCase)))
            {
                trackedQuestId = authored.QuestId;
            }
            else if (world.RadiantQuests.TryGetValue(requestedId, out var radiant) &&
                     radiant.Status is RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn)
            {
                trackedQuestId = radiant.QuestId;
            }
            else
            {
                return Error("quest_not_trackable", $"Quest '{requestedId}' is not active.");
            }
        }

        var updated = session.State with { TrackedQuestId = trackedQuestId };
        session.SetState(updated);
        session.RequestAutosave();
        return this.BuildQuestJournalResponse(session, updated, content, world);
    }

    private object HandleAbandonQuest(AbandonQuestRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(session.State.GameId, content);
        var requestedId = request.QuestId.Trim();
        if (world.RadiantQuests.ContainsKey(requestedId))
        {
            var (updated, success, message) = world.AbandonRadiantQuest(session.State, requestedId, content);
            if (!success)
            {
                return Error("quest_not_abandonable", message);
            }

            session.SetState(updated);
            session.RequestAutosave();
            return this.BuildQuestJournalResponse(session, updated, content, world);
        }

        if (world.Quests.TryGetValue(requestedId, out var authored))
        {
            if (!string.Equals(authored.Status, "Active", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(authored.Status, "ReadyToTurnIn", StringComparison.OrdinalIgnoreCase))
            {
                return Error("quest_not_abandonable", "Only active quests can be abandoned.");
            }

            authored.Status = "Abandoned";
            var updated = session.State with
            {
                TrackedQuestId = string.Equals(session.State.TrackedQuestId, requestedId, StringComparison.OrdinalIgnoreCase)
                    ? null
                    : session.State.TrackedQuestId,
            };
            session.SetState(updated);
            session.RequestAutosave();
            return this.BuildQuestJournalResponse(session, updated, content, world);
        }

        return Error("quest_not_found", $"Quest '{requestedId}' was not found.");
    }

    private object HandleDismissQuest(DismissQuestRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var content = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(session.State.GameId, content);
        var state = session.State;
        var toDismiss = new List<string>();
        var requestedId = request.QuestId.Trim();
        if (requestedId == "*")
        {
            toDismiss.AddRange(world.Quests.Values
                .Where(q => IsTerminalQuestStatus(q.Status) && !IsQuestDismissed(state, q.QuestId))
                .Select(q => q.QuestId));
            toDismiss.AddRange(world.RadiantQuests.Values
                .Where(q => (q.Status is RadiantQuestStatus.Completed or RadiantQuestStatus.Failed or RadiantQuestStatus.Expired or RadiantQuestStatus.Reassigned or RadiantQuestStatus.Abandoned) &&
                            !IsQuestDismissed(state, q.QuestId))
                .Select(q => q.QuestId));
        }
        else if (world.Quests.TryGetValue(requestedId, out var authored))
        {
            if (!IsTerminalQuestStatus(authored.Status))
            {
                return Error("quest_not_dismissible", "Only inactive or finished quests can be removed from the journal.");
            }

            toDismiss.Add(authored.QuestId);
        }
        else if (world.RadiantQuests.TryGetValue(requestedId, out var radiant))
        {
            if (radiant.Status is RadiantQuestStatus.Available or RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn)
            {
                return Error("quest_not_dismissible", "Only inactive or finished quests can be removed from the journal.");
            }

            toDismiss.Add(radiant.QuestId);
        }
        else
        {
            return Error("quest_not_found", $"Quest '{requestedId}' was not found.");
        }

        var flags = new Dictionary<string, bool>(state.WorldState?.Flags ?? new Dictionary<string, bool>(), StringComparer.OrdinalIgnoreCase);
        foreach (var questId in toDismiss.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            flags[DismissedQuestFlagPrefix + questId] = true;
        }

        var updated = state with { WorldState = (state.WorldState ?? new WorldState()) with { Flags = flags } };
        session.SetState(updated);
        session.RequestAutosave();
        return this.BuildQuestJournalResponse(session, updated, content, world);
    }

    private static bool IsQuestDismissed(GameState state, string questId)
        => state.WorldState is not null &&
           state.WorldState.Flags.TryGetValue(DismissedQuestFlagPrefix + questId, out var dismissed) &&
           dismissed;

    private static bool IsTerminalQuestStatus(string? status)
        => status is not null &&
           (string.Equals(status, "Completed", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Expired", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Reassigned", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Abandoned", StringComparison.OrdinalIgnoreCase));

    private QuestJournalResponse BuildQuestJournalResponse(
        GameSession session,
        GameState state,
        GameContent content,
        SessionWorldRuntime world)
    {
        _ = session;
        var effectiveTracked = this.GetEffectiveTrackedQuestId(state, content, world);
        var entries = new List<QuestJournalEntryMessage>();
        foreach (var q in world.Quests.Values)
        {
            if (!content.Quests.TryGetValue(q.QuestId, out var def) || IsQuestDismissed(state, q.QuestId))
            {
                continue;
            }

            var isActive = string.Equals(q.Status, "Active", StringComparison.OrdinalIgnoreCase);
            var stage = def.Stages.FirstOrDefault(s => string.Equals(s.Id, q.StageId, StringComparison.OrdinalIgnoreCase));
            var stageRef = isActive ? this.ResolveAuthoredStageLocationRef(stage, content, world) : null;
            var objectives = stage?.Objectives?.Select(o =>
            {
                var count = q.ObjectiveCounts.GetValueOrDefault(o.Id);
                var objectiveRef = isActive
                    ? this.ResolveAuthoredObjectiveLocationRef(o, stageRef, content, world)
                    : null;
                return new QuestObjectiveMessage
                {
                    ObjectiveId = o.Id,
                    Description = o.Description,
                    CurrentCount = count,
                    RequiredCount = o.RequiredCount,
                    Completed = count >= o.RequiredCount,
                    Optional = o.Optional,
                    Location = this.BuildQuestLocationMessage(state, content, world, objectiveRef),
                };
            }).ToArray() ?? Array.Empty<QuestObjectiveMessage>();

            entries.Add(new QuestJournalEntryMessage
            {
                QuestId = def.Id,
                Name = def.Name,
                Description = def.Description,
                Status = q.Status,
                StageName = stage?.Name ?? q.StageId,
                StageDescription = stage?.Description ?? string.Empty,
                Objectives = objectives,
                Location = this.BuildQuestLocationMessage(state, content, world, stageRef),
                IsTracked = string.Equals(effectiveTracked, q.QuestId, StringComparison.OrdinalIgnoreCase),
            });
        }

        var nowSeconds = state.Clock.ElapsedSeconds;
        foreach (var radiant in world.RadiantQuests.Values
            .Where(q => q.Status != RadiantQuestStatus.Available && !IsQuestDismissed(state, q.QuestId))
            .OrderBy(q => q.QuestId, StringComparer.Ordinal))
        {
            var isActive = radiant.Status is RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn;
            var primaryRef = isActive ? this.ResolveRadiantPrimaryLocationRef(radiant, content, world) : null;
            entries.Add(new QuestJournalEntryMessage
            {
                QuestId = radiant.QuestId,
                Name = radiant.Title,
                Description = radiant.Summary,
                Status = radiant.Status.ToString(),
                StageName = radiant.Status switch
                {
                    RadiantQuestStatus.ReadyToTurnIn => "Ready to Turn In",
                    RadiantQuestStatus.Active => "In Progress",
                    _ => radiant.Status.ToString(),
                },
                StageDescription = $"Given by {radiant.GiverName} in {radiant.GiverSettlementName}",
                Objectives = radiant.Objectives.Select(o => new QuestObjectiveMessage
                {
                    ObjectiveId = o.ObjectiveId,
                    Description = o.Description,
                    CurrentCount = o.CurrentCount,
                    RequiredCount = o.RequiredCount,
                    Completed = o.Completed,
                    Optional = o.Optional,
                    Location = isActive
                        ? this.BuildQuestLocationMessage(state, content, world, this.ResolveRadiantObjectiveLocationRef(radiant, o, content, world))
                        : null,
                }).ToArray(),
                Location = this.BuildQuestLocationMessage(state, content, world, primaryRef),
                IsTracked = string.Equals(effectiveTracked, radiant.QuestId, StringComparison.OrdinalIgnoreCase),
                ExpiresAtSeconds = isActive ? radiant.ExpiresAtSeconds : null,
                RemainingSeconds = isActive && radiant.ExpiresAtSeconds is { } expiresAt
                    ? Math.Max(0, expiresAt - nowSeconds)
                    : null,
                CooldownUntilSeconds = !isActive ? radiant.CooldownUntilSeconds : null,
                CooldownRemainingSeconds = !isActive && radiant.CooldownUntilSeconds is { } cooldownUntil
                    ? Math.Max(0, cooldownUntil - nowSeconds)
                    : null,
            });
        }

        return new QuestJournalResponse
        {
            Quests = entries.ToArray(),
            TrackedQuestId = effectiveTracked,
            Snapshot = this.BuildGameSnapshot(state),
        };
    }

    private sealed record QuestLocationReference(string? SiteId, string? SceneId, string? DisplayName, string? RegionId = null);

    private string? GetEffectiveTrackedQuestId(GameState state, GameContent content, SessionWorldRuntime world)
    {
        _ = content;
        if (string.IsNullOrWhiteSpace(state.TrackedQuestId))
        {
            return null;
        }

        if (world.Quests.TryGetValue(state.TrackedQuestId, out var authored))
        {
            return string.Equals(authored.Status, "Active", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(authored.Status, "ReadyToTurnIn", StringComparison.OrdinalIgnoreCase)
                ? authored.QuestId
                : null;
        }

        if (world.RadiantQuests.TryGetValue(state.TrackedQuestId, out var radiant))
        {
            return radiant.Status is RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn
                ? radiant.QuestId
                : null;
        }

        return null;
    }

    private QuestLocationReference? ResolveAuthoredStageLocationRef(
        QuestStageDefinition? stage,
        GameContent content,
        SessionWorldRuntime world)
    {
        if (stage is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(stage.LocationSceneId))
        {
            return this.ResolveLocationRefFromSceneId(stage.LocationSceneId, content, world);
        }

        foreach (var objective in stage.Objectives ?? Array.Empty<QuestObjectiveDefinition>())
        {
            if (objective.Kind == QuestObjectiveKind.Visit &&
                !string.IsNullOrWhiteSpace(objective.TargetId))
            {
                var refFromVisit = this.ResolveLocationRefFromSceneId(objective.TargetId, content, world);
                if (refFromVisit is not null)
                {
                    return refFromVisit;
                }
            }
        }

        return null;
    }

    private QuestLocationReference? ResolveAuthoredObjectiveLocationRef(
        QuestObjectiveDefinition objective,
        QuestLocationReference? stageRef,
        GameContent content,
        SessionWorldRuntime world)
    {
        if (objective.Kind == QuestObjectiveKind.Visit &&
            !string.IsNullOrWhiteSpace(objective.TargetId))
        {
            var targetRef = this.ResolveLocationRefFromSceneId(objective.TargetId, content, world);
            if (targetRef is not null)
            {
                return targetRef;
            }
        }

        return stageRef;
    }

    private QuestLocationReference? ResolveRadiantPrimaryLocationRef(
        RadiantQuestInstance radiant,
        GameContent content,
        SessionWorldRuntime world)
    {
        if (radiant.Status == RadiantQuestStatus.ReadyToTurnIn)
        {
            return this.ResolveRadiantGiverLocationRef(radiant, content, world);
        }

        foreach (var objective in radiant.Objectives.Where(o => !o.Optional && !o.Completed))
        {
            var target = radiant.FindTarget(objective.TargetSlotId);
            var targetRef = this.ResolveRadiantTargetLocationRef(target, content, world);
            if (targetRef is not null)
            {
                return targetRef;
            }
        }

        return this.ResolveRadiantGiverLocationRef(radiant, content, world);
    }

    private QuestLocationReference? ResolveRadiantObjectiveLocationRef(
        RadiantQuestInstance radiant,
        RadiantQuestObjectiveState objective,
        GameContent content,
        SessionWorldRuntime world)
        => this.ResolveRadiantTargetLocationRef(radiant.FindTarget(objective.TargetSlotId), content, world);

    private QuestLocationReference? ResolveRadiantGiverLocationRef(
        RadiantQuestInstance radiant,
        GameContent content,
        SessionWorldRuntime world)
    {
        if (!string.IsNullOrWhiteSpace(radiant.GiverSiteId) &&
            world.OverlandMap?.Sites.TryGetValue(radiant.GiverSiteId, out var site) == true)
        {
            return new QuestLocationReference(site.SiteId, site.IsSettlement ? $"scene-{site.SiteId}" : site.SiteId, site.Name);
        }

        return string.IsNullOrWhiteSpace(radiant.GiverSceneId)
            ? null
            : this.ResolveLocationRefFromSceneId(radiant.GiverSceneId, content, world);
    }

    private QuestLocationReference? ResolveRadiantTargetLocationRef(
        BoundQuestTarget? target,
        GameContent content,
        SessionWorldRuntime world)
    {
        if (target is null)
        {
            return null;
        }

        if (world.OverlandMap?.Sites.TryGetValue(target.TargetId, out var site) == true &&
            target.TargetKind is QuestTargetKind.Site or QuestTargetKind.Poi)
        {
            return new QuestLocationReference(site.SiteId, site.IsSettlement ? $"scene-{site.SiteId}" : site.SiteId, site.Name);
        }

        if (!string.IsNullOrWhiteSpace(target.SceneId))
        {
            var sceneRef = this.ResolveLocationRefFromSceneId(target.SceneId, content, world);
            if (sceneRef is not null)
            {
                return sceneRef;
            }
        }

        if (world.OverlandMap?.Sites.TryGetValue(target.TargetId, out var targetSite) == true)
        {
            return new QuestLocationReference(targetSite.SiteId, targetSite.IsSettlement ? $"scene-{targetSite.SiteId}" : targetSite.SiteId, targetSite.Name);
        }

        if (!string.IsNullOrWhiteSpace(target.RegionId) &&
            target.TargetKind is QuestTargetKind.Monster or QuestTargetKind.MonsterType or QuestTargetKind.Region)
        {
            return new QuestLocationReference(null, null, ResolveRegionDisplayName(target.RegionId, content, world), target.RegionId);
        }

        return null;
    }

    private static string ResolveRegionDisplayName(string regionId, GameContent content, SessionWorldRuntime world)
    {
        var regionName = content.WorldStates.Values
            .SelectMany(ws => ws.Regions ?? Array.Empty<WorldRegionDefinition>())
            .FirstOrDefault(region => string.Equals(region.Id, regionId, StringComparison.OrdinalIgnoreCase))?.Name;
        if (string.IsNullOrWhiteSpace(regionName) &&
            content.WorldgenThemes.TryGetValue(world.OverlandMap?.PrimaryThemeId ?? string.Empty, out var theme))
        {
            regionName = theme.Name;
        }

        return string.IsNullOrWhiteSpace(regionName) ? regionId : regionName;
    }

    private QuestLocationReference? ResolveLocationRefFromSceneId(
        string sceneId,
        GameContent content,
        SessionWorldRuntime world)
    {
        if (string.IsNullOrWhiteSpace(sceneId))
        {
            return null;
        }

        if (TryResolveOverlandSiteForScene(sceneId, world.OverlandMap, out var site))
        {
            return new QuestLocationReference(site!.SiteId, site.IsSettlement ? $"scene-{site.SiteId}" : site.SiteId, site.Name);
        }

        if (content.Scenes.TryGetValue(sceneId, out var scene))
        {
            return new QuestLocationReference(null, scene.Id, scene.Name);
        }

        return null;
    }

    private static bool TryResolveOverlandSiteForScene(
        string sceneId,
        OverlandMap? map,
        out OverlandSite? site)
    {
        site = null;
        if (map is null || string.IsNullOrWhiteSpace(sceneId))
        {
            return false;
        }

        if (sceneId.StartsWith("scene-", StringComparison.OrdinalIgnoreCase))
        {
            var siteId = sceneId["scene-".Length..];
            return map.Sites.TryGetValue(siteId, out site);
        }

        return map.Sites.TryGetValue(sceneId, out site);
    }

    private QuestLocationMessage? BuildQuestLocationMessage(
        GameState state,
        GameContent content,
        SessionWorldRuntime world,
        QuestLocationReference? reference)
    {
        if (reference is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(reference.RegionId))
        {
            return new QuestLocationMessage
            {
                Name = string.IsNullOrWhiteSpace(reference.DisplayName) ? reference.RegionId! : reference.DisplayName,
                Kind = "Region",
                IsKnown = true,
                IsHere = false,
            };
        }

        if (!string.IsNullOrWhiteSpace(reference.SiteId) &&
            world.OverlandMap?.Sites.TryGetValue(reference.SiteId, out var site) == true)
        {
            return this.BuildSiteQuestLocationMessage(state, content, world, site);
        }

        if (!string.IsNullOrWhiteSpace(reference.SceneId))
        {
            var name = reference.DisplayName;
            if (string.IsNullOrWhiteSpace(name) && content.Scenes.TryGetValue(reference.SceneId, out var scene))
            {
                name = scene.Name;
            }

            return new QuestLocationMessage
            {
                SceneId = reference.SceneId,
                Name = name ?? reference.SceneId,
                Kind = "Scene",
                IsKnown = true,
                IsHere = string.Equals(state.CurrentSceneId, reference.SceneId, StringComparison.OrdinalIgnoreCase),
            };
        }

        return null;
    }

    private QuestLocationMessage BuildSiteQuestLocationMessage(
        GameState state,
        GameContent content,
        SessionWorldRuntime world,
        OverlandSite site)
    {
        var procedural = state.ProceduralWorld;
        var record = procedural?.RealizedSites.GetValueOrDefault(site.SiteId);
        var isKnown = record?.Discovered == true;
        var message = new QuestLocationMessage
        {
            SiteId = site.SiteId,
            SceneId = site.IsSettlement ? $"scene-{site.SiteId}" : site.SiteId,
            Name = site.Name,
            Kind = "OverlandSite",
            IsKnown = isKnown,
            IsVisited = record?.Visited == true,
            IsCleared = record?.Cleared == true,
        };

        if (!isKnown)
        {
            return message;
        }

        message.X = site.X;
        message.Y = site.Y;
        if (IsPartyAtSiteScene(state, site))
        {
            message.IsHere = true;
        }

        if (procedural?.PartyOverlandPosition is { } position)
        {
            var dx = site.X - position.X;
            var dy = site.Y - position.Y;
            if (dx == 0 && dy == 0)
            {
                message.IsHere = true;
            }
            else
            {
                var (label, degrees) = ComputeBearingLabel(dx, dy);
                message.BearingLabel = label;
                message.BearingDegrees = degrees;
            }
        }

        if (world.OverlandMap is { } map)
        {
            var preview = OverlandTravelRules.PreviewTravel(state, map, content, site.X, site.Y);
            if (preview.Success)
            {
                message.DistanceMiles = preview.DistanceMiles;
                message.EtaFastSeconds = preview.PaceOptions.FirstOrDefault(p => p.Pace == TravelPace.Fast)?.ElapsedSeconds;
                message.EtaNormalSeconds = preview.PaceOptions.FirstOrDefault(p => p.Pace == TravelPace.Normal)?.ElapsedSeconds;
                message.EtaSlowSeconds = preview.PaceOptions.FirstOrDefault(p => p.Pace == TravelPace.Slow)?.ElapsedSeconds;
                if (preview.Arrived)
                {
                    message.IsHere = true;
                }
            }
        }

        return message;
    }

    private static bool IsPartyAtSiteScene(GameState state, OverlandSite site)
    {
        if (string.IsNullOrWhiteSpace(state.CurrentSceneId))
        {
            return false;
        }

        return string.Equals(state.CurrentSceneId, site.SiteId, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(state.CurrentSceneId, $"scene-{site.SiteId}", StringComparison.OrdinalIgnoreCase);
    }

    private static (string Label, int Degrees) ComputeBearingLabel(int dx, int dy)
    {
        var degrees = Math.Atan2(dx, -dy) * 180.0 / Math.PI;
        if (degrees < 0)
        {
            degrees += 360.0;
        }

        var rounded = ((int)Math.Round(degrees, MidpointRounding.AwayFromZero)) % 360;
        var labels = new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        var index = (int)Math.Round(degrees / 45.0, MidpointRounding.AwayFromZero) % 8;
        return (labels[index], rounded);
    }

    private GameTrackedQuestMessage? BuildTrackedQuestMessage(
        GameState state,
        GameContent content,
        SessionWorldRuntime world)
    {
        var trackedId = this.GetEffectiveTrackedQuestId(state, content, world);
        if (string.IsNullOrWhiteSpace(trackedId))
        {
            return null;
        }

        if (content.Quests.TryGetValue(trackedId, out var def) &&
            world.Quests.TryGetValue(trackedId, out var entry))
        {
            var stage = def.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
            var objectives = (stage?.Objectives ?? Array.Empty<QuestObjectiveDefinition>())
                .Select(o =>
                {
                    var count = entry.ObjectiveCounts.GetValueOrDefault(o.Id);
                    return (o.Description, count, o.RequiredCount, count >= o.RequiredCount, o.Optional);
                })
                .ToArray();
            var locationRef = this.ResolveAuthoredStageLocationRef(stage, content, world);
            return new GameTrackedQuestMessage
            {
                QuestId = def.Id,
                Name = def.Name,
                StageName = stage?.Name ?? entry.StageId,
                Status = entry.Status,
                ObjectiveText = FormatTrackedObjectiveText(objectives, readyToTurnIn: false),
                Location = this.BuildQuestLocationMessage(state, content, world, locationRef),
            };
        }

        if (world.RadiantQuests.TryGetValue(trackedId, out var radiant))
        {
            var objectives = radiant.Objectives
                .Select(o => (o.Description, o.CurrentCount, o.RequiredCount, o.Completed, o.Optional))
                .ToArray();
            return new GameTrackedQuestMessage
            {
                QuestId = radiant.QuestId,
                Name = radiant.Title,
                StageName = radiant.Status switch
                {
                    RadiantQuestStatus.ReadyToTurnIn => "Ready to Turn In",
                    RadiantQuestStatus.Active => "In Progress",
                    _ => radiant.Status.ToString(),
                },
                Status = radiant.Status.ToString(),
                ObjectiveText = FormatTrackedObjectiveText(objectives, readyToTurnIn: radiant.Status == RadiantQuestStatus.ReadyToTurnIn),
                Location = this.BuildQuestLocationMessage(
                    state,
                    content,
                    world,
                    this.ResolveRadiantPrimaryLocationRef(radiant, content, world)),
            };
        }

        return null;
    }

    private static string FormatTrackedObjectiveText(
        IReadOnlyList<(string Description, int Current, int Required, bool Completed, bool Optional)> objectives,
        bool readyToTurnIn)
    {
        var required = objectives.Where(o => !o.Optional).ToArray();
        var incomplete = required.Where(o => !o.Completed).ToArray();
        if (incomplete.Length == 0)
        {
            return readyToTurnIn ? "Ready to turn in" : string.Empty;
        }

        var first = incomplete[0];
        var progress = $"{first.Description} ({first.Current}/{first.Required})";
        if (incomplete.Length > 1)
        {
            var done = required.Length - incomplete.Length;
            return $"{progress} (+{incomplete.Length - 1} more; {done}/{required.Length} objectives)";
        }

        return progress;
    }

    private (Dictionary<string, List<string>> ActiveSites, string? TrackedSiteId) BuildQuestSiteIndex(
        GameState state,
        GameContent content,
        SessionWorldRuntime world)
    {
        var activeSites = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in world.Quests.Values.Where(q =>
                     string.Equals(q.Status, "Active", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(q.Status, "ReadyToTurnIn", StringComparison.OrdinalIgnoreCase)))
        {
            if (!content.Quests.TryGetValue(entry.QuestId, out var def))
            {
                continue;
            }

            var stage = def.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
            var reference = this.ResolveAuthoredStageLocationRef(stage, content, world);
            if (reference?.SiteId is { Length: > 0 } siteId)
            {
                if (!activeSites.TryGetValue(siteId, out var ids))
                {
                    ids = new List<string>();
                    activeSites[siteId] = ids;
                }

                ids.Add(entry.QuestId);
            }
        }

        foreach (var radiant in world.RadiantQuests.Values.Where(q => q.Status is RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn))
        {
            var reference = this.ResolveRadiantPrimaryLocationRef(radiant, content, world);
            if (reference?.SiteId is { Length: > 0 } siteId)
            {
                if (!activeSites.TryGetValue(siteId, out var ids))
                {
                    ids = new List<string>();
                    activeSites[siteId] = ids;
                }

                ids.Add(radiant.QuestId);
            }
        }

        string? trackedSiteId = null;
        var trackedId = this.GetEffectiveTrackedQuestId(state, content, world);
        if (!string.IsNullOrWhiteSpace(trackedId))
        {
            QuestLocationReference? trackedRef = null;
            if (content.Quests.TryGetValue(trackedId, out var def) && world.Quests.TryGetValue(trackedId, out var entry))
            {
                var stage = def.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
                trackedRef = this.ResolveAuthoredStageLocationRef(stage, content, world);
            }
            else if (world.RadiantQuests.TryGetValue(trackedId, out var radiant))
            {
                trackedRef = this.ResolveRadiantPrimaryLocationRef(radiant, content, world);
            }

            trackedSiteId = trackedRef?.SiteId;
        }

        return (activeSites, trackedSiteId);
    }

    private object HandleGetMerchantInventory(GetMerchantInventoryRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var sessionContent = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(session.State.GameId, sessionContent);
        MerchantDefinition? merchant = world.FindGeneratedMerchant(request.MerchantId)?.Definition;
        if (merchant is null && !sessionContent.Merchants.TryGetValue(request.MerchantId, out merchant))
        {
            return Error("merchant_not_found", $"Merchant '{request.MerchantId}' was not found.");
        }

        var actor = this.ResolveControlledCharacter(session.State, request.PlayerId);
        if (actor is null)
        {
            return Error("character_not_found", "Controlled character not found.");
        }

        if (merchant.X.HasValue && merchant.Y.HasValue &&
            session.State.Exploration is not null &&
            session.State.Exploration.Positions.TryGetValue(actor.Id, out var shopperPos))
        {
            var merchantZ = merchant.Z ?? 0;
            if (!IsAdjacent(shopperPos, merchant.X.Value, merchant.Y.Value, merchantZ))
            {
                return Error("too_far", $"Move next to {merchant.Name} ({merchant.X.Value},{merchant.Y.Value},{merchantZ}) to trade.");
            }
        }

        var radiantFeedback = new List<string>();
        var interactionState = session.State;
        (interactionState, actor) = world.RecordNpcInteracted(merchant.Id, interactionState, actor, sessionContent, radiantFeedback);
        (interactionState, actor) = world.SyncRadiantInventory(interactionState, actor, sessionContent, radiantFeedback);
        if (radiantFeedback.Count > 0)
        {
            session.SetState(interactionState);
            foreach (var line in radiantFeedback)
            {
                this.AppendSessionLog(interactionState.GameId, line);
            }
        }

        var mState = world.GetOrCreateMerchantState(merchant);
        var buyMult = merchant.TradePolicy?.BuyPriceMultiplier ?? 1.0;
        var sellMult = merchant.TradePolicy?.SellEquipmentFraction ?? 0.5;

        var stock = mState.Stock
            .Where(kvp => kvp.Value > 0 && sessionContent.Items.ContainsKey(kvp.Key))
            .Select(kvp =>
            {
                var item = sessionContent.Items[kvp.Key];
                var price = Math.Max(1, (int)Math.Round(Math.Max(1, item.Value) * buyMult));
                return new MerchantStockItemMessage
                {
                    ItemId = item.Id,
                    Name = item.Name,
                    Quantity = kvp.Value,
                    PriceCopper = price,
                    Detail = this.BuildItemDetailMessage(item, new ItemEntry(item.Id, kvp.Value)),
                };
            })
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var sellable = new List<MerchantSellableItemMessage>();
        for (var i = 0; i < actor.Inventory.Items.Count; i++)
        {
            var entry = actor.Inventory.Items[i];
            if (!sessionContent.Items.TryGetValue(entry.ItemId, out var item))
            {
                continue;
            }

            var entryId = entry.InstanceId ?? $"entry-{i}";
            var sellPrice = Math.Max(1, (int)Math.Round(Math.Max(1, item.Value) * sellMult));
            sellable.Add(new MerchantSellableItemMessage
            {
                ItemId = item.Id,
                Name = item.Name,
                Quantity = entry.Quantity,
                SellPriceCopper = sellPrice,
                EntryId = entryId,
                Detail = this.BuildItemDetailMessage(item, entry),
                IsEquipped = actor.Inventory.Equipped.Any(equipped => string.Equals(equipped.EntryId, entryId, StringComparison.Ordinal)),
                IsAttuned = actor.Inventory.AttunedIds.Contains(entryId, StringComparer.Ordinal),
                UnsellableReason = entry.Contents is { Count: > 0 } ? "Empty before selling." : null,
                Charges = entry.Charges,
            });
        }

        sellable = sellable
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.EntryId, StringComparer.Ordinal)
            .ToList();

        var buyback = mState.Buyback
            .Where(entry => entry.Entry.Quantity > 0 && sessionContent.Items.ContainsKey(entry.Entry.ItemId))
            .Select(entry =>
            {
                var item = sessionContent.Items[entry.Entry.ItemId];
                return new MerchantBuybackItemMessage
                {
                    BuybackId = entry.BuybackId,
                    ItemId = item.Id,
                    Name = item.Name,
                    Quantity = entry.Entry.Quantity,
                    UnitPriceCopper = entry.UnitPriceCopper,
                    Charges = entry.Entry.Charges,
                    Detail = this.BuildItemDetailMessage(item, entry.Entry),
                };
            })
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.BuybackId, StringComparer.Ordinal)
            .ToArray();

        var services = (merchant.ServiceIds ?? Array.Empty<string>())
            .Where(id => sessionContent.Services.ContainsKey(id))
            .Select(id =>
            {
                var svc = sessionContent.Services[id];
                return new MerchantServiceMessage
                {
                    ServiceId = svc.Id,
                    Name = svc.Name,
                    Description = svc.Description,
                    CostCopper = svc.BaseCostCopper,
                };
            })
            .ToArray();

        var recipes = (merchant.RecipeIds ?? Array.Empty<string>())
            .Where(id => sessionContent.CraftingRecipes.ContainsKey(id))
            .Select(id =>
            {
                var recipe = sessionContent.CraftingRecipes[id];
                var output = sessionContent.Items.TryGetValue(recipe.OutputItemId, out var outputItem) ? outputItem : null;
                var requiredTools = (recipe.RequiredToolItemIds ?? Array.Empty<string>())
                    .Select(toolId => sessionContent.Items.TryGetValue(toolId, out var tool) ? tool.Name : toolId)
                    .ToArray();
                return new MerchantRecipeMessage
                {
                    RecipeId = recipe.Id,
                    Name = recipe.Name,
                    Description = recipe.Description,
                    OutputItemId = recipe.OutputItemId,
                    OutputName = output?.Name ?? recipe.OutputItemId,
                    OutputQuantity = Math.Max(1, recipe.OutputQuantity),
                    RawMaterialCostCopper = recipe.RawMaterialCostCopper,
                    CommissionFeeCopper = recipe.CommissionFeeCopper,
                    TotalCostCopper = recipe.RawMaterialCostCopper + recipe.CommissionFeeCopper,
                    CraftingHours = recipe.CraftingHours > 0 ? recipe.CraftingHours : recipe.CraftingDays * 8.0,
                    RequiredTools = requiredTools,
                };
            })
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new MerchantInventoryResponse
        {
            MerchantId = merchant.Id,
            MerchantName = merchant.Name,
            Description = merchant.Description,
            MerchantCopper = mState.Copper,
            PlayerCopper = (int)Math.Min(int.MaxValue, actor.Inventory.Currency.TotalCopper),
            Stock = stock,
            SellableItems = sellable.ToArray(),
            Services = services,
            Buyback = buyback,
            PlayerDetail = this.BuildCharacterDetail(interactionState, actor),
            Recipes = recipes,
        };
    }

    private object HandleMerchantTrade(MerchantTradeRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var sessionContent = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(state.GameId, sessionContent);
        MerchantDefinition? merchant = world.FindGeneratedMerchant(request.MerchantId)?.Definition;
        if (merchant is null && !sessionContent.Merchants.TryGetValue(request.MerchantId, out merchant))
        {
            return this.ActionResult(false, $"Merchant '{request.MerchantId}' not found.", this.BuildGameSnapshot(state));
        }

        var actor = this.ResolveControlledCharacter(state, request.PlayerId);
        if (actor is null)
        {
            return this.ActionResult(false, "Controlled character not found.", this.BuildGameSnapshot(state));
        }

        if (merchant.X.HasValue && merchant.Y.HasValue &&
            state.Exploration is not null &&
            state.Exploration.Positions.TryGetValue(actor.Id, out var traderPos))
        {
            var merchantZ = merchant.Z ?? 0;
            if (!IsAdjacent(traderPos, merchant.X.Value, merchant.Y.Value, merchantZ))
            {
                return this.ActionResult(false, $"Move next to {merchant.Name} ({merchant.X.Value},{merchant.Y.Value},{merchantZ}) to trade.", this.BuildGameSnapshot(state));
            }
        }

        if (request.Quantity < 1)
        {
            return this.ActionResult(false, "Quantity must be at least 1.", this.BuildGameSnapshot(state));
        }

        var tradeFeedback = new List<string>();
        (state, actor) = world.RecordNpcInteracted(merchant.Id, state, actor, sessionContent, tradeFeedback);
        (state, actor) = world.SyncRadiantInventory(state, actor, sessionContent, tradeFeedback);
        if (tradeFeedback.Count > 0)
        {
            session.SetState(state);
            foreach (var line in tradeFeedback)
            {
                this.AppendSessionLog(state.GameId, line);
            }
        }

        var mState = world.GetOrCreateMerchantState(merchant);
        var qty = request.Quantity;
        var buyMult = merchant.TradePolicy?.BuyPriceMultiplier ?? 1.0;
        var sellMult = merchant.TradePolicy?.SellEquipmentFraction ?? 0.5;

        if (string.Equals(request.Action, "buy", StringComparison.OrdinalIgnoreCase))
        {
            if (!sessionContent.Items.TryGetValue(request.TargetId, out var item))
            {
                return this.ActionResult(false, $"Unknown item '{request.TargetId}'.", this.BuildGameSnapshot(state));
            }

            if (mState.Stock.GetValueOrDefault(item.Id) < qty)
            {
                return this.ActionResult(false, $"{merchant.Name} does not have {qty}x {item.Name} in stock.", this.BuildGameSnapshot(state));
            }

            var unitPrice = Math.Max(1, (int)Math.Round(Math.Max(1, item.Value) * buyMult));
            var totalCost = (long)unitPrice * qty;
            if (totalCost > int.MaxValue - mState.Copper)
            {
                return this.ActionResult(false, "That purchase would overflow the merchant's coin balance.", this.BuildGameSnapshot(state));
            }

            var payment = InventoryRules.PayCurrency(actor.Inventory, totalCost);
            if (!payment.Success)
            {
                return this.ActionResult(false, $"Not enough coin to buy {qty}x {item.Name} (need {totalCost} cp; you have {actor.Inventory.Currency.TotalCopper} cp).", this.BuildGameSnapshot(state));
            }

            var updatedInv = InventoryRules.AddItem(payment.Inventory, sessionContent.Items, item.Id, qty).Inventory;
            mState.Stock[item.Id] -= qty;
            mState.Copper += (int)totalCost;
            var updatedActor = actor with { Inventory = updatedInv };
            var updatedChars = new Dictionary<Guid, Character>(state.Characters) { [updatedActor.Id] = updatedActor };
            state = state with { Characters = updatedChars };
            session.SetState(state);
            var msg = $"Bought {qty}x {item.Name} from {merchant.Name} for {totalCost} cp.";
            this.AppendSessionLog(state.GameId, msg);
            return this.ActionResult(true, msg, this.BuildGameSnapshot(state));
        }

        if (string.Equals(request.Action, "sell", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryFindTopLevelInventoryEntry(actor.Inventory, request.TargetId, out var entry))
            {
                return this.ActionResult(false, "Inventory entry was not found.", this.BuildGameSnapshot(state));
            }

            if (!sessionContent.Items.TryGetValue(entry.ItemId, out var item))
            {
                return this.ActionResult(false, $"Unknown item '{entry.ItemId}'.", this.BuildGameSnapshot(state));
            }

            if (entry.Contents is { Count: > 0 })
            {
                return this.ActionResult(false, $"Empty {item.Name} before selling it.", this.BuildGameSnapshot(state));
            }

            if (qty > entry.Quantity)
            {
                return this.ActionResult(false, $"You do not have {qty}x {item.Name} to sell.", this.BuildGameSnapshot(state));
            }

            var unitPayout = Math.Max(1, (int)Math.Round(Math.Max(1, item.Value) * sellMult));
            var payout = (long)unitPayout * qty;
            if (payout > mState.Copper)
            {
                return this.ActionResult(false, $"{merchant.Name} does not have enough coin ({mState.Copper} cp).", this.BuildGameSnapshot(state));
            }

            var soldEntryId = entry.InstanceId ?? request.TargetId;
            InventoryState removedInv;
            try
            {
                removedInv = InventoryRules.RemoveItem(actor.Inventory, sessionContent.Items, soldEntryId, qty);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return this.ActionResult(false, ex.Message, this.BuildGameSnapshot(state));
            }

            removedInv = removedInv with
            {
                Equipment = removedInv.Equipped.Where(equipped => !string.Equals(equipped.EntryId, soldEntryId, StringComparison.Ordinal)).ToArray(),
                AttunedEntryIds = removedInv.AttunedIds.Where(id => !string.Equals(id, soldEntryId, StringComparison.Ordinal)).ToArray(),
            };
            var soldSnapshot = entry with
            {
                Quantity = qty,
                InstanceId = null,
                AttunementKey = null,
            };
            RecordBuybackSale(mState, soldSnapshot, unitPayout);
            var paidInv = InventoryRules.AddCurrency(removedInv, Currency.FromCopper(payout));
            mState.Copper -= (int)payout;
            var updatedActor = actor with { Inventory = paidInv };
            var updatedChars = new Dictionary<Guid, Character>(state.Characters) { [updatedActor.Id] = updatedActor };
            state = state with { Characters = updatedChars };
            session.SetState(state);
            var msg = $"Sold {qty}x {item.Name} to {merchant.Name} for {payout} cp.";
            this.AppendSessionLog(state.GameId, msg);
            return this.ActionResult(true, msg, this.BuildGameSnapshot(state));
        }

        if (string.Equals(request.Action, "buyback", StringComparison.OrdinalIgnoreCase))
        {
            var ledgerEntry = mState.Buyback.FirstOrDefault(item => string.Equals(item.BuybackId, request.TargetId, StringComparison.Ordinal));
            if (ledgerEntry is null)
            {
                return this.ActionResult(false, "That item is no longer available to buy back.", this.BuildGameSnapshot(state));
            }

            if (!sessionContent.Items.TryGetValue(ledgerEntry.Entry.ItemId, out var item))
            {
                return this.ActionResult(false, $"Unknown item '{ledgerEntry.Entry.ItemId}'.", this.BuildGameSnapshot(state));
            }

            if (qty > ledgerEntry.Entry.Quantity)
            {
                return this.ActionResult(false, $"{merchant.Name} only has {ledgerEntry.Entry.Quantity}x {item.Name} available to buy back.", this.BuildGameSnapshot(state));
            }

            var totalCost = (long)ledgerEntry.UnitPriceCopper * qty;
            if (totalCost > int.MaxValue - mState.Copper)
            {
                return this.ActionResult(false, "That buyback would overflow the merchant's coin balance.", this.BuildGameSnapshot(state));
            }

            var payment = InventoryRules.PayCurrency(actor.Inventory, totalCost);
            if (!payment.Success)
            {
                return this.ActionResult(false, $"Not enough coin to buy back {qty}x {item.Name} (need {totalCost} cp; you have {actor.Inventory.Currency.TotalCopper} cp).", this.BuildGameSnapshot(state));
            }

            var restore = InventoryRules.RestoreItem(payment.Inventory, sessionContent.Items, ledgerEntry.Entry with { Quantity = qty });
            ledgerEntry.Entry = ledgerEntry.Entry with { Quantity = ledgerEntry.Entry.Quantity - qty };
            if (ledgerEntry.Entry.Quantity <= 0)
            {
                mState.Buyback.Remove(ledgerEntry);
            }

            mState.Copper += (int)totalCost;
            var updatedActor = actor with { Inventory = restore.Inventory };
            var updatedChars = new Dictionary<Guid, Character>(state.Characters) { [updatedActor.Id] = updatedActor };
            state = state with { Characters = updatedChars };
            session.SetState(state);
            var msg = $"Bought back {qty}x {item.Name} from {merchant.Name} for {totalCost} cp.";
            this.AppendSessionLog(state.GameId, msg);
            return this.ActionResult(true, msg, this.BuildGameSnapshot(state));
        }

        if (string.Equals(request.Action, "service", StringComparison.OrdinalIgnoreCase))
        {
            if (qty != 1)
            {
                return this.ActionResult(false, "Services can only be purchased one at a time.", this.BuildGameSnapshot(state));
            }

            if (!sessionContent.Services.TryGetValue(request.TargetId, out var svc) ||
                !(merchant.ServiceIds ?? Array.Empty<string>()).Contains(svc.Id, StringComparer.OrdinalIgnoreCase))
            {
                return this.ActionResult(false, $"Unknown service '{request.TargetId}' for {merchant.Name}.", this.BuildGameSnapshot(state));
            }

            if (state.ActiveCombat is not null)
            {
                return this.ActionResult(false, "Cannot purchase services during combat.", this.BuildGameSnapshot(state));
            }

            if (svc.Category == ServiceCategory.Hireling)
            {
                var counterKey = $"service.active.{svc.Id}";
                var now = state.Clock.ElapsedSeconds;
                if (state.WorldState?.Counters.TryGetValue(counterKey, out var activeUntil) == true && activeUntil > now)
                {
                    return this.ActionResult(false, $"{svc.Name} is already active for another {activeUntil - now} seconds.", this.BuildGameSnapshot(state));
                }

                var hirePayment = InventoryRules.PayCurrency(actor.Inventory, svc.BaseCostCopper);
                if (!hirePayment.Success)
                {
                    return this.ActionResult(false, $"Not enough coin for {svc.Name} (need {svc.BaseCostCopper} cp).", this.BuildGameSnapshot(state));
                }

                var hiredActor = actor with { Inventory = hirePayment.Inventory };
                var counters = new Dictionary<string, int>(state.WorldState?.Counters ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase)
                {
                    [counterKey] = (int)Math.Min(int.MaxValue, now + (long)Math.Round(Math.Max(1.0, svc.DurationHours) * 3600.0)),
                };
                var hiredState = state with
                {
                    Characters = new Dictionary<Guid, Character>(state.Characters) { [actor.Id] = hiredActor },
                    WorldState = (state.WorldState ?? new WorldState()) with { Counters = counters },
                };
                mState.Copper += svc.BaseCostCopper;
                session.SetState(hiredState);
                session.RequestAutosave();
                var hiredMsg = $"Hired '{svc.Name}' from {merchant.Name} for {svc.BaseCostCopper} cp ({svc.DurationHours:0.#}h).";
                this.AppendSessionLog(hiredState.GameId, hiredMsg);
                return this.ActionResult(true, hiredMsg, this.BuildGameSnapshot(hiredState));
            }

            if (svc.Category == ServiceCategory.Lodging)
            {
                var restCheck = ExplorationRules.StartRest(state, sessionContent, RestKind.LongRest);
                if (!restCheck.Success)
                {
                    return this.ActionResult(false, restCheck.Error ?? "Could not rest at the inn.", this.BuildGameSnapshot(state));
                }

                var lodgePayment = InventoryRules.PayCurrency(actor.Inventory, svc.BaseCostCopper);
                if (!lodgePayment.Success)
                {
                    return this.ActionResult(false, $"Not enough coin for {svc.Name} (need {svc.BaseCostCopper} cp).", this.BuildGameSnapshot(state));
                }

                var restedActor = actor with { Inventory = lodgePayment.Inventory };
                var startState = restCheck.State with
                {
                    Characters = new Dictionary<Guid, Character>(restCheck.State.Characters) { [actor.Id] = restedActor },
                };
                var restSeconds = (long)Math.Round(Math.Max(1.0, svc.DurationHours > 0 ? svc.DurationHours : 8.0) * 3600.0);
                var advanced = ExplorationRules.AdvanceTime(startState, restSeconds);
                var completed = ExplorationRules.CompleteRest(advanced, sessionContent);
                if (!completed.Success)
                {
                    return this.ActionResult(false, completed.Error ?? "Could not complete lodging rest.", this.BuildGameSnapshot(state));
                }

                mState.Copper += svc.BaseCostCopper;
                var restedState = completed.State;
                session.SetState(restedState);
                session.RequestAutosave();
                var restMsg = $"Rented '{svc.Name}' at {merchant.Name} for {svc.BaseCostCopper} cp; rested {restSeconds / 3600.0:0.#}h.";
                this.AppendSessionLog(restedState.GameId, restMsg);
                return this.ActionResult(true, restMsg, this.BuildGameSnapshot(restedState));
            }

            if (svc.Category is ServiceCategory.Healing or ServiceCategory.Spellcasting ||
                svc.Id.Contains("cure", StringComparison.OrdinalIgnoreCase))
            {
                var healPayment = InventoryRules.PayCurrency(actor.Inventory, svc.BaseCostCopper);
                if (!healPayment.Success)
                {
                    return this.ActionResult(false, $"Not enough coin for {svc.Name} (need {svc.BaseCostCopper} cp).", this.BuildGameSnapshot(state));
                }

                var healedActor = actor with { Inventory = healPayment.Inventory };
                var sheet = state.GetCharacterSheet(healedActor.Id);
                healedActor = healedActor with { CurrentHp = sheet.MaxHp };
                mState.Copper += svc.BaseCostCopper;
                var healedState = state with { Characters = new Dictionary<Guid, Character>(state.Characters) { [actor.Id] = healedActor } };
                session.SetState(healedState);
                var healMsg = $"Purchased service '{svc.Name}' from {merchant.Name} for {svc.BaseCostCopper} cp.";
                this.AppendSessionLog(healedState.GameId, healMsg);
                return this.ActionResult(true, healMsg, this.BuildGameSnapshot(healedState));
            }

            return this.ActionResult(false, $"Service '{svc.Name}' has no implemented effect yet; no coin was charged.", this.BuildGameSnapshot(state));
        }

        if (string.Equals(request.Action, "commission", StringComparison.OrdinalIgnoreCase))
        {
            if (qty != 1)
            {
                return this.ActionResult(false, "Commissions can only be ordered one at a time.", this.BuildGameSnapshot(state));
            }

            if (!sessionContent.CraftingRecipes.TryGetValue(request.TargetId, out var recipe) ||
                !(merchant.RecipeIds ?? Array.Empty<string>()).Contains(recipe.Id, StringComparer.OrdinalIgnoreCase))
            {
                return this.ActionResult(false, $"{merchant.Name} does not offer commission '{request.TargetId}'.", this.BuildGameSnapshot(state));
            }

            if (!recipe.AllowMerchantCommission)
            {
                return this.ActionResult(false, $"Recipe '{recipe.Name}' cannot be commissioned.", this.BuildGameSnapshot(state));
            }

            if (state.ActiveCombat is not null)
            {
                return this.ActionResult(false, "Cannot commission crafting during combat.", this.BuildGameSnapshot(state));
            }

            var totalCost = recipe.RawMaterialCostCopper + recipe.CommissionFeeCopper;
            var commissionInventory = actor.Inventory;
            foreach (var ingredient in recipe.Ingredients ?? Array.Empty<RecipeIngredientDefinition>())
            {
                if (!ingredient.Consumed || ingredient.Quantity <= 0)
                {
                    continue;
                }

                var owned = InventoryRules.CountItem(commissionInventory, sessionContent.Items, ingredient.ItemId);
                if (owned < ingredient.Quantity)
                {
                    var ingredientName = sessionContent.Items.TryGetValue(ingredient.ItemId, out var ingredientDef) ? ingredientDef.Name : ingredient.ItemId;
                    return this.ActionResult(false, $"Commission requires {ingredient.Quantity}x {ingredientName} (you have {owned}).", this.BuildGameSnapshot(state));
                }

                commissionInventory = InventoryRules.RemoveItem(commissionInventory, sessionContent.Items, ingredient.ItemId, ingredient.Quantity);
            }

            var commissionPayment = InventoryRules.PayCurrency(commissionInventory, totalCost);
            if (!commissionPayment.Success)
            {
                return this.ActionResult(false, $"Not enough coin for commission '{recipe.Name}' (need {totalCost} cp; materials {recipe.RawMaterialCostCopper} cp + fee {recipe.CommissionFeeCopper} cp).", this.BuildGameSnapshot(state));
            }

            var added = InventoryRules.AddItem(commissionPayment.Inventory, sessionContent.Items, recipe.OutputItemId, Math.Max(1, recipe.OutputQuantity));
            var commissionedActor = actor with { Inventory = added.Inventory };
            mState.Copper += totalCost;
            var craftSeconds = (long)Math.Round(Math.Max(0.0, recipe.CraftingHours > 0 ? recipe.CraftingHours : recipe.CraftingDays * 8.0) * 3600.0);
            var commissionedState = state with
            {
                Characters = new Dictionary<Guid, Character>(state.Characters) { [actor.Id] = commissionedActor },
                Clock = state.Clock.AdvanceSeconds(craftSeconds),
            };
            session.SetState(commissionedState);
            session.RequestAutosave();
            var outputName = sessionContent.Items.TryGetValue(recipe.OutputItemId, out var outputDef) ? outputDef.Name : recipe.OutputItemId;
            var commissionMsg = $"{merchant.Name} completed commission '{recipe.Name}': received {Math.Max(1, recipe.OutputQuantity)}x {outputName} for {totalCost} cp ({craftSeconds / 3600.0:0.#}h).";
            this.AppendSessionLog(commissionedState.GameId, commissionMsg);
            return this.ActionResult(true, commissionMsg, this.BuildGameSnapshot(commissionedState));
        }

        return this.ActionResult(false, $"Unknown merchant trade action '{request.Action}'.", this.BuildGameSnapshot(state));
    }

    private static bool TryFindTopLevelInventoryEntry(InventoryState inventory, string entryId, out ItemEntry entry)
    {
        for (var i = 0; i < inventory.Items.Count; i++)
        {
            var candidate = inventory.Items[i];
            var candidateId = candidate.InstanceId ?? $"entry-{i}";
            if (string.Equals(candidateId, entryId, StringComparison.Ordinal))
            {
                entry = candidate;
                return true;
            }
        }

        entry = null!;
        return false;
    }

    private static void RecordBuybackSale(MerchantRuntimeState mState, ItemEntry soldSnapshot, int unitPayout)
    {
        var existing = mState.Buyback.FirstOrDefault(entry =>
            entry.UnitPriceCopper == unitPayout
            && InventoryRules.EntriesHaveSameState(entry.Entry, soldSnapshot));
        if (existing is not null)
        {
            existing.Entry = existing.Entry with { Quantity = existing.Entry.Quantity + soldSnapshot.Quantity };
            return;
        }

        var nextSuffix = 1;
        foreach (var entry in mState.Buyback)
        {
            const string prefix = "buyback-";
            if (entry.BuybackId.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(entry.BuybackId[prefix.Length..], out var parsed))
            {
                nextSuffix = Math.Max(nextSuffix, parsed + 1);
            }
        }

        mState.Buyback.Add(new MerchantBuybackRuntimeEntry
        {
            BuybackId = $"buyback-{nextSuffix}",
            Entry = soldSnapshot,
            UnitPriceCopper = unitPayout,
        });
    }

    private object HandleDismissActiveService(DismissActiveServiceRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        var actor = this.ResolveControlledCharacter(state, request.PlayerId);
        if (actor is null)
        {
            return this.ActionResult(false, "Controlled character not found.", this.BuildGameSnapshot(state));
        }

        if (string.IsNullOrWhiteSpace(request.ServiceId) || !content.Services.TryGetValue(request.ServiceId, out var service))
        {
            return this.ActionResult(false, $"Unknown service '{request.ServiceId}'.", this.BuildGameSnapshot(state));
        }

        if (state.ActiveCombat is not null)
        {
            return this.ActionResult(false, "Cannot dismiss services during combat.", this.BuildGameSnapshot(state));
        }

        var counterKey = $"service.active.{service.Id}";
        var counters = state.WorldState?.Counters;
        if (counters is null ||
            !counters.TryGetValue(counterKey, out var expiresAt) ||
            expiresAt <= state.Clock.ElapsedSeconds)
        {
            return this.ActionResult(false, $"Service '{service.Name}' is not active.", this.BuildGameSnapshot(state));
        }

        var updatedCounters = new Dictionary<string, int>(counters, StringComparer.OrdinalIgnoreCase);
        updatedCounters.Remove(counterKey);
        var updatedState = state with
        {
            WorldState = (state.WorldState ?? new WorldState()) with { Counters = updatedCounters },
        };
        session.SetState(updatedState);
        session.RequestAutosave();
        var msg = $"{actor.Name} dismisses {service.Name} ({Math.Max(0, (expiresAt - state.Clock.ElapsedSeconds) / 3600.0):0.#}h unused).";
        return this.ActionResult(true, msg, this.BuildGameSnapshot(updatedState));
    }

    private object HandleUseTool(UseToolRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var state = session.State;
        var content = session.EffectiveContent ?? this.Content;
        if (state.ActiveCombat is not null)
        {
            return this.ActionResult(false, "Tool-use checks are only available outside combat.", this.BuildGameSnapshot(state));
        }

        var actor = this.ResolveControlledCharacter(state, request.PlayerId);
        if (actor is null)
        {
            return this.ActionResult(false, "Controlled character not found.", this.BuildGameSnapshot(state));
        }

        if (!content.Items.TryGetValue(request.ItemId, out var item) || item.Type != ItemType.Tool)
        {
            return this.ActionResult(false, $"'{request.ItemId}' is not a tool item.", this.BuildGameSnapshot(state));
        }

        if (InventoryRules.CountItem(actor.Inventory, content.Items, item.Id) <= 0)
        {
            return this.ActionResult(false, $"You do not carry {item.Name}.", this.BuildGameSnapshot(state));
        }

        var ability = ResolveToolAbility(item);
        var dc = Math.Clamp(request.Dc ?? 15, 5, 30);
        var toolId = string.IsNullOrWhiteSpace(item.Mechanics?.ToolProficiencyId) ? item.Id : item.Mechanics!.ToolProficiencyId!;
        var context = ClassFeatureRules.CreateCheckContext(actor, content);
        var modifiers = CharacterEffectRules.GetCheckModifiers(actor, content, null, ability);
        var check = SkillRules.RollToolCheck(context, ability, toolId, dc, modifiers, state.Rng);
        var updatedState = state with
        {
            Rng = check.NextRngState,
            Clock = state.Clock.AdvanceSeconds(600),
        };
        session.SetState(updatedState);
        session.RequestAutosave();
        var proficiency = context.Proficiencies.Tools.Contains(toolId, StringComparer.OrdinalIgnoreCase)
            ? context.Proficiencies.ExpertiseTools.Contains(toolId, StringComparer.OrdinalIgnoreCase) ? "expertise" : "proficient"
            : "untrained";
        var msg = $"{actor.Name} uses {item.Name} ({proficiency} {ability} tool check {check.Total} vs DC {dc}): {(check.Success ? "success" : "failure")}.";
        return this.ActionResult(check.Success, msg, this.BuildGameSnapshot(updatedState));
    }

    private object HandleGetFactionsAndBounty(GetFactionsAndBountyRequest request)
    {
        var session = this.FindAuthorizedSession(request.PlayerId, request.GameId);
        if (session is null)
        {
            return Error("game_not_found", "Game session was not found or you are not a member.");
        }

        var sessionContent = session.EffectiveContent ?? this.Content;
        var world = this.GetWorldRuntime(session.State.GameId, sessionContent);

        var factions = world.ActiveFactions.Values.Select(f =>
        {
            var rep = world.FactionReputations.GetValueOrDefault(f.Id, 0);
            var tier = f.ReputationScale?.Tiers?.FirstOrDefault(t => rep >= t.MinValue && rep <= t.MaxValue);
            return new FactionStandingMessage
            {
                FactionId = f.Id,
                Name = f.Name,
                Reputation = rep,
                TierName = tier?.Name ?? "Neutral",
                GuardResponse = tier?.GuardResponse.ToString() ?? "Neutral",
            };
        }).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToArray();

        var jurisdictions = world.ActiveJurisdictions.Values.Select(j =>
        {
            var (heat, bounty) = world.Jurisdictions.GetValueOrDefault(j.Id, (0, 0));
            var tier = j.WantedScale?.Tiers?.FirstOrDefault(t => heat >= t.MinHeat && heat <= t.MaxHeat);
            return new JurisdictionStatusMessage
            {
                JurisdictionId = j.Id,
                Name = j.Name,
                Heat = heat,
                BountyCopper = bounty,
                WantedTier = tier?.Name ?? "Unaware",
            };
        }).OrderBy(j => j.Name, StringComparer.OrdinalIgnoreCase).ToArray();

        return new FactionsAndBountyResponse
        {
            Factions = factions,
            Jurisdictions = jurisdictions,
        };
    }

    private static bool IsAdjacent(GridPosition pos, int targetX, int targetY, int targetZ)
        => pos.Z == targetZ && Math.Max(Math.Abs(pos.X - targetX), Math.Abs(pos.Y - targetY)) <= 1;

    private static string? FindSceneOccupantAt(GameContent content, SessionWorldRuntime world, GameState state, GridPosition target)
    {
        var sceneId = state.CurrentSceneId;
        if (string.IsNullOrWhiteSpace(sceneId))
        {
            return null;
        }

        if (world.GeneratedCivics is not null)
        {
            var scene = content.Scenes.TryGetValue(sceneId, out var foundScene) ? foundScene : null;
            var generatedNpc = world.GetGeneratedNpcsForScene(sceneId).FirstOrDefault(n =>
            {
                var position = NpcScheduleRules.ResolvePosition(n, scene, state.Clock.ElapsedSeconds);
                return position.X == target.X &&
                       position.Y == target.Y &&
                       position.Z == target.Z;
            });
            if (generatedNpc is not null)
            {
                return generatedNpc.Name;
            }

            var generatedMerchant = world.GetGeneratedMerchantsForScene(sceneId).FirstOrDefault(m =>
                m.Position.X == target.X &&
                m.Position.Y == target.Y &&
                m.Position.Z == target.Z);
            return generatedMerchant?.Definition.Name;
        }

        var npc = content.WorldStates.Values
            .SelectMany(ws => ws.Npcs ?? Array.Empty<WorldNpcDefinition>())
            .FirstOrDefault(n =>
                string.Equals(n.SceneId, sceneId, StringComparison.OrdinalIgnoreCase) &&
                n.X == target.X &&
                n.Y == target.Y &&
                (n.Z ?? 0) == target.Z);
        if (npc is not null)
        {
            return npc.Name;
        }

        var merchant = content.Merchants.Values.FirstOrDefault(m =>
            string.Equals(m.SceneId, sceneId, StringComparison.OrdinalIgnoreCase) &&
            m.X == target.X &&
            m.Y == target.Y &&
            (m.Z ?? 0) == target.Z);
        return merchant?.Name;
    }

    private static LobbyErrorEvent Error(string code, string? message)
        => new() { Code = code, Message = message ?? code };
}

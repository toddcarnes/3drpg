// <copyright file="LobbyService.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Security.Cryptography;
using System.Text;
using Engine.Core.Domain;
using Engine.Core.Rules;

/// <summary>Lobby chat channels.</summary>
public enum LobbyChatChannel
{
    /// <summary>All lobby members (pre-game and InGame).</summary>
    Lobby,

    /// <summary>Spectators and Lobby-only members.</summary>
    Observer,

    /// <summary>Player-role members in a game session.</summary>
    Party,
}

/// <summary>Server-stamped lobby chat message.</summary>
/// <param name="MessageId">Message id.</param>
/// <param name="LobbyId">Lobby id.</param>
/// <param name="SenderId">Sender player id.</param>
/// <param name="SenderName">Sender display name.</param>
/// <param name="SenderRole">Sender role.</param>
/// <param name="Channel">Chat channel.</param>
/// <param name="Text">Sanitized text.</param>
/// <param name="GameElapsedSeconds">Game clock elapsed seconds, or 0 pre-game.</param>
/// <param name="TimestampUtc">Server timestamp.</param>
public sealed record LobbyChatMessage(
    Guid MessageId,
    Guid LobbyId,
    Guid SenderId,
    string SenderName,
    LobbyRole SenderRole,
    LobbyChatChannel Channel,
    string Text,
    long GameElapsedSeconds,
    DateTime TimestampUtc);

/// <summary>Result of a lobby mutation.</summary>
/// <param name="Success">Whether the operation succeeded.</param>
/// <param name="Lobby">Updated lobby state.</param>
/// <param name="ErrorCode">Structured error code.</param>
/// <param name="Error">Error message.</param>
public sealed record LobbyOperationResult(
    bool Success,
    LobbyState? Lobby = null,
    string? ErrorCode = null,
    string? Error = null);

/// <summary>Result of starting a lobby/game session.</summary>
/// <param name="Success">Whether start succeeded.</param>
/// <param name="Lobby">Updated InGame lobby state.</param>
/// <param name="Session">Created game session when a factory is configured.</param>
/// <param name="ErrorCode">Structured error code.</param>
/// <param name="Error">Error message.</param>
public sealed record LobbyStartResult(
    bool Success,
    LobbyState? Lobby = null,
    GameSession? Session = null,
    string? ErrorCode = null,
    string? Error = null);

/// <summary>Result of sending a chat message.</summary>
/// <param name="Success">Whether sent.</param>
/// <param name="Message">Stamped message.</param>
/// <param name="Error">Error message.</param>
public sealed record LobbyChatResult(
    bool Success,
    LobbyChatMessage? Message = null,
    string? Error = null);

/// <summary>Public lobby browser summary.</summary>
/// <param name="LobbyId">Lobby id.</param>
/// <param name="JoinCode">Join code.</param>
/// <param name="Name">Lobby name.</param>
/// <param name="Visibility">Visibility.</param>
/// <param name="Status">Status.</param>
/// <param name="Players">Current Player count.</param>
/// <param name="MaxPlayers">Max Players.</param>
/// <param name="Spectators">Current Spectator count.</param>
/// <param name="MaxSpectators">Max Spectators.</param>
public sealed record LobbySummary(
    Guid LobbyId,
    string JoinCode,
    string Name,
    LobbyVisibility Visibility,
    LobbyStatus Status,
    int Players,
    int MaxPlayers,
    int Spectators,
    int MaxSpectators);

/// <summary>Result of expiring an offline member after grace.</summary>
/// <param name="LobbyId">Lobby id.</param>
/// <param name="PlayerId">Expired player id.</param>
/// <param name="Lobby">Updated lobby state, or null when closed/removed.</param>
public sealed record LobbyExpiryEvent(Guid LobbyId, Guid PlayerId, LobbyState? Lobby);

/// <summary>
/// In-memory transient lobby service: lobby lifecycle, join codes/invites, disconnect grace/expiry,
/// readiness/roles/staging, spectator follow targets, chat channels/rate limits, and host start.
/// </summary>
public sealed class LobbyService
{
    private readonly object gate = new();
    private readonly TimeSpan disconnectGrace;
    private readonly Func<DateTime> utcClock;
    private readonly int chatHistoryLimit;
    private readonly int maxChatLength;
    private readonly int maxMessagesPerMinute;
    private readonly Func<LobbyState, GameSession?>? sessionFactory;
    private readonly Func<LobbySettings, (string Code, string Message)?>? settingsValidator;
    private readonly Dictionary<Guid, LobbyRuntime> lobbies = new();
    private readonly Dictionary<string, Guid> joinCodes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="LobbyService"/> class.
    /// </summary>
    /// <param name="disconnectGrace">Disconnect grace period (default 90 seconds).</param>
    /// <param name="utcClock">Optional deterministic UTC clock.</param>
    /// <param name="chatHistoryLimit">Bounded chat history per lobby.</param>
    /// <param name="maxChatLength">Maximum chat message length.</param>
    /// <param name="maxMessagesPerMinute">Per-player chat rate limit.</param>
    /// <param name="sessionFactory">Optional factory creating a GameSession when the host starts.</param>
    /// <param name="settingsValidator">Optional validator for lobby pack/campaign settings; returns (code, message) on error.</param>
    public LobbyService(
        TimeSpan? disconnectGrace = null,
        Func<DateTime>? utcClock = null,
        int chatHistoryLimit = 100,
        int maxChatLength = 500,
        int maxMessagesPerMinute = 20,
        Func<LobbyState, GameSession?>? sessionFactory = null,
        Func<LobbySettings, (string Code, string Message)?>? settingsValidator = null)
    {
        this.disconnectGrace = disconnectGrace ?? TimeSpan.FromSeconds(90);
        if (this.disconnectGrace <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(disconnectGrace));
        }

        this.utcClock = utcClock ?? (() => DateTime.UtcNow);
        this.chatHistoryLimit = Math.Max(1, chatHistoryLimit);
        this.maxChatLength = Math.Max(1, maxChatLength);
        this.maxMessagesPerMinute = Math.Max(1, maxMessagesPerMinute);
        this.sessionFactory = sessionFactory;
        this.settingsValidator = settingsValidator;
    }

    /// <summary>Gets number of active in-memory lobbies.</summary>
    public int LobbyCount
    {
        get
        {
            lock (this.gate)
            {
                return this.lobbies.Count;
            }
        }
    }

    /// <summary>
    /// Creates a new transient lobby hosted by the supplied Player and returns its state.
    /// </summary>
    /// <param name="hostPlayerId">Host player id.</param>
    /// <param name="hostDisplayName">Host display name.</param>
    /// <param name="settings">Optional lobby settings.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult CreateLobby(Guid hostPlayerId, string hostDisplayName, LobbySettings? settings = null)
    {
        lock (this.gate)
        {
            if (settings is not null && this.settingsValidator?.Invoke(settings) is { } validationError)
            {
                return new LobbyOperationResult(false, ErrorCode: validationError.Code, Error: validationError.Message);
            }

            try
            {
                var lobbyId = Guid.NewGuid();
                var joinCode = this.GenerateJoinCode();
                var lobby = LobbyRules.CreateLobby(lobbyId, joinCode, hostPlayerId, hostDisplayName, settings);
                var runtime = new LobbyRuntime(lobby);
                runtime.MemberLastSeen[hostPlayerId] = this.utcClock();
                this.lobbies[lobbyId] = runtime;
                this.joinCodes[joinCode] = lobbyId;
                return new LobbyOperationResult(true, lobby);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return new LobbyOperationResult(false, ErrorCode: "invalid_lobby", Error: ex.Message);
            }
        }
    }

    /// <summary>Finds the active lobby containing a player, if any.</summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>Lobby state or null.</returns>
    public LobbyState? FindLobbyForPlayer(Guid playerId)
    {
        lock (this.gate)
        {
            return this.lobbies.Values
                .Where(runtime => runtime.State.Status != LobbyStatus.Closed &&
                                  runtime.State.Members.Any(member => member.PlayerId == playerId))
                .Select(runtime => runtime.State)
                .FirstOrDefault();
        }
    }

    /// <summary>Gets snapshots of all active (non-closed) lobbies.</summary>
    /// <returns>Active lobby states.</returns>
    public IReadOnlyList<LobbyState> GetActiveLobbies()
    {
        lock (this.gate)
        {
            return this.lobbies.Values
                .Where(runtime => runtime.State.Status != LobbyStatus.Closed)
                .Select(runtime => runtime.State)
                .ToArray();
        }
    }

    /// <summary>Gets a lobby state by id.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <returns>Lobby state, or null.</returns>
    public LobbyState? GetLobby(Guid lobbyId)
    {
        lock (this.gate)
        {
            return this.lobbies.TryGetValue(lobbyId, out var runtime) ? runtime.State : null;
        }
    }

    /// <summary>Gets a lobby state by join code.</summary>
    /// <param name="joinCode">Join code.</param>
    /// <returns>Lobby state, or null.</returns>
    public LobbyState? GetLobbyByCode(string joinCode)
    {
        lock (this.gate)
        {
            return this.joinCodes.TryGetValue(joinCode ?? string.Empty, out var lobbyId) &&
                   this.lobbies.TryGetValue(lobbyId, out var runtime)
                ? runtime.State
                : null;
        }
    }

    /// <summary>Lists public lobby summaries.</summary>
    /// <returns>Public lobbies sorted by name.</returns>
    public IReadOnlyList<LobbySummary> ListPublicLobbies()
    {
        lock (this.gate)
        {
            return this.lobbies.Values
                .Where(r => r.State.Status != LobbyStatus.Closed && r.State.Settings.Visibility == LobbyVisibility.Public)
                .Select(r => new LobbySummary(
                    r.State.LobbyId,
                    r.State.JoinCode,
                    r.State.Settings.Name,
                    r.State.Settings.Visibility,
                    r.State.Status,
                    r.State.Players.Count,
                    r.State.Settings.MaxPlayers,
                    r.State.Spectators.Count,
                    r.State.Settings.MaxSpectators))
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }

    /// <summary>Joins a lobby by id.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="playerId">Joining player id.</param>
    /// <param name="displayName">Display name.</param>
    /// <param name="role">Desired role.</param>
    /// <param name="password">Optional password.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult JoinLobby(
        Guid lobbyId,
        Guid playerId,
        string displayName,
        LobbyRole role,
        string? password = null)
    {
        lock (this.gate)
        {
            return this.JoinCore(lobbyId, playerId, displayName, role, password);
        }
    }

    /// <summary>Joins a lobby by short join code.</summary>
    /// <param name="joinCode">Join code.</param>
    /// <param name="playerId">Joining player id.</param>
    /// <param name="displayName">Display name.</param>
    /// <param name="role">Desired role.</param>
    /// <param name="password">Optional password.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult JoinLobbyByCode(
        string joinCode,
        Guid playerId,
        string displayName,
        LobbyRole role,
        string? password = null)
    {
        lock (this.gate)
        {
            if (string.IsNullOrWhiteSpace(joinCode) || !this.joinCodes.TryGetValue(joinCode, out var lobbyId))
            {
                return new LobbyOperationResult(false, ErrorCode: "lobby_not_found", Error: "Lobby join code was not found.");
            }

            return this.JoinCore(lobbyId, playerId, displayName, role, password);
        }
    }

    /// <summary>Adds an invite for a player to a lobby.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="inviterId">Inviting member id.</param>
    /// <param name="inviteeId">Invitee player id.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult InvitePlayer(Guid lobbyId, Guid inviterId, Guid inviteeId)
    {
        lock (this.gate)
        {
            if (!this.lobbies.TryGetValue(lobbyId, out var runtime) || runtime.State.Status == LobbyStatus.Closed)
            {
                return new LobbyOperationResult(false, ErrorCode: "lobby_not_found", Error: "Lobby was not found or is closed.");
            }

            if (!runtime.State.Members.Any(m => m.PlayerId == inviterId))
            {
                return new LobbyOperationResult(false, ErrorCode: "not_member", Error: "Only lobby members can invite players.");
            }

            runtime.InvitedPlayerIds.Add(inviteeId);
            return new LobbyOperationResult(true, runtime.State);
        }
    }

    /// <summary>Leaves a lobby.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="playerId">Leaving player id.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult LeaveLobby(Guid lobbyId, Guid playerId)
    {
        lock (this.gate)
        {
            return this.Mutate(lobbyId, lobby => LobbyRules.LeaveLobby(lobby, playerId));
        }
    }

    /// <summary>Marks a disconnected member offline and starts disconnect grace.</summary>
    /// <param name="playerId">Disconnected player id.</param>
    /// <returns>Lobby operation result for the affected lobby, or null lobby if not found.</returns>
    public LobbyOperationResult DisconnectMember(Guid playerId)
    {
        lock (this.gate)
        {
            var runtime = this.FindRuntimeByPlayer(playerId);
            if (runtime is null)
            {
                return new LobbyOperationResult(false, ErrorCode: "not_member", Error: "Player is not in a lobby.");
            }

            try
            {
                runtime.State = LobbyRules.MarkMemberOffline(runtime.State, playerId);
                runtime.OfflineExpiresUtc[playerId] = this.utcClock() + this.disconnectGrace;
                return new LobbyOperationResult(true, runtime.State);
            }
            catch (InvalidOperationException ex)
            {
                return new LobbyOperationResult(false, ErrorCode: "lobby_error", Error: ex.Message);
            }
        }
    }

    /// <summary>Reconnects a member during their grace period.</summary>
    /// <param name="playerId">Player id.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult ReconnectMember(Guid playerId)
    {
        lock (this.gate)
        {
            var runtime = this.FindRuntimeByPlayer(playerId);
            if (runtime is null)
            {
                return new LobbyOperationResult(false, ErrorCode: "not_member", Error: "Player is not in a lobby.");
            }

            try
            {
                runtime.State = LobbyRules.ReconnectMember(runtime.State, playerId);
                runtime.OfflineExpiresUtc.Remove(playerId);
                runtime.MemberLastSeen[playerId] = this.utcClock();
                return new LobbyOperationResult(true, runtime.State);
            }
            catch (InvalidOperationException ex)
            {
                return new LobbyOperationResult(false, ErrorCode: "lobby_error", Error: ex.Message);
            }
        }
    }

    /// <summary>
    /// Expires offline members whose grace period elapsed, applying host migration/closing per LobbyRules.
    /// </summary>
    /// <param name="utcNow">Optional deterministic current UTC time.</param>
    /// <returns>Expiry events.</returns>
    public IReadOnlyList<LobbyExpiryEvent> ExpireDisconnectedMembers(DateTime? utcNow = null)
    {
        lock (this.gate)
        {
            var now = utcNow ?? this.utcClock();
            var events = new List<LobbyExpiryEvent>();
            foreach (var runtime in this.lobbies.Values.ToList())
            {
                foreach (var expired in runtime.OfflineExpiresUtc.Where(kvp => kvp.Value <= now).Select(kvp => kvp.Key).ToArray())
                {
                    runtime.OfflineExpiresUtc.Remove(expired);
                    try
                    {
                        runtime.State = LobbyRules.LeaveLobby(runtime.State, expired);
                        events.Add(new LobbyExpiryEvent(runtime.State.LobbyId, expired, runtime.State.Status == LobbyStatus.Closed ? null : runtime.State));
                    }
                    catch (InvalidOperationException)
                    {
                    }
                }

                if (runtime.State.Status == LobbyStatus.Closed)
                {
                    this.RemoveRuntime(runtime);
                }
            }

            return events;
        }
    }

    /// <summary>Sets a member role.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="actorId">Acting member.</param>
    /// <param name="targetPlayerId">Target member.</param>
    /// <param name="role">New role.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult SetRole(Guid lobbyId, Guid actorId, Guid targetPlayerId, LobbyRole role)
        => this.MutateLocked(lobbyId, lobby => LobbyRules.SetRole(lobby, actorId, targetPlayerId, role));

    /// <summary>Sets Player readiness.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="playerId">Player id.</param>
    /// <param name="ready">Ready state.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult SetReady(Guid lobbyId, Guid playerId, bool ready)
        => this.MutateLocked(lobbyId, lobby => LobbyRules.SetReady(lobby, playerId, ready));

    /// <summary>Updates lobby settings.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="actorId">Acting host id.</param>
    /// <param name="settings">New settings.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult UpdateSettings(Guid lobbyId, Guid actorId, LobbySettings settings)
    {
        if (this.settingsValidator?.Invoke(settings) is { } validationError)
        {
            return new LobbyOperationResult(false, ErrorCode: validationError.Code, Error: validationError.Message);
        }

        return this.MutateLocked(lobbyId, lobby => LobbyRules.UpdateSettings(lobby, actorId, settings));
    }

    /// <summary>Transfers host role.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="actorId">Current host id.</param>
    /// <param name="targetPlayerId">Target Player id.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult TransferHost(Guid lobbyId, Guid actorId, Guid targetPlayerId)
        => this.MutateLocked(lobbyId, lobby => LobbyRules.TransferHost(lobby, actorId, targetPlayerId));

    /// <summary>Assigns a staged character to a Player.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="actorId">Acting member.</param>
    /// <param name="targetPlayerId">Target Player id.</param>
    /// <param name="characterId">Character id or null.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult AssignCharacter(Guid lobbyId, Guid actorId, Guid targetPlayerId, Guid? characterId)
        => this.MutateLocked(lobbyId, lobby => LobbyRules.AssignCharacter(lobby, actorId, targetPlayerId, characterId));

    /// <summary>Sets a Spectator's follow target.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="actorId">Acting member.</param>
    /// <param name="targetPlayerId">Spectator member id.</param>
    /// <param name="followCharacterId">Follow target character id or null.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult SetFollowTarget(Guid lobbyId, Guid actorId, Guid targetPlayerId, Guid? followCharacterId)
    {
        lock (this.gate)
        {
            if (!this.lobbies.TryGetValue(lobbyId, out var runtime))
            {
                return new LobbyOperationResult(false, ErrorCode: "lobby_not_found", Error: "Lobby was not found.");
            }

            try
            {
                var activePartyIds = runtime.State.Status == LobbyStatus.InGame && runtime.Session is not null
                    ? runtime.Session.State.Party.Active.Select(member => member.CharacterId).ToArray()
                    : runtime.ActivePartyCharacterIds.ToArray();
                runtime.State = LobbyRules.SetFollowTarget(runtime.State, actorId, targetPlayerId, followCharacterId, activePartyIds);
                return new LobbyOperationResult(true, runtime.State);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return new LobbyOperationResult(false, ErrorCode: "lobby_error", Error: ex.Message);
            }
        }
    }

    /// <summary>Kicks and bans a member.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="actorId">Host id.</param>
    /// <param name="targetPlayerId">Target member id.</param>
    /// <returns>Lobby operation result.</returns>
    public LobbyOperationResult KickMember(Guid lobbyId, Guid actorId, Guid targetPlayerId)
        => this.MutateLocked(lobbyId, lobby => LobbyRules.KickMember(lobby, actorId, targetPlayerId));

    /// <summary>Starts the game session when the lobby is valid/ready.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="hostId">Host id.</param>
    /// <param name="activePartyCharacterIds">Optional explicit active party character ids.</param>
    /// <returns>Lobby start result.</returns>
    public LobbyStartResult StartGame(Guid lobbyId, Guid hostId, IReadOnlyCollection<Guid>? activePartyCharacterIds = null)
    {
        lock (this.gate)
        {
            if (!this.lobbies.TryGetValue(lobbyId, out var runtime) || runtime.State.Status == LobbyStatus.Closed)
            {
                return new LobbyStartResult(false, ErrorCode: "lobby_not_found", Error: "Lobby was not found or is closed.");
            }

            try
            {
                var partyIds = activePartyCharacterIds ??
                               runtime.State.Players.Where(p => p.StagedCharacterId is not null).Select(p => p.StagedCharacterId!.Value).ToArray();
                runtime.State = LobbyRules.StartLobby(runtime.State, hostId, partyIds);
                runtime.ActivePartyCharacterIds = partyIds.ToHashSet();
                runtime.Session = this.sessionFactory?.Invoke(runtime.State);
                return new LobbyStartResult(true, runtime.State, runtime.Session);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return new LobbyStartResult(false, ErrorCode: "lobby_error", Error: ex.Message);
            }
        }
    }

    /// <summary>Sends a sanitized, rate-limited chat message to an authorized channel.</summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="senderId">Sender member id.</param>
    /// <param name="channel">Chat channel.</param>
    /// <param name="text">Message text.</param>
    /// <returns>Chat result.</returns>
    public LobbyChatResult SendChat(Guid lobbyId, Guid senderId, LobbyChatChannel channel, string text)
    {
        lock (this.gate)
        {
            if (!this.lobbies.TryGetValue(lobbyId, out var runtime) || runtime.State.Status == LobbyStatus.Closed)
            {
                return new LobbyChatResult(false, Error: "Lobby was not found or is closed.");
            }

            var member = runtime.State.Members.FirstOrDefault(m => m.PlayerId == senderId);
            if (member is null)
            {
                return new LobbyChatResult(false, Error: "Sender is not a lobby member.");
            }

            var authorized = channel switch
            {
                LobbyChatChannel.Lobby => true,
                LobbyChatChannel.Party => member.Role == LobbyRole.Player,
                LobbyChatChannel.Observer => member.Role is LobbyRole.Spectator or LobbyRole.LobbyOnly,
                _ => false,
            };
            if (!authorized)
            {
                return new LobbyChatResult(false, Error: $"Role {member.Role} cannot send to channel {channel}.");
            }

            var sanitized = SanitizeChat(text);
            if (sanitized.Length == 0)
            {
                return new LobbyChatResult(false, Error: "Message cannot be empty.");
            }

            if (sanitized.Length > this.maxChatLength)
            {
                return new LobbyChatResult(false, Error: $"Message exceeds {this.maxChatLength} characters.");
            }

            var now = this.utcClock();
            if (!runtime.ChatRate.TryGetValue(senderId, out var timestamps))
            {
                timestamps = new List<DateTime>();
                runtime.ChatRate[senderId] = timestamps;
            }

            timestamps.RemoveAll(t => now - t > TimeSpan.FromMinutes(1));
            if (timestamps.Count >= this.maxMessagesPerMinute)
            {
                return new LobbyChatResult(false, Error: "Chat rate limit exceeded.");
            }

            timestamps.Add(now);
            var message = new LobbyChatMessage(
                Guid.NewGuid(),
                lobbyId,
                senderId,
                member.DisplayName,
                member.Role,
                channel,
                sanitized,
                runtime.Session?.State.Clock.ElapsedSeconds ?? 0,
                now);
            runtime.Chat.Add(message);
            if (runtime.Chat.Count > this.chatHistoryLimit)
            {
                runtime.Chat.RemoveRange(0, runtime.Chat.Count - this.chatHistoryLimit);
            }

            return new LobbyChatResult(true, message);
        }
    }

    /// <summary>
    /// Gets chat history visible to a viewer (Players see Lobby+Party; Spectators/Lobby-only see Lobby+Observer).
    /// </summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="viewerId">Viewer player id.</param>
    /// <param name="channel">Optional channel filter.</param>
    /// <returns>Visible chat messages.</returns>
    public IReadOnlyList<LobbyChatMessage> GetChatHistory(Guid lobbyId, Guid viewerId, LobbyChatChannel? channel = null)
    {
        lock (this.gate)
        {
            if (!this.lobbies.TryGetValue(lobbyId, out var runtime))
            {
                return Array.Empty<LobbyChatMessage>();
            }

            var viewer = runtime.State.Members.FirstOrDefault(m => m.PlayerId == viewerId);
            if (viewer is null)
            {
                return Array.Empty<LobbyChatMessage>();
            }

            var visibleChannels = viewer.Role == LobbyRole.Player
                ? new[] { LobbyChatChannel.Lobby, LobbyChatChannel.Party }
                : new[] { LobbyChatChannel.Lobby, LobbyChatChannel.Observer };
            return runtime.Chat
                .Where(m => visibleChannels.Contains(m.Channel) && (channel is null || m.Channel == channel.Value))
                .ToArray();
        }
    }

    private LobbyOperationResult JoinCore(Guid lobbyId, Guid playerId, string displayName, LobbyRole role, string? password)
    {
        if (!this.lobbies.TryGetValue(lobbyId, out var runtime) || runtime.State.Status == LobbyStatus.Closed)
        {
            return new LobbyOperationResult(false, ErrorCode: "lobby_not_found", Error: "Lobby was not found or is closed.");
        }

        try
        {
            var isInvited = runtime.InvitedPlayerIds.Contains(playerId);
            runtime.State = LobbyRules.JoinLobby(runtime.State, playerId, displayName, role, password, isInvited);
            runtime.InvitedPlayerIds.Remove(playerId);
            runtime.OfflineExpiresUtc.Remove(playerId);
            runtime.MemberLastSeen[playerId] = this.utcClock();
            return new LobbyOperationResult(true, runtime.State);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return new LobbyOperationResult(false, ErrorCode: "join_rejected", Error: ex.Message);
        }
    }

    private LobbyOperationResult MutateLocked(Guid lobbyId, Func<LobbyState, LobbyState> mutation)
    {
        lock (this.gate)
        {
            return this.Mutate(lobbyId, mutation);
        }
    }

    private LobbyOperationResult Mutate(Guid lobbyId, Func<LobbyState, LobbyState> mutation)
    {
        if (!this.lobbies.TryGetValue(lobbyId, out var runtime))
        {
            return new LobbyOperationResult(false, ErrorCode: "lobby_not_found", Error: "Lobby was not found.");
        }

        try
        {
            runtime.State = mutation(runtime.State);
            if (runtime.State.Status == LobbyStatus.Closed)
            {
                this.RemoveRuntime(runtime);
            }

            return new LobbyOperationResult(true, runtime.State.Status == LobbyStatus.Closed ? null : runtime.State);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return new LobbyOperationResult(false, ErrorCode: "lobby_error", Error: ex.Message);
        }
    }

    private LobbyRuntime? FindRuntimeByPlayer(Guid playerId)
        => this.lobbies.Values.FirstOrDefault(r => r.State.Members.Any(m => m.PlayerId == playerId));

    private void RemoveRuntime(LobbyRuntime runtime)
    {
        this.lobbies.Remove(runtime.State.LobbyId);
        this.joinCodes.Remove(runtime.State.JoinCode);
    }

    private string GenerateJoinCode()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var bytes = RandomNumberGenerator.GetBytes(4);
            var code = Convert.ToHexString(bytes)[..6];
            if (!this.joinCodes.ContainsKey(code))
            {
                return code;
            }
        }

        return Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }

    private static string SanitizeChat(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            if (!char.IsControl(ch) || ch is '\n' or '\t')
            {
                builder.Append(ch);
            }
        }

        return builder.ToString().Trim();
    }

    private sealed class LobbyRuntime
    {
        public LobbyRuntime(LobbyState state)
        {
            this.State = state;
        }

        public LobbyState State { get; set; }

        public HashSet<Guid> InvitedPlayerIds { get; } = new();

        public Dictionary<Guid, DateTime> OfflineExpiresUtc { get; } = new();

        public Dictionary<Guid, DateTime> MemberLastSeen { get; } = new();

        public Dictionary<Guid, List<DateTime>> ChatRate { get; } = new();

        public List<LobbyChatMessage> Chat { get; } = new();

        public HashSet<Guid> ActivePartyCharacterIds { get; set; } = new();

        public GameSession? Session { get; set; }
    }
}

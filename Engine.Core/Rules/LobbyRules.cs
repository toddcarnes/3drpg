// <copyright file="LobbyRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Domain;

/// <summary>
/// Pure lobby membership, role, readiness, host authority, staging, and start rules (ADR 0016).
/// </summary>
public static class LobbyRules
{
    /// <summary>Maximum Players in a lobby (matches active party cap).</summary>
    public const int MaxPlayers = 6;

    /// <summary>Maximum Spectators supported by a lobby.</summary>
    public const int MaxSpectators = 64;

    /// <summary>
    /// Validates lobby settings.
    /// </summary>
    /// <param name="settings">Settings to validate.</param>
    /// <returns>Validation errors; empty when valid.</returns>
    public static IReadOnlyList<string> ValidateSettings(LobbySettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(settings.Name) || settings.Name.Trim().Length > 64)
        {
            errors.Add("Lobby name must be 1-64 characters.");
        }

        if (settings.MaxPlayers < 1 || settings.MaxPlayers > MaxPlayers)
        {
            errors.Add($"MaxPlayers must be between 1 and {MaxPlayers}.");
        }

        if (settings.MaxSpectators < 0 || settings.MaxSpectators > MaxSpectators)
        {
            errors.Add($"MaxSpectators must be between 0 and {MaxSpectators}.");
        }

        if (settings.Password is not null && settings.Password.Length > 128)
        {
            errors.Add("Lobby password is too long.");
        }

        if (settings.WorldCreation is { } world)
        {
            if (world.ModPackIds is not null && world.ModPackIds.Any(string.IsNullOrWhiteSpace))
            {
                errors.Add("Mod pack ids must be non-empty.");
            }

            if (world.WorldName is not null && world.WorldName.Trim().Length > 80)
            {
                errors.Add("World name must be at most 80 characters.");
            }

            if (!Enum.IsDefined(world.WorldSize))
            {
                errors.Add($"WorldSize '{world.WorldSize}' is invalid.");
            }

            if (world.StartingSiteId is not null && world.StartingSiteId.Trim().Length > 128)
            {
                errors.Add("Starting site id must be at most 128 characters.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Creates a pre-game lobby with the host as the first Player member.
    /// </summary>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="joinCode">Short join code.</param>
    /// <param name="hostId">Host player id.</param>
    /// <param name="hostDisplayName">Host display name.</param>
    /// <param name="settings">Optional settings; defaults to a 6-player public lobby.</param>
    /// <returns>New lobby state.</returns>
    public static LobbyState CreateLobby(
        Guid lobbyId,
        string joinCode,
        Guid hostId,
        string hostDisplayName,
        LobbySettings? settings = null)
    {
        if (lobbyId == Guid.Empty)
        {
            throw new ArgumentException("Lobby id is required.", nameof(lobbyId));
        }

        if (string.IsNullOrWhiteSpace(joinCode))
        {
            throw new ArgumentException("Join code is required.", nameof(joinCode));
        }

        if (string.IsNullOrWhiteSpace(hostDisplayName))
        {
            throw new ArgumentException("Host display name is required.", nameof(hostDisplayName));
        }

        settings ??= new LobbySettings("Campaign");
        var errors = ValidateSettings(settings);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(settings));
        }

        var host = new LobbyMember(hostId, hostDisplayName.Trim(), LobbyRole.Player, IsHost: true, IsOnline: true, JoinOrder: 0);
        return new LobbyState(lobbyId, joinCode.Trim(), LobbyStatus.PreGame, settings, new[] { host });
    }

    /// <summary>
    /// Joins a member to a lobby with capacity/visibility/ban/password/status validation.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="playerId">Joining player id.</param>
    /// <param name="displayName">Display name.</param>
    /// <param name="role">Desired role.</param>
    /// <param name="password">Supplied password.</param>
    /// <param name="isInvited">Whether the player has a valid invite.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState JoinLobby(
        LobbyState lobby,
        Guid playerId,
        string displayName,
        LobbyRole role,
        string? password = null,
        bool isInvited = false)
    {
        RequireActiveLobby(lobby);
        if (lobby.Banned.Contains(playerId))
        {
            throw new InvalidOperationException("Player is banned from this lobby.");
        }

        if (lobby.Members.Any(m => m.PlayerId == playerId))
        {
            throw new InvalidOperationException("Player is already a lobby member.");
        }

        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new ArgumentException("Display name is required.", nameof(displayName));
        }

        if (lobby.Settings.Visibility == LobbyVisibility.FriendsOrInvite && !isInvited)
        {
            throw new InvalidOperationException("Lobby is friends/invite only.");
        }

        if (!string.IsNullOrEmpty(lobby.Settings.Password) && !isInvited && !string.Equals(password, lobby.Settings.Password, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid lobby password.");
        }

        if (lobby.Settings.Visibility == LobbyVisibility.Private && !isInvited && string.IsNullOrEmpty(lobby.Settings.Password))
        {
            throw new InvalidOperationException("Private lobby requires an invite.");
        }

        if (lobby.Status == LobbyStatus.InGame && role == LobbyRole.Player)
        {
            throw new InvalidOperationException("Players cannot join after the game has started.");
        }

        EnsureRoleCapacity(lobby, role, null);
        var nextOrder = lobby.Members.Count == 0 ? 0 : lobby.Members.Max(m => m.JoinOrder) + 1;
        var member = new LobbyMember(playerId, displayName.Trim(), role, IsReady: false, IsHost: false, IsOnline: true, JoinOrder: nextOrder);
        return lobby with { Members = lobby.Members.Append(member).ToArray() };
    }

    /// <summary>
    /// Reconnects an existing offline member within a grace period.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="playerId">Player id.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState ReconnectMember(LobbyState lobby, Guid playerId)
    {
        RequireActiveLobby(lobby);
        var member = FindMember(lobby, playerId);
        return WithMember(lobby, member with { IsOnline = true });
    }

    /// <summary>
    /// Marks a member offline (reserved seat/role during disconnect grace).
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="playerId">Player id.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState MarkMemberOffline(LobbyState lobby, Guid playerId)
    {
        RequireActiveLobby(lobby);
        var member = FindMember(lobby, playerId);
        return WithMember(lobby, member with { IsOnline = false, IsReady = false });
    }

    /// <summary>
    /// Removes a member from the lobby, migrating host pre-game to longest-present Player and auto-closing empty/playerless pre-game lobbies.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="playerId">Leaving player id.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState LeaveLobby(LobbyState lobby, Guid playerId)
    {
        RequireActiveLobby(lobby);
        var member = FindMember(lobby, playerId);
        var remaining = lobby.Members.Where(m => m.PlayerId != playerId).ToList();
        if (member.IsHost && lobby.Status == LobbyStatus.PreGame)
        {
            var successor = remaining
                .Where(m => m.Role == LobbyRole.Player)
                .OrderBy(m => m.JoinOrder)
                .FirstOrDefault();
            if (successor is not null)
            {
                var index = remaining.IndexOf(successor);
                remaining[index] = successor with { IsHost = true };
            }
        }

        var updated = lobby with { Members = remaining };
        if (remaining.Count == 0 || (updated.Status == LobbyStatus.PreGame && remaining.All(m => m.Role != LobbyRole.Player)))
        {
            updated = updated with { Status = LobbyStatus.Closed };
        }

        return updated;
    }

    /// <summary>
    /// Transfers host role to another Player member.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="actorId">Current host player id.</param>
    /// <param name="targetPlayerId">Target Player member id.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState TransferHost(LobbyState lobby, Guid actorId, Guid targetPlayerId)
    {
        RequirePreGame(lobby);
        if (!string.IsNullOrWhiteSpace(lobby.Settings.ResumeSaveId))
        {
            throw new InvalidOperationException("Host role cannot be transferred in a Resume Lobby.");
        }

        var actor = FindMember(lobby, actorId);
        if (!actor.IsHost)
        {
            throw new InvalidOperationException("Only the host can transfer host role.");
        }

        if (actorId == targetPlayerId)
        {
            throw new InvalidOperationException("Host cannot transfer to themselves.");
        }

        var target = FindMember(lobby, targetPlayerId);
        if (target.Role != LobbyRole.Player)
        {
            throw new InvalidOperationException("Host role can only be transferred to a Player.");
        }

        var members = lobby.Members
            .Select(m => m.PlayerId == actorId ? m with { IsHost = false } : m.PlayerId == targetPlayerId ? m with { IsHost = true } : m)
            .ToArray();
        return lobby with { Members = members };
    }

    /// <summary>
    /// Changes a member role within capacity/state rules.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="actorId">Acting member (self or host).</param>
    /// <param name="targetPlayerId">Target member id.</param>
    /// <param name="newRole">New role.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState SetRole(LobbyState lobby, Guid actorId, Guid targetPlayerId, LobbyRole newRole)
    {
        RequireActiveLobby(lobby);
        var actor = FindMember(lobby, actorId);
        if (actorId != targetPlayerId && !actor.IsHost)
        {
            throw new InvalidOperationException("Only the host or the member themselves can change role.");
        }

        var target = FindMember(lobby, targetPlayerId);
        if (target.Role == newRole)
        {
            return lobby;
        }

        if (lobby.Status == LobbyStatus.InGame)
        {
            if (target.Role == LobbyRole.LobbyOnly && newRole == LobbyRole.Spectator && targetPlayerId == actorId || (target.Role == LobbyRole.LobbyOnly && newRole == LobbyRole.Spectator && actor.IsHost))
            {
                EnsureRoleCapacity(lobby, newRole, targetPlayerId);
                return WithMember(lobby, target with { Role = newRole, IsReady = false, FollowCharacterId = null });
            }

            throw new InvalidOperationException("Only Lobby-only members may switch to Spectator after the game has started.");
        }

        if (target.IsHost && newRole != LobbyRole.Player)
        {
            throw new InvalidOperationException("Host must remain a Player.");
        }

        EnsureRoleCapacity(lobby, newRole, targetPlayerId);
        return WithMember(lobby, target with { Role = newRole, IsReady = false, FollowCharacterId = newRole == LobbyRole.Spectator ? target.FollowCharacterId : null });
    }

    /// <summary>
    /// Sets a Player's readiness before game start.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="playerId">Player member id.</param>
    /// <param name="ready">Ready state.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState SetReady(LobbyState lobby, Guid playerId, bool ready)
    {
        RequirePreGame(lobby);
        var member = FindMember(lobby, playerId);
        if (member.Role != LobbyRole.Player)
        {
            throw new InvalidOperationException("Only Players participate in readiness.");
        }

        if (!member.IsOnline)
        {
            throw new InvalidOperationException("Offline players cannot change readiness.");
        }

        return WithMember(lobby, member with { IsReady = ready });
    }

    /// <summary>
    /// Updates lobby settings; game-affecting changes reset all Player readiness.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="actorId">Acting host id.</param>
    /// <param name="settings">New settings.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState UpdateSettings(LobbyState lobby, Guid actorId, LobbySettings settings)
    {
        RequirePreGame(lobby);
        var actor = FindMember(lobby, actorId);
        if (!actor.IsHost)
        {
            throw new InvalidOperationException("Only the host can change lobby settings.");
        }

        var errors = ValidateSettings(settings);
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(settings));
        }

        var changed = !SettingsEqual(lobby.Settings, settings);
        var members = changed
            ? lobby.Members.Select(m => m.Role == LobbyRole.Player ? m with { IsReady = false } : m).ToArray()
            : lobby.Members;
        return lobby with { Settings = settings, Members = members };
    }

    /// <summary>
    /// Stages/assigns a character to a Player before game start.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="actorId">Acting member id.</param>
    /// <param name="targetPlayerId">Target Player member id.</param>
    /// <param name="characterId">Character id to stage (optional).</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState AssignCharacter(LobbyState lobby, Guid actorId, Guid targetPlayerId, Guid? characterId)
    {
        RequirePreGame(lobby);
        var actor = FindMember(lobby, actorId);
        if (actorId != targetPlayerId && !actor.IsHost)
        {
            throw new InvalidOperationException("Only the host or the Player themselves can assign a character.");
        }

        var target = FindMember(lobby, targetPlayerId);
        if (target.Role != LobbyRole.Player)
        {
            throw new InvalidOperationException("Only Players can stage characters.");
        }

        if (characterId is not null && lobby.Members.Any(m => m.PlayerId != targetPlayerId && m.StagedCharacterId == characterId))
        {
            throw new InvalidOperationException("Character is already staged by another Player.");
        }

        var readyReset = target.StagedCharacterId != characterId ? false : target.IsReady;
        return WithMember(lobby, target with { StagedCharacterId = characterId, IsReady = readyReset });
    }

    /// <summary>
    /// Sets a Spectator's follow target (validated against active party characters when in-game).
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="actorId">Acting member id.</param>
    /// <param name="targetPlayerId">Target member id.</param>
    /// <param name="followCharacterId">Character id to follow, or null for party overview.</param>
    /// <param name="activePartyCharacterIds">Active party character ids when game started.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState SetFollowTarget(
        LobbyState lobby,
        Guid actorId,
        Guid targetPlayerId,
        Guid? followCharacterId,
        IReadOnlyCollection<Guid>? activePartyCharacterIds = null)
    {
        RequireActiveLobby(lobby);
        var actor = FindMember(lobby, actorId);
        if (actorId != targetPlayerId && !actor.IsHost)
        {
            throw new InvalidOperationException("Only the host or the Spectator themselves can change follow target.");
        }

        var target = FindMember(lobby, targetPlayerId);
        if (target.Role != LobbyRole.Spectator)
        {
            throw new InvalidOperationException("Only Spectators have a follow target.");
        }

        if (followCharacterId is not null && lobby.Status == LobbyStatus.InGame &&
            (activePartyCharacterIds is null || !activePartyCharacterIds.Contains(followCharacterId.Value)))
        {
            throw new InvalidOperationException("Follow target must be an active party character.");
        }

        return WithMember(lobby, target with { FollowCharacterId = followCharacterId });
    }

    /// <summary>
    /// Kicks a member from the lobby and adds them to the lobby ban list.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="actorId">Acting host id.</param>
    /// <param name="targetPlayerId">Target member id.</param>
    /// <returns>Updated lobby state.</returns>
    public static LobbyState KickMember(LobbyState lobby, Guid actorId, Guid targetPlayerId)
    {
        RequireActiveLobby(lobby);
        var actor = FindMember(lobby, actorId);
        if (!actor.IsHost)
        {
            throw new InvalidOperationException("Only the host can kick members.");
        }

        if (actorId == targetPlayerId)
        {
            throw new InvalidOperationException("Host cannot kick themselves.");
        }

        _ = FindMember(lobby, targetPlayerId);
        var banned = new HashSet<Guid>(lobby.Banned) { targetPlayerId };
        var remaining = lobby.Members.Where(m => m.PlayerId != targetPlayerId).ToArray();
        var status = remaining.Length == 0 || (lobby.Status == LobbyStatus.PreGame && remaining.All(m => m.Role != LobbyRole.Player))
            ? LobbyStatus.Closed
            : lobby.Status;
        return lobby with { Members = remaining, BannedPlayerIds = banned, Status = status };
    }

    /// <summary>
    /// Starts the game when the host and all Players are ready with valid staged characters.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <param name="actorId">Acting host id.</param>
    /// <param name="activePartyCharacterIds">Optional explicit active party character ids to validate.</param>
    /// <returns>Updated InGame lobby state.</returns>
    public static LobbyState StartLobby(
        LobbyState lobby,
        Guid actorId,
        IReadOnlyCollection<Guid>? activePartyCharacterIds = null)
    {
        RequirePreGame(lobby);
        var actor = FindMember(lobby, actorId);
        if (!actor.IsHost)
        {
            throw new InvalidOperationException("Only the host can start the game.");
        }

        var players = lobby.Players;
        if (players.Count < 1)
        {
            throw new InvalidOperationException("At least one Player is required to start.");
        }

        if (players.Any(p => !p.IsOnline || !p.IsReady))
        {
            throw new InvalidOperationException("All Players must be online and ready to start.");
        }

        if (players.Any(p => p.StagedCharacterId is null))
        {
            throw new InvalidOperationException("Every Player must have a staged character.");
        }

        var staged = players.Select(p => p.StagedCharacterId!.Value).ToArray();
        if (staged.Distinct().Count() != staged.Length)
        {
            throw new InvalidOperationException("Staged characters must be distinct.");
        }

        if (activePartyCharacterIds is not null &&
            (activePartyCharacterIds.Count == 0 || activePartyCharacterIds.Any(id => !staged.Contains(id))))
        {
            throw new InvalidOperationException("Active party must match staged Player characters.");
        }

        return lobby with { Status = LobbyStatus.InGame };
    }

    /// <summary>
    /// Closes/disbands a lobby.
    /// </summary>
    /// <param name="lobby">Lobby state.</param>
    /// <returns>Closed lobby state.</returns>
    public static LobbyState CloseLobby(LobbyState lobby)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        return lobby with { Status = LobbyStatus.Closed };
    }

    private static void EnsureRoleCapacity(LobbyState lobby, LobbyRole role, Guid? replacingPlayerId)
    {
        if (role == LobbyRole.Player)
        {
            var count = lobby.Players.Count(p => p.PlayerId != replacingPlayerId);
            if (count >= lobby.Settings.MaxPlayers)
            {
                throw new InvalidOperationException("Lobby player capacity is full.");
            }
        }
        else if (role == LobbyRole.Spectator)
        {
            var count = lobby.Spectators.Count(p => p.PlayerId != replacingPlayerId);
            if (count >= lobby.Settings.MaxSpectators)
            {
                throw new InvalidOperationException("Lobby spectator capacity is full.");
            }
        }
    }

    private static void RequireActiveLobby(LobbyState lobby)
    {
        ArgumentNullException.ThrowIfNull(lobby);
        if (lobby.Status == LobbyStatus.Closed)
        {
            throw new InvalidOperationException("Lobby is closed.");
        }
    }

    private static void RequirePreGame(LobbyState lobby)
    {
        RequireActiveLobby(lobby);
        if (lobby.Status != LobbyStatus.PreGame)
        {
            throw new InvalidOperationException("Action is only valid before the game starts.");
        }
    }

    private static LobbyMember FindMember(LobbyState lobby, Guid playerId)
        => lobby.Members.FirstOrDefault(m => m.PlayerId == playerId)
            ?? throw new InvalidOperationException($"Player '{playerId}' is not a lobby member.");

    private static LobbyState WithMember(LobbyState lobby, LobbyMember updated)
    {
        var members = lobby.Members
            .Select(m => m.PlayerId == updated.PlayerId ? updated : m)
            .ToArray();
        return lobby with { Members = members };
    }

    private static bool SettingsEqual(LobbySettings a, LobbySettings b)
    {
        var wa = a.EffectiveWorldCreation;
        var wb = b.EffectiveWorldCreation;
        return a.Name == b.Name &&
               a.Visibility == b.Visibility &&
               a.MaxPlayers == b.MaxPlayers &&
               a.MaxSpectators == b.MaxSpectators &&
               a.Password == b.Password &&
               a.SceneId == b.SceneId &&
               a.MulticlassingEnabled == b.MulticlassingEnabled &&
               a.MilestoneLeveling == b.MilestoneLeveling &&
               a.EncumbranceVariant == b.EncumbranceVariant &&
               a.WeightlessCoins == b.WeightlessCoins &&
               a.ResumeSaveId == b.ResumeSaveId &&
               string.Equals(wa.CampaignId, wb.CampaignId, StringComparison.Ordinal) &&
               string.Equals(wa.WorldName, wb.WorldName, StringComparison.Ordinal) &&
               string.Equals(wa.WorldgenThemeId, wb.WorldgenThemeId, StringComparison.Ordinal) &&
               wa.WorldSeed == wb.WorldSeed &&
               string.Equals(wa.WorldgenPresetId, wb.WorldgenPresetId, StringComparison.Ordinal) &&
               wa.WorldSize == wb.WorldSize &&
               Equals(wa.GenerationOptions, wb.GenerationOptions) &&
               string.Equals(wa.StartingSiteId, wb.StartingSiteId, StringComparison.OrdinalIgnoreCase) &&
               (wa.ModPackIds ?? Array.Empty<string>()).SequenceEqual(wb.ModPackIds ?? Array.Empty<string>(), StringComparer.Ordinal);
    }
}

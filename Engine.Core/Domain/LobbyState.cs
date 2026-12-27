// <copyright file="LobbyState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>Lobby member roles.</summary>
public enum LobbyRole
{
    /// <summary>Party player role (max six).</summary>
    Player,

    /// <summary>Read-only observer role.</summary>
    Spectator,

    /// <summary>Lobby-chat-only role.</summary>
    LobbyOnly,
}

/// <summary>Lobby visibility modes.</summary>
public enum LobbyVisibility
{
    /// <summary>Publicly joinable.</summary>
    Public,

    /// <summary>Friends or invite only.</summary>
    FriendsOrInvite,

    /// <summary>Private/password/invite lobby.</summary>
    Private,
}

/// <summary>Lobby lifecycle status.</summary>
public enum LobbyStatus
{
    /// <summary>Lobby is in pre-game staging.</summary>
    PreGame,

    /// <summary>Game session has started; lobby remains for chat/observers.</summary>
    InGame,

    /// <summary>Lobby is closed/disbanded.</summary>
    Closed,
}

/// <summary>World, generator pack, mod, and procedural generation settings for a lobby session.</summary>
/// <param name="CampaignId">Selected campaign or generator pack id.</param>
/// <param name="ModPackIds">Ordered mod pack ids layered on top of Base Rules and Campaign/Generator Pack.</param>
/// <param name="WorldName">Optional player-chosen name for a procedural generated world.</param>
/// <param name="WorldgenThemeId">Optional worldgen theme id for procedural/hybrid campaigns.</param>
/// <param name="WorldSeed">Optional deterministic world seed for procedural/hybrid campaigns.</param>
/// <param name="WorldgenPresetId">Optional worldgen preset id.</param>
/// <param name="WorldSize">Selected overland world size preset.</param>
/// <param name="GenerationOptions">Optional world generation slider overrides.</param>
/// <param name="StartingSiteId">Optional chosen generated starting-site id for procedural worlds.</param>
public sealed record WorldCreationSettings(
    string? CampaignId = null,
    IReadOnlyList<string>? ModPackIds = null,
    string? WorldName = null,
    string? WorldgenThemeId = null,
    ulong? WorldSeed = null,
    string? WorldgenPresetId = null,
    WorldSize WorldSize = WorldSize.Medium,
    WorldGenerationOptions? GenerationOptions = null,
    string? StartingSiteId = null);

/// <summary>Host-editable lobby/session settings.</summary>
/// <param name="Name">Lobby name.</param>
/// <param name="Visibility">Join visibility.</param>
/// <param name="MaxPlayers">Maximum Player role count (1-6).</param>
/// <param name="MaxSpectators">Maximum Spectator role count.</param>
/// <param name="Password">Optional join password checked by the server.</param>
/// <param name="SceneId">Optional starting scene id.</param>
/// <param name="MulticlassingEnabled">Optional multiclassing rule setting.</param>
/// <param name="MilestoneLeveling">Optional milestone leveling setting.</param>
/// <param name="EncumbranceVariant">Optional encumbrance variant setting.</param>
/// <param name="WeightlessCoins">Optional weightless coins variant.</param>
/// <param name="WorldCreation">Nested world/pack creation settings.</param>
/// <param name="ResumeSaveId">Optional save id when this lobby is a Co-op Resume Lobby.</param>
public sealed record LobbySettings(
    string Name,
    LobbyVisibility Visibility = LobbyVisibility.Public,
    int MaxPlayers = 6,
    int MaxSpectators = 16,
    string? Password = null,
    string? SceneId = null,
    bool MulticlassingEnabled = false,
    bool MilestoneLeveling = false,
    bool EncumbranceVariant = false,
    bool WeightlessCoins = false,
    WorldCreationSettings? WorldCreation = null,
    string? ResumeSaveId = null)
{
    /// <summary>Gets world/pack creation settings, defaulting to empty settings when unset.</summary>
    public WorldCreationSettings EffectiveWorldCreation => this.WorldCreation ?? new WorldCreationSettings();
}

/// <summary>Lobby member state.</summary>
/// <param name="PlayerId">Stable player id.</param>
/// <param name="DisplayName">Display name.</param>
/// <param name="Role">Current role.</param>
/// <param name="IsReady">Whether ready (Player role pre-start).</param>
/// <param name="IsHost">Whether lobby host.</param>
/// <param name="IsOnline">Whether currently connected.</param>
/// <param name="JoinOrder">Monotonic join sequence (lower = longer present).</param>
/// <param name="StagedCharacterId">Selected/staged character id.</param>
/// <param name="FollowCharacterId">Spectator follow target character id.</param>
public sealed record LobbyMember(
    Guid PlayerId,
    string DisplayName,
    LobbyRole Role,
    bool IsReady = false,
    bool IsHost = false,
    bool IsOnline = true,
    int JoinOrder = 0,
    Guid? StagedCharacterId = null,
    Guid? FollowCharacterId = null);

/// <summary>Immutable transient lobby state (lost on server restart).</summary>
/// <param name="LobbyId">Lobby id.</param>
/// <param name="JoinCode">Short join code.</param>
/// <param name="Status">Lobby status.</param>
/// <param name="Settings">Lobby settings.</param>
/// <param name="Members">Members in join order.</param>
/// <param name="BannedPlayerIds">Banned player ids.</param>
public sealed record LobbyState(
    Guid LobbyId,
    string JoinCode,
    LobbyStatus Status,
    LobbySettings Settings,
    IReadOnlyList<LobbyMember> Members,
    IReadOnlySet<Guid>? BannedPlayerIds = null)
{
    /// <summary>Gets banned player ids as a non-null set.</summary>
    public IReadOnlySet<Guid> Banned => this.BannedPlayerIds ?? new HashSet<Guid>();

    /// <summary>Gets Player-role members.</summary>
    public IReadOnlyList<LobbyMember> Players => this.Members.Where(m => m.Role == LobbyRole.Player).ToArray();

    /// <summary>Gets Spectator-role members.</summary>
    public IReadOnlyList<LobbyMember> Spectators => this.Members.Where(m => m.Role == LobbyRole.Spectator).ToArray();

    /// <summary>Gets Lobby-only members.</summary>
    public IReadOnlyList<LobbyMember> LobbyOnlyMembers => this.Members.Where(m => m.Role == LobbyRole.LobbyOnly).ToArray();
}

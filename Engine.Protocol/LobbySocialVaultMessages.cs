// <copyright file="LobbySocialVaultMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Request creating a server-local player profile.</summary>
[MessagePackObject]
public sealed class CreateProfileRequest
{
    /// <summary>Gets or sets login username.</summary>
    [Key(0)]
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets password.</summary>
    [Key(1)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Gets or sets optional avatar id/url.</summary>
    [Key(2)]
    public string? Avatar { get; set; }

    /// <summary>Gets or sets optional color string.</summary>
    [Key(3)]
    public string? Color { get; set; }
}

/// <summary>Response with newly created profile.</summary>
[MessagePackObject]
public sealed class CreateProfileResponse
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets username.</summary>
    [Key(1)]
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(2)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets friend tag.</summary>
    [Key(3)]
    public string FriendTag { get; set; } = string.Empty;
}

/// <summary>Request authenticating a player profile with username and password.</summary>
[MessagePackObject]
public sealed class AuthenticateProfileRequest
{
    /// <summary>Gets or sets login username.</summary>
    [Key(0)]
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets password.</summary>
    [Key(1)]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Profile authenticated response.</summary>
[MessagePackObject]
public sealed class ProfileAuthenticatedResponse
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets username.</summary>
    [Key(1)]
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(2)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets friend tag.</summary>
    [Key(3)]
    public string FriendTag { get; set; } = string.Empty;
}

/// <summary>Request updating the authenticated player's display name (login username is unchanged).</summary>
[MessagePackObject]
public sealed class UpdateDisplayNameRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets the new display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;
}

/// <summary>Response after updating a profile display name.</summary>
[MessagePackObject]
public sealed class UpdateDisplayNameResponse
{
    /// <summary>Gets or sets whether the update succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets the persisted display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets human-readable result/error message.</summary>
    [Key(2)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets login username (unchanged).</summary>
    [Key(3)]
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets friend tag (unchanged unless explicitly requested).</summary>
    [Key(4)]
    public string FriendTag { get; set; } = string.Empty;
}

/// <summary>Optional procedural world generation slider overrides.</summary>
[MessagePackObject]
public sealed class WorldGenerationOptionsMessage
{
    /// <summary>Gets or sets target ocean coverage fraction in [0.0, 0.70].</summary>
    [Key(0)]
    public double? WaterCoverage { get; set; }

    /// <summary>Gets or sets global temperature shift in [-1.0, 1.0].</summary>
    [Key(1)]
    public double? TemperatureBias { get; set; }

    /// <summary>Gets or sets global moisture shift in [-1.0, 1.0].</summary>
    [Key(2)]
    public double? MoistureBias { get; set; }

    /// <summary>Gets or sets terrain relief / mountain ruggedness in [0.0, 1.0].</summary>
    [Key(3)]
    public double? Ruggedness { get; set; }

    /// <summary>Gets or sets river network abundance in [0.0, 1.0].</summary>
    [Key(4)]
    public double? RiverDensity { get; set; }

    /// <summary>Gets or sets settlement abundance in [0.0, 1.0].</summary>
    [Key(5)]
    public double? SettlementDensity { get; set; }

    /// <summary>Gets or sets adventure site abundance in [0.0, 1.0].</summary>
    [Key(6)]
    public double? SiteDensity { get; set; }

    /// <summary>Gets or sets road and trail interconnectivity in [0.0, 1.0].</summary>
    [Key(7)]
    public double? RoadDensity { get; set; }

    /// <summary>Gets or sets hostile travel encounter abundance in [0.0, 1.0].</summary>
    [Key(8)]
    public double? MonsterAbundance { get; set; }

    /// <summary>Gets or sets wilderness wildlife abundance in [0.0, 1.0].</summary>
    [Key(9)]
    public double? WildlifeAbundance { get; set; }

    /// <summary>Gets or sets environmental hazard severity/frequency in [0.0, 1.0].</summary>
    [Key(10)]
    public double? HazardIntensity { get; set; }

    /// <summary>Gets or sets maximum regional danger tier in [1, 20].</summary>
    [Key(11)]
    public int? MaxDangerTier { get; set; }

    /// <summary>Gets or sets whether biomes blend across all loaded themes by climate.</summary>
    [Key(12)]
    public bool? MultiClimateWorld { get; set; }

    /// <summary>Gets or sets optional generated faction count override (clamped 2-12).</summary>
    [Key(13)]
    public int? FactionCount { get; set; }
}

/// <summary>Nested lobby world and pack creation settings.</summary>
[MessagePackObject]
public sealed class WorldCreationSettingsMessage
{
    /// <summary>Gets or sets campaign or generator pack id.</summary>
    [Key(0)]
    public string? CampaignId { get; set; }

    /// <summary>Gets or sets ordered mod pack ids.</summary>
    [Key(1)]
    public string[]? ModPackIds { get; set; }

    /// <summary>Gets or sets optional player-chosen name for a procedural generated world.</summary>
    [Key(2)]
    public string? WorldName { get; set; }

    /// <summary>Gets or sets optional worldgen theme id.</summary>
    [Key(3)]
    public string? WorldgenThemeId { get; set; }

    /// <summary>Gets or sets optional procedural world seed.</summary>
    [Key(4)]
    public ulong? WorldSeed { get; set; }

    /// <summary>Gets or sets optional worldgen preset id.</summary>
    [Key(5)]
    public string? WorldgenPresetId { get; set; }

    /// <summary>Gets or sets world size int value (0=Small,1=Medium,2=Large,3=ExtraLarge,4=Giant).</summary>
    [Key(6)]
    public int WorldSize { get; set; } = 1;

    /// <summary>Gets or sets optional world generation slider overrides.</summary>
    [Key(7)]
    public WorldGenerationOptionsMessage? Options { get; set; }

    /// <summary>Gets or sets optional chosen generated starting-site id for procedural worlds.</summary>
    [Key(8)]
    public string? StartingSiteId { get; set; }
}

/// <summary>Lobby settings DTO.</summary>
[MessagePackObject]
public sealed class LobbySettingsMessage
{
    /// <summary>Gets or sets lobby name.</summary>
    [Key(0)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets LobbyVisibility int value.</summary>
    [Key(1)]
    public int Visibility { get; set; }

    /// <summary>Gets or sets max Players.</summary>
    [Key(2)]
    public int MaxPlayers { get; set; } = 6;

    /// <summary>Gets or sets max Spectators.</summary>
    [Key(3)]
    public int MaxSpectators { get; set; } = 16;

    /// <summary>Gets or sets optional password.</summary>
    [Key(4)]
    public string? Password { get; set; }

    /// <summary>Gets or sets optional scene id.</summary>
    [Key(5)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets multiclassing variant flag.</summary>
    [Key(6)]
    public bool MulticlassingEnabled { get; set; }

    /// <summary>Gets or sets milestone leveling flag.</summary>
    [Key(7)]
    public bool MilestoneLeveling { get; set; }

    /// <summary>Gets or sets encumbrance variant flag.</summary>
    [Key(8)]
    public bool EncumbranceVariant { get; set; }

    /// <summary>Gets or sets weightless coins variant flag.</summary>
    [Key(9)]
    public bool WeightlessCoins { get; set; }

    /// <summary>Gets or sets nested world/pack creation settings.</summary>
    [Key(10)]
    public WorldCreationSettingsMessage WorldCreation { get; set; } = new();

    /// <summary>Gets or sets optional save id when this lobby is a Co-op Resume Lobby.</summary>
    [Key(11)]
    public string? ResumeSaveId { get; set; }
}

/// <summary>Lobby member DTO.</summary>
[MessagePackObject]
public sealed class LobbyMemberMessage
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets LobbyRole int value.</summary>
    [Key(2)]
    public int Role { get; set; }

    /// <summary>Gets or sets readiness.</summary>
    [Key(3)]
    public bool IsReady { get; set; }

    /// <summary>Gets or sets host flag.</summary>
    [Key(4)]
    public bool IsHost { get; set; }

    /// <summary>Gets or sets online flag.</summary>
    [Key(5)]
    public bool IsOnline { get; set; }

    /// <summary>Gets or sets join order.</summary>
    [Key(6)]
    public int JoinOrder { get; set; }

    /// <summary>Gets or sets staged character id.</summary>
    [Key(7)]
    public Guid? StagedCharacterId { get; set; }

    /// <summary>Gets or sets spectator follow target character id.</summary>
    [Key(8)]
    public Guid? FollowCharacterId { get; set; }

    /// <summary>Gets or sets staged character display name.</summary>
    [Key(9)]
    public string? StagedCharacterName { get; set; }

    /// <summary>Gets or sets staged character class id.</summary>
    [Key(10)]
    public string? StagedCharacterClassId { get; set; }

    /// <summary>Gets or sets staged character species id.</summary>
    [Key(11)]
    public string? StagedCharacterSpeciesId { get; set; }

    /// <summary>Gets or sets staged character level.</summary>
    [Key(12)]
    public int? StagedCharacterLevel { get; set; }

    /// <summary>Gets or sets presence status (Online/Away/Disconnected).</summary>
    [Key(13)]
    public GamePresenceStatus PresenceStatus { get; set; } = GamePresenceStatus.Online;
}

/// <summary>Full lobby state DTO.</summary>
[MessagePackObject]
public sealed class LobbyStateMessage
{
    /// <summary>Gets or sets lobby id.</summary>
    [Key(0)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets join code.</summary>
    [Key(1)]
    public string JoinCode { get; set; } = string.Empty;

    /// <summary>Gets or sets LobbyStatus int value.</summary>
    [Key(2)]
    public int Status { get; set; }

    /// <summary>Gets or sets settings.</summary>
    [Key(3)]
    public LobbySettingsMessage Settings { get; set; } = new();

    /// <summary>Gets or sets members.</summary>
    [Key(4)]
    public LobbyMemberMessage[] Members { get; set; } = Array.Empty<LobbyMemberMessage>();

    /// <summary>Gets or sets active game id when the lobby is in game.</summary>
    [Key(5)]
    public Guid? ActiveGameId { get; set; }

    /// <summary>Gets or sets recent visible lobby chat messages.</summary>
    [Key(6)]
    public LobbyChatMessageEvent[] RecentChat { get; set; } = Array.Empty<LobbyChatMessageEvent>();
}

/// <summary>Request fetching the latest state of a lobby.</summary>
[MessagePackObject]
public sealed class GetLobbyStateRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }
}

/// <summary>Request creating a lobby.</summary>
[MessagePackObject]
public sealed class CreateLobbyRequest
{
    /// <summary>Gets or sets host player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets host display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets lobby settings.</summary>
    [Key(2)]
    public LobbySettingsMessage Settings { get; set; } = new();
}

/// <summary>Request joining a lobby by id or code.</summary>
[MessagePackObject]
public sealed class JoinLobbyRequest
{
    /// <summary>Gets or sets joining player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets optional lobby id.</summary>
    [Key(1)]
    public Guid? LobbyId { get; set; }

    /// <summary>Gets or sets optional join code.</summary>
    [Key(2)]
    public string? JoinCode { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(3)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets LobbyRole int value.</summary>
    [Key(4)]
    public int Role { get; set; }

    /// <summary>Gets or sets optional password.</summary>
    [Key(5)]
    public string? Password { get; set; }
}

/// <summary>Request listing joinable public lobbies.</summary>
[MessagePackObject]
public sealed class ListPublicLobbiesRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Summary of one public lobby for the browser.</summary>
[MessagePackObject]
public sealed class PublicLobbySummaryMessage
{
    /// <summary>Gets or sets lobby id.</summary>
    [Key(0)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets join code.</summary>
    [Key(1)]
    public string JoinCode { get; set; } = string.Empty;

    /// <summary>Gets or sets lobby name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets LobbyVisibility int value.</summary>
    [Key(3)]
    public int Visibility { get; set; }

    /// <summary>Gets or sets LobbyStatus int value.</summary>
    [Key(4)]
    public int Status { get; set; }

    /// <summary>Gets or sets current player count.</summary>
    [Key(5)]
    public int PlayerCount { get; set; }

    /// <summary>Gets or sets maximum players.</summary>
    [Key(6)]
    public int MaxPlayers { get; set; }

    /// <summary>Gets or sets current spectator count.</summary>
    [Key(7)]
    public int SpectatorCount { get; set; }

    /// <summary>Gets or sets maximum spectators.</summary>
    [Key(8)]
    public int MaxSpectators { get; set; }
}

/// <summary>Response listing public lobbies sorted by name.</summary>
[MessagePackObject]
public sealed class PublicLobbyListResponse
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets public lobby summaries.</summary>
    [Key(1)]
    public PublicLobbySummaryMessage[] Lobbies { get; set; } = Array.Empty<PublicLobbySummaryMessage>();
}

/// <summary>Request leaving a lobby.</summary>
[MessagePackObject]
public sealed class LeaveLobbyRequest
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }
}

/// <summary>Request updating lobby settings.</summary>
[MessagePackObject]
public sealed class UpdateLobbySettingsRequest
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets new settings.</summary>
    [Key(2)]
    public LobbySettingsMessage Settings { get; set; } = new();
}

/// <summary>Request changing a member role.</summary>
[MessagePackObject]
public sealed class SetLobbyRoleRequest
{
    /// <summary>Gets or sets actor id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets target member id.</summary>
    [Key(2)]
    public Guid TargetPlayerId { get; set; }

    /// <summary>Gets or sets LobbyRole int value.</summary>
    [Key(3)]
    public int Role { get; set; }
}

/// <summary>Request changing readiness.</summary>
[MessagePackObject]
public sealed class SetLobbyReadyRequest
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets ready state.</summary>
    [Key(2)]
    public bool Ready { get; set; }
}

/// <summary>Request assigning/staging a character for a Player in a lobby.</summary>
[MessagePackObject]
public sealed class AssignLobbyCharacterRequest
{
    /// <summary>Gets or sets acting member id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets target Player member id.</summary>
    [Key(2)]
    public Guid TargetPlayerId { get; set; }

    /// <summary>Gets or sets character id (or null to clear).</summary>
    [Key(3)]
    public Guid? CharacterId { get; set; }
}

/// <summary>Request setting spectator follow target.</summary>
[MessagePackObject]
public sealed class SetFollowTargetRequest
{
    /// <summary>Gets or sets actor id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets target spectator member id.</summary>
    [Key(2)]
    public Guid TargetPlayerId { get; set; }

    /// <summary>Gets or sets follow target character id.</summary>
    [Key(3)]
    public Guid? FollowCharacterId { get; set; }
}

/// <summary>Request starting a lobby/game.</summary>
[MessagePackObject]
public sealed class StartLobbyRequest
{
    /// <summary>Gets or sets host player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets active party character ids.</summary>
    [Key(2)]
    public Guid[]? ActivePartyCharacterIds { get; set; }
}

/// <summary>Request kicking a lobby member.</summary>
[MessagePackObject]
public sealed class KickLobbyMemberRequest
{
    /// <summary>Gets or sets host id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets target member id.</summary>
    [Key(2)]
    public Guid TargetPlayerId { get; set; }
}

/// <summary>Request transferring host role.</summary>
[MessagePackObject]
public sealed class TransferLobbyHostRequest
{
    /// <summary>Gets or sets current host id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets target Player member id.</summary>
    [Key(2)]
    public Guid TargetPlayerId { get; set; }
}

/// <summary>Request inviting a player to a lobby.</summary>
[MessagePackObject]
public sealed class InviteToLobbyRequest
{
    /// <summary>Gets or sets inviter player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets invitee player id.</summary>
    [Key(2)]
    public Guid InviteeId { get; set; }
}

/// <summary>Request sending a lobby chat message.</summary>
[MessagePackObject]
public sealed class LobbyChatRequest
{
    /// <summary>Gets or sets sender player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets channel int value.</summary>
    [Key(2)]
    public int Channel { get; set; }

    /// <summary>Gets or sets message text.</summary>
    [Key(3)]
    public string Text { get; set; } = string.Empty;
}

/// <summary>Server lobby state update event/response.</summary>
[MessagePackObject]
public sealed class LobbyStateUpdatedEvent
{
    /// <summary>Gets or sets lobby state.</summary>
    [Key(0)]
    public LobbyStateMessage Lobby { get; set; } = new();
}

/// <summary>Server event indicating lobby started and transitioned to game session.</summary>
[MessagePackObject]
public sealed class LobbyStartedEvent
{
    /// <summary>Gets or sets lobby state.</summary>
    [Key(0)]
    public LobbyStateMessage Lobby { get; set; } = new();

    /// <summary>Gets or sets created/restored game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets save slot id.</summary>
    [Key(2)]
    public string SaveId { get; set; } = string.Empty;
}

/// <summary>Server event indicating lobby closed.</summary>
[MessagePackObject]
public sealed class LobbyClosedEvent
{
    /// <summary>Gets or sets lobby id.</summary>
    [Key(0)]
    public Guid LobbyId { get; set; }
}

/// <summary>Server-stamped lobby chat event.</summary>
[MessagePackObject]
public sealed class LobbyChatMessageEvent
{
    /// <summary>Gets or sets message id.</summary>
    [Key(0)]
    public Guid MessageId { get; set; }

    /// <summary>Gets or sets lobby id.</summary>
    [Key(1)]
    public Guid LobbyId { get; set; }

    /// <summary>Gets or sets sender player id.</summary>
    [Key(2)]
    public Guid SenderId { get; set; }

    /// <summary>Gets or sets sender display name.</summary>
    [Key(3)]
    public string SenderName { get; set; } = string.Empty;

    /// <summary>Gets or sets sender role int value.</summary>
    [Key(4)]
    public int SenderRole { get; set; }

    /// <summary>Gets or sets channel int value.</summary>
    [Key(5)]
    public int Channel { get; set; }

    /// <summary>Gets or sets sanitized text.</summary>
    [Key(6)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gets or sets game elapsed seconds.</summary>
    [Key(7)]
    public long GameElapsedSeconds { get; set; }

    /// <summary>Gets or sets server UTC timestamp ticks.</summary>
    [Key(8)]
    public long TimestampUtcTicks { get; set; }
}

/// <summary>Structured lobby/friends/vault error event.</summary>
[MessagePackObject]
public sealed class LobbyErrorEvent
{
    /// <summary>Gets or sets error code.</summary>
    [Key(0)]
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets error message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;
}

/// <summary>Vault character summary DTO.</summary>
[MessagePackObject]
public sealed class VaultCharacterSummaryMessage
{
    /// <summary>Gets or sets vault character id.</summary>
    [Key(0)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets owner player id.</summary>
    [Key(1)]
    public Guid OwnerPlayerId { get; set; }

    /// <summary>Gets or sets name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets class id.</summary>
    [Key(3)]
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Gets or sets species id.</summary>
    [Key(4)]
    public string SpeciesId { get; set; } = string.Empty;

    /// <summary>Gets or sets level.</summary>
    [Key(5)]
    public int Level { get; set; }

    /// <summary>Gets or sets current version.</summary>
    [Key(6)]
    public int CurrentVersion { get; set; }

    /// <summary>Gets or sets creation UTC ticks.</summary>
    [Key(7)]
    public long CreatedAtTicks { get; set; }

    /// <summary>Gets or sets update UTC ticks.</summary>
    [Key(8)]
    public long UpdatedAtTicks { get; set; }

    /// <summary>Gets or sets campaign pack id associated with this vault copy.</summary>
    [Key(9)]
    public string? CampaignId { get; set; }

    /// <summary>Gets or sets human-readable campaign name associated with this vault copy.</summary>
    [Key(10)]
    public string? CampaignName { get; set; }

    /// <summary>Gets or sets optional player-facing procedural world name.</summary>
    [Key(11)]
    public string? WorldName { get; set; }

    /// <summary>Gets or sets most recent source save slot id that synced this copy.</summary>
    [Key(12)]
    public string? SourceSaveId { get; set; }

    /// <summary>Gets or sets most recent source save display name.</summary>
    [Key(13)]
    public string? SourceSaveName { get; set; }

    /// <summary>Gets or sets original vault character id when this row is a divergence branch.</summary>
    [Key(14)]
    public Guid? OriginVaultCharacterId { get; set; }

    /// <summary>Gets or sets whether this row is a divergence branch copy.</summary>
    [Key(15)]
    public bool IsBranch { get; set; }

    /// <summary>Gets or sets whether this branch is orphaned with no existing save link.</summary>
    [Key(16)]
    public bool IsOrphaned { get; set; }

    /// <summary>Gets or sets whether this vault copy is referenced by an existing campaign save.</summary>
    [Key(17)]
    public bool IsLinked { get; set; }

    /// <summary>Gets or sets whether this row is an explicit copy created from another vault row.</summary>
    [Key(18)]
    public bool IsCopy { get; set; }

    /// <summary>Gets or sets whether this row is an original/master vault character.</summary>
    [Key(19)]
    public bool IsOriginal { get; set; }

    /// <summary>Gets or sets display names of existing campaign saves linked to this vault copy.</summary>
    [Key(20)]
    public string[] LinkedSaveNames { get; set; } = Array.Empty<string>();
}

/// <summary>Request listing a player's vault characters.</summary>
[MessagePackObject]
public sealed class ListVaultCharactersRequest
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Response listing vault characters.</summary>
[MessagePackObject]
public sealed class VaultListResponse
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets vault character summaries.</summary>
    [Key(1)]
    public VaultCharacterSummaryMessage[] Characters { get; set; } = Array.Empty<VaultCharacterSummaryMessage>();
}

/// <summary>Request getting a vault character metadata/snapshot reference.</summary>
[MessagePackObject]
public sealed class GetVaultCharacterRequest
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets vault character id.</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets optional version.</summary>
    [Key(2)]
    public int? Version { get; set; }
}

/// <summary>Request deleting a vault character.</summary>
[MessagePackObject]
public sealed class DeleteVaultCharacterRequest
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets vault character id.</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets whether linked campaign copies should be detached before deletion.</summary>
    [Key(2)]
    public bool Unlink { get; set; }
}

/// <summary>Request creating an explicit independent copy of a vault character.</summary>
[MessagePackObject]
public sealed class CopyVaultCharacterRequest
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets source vault character id.</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }
}

/// <summary>Event confirming a vault character copy was created.</summary>
[MessagePackObject]
public sealed class VaultCharacterCopiedEvent
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets source vault character id.</summary>
    [Key(1)]
    public Guid SourceVaultCharacterId { get; set; }

    /// <summary>Gets or sets newly created vault character summary.</summary>
    [Key(2)]
    public VaultCharacterSummaryMessage Character { get; set; } = new();
}

/// <summary>Request listing unlinked or missing-vault campaign characters that can be restored into the Vault.</summary>
[MessagePackObject]
public sealed class ListRecoverableVaultCharactersRequest
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Recoverable campaign character candidate for Vault restoration.</summary>
[MessagePackObject]
public sealed class RecoverableVaultCharacterMessage
{
    /// <summary>Gets or sets source kind (session or save).</summary>
    [Key(0)]
    public string SourceKind { get; set; } = string.Empty;

    /// <summary>Gets or sets source id (game id for sessions, save id for saves).</summary>
    [Key(1)]
    public string SourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets human-readable source label.</summary>
    [Key(2)]
    public string SourceLabel { get; set; } = string.Empty;

    /// <summary>Gets or sets campaign-local character id.</summary>
    [Key(3)]
    public Guid CampaignCharacterId { get; set; }

    /// <summary>Gets or sets character name.</summary>
    [Key(4)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets class id.</summary>
    [Key(5)]
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Gets or sets species id.</summary>
    [Key(6)]
    public string SpeciesId { get; set; } = string.Empty;

    /// <summary>Gets or sets character level.</summary>
    [Key(7)]
    public int Level { get; set; }

    /// <summary>Gets or sets previous vault character id when present.</summary>
    [Key(8)]
    public Guid? PreviousVaultCharacterId { get; set; }

    /// <summary>Gets or sets previous vault base version when present.</summary>
    [Key(9)]
    public int? PreviousVaultBaseVersion { get; set; }

    /// <summary>Gets or sets campaign pack id.</summary>
    [Key(10)]
    public string? CampaignId { get; set; }

    /// <summary>Gets or sets campaign name.</summary>
    [Key(11)]
    public string? CampaignName { get; set; }

    /// <summary>Gets or sets optional world name.</summary>
    [Key(12)]
    public string? WorldName { get; set; }
}

/// <summary>Response listing recoverable campaign characters.</summary>
[MessagePackObject]
public sealed class ListRecoverableVaultCharactersResponse
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets recoverable candidates.</summary>
    [Key(1)]
    public RecoverableVaultCharacterMessage[] Candidates { get; set; } = Array.Empty<RecoverableVaultCharacterMessage>();
}

/// <summary>Request restoring a campaign character into the Vault as a new master.</summary>
[MessagePackObject]
public sealed class RecoverVaultCharacterRequest
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets source kind (session or save).</summary>
    [Key(1)]
    public string SourceKind { get; set; } = string.Empty;

    /// <summary>Gets or sets source id (game id for sessions, save id for saves).</summary>
    [Key(2)]
    public string SourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets campaign-local character id.</summary>
    [Key(3)]
    public Guid CampaignCharacterId { get; set; }
}

/// <summary>Event confirming a campaign character was restored into the Vault.</summary>
[MessagePackObject]
public sealed class VaultCharacterRecoveredEvent
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets campaign-local character id that was re-linked.</summary>
    [Key(1)]
    public Guid CampaignCharacterId { get; set; }

    /// <summary>Gets or sets source kind (session or save).</summary>
    [Key(2)]
    public string SourceKind { get; set; } = string.Empty;

    /// <summary>Gets or sets source id (game id for sessions, save id for saves).</summary>
    [Key(3)]
    public string SourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets restored vault character summary.</summary>
    [Key(4)]
    public VaultCharacterSummaryMessage Character { get; set; } = new();
}

/// <summary>Request importing a vault character as a campaign-local copy.</summary>
[MessagePackObject]
public sealed class ImportVaultCharacterRequest
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets vault character id.</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets new campaign-local character id.</summary>
    [Key(2)]
    public Guid CampaignCharacterId { get; set; }

    /// <summary>Gets or sets optional source version.</summary>
    [Key(3)]
    public int? Version { get; set; }
}

/// <summary>Response confirming vault character import.</summary>
[MessagePackObject]
public sealed class ImportVaultCharacterResponse
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets campaign-local character id.</summary>
    [Key(1)]
    public Guid CampaignCharacterId { get; set; }

    /// <summary>Gets or sets source vault character id.</summary>
    [Key(2)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets recorded base version.</summary>
    [Key(3)]
    public int BaseVersion { get; set; }
}

/// <summary>Request syncing campaign-local changes back to the vault.</summary>
[MessagePackObject]
public sealed class SyncVaultCharacterRequest
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets linked vault character id.</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets base version of the campaign copy.</summary>
    [Key(2)]
    public int BaseVersion { get; set; }
}

/// <summary>Event indicating vault sync completed (possibly by creating a new branch).</summary>
[MessagePackObject]
public sealed class VaultCharacterSyncedEvent
{
    /// <summary>Gets or sets original vault character id.</summary>
    [Key(0)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets resulting vault character id (branch id on divergence).</summary>
    [Key(1)]
    public Guid ResultVaultCharacterId { get; set; }

    /// <summary>Gets or sets new version.</summary>
    [Key(2)]
    public int Version { get; set; }

    /// <summary>Gets or sets whether a new branch copy was created.</summary>
    [Key(3)]
    public bool BranchCreated { get; set; }
}

/// <summary>Event confirming a vault character was deleted.</summary>
[MessagePackObject]
public sealed class VaultCharacterDeletedEvent
{
    /// <summary>Gets or sets owner player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets vault character id.</summary>
    [Key(1)]
    public Guid VaultCharacterId { get; set; }

    /// <summary>Gets or sets whether deletion succeeded.</summary>
    [Key(2)]
    public bool Deleted { get; set; }

    /// <summary>Gets or sets number of linked campaign copies detached before deletion.</summary>
    [Key(3)]
    public int UnlinkedCampaignCopies { get; set; }
}

/// <summary>Request searching player profiles by friend tag, username, or display name fragment.</summary>
[MessagePackObject]
public sealed class SearchProfilesRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets search query.</summary>
    [Key(1)]
    public string Query { get; set; } = string.Empty;
}

/// <summary>Profile summary result for player-search pickers.</summary>
[MessagePackObject]
public sealed class ProfileSearchResultMessage
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets friend tag.</summary>
    [Key(2)]
    public string FriendTag { get; set; } = string.Empty;
}

/// <summary>Response listing matching profiles for friend request pickers.</summary>
[MessagePackObject]
public sealed class ProfileSearchResponse
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets matching profiles.</summary>
    [Key(1)]
    public ProfileSearchResultMessage[] Results { get; set; } = Array.Empty<ProfileSearchResultMessage>();
}

/// <summary>Friend profile DTO.</summary>
[MessagePackObject]
public sealed class FriendProfileMessage
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets friend tag.</summary>
    [Key(2)]
    public string FriendTag { get; set; } = string.Empty;

    /// <summary>Gets or sets presence int value.</summary>
    [Key(3)]
    public int Presence { get; set; }
}

/// <summary>Request sending a friend request.</summary>
[MessagePackObject]
public sealed class SendFriendRequestMessage
{
    /// <summary>Gets or sets requester player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets target player id.</summary>
    [Key(1)]
    public Guid TargetPlayerId { get; set; }
}

/// <summary>Request responding to a friend request.</summary>
[MessagePackObject]
public sealed class RespondFriendRequestMessage
{
    /// <summary>Gets or sets responder player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets requester id.</summary>
    [Key(1)]
    public Guid FromPlayerId { get; set; }

    /// <summary>Gets or sets acceptance flag.</summary>
    [Key(2)]
    public bool Accept { get; set; }
}

/// <summary>Request removing a friend.</summary>
[MessagePackObject]
public sealed class RemoveFriendMessage
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets friend id.</summary>
    [Key(1)]
    public Guid FriendId { get; set; }
}

/// <summary>Request blocking a player.</summary>
[MessagePackObject]
public sealed class BlockPlayerMessage
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets target player id.</summary>
    [Key(1)]
    public Guid TargetPlayerId { get; set; }
}

/// <summary>Request listing friends and friend-visible presence.</summary>
[MessagePackObject]
public sealed class ListFriendsRequest
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Request listing incoming pending friend requests with requester details.</summary>
[MessagePackObject]
public sealed class ListPendingFriendRequestsRequest
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Incoming pending friend request summary.</summary>
[MessagePackObject]
public sealed class PendingFriendRequestMessage
{
    /// <summary>Gets or sets requester player id.</summary>
    [Key(0)]
    public Guid FromPlayerId { get; set; }

    /// <summary>Gets or sets requester display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets requester friend tag.</summary>
    [Key(2)]
    public string FriendTag { get; set; } = string.Empty;

    /// <summary>Gets or sets creation UTC ticks.</summary>
    [Key(3)]
    public long CreatedAtTicks { get; set; }
}

/// <summary>Response listing incoming pending friend requests.</summary>
[MessagePackObject]
public sealed class PendingFriendRequestsResponse
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets incoming pending requests.</summary>
    [Key(1)]
    public PendingFriendRequestMessage[] Requests { get; set; } = Array.Empty<PendingFriendRequestMessage>();
}

/// <summary>Friend list update / response.</summary>
[MessagePackObject]
public sealed class FriendListUpdatedEvent
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets friends.</summary>
    [Key(1)]
    public FriendProfileMessage[] Friends { get; set; } = Array.Empty<FriendProfileMessage>();
}

/// <summary>Incoming friend request event.</summary>
[MessagePackObject]
public sealed class FriendRequestReceivedEvent
{
    /// <summary>Gets or sets requester id.</summary>
    [Key(0)]
    public Guid FromPlayerId { get; set; }

    /// <summary>Gets or sets recipient id.</summary>
    [Key(1)]
    public Guid ToPlayerId { get; set; }

    /// <summary>Gets or sets creation UTC ticks.</summary>
    [Key(2)]
    public long CreatedAtTicks { get; set; }
}

/// <summary>Friend presence update event.</summary>
[MessagePackObject]
public sealed class PresenceUpdatedEvent
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets presence int value.</summary>
    [Key(1)]
    public int Status { get; set; }

    /// <summary>Gets or sets update UTC ticks.</summary>
    [Key(2)]
    public long UpdatedAtTicks { get; set; }
}

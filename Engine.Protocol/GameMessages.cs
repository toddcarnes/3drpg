// <copyright file="GameMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Server-side scene projection mode requested by a client.</summary>
public enum SceneProjectionMode
{
    /// <summary>Server projects the active elevation layer Z into a 2D slice with connector glyphs and drop-off depth hints.</summary>
    LayerSlice2D = 0,

    /// <summary>Server projects the highest non-void surface across all elevation layers.</summary>
    TopDown2D = 1,

    /// <summary>Server sends all 3D elevation layers and vertical connectors alongside the active slice.</summary>
    Full3D = 2,
}

/// <summary>Request the authoritative snapshot for a running game.</summary>
[MessagePackObject]
public sealed class GetGameSnapshotRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets the requested server-side scene projection mode.</summary>
    [Key(2)]
    public SceneProjectionMode ProjectionMode { get; set; } = SceneProjectionMode.LayerSlice2D;

    /// <summary>Gets or sets optional vertical elevation layer Z to project (defaults to the controlled character's Z).</summary>
    [Key(3)]
    public int? ActiveZ { get; set; }
}

/// <summary>Request moving the controlled character one grid step during exploration.</summary>
[MessagePackObject]
public sealed class ExplorationMoveRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets grid x delta (-1, 0, or 1).</summary>
    [Key(2)]
    public int Dx { get; set; }

    /// <summary>Gets or sets grid y delta (-1, 0, or 1).</summary>
    [Key(3)]
    public int Dy { get; set; }

    /// <summary>Gets or sets optional vertical layer delta (-1, 0, or 1) for traversing a vertical connector.</summary>
    [Key(4)]
    public int Dz { get; set; }
}

/// <summary>Request searching the current scene for hidden features.</summary>
[MessagePackObject]
public sealed class ExplorationSearchRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Request attempting the Hide action in exploration.</summary>
[MessagePackObject]
public sealed class ExplorationHideRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Request interacting with a scene door.</summary>
[MessagePackObject]
public sealed class ExplorationDoorActionRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets door id.</summary>
    [Key(2)]
    public string DoorId { get; set; } = string.Empty;

    /// <summary>Gets or sets action: pick, bash, open, or close.</summary>
    [Key(3)]
    public string Action { get; set; } = string.Empty;
}

/// <summary>Request attempting to disarm a detected trap.</summary>
[MessagePackObject]
public sealed class ExplorationDisarmTrapRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets trap id.</summary>
    [Key(2)]
    public string TrapId { get; set; } = string.Empty;
}

/// <summary>Trap runtime snapshot for game clients.</summary>
[MessagePackObject]
public sealed class GameTrapSnapshotMessage
{
    /// <summary>Gets or sets trap id.</summary>
    [Key(0)]
    public string TrapId { get; set; } = string.Empty;

    /// <summary>Gets or sets trap name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the trap has been detected.</summary>
    [Key(2)]
    public bool Detected { get; set; }

    /// <summary>Gets or sets whether the trap has been disarmed.</summary>
    [Key(3)]
    public bool Disarmed { get; set; }

    /// <summary>Gets or sets whether the trap has been triggered.</summary>
    [Key(4)]
    public bool Triggered { get; set; }

    /// <summary>Gets or sets disarm DC.</summary>
    [Key(5)]
    public int DisarmDC { get; set; }

    /// <summary>Gets or sets disarm skill expression.</summary>
    [Key(6)]
    public string DisarmSkill { get; set; } = string.Empty;

    /// <summary>Gets or sets grid x coordinate (-1 when unplaced).</summary>
    [Key(7)]
    public int X { get; set; } = -1;

    /// <summary>Gets or sets grid y coordinate (-1 when unplaced).</summary>
    [Key(8)]
    public int Y { get; set; } = -1;

    /// <summary>Gets or sets vertical elevation layer Z.</summary>
    [Key(9)]
    public int Z { get; set; }
}

/// <summary>Door runtime snapshot for game clients.</summary>
[MessagePackObject]
public sealed class GameDoorSnapshotMessage
{
    /// <summary>Gets or sets door id.</summary>
    [Key(0)]
    public string DoorId { get; set; } = string.Empty;

    /// <summary>Gets or sets grid x coordinate.</summary>
    [Key(1)]
    public int X { get; set; }

    /// <summary>Gets or sets grid y coordinate.</summary>
    [Key(2)]
    public int Y { get; set; }

    /// <summary>Gets or sets whether the door is secret.</summary>
    [Key(3)]
    public bool Secret { get; set; }

    /// <summary>Gets or sets whether the door starts locked.</summary>
    [Key(4)]
    public bool Locked { get; set; }

    /// <summary>Gets or sets whether the door is currently unlocked.</summary>
    [Key(5)]
    public bool Unlocked { get; set; }

    /// <summary>Gets or sets whether the door is currently open.</summary>
    [Key(6)]
    public bool Open { get; set; }

    /// <summary>Gets or sets whether a secret door has been discovered.</summary>
    [Key(7)]
    public bool Discovered { get; set; }

    /// <summary>Gets or sets unlock DC when defined.</summary>
    [Key(8)]
    public int UnlockDC { get; set; }

    /// <summary>Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).</summary>
    [Key(9)]
    public int Z { get; set; }
}

/// <summary>Active party member snapshot for TUI/game clients.</summary>
[MessagePackObject]
public sealed class GamePartyMemberSnapshotMessage
{
    /// <summary>Gets or sets character id.</summary>
    [Key(0)]
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets owning player id.</summary>
    [Key(1)]
    public Guid OwnerId { get; set; }

    /// <summary>Gets or sets character name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets class id.</summary>
    [Key(3)]
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Gets or sets character level.</summary>
    [Key(4)]
    public int Level { get; set; }

    /// <summary>Gets or sets current hit points.</summary>
    [Key(5)]
    public int CurrentHp { get; set; }

    /// <summary>Gets or sets maximum hit points.</summary>
    [Key(6)]
    public int MaxHp { get; set; }

    /// <summary>Gets or sets armor class.</summary>
    [Key(7)]
    public int ArmorClass { get; set; }

    /// <summary>Gets or sets grid x coordinate.</summary>
    [Key(8)]
    public int X { get; set; }

    /// <summary>Gets or sets grid y coordinate.</summary>
    [Key(9)]
    public int Y { get; set; }

    /// <summary>Gets or sets vertical elevation layer Z.</summary>
    [Key(10)]
    public int Z { get; set; }

    /// <summary>Gets or sets whether this party member is dead.</summary>
    [Key(11)]
    public bool IsDead { get; set; }

    /// <summary>Gets or sets remaining unspent Hit Dice for this character.</summary>
    [Key(12)]
    public int HitDiceRemaining { get; set; }

    /// <summary>Gets or sets total Hit Dice for this character.</summary>
    [Key(13)]
    public int HitDiceTotal { get; set; }

    /// <summary>Gets or sets current experience points.</summary>
    [Key(14)]
    public int ExperiencePoints { get; set; }

    /// <summary>Gets or sets XP required for the next level.</summary>
    [Key(15)]
    public int NextLevelXp { get; set; }

    /// <summary>Gets or sets number of pending level-ups available.</summary>
    [Key(16)]
    public int PendingLevelUps { get; set; }

    /// <summary>Gets or sets active condition/effect entries.</summary>
    [Key(17)]
    public GameActiveEffectMessage[] ActiveEffects { get; set; } = Array.Empty<GameActiveEffectMessage>();

    /// <summary>Gets or sets exhaustion level (0-6).</summary>
    [Key(18)]
    public int Exhaustion { get; set; }

    /// <summary>Gets or sets concentration spell content id when concentrating.</summary>
    [Key(19)]
    public string? ConcentrationSpellId { get; set; }

    /// <summary>Gets or sets concentration spell display name when concentrating.</summary>
    [Key(20)]
    public string? ConcentrationSpellName { get; set; }

    /// <summary>Gets or sets temporary hit points.</summary>
    [Key(21)]
    public int TemporaryHp { get; set; }

    /// <summary>Gets or sets whether this member is Stable at 0 HP.</summary>
    [Key(22)]
    public bool IsStable { get; set; }

    /// <summary>Gets or sets death save successes.</summary>
    [Key(23)]
    public int DeathSaveSuccesses { get; set; }

    /// <summary>Gets or sets death save failures.</summary>
    [Key(24)]
    public int DeathSaveFailures { get; set; }

    /// <summary>Gets or sets whether this party member is Hidden.</summary>
    [Key(25)]
    public bool IsHidden { get; set; }

    /// <summary>Gets or sets the Hidden Stealth check total when visible to its owning player.</summary>
    [Key(26)]
    public int? HiddenCheckTotal { get; set; }
}

/// <summary>Authoritative game snapshot for the TUI game screen.</summary>
[MessagePackObject]
public sealed class GameSnapshotResponse
{
    /// <summary>Gets or sets game id.</summary>
    [Key(0)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets scene id.</summary>
    [Key(1)]
    public string? SceneId { get; set; }

    /// <summary>Gets or sets scene display name.</summary>
    [Key(2)]
    public string SceneName { get; set; } = string.Empty;

    /// <summary>Gets or sets scene description.</summary>
    [Key(3)]
    public string SceneDescription { get; set; } = string.Empty;

    /// <summary>Gets or sets scene width.</summary>
    [Key(4)]
    public int Width { get; set; }

    /// <summary>Gets or sets scene height.</summary>
    [Key(5)]
    public int Height { get; set; }

    /// <summary>Gets or sets terrain rows.</summary>
    [Key(6)]
    public string[] TerrainRows { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets active party snapshots.</summary>
    [Key(7)]
    public GamePartyMemberSnapshotMessage[] ActiveParty { get; set; } = Array.Empty<GamePartyMemberSnapshotMessage>();

    /// <summary>Gets or sets elapsed clock seconds.</summary>
    [Key(8)]
    public long ElapsedSeconds { get; set; }

    /// <summary>Gets or sets whether combat is active.</summary>
    [Key(9)]
    public bool InCombat { get; set; }

    /// <summary>Gets or sets scene doors visible to the party.</summary>
    [Key(10)]
    public GameDoorSnapshotMessage[] Doors { get; set; } = Array.Empty<GameDoorSnapshotMessage>();

    /// <summary>Gets or sets scene trap states.</summary>
    [Key(11)]
    public GameTrapSnapshotMessage[] Traps { get; set; } = Array.Empty<GameTrapSnapshotMessage>();

    /// <summary>Gets or sets active combat snapshot when in combat.</summary>
    [Key(12)]
    public GameCombatSnapshotMessage? Combat { get; set; }

    /// <summary>Gets or sets recent shared session event log lines.</summary>
    [Key(13)]
    public string[] RecentLog { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets unclaimed loot drops in the current scene.</summary>
    [Key(14)]
    public GameLootDropMessage[] Loot { get; set; } = Array.Empty<GameLootDropMessage>();

    /// <summary>Gets or sets visible exits leading to other scenes.</summary>
    [Key(15)]
    public SceneExitSnapshotMessage[] Exits { get; set; } = Array.Empty<SceneExitSnapshotMessage>();

    /// <summary>Gets or sets NPCs present in the current scene.</summary>
    [Key(16)]
    public SceneNpcSnapshotMessage[] Npcs { get; set; } = Array.Empty<SceneNpcSnapshotMessage>();

    /// <summary>Gets or sets merchants present in the current scene.</summary>
    [Key(17)]
    public SceneMerchantSnapshotMessage[] Merchants { get; set; } = Array.Empty<SceneMerchantSnapshotMessage>();

    /// <summary>Gets or sets the server-side projection mode used to build this snapshot.</summary>
    [Key(18)]
    public SceneProjectionMode ProjectionMode { get; set; } = SceneProjectionMode.LayerSlice2D;

    /// <summary>Gets or sets the active vertical elevation layer Z.</summary>
    [Key(19)]
    public int ActiveZ { get; set; }

    /// <summary>Gets or sets canonical floor elevation in feet for <see cref="ActiveZ"/>.</summary>
    [Key(20)]
    public int ElevationFeet { get; set; }

    /// <summary>Gets or sets clear ceiling height in feet for <see cref="ActiveZ"/>.</summary>
    [Key(21)]
    public int CeilingHeightFeet { get; set; } = 10;

    /// <summary>Gets or sets vertical connectors visible on the active layer (or all layers in <see cref="SceneProjectionMode.Full3D"/>).</summary>
    [Key(22)]
    public SceneVerticalConnectorSnapshotMessage[] VerticalConnectors { get; set; } = Array.Empty<SceneVerticalConnectorSnapshotMessage>();

    /// <summary>Gets or sets drop-off depth hints for void cells looking down onto a lower floor.</summary>
    [Key(23)]
    public SceneDepthHintSnapshotMessage[] DepthHints { get; set; } = Array.Empty<SceneDepthHintSnapshotMessage>();

    /// <summary>Gets or sets full 3D elevation layers (populated when <see cref="ProjectionMode"/> is <see cref="SceneProjectionMode.Full3D"/>).</summary>
    [Key(24)]
    public SceneLayerSnapshotMessage[] Layers { get; set; } = Array.Empty<SceneLayerSnapshotMessage>();

    /// <summary>Gets or sets current view mode (Overland or LocalScene).</summary>
    [Key(25)]
    public GameViewMode ViewMode { get; set; } = GameViewMode.LocalScene;

    /// <summary>Gets or sets current overland position when the session is procedural.</summary>
    [Key(26)]
    public OverlandCoordinateMessage? OverlandPosition { get; set; }

    /// <summary>Gets or sets pending interrupted overland travel summary, if any.</summary>
    [Key(27)]
    public PendingTravelMessage? PendingTravel { get; set; }

    /// <summary>Gets or sets the pending shared-time action vote, if any.</summary>
    [Key(28)]
    public GamePendingSharedTimeActionMessage? PendingSharedTimeAction { get; set; }

    /// <summary>Gets or sets active-slice terrain movement codes per row ('.' normal, '~' difficult, '#' blocked).</summary>
    [Key(29)]
    public string[] TerrainCodes { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets server-authoritative rest state and Long Rest cooldown metadata.</summary>
    [Key(30)]
    public GameRestStatusMessage? Rest { get; set; }

    /// <summary>Gets or sets whether all active-party members are dead (party defeated).</summary>
    [Key(31)]
    public bool PartyDefeated { get; set; }

    /// <summary>Gets or sets whether no active-party member can act (all dead or at 0 HP).</summary>
    [Key(32)]
    public bool PartyAllIncapacitated { get; set; }

    /// <summary>Gets or sets server-computed tracked quest guidance summary, if any.</summary>
    [Key(33)]
    public GameTrackedQuestMessage? TrackedQuest { get; set; }

    /// <summary>Gets or sets session participants with roles and presence status.</summary>
    [Key(34)]
    public GameSessionParticipantMessage[] SessionParticipants { get; set; } = Array.Empty<GameSessionParticipantMessage>();

    /// <summary>Gets or sets whether the active campaign is tagged as a tutorial.</summary>
    [Key(35)]
    public bool IsTutorialCampaign { get; set; }

    /// <summary>Gets or sets visible light sources on the active elevation slice (static scene features).</summary>
    [Key(36)]
    public GameSceneLightMessage[] Lights { get; set; } = Array.Empty<GameSceneLightMessage>();

    /// <summary>Gets or sets total elevation layer count for the active local scene (0 when not in a local scene).</summary>
    [Key(37)]
    public int LayerCount { get; set; }

    /// <summary>Gets or sets the lowest elevation layer Z in the active local scene.</summary>
    [Key(38)]
    public int LowestZ { get; set; }

    /// <summary>Gets or sets the highest elevation layer Z in the active local scene.</summary>
    [Key(39)]
    public int HighestZ { get; set; }

    /// <summary>Gets or sets the light level ("Bright", "Dim", or "Darkness") at the observing character's cell when known.</summary>
    [Key(40)]
    public string? CurrentLightLevel { get; set; }

    /// <summary>Gets or sets active purchased services (hirelings, temporary benefits) currently in effect.</summary>
    [Key(41)]
    public GameActiveServiceMessage[] ActiveServices { get; set; } = Array.Empty<GameActiveServiceMessage>();

    /// <summary>Gets or sets active session rule/world variants.</summary>
    [Key(42)]
    public GameRuleVariantsMessage RuleVariants { get; set; } = new();
}

/// <summary>Session-level alternate rule/world variants active for all players.</summary>
[MessagePackObject]
public sealed class GameRuleVariantsMessage
{
    /// <summary>Gets or sets whether multiclassing is enabled.</summary>
    [Key(0)]
    public bool MulticlassingEnabled { get; set; }

    /// <summary>Gets or sets whether milestone leveling is enabled.</summary>
    [Key(1)]
    public bool MilestoneLeveling { get; set; }

    /// <summary>Gets or sets whether the encumbrance variant is enabled.</summary>
    [Key(2)]
    public bool EncumbranceVariant { get; set; }

    /// <summary>Gets or sets whether coins are weightless.</summary>
    [Key(3)]
    public bool WeightlessCoins { get; set; }
}

/// <summary>One active purchased service status entry embedded in a game snapshot.</summary>
[MessagePackObject]
public sealed class GameActiveServiceMessage
{
    /// <summary>Gets or sets service id.</summary>
    [Key(0)]
    public string ServiceId { get; set; } = string.Empty;

    /// <summary>Gets or sets service display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets service description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets game-clock second when the service expires.</summary>
    [Key(3)]
    public long ExpiresAtSeconds { get; set; }

    /// <summary>Gets or sets remaining duration in seconds.</summary>
    [Key(4)]
    public long RemainingSeconds { get; set; }
}

/// <summary>Compact tracked-quest guidance summary embedded in game snapshots.</summary>
[MessagePackObject]
public sealed class GameTrackedQuestMessage
{
    /// <summary>Gets or sets quest id.</summary>
    [Key(0)]
    public string QuestId { get; set; } = string.Empty;

    /// <summary>Gets or sets quest title.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets current stage name.</summary>
    [Key(2)]
    public string StageName { get; set; } = string.Empty;

    /// <summary>Gets or sets current quest status.</summary>
    [Key(3)]
    public string Status { get; set; } = "Active";

    /// <summary>Gets or sets first incomplete required objective text with progress, when present.</summary>
    [Key(4)]
    public string ObjectiveText { get; set; } = string.Empty;

    /// <summary>Gets or sets resolved primary location, when available.</summary>
    [Key(5)]
    public QuestLocationMessage? Location { get; set; }
}

/// <summary>Snapshot projection of rest progress, Long Rest cooldown, and interruption metadata.</summary>
[MessagePackObject]
public sealed class GameRestStatusMessage
{
    /// <summary>Gets or sets active rest kind ('ShortRest' or 'LongRest') when a rest is in progress.</summary>
    [Key(0)]
    public string? ActiveRestKind { get; set; }

    /// <summary>Gets or sets clock time when the active rest began.</summary>
    [Key(1)]
    public long ActiveRestStartedSeconds { get; set; }

    /// <summary>Gets or sets number of interruptions recorded on an active Long Rest.</summary>
    [Key(2)]
    public int ActiveRestInterruptions { get; set; }

    /// <summary>Gets or sets whether an interrupted Long Rest already granted Short Rest benefits.</summary>
    [Key(3)]
    public bool ActiveRestShortRestBenefitsApplied { get; set; }

    /// <summary>Gets or sets clock time when the last Long Rest completed.</summary>
    [Key(4)]
    public long? LastLongRestCompletedSeconds { get; set; }

    /// <summary>Gets or sets clock time when the next Long Rest becomes available.</summary>
    [Key(5)]
    public long? NextLongRestAvailableSeconds { get; set; }

    /// <summary>Gets or sets the SRD wait time between Long Rests in seconds.</summary>
    [Key(6)]
    public long LongRestCooldownSeconds { get; set; } = 16 * 3600;
}

/// <summary>One elevation layer snapshot for <see cref="SceneProjectionMode.Full3D"/> clients.</summary>
[MessagePackObject]
public sealed class SceneLayerSnapshotMessage
{
    /// <summary>Gets or sets vertical elevation layer Z.</summary>
    [Key(0)]
    public int Z { get; set; }

    /// <summary>Gets or sets canonical floor elevation in feet.</summary>
    [Key(1)]
    public int ElevationFeet { get; set; }

    /// <summary>Gets or sets clear ceiling height in feet.</summary>
    [Key(2)]
    public int CeilingHeightFeet { get; set; } = 10;

    /// <summary>Gets or sets 2D terrain rows for this layer.</summary>
    [Key(3)]
    public string[] TerrainRows { get; set; } = Array.Empty<string>();
}

/// <summary>Vertical connector snapshot linking two elevation layers.</summary>
[MessagePackObject]
public sealed class SceneVerticalConnectorSnapshotMessage
{
    /// <summary>Gets or sets connector id.</summary>
    [Key(0)]
    public string ConnectorId { get; set; } = string.Empty;

    /// <summary>Gets or sets connector kind (Stairs, Ramp, Ladder, Ledge, Pit, Chute).</summary>
    [Key(1)]
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets source grid X.</summary>
    [Key(2)]
    public int FromX { get; set; }

    /// <summary>Gets or sets source grid Y.</summary>
    [Key(3)]
    public int FromY { get; set; }

    /// <summary>Gets or sets source layer Z.</summary>
    [Key(4)]
    public int FromZ { get; set; }

    /// <summary>Gets or sets destination grid X.</summary>
    [Key(5)]
    public int ToX { get; set; }

    /// <summary>Gets or sets destination grid Y.</summary>
    [Key(6)]
    public int ToY { get; set; }

    /// <summary>Gets or sets destination layer Z.</summary>
    [Key(7)]
    public int ToZ { get; set; }

    /// <summary>Gets or sets whether bidirectional.</summary>
    [Key(8)]
    public bool Bidirectional { get; set; } = true;

    /// <summary>Gets or sets optional Athletics climb DC.</summary>
    [Key(9)]
    public int? ClimbDC { get; set; }

    /// <summary>Gets or sets canonical ASCII/2D glyph for this connector on the active slice.</summary>
    [Key(10)]
    public string Glyph { get; set; } = string.Empty;
}

/// <summary>Drop-off depth hint for an open/void cell looking down onto a lower floor.</summary>
[MessagePackObject]
public sealed class SceneDepthHintSnapshotMessage
{
    /// <summary>Gets or sets grid X.</summary>
    [Key(0)]
    public int X { get; set; }

    /// <summary>Gets or sets grid Y.</summary>
    [Key(1)]
    public int Y { get; set; }

    /// <summary>Gets or sets lower layer Z.</summary>
    [Key(2)]
    public int BelowZ { get; set; }

    /// <summary>Gets or sets vertical drop in feet.</summary>
    [Key(3)]
    public int DropFeet { get; set; }

    /// <summary>Gets or sets terrain symbol of the lower surface.</summary>
    [Key(4)]
    public string BelowGlyph { get; set; } = string.Empty;
}

/// <summary>One visible light source on the active elevation slice.</summary>
[MessagePackObject]
public sealed class GameSceneLightMessage
{
    /// <summary>Gets or sets grid x coordinate.</summary>
    [Key(0)]
    public int X { get; set; }

    /// <summary>Gets or sets grid y coordinate.</summary>
    [Key(1)]
    public int Y { get; set; }

    /// <summary>Gets or sets vertical elevation layer Z.</summary>
    [Key(2)]
    public int Z { get; set; }

    /// <summary>Gets or sets light source content id.</summary>
    [Key(3)]
    public string LightSourceId { get; set; } = string.Empty;

    /// <summary>Gets or sets light source display name.</summary>
    [Key(4)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the light source is currently lit.</summary>
    [Key(5)]
    public bool IsLit { get; set; } = true;

    /// <summary>Gets or sets bright light radius in feet.</summary>
    [Key(6)]
    public int BrightRadiusFeet { get; set; }

    /// <summary>Gets or sets dim light radius in feet beyond the bright radius.</summary>
    [Key(7)]
    public int DimRadiusFeet { get; set; }
}

/// <summary>One unclaimed loot drop in the current scene.</summary>
[MessagePackObject]
public sealed class GameLootDropMessage
{
    /// <summary>Gets or sets loot drop id.</summary>
    [Key(0)]
    public Guid LootId { get; set; }

    /// <summary>Gets or sets display label for the loot drop.</summary>
    [Key(1)]
    public string Label { get; set; } = string.Empty;

    /// <summary>Gets or sets optional item content id.</summary>
    [Key(2)]
    public string? ItemId { get; set; }

    /// <summary>Gets or sets item quantity (0 when coins only).</summary>
    [Key(3)]
    public int Quantity { get; set; }

    /// <summary>Gets or sets coins in copper pieces.</summary>
    [Key(4)]
    public int CurrencyCopper { get; set; }

    /// <summary>Gets or sets grid x coordinate.</summary>
    [Key(5)]
    public int X { get; set; }

    /// <summary>Gets or sets grid y coordinate.</summary>
    [Key(6)]
    public int Y { get; set; }

    /// <summary>Gets or sets 3D vertical level Z (0 = ground, positive = up, negative = down).</summary>
    [Key(7)]
    public int Z { get; set; }
}

/// <summary>Request picking up an unclaimed loot drop in the current scene.</summary>
[MessagePackObject]
public sealed class PickupLootRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets loot drop id to pick up.</summary>
    [Key(2)]
    public Guid LootId { get; set; }
}

/// <summary>Request making a basic weapon/unarmed attack with the current combat actor.</summary>
[MessagePackObject]
public sealed class CombatAttackRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets target combatant id.</summary>
    [Key(2)]
    public Guid TargetId { get; set; }

    /// <summary>Gets or sets optional triggered option ids used on a hit (for example eldritch-smite or lifedrinker).</summary>
    [Key(3)]
    public string[]? OnHitOptions { get; set; }

    /// <summary>Gets or sets optional damage type choice for an on-hit option or pact weapon attack.</summary>
    [Key(4)]
    public string? OptionDamageType { get; set; }
}

/// <summary>Request moving the current combat actor one or more grid steps.</summary>
[MessagePackObject]
public sealed class CombatMoveRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets grid x delta.</summary>
    [Key(2)]
    public int Dx { get; set; }

    /// <summary>Gets or sets grid y delta.</summary>
    [Key(3)]
    public int Dy { get; set; }
}

/// <summary>Request ending the current combat actor's turn.</summary>
[MessagePackObject]
public sealed class CombatEndTurnRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Request a standard combat action other than basic attack/move.</summary>
[MessagePackObject]
public sealed class CombatSpecialActionRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets action: dash, dodge, disengage, help, shove, grapple, hide, search, study, or utilize.</summary>
    [Key(2)]
    public string Action { get; set; } = string.Empty;

    /// <summary>Gets or sets optional target combatant id (help/shove/grapple/study).</summary>
    [Key(3)]
    public Guid? TargetId { get; set; }

    /// <summary>Gets or sets optional skill id for search/study.</summary>
    [Key(4)]
    public string? SkillId { get; set; }

    /// <summary>Gets or sets optional scene object id for utilize (door:&lt;id&gt;, trap:&lt;id&gt;, loot:&lt;id&gt;).</summary>
    [Key(5)]
    public string? ObjectId { get; set; }

    /// <summary>Gets or sets optional utilize operation (open, close, pick, disarm, pickup).</summary>
    [Key(6)]
    public string? Operation { get; set; }
}

/// <summary>Request taking the Ready action with a structured trigger and fixed payload.</summary>
[MessagePackObject]
public sealed class CombatReadyRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets trigger kind int value (CombatTriggerKind).</summary>
    [Key(2)]
    public int TriggerKind { get; set; }

    /// <summary>Gets or sets trigger subject filter int value (CombatTriggerSubject).</summary>
    [Key(3)]
    public int TriggerSubject { get; set; }

    /// <summary>Gets or sets specific trigger subject id when TriggerSubject is Specific.</summary>
    [Key(4)]
    public Guid? TriggerSubjectId { get; set; }

    /// <summary>Gets or sets range in feet for entered/left-range triggers.</summary>
    [Key(5)]
    public int? TriggerRangeFeet { get; set; }

    /// <summary>Gets or sets optional condition id for condition-applied triggers.</summary>
    [Key(6)]
    public string? TriggerConditionId { get; set; }

    /// <summary>Gets or sets attack outcome filter int value (CombatAttackOutcome).</summary>
    [Key(7)]
    public int TriggerAttackOutcome { get; set; }

    /// <summary>Gets or sets readied payload action kind int value (CombatActionKind).</summary>
    [Key(8)]
    public int PayloadKind { get; set; }

    /// <summary>Gets or sets optional payload target combatant id.</summary>
    [Key(9)]
    public Guid? TargetId { get; set; }

    /// <summary>Gets or sets optional payload multiple target ids.</summary>
    [Key(10)]
    public Guid[]? TargetIds { get; set; }

    /// <summary>Gets or sets optional payload spell area origin/direction x.</summary>
    [Key(11)]
    public int? OriginX { get; set; }

    /// <summary>Gets or sets optional payload spell area origin/direction y.</summary>
    [Key(12)]
    public int? OriginY { get; set; }

    /// <summary>Gets or sets optional payload spell area origin/direction z.</summary>
    [Key(13)]
    public int? OriginZ { get; set; }

    /// <summary>Gets or sets optional payload movement destination x.</summary>
    [Key(14)]
    public int? DestinationX { get; set; }

    /// <summary>Gets or sets optional payload movement destination y.</summary>
    [Key(15)]
    public int? DestinationY { get; set; }

    /// <summary>Gets or sets optional payload movement destination z.</summary>
    [Key(16)]
    public int? DestinationZ { get; set; }

    /// <summary>Gets or sets optional payload spell id.</summary>
    [Key(17)]
    public string? SpellId { get; set; }

    /// <summary>Gets or sets optional payload spell slot level.</summary>
    [Key(18)]
    public int? SlotLevel { get; set; }

    /// <summary>Gets or sets optional payload skill id.</summary>
    [Key(19)]
    public string? SkillId { get; set; }

    /// <summary>Gets or sets optional payload object id.</summary>
    [Key(20)]
    public string? ObjectId { get; set; }
}

/// <summary>Request accepting or passing the current pending reaction window.</summary>
[MessagePackObject]
public sealed class CombatReactionRequest
{
    /// <summary>Gets or sets responding player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets pending reaction window id.</summary>
    [Key(2)]
    public Guid PendingReactionId { get; set; }

    /// <summary>Gets or sets whether the reactor accepts the reaction.</summary>
    [Key(3)]
    public bool Accept { get; set; }
}

/// <summary>Request a character bonus-action ability during combat.</summary>
[MessagePackObject]
public sealed class CombatBonusActionRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets bonus action id (second-wind, cunning-dash, cunning-disengage, offhand-attack, ...).</summary>
    [Key(2)]
    public string Action { get; set; } = string.Empty;

    /// <summary>Gets or sets optional target combatant id for target-requiring bonus actions (offhand-attack).</summary>
    [Key(3)]
    public Guid? TargetId { get; set; }
}

/// <summary>Combatant snapshot for the TUI combat view.</summary>
[MessagePackObject]
public sealed class GameCombatantSnapshotMessage
{
    /// <summary>Gets or sets combatant id.</summary>
    [Key(0)]
    public Guid Id { get; set; }

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets team name.</summary>
    [Key(2)]
    public string Team { get; set; } = string.Empty;

    /// <summary>Gets or sets whether this is a player character.</summary>
    [Key(3)]
    public bool IsPlayerCharacter { get; set; }

    /// <summary>Gets or sets monster id when applicable.</summary>
    [Key(4)]
    public string? MonsterId { get; set; }

    /// <summary>Gets or sets current hit points.</summary>
    [Key(5)]
    public int Hp { get; set; }

    /// <summary>Gets or sets maximum hit points.</summary>
    [Key(6)]
    public int MaxHp { get; set; }

    /// <summary>Gets or sets armor class.</summary>
    [Key(7)]
    public int ArmorClass { get; set; }

    /// <summary>Gets or sets initiative total.</summary>
    [Key(8)]
    public int Initiative { get; set; }

    /// <summary>Gets or sets grid x coordinate.</summary>
    [Key(9)]
    public int X { get; set; }

    /// <summary>Gets or sets grid y coordinate.</summary>
    [Key(10)]
    public int Y { get; set; }

    /// <summary>Gets or sets vertical elevation layer Z.</summary>
    [Key(11)]
    public int Z { get; set; }

    /// <summary>Gets or sets whether it is this combatant's turn.</summary>
    [Key(12)]
    public bool IsCurrentTurn { get; set; }

    /// <summary>Gets or sets remaining actions.</summary>
    [Key(13)]
    public int Actions { get; set; }

    /// <summary>Gets or sets remaining bonus actions.</summary>
    [Key(14)]
    public int BonusActions { get; set; }

    /// <summary>Gets or sets remaining reactions.</summary>
    [Key(15)]
    public int Reactions { get; set; }

    /// <summary>Gets or sets remaining movement in feet.</summary>
    [Key(16)]
    public int MovementFeet { get; set; }

    /// <summary>Gets or sets whether the combatant is dead.</summary>
    [Key(17)]
    public bool IsDead { get; set; }

    /// <summary>Gets or sets whether the combatant is dodging.</summary>
    [Key(18)]
    public bool IsDodging { get; set; }

    /// <summary>Gets or sets active condition/effect entries.</summary>
    [Key(19)]
    public GameActiveEffectMessage[] ActiveEffects { get; set; } = Array.Empty<GameActiveEffectMessage>();

    /// <summary>Gets or sets exhaustion level (0-6).</summary>
    [Key(20)]
    public int Exhaustion { get; set; }

    /// <summary>Gets or sets concentration spell content id when concentrating.</summary>
    [Key(21)]
    public string? ConcentrationSpellId { get; set; }

    /// <summary>Gets or sets concentration spell display name when concentrating.</summary>
    [Key(22)]
    public string? ConcentrationSpellName { get; set; }

    /// <summary>Gets or sets temporary hit points.</summary>
    [Key(23)]
    public int TemporaryHp { get; set; }

    /// <summary>Gets or sets whether the combatant is Stable at 0 HP.</summary>
    [Key(24)]
    public bool IsStable { get; set; }

    /// <summary>Gets or sets whether the combatant is Disengaged.</summary>
    [Key(25)]
    public bool IsDisengaged { get; set; }

    /// <summary>Gets or sets whether the combatant has Help advantage on their next attack.</summary>
    [Key(26)]
    public bool HasHelpAdvantage { get; set; }

    /// <summary>Gets or sets death save successes.</summary>
    [Key(27)]
    public int DeathSaveSuccesses { get; set; }

    /// <summary>Gets or sets death save failures.</summary>
    [Key(28)]
    public int DeathSaveFailures { get; set; }

    /// <summary>Gets or sets the best available weapon/monster attack range in feet.</summary>
    [Key(29)]
    public int AttackRangeFeet { get; set; } = 5;

    /// <summary>Gets or sets the combatant's readied action summary, if any.</summary>
    [Key(30)]
    public GameReadiedActionMessage? ReadiedAction { get; set; }

    /// <summary>Gets or sets whether this combatant is Hidden.</summary>
    [Key(31)]
    public bool IsHidden { get; set; }

    /// <summary>Gets or sets the Hidden Stealth check total when visible to its owning player.</summary>
    [Key(32)]
    public int? HiddenCheckTotal { get; set; }
}

/// <summary>Presentation summary of a combatant's readied action.</summary>
[MessagePackObject]
public sealed class GameReadiedActionMessage
{
    /// <summary>Gets or sets trigger kind int value.</summary>
    [Key(0)]
    public int TriggerKind { get; set; }

    /// <summary>Gets or sets player-facing trigger summary.</summary>
    [Key(1)]
    public string TriggerSummary { get; set; } = string.Empty;

    /// <summary>Gets or sets payload action kind int value.</summary>
    [Key(2)]
    public int PayloadKind { get; set; }

    /// <summary>Gets or sets player-facing payload summary.</summary>
    [Key(3)]
    public string PayloadSummary { get; set; } = string.Empty;

    /// <summary>Gets or sets optional spell id for readied spells.</summary>
    [Key(4)]
    public string? SpellId { get; set; }
}

/// <summary>Presentation summary of the active pending reaction window.</summary>
[MessagePackObject]
public sealed class GamePendingReactionMessage
{
    /// <summary>Gets or sets pending reaction window id.</summary>
    [Key(0)]
    public Guid PendingReactionId { get; set; }

    /// <summary>Gets or sets pending reaction kind int value.</summary>
    [Key(1)]
    public int Kind { get; set; }

    /// <summary>Gets or sets player-facing trigger summary.</summary>
    [Key(2)]
    public string Summary { get; set; } = string.Empty;

    /// <summary>Gets or sets trigger subject combatant id.</summary>
    [Key(3)]
    public Guid TriggerSubjectId { get; set; }

    /// <summary>Gets or sets trigger subject display name.</summary>
    [Key(4)]
    public string TriggerSubjectName { get; set; } = string.Empty;

    /// <summary>Gets or sets current reactor combatant id.</summary>
    [Key(5)]
    public Guid ReactorId { get; set; }

    /// <summary>Gets or sets current reactor display name.</summary>
    [Key(6)]
    public string ReactorName { get; set; } = string.Empty;

    /// <summary>Gets or sets readied payload summary when Kind is ReadiedAction.</summary>
    [Key(7)]
    public string? ReadiedPayloadSummary { get; set; }
}

/// <summary>Combat state snapshot for the TUI combat view.</summary>
[MessagePackObject]
public sealed class GameCombatSnapshotMessage
{
    /// <summary>Gets or sets combat id.</summary>
    [Key(0)]
    public Guid CombatId { get; set; }

    /// <summary>Gets or sets round number.</summary>
    [Key(1)]
    public int Round { get; set; }

    /// <summary>Gets or sets combat phase int value.</summary>
    [Key(2)]
    public int Phase { get; set; }

    /// <summary>Gets or sets current actor id.</summary>
    [Key(3)]
    public Guid? CurrentActorId { get; set; }

    /// <summary>Gets or sets combatants ordered by initiative.</summary>
    [Key(4)]
    public GameCombatantSnapshotMessage[] Combatants { get; set; } = Array.Empty<GameCombatantSnapshotMessage>();

    /// <summary>Gets or sets bonus actions available to the current player actor.</summary>
    [Key(5)]
    public string[] AvailableBonusActions { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets the active pending reaction window, if any.</summary>
    [Key(6)]
    public GamePendingReactionMessage? PendingReaction { get; set; }
}

/// <summary>Request detailed sheet and inventory for a character.</summary>
[MessagePackObject]
public sealed class GetCharacterDetailRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id; defaults to the controlled character.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }
}

/// <summary>Feature summary for character sheet.</summary>
[MessagePackObject]
public sealed class GameFeatureSummaryMessage
{
    /// <summary>Gets or sets feature id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets feature name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets feature description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets remaining uses when tracked.</summary>
    [Key(3)]
    public int? RemainingUses { get; set; }

    /// <summary>Gets or sets maximum uses when tracked.</summary>
    [Key(4)]
    public int? MaxUses { get; set; }
}

/// <summary>Inventory entry summary.</summary>
[MessagePackObject]
public sealed class GameInventoryEntryMessage
{
    /// <summary>Gets or sets entry id.</summary>
    [Key(0)]
    public string EntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets item content id.</summary>
    [Key(1)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets item name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity.</summary>
    [Key(3)]
    public int Quantity { get; set; }

    /// <summary>Gets or sets total weight.</summary>
    [Key(4)]
    public double Weight { get; set; }

    /// <summary>Gets or sets description.</summary>
    [Key(5)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets equipped slot int value when equipped.</summary>
    [Key(6)]
    public int? EquippedSlot { get; set; }

    /// <summary>Gets or sets whether the item is attuned.</summary>
    [Key(7)]
    public bool Attuned { get; set; }

    /// <summary>Gets or sets remaining charges.</summary>
    [Key(8)]
    public int Charges { get; set; }

    /// <summary>Gets or sets whether this item is a container.</summary>
    [Key(9)]
    public bool IsContainer { get; set; }

    /// <summary>Gets or sets nested container contents.</summary>
    [Key(10)]
    public GameInventoryEntryMessage[] Contents { get; set; } = Array.Empty<GameInventoryEntryMessage>();

    /// <summary>Gets or sets allowed equipment slot int values.</summary>
    [Key(11)]
    public int[] AllowedSlots { get; set; } = Array.Empty<int>();

    /// <summary>Gets or sets whether this item can be actively used via Use Item ([U]).</summary>
    [Key(12)]
    public bool IsUsable { get; set; }

    /// <summary>Gets or sets whether using this item targets an enemy combatant.</summary>
    [Key(13)]
    public bool TargetsEnemy { get; set; }

    /// <summary>Gets or sets whether this item requires attunement.</summary>
    [Key(14)]
    public bool RequiresAttunement { get; set; }

    /// <summary>Gets or sets the formatted attunement prerequisite when required.</summary>
    [Key(15)]
    public string? AttunementPrerequisite { get; set; }

    /// <summary>Gets or sets whether this item is cursed.</summary>
    [Key(16)]
    public bool IsCursed { get; set; }

    /// <summary>Gets or sets server-derived canonical item detail for inspection and comparison.</summary>
    [Key(17)]
    public GameItemDetailMessage? Detail { get; set; }

    /// <summary>Gets or sets whether the viewing character meets this item's attunement prerequisites.</summary>
    [Key(18)]
    public bool AttunementPrerequisitesMet { get; set; } = true;
}

/// <summary>Server-derived canonical item detail for inspection, sorting, and comparison.</summary>
[MessagePackObject]
public sealed class GameItemDetailMessage
{
    /// <summary>Gets or sets item type name (e.g. Weapon, Armor, Potion).</summary>
    [Key(0)]
    public string Type { get; set; } = string.Empty;

    /// <summary>Gets or sets item category label (weapon category, armor type, etc.).</summary>
    [Key(1)]
    public string Category { get; set; } = string.Empty;

    /// <summary>Gets or sets rarity name.</summary>
    [Key(2)]
    public string Rarity { get; set; } = string.Empty;

    /// <summary>Gets or sets value in copper pieces.</summary>
    [Key(3)]
    public int ValueCopper { get; set; }

    /// <summary>Gets or sets unit weight in pounds.</summary>
    [Key(4)]
    public int Weight { get; set; }

    /// <summary>Gets or sets effective item size name.</summary>
    [Key(5)]
    public string Size { get; set; } = string.Empty;

    /// <summary>Gets or sets allowed equipment slot int values.</summary>
    [Key(6)]
    public int[] AllowedSlots { get; set; } = Array.Empty<int>();

    /// <summary>Gets or sets weapon damage dice expression.</summary>
    [Key(7)]
    public string? Damage { get; set; }

    /// <summary>Gets or sets weapon damage type name.</summary>
    [Key(8)]
    public string? DamageType { get; set; }

    /// <summary>Gets or sets versatile weapon damage dice expression.</summary>
    [Key(9)]
    public string? VersatileDamage { get; set; }

    /// <summary>Gets or sets weapon property names.</summary>
    [Key(10)]
    public string[] WeaponProperties { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets weapon mastery property name.</summary>
    [Key(11)]
    public string? MasteryProperty { get; set; }

    /// <summary>Gets or sets normal weapon range in feet.</summary>
    [Key(12)]
    public int? RangeNormalFeet { get; set; }

    /// <summary>Gets or sets long weapon range in feet.</summary>
    [Key(13)]
    public int? RangeLongFeet { get; set; }

    /// <summary>Gets or sets ammunition type keyword.</summary>
    [Key(14)]
    public string? AmmunitionType { get; set; }

    /// <summary>Gets or sets armor type name.</summary>
    [Key(15)]
    public string? ArmorType { get; set; }

    /// <summary>Gets or sets base armor class.</summary>
    [Key(16)]
    public int? BaseArmorClass { get; set; }

    /// <summary>Gets or sets flat armor class bonus (for shields and similar items).</summary>
    [Key(17)]
    public int? ArmorClassBonus { get; set; }

    /// <summary>Gets or sets strength requirement.</summary>
    [Key(18)]
    public int? StrengthRequirement { get; set; }

    /// <summary>Gets or sets whether the item imposes stealth disadvantage.</summary>
    [Key(19)]
    public bool StealthDisadvantage { get; set; }

    /// <summary>Gets or sets active item effect tags.</summary>
    [Key(20)]
    public string[] Effects { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets whether the item requires attunement.</summary>
    [Key(21)]
    public bool RequiresAttunement { get; set; }

    /// <summary>Gets or sets formatted attunement prerequisite.</summary>
    [Key(22)]
    public string? AttunementPrerequisite { get; set; }

    /// <summary>Gets or sets maximum charges.</summary>
    [Key(23)]
    public int? MaxCharges { get; set; }

    /// <summary>Gets or sets charge recharge description.</summary>
    [Key(24)]
    public string? Recharge { get; set; }

    /// <summary>Gets or sets tool category name.</summary>
    [Key(25)]
    public string? ToolCategory { get; set; }

    /// <summary>Gets or sets whether the item is a container.</summary>
    [Key(26)]
    public bool IsContainer { get; set; }

    /// <summary>Gets or sets container weight capacity in pounds.</summary>
    [Key(27)]
    public double? ContainerCapacityWeightLb { get; set; }

    /// <summary>Gets or sets current container contents weight in pounds.</summary>
    [Key(28)]
    public double ContainerUsedWeightLb { get; set; }

    /// <summary>Gets or sets container count capacity.</summary>
    [Key(29)]
    public int? ContainerCapacityCount { get; set; }

    /// <summary>Gets or sets current container contents count.</summary>
    [Key(30)]
    public int ContainerUsedCount { get; set; }

    /// <summary>Gets or sets allowed item type for containers.</summary>
    [Key(31)]
    public string? ContainerAllowedItemType { get; set; }

    /// <summary>Gets or sets maximum item size name for containers.</summary>
    [Key(32)]
    public string? ContainerMaxItemSize { get; set; }

    /// <summary>Gets or sets whether the container is extradimensional.</summary>
    [Key(33)]
    public bool ContainerExtradimensional { get; set; }

    /// <summary>Gets or sets whether container contents are weightless.</summary>
    [Key(34)]
    public bool ContainerWeightlessContents { get; set; }

    /// <summary>Gets or sets magic spell id associated with the item.</summary>
    [Key(35)]
    public string? SpellId { get; set; }

    /// <summary>Gets or sets charges per spell cast.</summary>
    [Key(36)]
    public int? ChargesPerCast { get; set; }

    /// <summary>Gets or sets spell cast level.</summary>
    [Key(37)]
    public int? SpellCastLevel { get; set; }

    /// <summary>Gets or sets whether the item is marked unsupported by content metadata.</summary>
    [Key(38)]
    public bool Unsupported { get; set; }

    /// <summary>Gets or sets unsupported reason when provided.</summary>
    [Key(39)]
    public string? UnsupportedReason { get; set; }

    /// <summary>Gets or sets item description text.</summary>
    [Key(40)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets the ability used for tool checks.</summary>
    [Key(41)]
    public string? ToolAbility { get; set; }

    /// <summary>Gets or sets the SRD tool-use description.</summary>
    [Key(42)]
    public string? ToolUse { get; set; }

    /// <summary>Gets or sets the tool proficiency id granted or required by the tool.</summary>
    [Key(43)]
    public string? ToolProficiencyId { get; set; }
}

/// <summary>Equipped item summary.</summary>
[MessagePackObject]
public sealed class GameEquippedItemMessage
{
    /// <summary>Gets or sets equipment slot int value.</summary>
    [Key(0)]
    public int Slot { get; set; }

    /// <summary>Gets or sets entry id.</summary>
    [Key(1)]
    public string EntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets item content id.</summary>
    [Key(2)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets item name.</summary>
    [Key(3)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets server-derived canonical item detail for comparison.</summary>
    [Key(4)]
    public GameItemDetailMessage? Detail { get; set; }
}

/// <summary>Detailed character sheet, equipment, currency, and inventory.</summary>
[MessagePackObject]
public sealed class GameCharacterDetailResponse
{
    /// <summary>Gets or sets character id.</summary>
    [Key(0)]
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets class id.</summary>
    [Key(2)]
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Gets or sets class name.</summary>
    [Key(3)]
    public string ClassName { get; set; } = string.Empty;

    /// <summary>Gets or sets species id.</summary>
    [Key(4)]
    public string SpeciesId { get; set; } = string.Empty;

    /// <summary>Gets or sets species name.</summary>
    [Key(5)]
    public string SpeciesName { get; set; } = string.Empty;

    /// <summary>Gets or sets optional lineage id.</summary>
    [Key(6)]
    public string? LineageId { get; set; }

    /// <summary>Gets or sets background id.</summary>
    [Key(7)]
    public string BackgroundId { get; set; } = string.Empty;

    /// <summary>Gets or sets background name.</summary>
    [Key(8)]
    public string BackgroundName { get; set; } = string.Empty;

    /// <summary>Gets or sets level.</summary>
    [Key(9)]
    public int Level { get; set; }

    /// <summary>Gets or sets current hit points.</summary>
    [Key(10)]
    public int CurrentHp { get; set; }

    /// <summary>Gets or sets maximum hit points.</summary>
    [Key(11)]
    public int MaxHp { get; set; }

    /// <summary>Gets or sets temporary hit points.</summary>
    [Key(12)]
    public int TemporaryHp { get; set; }

    /// <summary>Gets or sets armor class.</summary>
    [Key(13)]
    public int ArmorClass { get; set; }

    /// <summary>Gets or sets initiative modifier.</summary>
    [Key(14)]
    public int Initiative { get; set; }

    /// <summary>Gets or sets speed in feet.</summary>
    [Key(15)]
    public int Speed { get; set; }

    /// <summary>Gets or sets proficiency bonus.</summary>
    [Key(16)]
    public int ProficiencyBonus { get; set; }

    /// <summary>Gets or sets hit die size.</summary>
    [Key(17)]
    public int HitDie { get; set; }

    /// <summary>Gets or sets ability scores by name.</summary>
    [Key(18)]
    public Dictionary<string, int> AbilityScores { get; set; } = new();

    /// <summary>Gets or sets proficient saving throws.</summary>
    [Key(19)]
    public string[] SavingThrows { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets proficient skills.</summary>
    [Key(20)]
    public string[] Skills { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets unlocked features.</summary>
    [Key(21)]
    public GameFeatureSummaryMessage[] Features { get; set; } = Array.Empty<GameFeatureSummaryMessage>();

    /// <summary>Gets or sets known cantrips.</summary>
    [Key(22)]
    public string[] Cantrips { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets prepared spells.</summary>
    [Key(23)]
    public string[] PreparedSpells { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets spellbook spells.</summary>
    [Key(24)]
    public string[] Spellbook { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets inventory entries.</summary>
    [Key(25)]
    public GameInventoryEntryMessage[] Inventory { get; set; } = Array.Empty<GameInventoryEntryMessage>();

    /// <summary>Gets or sets equipped items.</summary>
    [Key(26)]
    public GameEquippedItemMessage[] Equipped { get; set; } = Array.Empty<GameEquippedItemMessage>();

    /// <summary>Gets or sets currency totals by denomination.</summary>
    [Key(27)]
    public Dictionary<string, int> Currency { get; set; } = new();

    /// <summary>Gets or sets total carried weight.</summary>
    [Key(28)]
    public double TotalWeight { get; set; }

    /// <summary>Gets or sets carrying capacity in pounds.</summary>
    [Key(29)]
    public double CarryCapacity { get; set; }

    /// <summary>Gets or sets known language names.</summary>
    [Key(30)]
    public string[] Languages { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets mastered weapon labels (with mastery property).</summary>
    [Key(31)]
    public string[] WeaponMasteries { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets skill ids with Expertise.</summary>
    [Key(32)]
    public string[] ExpertiseSkills { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets character alignment display name.</summary>
    [Key(33)]
    public string? Alignment { get; set; }

    /// <summary>Gets or sets Passive Perception score.</summary>
    [Key(34)]
    public int PassivePerception { get; set; } = 10;

    /// <summary>Gets or sets spell save DC when character is a caster.</summary>
    [Key(35)]
    public int? SpellSaveDC { get; set; }

    /// <summary>Gets or sets spell attack bonus when character is a caster.</summary>
    [Key(36)]
    public int? SpellAttackBonus { get; set; }

    /// <summary>Gets or sets tool proficiency names.</summary>
    [Key(37)]
    public string[] ToolProficiencies { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets weapon proficiency entries.</summary>
    [Key(38)]
    public string[] WeaponProficiencies { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets armor training entries.</summary>
    [Key(39)]
    public string[] ArmorTraining { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets feat names (Origin feat, Fighting Style, ASI feats).</summary>
    [Key(40)]
    public string[] Feats { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets species and lineage trait names.</summary>
    [Key(41)]
    public string[] Traits { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets formatted weapon attack and damage lines.</summary>
    [Key(42)]
    public string[] WeaponAttacks { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets generic data-driven key/value rows for content/mod attributes.</summary>
    [Key(43)]
    public Dictionary<string, string> ExtraSheetRows { get; set; } = new();

    /// <summary>Gets or sets remaining spell slots keyed by spell level.</summary>
    [Key(44)]
    public Dictionary<int, int> SpellSlots { get; set; } = new();

    /// <summary>Gets or sets castable spells (cantrips and prepared spells) with metadata.</summary>
    [Key(45)]
    public GameSpellOptionMessage[] CastableSpells { get; set; } = Array.Empty<GameSpellOptionMessage>();

    /// <summary>Gets or sets all known/spellbook spells with readied/prepared status and full descriptions.</summary>
    [Key(46)]
    public GameSpellOptionMessage[] KnownSpells { get; set; } = Array.Empty<GameSpellOptionMessage>();

    /// <summary>Gets or sets maximum spell slots by spell level.</summary>
    [Key(47)]
    public Dictionary<int, int> MaxSpellSlots { get; set; } = new();

    /// <summary>Gets or sets current experience points.</summary>
    [Key(48)]
    public int ExperiencePoints { get; set; }

    /// <summary>Gets or sets XP required for the next level.</summary>
    [Key(49)]
    public int NextLevelXp { get; set; }

    /// <summary>Gets or sets number of pending level-ups available.</summary>
    [Key(50)]
    public int PendingLevelUps { get; set; }

    /// <summary>Gets or sets exhaustion level (0-6).</summary>
    [Key(51)]
    public int Exhaustion { get; set; }

    /// <summary>Gets or sets whether the character is dead.</summary>
    [Key(52)]
    public bool IsDead { get; set; }

    /// <summary>Gets or sets concentration spell content id when concentrating.</summary>
    [Key(53)]
    public string? ConcentrationSpellId { get; set; }

    /// <summary>Gets or sets concentration spell display name when concentrating.</summary>
    [Key(54)]
    public string? ConcentrationSpellName { get; set; }

    /// <summary>Gets or sets active condition/effect entries.</summary>
    [Key(55)]
    public GameActiveEffectMessage[] ActiveEffects { get; set; } = Array.Empty<GameActiveEffectMessage>();

    /// <summary>Gets or sets whether the character currently has an open post-Long-Rest prepared-spell window.</summary>
    [Key(56)]
    public bool CanPrepareSpells { get; set; }

    /// <summary>Gets or sets maximum prepared spells for the character's spellcasting class.</summary>
    [Key(57)]
    public int PreparedSpellLimit { get; set; }

    /// <summary>Gets or sets legal prepared-spell candidates with current prepared status.</summary>
    [Key(58)]
    public GameSpellOptionMessage[] PrepareSpellCandidates { get; set; } = Array.Empty<GameSpellOptionMessage>();

    /// <summary>Gets or sets number of currently attuned items.</summary>
    [Key(59)]
    public int AttunedCount { get; set; }

    /// <summary>Gets or sets maximum attuned items.</summary>
    [Key(60)]
    public int MaxAttuned { get; set; }

    /// <summary>Gets or sets formatted concentration duration text when concentrating.</summary>
    [Key(61)]
    public string? ConcentrationDurationText { get; set; }

    /// <summary>Gets or sets valid currently mastered weapon options for a Long Rest Weapon Mastery swap.</summary>
    [Key(62)]
    public GameWeaponMasteryOptionMessage[] WeaponMasteryReplaceOptions { get; set; } = Array.Empty<GameWeaponMasteryOptionMessage>();

    /// <summary>Gets or sets valid proficient weapons with a Mastery property available to learn.</summary>
    [Key(63)]
    public GameWeaponMasteryOptionMessage[] WeaponMasteryLearnOptions { get; set; } = Array.Empty<GameWeaponMasteryOptionMessage>();

    /// <summary>Gets or sets whether the session is currently in active combat.</summary>
    [Key(64)]
    public bool InCombat { get; set; }

    /// <summary>Gets or sets whether this character is Stable at 0 HP.</summary>
    [Key(65)]
    public bool IsStable { get; set; }

    /// <summary>Gets or sets death save successes.</summary>
    [Key(66)]
    public int DeathSaveSuccesses { get; set; }

    /// <summary>Gets or sets death save failures.</summary>
    [Key(67)]
    public int DeathSaveFailures { get; set; }

    /// <summary>Gets or sets structured active/triggered option actions with usage metadata.</summary>
    [Key(68)]
    public GameOptionActionMessage[] OptionActions { get; set; } = Array.Empty<GameOptionActionMessage>();

    /// <summary>Gets or sets rest-swap groups available on a Short Rest.</summary>
    [Key(69)]
    public GameRestSwapGroupMessage[] ShortRestSwapGroups { get; set; } = Array.Empty<GameRestSwapGroupMessage>();

    /// <summary>Gets or sets rest-swap groups available on a Long Rest.</summary>
    [Key(70)]
    public GameRestSwapGroupMessage[] LongRestSwapGroups { get; set; } = Array.Empty<GameRestSwapGroupMessage>();

    /// <summary>Gets or sets activatable class/subclass feature actions with usage metadata.</summary>
    [Key(71)]
    public GameClassFeatureMessage[] ClassFeatures { get; set; } = Array.Empty<GameClassFeatureMessage>();
}

/// <summary>Player-facing summary of an activatable class or subclass feature.</summary>
[MessagePackObject]
public sealed class GameClassFeatureMessage
{
    /// <summary>Gets or sets feature id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets feature description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets activation token (action, bonus-action, reaction, free, on-hit).</summary>
    [Key(3)]
    public string Activation { get; set; } = string.Empty;

    /// <summary>Gets or sets recharge token when applicable.</summary>
    [Key(4)]
    public string? Recharge { get; set; }

    /// <summary>Gets or sets tracked resource key when applicable.</summary>
    [Key(5)]
    public string? ResourceKey { get; set; }

    /// <summary>Gets or sets remaining uses when tracked.</summary>
    [Key(6)]
    public int? RemainingUses { get; set; }

    /// <summary>Gets or sets maximum uses when tracked.</summary>
    [Key(7)]
    public int? MaxUses { get; set; }

    /// <summary>Gets or sets selectable option/mode ids.</summary>
    [Key(8)]
    public string[] OptionIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets whether activation expects a target.</summary>
    [Key(9)]
    public bool RequiresTarget { get; set; }

    /// <summary>Gets or sets whether activation is only valid in combat.</summary>
    [Key(10)]
    public bool CombatOnly { get; set; }
}

/// <summary>Player-facing summary of an active/triggered chosen option.</summary>
[MessagePackObject]
public sealed class GameOptionActionMessage
{
    /// <summary>Gets or sets option id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets mechanic kind.</summary>
    [Key(3)]
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets activation token.</summary>
    [Key(4)]
    public string? Activation { get; set; }

    /// <summary>Gets or sets trigger token.</summary>
    [Key(5)]
    public string? Trigger { get; set; }

    /// <summary>Gets or sets resource id.</summary>
    [Key(6)]
    public string? Resource { get; set; }

    /// <summary>Gets or sets resource cost.</summary>
    [Key(7)]
    public int? Cost { get; set; }

    /// <summary>Gets or sets per-turn limit.</summary>
    [Key(8)]
    public int? PerTurn { get; set; }

    /// <summary>Gets or sets recharge token.</summary>
    [Key(9)]
    public string? Recharge { get; set; }

    /// <summary>Gets or sets remaining owned uses when tracked.</summary>
    [Key(10)]
    public int? RemainingUses { get; set; }

    /// <summary>Gets or sets maximum owned uses when tracked.</summary>
    [Key(11)]
    public int? MaxUses { get; set; }

    /// <summary>Gets or sets selected option/sub-choice values.</summary>
    [Key(12)]
    public string[] SelectedValues { get; set; } = Array.Empty<string>();
}

/// <summary>One selectable option in a rest-swap group.</summary>
[MessagePackObject]
public sealed class GameRestSwapOptionMessage
{
    /// <summary>Gets or sets option id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets option display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets option description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;
}

/// <summary>One rest-swappable choice group with current selection and options.</summary>
[MessagePackObject]
public sealed class GameRestSwapGroupMessage
{
    /// <summary>Gets or sets canonical group/sub-choice key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets title.</summary>
    [Key(1)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets prompt.</summary>
    [Key(2)]
    public string Prompt { get; set; } = string.Empty;

    /// <summary>Gets or sets minimum picks.</summary>
    [Key(3)]
    public int MinPicks { get; set; }

    /// <summary>Gets or sets maximum picks.</summary>
    [Key(4)]
    public int MaxPicks { get; set; }

    /// <summary>Gets or sets current selection ids.</summary>
    [Key(5)]
    public string[] CurrentOptionIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets available options.</summary>
    [Key(6)]
    public GameRestSwapOptionMessage[] Options { get; set; } = Array.Empty<GameRestSwapOptionMessage>();
}

/// <summary>Option summary for a Weapon Mastery swap picker.</summary>
[MessagePackObject]
public sealed class GameWeaponMasteryOptionMessage
{
    /// <summary>Gets or sets weapon content id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets weapon display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets mastery property display label.</summary>
    [Key(2)]
    public string MasteryProperty { get; set; } = string.Empty;
}

/// <summary>Summary of one spell for UI spell pickers and spellbooks.</summary>
[MessagePackObject]
public sealed class GameSpellOptionMessage
{
    /// <summary>Gets or sets spell content id.</summary>
    [Key(0)]
    public string SpellId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets spell level (0 = cantrip).</summary>
    [Key(2)]
    public int Level { get; set; }

    /// <summary>Gets or sets casting time summary.</summary>
    [Key(3)]
    public string CastingTime { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the spell targets self or heals an ally.</summary>
    [Key(4)]
    public bool TargetsSelfOrAlly { get; set; }

    /// <summary>Gets or sets spell school display name.</summary>
    [Key(5)]
    public string School { get; set; } = string.Empty;

    /// <summary>Gets or sets spell range summary.</summary>
    [Key(6)]
    public string Range { get; set; } = string.Empty;

    /// <summary>Gets or sets spell duration summary.</summary>
    [Key(7)]
    public string Duration { get; set; } = string.Empty;

    /// <summary>Gets or sets spell components summary (e.g. V, S, M).</summary>
    [Key(8)]
    public string Components { get; set; } = string.Empty;

    /// <summary>Gets or sets full spell description.</summary>
    [Key(9)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets whether this spell is currently prepared/readied (always true for cantrips).</summary>
    [Key(10)]
    public bool IsPrepared { get; set; }

    /// <summary>Gets or sets whether this spell requires Concentration.</summary>
    [Key(11)]
    public bool Concentration { get; set; }

    /// <summary>Gets or sets whether this spell can be cast as a Ritual.</summary>
    [Key(12)]
    public bool Ritual { get; set; }

    /// <summary>Gets or sets whether the spell is marked unsupported by content metadata.</summary>
    [Key(13)]
    public bool Unsupported { get; set; }

    /// <summary>Gets or sets the reason the spell is unsupported.</summary>
    [Key(14)]
    public string? UnsupportedReason { get; set; }

    /// <summary>Gets or sets the spell range kind (Self, Touch, Feet, Miles, Sight, Unlimited, Special).</summary>
    [Key(15)]
    public string RangeKind { get; set; } = string.Empty;

    /// <summary>Gets or sets the maximum combat range in feet when numerically bounded (Self=0).</summary>
    [Key(16)]
    public int? RangeFeet { get; set; }

    /// <summary>Gets or sets the spell targeting kind (Self, SingleCreature, MultipleCreatures, Area, Touch, Object, Location).</summary>
    [Key(17)]
    public string TargetingKind { get; set; } = string.Empty;

    /// <summary>Gets or sets the area shape when the spell targets an area.</summary>
    [Key(18)]
    public string? AreaShape { get; set; }

    /// <summary>Gets or sets the area size in feet when the spell targets an area.</summary>
    [Key(19)]
    public int? AreaSizeFeet { get; set; }

    /// <summary>Gets or sets the maximum number of targets for multi-target spells, when capped.</summary>
    [Key(20)]
    public int? MaxTargets { get; set; }
}

/// <summary>Request casting a spell during combat.</summary>
[MessagePackObject]
public sealed class CombatCastSpellRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets spell content id.</summary>
    [Key(2)]
    public string SpellId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional target combatant id.</summary>
    [Key(3)]
    public Guid? TargetId { get; set; }

    /// <summary>Gets or sets optional spell slot level override.</summary>
    [Key(4)]
    public int? SlotLevel { get; set; }

    /// <summary>Gets or sets optional multiple target combatant ids for area/multi-target spells.</summary>
    [Key(5)]
    public Guid[]? TargetIds { get; set; }

    /// <summary>Gets or sets optional spell area origin or direction cell x.</summary>
    [Key(6)]
    public int? OriginX { get; set; }

    /// <summary>Gets or sets optional spell area origin or direction cell y.</summary>
    [Key(7)]
    public int? OriginY { get; set; }

    /// <summary>Gets or sets optional spell area origin or direction cell z.</summary>
    [Key(8)]
    public int? OriginZ { get; set; }

    /// <summary>Gets or sets optional chosen Metamagic option ids.</summary>
    [Key(9)]
    public string[]? MetamagicOptions { get; set; }

    /// <summary>Gets or sets optional Transmuted Spell replacement damage type.</summary>
    [Key(10)]
    public string? MetamagicDamageType { get; set; }

    /// <summary>Gets or sets optional Heightened Spell target combatant id.</summary>
    [Key(11)]
    public Guid? MetamagicTargetId { get; set; }

    /// <summary>Gets or sets optional familiar form id when casting Find Familiar.</summary>
    [Key(12)]
    public string? SummonFormId { get; set; }

    /// <summary>Gets or sets optional explicit spell cast source kind int value (SpellCastSourceKind).</summary>
    [Key(13)]
    public int? CastSourceKind { get; set; }

    /// <summary>Gets or sets optional explicit spell cast source id (free cast source key).</summary>
    [Key(14)]
    public string? CastSourceId { get; set; }

    /// <summary>Gets or sets whether to prefer a class-feature cast source (innate/at-will/free cast) without a slot.</summary>
    [Key(15)]
    public bool UseFeatureCast { get; set; }
}

/// <summary>Request activating or configuring a structured choice option in combat or exploration.</summary>
[MessagePackObject]
public sealed class UseCharacterOptionRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets option id (pact-of-the-blade, gaze-of-two-minds, gift-of-the-protectors, familiar-attack, investment-resistance).</summary>
    [Key(2)]
    public string OptionId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional target combatant/character id.</summary>
    [Key(3)]
    public Guid? TargetId { get; set; }

    /// <summary>Gets or sets optional target ids for multi-target option activations.</summary>
    [Key(4)]
    public Guid[]? TargetIds { get; set; }

    /// <summary>Gets or sets optional item id (Pact of the Blade weapon bond).</summary>
    [Key(5)]
    public string? ItemId { get; set; }

    /// <summary>Gets or sets optional damage type choice.</summary>
    [Key(6)]
    public string? DamageType { get; set; }
}

/// <summary>Request activating a class or subclass feature in combat or exploration.</summary>
[MessagePackObject]
public sealed class UseClassFeatureRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets feature id.</summary>
    [Key(2)]
    public string FeatureId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional single target character/combatant id.</summary>
    [Key(3)]
    public Guid? TargetId { get; set; }

    /// <summary>Gets or sets optional multiple target ids.</summary>
    [Key(4)]
    public Guid[]? TargetIds { get; set; }

    /// <summary>Gets or sets optional feature mode/option id.</summary>
    [Key(5)]
    public string? OptionId { get; set; }

    /// <summary>Gets or sets optional spell id (Divine Intervention, Favored Enemy, Memorize Spell).</summary>
    [Key(6)]
    public string? SpellId { get; set; }

    /// <summary>Gets or sets optional item id or entry id.</summary>
    [Key(7)]
    public string? ItemId { get; set; }

    /// <summary>Gets or sets optional damage type id.</summary>
    [Key(8)]
    public string? DamageType { get; set; }

    /// <summary>Gets or sets optional ability id.</summary>
    [Key(9)]
    public string? Ability { get; set; }

    /// <summary>Gets or sets optional numeric amount.</summary>
    [Key(10)]
    public int? Amount { get; set; }

    /// <summary>Gets or sets optional spell slot levels for feature recovery/conversion.</summary>
    [Key(11)]
    public int[]? SlotLevels { get; set; }

    /// <summary>Gets or sets optional skill id.</summary>
    [Key(12)]
    public string? SkillId { get; set; }

    /// <summary>Gets or sets optional scene object id (door/trap).</summary>
    [Key(13)]
    public string? ObjectId { get; set; }
}

/// <summary>Request nearby pickpocket targets and their stealable contents.</summary>
[MessagePackObject]
public sealed class GetPickpocketOptionsRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>One stealable item projected for pickpocket selection.</summary>
[MessagePackObject]
public sealed class PickpocketItemMessage
{
    /// <summary>Gets or sets item content id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets available quantity.</summary>
    [Key(2)]
    public int Quantity { get; set; }
}

/// <summary>Nearby pickpocket target projection.</summary>
[MessagePackObject]
public sealed class PickpocketTargetMessage
{
    /// <summary>Gets or sets stable target id.</summary>
    [Key(0)]
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets target kind ("npc" or "merchant").</summary>
    [Key(2)]
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets grid x coordinate.</summary>
    [Key(3)]
    public int X { get; set; }

    /// <summary>Gets or sets grid y coordinate.</summary>
    [Key(4)]
    public int Y { get; set; }

    /// <summary>Gets or sets vertical layer Z.</summary>
    [Key(5)]
    public int Z { get; set; }

    /// <summary>Gets or sets Sleight of Hand DC.</summary>
    [Key(6)]
    public int Dc { get; set; }

    /// <summary>Gets or sets stealable currency in copper pieces.</summary>
    [Key(7)]
    public int Copper { get; set; }

    /// <summary>Gets or sets stealable items.</summary>
    [Key(8)]
    public PickpocketItemMessage[] Items { get; set; } = Array.Empty<PickpocketItemMessage>();

    /// <summary>Gets or sets optional jurisdiction id.</summary>
    [Key(9)]
    public string? JurisdictionId { get; set; }
}

/// <summary>Response listing nearby pickpocket targets.</summary>
[MessagePackObject]
public sealed class PickpocketOptionsResponse
{
    /// <summary>Gets or sets nearby targets.</summary>
    [Key(0)]
    public PickpocketTargetMessage[] Targets { get; set; } = Array.Empty<PickpocketTargetMessage>();
}

/// <summary>Request attempting to pickpocket a nearby target.</summary>
[MessagePackObject]
public sealed class ExplorationPickpocketRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets target NPC or merchant id.</summary>
    [Key(2)]
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional item id to steal.</summary>
    [Key(3)]
    public string? ItemId { get; set; }

    /// <summary>Gets or sets item quantity to steal.</summary>
    [Key(4)]
    public int Quantity { get; set; } = 1;

    /// <summary>Gets or sets copper amount to steal.</summary>
    [Key(5)]
    public int CurrencyCopper { get; set; }
}

/// <summary>Result of a pickpocket attempt.</summary>
[MessagePackObject]
public sealed class PickpocketActionResponse
{
    /// <summary>Gets or sets whether the check succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets player-facing result message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the target noticed the attempt.</summary>
    [Key(2)]
    public bool Detected { get; set; }

    /// <summary>Gets or sets Sleight of Hand check total.</summary>
    [Key(3)]
    public int? CheckTotal { get; set; }

    /// <summary>Gets or sets check DC.</summary>
    [Key(4)]
    public int? Dc { get; set; }

    /// <summary>Gets or sets transferred item id, if any.</summary>
    [Key(5)]
    public string? TransferredItemId { get; set; }

    /// <summary>Gets or sets transferred item quantity.</summary>
    [Key(6)]
    public int TransferredQuantity { get; set; }

    /// <summary>Gets or sets transferred copper pieces.</summary>
    [Key(7)]
    public int TransferredCurrencyCopper { get; set; }

    /// <summary>Gets or sets target id.</summary>
    [Key(8)]
    public string TargetId { get; set; } = string.Empty;

    /// <summary>Gets or sets updated game snapshot.</summary>
    [Key(9)]
    public GameSnapshotResponse? Snapshot { get; set; }
}

/// <summary>Request using a consumable item (such as a Potion of Healing) in combat or exploration.</summary>
[MessagePackObject]
public sealed class UseItemRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets item content id.</summary>
    [Key(2)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional target character/combatant id (defaults to self).</summary>
    [Key(3)]
    public Guid? TargetId { get; set; }
}

/// <summary>Request waiting 1d4 hours out of combat for a Stable 0 HP character to regain 1 HP.</summary>
[MessagePackObject]
public sealed class ExplorationRecoverStableRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Per-character personal choices applied atomically with a rest.</summary>
[MessagePackObject]
public sealed class RestCharacterChoiceMessage
{
    /// <summary>Gets or sets character id.</summary>
    [Key(0)]
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets number of Hit Dice to spend during a Short Rest.</summary>
    [Key(1)]
    public int HitDiceToSpend { get; set; }

    /// <summary>Gets or sets optional prepared spell ids to apply with a Long Rest.</summary>
    [Key(2)]
    public string[]? PreparedSpellIds { get; set; }

    /// <summary>Gets or sets optional mastered weapon item id to replace on a Long Rest.</summary>
    [Key(3)]
    public string? SwapOutWeaponMasteryId { get; set; }

    /// <summary>Gets or sets optional new weapon item id to master on a Long Rest.</summary>
    [Key(4)]
    public string? SwapInWeaponMasteryId { get; set; }

    /// <summary>Gets or sets optional rest-swap choice updates keyed by canonical feature or sub-choice key.</summary>
    [Key(5)]
    public Dictionary<string, string[]>? ChoiceUpdates { get; set; }
}

/// <summary>Request taking a Short Rest (1 hour, optional party Hit Dice/spell preparation) or Long Rest (8 hours) out of combat.</summary>
[MessagePackObject]
public sealed class ExplorationRestRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets RestKind integer value (0 = ShortRest, 1 = LongRest).</summary>
    [Key(2)]
    public int RestKind { get; set; }

    /// <summary>Gets or sets per-character choices for characters controlled by the requesting player.</summary>
    [Key(3)]
    public RestCharacterChoiceMessage[]? CharacterChoices { get; set; }
}

/// <summary>Request equipping an inventory item.</summary>
[MessagePackObject]
public sealed class EquipInventoryItemRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets entry id.</summary>
    [Key(3)]
    public string EntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional equipment slot int value.</summary>
    [Key(4)]
    public int? Slot { get; set; }
}

/// <summary>Request unequipping an inventory item.</summary>
[MessagePackObject]
public sealed class UnequipInventoryItemRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets entry id.</summary>
    [Key(3)]
    public string EntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional equipment slot int value.</summary>
    [Key(4)]
    public int? Slot { get; set; }
}

/// <summary>Request moving an inventory item into a container.</summary>
[MessagePackObject]
public sealed class InsertIntoContainerRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets container entry id.</summary>
    [Key(3)]
    public string ContainerEntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets item entry id.</summary>
    [Key(4)]
    public string ItemEntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity to move.</summary>
    [Key(5)]
    public int Quantity { get; set; } = 1;
}

/// <summary>Request moving an item out of a container to the top-level inventory.</summary>
[MessagePackObject]
public sealed class ExtractFromContainerRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets container entry id.</summary>
    [Key(3)]
    public string ContainerEntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets contained entry id.</summary>
    [Key(4)]
    public string ContainedEntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity to extract.</summary>
    [Key(5)]
    public int Quantity { get; set; } = 1;
}

/// <summary>Result of equip/unequip plus refreshed character detail.</summary>
[MessagePackObject]
public sealed class GameInventoryActionResponse
{
    /// <summary>Gets or sets whether the action succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets result message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets refreshed character detail.</summary>
    [Key(2)]
    public GameCharacterDetailResponse Detail { get; set; } = new();
}

/// <summary>Result of an exploration/game action plus refreshed snapshot.</summary>
[MessagePackObject]
public sealed class GameActionResponse
{
    /// <summary>Gets or sets whether the action succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets human-readable result message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets refreshed snapshot.</summary>
    [Key(2)]
    public GameSnapshotResponse Snapshot { get; set; } = new();
}

/// <summary>Presentation-ready active condition or effect entry for snapshots and character detail.</summary>
[MessagePackObject]
public sealed class GameActiveEffectMessage
{
    /// <summary>Gets or sets effect identifier.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets optional condition content id.</summary>
    [Key(2)]
    public string? ConditionId { get; set; }

    /// <summary>Gets or sets condition/effect description.</summary>
    [Key(3)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets duration type int value (Domain.DurationType).</summary>
    [Key(4)]
    public int DurationType { get; set; }

    /// <summary>Gets or sets duration value.</summary>
    [Key(5)]
    public int DurationValue { get; set; }

    /// <summary>Gets or sets duration boundary int value (Domain.DurationBoundary).</summary>
    [Key(6)]
    public int DurationBoundary { get; set; }

    /// <summary>Gets or sets formatted duration text.</summary>
    [Key(7)]
    public string DurationText { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the effect requires concentration.</summary>
    [Key(8)]
    public bool RequiresConcentration { get; set; }

    /// <summary>Gets or sets public source display name when available.</summary>
    [Key(9)]
    public string? SourceName { get; set; }
}

/// <summary>Request replacing prepared spells using a post-Long-Rest preparation window.</summary>
[MessagePackObject]
public sealed class PrepareSpellsRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets new prepared spell ids.</summary>
    [Key(3)]
    public string[] PreparedSpellIds { get; set; } = Array.Empty<string>();
}

/// <summary>Request attuning to an inventory item through a focused Short Rest.</summary>
[MessagePackObject]
public sealed class AttuneInventoryItemRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets inventory entry id.</summary>
    [Key(3)]
    public string EntryId { get; set; } = string.Empty;
}

/// <summary>Request ending attunement to an inventory item through a focused Short Rest.</summary>
[MessagePackObject]
public sealed class EndAttunementInventoryItemRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets inventory entry id.</summary>
    [Key(3)]
    public string EntryId { get; set; } = string.Empty;
}

/// <summary>Request dropping an inventory item onto the current local scene.</summary>
[MessagePackObject]
public sealed class DropInventoryItemRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets optional character id.</summary>
    [Key(2)]
    public Guid? CharacterId { get; set; }

    /// <summary>Gets or sets inventory entry id.</summary>
    [Key(3)]
    public string EntryId { get; set; } = string.Empty;

    /// <summary>Gets or sets quantity to drop.</summary>
    [Key(4)]
    public int Quantity { get; set; } = 1;
}

/// <summary>Result of a post-creation management action plus refreshed detail and snapshot.</summary>
[MessagePackObject]
public sealed class GameCharacterManagementResponse
{
    /// <summary>Gets or sets whether the action succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets result message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets refreshed character detail.</summary>
    [Key(2)]
    public GameCharacterDetailResponse Detail { get; set; } = new();

    /// <summary>Gets or sets refreshed snapshot.</summary>
    [Key(3)]
    public GameSnapshotResponse Snapshot { get; set; } = new();
}

/// <summary>Per-voter state in a pending shared-time action vote.</summary>
[MessagePackObject]
public sealed class GamePendingSharedTimeVoterMessage
{
    /// <summary>Gets or sets voter player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets voter display name.</summary>
    [Key(1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Gets or sets vote status (0 = pending, 1 = approve, 2 = reject).</summary>
    [Key(2)]
    public int Status { get; set; }

    /// <summary>Gets or sets requested Hit Dice to spend for this voter's character during a Short Rest.</summary>
    [Key(3)]
    public int HitDiceToSpend { get; set; }

    /// <summary>Gets or sets a human-readable summary of this voter's planned personal rest choices.</summary>
    [Key(4)]
    public string? ChoiceSummary { get; set; }
}

/// <summary>Snapshot projection of a pending shared-time action (rest or focused-rest attunement) vote.</summary>
[MessagePackObject]
public sealed class GamePendingSharedTimeActionMessage
{
    /// <summary>Gets or sets pending action id.</summary>
    [Key(0)]
    public Guid ActionId { get; set; }

    /// <summary>Gets or sets action kind (short_rest, long_rest, attune, end_attunement).</summary>
    [Key(1)]
    public string Kind { get; set; } = string.Empty;

    /// <summary>Gets or sets human-readable proposal description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets initiating player id.</summary>
    [Key(3)]
    public Guid InitiatorPlayerId { get; set; }

    /// <summary>Gets or sets initiating character id.</summary>
    [Key(4)]
    public Guid InitiatorCharacterId { get; set; }

    /// <summary>Gets or sets initiating player/character display label.</summary>
    [Key(5)]
    public string InitiatorName { get; set; } = string.Empty;

    /// <summary>Gets or sets eligible voters and their current votes.</summary>
    [Key(6)]
    public GamePendingSharedTimeVoterMessage[] Voters { get; set; } = Array.Empty<GamePendingSharedTimeVoterMessage>();

    /// <summary>Gets or sets number of eligible voters.</summary>
    [Key(7)]
    public int EligibleCount { get; set; }

    /// <summary>Gets or sets number of approve votes cast so far.</summary>
    [Key(8)]
    public int YesVotes { get; set; }

    /// <summary>Gets or sets deadline UTC ticks.</summary>
    [Key(9)]
    public long ExpiresAtUtcTicks { get; set; }
}

/// <summary>Request voting on a pending shared-time action.</summary>
[MessagePackObject]
public sealed class VoteSharedTimeActionRequest
{
    /// <summary>Gets or sets voting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets pending action id.</summary>
    [Key(2)]
    public Guid ActionId { get; set; }

    /// <summary>Gets or sets whether the voter approves the action.</summary>
    [Key(3)]
    public bool Approve { get; set; }

    /// <summary>Gets or sets per-character personal rest choices supplied by this voter when approving a rest proposal.</summary>
    [Key(4)]
    public RestCharacterChoiceMessage[]? CharacterChoices { get; set; }
}

/// <summary>Request cancelling a pending shared-time action (initiator only).</summary>
[MessagePackObject]
public sealed class CancelSharedTimeActionRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets pending action id.</summary>
    [Key(2)]
    public Guid ActionId { get; set; }
}

/// <summary>Request leaving an in-progress game session.</summary>
[MessagePackObject]
public sealed class LeaveGameRequest
{
    /// <summary>Gets or sets leaving player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets whether ending the session should skip flushing pending autosaves and syncing vault characters.</summary>
    [Key(2)]
    public bool SkipSave { get; set; }
}

/// <summary>Response confirming a player left a game session.</summary>
[MessagePackObject]
public sealed class LeaveGameResponse
{
    /// <summary>Gets or sets game id.</summary>
    [Key(0)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets whether leave succeeded.</summary>
    [Key(1)]
    public bool Success { get; set; }

    /// <summary>Gets or sets result message.</summary>
    [Key(2)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets whether this leave ended the session (last participant).</summary>
    [Key(3)]
    public bool SessionEnded { get; set; }
}

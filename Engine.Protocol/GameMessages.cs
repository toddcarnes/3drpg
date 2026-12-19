// <copyright file="GameMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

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

    /// <summary>Gets or sets elevation in feet.</summary>
    [Key(9)]
    public int Elevation { get; set; }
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

    /// <summary>Gets or sets elevation in feet.</summary>
    [Key(10)]
    public int Elevation { get; set; }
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

    /// <summary>Gets or sets action: dash, dodge, disengage, shove, or grapple.</summary>
    [Key(2)]
    public string Action { get; set; } = string.Empty;

    /// <summary>Gets or sets optional target combatant id (shove/grapple).</summary>
    [Key(3)]
    public Guid? TargetId { get; set; }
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

    /// <summary>Gets or sets bonus action id (second-wind, cunning-dash, cunning-disengage, ...).</summary>
    [Key(2)]
    public string Action { get; set; } = string.Empty;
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

    /// <summary>Gets or sets elevation in feet.</summary>
    [Key(11)]
    public int Elevation { get; set; }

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

// <copyright file="ProtocolWireEnums.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

/// <summary>
/// Canonical wire-enum contracts for enum-like integer fields in Engine.Protocol DTOs.
/// Engine.Protocol does not reference Engine.Core or Engine.Server, so these contracts are frozen here
/// and verified against the source enums by protocol tests.
/// </summary>
internal static class ProtocolWireEnums
{
    public static IReadOnlyList<ProtocolEnumContract> Contracts { get; } = new[]
    {
        new ProtocolEnumContract("LobbyRole", new[]
        {
            new ProtocolEnumValue("Player", 0),
            new ProtocolEnumValue("Spectator", 1),
            new ProtocolEnumValue("LobbyOnly", 2),
        }),
        new ProtocolEnumContract("LobbyVisibility", new[]
        {
            new ProtocolEnumValue("Public", 0),
            new ProtocolEnumValue("FriendsOrInvite", 1),
            new ProtocolEnumValue("Private", 2),
        }),
        new ProtocolEnumContract("LobbyStatus", new[]
        {
            new ProtocolEnumValue("PreGame", 0),
            new ProtocolEnumValue("InGame", 1),
            new ProtocolEnumValue("Closed", 2),
        }),
        new ProtocolEnumContract("LobbyChatChannel", new[]
        {
            new ProtocolEnumValue("Lobby", 0),
            new ProtocolEnumValue("Observer", 1),
            new ProtocolEnumValue("Party", 2),
        }),
        new ProtocolEnumContract("CreationStep", new[]
        {
            new ProtocolEnumValue("Class", 0),
            new ProtocolEnumValue("Background", 1),
            new ProtocolEnumValue("Species", 2),
            new ProtocolEnumValue("AbilityScores", 3),
            new ProtocolEnumValue("Equipment", 4),
            new ProtocolEnumValue("FeaturesAndLanguages", 5),
            new ProtocolEnumValue("Spells", 6),
            new ProtocolEnumValue("Details", 7),
            new ProtocolEnumValue("Review", 8),
        }),
        new ProtocolEnumContract("CreationChoiceKind", new[]
        {
            new ProtocolEnumValue("SetName", 0),
            new ProtocolEnumValue("SelectClass", 1),
            new ProtocolEnumValue("SelectSkills", 2),
            new ProtocolEnumValue("SelectSpecies", 3),
            new ProtocolEnumValue("SelectBackground", 4),
            new ProtocolEnumValue("SetAbilityScores", 5),
            new ProtocolEnumValue("SetEquipment", 6),
            new ProtocolEnumValue("SetSpells", 7),
            new ProtocolEnumValue("NavigateBack", 8),
            new ProtocolEnumValue("NavigateToStep", 9),
            new ProtocolEnumValue("SelectFeatureChoice", 10),
            new ProtocolEnumValue("SetAlignment", 11),
        }),
        new ProtocolEnumContract("AbilityScoreMethod", new[]
        {
            new ProtocolEnumValue("StandardArray", 0),
            new ProtocolEnumValue("PointBuy", 1),
            new ProtocolEnumValue("Rolled4d6", 2),
        }),
        new ProtocolEnumContract("WorldSize", new[]
        {
            new ProtocolEnumValue("Small", 0),
            new ProtocolEnumValue("Medium", 1),
            new ProtocolEnumValue("Large", 2),
            new ProtocolEnumValue("ExtraLarge", 3),
            new ProtocolEnumValue("Giant", 4),
        }),
        new ProtocolEnumContract("EquipmentSlot", new[]
        {
            new ProtocolEnumValue("Armor", 0),
            new ProtocolEnumValue("MainHand", 1),
            new ProtocolEnumValue("OffHand", 2),
            new ProtocolEnumValue("Head", 3),
            new ProtocolEnumValue("Neck", 4),
            new ProtocolEnumValue("Cloak", 5),
            new ProtocolEnumValue("Wrists", 6),
            new ProtocolEnumValue("Hands", 7),
            new ProtocolEnumValue("Waist", 8),
            new ProtocolEnumValue("Legs", 9),
            new ProtocolEnumValue("Feet", 10),
            new ProtocolEnumValue("Ring1", 11),
            new ProtocolEnumValue("Ring2", 12),
            new ProtocolEnumValue("Container", 13),
        }),
        new ProtocolEnumContract("RestKind", new[]
        {
            new ProtocolEnumValue("ShortRest", 0),
            new ProtocolEnumValue("LongRest", 1),
        }),
        new ProtocolEnumContract("CombatPhase", new[]
        {
            new ProtocolEnumValue("Active", 0),
            new ProtocolEnumValue("AwaitingReaction", 1),
            new ProtocolEnumValue("Ended", 2),
        }),
        new ProtocolEnumContract("CombatActionKind", new[]
        {
            new ProtocolEnumValue("Attack", 0),
            new ProtocolEnumValue("Move", 1),
            new ProtocolEnumValue("Dash", 2),
            new ProtocolEnumValue("Disengage", 3),
            new ProtocolEnumValue("Dodge", 4),
            new ProtocolEnumValue("Help", 5),
            new ProtocolEnumValue("Grapple", 6),
            new ProtocolEnumValue("Shove", 7),
            new ProtocolEnumValue("CastSpell", 8),
            new ProtocolEnumValue("Ready", 9),
            new ProtocolEnumValue("Hide", 10),
            new ProtocolEnumValue("Search", 11),
            new ProtocolEnumValue("Study", 12),
            new ProtocolEnumValue("Utilize", 13),
            new ProtocolEnumValue("ReactionResponse", 14),
            new ProtocolEnumValue("UseOption", 15),
            new ProtocolEnumValue("EndTurn", 16),
            new ProtocolEnumValue("Flee", 17),
            new ProtocolEnumValue("OffhandAttack", 18),
            new ProtocolEnumValue("UseFeature", 19),
        }),
        new ProtocolEnumContract("CombatTriggerKind", new[]
        {
            new ProtocolEnumValue("TurnStarted", 0),
            new ProtocolEnumValue("TurnEnded", 1),
            new ProtocolEnumValue("EnteredRange", 2),
            new ProtocolEnumValue("LeftRange", 3),
            new ProtocolEnumValue("Attacked", 4),
            new ProtocolEnumValue("Damaged", 5),
            new ProtocolEnumValue("SpellCast", 6),
            new ProtocolEnumValue("ConditionApplied", 7),
            new ProtocolEnumValue("Dropped", 8),
        }),
        new ProtocolEnumContract("CombatTriggerSubject", new[]
        {
            new ProtocolEnumValue("Any", 0),
            new ProtocolEnumValue("Self", 1),
            new ProtocolEnumValue("Ally", 2),
            new ProtocolEnumValue("Hostile", 3),
            new ProtocolEnumValue("Specific", 4),
        }),
        new ProtocolEnumContract("CombatAttackOutcome", new[]
        {
            new ProtocolEnumValue("Any", 0),
            new ProtocolEnumValue("Hit", 1),
            new ProtocolEnumValue("Miss", 2),
            new ProtocolEnumValue("Critical", 3),
        }),
        new ProtocolEnumContract("PendingReactionKind", new[]
        {
            new ProtocolEnumValue("OpportunityAttack", 0),
            new ProtocolEnumValue("ReadiedAction", 1),
        }),
        new ProtocolEnumContract("SpellCastSourceKind", new[]
        {
            new ProtocolEnumValue("Cantrip", 0),
            new ProtocolEnumValue("SpellSlot", 1),
            new ProtocolEnumValue("Ritual", 2),
            new ProtocolEnumValue("FreeCast", 3),
            new ProtocolEnumValue("Innate", 4),
            new ProtocolEnumValue("AtWill", 5),
        }),
        new ProtocolEnumContract("DurationType", new[]
        {
            new ProtocolEnumValue("Instantaneous", 0),
            new ProtocolEnumValue("Rounds", 1),
            new ProtocolEnumValue("Minutes", 2),
            new ProtocolEnumValue("Hours", 3),
            new ProtocolEnumValue("Days", 4),
            new ProtocolEnumValue("UntilDispelled", 5),
            new ProtocolEnumValue("UntilTriggered", 6),
            new ProtocolEnumValue("Special", 7),
        }),
        new ProtocolEnumContract("DurationBoundary", new[]
        {
            new ProtocolEnumValue("None", 0),
            new ProtocolEnumValue("StartOfTurn", 1),
            new ProtocolEnumValue("EndOfTurn", 2),
            new ProtocolEnumValue("RoundTick", 3),
            new ProtocolEnumValue("ExplorationClock", 4),
        }),
    };
}

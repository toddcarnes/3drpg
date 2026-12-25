// <copyright file="DialogueQuestWorldContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

using Engine.Core.Domain;

/// <summary>Visibility scope for a world-state entry or event.</summary>
public enum WorldStateVisibility
{
    /// <summary>Visible to all players in the campaign.</summary>
    Public,

    /// <summary>Visible to active party members.</summary>
    Party,

    /// <summary>Hidden from players; used only for server-side rules and triggers.</summary>
    Hidden,
}

/// <summary>Default NPC attitude toward the party (aligns with SRD 5.2.1 Influence rules).</summary>
public enum NpcAttitude
{
    /// <summary>Friendly attitude (Advantage on Influence checks).</summary>
    Friendly,

    /// <summary>Indifferent attitude (normal Influence checks).</summary>
    Indifferent,

    /// <summary>Hostile attitude (Disadvantage on Influence checks).</summary>
    Hostile,
}

/// <summary>How an unavailable dialogue choice is presented to the active speaker.</summary>
public enum ChoiceUnavailableVisibility
{
    /// <summary>Omit the choice from the speaker's options.</summary>
    Hide,

    /// <summary>Show the choice grayed out with its disabled reason.</summary>
    ShowDisabled,
}

/// <summary>Terminal outcome of a quest stage.</summary>
public enum QuestOutcome
{
    /// <summary>Quest completed successfully.</summary>
    Completed,

    /// <summary>Quest failed.</summary>
    Failed,

    /// <summary>Quest expired before completion.</summary>
    Expired,
}

/// <summary>Event hook kind tracked by a quest objective.</summary>
public enum QuestObjectiveKind
{
    /// <summary>Defeat a target monster id.</summary>
    Kill,

    /// <summary>Enter or discover a target scene id.</summary>
    Visit,

    /// <summary>Obtain a target item id.</summary>
    Collect,

    /// <summary>Deliver a target item id to an NPC.</summary>
    Deliver,

    /// <summary>Interact with a world object or trigger id.</summary>
    Interact,

    /// <summary>Select a specific dialogue choice id.</summary>
    DialogueChoice,

    /// <summary>Pass a skill check.</summary>
    SkillCheck,

    /// <summary>Set or satisfy a world-state flag.</summary>
    WorldFlag,

    /// <summary>Custom objective progressed explicitly via effects.</summary>
    Custom,
}

/// <summary>Kind of node in a typed Condition AST.</summary>
public enum ConditionKind
{
    /// <summary>Logical conjunction of all child conditions.</summary>
    And,

    /// <summary>Logical disjunction of child conditions.</summary>
    Or,

    /// <summary>Logical negation of a single child condition.</summary>
    Not,

    /// <summary>Checks a declared boolean world-state flag.</summary>
    Flag,

    /// <summary>Compares a declared integer world-state counter.</summary>
    Counter,

    /// <summary>Compares a declared string/enum world-state variable.</summary>
    Variable,

    /// <summary>Checks a quest's status (Available, Active, Completed, Failed, Expired).</summary>
    QuestStatus,

    /// <summary>Checks whether a quest is currently on a specific stage.</summary>
    QuestStage,

    /// <summary>Checks whether a specific quest objective is complete.</summary>
    ObjectiveComplete,

    /// <summary>Compares a faction's reputation score.</summary>
    FactionReputation,

    /// <summary>Checks an NPC's attitude.</summary>
    NpcAttitude,

    /// <summary>Compares the acting character's level.</summary>
    ActorLevel,

    /// <summary>Checks the acting character's class id.</summary>
    ActorClass,

    /// <summary>Checks the acting character's species id.</summary>
    ActorSpecies,

    /// <summary>Checks whether the acting character is proficient in a skill id.</summary>
    ActorSkillProficiency,

    /// <summary>Checks whether the acting character has an item id (optionally with count).</summary>
    HasItem,

    /// <summary>Checks whether the acting character knows or has prepared a spell id.</summary>
    KnowsSpell,

    /// <summary>Checks whether a discovery id has been marked.</summary>
    Discovery,

    /// <summary>Checks a region's current state.</summary>
    RegionState,

    /// <summary>Compares elapsed game clock seconds.</summary>
    ClockElapsed,
}

/// <summary>Kind of typed effect primitive.</summary>
public enum EffectKind
{
    /// <summary>Sets a declared boolean world-state flag to <c>BoolValue</c>.</summary>
    SetFlag,

    /// <summary>Toggles a declared boolean world-state flag.</summary>
    ToggleFlag,

    /// <summary>Sets a declared integer world-state counter to <c>IntValue</c>.</summary>
    SetCounter,

    /// <summary>Adds <c>IntValue</c> to a declared integer world-state counter.</summary>
    AddCounter,

    /// <summary>Sets a declared string/enum world-state variable to <c>StringValue</c>.</summary>
    SetVariable,

    /// <summary>Modifies a faction's reputation by <c>IntValue</c>.</summary>
    ModifyFactionReputation,

    /// <summary>Sets an NPC's attitude to <c>StringValue</c>.</summary>
    SetNpcAttitude,

    /// <summary>Starts a quest by <c>TargetId</c>.</summary>
    StartQuest,

    /// <summary>Advances a quest (<c>TargetId</c>) to stage (<c>SecondaryId</c>).</summary>
    AdvanceQuest,

    /// <summary>Completes a quest by <c>TargetId</c>.</summary>
    CompleteQuest,

    /// <summary>Fails a quest by <c>TargetId</c>.</summary>
    FailQuest,

    /// <summary>Progresses an objective (<c>SecondaryId</c>) on quest (<c>TargetId</c>) by <c>IntValue</c>.</summary>
    ProgressObjective,

    /// <summary>Grants experience points (<c>IntValue</c>).</summary>
    GrantXp,

    /// <summary>Grants currency in copper pieces (<c>IntValue</c>).</summary>
    GrantCurrency,

    /// <summary>Adds an item (<c>TargetId</c>, quantity <c>IntValue</c>).</summary>
    AddItem,

    /// <summary>Removes an item (<c>TargetId</c>, quantity <c>IntValue</c>).</summary>
    RemoveItem,

    /// <summary>Unlocks a door (<c>TargetId</c>).</summary>
    UnlockDoor,

    /// <summary>Locks a door (<c>TargetId</c>).</summary>
    LockDoor,

    /// <summary>Sets a region (<c>TargetId</c>) state to <c>StringValue</c>.</summary>
    SetRegionState,

    /// <summary>Marks a discovery (<c>TargetId</c>).</summary>
    MarkDiscovery,

    /// <summary>Emits a named world event (<c>Key</c>).</summary>
    EmitEvent,

    /// <summary>Emits a narrative message (<c>StringValue</c>).</summary>
    EmitMessage,

    /// <summary>Starts combat with an encounter table or monster (<c>TargetId</c>).</summary>
    StartCombat,

    /// <summary>Opens a dialogue node (<c>TargetId</c>).</summary>
    OpenDialogueNode,

    /// <summary>Conditionally executes <c>ThenEffects</c> or <c>ElseEffects</c>.</summary>
    Conditional,

    /// <summary>Starts/accepts the pending procedural radiant quest offer for a giver (<c>TargetId</c> = giver NPC id or template id).</summary>
    StartRadiantQuest,

    /// <summary>Turns in a ready procedural radiant quest (<c>TargetId</c> = quest id or giver NPC id).</summary>
    TurnInRadiantQuest,
}

/// <summary>Typed condition AST node evaluated deterministically against world/game/character state.</summary>
public sealed record ConditionExpression(
    ConditionKind Kind,
    IReadOnlyList<ConditionExpression>? Children = null,
    ConditionExpression? Child = null,
    string? Key = null,
    string? TargetId = null,
    string? SecondaryId = null,
    string? Operator = null,
    bool? BoolValue = null,
    int? IntValue = null,
    string? StringValue = null);

/// <summary>Typed effect primitive applied atomically in deterministic order.</summary>
public sealed record EffectAction(
    EffectKind Kind,
    string? Key = null,
    string? TargetId = null,
    string? SecondaryId = null,
    bool? BoolValue = null,
    int? IntValue = null,
    string? StringValue = null,
    ConditionExpression? Condition = null,
    IReadOnlyList<EffectAction>? ThenEffects = null,
    IReadOnlyList<EffectAction>? ElseEffects = null);

/// <summary>Declared boolean world-state flag definition.</summary>
public sealed record WorldFlagDefinition(
    string Key,
    bool DefaultValue,
    string? Description = null,
    WorldStateVisibility Visibility = WorldStateVisibility.Hidden);

/// <summary>Declared integer world-state counter definition.</summary>
public sealed record WorldCounterDefinition(
    string Key,
    int DefaultValue,
    string? Description = null,
    int? MinValue = null,
    int? MaxValue = null,
    WorldStateVisibility Visibility = WorldStateVisibility.Hidden);

/// <summary>Declared string/enum world-state variable definition.</summary>
public sealed record WorldVariableDefinition(
    string Key,
    string DefaultValue,
    string? Description = null,
    IReadOnlyList<string>? AllowedValues = null,
    WorldStateVisibility Visibility = WorldStateVisibility.Hidden);

/// <summary>Declared faction definition for world reputation tracking.</summary>
public sealed record WorldFactionDefinition(
    string Id,
    string Name,
    int DefaultReputation,
    string? Description = null,
    int? MinReputation = null,
    int? MaxReputation = null);

/// <summary>Declared NPC definition for dialogue, attitude, and scene placement.</summary>
public sealed record WorldNpcDefinition(
    string Id,
    string Name,
    NpcAttitude DefaultAttitude,
    string? Title = null,
    string? FactionId = null,
    string? SceneId = null,
    string? DefaultDialogueId = null,
    int? X = null,
    int? Y = null,
    int? Z = null);

/// <summary>Declared region state machine definition.</summary>
public sealed record WorldRegionDefinition(
    string Id,
    string Name,
    string DefaultState,
    IReadOnlyList<string>? AllowedStates = null,
    IReadOnlyList<string>? SceneIds = null);

/// <summary>Declared discovery marker definition.</summary>
public sealed record WorldDiscoveryDefinition(
    string Id,
    string Name,
    string? Description = null);

/// <summary>Key migration/remapping rule for renamed world-state keys across content versions.</summary>
public sealed record WorldStateMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string> KeyRemaps);

/// <summary>Structured catalog declaring namespaced world-state keys, factions, NPCs, regions, discoveries, and migrations.</summary>
public sealed record WorldStateCatalogDefinition(
    string Id,
    string Name,
    string Description,
    string Namespace,
    IReadOnlyList<WorldFlagDefinition> Flags,
    IReadOnlyList<WorldCounterDefinition> Counters,
    IReadOnlyList<WorldVariableDefinition> Variables,
    IReadOnlyList<WorldFactionDefinition> Factions,
    IReadOnlyList<WorldNpcDefinition> Npcs,
    IReadOnlyList<WorldRegionDefinition> Regions,
    int Version = 1,
    IReadOnlyList<WorldDiscoveryDefinition>? Discoveries = null,
    IReadOnlyList<WorldStateMigrationDefinition>? Migrations = null)
    : ContentDefinition(Id, Name, Description ?? string.Empty);

/// <summary>Skill/ability/tool check attached to a dialogue choice.</summary>
public sealed record DialogueSkillCheckDefinition(
    Ability Ability,
    int Dc,
    string SuccessNodeId,
    string FailureNodeId,
    string? SkillId = null,
    string? ToolId = null,
    bool Advantage = false,
    bool Disadvantage = false,
    int? InfluenceRetryHours = null,
    IReadOnlyList<EffectAction>? SuccessEffects = null,
    IReadOnlyList<EffectAction>? FailureEffects = null);

/// <summary>Single player-selectable choice inside a dialogue node.</summary>
public sealed record DialogueChoiceDefinition(
    string Id,
    string Text,
    string? LocalizationKey = null,
    ConditionExpression? Condition = null,
    ChoiceUnavailableVisibility VisibilityWhenUnavailable = ChoiceUnavailableVisibility.Hide,
    string? DisabledReason = null,
    string? NextNodeId = null,
    bool EndsDialogue = false,
    DialogueSkillCheckDefinition? SkillCheck = null,
    IReadOnlyList<EffectAction>? Effects = null);

/// <summary>Single node in a branching dialogue graph.</summary>
public sealed record DialogueNodeDefinition(
    string Id,
    string Speaker,
    string Text,
    string? LocalizationKey = null,
    string? AutoNextNodeId = null,
    bool EndsDialogue = false,
    IReadOnlyList<EffectAction>? OnEnterEffects = null,
    IReadOnlyList<DialogueChoiceDefinition>? Choices = null);

/// <summary>Branching dialogue graph definition for an NPC or topic.</summary>
public sealed record DialogueDefinition(
    string Id,
    string Name,
    string Description,
    string NpcId,
    string EntryNodeId,
    IReadOnlyList<DialogueNodeDefinition> Nodes,
    ConditionExpression? EntryConditions = null,
    IReadOnlyList<EffectAction>? OnEnterEffects = null,
    IReadOnlyList<EffectAction>? OnExitEffects = null)
    : ContentDefinition(Id, Name, Description ?? string.Empty);

/// <summary>Objective tracked inside a quest stage.</summary>
public sealed record QuestObjectiveDefinition(
    string Id,
    string Description,
    QuestObjectiveKind Kind,
    string? LocalizationKey = null,
    string? TargetId = null,
    int RequiredCount = 1,
    bool Optional = false,
    bool Blocking = true);

/// <summary>Outgoing transition from a quest stage to another stage.</summary>
public sealed record QuestTransitionDefinition(
    string ToStageId,
    ConditionExpression? Condition = null,
    IReadOnlyList<EffectAction>? Effects = null);

/// <summary>Structured rewards granted when reaching a quest stage or outcome.</summary>
public sealed record QuestRewardDefinition(
    int Xp = 0,
    int Gold = 0,
    int Silver = 0,
    int Copper = 0,
    IReadOnlyList<string>? ItemIds = null,
    IReadOnlyDictionary<string, int>? FactionReputation = null);

/// <summary>Single stage or terminal outcome node in a quest graph.</summary>
public sealed record QuestStageDefinition(
    string Id,
    string Name,
    string Description,
    string? LocalizationKey = null,
    bool IsTerminal = false,
    QuestOutcome? Outcome = null,
    IReadOnlyList<QuestObjectiveDefinition>? Objectives = null,
    IReadOnlyList<QuestTransitionDefinition>? Transitions = null,
    IReadOnlyList<EffectAction>? OnEnterEffects = null,
    QuestRewardDefinition? Rewards = null,
    string? LocationSceneId = null);

/// <summary>Branching quest graph definition.</summary>
public sealed record QuestDefinition(
    string Id,
    string Name,
    string Description,
    string EntryStageId,
    IReadOnlyList<QuestStageDefinition> Stages,
    string? LocalizationKey = null,
    ConditionExpression? EntryConditions = null,
    bool Repeatable = false,
    int? CooldownSeconds = null,
    int? ExpirySeconds = null,
    string? ChainNextQuestId = null)
    : ContentDefinition(Id, Name, Description ?? string.Empty);

/// <summary>Localization table mapping localization keys to text templates with dynamic tokens.</summary>
public sealed record LocalizationTableDefinition(
    string Id,
    string Name,
    string Description,
    string Locale,
    IReadOnlyDictionary<string, string> Entries)
    : ContentDefinition(Id, Name, Description ?? string.Empty);

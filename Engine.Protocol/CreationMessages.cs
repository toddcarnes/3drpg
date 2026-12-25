// <copyright file="CreationMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Client request to begin character creation.</summary>
[MessagePackObject]
public sealed class CreationStartRequest
{
    /// <summary>Gets or sets the creating player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Client request to cancel an in-progress creation draft.</summary>
[MessagePackObject]
public sealed class CreationCancelRequest
{
    /// <summary>Gets or sets the creating player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Client request carrying a creation step choice or navigation command.</summary>
[MessagePackObject]
public sealed class CreationChoiceRequest
{
    /// <summary>Gets or sets the creating player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets the CreationChoiceKind integer value.</summary>
    [Key(1)]
    public int Kind { get; set; }

    /// <summary>Gets or sets the primary option id.</summary>
    [Key(2)]
    public string? Id { get; set; }

    /// <summary>Gets or sets multiple selected ids.</summary>
    [Key(3)]
    public string[]? Ids { get; set; }

    /// <summary>Gets or sets the secondary option/lineage/equipment id.</summary>
    [Key(4)]
    public string? SecondaryId { get; set; }

    /// <summary>Gets or sets the AbilityScoreMethod integer value.</summary>
    [Key(5)]
    public int? AbilityScoreMethod { get; set; }

    /// <summary>Gets or sets base ability scores keyed by ability name.</summary>
    [Key(6)]
    public Dictionary<string, int>? AbilityScores { get; set; }

    /// <summary>Gets or sets background increases keyed by ability name.</summary>
    [Key(7)]
    public Dictionary<string, int>? BackgroundIncreases { get; set; }

    /// <summary>Gets or sets the class equipment option id.</summary>
    [Key(8)]
    public string? ClassEquipmentOptionId { get; set; }

    /// <summary>Gets or sets the background equipment option id.</summary>
    [Key(9)]
    public string? BackgroundEquipmentOptionId { get; set; }

    /// <summary>Gets or sets chosen cantrips.</summary>
    [Key(10)]
    public string[]? Cantrips { get; set; }

    /// <summary>Gets or sets chosen prepared spells.</summary>
    [Key(11)]
    public string[]? PreparedSpells { get; set; }

    /// <summary>Gets or sets chosen spellbook spells.</summary>
    [Key(12)]
    public string[]? Spellbook { get; set; }

    /// <summary>Gets or sets chosen invocations.</summary>
    [Key(13)]
    public string[]? Invocations { get; set; }

    /// <summary>Gets or sets the character name for SetName choices.</summary>
    [Key(14)]
    public string? CharacterName { get; set; }

    /// <summary>Gets or sets the target CreationStep integer value for navigation.</summary>
    [Key(15)]
    public int? TargetStep { get; set; }
}

/// <summary>One selectable creation option.</summary>
[MessagePackObject]
public sealed class CreationOptionMessage
{
    /// <summary>Gets or sets option id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets display label.</summary>
    [Key(1)]
    public string Label { get; set; } = string.Empty;

    /// <summary>Gets or sets optional description.</summary>
    [Key(2)]
    public string? Description { get; set; }

    /// <summary>Gets or sets optional metadata.</summary>
    [Key(3)]
    public Dictionary<string, string>? Metadata { get; set; }
}

/// <summary>Server response containing current step progress and options.</summary>
[MessagePackObject]
public sealed class CreationStepResponse
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets CreationStep integer value.</summary>
    [Key(1)]
    public int Step { get; set; }

    /// <summary>Gets or sets one-based step number.</summary>
    [Key(2)]
    public int StepNumber { get; set; }

    /// <summary>Gets or sets step name.</summary>
    [Key(3)]
    public string StepName { get; set; } = string.Empty;

    /// <summary>Gets or sets current step options.</summary>
    [Key(4)]
    public CreationOptionMessage[] Options { get; set; } = Array.Empty<CreationOptionMessage>();

    /// <summary>Gets or sets completed step integer values.</summary>
    [Key(5)]
    public int[] CompletedSteps { get; set; } = Array.Empty<int>();

    /// <summary>Gets or sets whether the draft is ready to complete.</summary>
    [Key(6)]
    public bool IsComplete { get; set; }

    /// <summary>Gets or sets the client-facing instruction for the current step.</summary>
    [Key(7)]
    public string? Prompt { get; set; }

    /// <summary>Gets or sets the minimum number of selections for the step.</summary>
    [Key(8)]
    public int MinSelections { get; set; } = 1;

    /// <summary>Gets or sets the maximum number of selections for the step.</summary>
    [Key(9)]
    public int MaxSelections { get; set; } = 1;

    /// <summary>Gets or sets optional extra step metadata.</summary>
    [Key(10)]
    public Dictionary<string, string>? Metadata { get; set; }

    /// <summary>Gets or sets server-calculated live preview for the current draft.</summary>
    [Key(11)]
    public CreationPreviewMessage? Preview { get; set; }
}

/// <summary>Server confirmation that a creation selection was accepted.</summary>
[MessagePackObject]
public sealed class CreationSelectionConfirmed
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets current CreationStep integer value.</summary>
    [Key(1)]
    public int Step { get; set; }

    /// <summary>Gets or sets current step number.</summary>
    [Key(2)]
    public int StepNumber { get; set; }

    /// <summary>Gets or sets current step name.</summary>
    [Key(3)]
    public string StepName { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the step advanced.</summary>
    [Key(4)]
    public bool Advanced { get; set; }

    /// <summary>Gets or sets whether the draft is ready to complete.</summary>
    [Key(5)]
    public bool IsComplete { get; set; }
}

/// <summary>Structured creation error response.</summary>
[MessagePackObject]
public sealed class CreationErrorResponse
{
    /// <summary>Gets or sets stable error code.</summary>
    [Key(0)]
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets human-readable error message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;
}

/// <summary>Server response carrying a completed level-1 character sheet summary.</summary>
[MessagePackObject]
public sealed class CharacterCreatedMessage
{
    /// <summary>Gets or sets character id.</summary>
    [Key(0)]
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets owner player id.</summary>
    [Key(1)]
    public Guid OwnerId { get; set; }

    /// <summary>Gets or sets character name.</summary>
    [Key(2)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets character level.</summary>
    [Key(3)]
    public int Level { get; set; } = 1;

    /// <summary>Gets or sets class id.</summary>
    [Key(4)]
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Gets or sets species id.</summary>
    [Key(5)]
    public string SpeciesId { get; set; } = string.Empty;

    /// <summary>Gets or sets optional lineage id.</summary>
    [Key(6)]
    public string? LineageId { get; set; }

    /// <summary>Gets or sets background id.</summary>
    [Key(7)]
    public string BackgroundId { get; set; } = string.Empty;

    /// <summary>Gets or sets final ability scores keyed by ability name.</summary>
    [Key(8)]
    public Dictionary<string, int> AbilityScores { get; set; } = new();

    /// <summary>Gets or sets class Hit Die size.</summary>
    [Key(9)]
    public int HitDie { get; set; }

    /// <summary>Gets or sets maximum HP.</summary>
    [Key(10)]
    public int MaxHp { get; set; }

    /// <summary>Gets or sets current HP.</summary>
    [Key(11)]
    public int CurrentHp { get; set; }

    /// <summary>Gets or sets proficiency bonus.</summary>
    [Key(12)]
    public int ProficiencyBonus { get; set; }

    /// <summary>Gets or sets Armor Class.</summary>
    [Key(13)]
    public int ArmorClass { get; set; }

    /// <summary>Gets or sets initiative modifier.</summary>
    [Key(14)]
    public int Initiative { get; set; }

    /// <summary>Gets or sets spell save DC for casters.</summary>
    [Key(15)]
    public int? SpellSaveDC { get; set; }

    /// <summary>Gets or sets spell attack bonus for casters.</summary>
    [Key(16)]
    public int? SpellAttackBonus { get; set; }

    /// <summary>Gets or sets spell slots by spell level.</summary>
    [Key(17)]
    public Dictionary<int, int>? SpellSlots { get; set; }

    /// <summary>Gets or sets cantrips.</summary>
    [Key(18)]
    public string[]? Cantrips { get; set; }

    /// <summary>Gets or sets prepared spells.</summary>
    [Key(19)]
    public string[]? PreparedSpells { get; set; }

    /// <summary>Gets or sets spellbook spells.</summary>
    [Key(20)]
    public string[]? Spellbook { get; set; }

    /// <summary>Gets or sets equipment item ids.</summary>
    [Key(21)]
    public string[] EquipmentItemIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets total currency in copper pieces.</summary>
    [Key(22)]
    public long CurrencyCopper { get; set; }

    /// <summary>Gets or sets unlocked feature ids.</summary>
    [Key(23)]
    public string[] FeatureIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets species/lineage trait ids.</summary>
    [Key(24)]
    public string[] TraitIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets chosen feat ids.</summary>
    [Key(25)]
    public string[] FeatIds { get; set; } = Array.Empty<string>();
}

/// <summary>Server broadcast emitted after a created character is placed in the party.</summary>
[MessagePackObject]
public sealed class PartyUpdatedMessage
{
    /// <summary>Gets or sets active party character ids in order.</summary>
    [Key(0)]
    public Guid[] ActiveCharacterIds { get; set; } = Array.Empty<Guid>();

    /// <summary>Gets or sets roster character ids.</summary>
    [Key(1)]
    public Guid[] RosterCharacterIds { get; set; } = Array.Empty<Guid>();

    /// <summary>Gets or sets the character id added/updated by this event.</summary>
    [Key(2)]
    public Guid UpdatedCharacterId { get; set; }
}

/// <summary>Server confirmation that a creation draft was cancelled.</summary>
[MessagePackObject]
public sealed class CreationCancelledMessage
{
    /// <summary>Gets or sets player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Preview of one skill on the creation preview.</summary>
[MessagePackObject]
public sealed class CreationSkillPreviewMessage
{
    /// <summary>Gets or sets skill id.</summary>
    [Key(0)]
    public string SkillId { get; set; } = string.Empty;

    /// <summary>Gets or sets skill display name.</summary>
    [Key(1)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets default ability name.</summary>
    [Key(2)]
    public string Ability { get; set; } = string.Empty;

    /// <summary>Gets or sets total skill bonus.</summary>
    [Key(3)]
    public int Bonus { get; set; }

    /// <summary>Gets or sets whether the character is proficient.</summary>
    [Key(4)]
    public bool Proficient { get; set; }

    /// <summary>Gets or sets whether the character has expertise.</summary>
    [Key(5)]
    public bool Expertise { get; set; }
}

/// <summary>Preview of one weapon attack line on the creation preview.</summary>
[MessagePackObject]
public sealed class CreationWeaponAttackMessage
{
    /// <summary>Gets or sets weapon item id.</summary>
    [Key(0)]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>Gets or sets weapon display name.</summary>
    [Key(1)]
    public string WeaponName { get; set; } = string.Empty;

    /// <summary>Gets or sets attack bonus.</summary>
    [Key(2)]
    public int AttackBonus { get; set; }

    /// <summary>Gets or sets damage summary.</summary>
    [Key(3)]
    public string DamageSummary { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the character is proficient with the weapon.</summary>
    [Key(4)]
    public bool Proficient { get; set; }

    /// <summary>Gets or sets optional weapon mastery property.</summary>
    [Key(5)]
    public string? MasteryProperty { get; set; }
}

/// <summary>Server-derived, non-mutating preview of a character creation draft.</summary>
[MessagePackObject]
public sealed class CreationPreviewMessage
{
    /// <summary>Gets or sets chosen character name.</summary>
    [Key(0)]
    public string? Name { get; set; }

    /// <summary>Gets or sets chosen alignment display name.</summary>
    [Key(1)]
    public string? Alignment { get; set; }

    /// <summary>Gets or sets chosen class id.</summary>
    [Key(2)]
    public string? ClassId { get; set; }

    /// <summary>Gets or sets chosen species id.</summary>
    [Key(3)]
    public string? SpeciesId { get; set; }

    /// <summary>Gets or sets chosen lineage id.</summary>
    [Key(4)]
    public string? LineageId { get; set; }

    /// <summary>Gets or sets chosen background id.</summary>
    [Key(5)]
    public string? BackgroundId { get; set; }

    /// <summary>Gets or sets whether base ability scores have been assigned.</summary>
    [Key(6)]
    public bool HasAbilityScores { get; set; }

    /// <summary>Gets or sets final ability scores keyed by ability name.</summary>
    [Key(7)]
    public Dictionary<string, int> AbilityScores { get; set; } = new();

    /// <summary>Gets or sets ability modifiers keyed by ability name.</summary>
    [Key(8)]
    public Dictionary<string, int> AbilityModifiers { get; set; } = new();

    /// <summary>Gets or sets class Hit Die size.</summary>
    [Key(9)]
    public int? HitDie { get; set; }

    /// <summary>Gets or sets preview maximum HP.</summary>
    [Key(10)]
    public int? MaxHp { get; set; }

    /// <summary>Gets or sets preview proficiency bonus.</summary>
    [Key(11)]
    public int? ProficiencyBonus { get; set; }

    /// <summary>Gets or sets preview armor class once equipment is chosen.</summary>
    [Key(12)]
    public int? ArmorClass { get; set; }

    /// <summary>Gets or sets preview initiative modifier.</summary>
    [Key(13)]
    public int? Initiative { get; set; }

    /// <summary>Gets or sets preview passive Perception.</summary>
    [Key(14)]
    public int? PassivePerception { get; set; }

    /// <summary>Gets or sets preview spell save DC.</summary>
    [Key(15)]
    public int? SpellSaveDC { get; set; }

    /// <summary>Gets or sets preview spell attack bonus.</summary>
    [Key(16)]
    public int? SpellAttackBonus { get; set; }

    /// <summary>Gets or sets preview skills.</summary>
    [Key(17)]
    public CreationSkillPreviewMessage[] Skills { get; set; } = Array.Empty<CreationSkillPreviewMessage>();

    /// <summary>Gets or sets preview weapon attacks.</summary>
    [Key(18)]
    public CreationWeaponAttackMessage[] WeaponAttacks { get; set; } = Array.Empty<CreationWeaponAttackMessage>();

    /// <summary>Gets or sets preview equipment item ids.</summary>
    [Key(19)]
    public string[] EquipmentItemIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview currency in copper pieces.</summary>
    [Key(20)]
    public long? CurrencyCopper { get; set; }

    /// <summary>Gets or sets preview languages.</summary>
    [Key(21)]
    public string[] Languages { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview feature ids.</summary>
    [Key(22)]
    public string[] FeatureIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview feat ids.</summary>
    [Key(23)]
    public string[] FeatIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview trait ids.</summary>
    [Key(24)]
    public string[] TraitIds { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview cantrip ids.</summary>
    [Key(25)]
    public string[] Cantrips { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview prepared spell ids.</summary>
    [Key(26)]
    public string[] PreparedSpells { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview spellbook spell ids.</summary>
    [Key(27)]
    public string[] Spellbook { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets preview weapon mastery ids.</summary>
    [Key(28)]
    public string[] WeaponMasteries { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets whether the draft is complete and awaiting final review confirmation.</summary>
    [Key(29)]
    public bool IsComplete { get; set; }
}

/// <summary>Request a non-mutating preview of the current draft or a candidate creation choice.</summary>
[MessagePackObject]
public sealed class PreviewCreationRequest
{
    /// <summary>Gets or sets creating player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets optional candidate choice to preview without committing.</summary>
    [Key(1)]
    public CreationChoiceRequest? Choice { get; set; }
}

/// <summary>Response carrying a server-calculated creation preview.</summary>
[MessagePackObject]
public sealed class PreviewCreationResponse
{
    /// <summary>Gets or sets whether preview generation succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets preview.</summary>
    [Key(1)]
    public CreationPreviewMessage? Preview { get; set; }

    /// <summary>Gets or sets error code.</summary>
    [Key(2)]
    public string? Code { get; set; }

    /// <summary>Gets or sets error message.</summary>
    [Key(3)]
    public string? Message { get; set; }
}

/// <summary>Request a server-side 4d6-drop-lowest rolled ability score preview.</summary>
[MessagePackObject]
public sealed class CreationRollScoresRequest
{
    /// <summary>Gets or sets creating player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Response carrying server-rolled base ability scores for preview/acceptance.</summary>
[MessagePackObject]
public sealed class CreationRollScoresResponse
{
    /// <summary>Gets or sets whether rolling succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets rolled base scores keyed by ability name.</summary>
    [Key(1)]
    public Dictionary<string, int> Scores { get; set; } = new();

    /// <summary>Gets or sets error code.</summary>
    [Key(2)]
    public string? Code { get; set; }

    /// <summary>Gets or sets error message.</summary>
    [Key(3)]
    public string? Message { get; set; }
}

/// <summary>Request content-aware character name suggestions for the current draft.</summary>
[MessagePackObject]
public sealed class CreationNameSuggestionsRequest
{
    /// <summary>Gets or sets creating player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

/// <summary>Response carrying suggested character names.</summary>
[MessagePackObject]
public sealed class CreationNameSuggestionsResponse
{
    /// <summary>Gets or sets whether suggestion succeeded.</summary>
    [Key(0)]
    public bool Success { get; set; }

    /// <summary>Gets or sets suggested names.</summary>
    [Key(1)]
    public string[] Names { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets error code.</summary>
    [Key(2)]
    public string? Code { get; set; }

    /// <summary>Gets or sets error message.</summary>
    [Key(3)]
    public string? Message { get; set; }
}

/// <summary>Request explicit finalization from the creation Review step.</summary>
[MessagePackObject]
public sealed class CreationFinalizeRequest
{
    /// <summary>Gets or sets creating player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }
}

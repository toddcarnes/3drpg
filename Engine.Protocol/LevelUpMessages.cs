// <copyright file="LevelUpMessages.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using MessagePack;

/// <summary>Kind of a level-up choice step.</summary>
public enum LevelUpChoiceKind
{
    /// <summary>Fixed-average or rolled Hit Point gain.</summary>
    HitPointGain = 0,

    /// <summary>Subclass selection.</summary>
    Subclass = 1,

    /// <summary>Ability Score Improvement or feat selection.</summary>
    AbilityScoreIncreaseOrFeat = 2,

    /// <summary>Generic feature choice.</summary>
    FeatureChoice = 3,

    /// <summary>New cantrips.</summary>
    Cantrips = 4,

    /// <summary>New prepared/known spells.</summary>
    PreparedSpells = 5,

    /// <summary>New spellbook additions.</summary>
    Spellbook = 6,

    /// <summary>New invocations.</summary>
    Invocations = 7,

    /// <summary>Option-scoped sub-choice step.</summary>
    OptionSubChoice = 8,
}

/// <summary>Client level-up draft/commit selection shared by preview and commit requests.</summary>
[MessagePackObject]
public sealed class LevelUpSelectionMessage
{
    /// <summary>Gets or sets Hit Point gain mode (0 = FixedAverage, 1 = Rolled) when selected.</summary>
    [Key(0)]
    public int? HitPointGainMode { get; set; }

    /// <summary>Gets or sets selected subclass id.</summary>
    [Key(1)]
    public string? SubclassId { get; set; }

    /// <summary>Gets or sets ASI ability score increases keyed by ability name.</summary>
    [Key(2)]
    public Dictionary<string, int>? AbilityScoreIncreases { get; set; }

    /// <summary>Gets or sets selected feat id.</summary>
    [Key(3)]
    public string? FeatId { get; set; }

    /// <summary>Gets or sets selected feat ability increase ability name.</summary>
    [Key(4)]
    public string? FeatAbilityIncrease { get; set; }

    /// <summary>Gets or sets feature choice selections keyed by choice group key.</summary>
    [Key(5)]
    public Dictionary<string, string[]>? FeatureChoices { get; set; }

    /// <summary>Gets or sets new cantrip ids.</summary>
    [Key(6)]
    public string[]? CantripChoices { get; set; }

    /// <summary>Gets or sets new prepared/known spell ids.</summary>
    [Key(7)]
    public string[]? PreparedSpellChoices { get; set; }

    /// <summary>Gets or sets new spellbook spell ids.</summary>
    [Key(8)]
    public string[]? SpellbookChoices { get; set; }

    /// <summary>Gets or sets new invocation ids.</summary>
    [Key(9)]
    public string[]? InvocationChoices { get; set; }

    /// <summary>Gets or sets option-scoped sub-choice selections keyed by canonical sub-choice key.</summary>
    [Key(10)]
    public Dictionary<string, string[]>? SubChoices { get; set; }
}

/// <summary>Request server-computed options for the character's pending level-up.</summary>
[MessagePackObject]
public sealed class GetLevelUpOptionsRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }
}

/// <summary>Request a non-mutating preview of a level-up draft selection.</summary>
[MessagePackObject]
public sealed class PreviewLevelUpRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets draft selection.</summary>
    [Key(2)]
    public LevelUpSelectionMessage Selection { get; set; } = new();
}

/// <summary>Request committing a level-up with the player's choices.</summary>
[MessagePackObject]
public sealed class LevelUpCharacterRequest
{
    /// <summary>Gets or sets requesting player id.</summary>
    [Key(0)]
    public Guid PlayerId { get; set; }

    /// <summary>Gets or sets game id.</summary>
    [Key(1)]
    public Guid GameId { get; set; }

    /// <summary>Gets or sets level-up selection.</summary>
    [Key(2)]
    public LevelUpSelectionMessage Selection { get; set; } = new();
}

/// <summary>One selectable option in a level-up choice group.</summary>
[MessagePackObject]
public sealed class LevelUpChoiceOptionMessage
{
    /// <summary>Gets or sets option id.</summary>
    [Key(0)]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets display label.</summary>
    [Key(1)]
    public string Label { get; set; } = string.Empty;

    /// <summary>Gets or sets display description.</summary>
    [Key(2)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Gets or sets optional metadata.</summary>
    [Key(3)]
    public Dictionary<string, string>? Metadata { get; set; }
}

/// <summary>One ordered choice group required for a level-up.</summary>
[MessagePackObject]
public sealed class LevelUpChoiceGroupMessage
{
    /// <summary>Gets or sets choice group key.</summary>
    [Key(0)]
    public string Key { get; set; } = string.Empty;

    /// <summary>Gets or sets LevelUpChoiceKind integer value.</summary>
    [Key(1)]
    public int Kind { get; set; }

    /// <summary>Gets or sets display title.</summary>
    [Key(2)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets prompt text.</summary>
    [Key(3)]
    public string Prompt { get; set; } = string.Empty;

    /// <summary>Gets or sets minimum picks required.</summary>
    [Key(4)]
    public int MinPicks { get; set; }

    /// <summary>Gets or sets maximum picks allowed.</summary>
    [Key(5)]
    public int MaxPicks { get; set; }

    /// <summary>Gets or sets selectable options.</summary>
    [Key(6)]
    public LevelUpChoiceOptionMessage[] Options { get; set; } = Array.Empty<LevelUpChoiceOptionMessage>();
}

/// <summary>Ability option available for ASI/feat ability increases.</summary>
[MessagePackObject]
public sealed class LevelUpAbilityOptionMessage
{
    /// <summary>Gets or sets ability name.</summary>
    [Key(0)]
    public string Ability { get; set; } = string.Empty;

    /// <summary>Gets or sets current ability score.</summary>
    [Key(1)]
    public int CurrentScore { get; set; }

    /// <summary>Gets or sets cap for the step.</summary>
    [Key(2)]
    public int Cap { get; set; } = 20;
}

/// <summary>Server response carrying level-up options for the pending level.</summary>
[MessagePackObject]
public sealed class LevelUpOptionsResponse
{
    /// <summary>Gets or sets character id.</summary>
    [Key(0)]
    public Guid CharacterId { get; set; }

    /// <summary>Gets or sets character name.</summary>
    [Key(1)]
    public string CharacterName { get; set; } = string.Empty;

    /// <summary>Gets or sets class id.</summary>
    [Key(2)]
    public string ClassId { get; set; } = string.Empty;

    /// <summary>Gets or sets class display name.</summary>
    [Key(3)]
    public string ClassName { get; set; } = string.Empty;

    /// <summary>Gets or sets current total level.</summary>
    [Key(4)]
    public int CurrentLevel { get; set; }

    /// <summary>Gets or sets next total level.</summary>
    [Key(5)]
    public int NextLevel { get; set; }

    /// <summary>Gets or sets remaining pending level-ups.</summary>
    [Key(6)]
    public int PendingLevelUps { get; set; }

    /// <summary>Gets or sets class hit die size.</summary>
    [Key(7)]
    public int HitDie { get; set; }

    /// <summary>Gets or sets Constitution modifier.</summary>
    [Key(8)]
    public int ConstitutionModifier { get; set; }

    /// <summary>Gets or sets fixed average HP gain.</summary>
    [Key(9)]
    public int FixedAverageHpGain { get; set; }

    /// <summary>Gets or sets minimum rolled HP gain.</summary>
    [Key(10)]
    public int MinRolledHpGain { get; set; }

    /// <summary>Gets or sets maximum rolled HP gain.</summary>
    [Key(11)]
    public int MaxRolledHpGain { get; set; }

    /// <summary>Gets or sets ability options for ASI/feat ability selection.</summary>
    [Key(12)]
    public LevelUpAbilityOptionMessage[] AbilityOptions { get; set; } = Array.Empty<LevelUpAbilityOptionMessage>();

    /// <summary>Gets or sets ordered required choice groups.</summary>
    [Key(13)]
    public LevelUpChoiceGroupMessage[] PendingGroups { get; set; } = Array.Empty<LevelUpChoiceGroupMessage>();

    /// <summary>Gets or sets explicit notes for skipped unsupported choice kinds.</summary>
    [Key(14)]
    public string[] SkippedChoiceNotes { get; set; } = Array.Empty<string>();
}

/// <summary>Structured validation error for a level-up draft.</summary>
[MessagePackObject]
public sealed class LevelUpValidationErrorMessage
{
    /// <summary>Gets or sets error code.</summary>
    [Key(0)]
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets human-readable message.</summary>
    [Key(1)]
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets optional choice group key.</summary>
    [Key(2)]
    public string? GroupKey { get; set; }
}

/// <summary>A chosen feature selection in a preview.</summary>
[MessagePackObject]
public sealed class LevelUpChosenFeatureMessage
{
    /// <summary>Gets or sets choice group key.</summary>
    [Key(0)]
    public string GroupKey { get; set; } = string.Empty;

    /// <summary>Gets or sets feature name.</summary>
    [Key(1)]
    public string FeatureName { get; set; } = string.Empty;

    /// <summary>Gets or sets chosen option id.</summary>
    [Key(2)]
    public string OptionId { get; set; } = string.Empty;

    /// <summary>Gets or sets chosen option label.</summary>
    [Key(3)]
    public string OptionLabel { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the choice grants Expertise.</summary>
    [Key(4)]
    public bool GrantsExpertise { get; set; }
}

/// <summary>Display-ready preview of applying the current level-up draft.</summary>
[MessagePackObject]
public sealed class LevelUpPreviewMessage
{
    /// <summary>Gets or sets maximum HP before level-up.</summary>
    [Key(0)]
    public int MaxHpBefore { get; set; }

    /// <summary>Gets or sets minimum resulting maximum HP.</summary>
    [Key(1)]
    public int MaxHpAfterMin { get; set; }

    /// <summary>Gets or sets maximum resulting maximum HP.</summary>
    [Key(2)]
    public int MaxHpAfterMax { get; set; }

    /// <summary>Gets or sets minimum HP gain.</summary>
    [Key(3)]
    public int HpGainMin { get; set; }

    /// <summary>Gets or sets maximum HP gain.</summary>
    [Key(4)]
    public int HpGainMax { get; set; }

    /// <summary>Gets or sets whether the previewed HP gain uses a rolled range.</summary>
    [Key(5)]
    public bool RolledHp { get; set; }

    /// <summary>Gets or sets ability scores before level-up by ability name.</summary>
    [Key(6)]
    public Dictionary<string, int> AbilityScoresBefore { get; set; } = new();

    /// <summary>Gets or sets ability scores after level-up by ability name.</summary>
    [Key(7)]
    public Dictionary<string, int> AbilityScoresAfter { get; set; } = new();

    /// <summary>Gets or sets chosen/current subclass id.</summary>
    [Key(8)]
    public string? SubclassId { get; set; }

    /// <summary>Gets or sets chosen/current subclass display name.</summary>
    [Key(9)]
    public string? SubclassName { get; set; }

    /// <summary>Gets or sets chosen feat id.</summary>
    [Key(10)]
    public string? FeatId { get; set; }

    /// <summary>Gets or sets chosen feat display name.</summary>
    [Key(11)]
    public string? FeatName { get; set; }

    /// <summary>Gets or sets chosen feat ability increase ability name.</summary>
    [Key(12)]
    public string? FeatAbilityIncrease { get; set; }

    /// <summary>Gets or sets newly unlocked feature names.</summary>
    [Key(13)]
    public string[] NewFeatureNames { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets chosen feature selections.</summary>
    [Key(14)]
    public LevelUpChosenFeatureMessage[] ChosenFeatures { get; set; } = Array.Empty<LevelUpChosenFeatureMessage>();

    /// <summary>Gets or sets newly learned cantrip names.</summary>
    [Key(15)]
    public string[] NewCantripNames { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets newly prepared/known spell names.</summary>
    [Key(16)]
    public string[] NewPreparedSpellNames { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets newly added spellbook spell names.</summary>
    [Key(17)]
    public string[] NewSpellbookSpellNames { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets newly gained invocation ids.</summary>
    [Key(18)]
    public string[] NewInvocationNames { get; set; } = Array.Empty<string>();

    /// <summary>Gets or sets remaining spell slots before level-up.</summary>
    [Key(19)]
    public Dictionary<int, int> SpellSlotsBefore { get; set; } = new();

    /// <summary>Gets or sets remaining spell slots after level-up.</summary>
    [Key(20)]
    public Dictionary<int, int> SpellSlotsAfter { get; set; } = new();

    /// <summary>Gets or sets maximum spell slots before level-up.</summary>
    [Key(21)]
    public Dictionary<int, int> MaxSpellSlotsBefore { get; set; } = new();

    /// <summary>Gets or sets maximum spell slots after level-up.</summary>
    [Key(22)]
    public Dictionary<int, int> MaxSpellSlotsAfter { get; set; } = new();
}

/// <summary>Server response to a preview request.</summary>
[MessagePackObject]
public sealed class LevelUpPreviewResponse
{
    /// <summary>Gets or sets whether the draft can be committed.</summary>
    [Key(0)]
    public bool CanCommit { get; set; }

    /// <summary>Gets or sets remaining required choice groups.</summary>
    [Key(1)]
    public LevelUpChoiceGroupMessage[] PendingGroups { get; set; } = Array.Empty<LevelUpChoiceGroupMessage>();

    /// <summary>Gets or sets validation errors.</summary>
    [Key(2)]
    public LevelUpValidationErrorMessage[] Errors { get; set; } = Array.Empty<LevelUpValidationErrorMessage>();

    /// <summary>Gets or sets best-effort preview.</summary>
    [Key(3)]
    public LevelUpPreviewMessage Preview { get; set; } = new();

    /// <summary>Gets or sets explicit notes for skipped unsupported choice kinds.</summary>
    [Key(4)]
    public string[] SkippedChoiceNotes { get; set; } = Array.Empty<string>();
}

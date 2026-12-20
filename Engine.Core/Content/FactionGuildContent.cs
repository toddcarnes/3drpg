// <copyright file="FactionGuildContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

/// <summary>Category of a faction, guild, settlement, or organization.</summary>
public enum FactionCategory
{
    /// <summary>Professional or adventuring guild.</summary>
    Guild,

    /// <summary>Knightly, religious, or arcane order.</summary>
    Order,

    /// <summary>Town authority and citizenry.</summary>
    Town,

    /// <summary>City authority and citizenry.</summary>
    City,

    /// <summary>Regional authority or frontier territory.</summary>
    Region,

    /// <summary>Local watch or militia force.</summary>
    Militia,

    /// <summary>Trade consortium or merchant league.</summary>
    MerchantLeague,

    /// <summary>Secretive or fanatical cult.</summary>
    Cult,

    /// <summary>Thieves' guild, syndicate, or criminal organization.</summary>
    CriminalOrganization,

    /// <summary>Tribe, clan, or raiding band.</summary>
    Tribe,

    /// <summary>Custom mod-defined organization category.</summary>
    Custom,
}

/// <summary>Guard or authority response at a given reputation tier.</summary>
public enum FactionGuardResponse
{
    /// <summary>Guards actively aid the character.</summary>
    Assist,

    /// <summary>Standard law-enforcement behavior.</summary>
    Normal,

    /// <summary>Guards watch closely and challenge the character.</summary>
    Suspicious,

    /// <summary>Guards attempt to detain or arrest the character.</summary>
    Detain,

    /// <summary>Guards attack the character on sight.</summary>
    AttackOnSight,
}

/// <summary>Role an NPC holds within a faction or guild.</summary>
public enum FactionNpcRoleKind
{
    /// <summary>Leader of the guild or chapter.</summary>
    Guildmaster,

    /// <summary>Senior officer or lieutenant.</summary>
    Officer,

    /// <summary>Skill, proficiency, or class trainer.</summary>
    Trainer,

    /// <summary>Equipment and supply quartermaster.</summary>
    Quartermaster,

    /// <summary>Faction-affiliated merchant or vendor.</summary>
    Vendor,

    /// <summary>Primary contract or quest giver.</summary>
    QuestGiver,

    /// <summary>Guard, watchman, or enforcer.</summary>
    Guard,

    /// <summary>Membership recruiter or sponsor.</summary>
    Recruiter,

    /// <summary>Intelligence or rumor contact.</summary>
    Informant,

    /// <summary>Diplomatic envoy or liaison.</summary>
    Envoy,
}

/// <summary>Kind of service offered by a faction or guild.</summary>
public enum FactionServiceKind
{
    /// <summary>Skill, tool, or combat training.</summary>
    Training,

    /// <summary>Specialized vendor stock or requisitions.</summary>
    Vendor,

    /// <summary>Item crafting or repair.</summary>
    Crafting,

    /// <summary>Safe lodging and rest.</summary>
    SafeRest,

    /// <summary>Guild contracts and job postings.</summary>
    ContractBoard,

    /// <summary>Medical or clerical healing.</summary>
    Healing,

    /// <summary>Arcane identification of magic items.</summary>
    Identify,

    /// <summary>Bounty postings and turn-ins.</summary>
    BountyBoard,

    /// <summary>Custom mod-defined service.</summary>
    Custom,
}

/// <summary>How a quest hooks into a faction's progression or standing.</summary>
public enum FactionQuestHookType
{
    /// <summary>Trial or initiation quest to join the faction.</summary>
    Initiation,

    /// <summary>Promotion quest to advance to a higher rank.</summary>
    Promotion,

    /// <summary>Repeatable or one-off faction contract.</summary>
    Contract,

    /// <summary>Quest gated by faction reputation standing.</summary>
    Standing,

    /// <summary>Major political or regional crisis quest.</summary>
    Crisis,
}

/// <summary>Political relationship between two factions.</summary>
public enum FactionRelationType
{
    /// <summary>Formal alliance.</summary>
    Ally,

    /// <summary>Cordial and cooperative.</summary>
    Friendly,

    /// <summary>Neither friendly nor hostile.</summary>
    Neutral,

    /// <summary>Strained or distrustful.</summary>
    Unfriendly,

    /// <summary>Openly antagonistic.</summary>
    Hostile,

    /// <summary>Direct institutional rivalry.</summary>
    Rival,

    /// <summary>Subordinate vassal to an overlord faction.</summary>
    Vassal,

    /// <summary>Sovereign overlord of a vassal faction.</summary>
    Overlord,

    /// <summary>Active state of war.</summary>
    AtWar,
}

/// <summary>Filter controlling which reputation deltas propagate along a relation edge.</summary>
public enum FactionPropagationFilter
{
    /// <summary>Propagate both positive and negative deltas.</summary>
    All,

    /// <summary>Propagate only positive deltas.</summary>
    PositiveOnly,

    /// <summary>Propagate only negative deltas.</summary>
    NegativeOnly,

    /// <summary>Do not propagate reputation deltas.</summary>
    None,
}

/// <summary>Scope of characters affected by a reputation deed.</summary>
public enum FactionDeedScope
{
    /// <summary>Only the acting character.</summary>
    Actor,

    /// <summary>Active party members.</summary>
    Party,

    /// <summary>Nearby witnesses or observers.</summary>
    Witnesses,

    /// <summary>Residents of the settlement or region.</summary>
    RegionResidents,
}

/// <summary>Visibility and knowledge-propagation mode for a deed.</summary>
public enum FactionDeedVisibilityMode
{
    /// <summary>Immediately public knowledge.</summary>
    Public,

    /// <summary>Only affects factions when witnessed.</summary>
    Witnessed,

    /// <summary>Hidden unless uncovered via evidence.</summary>
    Secret,

    /// <summary>Reported back through faction channels.</summary>
    FactionReported,

    /// <summary>Spreads via rumor after a configured delay.</summary>
    Rumor,
}

/// <summary>Attribution mode describing how the actor's identity is known for a deed.</summary>
public enum FactionDeedAttributionMode
{
    /// <summary>Actor identity is known.</summary>
    Known,

    /// <summary>Actor is disguised and not directly attributed.</summary>
    Disguised,

    /// <summary>Deed is unattributed.</summary>
    Unattributed,
}

/// <summary>Named reputation tier within a faction's numeric reputation scale.</summary>
public sealed record FactionReputationTierDefinition(
    string Id,
    string Name,
    int MinValue,
    int MaxValue,
    NpcAttitude AttitudeMapping,
    string? NameKey = null,
    string? Title = null,
    string? TitleKey = null,
    int PriceModifierPercent = 0,
    FactionGuardResponse GuardResponse = FactionGuardResponse.Normal,
    bool VendorAccess = true,
    bool TrainingAccess = true,
    bool QuestAccess = true,
    IReadOnlyList<string>? Benefits = null,
    IReadOnlyList<string>? Consequences = null);

/// <summary>Numeric reputation scale and ordered tiers for a faction.</summary>
public sealed record FactionReputationScaleDefinition(
    int MinValue,
    int MaxValue,
    int DefaultValue,
    IReadOnlyList<FactionReputationTierDefinition> Tiers,
    int? StartingValue = null);

/// <summary>Eligibility prerequisites required to join a faction or guild.</summary>
public sealed record FactionMembershipEligibilityDefinition(
    int? MinLevel = null,
    IReadOnlyList<string>? AllowedClassIds = null,
    IReadOnlyList<string>? AllowedSpeciesIds = null,
    IReadOnlyList<string>? RequiredSkillIds = null,
    IReadOnlyList<string>? RequiredToolIds = null,
    IReadOnlyList<string>? RequiredFeatIds = null,
    string? MinReputationTierId = null,
    IReadOnlyList<string>? RequiredQuestIds = null,
    ConditionExpression? Condition = null);

/// <summary>Recurring dues policy for faction membership.</summary>
public sealed record FactionDuesDefinition(
    int AmountCopper,
    int IntervalDays,
    int GracePeriodDays = 0,
    int MissedDuesPenaltyReputation = 0,
    int? ExpelAfterMissedIntervals = null);

/// <summary>Membership obligation or code of conduct rule.</summary>
public sealed record FactionObligationDefinition(
    string Id,
    string Name,
    string Description,
    string? DescriptionKey = null,
    int ViolationPenaltyReputation = 0,
    bool CausesExpulsion = false);

/// <summary>Privileges unlocked by reaching a faction rank.</summary>
public sealed record FactionRankPrivilegesDefinition(
    int DiscountPercent = 0,
    int TrainingDiscountPercent = 0,
    int StipendCopperPerInterval = 0,
    IReadOnlyList<string>? UnlockedServiceIds = null,
    IReadOnlyList<string>? UnlockedHallIds = null,
    IReadOnlyList<string>? GrantedItemIds = null,
    IReadOnlyList<string>? GrantedSpellIds = null,
    IReadOnlyList<string>? GrantedTags = null);

/// <summary>Single rung in a faction's rank ladder.</summary>
public sealed record FactionRankDefinition(
    string Id,
    string Name,
    int Order,
    int MinReputation,
    string? NameKey = null,
    string? Title = null,
    string? TitleKey = null,
    string? MinReputationTierId = null,
    int PromotionFeeCopper = 0,
    IReadOnlyList<string>? RequiredQuestIds = null,
    ConditionExpression? PromotionCondition = null,
    int? DemotionReputationThreshold = null,
    FactionRankPrivilegesDefinition? Privileges = null);

/// <summary>Membership, rank ladder, dues, obligations, and leave/expulsion model.</summary>
public sealed record FactionMembershipDefinition(
    bool Joinable,
    IReadOnlyList<FactionRankDefinition> Ranks,
    bool RequiresInvitation = false,
    int InitiationFeeCopper = 0,
    FactionMembershipEligibilityDefinition? Eligibility = null,
    IReadOnlyList<string>? ExclusiveWithFactionIds = null,
    FactionDuesDefinition? Dues = null,
    IReadOnlyList<FactionObligationDefinition>? Obligations = null,
    IReadOnlyList<EffectAction>? LeaveEffects = null,
    IReadOnlyList<EffectAction>? ExpulsionEffects = null);

/// <summary>Physical hall, chapterhouse, or headquarters belonging to a faction.</summary>
public sealed record FactionHallDefinition(
    string Id,
    string Name,
    string? NameKey = null,
    string? SceneId = null,
    string? RegionId = null,
    string? MinRankId = null,
    string? MinReputationTierId = null,
    ConditionExpression? AccessCondition = null,
    IReadOnlyList<string>? Tags = null);

/// <summary>NPC role assignment within a faction.</summary>
public sealed record FactionNpcRoleDefinition(
    string NpcId,
    FactionNpcRoleKind Role,
    string? NpcTemplateId = null,
    string? HallId = null,
    string? DialogueId = null,
    IReadOnlyList<string>? AvailabilityTags = null);

/// <summary>Service offered by a faction or guild (training, vendor, rest, contracts, etc.).</summary>
public sealed record FactionServiceDefinition(
    string Id,
    string Name,
    FactionServiceKind Kind,
    int BaseCostCopper,
    string? NameKey = null,
    string? Description = null,
    string? DescriptionKey = null,
    bool RequiresMembership = false,
    string? MinRankId = null,
    string? MinReputationTierId = null,
    string? HallId = null,
    string? ProviderNpcId = null,
    ConditionExpression? Condition = null,
    IReadOnlyList<string>? OfferedItemIds = null,
    IReadOnlyList<string>? OfferedSpellIds = null,
    IReadOnlyList<string>? TrainableSkillIds = null);

/// <summary>Quest hook associating a quest with a faction's standing or rank ladder.</summary>
public sealed record FactionQuestHookDefinition(
    string QuestId,
    FactionQuestHookType HookType,
    bool RequiresMembership = false,
    string? MinRankId = null,
    string? MinReputationTierId = null);

/// <summary>Directed political relation and reputation propagation edge to another faction.</summary>
public sealed record FactionRelationDefinition(
    string TargetFactionId,
    FactionRelationType RelationType,
    double PropagationCoefficient,
    bool Symmetric = false,
    int MaxPropagationDepth = 1,
    FactionPropagationFilter PropagationFilter = FactionPropagationFilter.All,
    bool MutuallyExclusiveMembership = false,
    ConditionExpression? RelationChangeCondition = null);

/// <summary>Structured deed or reputation-change template and trigger.</summary>
public sealed record FactionDeedDefinition(
    string Id,
    string Name,
    int ReputationDelta,
    FactionDeedScope Scope,
    FactionDeedVisibilityMode VisibilityMode,
    FactionDeedAttributionMode AttributionMode,
    string? NameKey = null,
    string? Description = null,
    string? DescriptionKey = null,
    int RumorDelayMinutes = 0,
    string? TriggerEventKey = null,
    ConditionExpression? Condition = null,
    IReadOnlyList<EffectAction>? OnAppliedEffects = null);

/// <summary>Save migration record for renamed faction, rank, or tier identifiers.</summary>
public sealed record FactionMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string>? FactionIdRemaps = null,
    IReadOnlyDictionary<string, string>? RankIdRemaps = null,
    IReadOnlyDictionary<string, string>? TierIdRemaps = null);

/// <summary>Complete structured definition of a faction, guild, town, or organization.</summary>
public sealed record FactionDefinition(
    string Id,
    string Name,
    string Description,
    FactionCategory Category,
    FactionReputationScaleDefinition ReputationScale,
    string? NameKey = null,
    string? DescriptionKey = null,
    IReadOnlyList<string>? Tags = null,
    int Version = 1,
    FactionMembershipDefinition? Membership = null,
    IReadOnlyList<FactionHallDefinition>? Halls = null,
    IReadOnlyList<FactionNpcRoleDefinition>? NpcRoles = null,
    IReadOnlyList<FactionServiceDefinition>? Services = null,
    IReadOnlyList<FactionQuestHookDefinition>? QuestHooks = null,
    IReadOnlyList<FactionRelationDefinition>? Relations = null,
    IReadOnlyList<string>? ControlledRegionIds = null,
    IReadOnlyList<string>? OwnershipTags = null,
    IReadOnlyList<FactionDeedDefinition>? Deeds = null,
    IReadOnlyList<FactionMigrationDefinition>? Migrations = null) : ContentDefinition(Id, Name, Description);


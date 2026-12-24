// <copyright file="CivicsArchetypeContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

/// <summary>Target kind matched by a soft archetype affinity weight multiplier.</summary>
public enum ArchetypeTargetKind
{
    /// <summary>Match a faction archetype id.</summary>
    FactionArchetype,

    /// <summary>Match a faction category name.</summary>
    FactionCategory,

    /// <summary>Match a faction tag.</summary>
    FactionTag,

    /// <summary>Match a jurisdiction archetype id.</summary>
    JurisdictionArchetype,

    /// <summary>Match a jurisdiction tag.</summary>
    JurisdictionTag,

    /// <summary>Match an economy archetype id.</summary>
    EconomyArchetype,
}

/// <summary>Soft weight multiplier applied when another selected archetype matches a target.</summary>
/// <param name="TargetKind">Context facet being matched.</param>
/// <param name="TargetValue">Target id, category name, or tag (case-insensitive).</param>
/// <param name="WeightMultiplier">Multiplier applied to the candidate archetype weight.</param>
public sealed record ArchetypeAffinity(
    ArchetypeTargetKind TargetKind,
    string TargetValue,
    double WeightMultiplier = 1.0);

/// <summary>Weighted preference for a relation stance against another faction category or archetype.</summary>
/// <param name="RelationType">Preferred relation type.</param>
/// <param name="Weight">Relative weight among matching preferences.</param>
/// <param name="TargetCategory">Optional target faction category filter.</param>
/// <param name="TargetArchetypeId">Optional target faction archetype id filter.</param>
public sealed record FactionRelationPreference(
    FactionRelationType RelationType,
    int Weight = 10,
    FactionCategory? TargetCategory = null,
    string? TargetArchetypeId = null);

/// <summary>Reusable procedural faction archetype; selected as a subset per world and instantiated into a <see cref="FactionDefinition"/>.</summary>
public sealed record FactionArchetypeDefinition(
    string Id,
    string Name,
    string Description,
    FactionCategory Category,
    string Alignment,
    FactionReputationScaleDefinition ReputationScale,
    int Weight = 10,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? ThemeTags = null,
    IReadOnlyList<string>? AnyBiomeIds = null,
    IReadOnlyList<int>? EligibleSettlementTiers = null,
    IReadOnlyList<string>? RequiredArchetypeIds = null,
    IReadOnlyList<string>? ExcludedArchetypeIds = null,
    string? NameTableId = null,
    IReadOnlyList<FactionRelationPreference>? RelationPreferences = null,
    IReadOnlyList<ArchetypeAffinity>? Affinities = null,
    bool IsFallback = false,
    int Version = 1)
    : ContentDefinition(Id, Name, Description);

/// <summary>Per-category/severity legal policy override applied when synthesizing a jurisdiction's legal code.</summary>
/// <param name="Category">Optional crime category filter.</param>
/// <param name="Severity">Optional crime severity filter.</param>
/// <param name="LegalStatus">Enforcement status assigned to matching crimes.</param>
/// <param name="BountyMultiplier">Optional multiplier applied to the crime's base bounty.</param>
/// <param name="HeatMultiplier">Optional multiplier applied to the crime's base heat.</param>
/// <param name="JailHoursMultiplier">Optional multiplier applied to the crime's base jail hours.</param>
/// <param name="AllowBail">Optional bail availability override.</param>
/// <param name="BailMultiplier">Optional bail multiplier override.</param>
/// <param name="RequiresTrial">Optional trial requirement override.</param>
public sealed record CrimePolicyRule(
    CrimeCategory? Category,
    CrimeSeverity? Severity,
    LawEnforcementStatus LegalStatus,
    double? BountyMultiplier = null,
    double? HeatMultiplier = null,
    double? JailHoursMultiplier = null,
    bool? AllowBail = null,
    double? BailMultiplier = null,
    bool? RequiresTrial = null);

/// <summary>Authority/guard template instantiated into a generated settlement jurisdiction.</summary>
/// <param name="Id">Template id suffix.</param>
/// <param name="Name">Authority display name.</param>
/// <param name="Role">Authority behavioral role.</param>
/// <param name="MonsterTemplateId">Preferred base monster template id.</param>
/// <param name="FallbackMonsterTemplateIds">Fallback monster template ids if preferred is absent.</param>
/// <param name="PreferNonlethalCapture">Whether authorities prefer nonlethal capture.</param>
/// <param name="Corruptible">Whether authorities accept bribes.</param>
/// <param name="BribeDc">Bribe difficulty class.</param>
/// <param name="AlertEscalationMinutes">Minutes until alert escalation.</param>
/// <param name="BackupCount">Backup responder count.</param>
public sealed record JurisdictionAuthorityTemplate(
    string Id,
    string Name,
    AuthorityRole Role,
    string? MonsterTemplateId = null,
    IReadOnlyList<string>? FallbackMonsterTemplateIds = null,
    bool PreferNonlethalCapture = true,
    bool Corruptible = false,
    int BribeDc = 15,
    int AlertEscalationMinutes = 10,
    int BackupCount = 2);

/// <summary>Reusable procedural jurisdiction archetype selected per settlement and synthesized into a <see cref="JurisdictionDefinition"/>.</summary>
public sealed record JurisdictionArchetypeDefinition(
    string Id,
    string Name,
    string Description,
    WantedScaleDefinition WantedScale,
    CrimeDecayPolicyDefinition DecayPolicy,
    WitnessReportingPolicyDefinition WitnessRules,
    TrialProcedureDefinition TrialProcedure,
    IReadOnlyList<CrimePolicyRule>? LawPolicy = null,
    int Weight = 10,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? ThemeTags = null,
    IReadOnlyList<string>? AnyBiomeIds = null,
    IReadOnlyList<int>? EligibleSettlementTiers = null,
    IReadOnlyList<FactionCategory>? EligibleFactionCategories = null,
    IReadOnlyList<FactionCategory>? ExcludedFactionCategories = null,
    IReadOnlyList<string>? EligibleFactionTags = null,
    IReadOnlyList<string>? EligibleFactionArchetypeIds = null,
    IReadOnlyList<string>? ExcludedFactionArchetypeIds = null,
    string? NamePattern = null,
    LawEnforcementStatus DefaultLegalStatus = LawEnforcementStatus.Illegal,
    double BountyMultiplier = 1.0,
    double HeatMultiplier = 1.0,
    double JailHoursMultiplier = 1.0,
    bool DefaultAllowBail = true,
    double DefaultBailMultiplier = 1.5,
    bool DefaultRequiresTrial = false,
    IReadOnlyList<JurisdictionAuthorityTemplate>? Authorities = null,
    IReadOnlyList<ContrabandRuleDefinition>? ContrabandRules = null,
    IReadOnlyList<ArchetypeAffinity>? Affinities = null,
    bool IsFallback = false,
    int Version = 1)
    : ContentDefinition(Id, Name, Description);

/// <summary>Typed deltas applied over a base <see cref="EconomyPolicyDefinition"/> when synthesizing a settlement economy.</summary>
public sealed record EconomySettingsDelta(
    bool? HagglingEnabled = null,
    bool? FiniteMerchantWealth = null,
    double? BuyPriceMultiplier = null,
    double? EquipmentSellFraction = null,
    double? ValuablesSellFraction = null,
    double? MagicItemSellFraction = null,
    double? MinPriceMultiplier = null,
    double? MaxPriceMultiplier = null,
    bool? EnforceContrabandConfiscation = null,
    bool? AllowFenceLaundering = null,
    EconomyRoundingMode? RoundingMode = null,
    double? SpellcastingCostMultiplier = null,
    int? MaxSpellLevel = null,
    double? RestockIntervalHoursMultiplier = null,
    int? ServiceTierShift = null);

/// <summary>Reusable procedural economy archetype selected per settlement and synthesized into an <see cref="EconomyPolicyDefinition"/>.</summary>
public sealed record EconomyArchetypeDefinition(
    string Id,
    string Name,
    string Description,
    string? BasePolicyId = null,
    EconomySettingsDelta? Settings = null,
    int Weight = 10,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? ThemeTags = null,
    IReadOnlyList<string>? AnyBiomeIds = null,
    IReadOnlyList<int>? EligibleSettlementTiers = null,
    IReadOnlyList<FactionCategory>? EligibleFactionCategories = null,
    IReadOnlyList<FactionCategory>? ExcludedFactionCategories = null,
    IReadOnlyList<string>? EligibleFactionTags = null,
    IReadOnlyList<string>? EligibleJurisdictionArchetypeIds = null,
    IReadOnlyList<string>? ExcludedJurisdictionArchetypeIds = null,
    IReadOnlyList<string>? EligibleJurisdictionTags = null,
    IReadOnlyList<ReputationPriceModifierDefinition>? ReputationPriceModifiers = null,
    IReadOnlyList<AttitudePriceModifierDefinition>? AttitudePriceModifiers = null,
    IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers = null,
    IReadOnlyList<ArchetypeAffinity>? Affinities = null,
    bool IsFallback = false,
    int Version = 1)
    : ContentDefinition(Id, Name, Description);

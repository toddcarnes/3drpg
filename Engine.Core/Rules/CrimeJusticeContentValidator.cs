// <copyright file="CrimeJusticeContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>
/// Pure content validator for Crime, Justice &amp; Law structured content:
/// crime definitions, aggravators, justifications, repeat-offense rules, penalties,
/// jurisdictions, wanted scales, decay/forgiveness policies, legal codes, contraband,
/// property zones, witness/reporting rules, authority templates, prisons, trial procedures,
/// inter-jurisdiction agreements, and migrations.
/// Shared by Engine.Core tests, ContentPipeline, and ModTool.
/// </summary>
public static class CrimeJusticeContentValidator
{
    /// <summary>
    /// Validates all <see cref="CrimeDefinition"/> and <see cref="JurisdictionDefinition"/> entries in <paramref name="content"/>.
    /// </summary>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Empty list when valid; otherwise all discovered validation errors.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        if (content.Crimes.Count == 0 && content.Jurisdictions.Count == 0)
        {
            return errors;
        }

        var worldIndex = DialogueQuestContentValidator.CreateWorldIndexForExternalValidation(content);
        var allFactionIds = new HashSet<string>(worldIndex.Factions.Keys, StringComparer.Ordinal);
        foreach (var faction in content.Factions.Values)
        {
            allFactionIds.Add(faction.Id);
        }

        ValidateCrimes(content, worldIndex, errors);
        ValidateJurisdictions(content, worldIndex, allFactionIds, errors);
        return errors;
    }

    /// <summary>
    /// Resolves a possibly legacy crime id through declared migration remaps across all loaded crimes and jurisdictions.
    /// </summary>
    /// <param name="crimeId">Original or current crime id.</param>
    /// <param name="crimes">Loaded crime definitions.</param>
    /// <param name="jurisdictions">Optional loaded jurisdiction definitions.</param>
    /// <returns>Canonical remapped crime id.</returns>
    public static string ResolveMigratedCrimeId(
        string crimeId,
        IEnumerable<CrimeDefinition> crimes,
        IEnumerable<JurisdictionDefinition>? jurisdictions = null)
    {
        ArgumentNullException.ThrowIfNull(crimeId);
        ArgumentNullException.ThrowIfNull(crimes);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var crime in crimes)
        {
            if (crime.Migrations is null)
            {
                continue;
            }

            foreach (var migration in crime.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.CrimeIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.CrimeIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        if (jurisdictions is not null)
        {
            foreach (var jurisdiction in jurisdictions)
            {
                if (jurisdiction.Migrations is null)
                {
                    continue;
                }

                foreach (var migration in jurisdiction.Migrations.OrderBy(m => m.FromVersion))
                {
                    if (migration.CrimeIdRemaps is null)
                    {
                        continue;
                    }

                    foreach (var kvp in migration.CrimeIdRemaps)
                    {
                        remaps[kvp.Key] = kvp.Value;
                    }
                }
            }
        }

        return FollowRemapChain(crimeId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy jurisdiction id through declared migration remaps across all loaded jurisdictions.
    /// </summary>
    /// <param name="jurisdictionId">Original or current jurisdiction id.</param>
    /// <param name="jurisdictions">Loaded jurisdiction definitions.</param>
    /// <returns>Canonical remapped jurisdiction id.</returns>
    public static string ResolveMigratedJurisdictionId(
        string jurisdictionId,
        IEnumerable<JurisdictionDefinition> jurisdictions)
    {
        ArgumentNullException.ThrowIfNull(jurisdictionId);
        ArgumentNullException.ThrowIfNull(jurisdictions);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var jurisdiction in jurisdictions)
        {
            if (jurisdiction.Migrations is null)
            {
                continue;
            }

            foreach (var migration in jurisdiction.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.JurisdictionIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.JurisdictionIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return FollowRemapChain(jurisdictionId, remaps);
    }

    private static void ValidateCrimes(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        foreach (var kvp in content.Crimes)
        {
            var crime = kvp.Value;
            var prefix = $"Crimes/{kvp.Key}";

            if (!string.Equals(kvp.Key, crime.Id, StringComparison.Ordinal))
            {
                errors.Add($"{prefix}: crime id '{crime.Id}' does not match dictionary key '{kvp.Key}'.");
            }

            if (crime.Version < 1)
            {
                errors.Add($"{prefix}: version must be >= 1.");
            }

            if (crime.BaseBountyCopper < 0)
            {
                errors.Add($"{prefix}: baseBountyCopper must be >= 0.");
            }

            if (crime.BaseHeat < 0)
            {
                errors.Add($"{prefix}: baseHeat must be >= 0.");
            }

            if (crime.BaseReputationPenalty > 0)
            {
                errors.Add($"{prefix}: baseReputationPenalty must be <= 0.");
            }

            if (crime.BaseJailHours < 0)
            {
                errors.Add($"{prefix}: baseJailHours must be >= 0.");
            }

            if (crime.MinWitnessCount < 0)
            {
                errors.Add($"{prefix}: minWitnessCount must be >= 0.");
            }

            if (crime.RequiresWitness && crime.MinWitnessCount < 1)
            {
                errors.Add($"{prefix}: requiresWitness is true so minWitnessCount must be >= 1.");
            }

            if (crime.MinEvidenceWeight < 0)
            {
                errors.Add($"{prefix}: minEvidenceWeight must be >= 0.");
            }

            ValidateLocalizationKey(crime.NameKey, $"{prefix}.nameKey", worldIndex, errors);
            ValidateLocalizationKey(crime.DescriptionKey, $"{prefix}.descriptionKey", worldIndex, errors);

            if (!string.IsNullOrWhiteSpace(crime.NonlethalAlternativeCrimeId))
            {
                if (string.Equals(crime.NonlethalAlternativeCrimeId, crime.Id, StringComparison.Ordinal))
                {
                    errors.Add($"{prefix}: nonlethalAlternativeCrimeId cannot reference itself ('{crime.Id}').");
                }
                else if (!content.Crimes.ContainsKey(crime.NonlethalAlternativeCrimeId))
                {
                    errors.Add($"{prefix}: nonlethalAlternativeCrimeId references unknown crime '{crime.NonlethalAlternativeCrimeId}'.");
                }
            }

            if (crime.Aggravators is not null)
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var agg in crime.Aggravators)
                {
                    var aggPath = $"{prefix}.aggravators[{agg.Id}]";
                    if (!ids.Add(agg.Id))
                    {
                        errors.Add($"{prefix}.aggravators: duplicate aggravator id '{agg.Id}'.");
                    }

                    if (double.IsNaN(agg.BountyMultiplier) || double.IsInfinity(agg.BountyMultiplier) || agg.BountyMultiplier < 1.0 || agg.BountyMultiplier > 10.0)
                    {
                        errors.Add($"{aggPath}: bountyMultiplier ({agg.BountyMultiplier}) must be within [1.0, 10.0].");
                    }

                    if (agg.HeatBonus < 0)
                    {
                        errors.Add($"{aggPath}: heatBonus must be >= 0.");
                    }

                    if (agg.SeveritySteps < 0 || agg.SeveritySteps > 3)
                    {
                        errors.Add($"{aggPath}: severitySteps ({agg.SeveritySteps}) must be within [0, 3].");
                    }

                    if (agg.Condition is not null)
                    {
                        DialogueQuestContentValidator.ValidateEmbeddedCondition(agg.Condition, $"{aggPath}.condition", content, worldIndex, errors);
                    }
                }
            }

            if (crime.Justifications is not null)
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var just in crime.Justifications)
                {
                    var justPath = $"{prefix}.justifications[{just.Id}]";
                    if (!ids.Add(just.Id))
                    {
                        errors.Add($"{prefix}.justifications: duplicate justification id '{just.Id}'.");
                    }

                    if (just.SeverityReductionSteps < 0 || just.SeverityReductionSteps > 3)
                    {
                        errors.Add($"{justPath}: severityReductionSteps ({just.SeverityReductionSteps}) must be within [0, 3].");
                    }

                    if (double.IsNaN(just.BountyMultiplier) || double.IsInfinity(just.BountyMultiplier) || just.BountyMultiplier < 0.0 || just.BountyMultiplier > 1.0)
                    {
                        errors.Add($"{justPath}: bountyMultiplier ({just.BountyMultiplier}) must be within [0.0, 1.0].");
                    }

                    if (just.Condition is not null)
                    {
                        DialogueQuestContentValidator.ValidateEmbeddedCondition(just.Condition, $"{justPath}.condition", content, worldIndex, errors);
                    }
                }
            }

            if (crime.RepeatOffense is { } repeat)
            {
                var repPath = $"{prefix}.repeatOffense";
                if (repeat.LookbackDays < 1)
                {
                    errors.Add($"{repPath}: lookbackDays must be >= 1.");
                }

                if (repeat.MaxStacks < 1 || repeat.MaxStacks > 20)
                {
                    errors.Add($"{repPath}: maxStacks ({repeat.MaxStacks}) must be within [1, 20].");
                }

                if (repeat.BountyEscalationPercentPerStack < 0 || repeat.BountyEscalationPercentPerStack > 500)
                {
                    errors.Add($"{repPath}: bountyEscalationPercentPerStack ({repeat.BountyEscalationPercentPerStack}) must be within [0, 500].");
                }

                if (repeat.HeatBonusPerStack < 0)
                {
                    errors.Add($"{repPath}: heatBonusPerStack must be >= 0.");
                }

                if (repeat.SeverityEscalationAfterStacks is { } sevStacks && (sevStacks < 1 || sevStacks > repeat.MaxStacks))
                {
                    errors.Add($"{repPath}: severityEscalationAfterStacks ({sevStacks}) must be within [1, {repeat.MaxStacks}].");
                }
            }

            ValidatePenalties(crime.DefaultPenalties, $"{prefix}.defaultPenalties", content, worldIndex, errors);

            if (crime.Hooks is { } hooks)
            {
                var hookPath = $"{prefix}.hooks";
                if (!string.IsNullOrWhiteSpace(hooks.DialogueId) && !content.Dialogues.ContainsKey(hooks.DialogueId))
                {
                    errors.Add($"{hookPath}: references unknown dialogue '{hooks.DialogueId}'.");
                }

                if (!string.IsNullOrWhiteSpace(hooks.QuestId) && !content.Quests.ContainsKey(hooks.QuestId))
                {
                    errors.Add($"{hookPath}: references unknown quest '{hooks.QuestId}'.");
                }

                ValidateLocalizationKey(hooks.NoticeKey, $"{hookPath}.noticeKey", worldIndex, errors);
            }

            if (crime.Migrations is not null)
            {
                for (var i = 0; i < crime.Migrations.Count; i++)
                {
                    var mig = crime.Migrations[i];
                    var migPath = $"{prefix}.migrations[{i}]";
                    ValidateMigrationVersions(mig.FromVersion, mig.ToVersion, migPath, errors);
                    ValidateRemapDictionary(mig.CrimeIdRemaps, $"{migPath}.crimeIdRemaps", errors);
                }
            }
        }
    }

    private static void ValidatePenalties(
        CrimePenaltyDefinition penalties,
        string path,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (penalties.FineCopper < 0)
        {
            errors.Add($"{path}: fineCopper must be >= 0.");
        }

        if (penalties.JailHours < 0)
        {
            errors.Add($"{path}: jailHours must be >= 0.");
        }

        if (double.IsNaN(penalties.RestitutionMultiplier) || double.IsInfinity(penalties.RestitutionMultiplier) || penalties.RestitutionMultiplier < 0.0 || penalties.RestitutionMultiplier > 5.0)
        {
            errors.Add($"{path}: restitutionMultiplier ({penalties.RestitutionMultiplier}) must be within [0.0, 5.0].");
        }

        if (penalties.CommunityServiceHours < 0)
        {
            errors.Add($"{path}: communityServiceHours must be >= 0.");
        }

        if (penalties.ExileDays < 0)
        {
            errors.Add($"{path}: exileDays must be >= 0.");
        }

        if (penalties.ReputationPenalty > 0)
        {
            errors.Add($"{path}: reputationPenalty must be <= 0.");
        }

        if (penalties.OnConvictionEffects is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedEffects(penalties.OnConvictionEffects, $"{path}.onConvictionEffects", content, worldIndex, errors);
        }
    }

    private static void ValidateJurisdictions(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        foreach (var kvp in content.Jurisdictions)
        {
            var jurisdiction = kvp.Value;
            var prefix = $"Jurisdictions/{kvp.Key}";

            if (!string.Equals(kvp.Key, jurisdiction.Id, StringComparison.Ordinal))
            {
                errors.Add($"{prefix}: jurisdiction id '{jurisdiction.Id}' does not match dictionary key '{kvp.Key}'.");
            }

            if (jurisdiction.Version < 1)
            {
                errors.Add($"{prefix}: version must be >= 1.");
            }

            ValidateLocalizationKey(jurisdiction.NameKey, $"{prefix}.nameKey", worldIndex, errors);
            ValidateLocalizationKey(jurisdiction.DescriptionKey, $"{prefix}.descriptionKey", worldIndex, errors);

            if (!allFactionIds.Contains(jurisdiction.ControllingFactionId))
            {
                errors.Add($"{prefix}: controllingFactionId references unknown faction '{jurisdiction.ControllingFactionId}'.");
            }

            if (jurisdiction.RegionIds is not null)
            {
                foreach (var regionId in jurisdiction.RegionIds)
                {
                    if (!worldIndex.Regions.ContainsKey(regionId))
                    {
                        errors.Add($"{prefix}.regionIds: references unknown region '{regionId}'.");
                    }
                }
            }

            if (jurisdiction.SceneIds is not null)
            {
                foreach (var sceneId in jurisdiction.SceneIds)
                {
                    if (!content.Scenes.ContainsKey(sceneId))
                    {
                        errors.Add($"{prefix}.sceneIds: references unknown scene '{sceneId}'.");
                    }
                }
            }

            var tierIds = ValidateWantedScale(jurisdiction.WantedScale, $"{prefix}.wantedScale", worldIndex, errors);
            ValidateDecayPolicy(jurisdiction.DecayPolicy, $"{prefix}.decayPolicy", errors);
            ValidateLegalCode(jurisdiction.LegalCode, $"{prefix}.legalCode", content, worldIndex, errors);
            ValidateContrabandRules(jurisdiction.ContrabandRules, $"{prefix}.contrabandRules", content, worldIndex, errors);
            ValidatePropertyZones(jurisdiction.PropertyZones, $"{prefix}.propertyZones", content, worldIndex, allFactionIds, errors);
            ValidateWitnessRules(jurisdiction.WitnessRules, $"{prefix}.witnessRules", errors);
            ValidateAuthorities(jurisdiction.Authorities, $"{prefix}.authorities", content, worldIndex, errors);
            ValidatePrisons(jurisdiction.Prisons, $"{prefix}.prisons", content, worldIndex, errors);
            ValidateTrialProcedure(jurisdiction.TrialProcedure, $"{prefix}.trialProcedure", content, worldIndex, errors);
            ValidateAgreements(jurisdiction, prefix, content, worldIndex, errors);
            ValidateQuestHooks(jurisdiction.QuestHooks, $"{prefix}.questHooks", tierIds, content, errors);

            if (jurisdiction.Migrations is not null)
            {
                for (var i = 0; i < jurisdiction.Migrations.Count; i++)
                {
                    var mig = jurisdiction.Migrations[i];
                    var migPath = $"{prefix}.migrations[{i}]";
                    ValidateMigrationVersions(mig.FromVersion, mig.ToVersion, migPath, errors);
                    ValidateRemapDictionary(mig.JurisdictionIdRemaps, $"{migPath}.jurisdictionIdRemaps", errors);
                    ValidateRemapDictionary(mig.WantedTierIdRemaps, $"{migPath}.wantedTierIdRemaps", errors);
                    ValidateRemapDictionary(mig.CrimeIdRemaps, $"{migPath}.crimeIdRemaps", errors);
                }
            }
        }
    }

    private static HashSet<string> ValidateWantedScale(
        WantedScaleDefinition scale,
        string scalePath,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        var tierIds = new HashSet<string>(StringComparer.Ordinal);
        if (scale.MinHeat < 0)
        {
            errors.Add($"{scalePath}: minHeat ({scale.MinHeat}) must be >= 0.");
        }

        if (scale.MinHeat >= scale.MaxHeat)
        {
            errors.Add($"{scalePath}: minHeat ({scale.MinHeat}) must be less than maxHeat ({scale.MaxHeat}).");
        }

        if (scale.MaxCriminalHistory < 0)
        {
            errors.Add($"{scalePath}: maxCriminalHistory must be >= 0.");
        }

        if (scale.Tiers is null || scale.Tiers.Count == 0)
        {
            errors.Add($"{scalePath}: must define at least one wanted tier.");
            return tierIds;
        }

        foreach (var tier in scale.Tiers)
        {
            var tierPath = $"{scalePath}.tiers[{tier.Id}]";
            if (!tierIds.Add(tier.Id))
            {
                errors.Add($"{scalePath}: duplicate wanted tier id '{tier.Id}'.");
            }

            if (tier.MinHeat > tier.MaxHeat)
            {
                errors.Add($"{tierPath}: minHeat ({tier.MinHeat}) must be <= maxHeat ({tier.MaxHeat}).");
            }

            if (tier.MinHeat < scale.MinHeat || tier.MaxHeat > scale.MaxHeat)
            {
                errors.Add($"{tierPath}: range [{tier.MinHeat}, {tier.MaxHeat}] exceeds scale bounds [{scale.MinHeat}, {scale.MaxHeat}].");
            }

            if (tier.PriceModifierPercent < -50 || tier.PriceModifierPercent > 200)
            {
                errors.Add($"{tierPath}: priceModifierPercent ({tier.PriceModifierPercent}) must be within [-50, 200].");
            }

            ValidateLocalizationKey(tier.NameKey, $"{tierPath}.nameKey", worldIndex, errors);
            ValidateLocalizationKey(tier.NoticeKey, $"{tierPath}.noticeKey", worldIndex, errors);
        }

        var ordered = scale.Tiers.OrderBy(t => t.MinHeat).ThenBy(t => t.MaxHeat).ToList();
        if (ordered[0].MinHeat != scale.MinHeat)
        {
            errors.Add($"{scalePath}: lowest wanted tier '{ordered[0].Id}' starts at {ordered[0].MinHeat}, expected scale minHeat {scale.MinHeat}.");
        }

        for (var i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var curr = ordered[i];
            if (curr.MinHeat <= prev.MaxHeat)
            {
                errors.Add($"{scalePath}: wanted tier '{curr.Id}' [{curr.MinHeat}, {curr.MaxHeat}] overlaps tier '{prev.Id}' [{prev.MinHeat}, {prev.MaxHeat}].");
            }
            else if (curr.MinHeat != prev.MaxHeat + 1)
            {
                errors.Add($"{scalePath}: gap between wanted tier '{prev.Id}' (ends at {prev.MaxHeat}) and tier '{curr.Id}' (starts at {curr.MinHeat}).");
            }
        }

        if (ordered[^1].MaxHeat != scale.MaxHeat)
        {
            errors.Add($"{scalePath}: highest wanted tier '{ordered[^1].Id}' ends at {ordered[^1].MaxHeat}, expected scale maxHeat {scale.MaxHeat}.");
        }

        return tierIds;
    }

    private static void ValidateDecayPolicy(CrimeDecayPolicyDefinition policy, string path, List<string> errors)
    {
        if (policy.HeatDecayPerDay < 0)
        {
            errors.Add($"{path}: heatDecayPerDay must be >= 0.");
        }

        if (double.IsNaN(policy.OutOfRegionDecayMultiplier) || double.IsInfinity(policy.OutOfRegionDecayMultiplier) || policy.OutOfRegionDecayMultiplier < 1.0 || policy.OutOfRegionDecayMultiplier > 10.0)
        {
            errors.Add($"{path}: outOfRegionDecayMultiplier ({policy.OutOfRegionDecayMultiplier}) must be within [1.0, 10.0].");
        }

        if (policy.BountyDecayPerDayCopper < 0)
        {
            errors.Add($"{path}: bountyDecayPerDayCopper must be >= 0.");
        }

        if (policy.MinDaysBeforeDecay < 0)
        {
            errors.Add($"{path}: minDaysBeforeDecay must be >= 0.");
        }

        if (policy.WitnessMemoryFadeDays < 1)
        {
            errors.Add($"{path}: witnessMemoryFadeDays must be >= 1.");
        }

        if (policy.ColdCaseDays < 1)
        {
            errors.Add($"{path}: coldCaseDays must be >= 1.");
        }

        if (double.IsNaN(policy.BribeMultiplier) || double.IsInfinity(policy.BribeMultiplier) || policy.BribeMultiplier < 0.0 || policy.BribeMultiplier > 5.0)
        {
            errors.Add($"{path}: bribeMultiplier ({policy.BribeMultiplier}) must be within [0.0, 5.0].");
        }
    }

    private static void ValidateLegalCode(
        IReadOnlyList<JurisdictionLawEntryDefinition> legalCode,
        string path,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (legalCode is null || legalCode.Count == 0)
        {
            errors.Add($"{path}: legalCode must define at least one law entry.");
            return;
        }

        var seenCrimes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in legalCode)
        {
            var entryPath = $"{path}[{entry.CrimeId}]";
            if (!seenCrimes.Add(entry.CrimeId))
            {
                errors.Add($"{path}: duplicate legalCode entry for crime '{entry.CrimeId}'.");
            }

            if (!content.Crimes.ContainsKey(entry.CrimeId))
            {
                errors.Add($"{entryPath}: references unknown crime '{entry.CrimeId}'.");
            }

            if (entry.BountyOverrideCopper is { } bounty && bounty < 0)
            {
                errors.Add($"{entryPath}: bountyOverrideCopper must be >= 0.");
            }

            if (entry.HeatOverride is { } heat && heat < 0)
            {
                errors.Add($"{entryPath}: heatOverride must be >= 0.");
            }

            if (entry.JailHoursOverride is { } jail && jail < 0)
            {
                errors.Add($"{entryPath}: jailHoursOverride must be >= 0.");
            }

            if (double.IsNaN(entry.BailMultiplier) || double.IsInfinity(entry.BailMultiplier) || entry.BailMultiplier < 0.0 || entry.BailMultiplier > 10.0)
            {
                errors.Add($"{entryPath}: bailMultiplier ({entry.BailMultiplier}) must be within [0.0, 10.0].");
            }

            if (entry.Condition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(entry.Condition, $"{entryPath}.condition", content, worldIndex, errors);
            }
        }
    }

    private static void ValidateContrabandRules(
        IReadOnlyList<ContrabandRuleDefinition>? rules,
        string path,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (rules is null)
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            var rulePath = $"{path}[{rule.Id}]";
            if (!seenIds.Add(rule.Id))
            {
                errors.Add($"{path}: duplicate contraband rule id '{rule.Id}'.");
            }

            if (!content.Crimes.ContainsKey(rule.CrimeId))
            {
                errors.Add($"{rulePath}: references unknown crime '{rule.CrimeId}'.");
            }

            var hasItems = rule.ItemIds is { Count: > 0 };
            var hasTags = rule.ItemTags is { Count: > 0 };
            if (!hasItems && !hasTags)
            {
                errors.Add($"{rulePath}: contraband rule must specify at least one itemId or itemTag.");
            }

            if (rule.ItemIds is not null)
            {
                foreach (var itemId in rule.ItemIds)
                {
                    if (!content.Items.ContainsKey(itemId))
                    {
                        errors.Add($"{rulePath}.itemIds: references unknown item '{itemId}'.");
                    }
                }
            }

            if (rule.FenceMarkupPercent < -90 || rule.FenceMarkupPercent > 300)
            {
                errors.Add($"{rulePath}: fenceMarkupPercent ({rule.FenceMarkupPercent}) must be within [-90, 300].");
            }

            if (rule.PermitCondition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(rule.PermitCondition, $"{rulePath}.permitCondition", content, worldIndex, errors);
            }
        }
    }

    private static void ValidatePropertyZones(
        IReadOnlyList<PropertyZoneDefinition>? zones,
        string path,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        if (zones is null)
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var zone in zones)
        {
            var zonePath = $"{path}[{zone.Id}]";
            if (!seenIds.Add(zone.Id))
            {
                errors.Add($"{path}: duplicate property zone id '{zone.Id}'.");
            }

            if (!content.Scenes.ContainsKey(zone.SceneId))
            {
                errors.Add($"{zonePath}: references unknown scene '{zone.SceneId}'.");
            }

            if (!string.IsNullOrWhiteSpace(zone.OwnerFactionId) && !allFactionIds.Contains(zone.OwnerFactionId))
            {
                errors.Add($"{zonePath}: references unknown owner faction '{zone.OwnerFactionId}'.");
            }

            if (!string.IsNullOrWhiteSpace(zone.OwnerNpcId) && !worldIndex.Npcs.ContainsKey(zone.OwnerNpcId))
            {
                errors.Add($"{zonePath}: references unknown owner NPC '{zone.OwnerNpcId}'.");
            }

            if (!content.Crimes.ContainsKey(zone.TrespassCrimeId))
            {
                errors.Add($"{zonePath}: trespassCrimeId references unknown crime '{zone.TrespassCrimeId}'.");
            }

            if (!string.IsNullOrWhiteSpace(zone.TheftCrimeId) && !content.Crimes.ContainsKey(zone.TheftCrimeId))
            {
                errors.Add($"{zonePath}: theftCrimeId references unknown crime '{zone.TheftCrimeId}'.");
            }

            if (zone.AccessCondition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(zone.AccessCondition, $"{zonePath}.accessCondition", content, worldIndex, errors);
            }
        }
    }

    private static void ValidateWitnessRules(WitnessReportingPolicyDefinition rules, string path, List<string> errors)
    {
        if (rules.BasePerceptionRangeFeet < 5 || rules.BasePerceptionRangeFeet > 300)
        {
            errors.Add($"{path}: basePerceptionRangeFeet ({rules.BasePerceptionRangeFeet}) must be within [5, 300].");
        }

        if (rules.ShoutAlarmRangeFeet < 0 || rules.ShoutAlarmRangeFeet > 300)
        {
            errors.Add($"{path}: shoutAlarmRangeFeet ({rules.ShoutAlarmRangeFeet}) must be within [0, 300].");
        }

        if (rules.BaseReportDelayMinutes < 0)
        {
            errors.Add($"{path}: baseReportDelayMinutes must be >= 0.");
        }

        if (rules.RumorSpreadIntervalMinutes < 1)
        {
            errors.Add($"{path}: rumorSpreadIntervalMinutes must be >= 1.");
        }

        if (rules.MaxRumorHops < 0 || rules.MaxRumorHops > 10)
        {
            errors.Add($"{path}: maxRumorHops ({rules.MaxRumorHops}) must be within [0, 10].");
        }

        if (rules.MinConfidenceToReport < 0 || rules.MinConfidenceToReport > 100)
        {
            errors.Add($"{path}: minConfidenceToReport ({rules.MinConfidenceToReport}) must be within [0, 100].");
        }

        if (rules.EvidenceWeightThreshold < 1)
        {
            errors.Add($"{path}: evidenceWeightThreshold must be >= 1.");
        }

        if (rules.DisguiseDeceptionDc < 1 || rules.DisguiseDeceptionDc > 30)
        {
            errors.Add($"{path}: disguiseDeceptionDc ({rules.DisguiseDeceptionDc}) must be within [1, 30].");
        }

        if (rules.IntimidationSuppressDc < 1 || rules.IntimidationSuppressDc > 30)
        {
            errors.Add($"{path}: intimidationSuppressDc ({rules.IntimidationSuppressDc}) must be within [1, 30].");
        }
    }

    private static void ValidateAuthorities(
        IReadOnlyList<AuthorityGuardTemplateDefinition>? authorities,
        string path,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (authorities is null)
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var auth in authorities)
        {
            var authPath = $"{path}[{auth.Id}]";
            if (!seenIds.Add(auth.Id))
            {
                errors.Add($"{path}: duplicate authority template id '{auth.Id}'.");
            }

            if (auth.NpcIds is not null)
            {
                foreach (var npcId in auth.NpcIds)
                {
                    if (!worldIndex.Npcs.ContainsKey(npcId))
                    {
                        errors.Add($"{authPath}.npcIds: references unknown NPC '{npcId}'.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(auth.MonsterTemplateId) && !content.Monsters.ContainsKey(auth.MonsterTemplateId))
            {
                errors.Add($"{authPath}: references unknown monster template '{auth.MonsterTemplateId}'.");
            }

            if (auth.PatrolSceneIds is not null)
            {
                foreach (var sceneId in auth.PatrolSceneIds)
                {
                    if (!content.Scenes.ContainsKey(sceneId))
                    {
                        errors.Add($"{authPath}.patrolSceneIds: references unknown scene '{sceneId}'.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(auth.BribeSkillId) && !content.Skills.ContainsKey(auth.BribeSkillId))
            {
                errors.Add($"{authPath}: references unknown bribe skill '{auth.BribeSkillId}'.");
            }

            if (auth.BribeDc < 1 || auth.BribeDc > 30)
            {
                errors.Add($"{authPath}: bribeDc ({auth.BribeDc}) must be within [1, 30].");
            }

            if (auth.AlertEscalationMinutes < 1)
            {
                errors.Add($"{authPath}: alertEscalationMinutes must be >= 1.");
            }

            if (auth.BackupCount < 0 || auth.BackupCount > 20)
            {
                errors.Add($"{authPath}: backupCount ({auth.BackupCount}) must be within [0, 20].");
            }

            if (!string.IsNullOrWhiteSpace(auth.ConfrontationDialogueId) && !content.Dialogues.ContainsKey(auth.ConfrontationDialogueId))
            {
                errors.Add($"{authPath}: references unknown confrontation dialogue '{auth.ConfrontationDialogueId}'.");
            }
        }
    }

    private static void ValidatePrisons(
        IReadOnlyList<PrisonFacilityDefinition>? prisons,
        string path,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (prisons is null)
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var prison in prisons)
        {
            var prisonPath = $"{path}[{prison.Id}]";
            if (!seenIds.Add(prison.Id))
            {
                errors.Add($"{path}: duplicate prison facility id '{prison.Id}'.");
            }

            if (!content.Scenes.ContainsKey(prison.SceneId))
            {
                errors.Add($"{prisonPath}: references unknown scene '{prison.SceneId}'.");
            }

            if (!string.IsNullOrWhiteSpace(prison.WardenNpcId) && !worldIndex.Npcs.ContainsKey(prison.WardenNpcId))
            {
                errors.Add($"{prisonPath}: references unknown warden NPC '{prison.WardenNpcId}'.");
            }

            if (prison.Capacity < 1)
            {
                errors.Add($"{prisonPath}: capacity must be >= 1.");
            }

            if (prison.SecurityLevel < 1 || prison.SecurityLevel > 5)
            {
                errors.Add($"{prisonPath}: securityLevel ({prison.SecurityLevel}) must be within [1, 5].");
            }

            if (prison.EscapeLockDc < 1 || prison.EscapeLockDc > 30)
            {
                errors.Add($"{prisonPath}: escapeLockDc ({prison.EscapeLockDc}) must be within [1, 30].");
            }

            if (prison.EscapeStealthDc < 1 || prison.EscapeStealthDc > 30)
            {
                errors.Add($"{prisonPath}: escapeStealthDc ({prison.EscapeStealthDc}) must be within [1, 30].");
            }

            if (!string.IsNullOrWhiteSpace(prison.JailbreakCrimeId) && !content.Crimes.ContainsKey(prison.JailbreakCrimeId))
            {
                errors.Add($"{prisonPath}: jailbreakCrimeId references unknown crime '{prison.JailbreakCrimeId}'.");
            }
        }
    }

    private static void ValidateTrialProcedure(
        TrialProcedureDefinition trial,
        string path,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (!string.IsNullOrWhiteSpace(trial.MagistrateNpcId) && !worldIndex.Npcs.ContainsKey(trial.MagistrateNpcId))
        {
            errors.Add($"{path}: references unknown magistrate NPC '{trial.MagistrateNpcId}'.");
        }

        if (!string.IsNullOrWhiteSpace(trial.TrialSceneId) && !content.Scenes.ContainsKey(trial.TrialSceneId))
        {
            errors.Add($"{path}: references unknown trial scene '{trial.TrialSceneId}'.");
        }

        if (!string.IsNullOrWhiteSpace(trial.TrialDialogueId) && !content.Dialogues.ContainsKey(trial.TrialDialogueId))
        {
            errors.Add($"{path}: references unknown trial dialogue '{trial.TrialDialogueId}'.");
        }

        if (trial.DefenseSkillIds is not null)
        {
            foreach (var skillId in trial.DefenseSkillIds)
            {
                if (!content.Skills.ContainsKey(skillId))
                {
                    errors.Add($"{path}.defenseSkillIds: references unknown skill '{skillId}'.");
                }
            }
        }

        if (trial.BaseDefenseDc < 1 || trial.BaseDefenseDc > 30)
        {
            errors.Add($"{path}: baseDefenseDc ({trial.BaseDefenseDc}) must be within [1, 30].");
        }

        if (trial.EvidenceDcModifierPerPoint < 0 || trial.EvidenceDcModifierPerPoint > 10)
        {
            errors.Add($"{path}: evidenceDcModifierPerPoint ({trial.EvidenceDcModifierPerPoint}) must be within [0, 10].");
        }

        if (trial.MaxDetentionHoursBeforeTrial < 0)
        {
            errors.Add($"{path}: maxDetentionHoursBeforeTrial must be >= 0.");
        }
    }

    private static void ValidateAgreements(
        JurisdictionDefinition jurisdiction,
        string prefix,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (jurisdiction.InterJurisdictionAgreements is null)
        {
            return;
        }

        var seenTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var agreement in jurisdiction.InterJurisdictionAgreements)
        {
            var agPath = $"{prefix}.interJurisdictionAgreements[{agreement.TargetJurisdictionId}]";
            if (string.Equals(agreement.TargetJurisdictionId, jurisdiction.Id, StringComparison.Ordinal))
            {
                errors.Add($"{agPath}: jurisdiction cannot declare an agreement with itself.");
                continue;
            }

            if (!seenTargets.Add(agreement.TargetJurisdictionId))
            {
                errors.Add($"{agPath}: duplicate agreement targeting jurisdiction '{agreement.TargetJurisdictionId}'.");
            }

            if (!content.Jurisdictions.ContainsKey(agreement.TargetJurisdictionId))
            {
                errors.Add($"{agPath}: references unknown target jurisdiction '{agreement.TargetJurisdictionId}'.");
            }

            if (agreement.SyncDelayHours < 0)
            {
                errors.Add($"{agPath}: syncDelayHours must be >= 0.");
            }

            if (agreement.Condition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(agreement.Condition, $"{agPath}.condition", content, worldIndex, errors);
            }
        }
    }

    private static void ValidateQuestHooks(
        IReadOnlyList<JurisdictionQuestHookDefinition>? hooks,
        string path,
        HashSet<string> tierIds,
        GameContent content,
        List<string> errors)
    {
        if (hooks is null)
        {
            return;
        }

        for (var i = 0; i < hooks.Count; i++)
        {
            var hook = hooks[i];
            var hookPath = $"{path}[{i}]";
            if (!content.Quests.ContainsKey(hook.QuestId))
            {
                errors.Add($"{hookPath}: references unknown quest '{hook.QuestId}'.");
            }

            if (!string.IsNullOrWhiteSpace(hook.MinWantedTierId) && !tierIds.Contains(hook.MinWantedTierId))
            {
                errors.Add($"{hookPath}: references unknown wanted tier '{hook.MinWantedTierId}'.");
            }
        }
    }

    private static void ValidateLocalizationKey(
        string? key,
        string path,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        if (worldIndex.LocalizationKeys.Count > 0 && !worldIndex.LocalizationKeys.Contains(key))
        {
            errors.Add($"{path}: references unknown localization key '{key}'.");
        }
    }

    private static void ValidateMigrationVersions(int fromVersion, int toVersion, string path, List<string> errors)
    {
        if (fromVersion < 1)
        {
            errors.Add($"{path}: fromVersion ({fromVersion}) must be >= 1.");
        }

        if (toVersion <= fromVersion)
        {
            errors.Add($"{path}: toVersion ({toVersion}) must be greater than fromVersion ({fromVersion}).");
        }
    }

    private static void ValidateRemapDictionary(
        IReadOnlyDictionary<string, string>? remaps,
        string path,
        List<string> errors)
    {
        if (remaps is null || remaps.Count == 0)
        {
            return;
        }

        foreach (var kvp in remaps)
        {
            if (string.IsNullOrWhiteSpace(kvp.Key) || string.IsNullOrWhiteSpace(kvp.Value))
            {
                errors.Add($"{path}: remap entries must have non-empty keys and values.");
                continue;
            }

            if (string.Equals(kvp.Key, kvp.Value, StringComparison.Ordinal))
            {
                errors.Add($"{path}: remap '{kvp.Key}' -> '{kvp.Value}' cannot map an id to itself.");
            }
        }

        foreach (var start in remaps.Keys)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { start };
            var current = start;
            while (remaps.TryGetValue(current, out var next))
            {
                if (!visited.Add(next))
                {
                    errors.Add($"{path}: cyclic remap detected involving '{start}'.");
                    break;
                }

                current = next;
            }
        }
    }

    private static string FollowRemapChain(string start, Dictionary<string, string> remaps)
    {
        var current = start;
        var visited = new HashSet<string>(StringComparer.Ordinal) { current };
        while (remaps.TryGetValue(current, out var next))
        {
            if (!visited.Add(next))
            {
                break;
            }

            current = next;
        }

        return current;
    }
}
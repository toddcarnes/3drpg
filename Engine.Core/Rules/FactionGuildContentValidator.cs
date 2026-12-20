// <copyright file="FactionGuildContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>
/// Pure content validator for Faction and Guild structured content:
/// reputation scales/tiers, membership/rank ladders, halls, NPC roles, services,
/// quest hooks, relation graphs/symmetry/propagation bounds, deeds, and migrations.
/// Shared by Engine.Core tests, ContentPipeline, and ModTool.
/// </summary>
public static class FactionGuildContentValidator
{
    /// <summary>Maximum allowed propagation depth along inter-faction relation edges.</summary>
    public const int MaxAllowedPropagationDepth = 3;

    /// <summary>
    /// Validates all <see cref="FactionDefinition"/> entries in <paramref name="content"/>.
    /// </summary>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Empty list when valid; otherwise all discovered validation errors.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        if (content.Factions.Count == 0)
        {
            return errors;
        }

        var worldIndex = DialogueQuestContentValidator.CreateWorldIndexForExternalValidation(content);
        var worldStateFactions = new Dictionary<string, WorldFactionDefinition>(StringComparer.Ordinal);
        foreach (var catalog in content.WorldStates.Values)
        {
            foreach (var wf in catalog.Factions)
            {
                worldStateFactions.TryAdd(wf.Id, wf);
            }
        }

        var allFactionIds = new HashSet<string>(worldStateFactions.Keys, StringComparer.Ordinal);
        foreach (var faction in content.Factions.Values)
        {
            allFactionIds.Add(faction.Id);
        }

        var toolItemIds = content.Items.Values
            .Where(i => i.Type == ItemType.Tool)
            .Select(i => i.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var kvp in content.Factions)
        {
            var faction = kvp.Value;
            var prefix = $"Factions/{kvp.Key}";

            if (!string.Equals(kvp.Key, faction.Id, StringComparison.Ordinal))
            {
                errors.Add($"{prefix}: faction id '{faction.Id}' does not match dictionary key '{kvp.Key}'.");
            }

            if (faction.Version < 1)
            {
                errors.Add($"{prefix}: version must be >= 1.");
            }

            ValidateLocalizationKey(faction.NameKey, $"{prefix}.nameKey", worldIndex, errors);
            ValidateLocalizationKey(faction.DescriptionKey, $"{prefix}.descriptionKey", worldIndex, errors);

            var tierIds = ValidateReputationScale(faction, prefix, worldStateFactions, worldIndex, errors);
            var hallIds = CollectIds(faction.Halls?.Select(h => h.Id), $"{prefix}.halls", "hall", errors);
            var serviceIds = CollectIds(faction.Services?.Select(s => s.Id), $"{prefix}.services", "service", errors);
            var rankIds = ValidateMembership(faction, prefix, tierIds, hallIds, serviceIds, allFactionIds, toolItemIds, content, worldIndex, errors);

            ValidateHalls(faction, prefix, tierIds, rankIds, content, worldIndex, errors);
            ValidateNpcRoles(faction, prefix, hallIds, content, worldIndex, errors);
            ValidateServices(faction, prefix, tierIds, rankIds, hallIds, content, worldIndex, errors);
            ValidateQuestHooks(faction, prefix, tierIds, rankIds, content, errors);
            ValidateRelations(faction, prefix, allFactionIds, content, worldIndex, errors);
            ValidateControlledRegions(faction, prefix, worldIndex, errors);
            ValidateDeeds(faction, prefix, content, worldIndex, errors);
            ValidateMigrations(faction, prefix, errors);
        }

        return errors;
    }

    /// <summary>
    /// Resolves a possibly legacy faction id through declared migration remaps across all loaded factions.
    /// </summary>
    /// <param name="factionId">Original or current faction id.</param>
    /// <param name="factions">Loaded faction definitions.</param>
    /// <returns>Canonical remapped faction id.</returns>
    public static string ResolveMigratedFactionId(string factionId, IEnumerable<FactionDefinition> factions)
    {
        ArgumentNullException.ThrowIfNull(factionId);
        ArgumentNullException.ThrowIfNull(factions);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var faction in factions)
        {
            if (faction.Migrations is null)
            {
                continue;
            }

            foreach (var migration in faction.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.FactionIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.FactionIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return FollowRemapChain(factionId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy rank id through a faction's declared migration remaps.
    /// </summary>
    /// <param name="rankId">Original or current rank id.</param>
    /// <param name="faction">Faction definition.</param>
    /// <returns>Canonical remapped rank id.</returns>
    public static string ResolveMigratedRankId(string rankId, FactionDefinition faction)
    {
        ArgumentNullException.ThrowIfNull(rankId);
        ArgumentNullException.ThrowIfNull(faction);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        if (faction.Migrations is not null)
        {
            foreach (var migration in faction.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.RankIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.RankIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return FollowRemapChain(rankId, remaps);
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

    private static HashSet<string> CollectIds(
        IEnumerable<string>? ids,
        string path,
        string label,
        List<string> errors)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (ids is null)
        {
            return set;
        }

        foreach (var id in ids)
        {
            if (!set.Add(id))
            {
                errors.Add($"{path}: duplicate {label} id '{id}'.");
            }
        }

        return set;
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

    private static HashSet<string> ValidateReputationScale(
        FactionDefinition faction,
        string prefix,
        Dictionary<string, WorldFactionDefinition> worldStateFactions,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        var tierIds = new HashSet<string>(StringComparer.Ordinal);
        var scale = faction.ReputationScale;
        var scalePath = $"{prefix}.reputationScale";

        if (scale.MinValue >= scale.MaxValue)
        {
            errors.Add($"{scalePath}: minValue ({scale.MinValue}) must be less than maxValue ({scale.MaxValue}).");
        }

        if (scale.DefaultValue < scale.MinValue || scale.DefaultValue > scale.MaxValue)
        {
            errors.Add($"{scalePath}: defaultValue ({scale.DefaultValue}) must be within [{scale.MinValue}, {scale.MaxValue}].");
        }

        if (scale.StartingValue is { } start && (start < scale.MinValue || start > scale.MaxValue))
        {
            errors.Add($"{scalePath}: startingValue ({start}) must be within [{scale.MinValue}, {scale.MaxValue}].");
        }

        if (worldStateFactions.TryGetValue(faction.Id, out var wf))
        {
            if (wf.MinReputation is { } wfMin && wfMin != scale.MinValue)
            {
                errors.Add($"{scalePath}: minValue ({scale.MinValue}) conflicts with WorldStates faction '{faction.Id}' minReputation ({wfMin}).");
            }

            if (wf.MaxReputation is { } wfMax && wfMax != scale.MaxValue)
            {
                errors.Add($"{scalePath}: maxValue ({scale.MaxValue}) conflicts with WorldStates faction '{faction.Id}' maxReputation ({wfMax}).");
            }

            if (wf.DefaultReputation != scale.DefaultValue)
            {
                errors.Add($"{scalePath}: defaultValue ({scale.DefaultValue}) conflicts with WorldStates faction '{faction.Id}' defaultReputation ({wf.DefaultReputation}).");
            }
        }

        if (scale.Tiers is null || scale.Tiers.Count == 0)
        {
            errors.Add($"{scalePath}: must define at least one reputation tier.");
            return tierIds;
        }

        foreach (var tier in scale.Tiers)
        {
            var tierPath = $"{scalePath}.tiers[{tier.Id}]";
            if (!tierIds.Add(tier.Id))
            {
                errors.Add($"{scalePath}: duplicate tier id '{tier.Id}'.");
            }

            if (tier.MinValue > tier.MaxValue)
            {
                errors.Add($"{tierPath}: minValue ({tier.MinValue}) must be <= maxValue ({tier.MaxValue}).");
            }

            if (tier.MinValue < scale.MinValue || tier.MaxValue > scale.MaxValue)
            {
                errors.Add($"{tierPath}: range [{tier.MinValue}, {tier.MaxValue}] exceeds scale bounds [{scale.MinValue}, {scale.MaxValue}].");
            }

            if (tier.PriceModifierPercent < -50 || tier.PriceModifierPercent > 200)
            {
                errors.Add($"{tierPath}: priceModifierPercent ({tier.PriceModifierPercent}) must be within [-50, 200].");
            }

            ValidateLocalizationKey(tier.NameKey, $"{tierPath}.nameKey", worldIndex, errors);
            ValidateLocalizationKey(tier.TitleKey, $"{tierPath}.titleKey", worldIndex, errors);
        }

        // Check non-overlapping and contiguous coverage of [scale.MinValue, scale.MaxValue]
        var ordered = scale.Tiers.OrderBy(t => t.MinValue).ThenBy(t => t.MaxValue).ToList();
        if (ordered[0].MinValue != scale.MinValue)
        {
            errors.Add($"{scalePath}: lowest tier '{ordered[0].Id}' starts at {ordered[0].MinValue}, expected scale minValue {scale.MinValue}.");
        }

        for (var i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1];
            var curr = ordered[i];
            if (curr.MinValue <= prev.MaxValue)
            {
                errors.Add($"{scalePath}: tier '{curr.Id}' [{curr.MinValue}, {curr.MaxValue}] overlaps tier '{prev.Id}' [{prev.MinValue}, {prev.MaxValue}].");
            }
            else if (curr.MinValue != prev.MaxValue + 1)
            {
                errors.Add($"{scalePath}: gap between tier '{prev.Id}' (ends at {prev.MaxValue}) and tier '{curr.Id}' (starts at {curr.MinValue}).");
            }
        }

        if (ordered[^1].MaxValue != scale.MaxValue)
        {
            errors.Add($"{scalePath}: highest tier '{ordered[^1].Id}' ends at {ordered[^1].MaxValue}, expected scale maxValue {scale.MaxValue}.");
        }

        return tierIds;
    }

    private static HashSet<string> ValidateMembership(
        FactionDefinition faction,
        string prefix,
        HashSet<string> tierIds,
        HashSet<string> hallIds,
        HashSet<string> serviceIds,
        HashSet<string> allFactionIds,
        HashSet<string> toolItemIds,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        var rankIds = new HashSet<string>(StringComparer.Ordinal);
        var membership = faction.Membership;
        if (membership is null)
        {
            return rankIds;
        }

        var memPath = $"{prefix}.membership";
        if (membership.InitiationFeeCopper < 0)
        {
            errors.Add($"{memPath}: initiationFeeCopper must be >= 0.");
        }

        if (membership.ExclusiveWithFactionIds is not null)
        {
            foreach (var exclusiveId in membership.ExclusiveWithFactionIds)
            {
                if (string.Equals(exclusiveId, faction.Id, StringComparison.Ordinal))
                {
                    errors.Add($"{memPath}: faction cannot be exclusive with itself ('{exclusiveId}').");
                }
                else if (!allFactionIds.Contains(exclusiveId))
                {
                    errors.Add($"{memPath}: exclusiveWithFactionIds references unknown faction '{exclusiveId}'.");
                }
            }
        }

        if (membership.Eligibility is { } elig)
        {
            var eligPath = $"{memPath}.eligibility";
            if (elig.MinLevel is { } minLevel && (minLevel < 1 || minLevel > 20))
            {
                errors.Add($"{eligPath}: minLevel ({minLevel}) must be within [1, 20].");
            }

            ValidateIdList(elig.AllowedClassIds, content.Classes.Keys, $"{eligPath}.allowedClassIds", "class", errors);
            ValidateIdList(elig.AllowedSpeciesIds, content.Species.Keys, $"{eligPath}.allowedSpeciesIds", "species", errors);
            ValidateIdList(elig.RequiredSkillIds, content.Skills.Keys, $"{eligPath}.requiredSkillIds", "skill", errors);
            ValidateIdList(elig.RequiredToolIds, toolItemIds, $"{eligPath}.requiredToolIds", "tool item", errors);
            ValidateIdList(elig.RequiredFeatIds, content.Feats.Keys, $"{eligPath}.requiredFeatIds", "feat", errors);
            ValidateIdList(elig.RequiredQuestIds, content.Quests.Keys, $"{eligPath}.requiredQuestIds", "quest", errors);

            if (!string.IsNullOrWhiteSpace(elig.MinReputationTierId) && !tierIds.Contains(elig.MinReputationTierId))
            {
                errors.Add($"{eligPath}: minReputationTierId references unknown tier '{elig.MinReputationTierId}'.");
            }

            if (elig.Condition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(elig.Condition, $"{eligPath}.condition", content, worldIndex, errors);
            }
        }

        if (membership.Dues is { } dues)
        {
            var duesPath = $"{memPath}.dues";
            if (dues.AmountCopper < 0)
            {
                errors.Add($"{duesPath}: amountCopper must be >= 0.");
            }

            if (dues.IntervalDays < 1)
            {
                errors.Add($"{duesPath}: intervalDays must be >= 1.");
            }

            if (dues.GracePeriodDays < 0)
            {
                errors.Add($"{duesPath}: gracePeriodDays must be >= 0.");
            }

            if (dues.MissedDuesPenaltyReputation > 0)
            {
                errors.Add($"{duesPath}: missedDuesPenaltyReputation must be <= 0.");
            }

            if (dues.ExpelAfterMissedIntervals is { } expel && expel < 1)
            {
                errors.Add($"{duesPath}: expelAfterMissedIntervals must be >= 1.");
            }
        }

        if (membership.Obligations is not null)
        {
            var obligationIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var ob in membership.Obligations)
            {
                var obPath = $"{memPath}.obligations[{ob.Id}]";
                if (!obligationIds.Add(ob.Id))
                {
                    errors.Add($"{memPath}.obligations: duplicate obligation id '{ob.Id}'.");
                }

                if (ob.ViolationPenaltyReputation > 0)
                {
                    errors.Add($"{obPath}: violationPenaltyReputation must be <= 0.");
                }

                ValidateLocalizationKey(ob.DescriptionKey, $"{obPath}.descriptionKey", worldIndex, errors);
            }
        }

        if (membership.Ranks is null || membership.Ranks.Count == 0)
        {
            errors.Add($"{memPath}: must define at least one rank.");
        }
        else
        {
            var scale = faction.ReputationScale;
            var orders = new HashSet<int>();
            foreach (var rank in membership.Ranks)
            {
                var rankPath = $"{memPath}.ranks[{rank.Id}]";
                if (!rankIds.Add(rank.Id))
                {
                    errors.Add($"{memPath}.ranks: duplicate rank id '{rank.Id}'.");
                }

                if (rank.Order < 1)
                {
                    errors.Add($"{rankPath}: order must be >= 1.");
                }
                else if (!orders.Add(rank.Order))
                {
                    errors.Add($"{rankPath}: duplicate rank order {rank.Order}.");
                }

                if (rank.MinReputation < scale.MinValue || rank.MinReputation > scale.MaxValue)
                {
                    errors.Add($"{rankPath}: minReputation ({rank.MinReputation}) exceeds scale bounds [{scale.MinValue}, {scale.MaxValue}].");
                }

                if (!string.IsNullOrWhiteSpace(rank.MinReputationTierId) && !tierIds.Contains(rank.MinReputationTierId))
                {
                    errors.Add($"{rankPath}: minReputationTierId references unknown tier '{rank.MinReputationTierId}'.");
                }

                if (rank.PromotionFeeCopper < 0)
                {
                    errors.Add($"{rankPath}: promotionFeeCopper must be >= 0.");
                }

                if (rank.DemotionReputationThreshold is { } demote)
                {
                    if (demote < scale.MinValue || demote > scale.MaxValue)
                    {
                        errors.Add($"{rankPath}: demotionReputationThreshold ({demote}) exceeds scale bounds [{scale.MinValue}, {scale.MaxValue}].");
                    }

                    if (demote > rank.MinReputation)
                    {
                        errors.Add($"{rankPath}: demotionReputationThreshold ({demote}) cannot exceed minReputation ({rank.MinReputation}).");
                    }
                }

                ValidateLocalizationKey(rank.NameKey, $"{rankPath}.nameKey", worldIndex, errors);
                ValidateLocalizationKey(rank.TitleKey, $"{rankPath}.titleKey", worldIndex, errors);
                ValidateIdList(rank.RequiredQuestIds, content.Quests.Keys, $"{rankPath}.requiredQuestIds", "quest", errors);

                if (rank.PromotionCondition is not null)
                {
                    DialogueQuestContentValidator.ValidateEmbeddedCondition(rank.PromotionCondition, $"{rankPath}.promotionCondition", content, worldIndex, errors);
                }

                if (rank.Privileges is { } priv)
                {
                    var privPath = $"{rankPath}.privileges";
                    if (priv.DiscountPercent < 0 || priv.DiscountPercent > 50)
                    {
                        errors.Add($"{privPath}: discountPercent ({priv.DiscountPercent}) must be within [0, 50].");
                    }

                    if (priv.TrainingDiscountPercent < 0 || priv.TrainingDiscountPercent > 75)
                    {
                        errors.Add($"{privPath}: trainingDiscountPercent ({priv.TrainingDiscountPercent}) must be within [0, 75].");
                    }

                    if (priv.StipendCopperPerInterval < 0)
                    {
                        errors.Add($"{privPath}: stipendCopperPerInterval must be >= 0.");
                    }

                    ValidateIdList(priv.UnlockedServiceIds, serviceIds, $"{privPath}.unlockedServiceIds", "service", errors);
                    ValidateIdList(priv.UnlockedHallIds, hallIds, $"{privPath}.unlockedHallIds", "hall", errors);
                    ValidateIdList(priv.GrantedItemIds, content.Items.Keys, $"{privPath}.grantedItemIds", "item", errors);
                    ValidateIdList(priv.GrantedSpellIds, content.Spells.Keys, $"{privPath}.grantedSpellIds", "spell", errors);
                }
            }

            // Check contiguous 1..N rank orders and monotonic minReputation
            var orderedRanks = membership.Ranks.OrderBy(r => r.Order).ToList();
            for (var i = 0; i < orderedRanks.Count; i++)
            {
                var expectedOrder = i + 1;
                if (orderedRanks[i].Order != expectedOrder)
                {
                    errors.Add($"{memPath}.ranks[{orderedRanks[i].Id}]: rank orders must be contiguous starting at 1 (expected {expectedOrder}, got {orderedRanks[i].Order}).");
                    break;
                }

                if (i > 0 && orderedRanks[i].MinReputation < orderedRanks[i - 1].MinReputation)
                {
                    errors.Add($"{memPath}.ranks[{orderedRanks[i].Id}]: minReputation ({orderedRanks[i].MinReputation}) must be >= previous rank '{orderedRanks[i - 1].Id}' minReputation ({orderedRanks[i - 1].MinReputation}).");
                }
            }
        }

        if (membership.LeaveEffects is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedEffects(membership.LeaveEffects, $"{memPath}.leaveEffects", content, worldIndex, errors);
        }

        if (membership.ExpulsionEffects is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedEffects(membership.ExpulsionEffects, $"{memPath}.expulsionEffects", content, worldIndex, errors);
        }

        return rankIds;
    }

    private static void ValidateHalls(
        FactionDefinition faction,
        string prefix,
        HashSet<string> tierIds,
        HashSet<string> rankIds,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (faction.Halls is null)
        {
            return;
        }

        foreach (var hall in faction.Halls)
        {
            var hallPath = $"{prefix}.halls[{hall.Id}]";
            ValidateLocalizationKey(hall.NameKey, $"{hallPath}.nameKey", worldIndex, errors);

            if (!string.IsNullOrWhiteSpace(hall.SceneId) && !content.Scenes.ContainsKey(hall.SceneId))
            {
                errors.Add($"{hallPath}: references unknown scene '{hall.SceneId}'.");
            }

            if (!string.IsNullOrWhiteSpace(hall.RegionId) && !worldIndex.Regions.ContainsKey(hall.RegionId))
            {
                errors.Add($"{hallPath}: references unknown region '{hall.RegionId}'.");
            }

            if (!string.IsNullOrWhiteSpace(hall.MinRankId) && !rankIds.Contains(hall.MinRankId))
            {
                errors.Add($"{hallPath}: references unknown rank '{hall.MinRankId}'.");
            }

            if (!string.IsNullOrWhiteSpace(hall.MinReputationTierId) && !tierIds.Contains(hall.MinReputationTierId))
            {
                errors.Add($"{hallPath}: references unknown tier '{hall.MinReputationTierId}'.");
            }

            if (hall.AccessCondition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(hall.AccessCondition, $"{hallPath}.accessCondition", content, worldIndex, errors);
            }
        }
    }

    private static void ValidateNpcRoles(
        FactionDefinition faction,
        string prefix,
        HashSet<string> hallIds,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (faction.NpcRoles is null)
        {
            return;
        }

        for (var i = 0; i < faction.NpcRoles.Count; i++)
        {
            var role = faction.NpcRoles[i];
            var rolePath = $"{prefix}.npcRoles[{i}]";

            if (!worldIndex.Npcs.ContainsKey(role.NpcId))
            {
                errors.Add($"{rolePath}: references unknown NPC '{role.NpcId}'.");
            }

            if (!string.IsNullOrWhiteSpace(role.HallId) && !hallIds.Contains(role.HallId))
            {
                errors.Add($"{rolePath}: references unknown hall '{role.HallId}'.");
            }

            if (!string.IsNullOrWhiteSpace(role.DialogueId) && !content.Dialogues.ContainsKey(role.DialogueId))
            {
                errors.Add($"{rolePath}: references unknown dialogue '{role.DialogueId}'.");
            }
        }
    }

    private static void ValidateServices(
        FactionDefinition faction,
        string prefix,
        HashSet<string> tierIds,
        HashSet<string> rankIds,
        HashSet<string> hallIds,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (faction.Services is null)
        {
            return;
        }

        foreach (var service in faction.Services)
        {
            var svcPath = $"{prefix}.services[{service.Id}]";
            if (service.BaseCostCopper < 0)
            {
                errors.Add($"{svcPath}: baseCostCopper must be >= 0.");
            }

            ValidateLocalizationKey(service.NameKey, $"{svcPath}.nameKey", worldIndex, errors);
            ValidateLocalizationKey(service.DescriptionKey, $"{svcPath}.descriptionKey", worldIndex, errors);

            if (!string.IsNullOrWhiteSpace(service.MinRankId) && !rankIds.Contains(service.MinRankId))
            {
                errors.Add($"{svcPath}: references unknown rank '{service.MinRankId}'.");
            }

            if (!string.IsNullOrWhiteSpace(service.MinReputationTierId) && !tierIds.Contains(service.MinReputationTierId))
            {
                errors.Add($"{svcPath}: references unknown tier '{service.MinReputationTierId}'.");
            }

            if (!string.IsNullOrWhiteSpace(service.HallId) && !hallIds.Contains(service.HallId))
            {
                errors.Add($"{svcPath}: references unknown hall '{service.HallId}'.");
            }

            if (!string.IsNullOrWhiteSpace(service.ProviderNpcId) && !worldIndex.Npcs.ContainsKey(service.ProviderNpcId))
            {
                errors.Add($"{svcPath}: references unknown provider NPC '{service.ProviderNpcId}'.");
            }

            if (service.Condition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(service.Condition, $"{svcPath}.condition", content, worldIndex, errors);
            }

            ValidateIdList(service.OfferedItemIds, content.Items.Keys, $"{svcPath}.offeredItemIds", "item", errors);
            ValidateIdList(service.OfferedSpellIds, content.Spells.Keys, $"{svcPath}.offeredSpellIds", "spell", errors);
            ValidateIdList(service.TrainableSkillIds, content.Skills.Keys, $"{svcPath}.trainableSkillIds", "skill", errors);
        }
    }

    private static void ValidateQuestHooks(
        FactionDefinition faction,
        string prefix,
        HashSet<string> tierIds,
        HashSet<string> rankIds,
        GameContent content,
        List<string> errors)
    {
        if (faction.QuestHooks is null)
        {
            return;
        }

        for (var i = 0; i < faction.QuestHooks.Count; i++)
        {
            var hook = faction.QuestHooks[i];
            var hookPath = $"{prefix}.questHooks[{i}]";

            if (!content.Quests.ContainsKey(hook.QuestId))
            {
                errors.Add($"{hookPath}: references unknown quest '{hook.QuestId}'.");
            }

            if (!string.IsNullOrWhiteSpace(hook.MinRankId) && !rankIds.Contains(hook.MinRankId))
            {
                errors.Add($"{hookPath}: references unknown rank '{hook.MinRankId}'.");
            }

            if (!string.IsNullOrWhiteSpace(hook.MinReputationTierId) && !tierIds.Contains(hook.MinReputationTierId))
            {
                errors.Add($"{hookPath}: references unknown tier '{hook.MinReputationTierId}'.");
            }
        }
    }

    private static void ValidateRelations(
        FactionDefinition faction,
        string prefix,
        HashSet<string> allFactionIds,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (faction.Relations is null)
        {
            return;
        }

        var seenTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var relation in faction.Relations)
        {
            var relPath = $"{prefix}.relations[{relation.TargetFactionId}]";
            if (string.Equals(relation.TargetFactionId, faction.Id, StringComparison.Ordinal))
            {
                errors.Add($"{relPath}: faction cannot declare a relation with itself.");
                continue;
            }

            if (!seenTargets.Add(relation.TargetFactionId))
            {
                errors.Add($"{relPath}: duplicate relation edge to target faction '{relation.TargetFactionId}'.");
            }

            if (!allFactionIds.Contains(relation.TargetFactionId))
            {
                errors.Add($"{relPath}: references unknown target faction '{relation.TargetFactionId}'.");
            }

            if (double.IsNaN(relation.PropagationCoefficient) ||
                double.IsInfinity(relation.PropagationCoefficient) ||
                relation.PropagationCoefficient < -1.0 ||
                relation.PropagationCoefficient > 1.0)
            {
                errors.Add($"{relPath}: propagationCoefficient ({relation.PropagationCoefficient}) must be within [-1.0, 1.0].");
            }

            if (relation.MaxPropagationDepth < 0 || relation.MaxPropagationDepth > MaxAllowedPropagationDepth)
            {
                errors.Add($"{relPath}: maxPropagationDepth ({relation.MaxPropagationDepth}) must be within [0, {MaxAllowedPropagationDepth}].");
            }

            if (relation.PropagationFilter == FactionPropagationFilter.None && relation.PropagationCoefficient != 0.0)
            {
                errors.Add($"{relPath}: propagationFilter is None but propagationCoefficient is non-zero ({relation.PropagationCoefficient}).");
            }

            if (relation.Symmetric && content.Factions.TryGetValue(relation.TargetFactionId, out var targetFaction))
            {
                var reciprocal = targetFaction.Relations?.FirstOrDefault(r => string.Equals(r.TargetFactionId, faction.Id, StringComparison.Ordinal));
                if (reciprocal is null)
                {
                    errors.Add($"{relPath}: symmetric relation requires reciprocal edge on '{relation.TargetFactionId}' targeting '{faction.Id}'.");
                }
                else
                {
                    var expectedReciprocalType = GetExpectedReciprocalRelationType(relation.RelationType);
                    if (reciprocal.RelationType != expectedReciprocalType)
                    {
                        errors.Add($"{relPath}: symmetric relation '{relation.RelationType}' expects reciprocal '{expectedReciprocalType}' on '{relation.TargetFactionId}', found '{reciprocal.RelationType}'.");
                    }

                    if (relation.MutuallyExclusiveMembership && !reciprocal.MutuallyExclusiveMembership)
                    {
                        errors.Add($"{relPath}: mutuallyExclusiveMembership must be reciprocated on '{relation.TargetFactionId}'.");
                    }
                }
            }

            if (relation.RelationChangeCondition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(relation.RelationChangeCondition, $"{relPath}.relationChangeCondition", content, worldIndex, errors);
            }
        }
    }

    private static FactionRelationType GetExpectedReciprocalRelationType(FactionRelationType relationType) => relationType switch
    {
        FactionRelationType.Vassal => FactionRelationType.Overlord,
        FactionRelationType.Overlord => FactionRelationType.Vassal,
        _ => relationType,
    };

    private static void ValidateControlledRegions(
        FactionDefinition faction,
        string prefix,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (faction.ControlledRegionIds is null)
        {
            return;
        }

        foreach (var regionId in faction.ControlledRegionIds)
        {
            if (!worldIndex.Regions.ContainsKey(regionId))
            {
                errors.Add($"{prefix}.controlledRegionIds: references unknown region '{regionId}'.");
            }
        }
    }

    private static void ValidateDeeds(
        FactionDefinition faction,
        string prefix,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        if (faction.Deeds is null)
        {
            return;
        }

        var deedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var deed in faction.Deeds)
        {
            var deedPath = $"{prefix}.deeds[{deed.Id}]";
            if (!deedIds.Add(deed.Id))
            {
                errors.Add($"{prefix}.deeds: duplicate deed id '{deed.Id}'.");
            }

            if (deed.ReputationDelta == 0)
            {
                errors.Add($"{deedPath}: reputationDelta must be non-zero.");
            }

            if (deed.RumorDelayMinutes < 0)
            {
                errors.Add($"{deedPath}: rumorDelayMinutes must be >= 0.");
            }
            else if (deed.RumorDelayMinutes > 0 && deed.VisibilityMode != FactionDeedVisibilityMode.Rumor)
            {
                errors.Add($"{deedPath}: rumorDelayMinutes is only valid when visibilityMode is Rumor.");
            }

            ValidateLocalizationKey(deed.NameKey, $"{deedPath}.nameKey", worldIndex, errors);
            ValidateLocalizationKey(deed.DescriptionKey, $"{deedPath}.descriptionKey", worldIndex, errors);

            if (deed.Condition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(deed.Condition, $"{deedPath}.condition", content, worldIndex, errors);
            }

            if (deed.OnAppliedEffects is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedEffects(deed.OnAppliedEffects, $"{deedPath}.onAppliedEffects", content, worldIndex, errors);
            }
        }
    }

    private static void ValidateMigrations(FactionDefinition faction, string prefix, List<string> errors)
    {
        if (faction.Migrations is null)
        {
            return;
        }

        var factionRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
        var rankRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
        var tierRemaps = new Dictionary<string, string>(StringComparer.Ordinal);

        for (var i = 0; i < faction.Migrations.Count; i++)
        {
            var migration = faction.Migrations[i];
            var migPath = $"{prefix}.migrations[{i}]";

            if (migration.FromVersion >= migration.ToVersion)
            {
                errors.Add($"{migPath}: fromVersion ({migration.FromVersion}) must be less than toVersion ({migration.ToVersion}).");
            }

            if (migration.ToVersion > faction.Version)
            {
                errors.Add($"{migPath}: toVersion ({migration.ToVersion}) cannot exceed faction version ({faction.Version}).");
            }

            CollectRemaps(migration.FactionIdRemaps, factionRemaps, $"{migPath}.factionIdRemaps", errors);
            CollectRemaps(migration.RankIdRemaps, rankRemaps, $"{migPath}.rankIdRemaps", errors);
            CollectRemaps(migration.TierIdRemaps, tierRemaps, $"{migPath}.tierIdRemaps", errors);
        }

        CheckRemapCycles(factionRemaps, $"{prefix}.migrations.factionIdRemaps", errors);
        CheckRemapCycles(rankRemaps, $"{prefix}.migrations.rankIdRemaps", errors);
        CheckRemapCycles(tierRemaps, $"{prefix}.migrations.tierIdRemaps", errors);
    }

    private static void CollectRemaps(
        IReadOnlyDictionary<string, string>? source,
        Dictionary<string, string> target,
        string path,
        List<string> errors)
    {
        if (source is null)
        {
            return;
        }

        foreach (var kvp in source)
        {
            if (string.Equals(kvp.Key, kvp.Value, StringComparison.Ordinal))
            {
                errors.Add($"{path}: remap '{kvp.Key}' -> '{kvp.Value}' cannot map to itself.");
                continue;
            }

            target[kvp.Key] = kvp.Value;
        }
    }

    private static void CheckRemapCycles(Dictionary<string, string> remaps, string path, List<string> errors)
    {
        foreach (var start in remaps.Keys)
        {
            var current = start;
            var visited = new HashSet<string>(StringComparer.Ordinal) { current };
            while (remaps.TryGetValue(current, out var next))
            {
                if (!visited.Add(next))
                {
                    errors.Add($"{path}: circular migration remap detected starting at '{start}'.");
                    break;
                }

                current = next;
            }
        }
    }

    private static void ValidateIdList(
        IReadOnlyList<string>? ids,
        IEnumerable<string> validIds,
        string path,
        string label,
        List<string> errors)
    {
        if (ids is null)
        {
            return;
        }

        var validSet = validIds as ISet<string> ?? new HashSet<string>(validIds, StringComparer.OrdinalIgnoreCase);
        foreach (var id in ids)
        {
            if (!validSet.Contains(id))
            {
                errors.Add($"{path}: references unknown {label} '{id}'.");
            }
        }
    }
}


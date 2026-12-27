// <copyright file="ProceduralContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>
/// Pure content validator for Procedural Content Templates:
/// worldgen themes, radiant quest templates, loot/treasure tables,
/// NPC templates, name generator tables, and versioned migrations.
/// Shared by Engine.Core tests, ContentPipeline, and ModTool.
/// </summary>
public static class ProceduralContentValidator
{
    private static readonly Regex PatternTokenRegex = new(@"\{([a-z0-9-]+)\}", RegexOptions.Compiled);
    private static readonly Regex DialogueTokenRegex = new(@"\{([A-Za-z0-9._-]+)\}", RegexOptions.Compiled);

    private static readonly HashSet<string> KnownDialogueTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        "npc.name", "npc.title", "npc.role", "npc.id",
        "settlement.name", "settlement.id", "settlement.tier",
        "world.name", "region.name",
        "faction.name", "faction.id", "controller.name", "controller.id",
        "jurisdiction.name", "jurisdiction.id", "economy.name", "economy.id",
        "merchant.name", "merchant.id",
        "site.id", "site.name",
        "quest.title", "quest.summary", "quest.offer", "quest.completion", "quest.target", "quest.templateId",
        "speaker.name", "speaker.class", "speaker.species",
        "target.name", "target.id",
    };

    /// <summary>
    /// Validates all procedural content templates in <paramref name="content"/>.
    /// </summary>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Empty list when valid; otherwise all discovered validation errors.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        if (content.WorldgenThemes.Count == 0
            && content.QuestTemplates.Count == 0
            && content.LootTables.Count == 0
            && content.NpcTemplates.Count == 0
            && content.NameTables.Count == 0
            && content.NameCultures.Count == 0
            && content.FactionArchetypes.Count == 0
            && content.JurisdictionArchetypes.Count == 0
            && content.EconomyArchetypes.Count == 0
            && content.MerchantArchetypes.Count == 0
            && content.DialogueArchetypes.Count == 0)
        {
            return errors;
        }

        var worldIndex = DialogueQuestContentValidator.CreateWorldIndexForExternalValidation(content);
        var allFactionIds = new HashSet<string>(worldIndex.Factions.Keys, StringComparer.Ordinal);
        foreach (var faction in content.Factions.Values)
        {
            allFactionIds.Add(faction.Id);
        }

        ValidateNameCultures(content, errors);
        ValidateNameTables(content, worldIndex, allFactionIds, errors);
        ValidateLootTables(content, worldIndex, errors);
        ValidateNpcTemplates(content, worldIndex, allFactionIds, errors);
        ValidateWorldgenThemes(content, errors);
        ValidateQuestTemplates(content, worldIndex, allFactionIds, errors);
        ValidateCivicsArchetypes(content, errors);
        ValidatePopulaceArchetypes(content, errors);
        return errors;
    }

    private static void ValidateCivicsArchetypes(GameContent content, List<string> errors)
    {
        var factionArchetypes = content.FactionArchetypes;
        var jurisdictionArchetypes = content.JurisdictionArchetypes;
        var economyArchetypes = content.EconomyArchetypes;

        if (factionArchetypes.Count > 0 && !factionArchetypes.Values.Any(a => a.IsFallback))
        {
            errors.Add("FactionArchetypes: at least one archetype must be marked isFallback true.");
        }

        if (jurisdictionArchetypes.Count > 0 && !jurisdictionArchetypes.Values.Any(a => a.IsFallback))
        {
            errors.Add("JurisdictionArchetypes: at least one archetype must be marked isFallback true.");
        }

        if (economyArchetypes.Count > 0 && !economyArchetypes.Values.Any(a => a.IsFallback))
        {
            errors.Add("EconomyArchetypes: at least one archetype must be marked isFallback true.");
        }

        var allReputationTierIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var archetype in factionArchetypes.Values)
        {
            var ctx = $"FactionArchetypes/{archetype.Id}";
            if (archetype.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (string.IsNullOrWhiteSpace(archetype.Alignment))
            {
                errors.Add($"{ctx}: alignment must not be empty.");
            }

            if (archetype.ReputationScale is null || archetype.ReputationScale.Tiers is null || archetype.ReputationScale.Tiers.Count == 0)
            {
                errors.Add($"{ctx}: reputationScale with at least one tier is required.");
            }
            else
            {
                foreach (var tier in archetype.ReputationScale.Tiers)
                {
                    allReputationTierIds.Add(tier.Id);
                }
            }

            if (!string.IsNullOrWhiteSpace(archetype.NameTableId) && !content.NameTables.ContainsKey(archetype.NameTableId))
            {
                errors.Add($"{ctx}: references unknown name table '{archetype.NameTableId}'.");
            }

            if (archetype.RequiredArchetypeIds is not null)
            {
                foreach (var requiredId in archetype.RequiredArchetypeIds)
                {
                    if (string.Equals(requiredId, archetype.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"{ctx}: cannot require itself.");
                    }
                    else if (!factionArchetypes.ContainsKey(requiredId))
                    {
                        errors.Add($"{ctx}: requiredArchetypeId '{requiredId}' does not exist.");
                    }
                }
            }

            if (archetype.ExcludedArchetypeIds is not null)
            {
                foreach (var excludedId in archetype.ExcludedArchetypeIds)
                {
                    if (string.Equals(excludedId, archetype.Id, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"{ctx}: cannot exclude itself.");
                    }
                    else if (!factionArchetypes.ContainsKey(excludedId))
                    {
                        errors.Add($"{ctx}: excludedArchetypeId '{excludedId}' does not exist.");
                    }
                }
            }

            if (archetype.RelationPreferences is not null)
            {
                foreach (var pref in archetype.RelationPreferences)
                {
                    if (pref.Weight < 1)
                    {
                        errors.Add($"{ctx}: relation preference weight must be >= 1.");
                    }

                    if (!string.IsNullOrWhiteSpace(pref.TargetArchetypeId) && !factionArchetypes.ContainsKey(pref.TargetArchetypeId))
                    {
                        errors.Add($"{ctx}: relation preference references unknown archetype '{pref.TargetArchetypeId}'.");
                    }
                }
            }

            ValidateAffinities(ctx, archetype.Affinities, content, errors);
        }

        foreach (var archetype in jurisdictionArchetypes.Values)
        {
            var ctx = $"JurisdictionArchetypes/{archetype.Id}";
            if (archetype.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (archetype.WantedScale is null || archetype.WantedScale.Tiers is null || archetype.WantedScale.Tiers.Count == 0)
            {
                errors.Add($"{ctx}: wantedScale with at least one tier is required.");
            }

            foreach (var factionId in archetype.EligibleFactionArchetypeIds ?? Array.Empty<string>())
            {
                if (!factionArchetypes.ContainsKey(factionId))
                {
                    errors.Add($"{ctx}: eligibleFactionArchetypeId '{factionId}' does not exist.");
                }
            }

            foreach (var factionId in archetype.ExcludedFactionArchetypeIds ?? Array.Empty<string>())
            {
                if (!factionArchetypes.ContainsKey(factionId))
                {
                    errors.Add($"{ctx}: excludedFactionArchetypeId '{factionId}' does not exist.");
                }
            }

            if (archetype.Authorities is not null)
            {
                foreach (var authority in archetype.Authorities)
                {
                    if (!string.IsNullOrWhiteSpace(authority.MonsterTemplateId) && !content.Monsters.ContainsKey(authority.MonsterTemplateId))
                    {
                        errors.Add($"{ctx}/authority '{authority.Id}': references unknown monster template '{authority.MonsterTemplateId}'.");
                    }

                    foreach (var fallbackMonster in authority.FallbackMonsterTemplateIds ?? Array.Empty<string>())
                    {
                        if (!content.Monsters.ContainsKey(fallbackMonster))
                        {
                            errors.Add($"{ctx}/authority '{authority.Id}': references unknown fallback monster template '{fallbackMonster}'.");
                        }
                    }
                }
            }

            foreach (var rule in archetype.ContrabandRules ?? Array.Empty<ContrabandRuleDefinition>())
            {
                if (!content.Crimes.ContainsKey(rule.CrimeId))
                {
                    errors.Add($"{ctx}/contraband '{rule.Id}': references unknown crime '{rule.CrimeId}'.");
                }
            }

            ValidateAffinities(ctx, archetype.Affinities, content, errors);
        }

        foreach (var archetype in economyArchetypes.Values)
        {
            var ctx = $"EconomyArchetypes/{archetype.Id}";
            if (archetype.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (!string.IsNullOrWhiteSpace(archetype.BasePolicyId) && !content.EconomyPolicies.ContainsKey(archetype.BasePolicyId))
            {
                errors.Add($"{ctx}: basePolicyId '{archetype.BasePolicyId}' does not exist.");
            }

            foreach (var jurisdictionId in archetype.EligibleJurisdictionArchetypeIds ?? Array.Empty<string>())
            {
                if (!jurisdictionArchetypes.ContainsKey(jurisdictionId))
                {
                    errors.Add($"{ctx}: eligibleJurisdictionArchetypeId '{jurisdictionId}' does not exist.");
                }
            }

            foreach (var jurisdictionId in archetype.ExcludedJurisdictionArchetypeIds ?? Array.Empty<string>())
            {
                if (!jurisdictionArchetypes.ContainsKey(jurisdictionId))
                {
                    errors.Add($"{ctx}: excludedJurisdictionArchetypeId '{jurisdictionId}' does not exist.");
                }
            }

            foreach (var modifier in archetype.ReputationPriceModifiers ?? Array.Empty<ReputationPriceModifierDefinition>())
            {
                if (allReputationTierIds.Count > 0 && !allReputationTierIds.Contains(modifier.ReputationTierId))
                {
                    errors.Add($"{ctx}: reputationPriceModifier references unknown reputation tier '{modifier.ReputationTierId}'.");
                }
            }

            ValidateAffinities(ctx, archetype.Affinities, content, errors);
        }
    }

    private static void ValidatePopulaceArchetypes(GameContent content, List<string> errors)
    {
        if (content.MerchantArchetypes.Count > 0 && !content.MerchantArchetypes.Values.Any(a => a.IsFallback))
        {
            errors.Add("MerchantArchetypes: at least one archetype must be marked isFallback true.");
        }

        if (content.DialogueArchetypes.Count > 0 && !content.DialogueArchetypes.Values.Any(a => a.IsFallback))
        {
            errors.Add("DialogueArchetypes: at least one archetype must be marked isFallback true.");
        }

        foreach (var archetype in content.MerchantArchetypes.Values)
        {
            var ctx = $"MerchantArchetypes/{archetype.Id}";
            if (archetype.SchemaVersion < 1 || archetype.Version < 1)
            {
                errors.Add($"{ctx}: schemaVersion and version must be >= 1.");
            }

            if (archetype.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (archetype.Wealth is null)
            {
                errors.Add($"{ctx}: wealth is required.");
            }

            if (archetype.TradePolicy is null)
            {
                errors.Add($"{ctx}: tradePolicy is required.");
            }

            if (archetype.MinDangerTier < 1 || archetype.MaxDangerTier > 20 || archetype.MinDangerTier > archetype.MaxDangerTier)
            {
                errors.Add($"{ctx}: invalid danger tier range ({archetype.MinDangerTier}..{archetype.MaxDangerTier}).");
            }

            foreach (var tier in archetype.EligibleSettlementTiers ?? Array.Empty<int>())
            {
                if (tier < 1 || tier > 3)
                {
                    errors.Add($"{ctx}: eligibleSettlementTier {tier} must be within [1, 3].");
                }
            }

            foreach (var npcTemplateId in archetype.NpcTemplateIds ?? Array.Empty<string>())
            {
                if (!content.NpcTemplates.ContainsKey(npcTemplateId))
                {
                    errors.Add($"{ctx}: references unknown NPC template '{npcTemplateId}'.");
                }
            }

            foreach (var serviceId in archetype.ServiceIds ?? Array.Empty<string>())
            {
                if (!content.Services.ContainsKey(serviceId))
                {
                    errors.Add($"{ctx}: references unknown service '{serviceId}'.");
                }
            }

            foreach (var recipeId in archetype.RecipeIds ?? Array.Empty<string>())
            {
                if (!content.CraftingRecipes.ContainsKey(recipeId))
                {
                    errors.Add($"{ctx}: references unknown recipe '{recipeId}'.");
                }
            }

            var entryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archetype.StockEntries ?? Array.Empty<MerchantStockPoolEntryDefinition>())
            {
                var entryCtx = $"{ctx}/stockEntries/{entry.EntryId}";
                if (!entryIds.Add(entry.EntryId))
                {
                    errors.Add($"{entryCtx}: duplicate stock entry id.");
                }

                if (string.IsNullOrWhiteSpace(entry.ItemId) && (entry.ItemIds is null || entry.ItemIds.Count == 0))
                {
                    errors.Add($"{entryCtx}: requires itemId or itemIds.");
                }

                if (!string.IsNullOrWhiteSpace(entry.ItemId) && !content.Items.ContainsKey(entry.ItemId))
                {
                    errors.Add($"{entryCtx}: references unknown item '{entry.ItemId}'.");
                }

                foreach (var itemId in entry.ItemIds ?? Array.Empty<string>())
                {
                    if (!content.Items.ContainsKey(itemId))
                    {
                        errors.Add($"{entryCtx}: references unknown item '{itemId}'.");
                    }
                }

                if (entry.MinQuantity < 0 || entry.MaxQuantity < 1 || entry.MinQuantity > entry.MaxQuantity)
                {
                    errors.Add($"{entryCtx}: invalid quantity range ({entry.MinQuantity}..{entry.MaxQuantity}).");
                }

                if (entry.Weight < 1)
                {
                    errors.Add($"{entryCtx}: weight must be >= 1.");
                }

                if (entry.MinSettlementTier < 1 || entry.MaxSettlementTier > 3 || entry.MinSettlementTier > entry.MaxSettlementTier)
                {
                    errors.Add($"{entryCtx}: invalid settlement tier range ({entry.MinSettlementTier}..{entry.MaxSettlementTier}).");
                }

                if (entry.MinDangerTier < 1 || entry.MaxDangerTier > 20 || entry.MinDangerTier > entry.MaxDangerTier)
                {
                    errors.Add($"{entryCtx}: invalid danger tier range ({entry.MinDangerTier}..{entry.MaxDangerTier}).");
                }
            }

            foreach (var profile in archetype.StockProfiles ?? Array.Empty<StockTableProfileDefinition>())
            {
                var profileCtx = $"{ctx}/stockProfiles/{profile.ProfileId}";
                if (profile.MinRolls < 0 || profile.MaxRolls < 1 || profile.MinRolls > profile.MaxRolls)
                {
                    errors.Add($"{profileCtx}: invalid roll range ({profile.MinRolls}..{profile.MaxRolls}).");
                }

                foreach (var itemId in profile.AllowedItemIds ?? Array.Empty<string>())
                {
                    if (!content.Items.ContainsKey(itemId))
                    {
                        errors.Add($"{profileCtx}: references unknown allowed item '{itemId}'.");
                    }
                }

                foreach (var itemId in profile.ExcludedItemIds ?? Array.Empty<string>())
                {
                    if (!content.Items.ContainsKey(itemId))
                    {
                        errors.Add($"{profileCtx}: references unknown excluded item '{itemId}'.");
                    }
                }

                if (!string.IsNullOrWhiteSpace(profile.LootTableId) && !content.LootTables.ContainsKey(profile.LootTableId))
                {
                    errors.Add($"{profileCtx}: references unknown loot table '{profile.LootTableId}'.");
                }
            }
        }

        foreach (var archetype in content.DialogueArchetypes.Values)
        {
            var ctx = $"DialogueArchetypes/{archetype.Id}";
            if (archetype.SchemaVersion < 1 || archetype.Version < 1)
            {
                errors.Add($"{ctx}: schemaVersion and version must be >= 1.");
            }

            if (archetype.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (archetype.Nodes is null || archetype.Nodes.Count == 0)
            {
                errors.Add($"{ctx}: nodes must contain at least one node.");
                continue;
            }

            if (!archetype.Nodes.Any(n => string.Equals(n.Id, archetype.EntryNodeId, StringComparison.OrdinalIgnoreCase)))
            {
                errors.Add($"{ctx}: entryNodeId '{archetype.EntryNodeId}' does not exist.");
            }

            foreach (var questTemplateId in archetype.EligibleQuestTemplateIds ?? Array.Empty<string>())
            {
                if (!content.QuestTemplates.ContainsKey(questTemplateId))
                {
                    errors.Add($"{ctx}: references unknown quest template '{questTemplateId}'.");
                }
            }

            var nodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var choiceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var referencedNodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in archetype.Nodes)
            {
                var nodeCtx = $"{ctx}/nodes/{node.Id}";
                if (!nodeIds.Add(node.Id))
                {
                    errors.Add($"{nodeCtx}: duplicate node id.");
                }

                if (string.IsNullOrWhiteSpace(node.Speaker) || string.IsNullOrWhiteSpace(node.Text))
                {
                    errors.Add($"{nodeCtx}: speaker and text must not be empty.");
                }

                ValidateDialogueTokens(nodeCtx, node.Speaker, errors);
                ValidateDialogueTokens(nodeCtx, node.Text, errors);
                foreach (var effect in node.OnEnterEffects ?? Array.Empty<EffectAction>())
                {
                    ValidateEffectTokens(nodeCtx, effect, errors);
                }

                foreach (var choice in node.Choices ?? Array.Empty<DialogueChoiceDefinition>())
                {
                    var choiceCtx = $"{nodeCtx}/choices/{choice.Id}";
                    if (!choiceIds.Add(choice.Id))
                    {
                        errors.Add($"{choiceCtx}: duplicate choice id.");
                    }

                    ValidateDialogueTokens(choiceCtx, choice.Text, errors);
                    ValidateDialogueTokens(choiceCtx, choice.DisabledReason, errors);
                    if (choice.Condition is not null)
                    {
                        ValidateConditionTokens(choiceCtx, choice.Condition, errors);
                    }

                    foreach (var effect in choice.Effects ?? Array.Empty<EffectAction>())
                    {
                        ValidateEffectTokens(choiceCtx, effect, errors);
                    }

                    var hasOutcome = !string.IsNullOrWhiteSpace(choice.NextNodeId) || choice.EndsDialogue || choice.SkillCheck is not null;
                    if (!hasOutcome)
                    {
                        errors.Add($"{choiceCtx}: choice must specify nextNodeId, skillCheck, or endsDialogue true.");
                    }

                    if (!string.IsNullOrWhiteSpace(choice.NextNodeId))
                    {
                        referencedNodeIds.Add(choice.NextNodeId);
                    }

                    if (choice.SkillCheck is { } check)
                    {
                        referencedNodeIds.Add(check.SuccessNodeId);
                        referencedNodeIds.Add(check.FailureNodeId);
                        if (check.SkillId is not null && !content.Skills.ContainsKey(check.SkillId))
                        {
                            errors.Add($"{choiceCtx}: skillCheck references unknown skill '{check.SkillId}'.");
                        }

                        foreach (var effect in check.SuccessEffects ?? Array.Empty<EffectAction>())
                        {
                            ValidateEffectTokens(choiceCtx, effect, errors);
                        }

                        foreach (var effect in check.FailureEffects ?? Array.Empty<EffectAction>())
                        {
                            ValidateEffectTokens(choiceCtx, effect, errors);
                        }
                    }
                }
            }

            foreach (var referenced in referencedNodeIds)
            {
                if (!nodeIds.Contains(referenced))
                {
                    errors.Add($"{ctx}: references unknown dialogue node '{referenced}'.");
                }
            }

            foreach (var effect in archetype.OnEnterEffects ?? Array.Empty<EffectAction>())
            {
                ValidateEffectTokens(ctx, effect, errors);
            }

            foreach (var effect in archetype.OnExitEffects ?? Array.Empty<EffectAction>())
            {
                ValidateEffectTokens(ctx, effect, errors);
            }

            if (archetype.EntryConditions is not null)
            {
                ValidateConditionTokens(ctx, archetype.EntryConditions, errors);
            }
        }
    }

    private static void ValidateDialogueTokens(string ctx, string? text, List<string> errors)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        foreach (Match match in DialogueTokenRegex.Matches(text))
        {
            var token = match.Groups[1].Value;
            if (token.StartsWith("counter.", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!KnownDialogueTokens.Contains(token))
            {
                errors.Add($"{ctx}: unknown dialogue token '{{{token}}}'.");
            }
        }
    }

    private static void ValidateConditionTokens(string ctx, ConditionExpression condition, List<string> errors)
    {
        ValidateDialogueTokens(ctx, condition.Key, errors);
        ValidateDialogueTokens(ctx, condition.TargetId, errors);
        ValidateDialogueTokens(ctx, condition.SecondaryId, errors);
        ValidateDialogueTokens(ctx, condition.StringValue, errors);
        foreach (var child in condition.Children ?? Array.Empty<ConditionExpression>())
        {
            ValidateConditionTokens(ctx, child, errors);
        }

        if (condition.Child is not null)
        {
            ValidateConditionTokens(ctx, condition.Child, errors);
        }
    }

    private static void ValidateEffectTokens(string ctx, EffectAction effect, List<string> errors)
    {
        ValidateDialogueTokens(ctx, effect.Key, errors);
        ValidateDialogueTokens(ctx, effect.TargetId, errors);
        ValidateDialogueTokens(ctx, effect.SecondaryId, errors);
        ValidateDialogueTokens(ctx, effect.StringValue, errors);
        if (effect.Condition is not null)
        {
            ValidateConditionTokens(ctx, effect.Condition, errors);
        }

        foreach (var child in effect.ThenEffects ?? Array.Empty<EffectAction>())
        {
            ValidateEffectTokens(ctx, child, errors);
        }

        foreach (var child in effect.ElseEffects ?? Array.Empty<EffectAction>())
        {
            ValidateEffectTokens(ctx, child, errors);
        }
    }

    private static void ValidateAffinities(
        string ctx,
        IReadOnlyList<ArchetypeAffinity>? affinities,
        GameContent content,
        List<string> errors)
    {
        if (affinities is null)
        {
            return;
        }

        foreach (var affinity in affinities)
        {
            if (string.IsNullOrWhiteSpace(affinity.TargetValue))
            {
                errors.Add($"{ctx}: affinity targetValue must not be empty.");
                continue;
            }

            if (affinity.WeightMultiplier <= 0)
            {
                errors.Add($"{ctx}: affinity weightMultiplier must be > 0.");
            }

            var exists = affinity.TargetKind switch
            {
                ArchetypeTargetKind.FactionArchetype => content.FactionArchetypes.ContainsKey(affinity.TargetValue),
                ArchetypeTargetKind.FactionCategory => Enum.TryParse<FactionCategory>(affinity.TargetValue, true, out _),
                ArchetypeTargetKind.FactionTag => true,
                ArchetypeTargetKind.JurisdictionArchetype => content.JurisdictionArchetypes.ContainsKey(affinity.TargetValue),
                ArchetypeTargetKind.JurisdictionTag => true,
                ArchetypeTargetKind.EconomyArchetype => content.EconomyArchetypes.ContainsKey(affinity.TargetValue),
                _ => false,
            };
            if (!exists)
            {
                errors.Add($"{ctx}: affinity {affinity.TargetKind} target '{affinity.TargetValue}' does not exist.");
            }
        }
    }

    /// <summary>
    /// Resolves a possibly legacy worldgen theme id through declared migration remaps.
    /// </summary>
    /// <param name="themeId">Original or current worldgen theme id.</param>
    /// <param name="themes">Loaded worldgen themes.</param>
    /// <returns>Canonical remapped worldgen theme id.</returns>
    public static string ResolveMigratedWorldgenThemeId(string themeId, IEnumerable<WorldgenThemeDefinition> themes)
    {
        ArgumentNullException.ThrowIfNull(themeId);
        ArgumentNullException.ThrowIfNull(themes);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var theme in themes)
        {
            if (theme.Migrations is null)
            {
                continue;
            }

            foreach (var migration in theme.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.ThemeIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.ThemeIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return ResolveRemapChain(themeId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy quest template id through declared migration remaps.
    /// </summary>
    /// <param name="templateId">Original or current quest template id.</param>
    /// <param name="templates">Loaded quest templates.</param>
    /// <returns>Canonical remapped quest template id.</returns>
    public static string ResolveMigratedQuestTemplateId(string templateId, IEnumerable<QuestTemplateDefinition> templates)
    {
        ArgumentNullException.ThrowIfNull(templateId);
        ArgumentNullException.ThrowIfNull(templates);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            if (template.Migrations is null)
            {
                continue;
            }

            foreach (var migration in template.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.TemplateIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.TemplateIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return ResolveRemapChain(templateId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy loot table id through declared migration remaps.
    /// </summary>
    /// <param name="tableId">Original or current loot table id.</param>
    /// <param name="tables">Loaded loot tables.</param>
    /// <returns>Canonical remapped loot table id.</returns>
    public static string ResolveMigratedLootTableId(string tableId, IEnumerable<LootTableDefinition> tables)
    {
        ArgumentNullException.ThrowIfNull(tableId);
        ArgumentNullException.ThrowIfNull(tables);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            if (table.Migrations is null)
            {
                continue;
            }

            foreach (var migration in table.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.TableIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.TableIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return ResolveRemapChain(tableId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy NPC template id through declared migration remaps.
    /// </summary>
    /// <param name="templateId">Original or current NPC template id.</param>
    /// <param name="templates">Loaded NPC templates.</param>
    /// <returns>Canonical remapped NPC template id.</returns>
    public static string ResolveMigratedNpcTemplateId(string templateId, IEnumerable<NpcTemplateDefinition> templates)
    {
        ArgumentNullException.ThrowIfNull(templateId);
        ArgumentNullException.ThrowIfNull(templates);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var template in templates)
        {
            if (template.Migrations is null)
            {
                continue;
            }

            foreach (var migration in template.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.TemplateIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.TemplateIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return ResolveRemapChain(templateId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy name table id through declared migration remaps.
    /// </summary>
    /// <param name="tableId">Original or current name table id.</param>
    /// <param name="tables">Loaded name tables.</param>
    /// <returns>Canonical remapped name table id.</returns>
    public static string ResolveMigratedNameTableId(string tableId, IEnumerable<NameTableDefinition> tables)
    {
        ArgumentNullException.ThrowIfNull(tableId);
        ArgumentNullException.ThrowIfNull(tables);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var table in tables)
        {
            if (table.Migrations is null)
            {
                continue;
            }

            foreach (var migration in table.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.TableIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.TableIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return ResolveRemapChain(tableId, remaps);
    }

    private static string ResolveRemapChain(string id, Dictionary<string, string> remaps)
    {
        var current = id;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (remaps.TryGetValue(current, out var next) && visited.Add(current))
        {
            current = next;
        }

        return current;
    }

    private static void ValidateMigrationRemaps(
        string context,
        int schemaVersion,
        IEnumerable<(int FromVersion, int ToVersion, IReadOnlyDictionary<string, string>? Remaps)> migrations,
        List<string> errors)
    {
        var allRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (fromVersion, toVersion, remaps) in migrations)
        {
            if (fromVersion < 1 || toVersion <= fromVersion)
            {
                errors.Add($"{context}: migration version range {fromVersion}->{toVersion} is invalid (requires 1 <= fromVersion < toVersion).");
            }

            if (toVersion > schemaVersion)
            {
                errors.Add($"{context}: migration toVersion {toVersion} exceeds schemaVersion {schemaVersion}.");
            }

            if (remaps is null)
            {
                continue;
            }

            foreach (var kvp in remaps)
            {
                if (string.IsNullOrWhiteSpace(kvp.Key) || string.IsNullOrWhiteSpace(kvp.Value))
                {
                    errors.Add($"{context}: migration remap contains empty id.");
                    continue;
                }

                if (string.Equals(kvp.Key, kvp.Value, StringComparison.Ordinal))
                {
                    errors.Add($"{context}: migration remap '{kvp.Key}' -> '{kvp.Value}' cannot map to itself.");
                    continue;
                }

                allRemaps[kvp.Key] = kvp.Value;
            }
        }

        foreach (var start in allRemaps.Keys)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { start };
            var current = start;
            while (allRemaps.TryGetValue(current, out var next))
            {
                if (!visited.Add(next))
                {
                    errors.Add($"{context}: migration remap cycle detected involving '{start}'.");
                    break;
                }

                current = next;
            }
        }
    }

    private static void ValidateNameCultures(
        GameContent content,
        List<string> errors)
    {
        var knownBiomeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var theme in content.WorldgenThemes.Values)
        {
            foreach (var biome in theme.Biomes ?? Array.Empty<BiomeDefinition>())
            {
                if (!string.IsNullOrWhiteSpace(biome.Id))
                {
                    knownBiomeIds.Add(biome.Id);
                }
            }
        }

        var hasFallback = false;
        foreach (var culture in content.NameCultures.Values)
        {
            var ctx = $"NameCultures/{culture.Id}";
            if (string.IsNullOrWhiteSpace(culture.Name))
            {
                errors.Add($"{ctx}: name must not be empty.");
            }

            if (culture.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (culture.Version < 1)
            {
                errors.Add($"{ctx}: version must be >= 1.");
            }

            if (culture.IsFallback)
            {
                hasFallback = true;
            }

            if (culture.SpeciesIds is not null)
            {
                foreach (var speciesId in culture.SpeciesIds)
                {
                    if (!content.Species.ContainsKey(speciesId))
                    {
                        errors.Add($"{ctx}: references unknown species '{speciesId}'.");
                    }
                }
            }

            if (culture.AnyBiomeIds is not null)
            {
                foreach (var biomeId in culture.AnyBiomeIds)
                {
                    if (!knownBiomeIds.Contains(biomeId))
                    {
                        errors.Add($"{ctx}: references unknown biome '{biomeId}'.");
                    }
                }
            }
        }

        if (content.NameCultures.Count > 0 && !hasFallback)
        {
            errors.Add("NameCultures: at least one culture must set isFallback=true.");
        }
    }

    private static void ValidateNameTables(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        foreach (var table in content.NameTables.Values)
        {
            var ctx = $"NameTables/{table.Id}";
            if (table.SchemaVersion < 1)
            {
                errors.Add($"{ctx}: schemaVersion must be >= 1.");
            }

            if (table.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (table.CultureIds is not null)
            {
                foreach (var cultureId in table.CultureIds)
                {
                    if (!content.NameCultures.ContainsKey(cultureId))
                    {
                        errors.Add($"{ctx}: references unknown name culture '{cultureId}'.");
                    }
                }
            }

            if (table.SpeciesIds is not null)
            {
                foreach (var speciesId in table.SpeciesIds)
                {
                    if (!content.Species.ContainsKey(speciesId))
                    {
                        errors.Add($"{ctx}: references unknown species '{speciesId}'.");
                    }
                }
            }

            if (table.RegionIds is not null)
            {
                foreach (var regionId in table.RegionIds)
                {
                    if (!worldIndex.Regions.ContainsKey(regionId))
                    {
                        errors.Add($"{ctx}: references unknown region '{regionId}'.");
                    }
                }
            }

            if (table.FactionIds is not null)
            {
                foreach (var factionId in table.FactionIds)
                {
                    if (!allFactionIds.Contains(factionId))
                    {
                        errors.Add($"{ctx}: references unknown faction '{factionId}'.");
                    }
                }
            }

            var poolIds = new HashSet<string>(StringComparer.Ordinal);
            if (table.Pools is null || table.Pools.Count == 0)
            {
                errors.Add($"{ctx}: pools must contain at least one pool.");
            }
            else
            {
                foreach (var pool in table.Pools)
                {
                    if (!poolIds.Add(pool.PoolId))
                    {
                        errors.Add($"{ctx}: duplicate poolId '{pool.PoolId}'.");
                    }

                    if (pool.Entries is null || pool.Entries.Count == 0)
                    {
                        errors.Add($"{ctx}/pool '{pool.PoolId}': entries must not be empty.");
                        continue;
                    }

                    foreach (var entry in pool.Entries)
                    {
                        if (string.IsNullOrWhiteSpace(entry.Text))
                        {
                            errors.Add($"{ctx}/pool '{pool.PoolId}': entry text must not be empty.");
                        }

                        if (entry.Weight < 1)
                        {
                            errors.Add($"{ctx}/pool '{pool.PoolId}': entry '{entry.Text}' weight must be >= 1.");
                        }
                    }
                }
            }

            if (table.Patterns is null || table.Patterns.Count == 0)
            {
                errors.Add($"{ctx}: patterns must contain at least one pattern.");
            }
            else
            {
                foreach (var pattern in table.Patterns)
                {
                    if (string.IsNullOrWhiteSpace(pattern.Pattern))
                    {
                        errors.Add($"{ctx}: pattern must not be empty.");
                        continue;
                    }

                    if (pattern.Weight < 1)
                    {
                        errors.Add($"{ctx}: pattern '{pattern.Pattern}' weight must be >= 1.");
                    }

                    if (pattern.MinLength.HasValue && pattern.MaxLength.HasValue && pattern.MinLength.Value > pattern.MaxLength.Value)
                    {
                        errors.Add($"{ctx}: pattern '{pattern.Pattern}' minLength ({pattern.MinLength}) > maxLength ({pattern.MaxLength}).");
                    }

                    var matches = PatternTokenRegex.Matches(pattern.Pattern);
                    if (matches.Count == 0)
                    {
                        errors.Add($"{ctx}: pattern '{pattern.Pattern}' must reference at least one '{{poolId}}' token.");
                    }

                    foreach (Match match in matches)
                    {
                        var referencedPool = match.Groups[1].Value;
                        if (!poolIds.Contains(referencedPool))
                        {
                            errors.Add($"{ctx}: pattern '{pattern.Pattern}' references unknown pool '{referencedPool}'.");
                        }
                    }
                }
            }

            if (table.UniquenessPolicy is not null)
            {
                if (table.UniquenessPolicy.MaxCollisionRetries < 0)
                {
                    errors.Add($"{ctx}: uniquenessPolicy.maxCollisionRetries must be >= 0.");
                }

                if (!string.IsNullOrWhiteSpace(table.UniquenessPolicy.CollisionSuffixPoolId)
                    && !poolIds.Contains(table.UniquenessPolicy.CollisionSuffixPoolId))
                {
                    errors.Add($"{ctx}: uniquenessPolicy.collisionSuffixPoolId '{table.UniquenessPolicy.CollisionSuffixPoolId}' is not a defined pool.");
                }
            }

            if (table.Migrations is not null)
            {
                ValidateMigrationRemaps(
                    ctx,
                    table.SchemaVersion,
                    table.Migrations.Select(m => (m.FromVersion, m.ToVersion, m.TableIdRemaps)),
                    errors);
            }
        }
    }

    private static void ValidateLootTables(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        var nestedEdges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var table in content.LootTables.Values)
        {
            var ctx = $"LootTables/{table.Id}";
            if (table.SchemaVersion < 1)
            {
                errors.Add($"{ctx}: schemaVersion must be >= 1.");
            }

            if (table.RollsMin < 0 || table.RollsMax < table.RollsMin)
            {
                errors.Add($"{ctx}: invalid roll bounds ({table.RollsMin}..{table.RollsMax}).");
            }

            if (table.MinCr.HasValue && table.MaxCr.HasValue && table.MinCr.Value > table.MaxCr.Value)
            {
                errors.Add($"{ctx}: minCr ({table.MinCr}) > maxCr ({table.MaxCr}).");
            }

            if (table.MinLevel.HasValue && table.MaxLevel.HasValue && table.MinLevel.Value > table.MaxLevel.Value)
            {
                errors.Add($"{ctx}: minLevel ({table.MinLevel}) > maxLevel ({table.MaxLevel}).");
            }

            if (table.CurrencyRolls is not null)
            {
                foreach (var roll in table.CurrencyRolls)
                {
                    if (roll.Chance < 0 || roll.Chance > 1)
                    {
                        errors.Add($"{ctx}: currency roll for {roll.Denomination} chance ({roll.Chance}) must be within [0, 1].");
                    }

                    try
                    {
                        var normalized = roll.DiceNotation.Trim().Replace('D', 'd');
                        if (normalized.Contains('d'))
                        {
                            _ = DiceExpression.Parse(normalized);
                        }
                        else if (!int.TryParse(normalized, System.Globalization.CultureInfo.InvariantCulture, out var constant) || constant < 0)
                        {
                            errors.Add($"{ctx}: currency roll diceNotation '{roll.DiceNotation}' is invalid.");
                        }
                    }
                    catch (Exception)
                    {
                        errors.Add($"{ctx}: currency roll diceNotation '{roll.DiceNotation}' is not valid dice notation.");
                    }
                }
            }

            var valuableIds = new HashSet<string>(StringComparer.Ordinal);
            if (table.Valuables is not null)
            {
                foreach (var valuable in table.Valuables)
                {
                    if (!valuableIds.Add(valuable.Id))
                    {
                        errors.Add($"{ctx}: duplicate valuable id '{valuable.Id}'.");
                    }

                    if (valuable.ValueGp < 1)
                    {
                        errors.Add($"{ctx}/valuable '{valuable.Id}': valueGp must be >= 1.");
                    }

                    if (valuable.Weight < 1)
                    {
                        errors.Add($"{ctx}/valuable '{valuable.Id}': weight must be >= 1.");
                    }

                    if (valuable.MinQuantity < 1 || valuable.MaxQuantity < valuable.MinQuantity)
                    {
                        errors.Add($"{ctx}/valuable '{valuable.Id}': invalid quantity range ({valuable.MinQuantity}..{valuable.MaxQuantity}).");
                    }
                }
            }

            var edges = new List<string>();
            nestedEdges[table.Id] = edges;

            if (table.Entries is null || table.Entries.Count == 0)
            {
                errors.Add($"{ctx}: entries must contain at least one entry.");
            }
            else
            {
                for (var i = 0; i < table.Entries.Count; i++)
                {
                    var entry = table.Entries[i];
                    var entryCtx = $"{ctx}/entries[{i}]";
                    if (entry.Weight < 1)
                    {
                        errors.Add($"{entryCtx}: weight must be >= 1.");
                    }

                    if (entry.MinQuantity < 0 || entry.MaxQuantity < entry.MinQuantity)
                    {
                        errors.Add($"{entryCtx}: invalid quantity range ({entry.MinQuantity}..{entry.MaxQuantity}).");
                    }

                    if (entry.MinLevel.HasValue && entry.MaxLevel.HasValue && entry.MinLevel.Value > entry.MaxLevel.Value)
                    {
                        errors.Add($"{entryCtx}: minLevel ({entry.MinLevel}) > maxLevel ({entry.MaxLevel}).");
                    }

                    switch (entry.EntryKind)
                    {
                        case LootEntryKind.Item:
                            if (string.IsNullOrWhiteSpace(entry.ItemId))
                            {
                                errors.Add($"{entryCtx}: Item entry requires itemId.");
                            }
                            else if (!content.Items.ContainsKey(entry.ItemId))
                            {
                                errors.Add($"{entryCtx}: references unknown item '{entry.ItemId}'.");
                            }

                            if (entry.MinQuantity < 1)
                            {
                                errors.Add($"{entryCtx}: Item entry minQuantity must be >= 1.");
                            }

                            break;

                        case LootEntryKind.NestedTable:
                            if (string.IsNullOrWhiteSpace(entry.NestedLootTableId))
                            {
                                errors.Add($"{entryCtx}: NestedTable entry requires nestedLootTableId.");
                            }
                            else if (!content.LootTables.ContainsKey(entry.NestedLootTableId))
                            {
                                errors.Add($"{entryCtx}: references unknown nested loot table '{entry.NestedLootTableId}'.");
                            }
                            else
                            {
                                edges.Add(entry.NestedLootTableId);
                            }

                            if (entry.MinQuantity < 1)
                            {
                                errors.Add($"{entryCtx}: NestedTable entry minQuantity must be >= 1.");
                            }

                            break;

                        case LootEntryKind.Valuable:
                            if (string.IsNullOrWhiteSpace(entry.ValuableId))
                            {
                                errors.Add($"{entryCtx}: Valuable entry requires valuableId.");
                            }
                            else if (!valuableIds.Contains(entry.ValuableId))
                            {
                                errors.Add($"{entryCtx}: references unknown valuable '{entry.ValuableId}'.");
                            }

                            if (entry.MinQuantity < 1)
                            {
                                errors.Add($"{entryCtx}: Valuable entry minQuantity must be >= 1.");
                            }

                            break;

                        case LootEntryKind.Nothing:
                            break;
                    }

                    if (!string.IsNullOrWhiteSpace(entry.NameTableId) && !content.NameTables.ContainsKey(entry.NameTableId))
                    {
                        errors.Add($"{entryCtx}: references unknown name table '{entry.NameTableId}'.");
                    }

                    if (entry.Condition is not null)
                    {
                        DialogueQuestContentValidator.ValidateEmbeddedCondition(entry.Condition, $"{entryCtx}/condition", content, worldIndex, errors);
                    }
                }
            }

            if (table.Migrations is not null)
            {
                ValidateMigrationRemaps(
                    ctx,
                    table.SchemaVersion,
                    table.Migrations.Select(m => (m.FromVersion, m.ToVersion, m.TableIdRemaps)),
                    errors);
            }
        }

        DetectDirectedCycles("LootTables", nestedEdges, "nested loot table cycle", errors);
    }

    private static void ValidateNpcTemplates(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        foreach (var npc in content.NpcTemplates.Values)
        {
            var ctx = $"NpcTemplates/{npc.Id}";
            if (npc.SchemaVersion < 1)
            {
                errors.Add($"{ctx}: schemaVersion must be >= 1.");
            }

            if (npc.MinLevel < 1 || npc.MaxLevel > 20 || npc.MinLevel > npc.MaxLevel)
            {
                errors.Add($"{ctx}: invalid level range ({npc.MinLevel}..{npc.MaxLevel}).");
            }

            if (npc.CurrencyCpMin < 0 || npc.CurrencyCpMax < npc.CurrencyCpMin)
            {
                errors.Add($"{ctx}: invalid currencyCp range ({npc.CurrencyCpMin}..{npc.CurrencyCpMax}).");
            }

            if (npc.SpeciesIds is null || npc.SpeciesIds.Count == 0)
            {
                errors.Add($"{ctx}: speciesIds must contain at least one species.");
            }
            else
            {
                foreach (var speciesId in npc.SpeciesIds)
                {
                    if (!content.Species.ContainsKey(speciesId))
                    {
                        errors.Add($"{ctx}: references unknown species '{speciesId}'.");
                    }
                }
            }

            if (npc.ClassIds is not null)
            {
                foreach (var classId in npc.ClassIds)
                {
                    if (!content.Classes.ContainsKey(classId))
                    {
                        errors.Add($"{ctx}: references unknown class '{classId}'.");
                    }
                }
            }

            if (npc.BackgroundIds is not null)
            {
                foreach (var backgroundId in npc.BackgroundIds)
                {
                    if (!content.Backgrounds.ContainsKey(backgroundId))
                    {
                        errors.Add($"{ctx}: references unknown background '{backgroundId}'.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(npc.NameTableId) && !content.NameTables.ContainsKey(npc.NameTableId))
            {
                errors.Add($"{ctx}: references unknown name table '{npc.NameTableId}'.");
            }

            if (npc.AbilityMethod == NpcAbilityGenerationMethod.Fixed && npc.FixedAbilities is null)
            {
                errors.Add($"{ctx}: abilityMethod Fixed requires fixedAbilities.");
            }

            if (npc.FixedAbilities is not null)
            {
                var scores = new[]
                {
                    ("strength", npc.FixedAbilities.Strength),
                    ("dexterity", npc.FixedAbilities.Dexterity),
                    ("constitution", npc.FixedAbilities.Constitution),
                    ("intelligence", npc.FixedAbilities.Intelligence),
                    ("wisdom", npc.FixedAbilities.Wisdom),
                    ("charisma", npc.FixedAbilities.Charisma),
                };
                foreach (var (abilityName, score) in scores)
                {
                    if (score < 1 || score > 30)
                    {
                        errors.Add($"{ctx}: fixedAbilities.{abilityName} ({score}) must be within [1, 30].");
                    }
                }
            }

            if (npc.SkillProficiencyIds is not null)
            {
                foreach (var skillId in npc.SkillProficiencyIds)
                {
                    if (!content.Skills.ContainsKey(skillId))
                    {
                        errors.Add($"{ctx}: references unknown skill '{skillId}'.");
                    }
                }
            }

            if (npc.LanguageIds is not null)
            {
                foreach (var languageId in npc.LanguageIds)
                {
                    if (!content.Languages.ContainsKey(languageId))
                    {
                        errors.Add($"{ctx}: references unknown language '{languageId}'.");
                    }
                }
            }

            if (npc.FeatIds is not null)
            {
                foreach (var featId in npc.FeatIds)
                {
                    if (!content.Feats.ContainsKey(featId))
                    {
                        errors.Add($"{ctx}: references unknown feat '{featId}'.");
                    }
                }
            }

            if (npc.SpellIds is not null)
            {
                foreach (var spellId in npc.SpellIds)
                {
                    if (!content.Spells.ContainsKey(spellId))
                    {
                        errors.Add($"{ctx}: references unknown spell '{spellId}'.");
                    }
                }
            }

            if (npc.StartingItemIds is not null)
            {
                foreach (var itemId in npc.StartingItemIds)
                {
                    if (!content.Items.ContainsKey(itemId))
                    {
                        errors.Add($"{ctx}: references unknown starting item '{itemId}'.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(npc.LootTableId) && !content.LootTables.ContainsKey(npc.LootTableId))
            {
                errors.Add($"{ctx}: references unknown loot table '{npc.LootTableId}'.");
            }

            if (!string.IsNullOrWhiteSpace(npc.FactionId) && !allFactionIds.Contains(npc.FactionId))
            {
                errors.Add($"{ctx}: references unknown faction '{npc.FactionId}'.");
            }

            if (npc.Schedule is not null)
            {
                foreach (var slot in npc.Schedule)
                {
                    if (slot.StartHour < 0 || slot.StartHour > 23 || slot.EndHour < 0 || slot.EndHour > 23)
                    {
                        errors.Add($"{ctx}: schedule slot '{slot.Activity}' hours ({slot.StartHour}..{slot.EndHour}) must be within [0, 23].");
                    }

                    if (string.IsNullOrWhiteSpace(slot.Activity) || string.IsNullOrWhiteSpace(slot.LocationTag))
                    {
                        errors.Add($"{ctx}: schedule slot requires non-empty activity and locationTag.");
                    }
                }
            }

            if (npc.DialogueIds is not null)
            {
                foreach (var dialogueId in npc.DialogueIds)
                {
                    if (!content.Dialogues.ContainsKey(dialogueId) && !content.DialogueArchetypes.ContainsKey(dialogueId))
                    {
                        errors.Add($"{ctx}: references unknown dialogue '{dialogueId}'.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(npc.MerchantId) && !content.Merchants.ContainsKey(npc.MerchantId) && !content.MerchantArchetypes.ContainsKey(npc.MerchantId))
            {
                errors.Add($"{ctx}: references unknown merchant '{npc.MerchantId}'.");
            }

            if (npc.QuestTemplateIds is not null)
            {
                foreach (var questTemplateId in npc.QuestTemplateIds)
                {
                    if (!content.QuestTemplates.ContainsKey(questTemplateId))
                    {
                        errors.Add($"{ctx}: references unknown quest template '{questTemplateId}'.");
                    }
                }
            }

            if (npc.ServiceIds is not null)
            {
                foreach (var serviceId in npc.ServiceIds)
                {
                    if (!content.Services.ContainsKey(serviceId))
                    {
                        errors.Add($"{ctx}: references unknown service '{serviceId}'.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(npc.UniqueOverrideNpcId) && !worldIndex.Npcs.ContainsKey(npc.UniqueOverrideNpcId))
            {
                errors.Add($"{ctx}: references unknown uniqueOverrideNpcId '{npc.UniqueOverrideNpcId}'.");
            }

            if (npc.Migrations is not null)
            {
                ValidateMigrationRemaps(
                    ctx,
                    npc.SchemaVersion,
                    npc.Migrations.Select(m => (m.FromVersion, m.ToVersion, m.TemplateIdRemaps)),
                    errors);
            }
        }
    }

    private static void ValidateWorldgenThemes(GameContent content, List<string> errors)
    {
        foreach (var theme in content.WorldgenThemes.Values)
        {
            var ctx = $"WorldgenThemes/{theme.Id}";
            if (theme.SchemaVersion < 1)
            {
                errors.Add($"{ctx}: schemaVersion must be >= 1.");
            }

            if (!string.IsNullOrWhiteSpace(theme.DefaultNameTableId) && !content.NameTables.ContainsKey(theme.DefaultNameTableId))
            {
                errors.Add($"{ctx}: references unknown defaultNameTableId '{theme.DefaultNameTableId}'.");
            }

            if (!string.IsNullOrWhiteSpace(theme.DefaultFallbackSceneId) && !content.Scenes.ContainsKey(theme.DefaultFallbackSceneId))
            {
                errors.Add($"{ctx}: references unknown defaultFallbackSceneId '{theme.DefaultFallbackSceneId}'.");
            }

            var paletteSymbols = new HashSet<string>(StringComparer.Ordinal);
            if (theme.TerrainPalette is null || theme.TerrainPalette.Count == 0)
            {
                errors.Add($"{ctx}: terrainPalette must contain at least one entry.");
            }
            else
            {
                foreach (var tile in theme.TerrainPalette)
                {
                    if (string.IsNullOrEmpty(tile.Symbol) || tile.Symbol.Length != 1)
                    {
                        errors.Add($"{ctx}: terrainPalette symbol '{tile.Symbol}' must be a single character.");
                    }
                    else if (!paletteSymbols.Add(tile.Symbol))
                    {
                        errors.Add($"{ctx}: duplicate terrainPalette symbol '{tile.Symbol}'.");
                    }

                    if (!string.IsNullOrWhiteSpace(tile.LightSourceId) && !content.LightSources.ContainsKey(tile.LightSourceId))
                    {
                        errors.Add($"{ctx}: terrainPalette symbol '{tile.Symbol}' references unknown lightSourceId '{tile.LightSourceId}'.");
                    }
                }
            }

            var biomeIds = new HashSet<string>(StringComparer.Ordinal);
            if (theme.Biomes is null || theme.Biomes.Count == 0)
            {
                errors.Add($"{ctx}: biomes must contain at least one biome.");
            }
            else
            {
                foreach (var biome in theme.Biomes)
                {
                    if (!biomeIds.Add(biome.Id))
                    {
                        errors.Add($"{ctx}: duplicate biome id '{biome.Id}'.");
                    }

                    if (biome.TravelSpeedModifier <= 0)
                    {
                        errors.Add($"{ctx}/biome '{biome.Id}': travelSpeedModifier must be > 0.");
                    }

                    if (biome.TerrainWeights is null || biome.TerrainWeights.Count == 0)
                    {
                        errors.Add($"{ctx}/biome '{biome.Id}': terrainWeights must not be empty.");
                    }
                    else
                    {
                        foreach (var tw in biome.TerrainWeights)
                        {
                            if (!paletteSymbols.Contains(tw.Symbol))
                            {
                                errors.Add($"{ctx}/biome '{biome.Id}': terrainWeight references undefined palette symbol '{tw.Symbol}'.");
                            }

                            if (tw.Weight < 1)
                            {
                                errors.Add($"{ctx}/biome '{biome.Id}': terrainWeight for '{tw.Symbol}' must be >= 1.");
                            }
                        }
                    }

                    if (biome.HazardIds is not null)
                    {
                        foreach (var hazardId in biome.HazardIds)
                        {
                            if (!content.Hazards.ContainsKey(hazardId))
                            {
                                errors.Add($"{ctx}/biome '{biome.Id}': references unknown hazard '{hazardId}'.");
                            }
                        }
                    }

                    if (biome.EncounterTableIds is not null)
                    {
                        foreach (var tableId in biome.EncounterTableIds)
                        {
                            if (!content.EncounterTables.ContainsKey(tableId))
                            {
                                errors.Add($"{ctx}/biome '{biome.Id}': references unknown encounter table '{tableId}'.");
                            }
                        }
                    }
                }
            }

            if (theme.RegionRules is not null)
            {
                if (theme.RegionRules.ChunkWidth < 4 || theme.RegionRules.ChunkHeight < 4)
                {
                    errors.Add($"{ctx}: regionRules chunk dimensions must be >= 4x4.");
                }

                if (theme.RegionRules.MinRegions < 1 || theme.RegionRules.MaxRegions < theme.RegionRules.MinRegions)
                {
                    errors.Add($"{ctx}: regionRules invalid region count range ({theme.RegionRules.MinRegions}..{theme.RegionRules.MaxRegions}).");
                }

                if (theme.RegionRules.MinRoutesPerRegion < 1 || theme.RegionRules.MaxRoutesPerRegion < theme.RegionRules.MinRoutesPerRegion)
                {
                    errors.Add($"{ctx}: regionRules invalid route count range ({theme.RegionRules.MinRoutesPerRegion}..{theme.RegionRules.MaxRoutesPerRegion}).");
                }
            }

            if (theme.Budget is null)
            {
                errors.Add($"{ctx}: budget is required.");
            }
            else
            {
                if (theme.Budget.MinLevel < 1 || theme.Budget.MaxLevel > 20 || theme.Budget.MinLevel > theme.Budget.MaxLevel)
                {
                    errors.Add($"{ctx}: budget invalid level range ({theme.Budget.MinLevel}..{theme.Budget.MaxLevel}).");
                }

                if (theme.Budget.MaxChunkCount < 1 || theme.Budget.MaxSitesPerRegion < 1)
                {
                    errors.Add($"{ctx}: budget maxChunkCount and maxSitesPerRegion must be >= 1.");
                }

                if (theme.Budget.MaxEncountersPerSite < 0 || theme.Budget.MaxTrapsPerSite < 0 || theme.Budget.MaxRetries < 0)
                {
                    errors.Add($"{ctx}: budget counts and maxRetries must be >= 0.");
                }
            }

            var siteTemplateIds = new HashSet<string>(StringComparer.Ordinal);
            if (theme.SiteTemplates is null || theme.SiteTemplates.Count == 0)
            {
                errors.Add($"{ctx}: siteTemplates must contain at least one site template.");
            }
            else
            {
                foreach (var site in theme.SiteTemplates)
                {
                    var siteCtx = $"{ctx}/site '{site.Id}'";
                    if (!siteTemplateIds.Add(site.Id))
                    {
                        errors.Add($"{ctx}: duplicate site template id '{site.Id}'.");
                    }

                    if (site.MinRooms < 1 || site.MaxRooms < site.MinRooms)
                    {
                        errors.Add($"{siteCtx}: invalid room count range ({site.MinRooms}..{site.MaxRooms}).");
                    }

                    if (site.MinRoomSize < 2 || site.MaxRoomSize < site.MinRoomSize)
                    {
                        errors.Add($"{siteCtx}: invalid room size range ({site.MinRoomSize}..{site.MaxRoomSize}).");
                    }

                    if (site.CorridorWidth < 1 || site.ElevationLayers < 1)
                    {
                        errors.Add($"{siteCtx}: corridorWidth and elevationLayers must be >= 1.");
                    }

                    if (site.BiomeIds is not null)
                    {
                        foreach (var biomeId in site.BiomeIds)
                        {
                            if (!biomeIds.Contains(biomeId))
                            {
                                errors.Add($"{siteCtx}: references undefined theme biome '{biomeId}'.");
                            }
                        }
                    }

                    if (site.TrapIds is not null)
                    {
                        foreach (var trapId in site.TrapIds)
                        {
                            if (!content.Traps.ContainsKey(trapId))
                            {
                                errors.Add($"{siteCtx}: references unknown trap '{trapId}'.");
                            }
                        }
                    }

                    if (site.LightSourceIds is not null)
                    {
                        foreach (var lightId in site.LightSourceIds)
                        {
                            if (!content.LightSources.ContainsKey(lightId))
                            {
                                errors.Add($"{siteCtx}: references unknown light source '{lightId}'.");
                            }
                        }
                    }

                    if (site.HazardIds is not null)
                    {
                        foreach (var hazardId in site.HazardIds)
                        {
                            if (!content.Hazards.ContainsKey(hazardId))
                            {
                                errors.Add($"{siteCtx}: references unknown hazard '{hazardId}'.");
                            }
                        }
                    }

                    if (site.EncounterTableIds is not null)
                    {
                        foreach (var tableId in site.EncounterTableIds)
                        {
                            if (!content.EncounterTables.ContainsKey(tableId))
                            {
                                errors.Add($"{siteCtx}: references unknown encounter table '{tableId}'.");
                            }
                        }
                    }

                    if (site.LootTableIds is not null)
                    {
                        foreach (var lootId in site.LootTableIds)
                        {
                            if (!content.LootTables.ContainsKey(lootId))
                            {
                                errors.Add($"{siteCtx}: references unknown loot table '{lootId}'.");
                            }
                        }
                    }

                    if (site.NpcTemplateIds is not null)
                    {
                        foreach (var npcId in site.NpcTemplateIds)
                        {
                            if (!content.NpcTemplates.ContainsKey(npcId))
                            {
                                errors.Add($"{siteCtx}: references unknown NPC template '{npcId}'.");
                            }
                        }
                    }

                    if (site.MerchantIds is not null)
                    {
                        foreach (var merchantId in site.MerchantIds)
                        {
                            if (!content.Merchants.ContainsKey(merchantId) && !content.MerchantArchetypes.ContainsKey(merchantId))
                            {
                                errors.Add($"{siteCtx}: references unknown merchant '{merchantId}'.");
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(site.NameTableId) && !content.NameTables.ContainsKey(site.NameTableId))
                    {
                        errors.Add($"{siteCtx}: references unknown name table '{site.NameTableId}'.");
                    }

                    if (!string.IsNullOrWhiteSpace(site.FallbackSceneId) && !content.Scenes.ContainsKey(site.FallbackSceneId))
                    {
                        errors.Add($"{siteCtx}: references unknown fallback scene '{site.FallbackSceneId}'.");
                    }
                }
            }

            if (theme.Triggers is not null)
            {
                var triggerIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var trigger in theme.Triggers)
                {
                    if (!triggerIds.Add(trigger.Id))
                    {
                        errors.Add($"{ctx}: duplicate trigger id '{trigger.Id}'.");
                    }

                    if (string.IsNullOrWhiteSpace(trigger.ScopeKeyPrefix))
                    {
                        errors.Add($"{ctx}/trigger '{trigger.Id}': scopeKeyPrefix must not be empty.");
                    }

                    if (trigger.CooldownHours < 0 || trigger.MaxGeneratedPerTrigger < 1)
                    {
                        errors.Add($"{ctx}/trigger '{trigger.Id}': invalid cooldownHours or maxGeneratedPerTrigger.");
                    }

                    if (!string.IsNullOrWhiteSpace(trigger.TargetSiteTemplateId)
                        && !siteTemplateIds.Contains(trigger.TargetSiteTemplateId))
                    {
                        errors.Add($"{ctx}/trigger '{trigger.Id}': references undefined site template '{trigger.TargetSiteTemplateId}'.");
                    }
                }
            }

            if (theme.Migrations is not null)
            {
                ValidateMigrationRemaps(
                    ctx,
                    theme.SchemaVersion,
                    theme.Migrations.Select(m => (m.FromVersion, m.ToVersion, m.ThemeIdRemaps)),
                    errors);
            }
        }
    }

    private static void ValidateQuestTemplates(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        var chainEdges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var quest in content.QuestTemplates.Values)
        {
            var ctx = $"QuestTemplates/{quest.Id}";
            if (quest.SchemaVersion < 1)
            {
                errors.Add($"{ctx}: schemaVersion must be >= 1.");
            }

            if (quest.MinLevel < 1 || quest.MaxLevel > 20 || quest.MinLevel > quest.MaxLevel)
            {
                errors.Add($"{ctx}: invalid level range ({quest.MinLevel}..{quest.MaxLevel}).");
            }

            if (quest.Weight < 1)
            {
                errors.Add($"{ctx}: weight must be >= 1.");
            }

            if (quest.CooldownHours < 0)
            {
                errors.Add($"{ctx}: cooldownHours must be >= 0.");
            }

            if (quest.TimeLimitHours.HasValue && quest.TimeLimitHours.Value < 1)
            {
                errors.Add($"{ctx}: timeLimitHours must be >= 1 when specified.");
            }

            if (quest.WorldgenThemeIds is not null)
            {
                foreach (var themeId in quest.WorldgenThemeIds)
                {
                    if (!content.WorldgenThemes.ContainsKey(themeId))
                    {
                        errors.Add($"{ctx}: references unknown worldgen theme '{themeId}'.");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(quest.NameTableId) && !content.NameTables.ContainsKey(quest.NameTableId))
            {
                errors.Add($"{ctx}: references unknown name table '{quest.NameTableId}'.");
            }

            if (quest.Preconditions is not null)
            {
                for (var i = 0; i < quest.Preconditions.Count; i++)
                {
                    DialogueQuestContentValidator.ValidateEmbeddedCondition(quest.Preconditions[i], $"{ctx}/preconditions[{i}]", content, worldIndex, errors);
                }
            }

            var slotIds = new HashSet<string>(StringComparer.Ordinal);
            if (quest.TargetSelectors is null || quest.TargetSelectors.Count == 0)
            {
                errors.Add($"{ctx}: targetSelectors must contain at least one selector.");
            }
            else
            {
                foreach (var selector in quest.TargetSelectors)
                {
                    var selCtx = $"{ctx}/selector '{selector.SlotId}'";
                    if (!slotIds.Add(selector.SlotId))
                    {
                        errors.Add($"{ctx}: duplicate target selector slotId '{selector.SlotId}'.");
                    }

                    if (selector.MinCr.HasValue && selector.MaxCr.HasValue && selector.MinCr.Value > selector.MaxCr.Value)
                    {
                        errors.Add($"{selCtx}: minCr ({selector.MinCr}) > maxCr ({selector.MaxCr}).");
                    }

                    if (selector.MonsterIds is not null)
                    {
                        foreach (var monsterId in selector.MonsterIds)
                        {
                            if (!content.Monsters.ContainsKey(monsterId))
                            {
                                errors.Add($"{selCtx}: references unknown monster '{monsterId}'.");
                            }
                        }
                    }

                    if (selector.RegionIds is not null)
                    {
                        foreach (var regionId in selector.RegionIds)
                        {
                            if (!worldIndex.Regions.ContainsKey(regionId))
                            {
                                errors.Add($"{selCtx}: references unknown region '{regionId}'.");
                            }
                        }
                    }

                    if (selector.NpcIds is not null)
                    {
                        foreach (var npcId in selector.NpcIds)
                        {
                            if (!worldIndex.Npcs.ContainsKey(npcId))
                            {
                                errors.Add($"{selCtx}: references unknown NPC '{npcId}'.");
                            }
                        }
                    }

                    if (selector.NpcTemplateIds is not null)
                    {
                        foreach (var npcTemplateId in selector.NpcTemplateIds)
                        {
                            if (!content.NpcTemplates.ContainsKey(npcTemplateId))
                            {
                                errors.Add($"{selCtx}: references unknown NPC template '{npcTemplateId}'.");
                            }
                        }
                    }

                    if (selector.ItemIds is not null)
                    {
                        foreach (var itemId in selector.ItemIds)
                        {
                            if (!content.Items.ContainsKey(itemId))
                            {
                                errors.Add($"{selCtx}: references unknown item '{itemId}'.");
                            }
                        }
                    }

                    if (selector.MerchantIds is not null)
                    {
                        foreach (var merchantId in selector.MerchantIds)
                        {
                            if (!content.Merchants.ContainsKey(merchantId) && !content.MerchantArchetypes.ContainsKey(merchantId))
                            {
                                errors.Add($"{selCtx}: references unknown merchant '{merchantId}'.");
                            }
                        }
                    }

                    if (selector.FactionIds is not null)
                    {
                        foreach (var factionId in selector.FactionIds)
                        {
                            if (!allFactionIds.Contains(factionId))
                            {
                                errors.Add($"{selCtx}: references unknown faction '{factionId}'.");
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(selector.FallbackSceneId) && !content.Scenes.ContainsKey(selector.FallbackSceneId))
                    {
                        errors.Add($"{selCtx}: references unknown fallback scene '{selector.FallbackSceneId}'.");
                    }
                }
            }

            var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
            if (quest.Objectives is null || quest.Objectives.Count == 0)
            {
                errors.Add($"{ctx}: objectives must contain at least one objective.");
            }
            else
            {
                foreach (var obj in quest.Objectives)
                {
                    var objCtx = $"{ctx}/objective '{obj.Id}'";
                    if (!objectiveIds.Add(obj.Id))
                    {
                        errors.Add($"{ctx}: duplicate objective id '{obj.Id}'.");
                    }

                    if (!slotIds.Contains(obj.TargetSlotId))
                    {
                        errors.Add($"{objCtx}: references undefined targetSlotId '{obj.TargetSlotId}'.");
                    }

                    if (obj.CountMin < 1 || obj.CountMax < obj.CountMin)
                    {
                        errors.Add($"{objCtx}: invalid count range ({obj.CountMin}..{obj.CountMax}).");
                    }

                    if (!string.IsNullOrWhiteSpace(obj.CraftingRecipeId) && !content.CraftingRecipes.ContainsKey(obj.CraftingRecipeId))
                    {
                        errors.Add($"{objCtx}: references unknown crafting recipe '{obj.CraftingRecipeId}'.");
                    }

                    if (obj.ObjectiveType == QuestTemplateObjectiveType.Deliver)
                    {
                        if (string.IsNullOrWhiteSpace(obj.DeliveryItemId))
                        {
                            errors.Add($"{objCtx}: Deliver objectives require deliveryItemId.");
                        }
                        else if (!content.Items.ContainsKey(obj.DeliveryItemId))
                        {
                            errors.Add($"{objCtx}: references unknown deliveryItemId '{obj.DeliveryItemId}'.");
                        }

                        if (obj.DeliveryQuantity < 1)
                        {
                            errors.Add($"{objCtx}: deliveryQuantity must be >= 1.");
                        }

                        var source = (obj.DeliverySource ?? string.Empty).Trim().ToLowerInvariant();
                        if (source.Length == 0)
                        {
                            errors.Add($"{objCtx}: Deliver objectives require deliverySource (courier, craft, buy, or hunt).");
                        }
                        else if (source != "courier" && source != "craft" && source != "buy" && source != "hunt")
                        {
                            errors.Add($"{objCtx}: unknown deliverySource '{obj.DeliverySource}'.");
                        }
                        else if (source == "courier")
                        {
                            if (!obj.DeliveryGrantOnAccept)
                            {
                                errors.Add($"{objCtx}: courier deliverySource requires deliveryGrantOnAccept=true.");
                            }
                        }
                        else
                        {
                            if (obj.DeliveryGrantOnAccept)
                            {
                                errors.Add($"{objCtx}: deliverySource '{source}' must not combine with deliveryGrantOnAccept=true.");
                            }

                            if (source == "craft" &&
                                !content.CraftingRecipes.Values.Any(recipe => string.Equals(recipe.OutputItemId, obj.DeliveryItemId, StringComparison.OrdinalIgnoreCase)))
                            {
                                errors.Add($"{objCtx}: craft delivery item '{obj.DeliveryItemId}' has no crafting recipe source.");
                            }
                            else if (source == "buy" && !HasMerchantSource(content, obj.DeliveryItemId!))
                            {
                                errors.Add($"{objCtx}: buy delivery item '{obj.DeliveryItemId}' is not stocked by any merchant archetype.");
                            }
                            else if (source == "hunt")
                            {
                                if (!quest.Objectives.Any(candidate => candidate.ObjectiveType == QuestTemplateObjectiveType.Kill))
                                {
                                    errors.Add($"{objCtx}: hunt deliverySource requires a linked Kill objective that yields the item.");
                                }

                                if (string.IsNullOrWhiteSpace(obj.DeliveryItemId) || !content.Items.ContainsKey(obj.DeliveryItemId!))
                                {
                                    errors.Add($"{objCtx}: hunt deliverySource requires a valid deliveryItemId.");
                                }
                            }
                            else if (source is "craft" or "buy" &&
                                     !string.IsNullOrWhiteSpace(obj.DeliveryItemId) &&
                                     !HasObtainableSource(content, obj.DeliveryItemId!))
                            {
                                errors.Add($"{objCtx}: delivery item '{obj.DeliveryItemId}' has no content-defined source (merchant stock, crafting recipe, or loot table).");
                            }
                        }

                        if (source == "courier" &&
                            !string.IsNullOrWhiteSpace(obj.DeliveryItemId) &&
                            content.Items.ContainsKey(obj.DeliveryItemId) &&
                            !HasObtainableSource(content, obj.DeliveryItemId!) &&
                            !obj.DeliveryGrantOnAccept)
                        {
                            errors.Add($"{objCtx}: courier delivery item '{obj.DeliveryItemId}' requires deliveryGrantOnAccept=true.");
                        }
                    }
                }
            }

            if (quest.Rewards is null)
            {
                errors.Add($"{ctx}: rewards is required.");
            }
            else
            {
                if (quest.Rewards.XpMin < 0 || quest.Rewards.XpMax < quest.Rewards.XpMin)
                {
                    errors.Add($"{ctx}: invalid rewards XP range ({quest.Rewards.XpMin}..{quest.Rewards.XpMax}).");
                }

                if (quest.Rewards.CurrencyCpMin < 0 || quest.Rewards.CurrencyCpMax < quest.Rewards.CurrencyCpMin)
                {
                    errors.Add($"{ctx}: invalid rewards currencyCp range ({quest.Rewards.CurrencyCpMin}..{quest.Rewards.CurrencyCpMax}).");
                }

                if (quest.Rewards.LootTableIds is not null)
                {
                    foreach (var lootId in quest.Rewards.LootTableIds)
                    {
                        if (!content.LootTables.ContainsKey(lootId))
                        {
                            errors.Add($"{ctx}: rewards references unknown loot table '{lootId}'.");
                        }
                    }
                }

                if (quest.Rewards.GuaranteedItemIds is not null)
                {
                    foreach (var itemId in quest.Rewards.GuaranteedItemIds)
                    {
                        if (!content.Items.ContainsKey(itemId))
                        {
                            errors.Add($"{ctx}: rewards references unknown item '{itemId}'.");
                        }
                    }
                }

                if (quest.Rewards.FactionReputationChanges is not null)
                {
                    foreach (var delta in quest.Rewards.FactionReputationChanges)
                    {
                        if (!allFactionIds.Contains(delta.FactionId))
                        {
                            errors.Add($"{ctx}: rewards references unknown faction '{delta.FactionId}'.");
                        }
                    }
                }

                if (quest.Rewards.UnlockQuestTemplateIds is not null)
                {
                    foreach (var unlockId in quest.Rewards.UnlockQuestTemplateIds)
                    {
                        if (!content.QuestTemplates.ContainsKey(unlockId))
                        {
                            errors.Add($"{ctx}: rewards references unknown unlockQuestTemplateId '{unlockId}'.");
                        }
                    }
                }

                if (quest.Rewards.Effects is not null)
                {
                    DialogueQuestContentValidator.ValidateEmbeddedEffects(quest.Rewards.Effects, $"{ctx}/rewards/effects", content, worldIndex, errors);
                }
            }

            var edges = new List<string>();
            chainEdges[quest.Id] = edges;

            if (quest.PrerequisiteQuestIds is not null)
            {
                foreach (var prereqQuestId in quest.PrerequisiteQuestIds)
                {
                    if (!content.Quests.ContainsKey(prereqQuestId))
                    {
                        errors.Add($"{ctx}: references unknown prerequisiteQuestId '{prereqQuestId}'.");
                    }
                }
            }

            if (quest.PrerequisiteTemplateIds is not null)
            {
                foreach (var prereqTemplateId in quest.PrerequisiteTemplateIds)
                {
                    if (!content.QuestTemplates.ContainsKey(prereqTemplateId))
                    {
                        errors.Add($"{ctx}: references unknown prerequisiteTemplateId '{prereqTemplateId}'.");
                    }
                    else
                    {
                        edges.Add(prereqTemplateId);
                    }
                }
            }

            if (quest.FollowUpTemplateIds is not null)
            {
                foreach (var followUpId in quest.FollowUpTemplateIds)
                {
                    if (!content.QuestTemplates.ContainsKey(followUpId))
                    {
                        errors.Add($"{ctx}: references unknown followUpTemplateId '{followUpId}'.");
                    }
                }
            }

            if (quest.Migrations is not null)
            {
                ValidateMigrationRemaps(
                    ctx,
                    quest.SchemaVersion,
                    quest.Migrations.Select(m => (m.FromVersion, m.ToVersion, m.TemplateIdRemaps)),
                    errors);
            }
        }

        DetectDirectedCycles("QuestTemplates", chainEdges, "quest template prerequisite cycle", errors);
    }

    private static bool HasObtainableSource(GameContent content, string itemId)
        => content.CraftingRecipes.Values.Any(recipe => string.Equals(recipe.OutputItemId, itemId, StringComparison.OrdinalIgnoreCase)) ||
           HasMerchantSource(content, itemId) ||
           content.LootTables.Values.Any(table =>
               table.Entries.Any(entry => string.Equals(entry.ItemId, itemId, StringComparison.OrdinalIgnoreCase)));

    private static bool HasMerchantSource(GameContent content, string itemId)
    {
        foreach (var archetype in content.MerchantArchetypes.Values)
        {
            if (archetype.StockEntries is null)
            {
                continue;
            }

            foreach (var entry in archetype.StockEntries)
            {
                if (string.Equals(entry.ItemId, itemId, StringComparison.OrdinalIgnoreCase) ||
                    entry.ItemIds?.Any(id => string.Equals(id, itemId, StringComparison.OrdinalIgnoreCase)) == true)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void DetectDirectedCycles(
        string prefix,
        Dictionary<string, List<string>> graph,
        string cycleLabel,
        List<string> errors)
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal); // 0 = unvisited, 1 = visiting, 2 = done
        var reported = new HashSet<string>(StringComparer.Ordinal);

        void Dfs(string node)
        {
            state[node] = 1;
            if (graph.TryGetValue(node, out var neighbors))
            {
                foreach (var next in neighbors)
                {
                    var nextState = state.GetValueOrDefault(next);
                    if (nextState == 1)
                    {
                        if (reported.Add(next))
                        {
                            errors.Add($"{prefix}/{node}: {cycleLabel} detected involving '{next}'.");
                        }
                    }
                    else if (nextState == 0)
                    {
                        Dfs(next);
                    }
                }
            }

            state[node] = 2;
        }

        foreach (var node in graph.Keys)
        {
            if (state.GetValueOrDefault(node) == 0)
            {
                Dfs(node);
            }
        }
    }
}
// <copyright file="MerchantEconomyContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>
/// Pure content validator for Merchant, Service &amp; Economy structured content:
/// merchants/shops, stock entries &amp; profiles, restock schedules, operating hours,
/// trade/haggle/fence policies, SRD &amp; custom services (spellcasting, training, etc.),
/// crafting recipes &amp; special orders, economy policies, pricing modifiers, and migrations.
/// Shared by Engine.Core tests, ContentPipeline, and ModTool.
/// </summary>
public static class MerchantEconomyContentValidator
{
    /// <summary>
    /// Validates all merchant, service, crafting recipe, and economy policy definitions in <paramref name="content"/>.
    /// </summary>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Empty list when valid; otherwise all discovered validation errors.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        if (content.Merchants.Count == 0
            && content.Services.Count == 0
            && content.CraftingRecipes.Count == 0
            && content.EconomyPolicies.Count == 0)
        {
            return errors;
        }

        var worldIndex = DialogueQuestContentValidator.CreateWorldIndexForExternalValidation(content);
        var allFactionIds = new HashSet<string>(worldIndex.Factions.Keys, StringComparer.Ordinal);
        foreach (var faction in content.Factions.Values)
        {
            allFactionIds.Add(faction.Id);
        }

        ValidateEconomyPolicies(content, worldIndex, allFactionIds, errors);
        ValidateServices(content, worldIndex, allFactionIds, errors);
        ValidateCraftingRecipes(content, worldIndex, errors);
        ValidateMerchants(content, worldIndex, allFactionIds, errors);
        return errors;
    }

    /// <summary>
    /// Resolves a possibly legacy merchant id through declared migration remaps.
    /// </summary>
    /// <param name="merchantId">Original or current merchant id.</param>
    /// <param name="merchants">Loaded merchant definitions.</param>
    /// <returns>Canonical remapped merchant id.</returns>
    public static string ResolveMigratedMerchantId(string merchantId, IEnumerable<MerchantDefinition> merchants)
    {
        ArgumentNullException.ThrowIfNull(merchantId);
        ArgumentNullException.ThrowIfNull(merchants);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var merchant in merchants)
        {
            if (merchant.Migrations is null)
            {
                continue;
            }

            foreach (var migration in merchant.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.MerchantIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.MerchantIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return FollowRemapChain(merchantId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy service id through declared migration remaps.
    /// </summary>
    /// <param name="serviceId">Original or current service id.</param>
    /// <param name="services">Loaded service definitions.</param>
    /// <param name="merchants">Optional loaded merchant definitions.</param>
    /// <returns>Canonical remapped service id.</returns>
    public static string ResolveMigratedServiceId(
        string serviceId,
        IEnumerable<ServiceDefinition> services,
        IEnumerable<MerchantDefinition>? merchants = null)
    {
        ArgumentNullException.ThrowIfNull(serviceId);
        ArgumentNullException.ThrowIfNull(services);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var service in services)
        {
            if (service.Migrations is null)
            {
                continue;
            }

            foreach (var migration in service.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.ServiceIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.ServiceIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        if (merchants is not null)
        {
            foreach (var merchant in merchants)
            {
                if (merchant.Migrations is null)
                {
                    continue;
                }

                foreach (var migration in merchant.Migrations.OrderBy(m => m.FromVersion))
                {
                    if (migration.ServiceIdRemaps is null)
                    {
                        continue;
                    }

                    foreach (var kvp in migration.ServiceIdRemaps)
                    {
                        remaps[kvp.Key] = kvp.Value;
                    }
                }
            }
        }

        return FollowRemapChain(serviceId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy crafting recipe id through declared migration remaps.
    /// </summary>
    /// <param name="recipeId">Original or current recipe id.</param>
    /// <param name="recipes">Loaded crafting recipe definitions.</param>
    /// <param name="merchants">Optional loaded merchant definitions.</param>
    /// <returns>Canonical remapped recipe id.</returns>
    public static string ResolveMigratedRecipeId(
        string recipeId,
        IEnumerable<CraftingRecipeDefinition> recipes,
        IEnumerable<MerchantDefinition>? merchants = null)
    {
        ArgumentNullException.ThrowIfNull(recipeId);
        ArgumentNullException.ThrowIfNull(recipes);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var recipe in recipes)
        {
            if (recipe.Migrations is null)
            {
                continue;
            }

            foreach (var migration in recipe.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.RecipeIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.RecipeIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        if (merchants is not null)
        {
            foreach (var merchant in merchants)
            {
                if (merchant.Migrations is null)
                {
                    continue;
                }

                foreach (var migration in merchant.Migrations.OrderBy(m => m.FromVersion))
                {
                    if (migration.RecipeIdRemaps is null)
                    {
                        continue;
                    }

                    foreach (var kvp in migration.RecipeIdRemaps)
                    {
                        remaps[kvp.Key] = kvp.Value;
                    }
                }
            }
        }

        return FollowRemapChain(recipeId, remaps);
    }

    /// <summary>
    /// Resolves a possibly legacy economy policy id through declared migration remaps.
    /// </summary>
    /// <param name="policyId">Original or current economy policy id.</param>
    /// <param name="policies">Loaded economy policy definitions.</param>
    /// <returns>Canonical remapped economy policy id.</returns>
    public static string ResolveMigratedEconomyPolicyId(string policyId, IEnumerable<EconomyPolicyDefinition> policies)
    {
        ArgumentNullException.ThrowIfNull(policyId);
        ArgumentNullException.ThrowIfNull(policies);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var policy in policies)
        {
            if (policy.Migrations is null)
            {
                continue;
            }

            foreach (var migration in policy.Migrations.OrderBy(m => m.FromVersion))
            {
                if (migration.PolicyIdRemaps is null)
                {
                    continue;
                }

                foreach (var kvp in migration.PolicyIdRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        return FollowRemapChain(policyId, remaps);
    }

    private static string FollowRemapChain(string id, Dictionary<string, string> remaps)
    {
        var current = id;
        var visited = new HashSet<string>(StringComparer.Ordinal) { current };
        while (remaps.TryGetValue(current, out var next) && !string.IsNullOrWhiteSpace(next))
        {
            if (!visited.Add(next))
            {
                break;
            }

            current = next;
        }

        return current;
    }

    private static void ValidateEconomyPolicies(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        var defaultCount = 0;
        var allPolicyRemaps = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var policy in content.EconomyPolicies.Values)
        {
            var prefix = $"EconomyPolicy '{policy.Id}'";
            if (string.IsNullOrWhiteSpace(policy.Id))
            {
                errors.Add("EconomyPolicy has empty id.");
            }

            if (string.IsNullOrWhiteSpace(policy.Name))
            {
                errors.Add($"{prefix}: name is required.");
            }

            ValidateLocalizationKey(policy.NameKey, worldIndex, $"{prefix}.nameKey", errors);
            ValidateLocalizationKey(policy.DescriptionKey, worldIndex, $"{prefix}.descriptionKey", errors);

            if (policy.IsDefault)
            {
                defaultCount++;
            }

            if (policy.Settings is null)
            {
                errors.Add($"{prefix}: settings block is required.");
            }
            else
            {
                var s = policy.Settings;
                if (s.DefaultBuyPriceMultiplier <= 0.0)
                {
                    errors.Add($"{prefix}: defaultBuyPriceMultiplier must be > 0.");
                }

                if (s.DefaultEquipmentSellFraction < 0.0 || s.DefaultEquipmentSellFraction > 2.0)
                {
                    errors.Add($"{prefix}: defaultEquipmentSellFraction must be between 0 and 2.");
                }

                if (s.DefaultValuablesSellFraction < 0.0 || s.DefaultValuablesSellFraction > 2.0)
                {
                    errors.Add($"{prefix}: defaultValuablesSellFraction must be between 0 and 2.");
                }

                if (s.DefaultMagicItemSellFraction < 0.0 || s.DefaultMagicItemSellFraction > 2.0)
                {
                    errors.Add($"{prefix}: defaultMagicItemSellFraction must be between 0 and 2.");
                }

                if (s.MinPriceMultiplier <= 0.0)
                {
                    errors.Add($"{prefix}: minPriceMultiplier must be > 0.");
                }

                if (s.MaxPriceMultiplier < s.MinPriceMultiplier)
                {
                    errors.Add($"{prefix}: maxPriceMultiplier ({s.MaxPriceMultiplier}) must be >= minPriceMultiplier ({s.MinPriceMultiplier}).");
                }
            }

            if (policy.SpellcastingServiceTable is not null)
            {
                var seenLevels = new HashSet<int>();
                var ordered = policy.SpellcastingServiceTable.OrderBy(t => t.SpellLevel).ToList();
                var prevCost = -1;
                foreach (var tier in ordered)
                {
                    if (tier.SpellLevel < 0 || tier.SpellLevel > 9)
                    {
                        errors.Add($"{prefix}: spellcastingServiceTable spellLevel {tier.SpellLevel} must be in 0..9.");
                    }

                    if (!seenLevels.Add(tier.SpellLevel))
                    {
                        errors.Add($"{prefix}: duplicate spellcastingServiceTable entry for spellLevel {tier.SpellLevel}.");
                    }

                    if (tier.BaseCostCopper < 0)
                    {
                        errors.Add($"{prefix}: spellcastingServiceTable level {tier.SpellLevel} baseCostCopper cannot be negative.");
                    }

                    if (tier.BaseCostCopper < prevCost)
                    {
                        errors.Add($"{prefix}: spellcastingServiceTable level {tier.SpellLevel} baseCostCopper ({tier.BaseCostCopper}) is less than previous tier ({prevCost}).");
                    }

                    prevCost = tier.BaseCostCopper;
                }
            }

            if (policy.ReputationPriceModifiers is not null)
            {
                foreach (var mod in policy.ReputationPriceModifiers)
                {
                    if (string.IsNullOrWhiteSpace(mod.ReputationTierId))
                    {
                        errors.Add($"{prefix}: reputationPriceModifier has empty reputationTierId.");
                    }

                    if (!string.IsNullOrWhiteSpace(mod.FactionId))
                    {
                        if (!allFactionIds.Contains(mod.FactionId))
                        {
                            errors.Add($"{prefix}: reputationPriceModifier references unknown faction '{mod.FactionId}'.");
                        }
                        else if (content.Factions.TryGetValue(mod.FactionId, out var faction)
                            && faction.ReputationScale?.Tiers is not null
                            && !faction.ReputationScale.Tiers.Any(t => string.Equals(t.Id, mod.ReputationTierId, StringComparison.Ordinal)))
                        {
                            errors.Add($"{prefix}: reputationPriceModifier tier '{mod.ReputationTierId}' does not exist in faction '{mod.FactionId}'.");
                        }
                    }
                }
            }

            if (policy.AttitudePriceModifiers is not null)
            {
                var seenAttitudes = new HashSet<MerchantAttitudeTier>();
                foreach (var mod in policy.AttitudePriceModifiers)
                {
                    if (!seenAttitudes.Add(mod.Attitude))
                    {
                        errors.Add($"{prefix}: duplicate attitudePriceModifier for '{mod.Attitude}'.");
                    }
                }
            }

            ValidatePriceModifierRules(policy.PriceModifiers, content, worldIndex, allFactionIds, prefix, errors);

            if (policy.Migrations is not null)
            {
                foreach (var migration in policy.Migrations)
                {
                    if (migration.ToVersion <= migration.FromVersion)
                    {
                        errors.Add($"{prefix}: migration toVersion ({migration.ToVersion}) must be > fromVersion ({migration.FromVersion}).");
                    }

                    CollectRemaps(migration.PolicyIdRemaps, allPolicyRemaps, $"{prefix}.migrations.policyIdRemaps", errors);
                }
            }
        }

        if (defaultCount > 1)
        {
            errors.Add($"EconomyPolicies: expected at most 1 default policy, found {defaultCount}.");
        }

        ValidateAcyclicRemaps(allPolicyRemaps, "EconomyPolicies.policyIdRemaps", errors);
    }

    private static void ValidateServices(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        var allServiceRemaps = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var service in content.Services.Values)
        {
            var prefix = $"Service '{service.Id}'";
            if (string.IsNullOrWhiteSpace(service.Id))
            {
                errors.Add("Service has empty id.");
            }

            if (string.IsNullOrWhiteSpace(service.Name))
            {
                errors.Add($"{prefix}: name is required.");
            }

            ValidateLocalizationKey(service.NameKey, worldIndex, $"{prefix}.nameKey", errors);
            ValidateLocalizationKey(service.DescriptionKey, worldIndex, $"{prefix}.descriptionKey", errors);

            if (service.BaseCostCopper < 0)
            {
                errors.Add($"{prefix}: baseCostCopper cannot be negative.");
            }

            if (service.DurationHours < 0.0)
            {
                errors.Add($"{prefix}: durationHours cannot be negative.");
            }

            if (service.CooldownHours < 0.0)
            {
                errors.Add($"{prefix}: cooldownHours cannot be negative.");
            }

            if (service.MaxUsesPerCharacter.HasValue && service.MaxUsesPerCharacter.Value < 1)
            {
                errors.Add($"{prefix}: maxUsesPerCharacter must be >= 1.");
            }

            if (service.CostUnit == ServiceCostUnit.PerItemValueFraction
                && (!service.ItemValueCostFraction.HasValue || service.ItemValueCostFraction.Value <= 0.0))
            {
                errors.Add($"{prefix}: costUnit PerItemValueFraction requires itemValueCostFraction > 0.");
            }

            if (service.Category == ServiceCategory.Spellcasting)
            {
                if (service.Spellcasting is null)
                {
                    errors.Add($"{prefix}: category Spellcasting requires spellcasting metadata.");
                }
                else
                {
                    var sc = service.Spellcasting;
                    if (sc.SpellLevel < 0 || sc.SpellLevel > 9)
                    {
                        errors.Add($"{prefix}: spellcasting.spellLevel must be in 0..9.");
                    }

                    if (sc.ConsumedComponentCostCopper < 0)
                    {
                        errors.Add($"{prefix}: spellcasting.consumedComponentCostCopper cannot be negative.");
                    }

                    if (sc.CastingTimeMinutes < 0)
                    {
                        errors.Add($"{prefix}: spellcasting.castingTimeMinutes cannot be negative.");
                    }

                    if (!string.IsNullOrWhiteSpace(sc.SpellId))
                    {
                        if (!content.Spells.TryGetValue(sc.SpellId, out var spell))
                        {
                            errors.Add($"{prefix}: spellcasting.spellId references unknown spell '{sc.SpellId}'.");
                        }
                        else if (spell.Level != sc.SpellLevel)
                        {
                            errors.Add($"{prefix}: spellcasting.spellLevel ({sc.SpellLevel}) does not match spell '{sc.SpellId}' level ({spell.Level}).");
                        }
                    }
                }
            }

            if (service.Category == ServiceCategory.Training)
            {
                if (service.Training is null)
                {
                    errors.Add($"{prefix}: category Training requires training metadata.");
                }
                else
                {
                    ValidateTrainingService(service, service.Training, content, prefix, errors);
                }
            }

            ValidateFactionAndRankRef(
                service.RequiredFactionId,
                service.RequiredGuildRankId,
                content,
                allFactionIds,
                prefix,
                errors);

            if (!string.IsNullOrWhiteSpace(service.RequiredSkillId) && !content.Skills.ContainsKey(service.RequiredSkillId))
            {
                errors.Add($"{prefix}: requiredSkillId references unknown skill '{service.RequiredSkillId}'.");
            }

            if (service.RequiredSkillDc.HasValue && (service.RequiredSkillDc.Value < 1 || service.RequiredSkillDc.Value > 35))
            {
                errors.Add($"{prefix}: requiredSkillDc must be in 1..35.");
            }

            if (service.AvailabilityCondition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(
                    service.AvailabilityCondition,
                    $"{prefix}.availabilityCondition",
                    content,
                    worldIndex,
                    errors);
            }

            if (service.Effects is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedEffects(
                    service.Effects,
                    $"{prefix}.effects",
                    content,
                    worldIndex,
                    errors);
            }

            if (service.Migrations is not null)
            {
                foreach (var migration in service.Migrations)
                {
                    if (migration.ToVersion <= migration.FromVersion)
                    {
                        errors.Add($"{prefix}: migration toVersion ({migration.ToVersion}) must be > fromVersion ({migration.FromVersion}).");
                    }

                    CollectRemaps(migration.ServiceIdRemaps, allServiceRemaps, $"{prefix}.migrations.serviceIdRemaps", errors);
                }
            }
        }

        ValidateAcyclicRemaps(allServiceRemaps, "Services.serviceIdRemaps", errors);
    }

    private static void ValidateTrainingService(
        ServiceDefinition service,
        TrainingServiceDefinition training,
        GameContent content,
        string prefix,
        List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(training.TargetId))
        {
            errors.Add($"{prefix}: training.targetId is required.");
        }

        if (training.RequiredDays < 1)
        {
            errors.Add($"{prefix}: training.requiredDays must be >= 1.");
        }

        if (training.CostPerDayCopper < 0)
        {
            errors.Add($"{prefix}: training.costPerDayCopper cannot be negative.");
        }

        if (training.MinLevel < 1 || training.MinLevel > 20)
        {
            errors.Add($"{prefix}: training.minLevel must be in 1..20.");
        }

        if (training.MaxLevel.HasValue && (training.MaxLevel.Value < training.MinLevel || training.MaxLevel.Value > 20))
        {
            errors.Add($"{prefix}: training.maxLevel must be in minLevel..20.");
        }

        if (!string.IsNullOrWhiteSpace(training.RequiredAbilityCheckSkillId)
            && !content.Skills.ContainsKey(training.RequiredAbilityCheckSkillId))
        {
            errors.Add($"{prefix}: training.requiredAbilityCheckSkillId references unknown skill '{training.RequiredAbilityCheckSkillId}'.");
        }

        if (training.AbilityCheckDc.HasValue && (training.AbilityCheckDc.Value < 1 || training.AbilityCheckDc.Value > 35))
        {
            errors.Add($"{prefix}: training.abilityCheckDc must be in 1..35.");
        }

        if (!string.IsNullOrWhiteSpace(training.TargetId))
        {
            switch (training.TrainingType)
            {
                case TrainingType.SkillProficiency:
                    if (!content.Skills.ContainsKey(training.TargetId))
                    {
                        errors.Add($"{prefix}: training targetId '{training.TargetId}' is not a valid skill.");
                    }

                    break;
                case TrainingType.Language:
                    if (!content.Languages.ContainsKey(training.TargetId))
                    {
                        errors.Add($"{prefix}: training targetId '{training.TargetId}' is not a valid language.");
                    }

                    break;
                case TrainingType.ToolProficiency:
                    if (!content.Items.ContainsKey(training.TargetId))
                    {
                        errors.Add($"{prefix}: training targetId '{training.TargetId}' is not a valid tool item.");
                    }

                    break;
                case TrainingType.SpellFormula:
                    if (!content.Spells.ContainsKey(training.TargetId))
                    {
                        errors.Add($"{prefix}: training targetId '{training.TargetId}' is not a valid spell.");
                    }

                    break;
                case TrainingType.Feat:
                    if (!content.Feats.ContainsKey(training.TargetId))
                    {
                        errors.Add($"{prefix}: training targetId '{training.TargetId}' is not a valid feat.");
                    }

                    break;
                case TrainingType.GuildRank:
                    if (!string.IsNullOrWhiteSpace(service.RequiredFactionId)
                        && content.Factions.TryGetValue(service.RequiredFactionId, out var faction)
                        && faction.Membership?.Ranks is not null
                        && !faction.Membership.Ranks.Any(r => string.Equals(r.Id, training.TargetId, StringComparison.Ordinal)))
                    {
                        errors.Add($"{prefix}: training guild rank '{training.TargetId}' does not exist in faction '{service.RequiredFactionId}'.");
                    }

                    break;
            }
        }
    }

    private static void ValidateCraftingRecipes(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        List<string> errors)
    {
        var allRecipeRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
        var allItemRemaps = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var recipe in content.CraftingRecipes.Values)
        {
            var prefix = $"CraftingRecipe '{recipe.Id}'";
            if (string.IsNullOrWhiteSpace(recipe.Id))
            {
                errors.Add("CraftingRecipe has empty id.");
            }

            if (string.IsNullOrWhiteSpace(recipe.Name))
            {
                errors.Add($"{prefix}: name is required.");
            }

            ValidateLocalizationKey(recipe.NameKey, worldIndex, $"{prefix}.nameKey", errors);
            ValidateLocalizationKey(recipe.DescriptionKey, worldIndex, $"{prefix}.descriptionKey", errors);

            if (string.IsNullOrWhiteSpace(recipe.OutputItemId) || !content.Items.ContainsKey(recipe.OutputItemId))
            {
                errors.Add($"{prefix}: outputItemId references unknown item '{recipe.OutputItemId}'.");
            }

            if (recipe.OutputQuantity < 1)
            {
                errors.Add($"{prefix}: outputQuantity must be >= 1.");
            }

            if (!string.IsNullOrWhiteSpace(recipe.OutputSpellId) && !content.Spells.ContainsKey(recipe.OutputSpellId))
            {
                errors.Add($"{prefix}: outputSpellId references unknown spell '{recipe.OutputSpellId}'.");
            }

            if (!string.IsNullOrWhiteSpace(recipe.RequiredSpellId) && !content.Spells.ContainsKey(recipe.RequiredSpellId))
            {
                errors.Add($"{prefix}: requiredSpellId references unknown spell '{recipe.RequiredSpellId}'.");
            }

            if (!string.IsNullOrWhiteSpace(recipe.RequiredSkillId) && !content.Skills.ContainsKey(recipe.RequiredSkillId))
            {
                errors.Add($"{prefix}: requiredSkillId references unknown skill '{recipe.RequiredSkillId}'.");
            }

            if (recipe.CheckDc.HasValue && (recipe.CheckDc.Value < 1 || recipe.CheckDc.Value > 35))
            {
                errors.Add($"{prefix}: checkDc must be in 1..35.");
            }

            if (recipe.MinCasterLevel.HasValue && (recipe.MinCasterLevel.Value < 1 || recipe.MinCasterLevel.Value > 20))
            {
                errors.Add($"{prefix}: minCasterLevel must be in 1..20.");
            }

            if (recipe.RawMaterialCostCopper < 0)
            {
                errors.Add($"{prefix}: rawMaterialCostCopper cannot be negative.");
            }

            if (recipe.CommissionFeeCopper < 0)
            {
                errors.Add($"{prefix}: commissionFeeCopper cannot be negative.");
            }

            if (recipe.DepositFraction < 0.0 || recipe.DepositFraction > 1.0)
            {
                errors.Add($"{prefix}: depositFraction must be in 0..1.");
            }

            if (recipe.CancellationRefundFraction < 0.0 || recipe.CancellationRefundFraction > 1.0)
            {
                errors.Add($"{prefix}: cancellationRefundFraction must be in 0..1.");
            }

            if (recipe.CraftingDays < 0.0 || recipe.CraftingHours < 0.0)
            {
                errors.Add($"{prefix}: craftingDays and craftingHours cannot be negative.");
            }

            if (!recipe.AllowPlayerCrafting && !recipe.AllowMerchantCommission)
            {
                errors.Add($"{prefix}: at least one of allowPlayerCrafting or allowMerchantCommission must be true.");
            }

            if (recipe.Ingredients is not null)
            {
                var seenIngredients = new HashSet<string>(StringComparer.Ordinal);
                foreach (var ingredient in recipe.Ingredients)
                {
                    if (!content.Items.ContainsKey(ingredient.ItemId))
                    {
                        errors.Add($"{prefix}: ingredient references unknown item '{ingredient.ItemId}'.");
                    }

                    if (ingredient.Quantity < 1)
                    {
                        errors.Add($"{prefix}: ingredient '{ingredient.ItemId}' quantity must be >= 1.");
                    }

                    if (!seenIngredients.Add(ingredient.ItemId))
                    {
                        errors.Add($"{prefix}: duplicate ingredient itemId '{ingredient.ItemId}'.");
                    }
                }
            }

            if (recipe.RequiredToolItemIds is not null)
            {
                foreach (var toolId in recipe.RequiredToolItemIds)
                {
                    if (!content.Items.ContainsKey(toolId))
                    {
                        errors.Add($"{prefix}: requiredToolItemIds references unknown item '{toolId}'.");
                    }
                }
            }

            if (recipe.AvailabilityCondition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(
                    recipe.AvailabilityCondition,
                    $"{prefix}.availabilityCondition",
                    content,
                    worldIndex,
                    errors);
            }

            if (recipe.OnCompleteEffects is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedEffects(
                    recipe.OnCompleteEffects,
                    $"{prefix}.onCompleteEffects",
                    content,
                    worldIndex,
                    errors);
            }

            if (recipe.Migrations is not null)
            {
                foreach (var migration in recipe.Migrations)
                {
                    if (migration.ToVersion <= migration.FromVersion)
                    {
                        errors.Add($"{prefix}: migration toVersion ({migration.ToVersion}) must be > fromVersion ({migration.FromVersion}).");
                    }

                    CollectRemaps(migration.RecipeIdRemaps, allRecipeRemaps, $"{prefix}.migrations.recipeIdRemaps", errors);
                    CollectRemaps(migration.ItemIdRemaps, allItemRemaps, $"{prefix}.migrations.itemIdRemaps", errors);
                }
            }
        }

        ValidateAcyclicRemaps(allRecipeRemaps, "CraftingRecipes.recipeIdRemaps", errors);
        ValidateAcyclicRemaps(allItemRemaps, "CraftingRecipes.itemIdRemaps", errors);
    }

    private static void ValidateMerchants(
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        List<string> errors)
    {
        var allMerchantRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
        var allItemRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
        var allServiceRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
        var allRecipeRemaps = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var merchant in content.Merchants.Values)
        {
            var prefix = $"Merchant '{merchant.Id}'";
            if (string.IsNullOrWhiteSpace(merchant.Id))
            {
                errors.Add("Merchant has empty id.");
            }

            if (string.IsNullOrWhiteSpace(merchant.Name))
            {
                errors.Add($"{prefix}: name is required.");
            }

            ValidateLocalizationKey(merchant.NameKey, worldIndex, $"{prefix}.nameKey", errors);
            ValidateLocalizationKey(merchant.DescriptionKey, worldIndex, $"{prefix}.descriptionKey", errors);

            if (!string.IsNullOrWhiteSpace(merchant.NpcId) && !worldIndex.Npcs.ContainsKey(merchant.NpcId))
            {
                errors.Add($"{prefix}: npcId references unknown WorldState NPC '{merchant.NpcId}'.");
            }

            if (!string.IsNullOrWhiteSpace(merchant.MonsterTemplateId) && !content.Monsters.ContainsKey(merchant.MonsterTemplateId))
            {
                errors.Add($"{prefix}: monsterTemplateId references unknown monster '{merchant.MonsterTemplateId}'.");
            }

            if (!string.IsNullOrWhiteSpace(merchant.RegionId) && !worldIndex.Regions.ContainsKey(merchant.RegionId))
            {
                errors.Add($"{prefix}: regionId references unknown WorldState region '{merchant.RegionId}'.");
            }

            if (!string.IsNullOrWhiteSpace(merchant.SceneId) && !content.Scenes.ContainsKey(merchant.SceneId))
            {
                errors.Add($"{prefix}: sceneId references unknown scene '{merchant.SceneId}'.");
            }

            if (!string.IsNullOrWhiteSpace(merchant.JurisdictionId) && !content.Jurisdictions.ContainsKey(merchant.JurisdictionId))
            {
                errors.Add($"{prefix}: jurisdictionId references unknown jurisdiction '{merchant.JurisdictionId}'.");
            }

            if (!string.IsNullOrWhiteSpace(merchant.FactionId) && !allFactionIds.Contains(merchant.FactionId))
            {
                errors.Add($"{prefix}: factionId references unknown faction '{merchant.FactionId}'.");
            }

            if (!string.IsNullOrWhiteSpace(merchant.EconomyPolicyId) && !content.EconomyPolicies.ContainsKey(merchant.EconomyPolicyId))
            {
                errors.Add($"{prefix}: economyPolicyId references unknown economy policy '{merchant.EconomyPolicyId}'.");
            }

            ValidateMerchantWealth(merchant.Wealth, prefix, errors);
            ValidateMerchantStockEntries(merchant.StockEntries, content, worldIndex, prefix, errors);
            ValidateMerchantStockProfiles(merchant.StockProfiles, content, prefix, errors);
            ValidateRestockSchedule(merchant.RestockSchedule, content, worldIndex, prefix, errors);
            ValidateShopSchedule(merchant.OperatingHours, content, worldIndex, allFactionIds, prefix, errors);
            ValidateTradePolicy(merchant.TradePolicy, content, prefix, errors);
            ValidateHagglePolicy(merchant.Haggling, content, worldIndex, prefix, errors);
            ValidateFencePolicy(merchant, content, worldIndex, prefix, errors);

            if (merchant.ServiceIds is not null)
            {
                var seenServices = new HashSet<string>(StringComparer.Ordinal);
                foreach (var serviceId in merchant.ServiceIds)
                {
                    if (!content.Services.ContainsKey(serviceId))
                    {
                        errors.Add($"{prefix}: serviceIds references unknown service '{serviceId}'.");
                    }

                    if (!seenServices.Add(serviceId))
                    {
                        errors.Add($"{prefix}: duplicate serviceId '{serviceId}'.");
                    }
                }
            }

            if (merchant.RecipeIds is not null)
            {
                var seenRecipes = new HashSet<string>(StringComparer.Ordinal);
                foreach (var recipeId in merchant.RecipeIds)
                {
                    if (!content.CraftingRecipes.ContainsKey(recipeId))
                    {
                        errors.Add($"{prefix}: recipeIds references unknown crafting recipe '{recipeId}'.");
                    }

                    if (!seenRecipes.Add(recipeId))
                    {
                        errors.Add($"{prefix}: duplicate recipeId '{recipeId}'.");
                    }
                }
            }

            ValidatePriceModifierRules(merchant.PriceModifiers, content, worldIndex, allFactionIds, prefix, errors);

            if (merchant.Migrations is not null)
            {
                foreach (var migration in merchant.Migrations)
                {
                    if (migration.ToVersion <= migration.FromVersion)
                    {
                        errors.Add($"{prefix}: migration toVersion ({migration.ToVersion}) must be > fromVersion ({migration.FromVersion}).");
                    }

                    CollectRemaps(migration.MerchantIdRemaps, allMerchantRemaps, $"{prefix}.migrations.merchantIdRemaps", errors);
                    CollectRemaps(migration.ItemIdRemaps, allItemRemaps, $"{prefix}.migrations.itemIdRemaps", errors);
                    CollectRemaps(migration.ServiceIdRemaps, allServiceRemaps, $"{prefix}.migrations.serviceIdRemaps", errors);
                    CollectRemaps(migration.RecipeIdRemaps, allRecipeRemaps, $"{prefix}.migrations.recipeIdRemaps", errors);
                }
            }
        }

        ValidateAcyclicRemaps(allMerchantRemaps, "Merchants.merchantIdRemaps", errors);
        ValidateAcyclicRemaps(allItemRemaps, "Merchants.itemIdRemaps", errors);
        ValidateAcyclicRemaps(allServiceRemaps, "Merchants.serviceIdRemaps", errors);
        ValidateAcyclicRemaps(allRecipeRemaps, "Merchants.recipeIdRemaps", errors);
    }

    private static void ValidateMerchantWealth(MerchantWealthDefinition? wealth, string prefix, List<string> errors)
    {
        if (wealth is null)
        {
            errors.Add($"{prefix}: wealth block is required.");
            return;
        }

        if (wealth.StartingCopper < 0)
        {
            errors.Add($"{prefix}: wealth.startingCopper cannot be negative.");
        }

        if (wealth.MaxCopper.HasValue && wealth.MaxCopper.Value < wealth.StartingCopper)
        {
            errors.Add($"{prefix}: wealth.maxCopper ({wealth.MaxCopper.Value}) must be >= startingCopper ({wealth.StartingCopper}).");
        }

        if (wealth.RestockCopperDelta < 0)
        {
            errors.Add($"{prefix}: wealth.restockCopperDelta cannot be negative.");
        }

        if (wealth.RestockTargetCopper.HasValue)
        {
            if (wealth.RestockTargetCopper.Value < 0)
            {
                errors.Add($"{prefix}: wealth.restockTargetCopper cannot be negative.");
            }

            if (wealth.MaxCopper.HasValue && wealth.RestockTargetCopper.Value > wealth.MaxCopper.Value)
            {
                errors.Add($"{prefix}: wealth.restockTargetCopper ({wealth.RestockTargetCopper.Value}) exceeds maxCopper ({wealth.MaxCopper.Value}).");
            }
        }
    }

    private static void ValidateMerchantStockEntries(
        IReadOnlyList<MerchantStockEntryDefinition>? entries,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        string prefix,
        List<string> errors)
    {
        if (entries is null)
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var entryPrefix = $"{prefix}.stockEntry '{entry.EntryId}'";
            if (string.IsNullOrWhiteSpace(entry.EntryId))
            {
                errors.Add($"{prefix}: stockEntry has empty entryId.");
            }
            else if (!seenIds.Add(entry.EntryId))
            {
                errors.Add($"{prefix}: duplicate stockEntry entryId '{entry.EntryId}'.");
            }

            if (!content.Items.ContainsKey(entry.ItemId))
            {
                errors.Add($"{entryPrefix}: references unknown item '{entry.ItemId}'.");
            }

            if (entry.MinQuantity < 0)
            {
                errors.Add($"{entryPrefix}: minQuantity cannot be negative.");
            }

            if (entry.MaxQuantity < 1 || entry.MaxQuantity < entry.MinQuantity)
            {
                errors.Add($"{entryPrefix}: maxQuantity ({entry.MaxQuantity}) must be >= max(1, minQuantity {entry.MinQuantity}).");
            }

            if (entry.Weight < 1)
            {
                errors.Add($"{entryPrefix}: weight must be >= 1.");
            }

            if (entry.RestockChance < 0.0 || entry.RestockChance > 1.0)
            {
                errors.Add($"{entryPrefix}: restockChance must be in 0..1.");
            }

            if (entry.RestockAmount < 0)
            {
                errors.Add($"{entryPrefix}: restockAmount cannot be negative.");
            }

            if (entry.PriceMultiplierOverride.HasValue && entry.PriceMultiplierOverride.Value <= 0.0)
            {
                errors.Add($"{entryPrefix}: priceMultiplierOverride must be > 0.");
            }

            if (entry.Unique && entry.RestockBehavior != StockRestockBehavior.None)
            {
                errors.Add($"{entryPrefix}: unique stock entries must use restockBehavior 'None'.");
            }

            if (entry.AvailabilityCondition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(
                    entry.AvailabilityCondition,
                    $"{entryPrefix}.availabilityCondition",
                    content,
                    worldIndex,
                    errors);
            }
        }
    }

    private static void ValidateMerchantStockProfiles(
        IReadOnlyList<StockTableProfileDefinition>? profiles,
        GameContent content,
        string prefix,
        List<string> errors)
    {
        if (profiles is null)
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in profiles)
        {
            var profilePrefix = $"{prefix}.stockProfile '{profile.ProfileId}'";
            if (string.IsNullOrWhiteSpace(profile.ProfileId))
            {
                errors.Add($"{prefix}: stockProfile has empty profileId.");
            }
            else if (!seenIds.Add(profile.ProfileId))
            {
                errors.Add($"{prefix}: duplicate stockProfile profileId '{profile.ProfileId}'.");
            }

            if (profile.MinRolls < 0 || profile.MaxRolls < 1 || profile.MaxRolls < profile.MinRolls)
            {
                errors.Add($"{profilePrefix}: invalid rolls range [{profile.MinRolls}, {profile.MaxRolls}].");
            }

            if (profile.MinLevel.HasValue && (profile.MinLevel.Value < 1 || profile.MinLevel.Value > 20))
            {
                errors.Add($"{profilePrefix}: minLevel must be in 1..20.");
            }

            if (profile.MaxLevel.HasValue && (profile.MaxLevel.Value < 1 || profile.MaxLevel.Value > 20))
            {
                errors.Add($"{profilePrefix}: maxLevel must be in 1..20.");
            }

            if (profile.MinLevel.HasValue && profile.MaxLevel.HasValue && profile.MaxLevel.Value < profile.MinLevel.Value)
            {
                errors.Add($"{profilePrefix}: maxLevel ({profile.MaxLevel.Value}) must be >= minLevel ({profile.MinLevel.Value}).");
            }

            if (profile.BudgetCopper.HasValue && profile.BudgetCopper.Value < 0)
            {
                errors.Add($"{profilePrefix}: budgetCopper cannot be negative.");
            }

            var allowedSet = new HashSet<string>(StringComparer.Ordinal);
            if (profile.AllowedItemIds is not null)
            {
                foreach (var itemId in profile.AllowedItemIds)
                {
                    if (!content.Items.ContainsKey(itemId))
                    {
                        errors.Add($"{profilePrefix}: allowedItemIds references unknown item '{itemId}'.");
                    }

                    allowedSet.Add(itemId);
                }
            }

            if (profile.ExcludedItemIds is not null)
            {
                foreach (var itemId in profile.ExcludedItemIds)
                {
                    if (!content.Items.ContainsKey(itemId))
                    {
                        errors.Add($"{profilePrefix}: excludedItemIds references unknown item '{itemId}'.");
                    }

                    if (allowedSet.Contains(itemId))
                    {
                        errors.Add($"{profilePrefix}: item '{itemId}' appears in both allowedItemIds and excludedItemIds.");
                    }
                }
            }
        }
    }

    private static void ValidateRestockSchedule(
        RestockScheduleDefinition? schedule,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        string prefix,
        List<string> errors)
    {
        if (schedule is null)
        {
            return;
        }

        if ((schedule.Mode == RestockScheduleMode.IntervalHours || schedule.Mode == RestockScheduleMode.IntervalDays)
            && schedule.IntervalHours <= 0)
        {
            errors.Add($"{prefix}: restockSchedule with mode '{schedule.Mode}' requires intervalHours > 0.");
        }

        if (schedule.Mode == RestockScheduleMode.OnWorldEvent && string.IsNullOrWhiteSpace(schedule.TriggerEventKey))
        {
            errors.Add($"{prefix}: restockSchedule with mode OnWorldEvent requires triggerEventKey.");
        }

        if (schedule.RestockCondition is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedCondition(
                schedule.RestockCondition,
                $"{prefix}.restockSchedule.restockCondition",
                content,
                worldIndex,
                errors);
        }
    }

    private static void ValidateShopSchedule(
        ShopScheduleDefinition? schedule,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        string prefix,
        List<string> errors)
    {
        if (schedule is null)
        {
            return;
        }

        if (!schedule.AlwaysOpen)
        {
            if (schedule.OpenHour < 0 || schedule.OpenHour > 23)
            {
                errors.Add($"{prefix}: operatingHours.openHour must be in 0..23.");
            }

            if (schedule.CloseHour < 1 || schedule.CloseHour > 24)
            {
                errors.Add($"{prefix}: operatingHours.closeHour must be in 1..24.");
            }

            if (schedule.OpenHour == schedule.CloseHour)
            {
                errors.Add($"{prefix}: operatingHours openHour and closeHour cannot be identical when alwaysOpen is false.");
            }
        }

        ValidateFactionAndRankRef(
            schedule.RequiredFactionId,
            schedule.RequiredGuildRankId,
            content,
            allFactionIds,
            $"{prefix}.operatingHours",
            errors);

        if (!string.IsNullOrWhiteSpace(schedule.GreetingDialogueId) && !content.Dialogues.ContainsKey(schedule.GreetingDialogueId))
        {
            errors.Add($"{prefix}: operatingHours.greetingDialogueId references unknown dialogue '{schedule.GreetingDialogueId}'.");
        }

        if (!string.IsNullOrWhiteSpace(schedule.ClosedDialogueId) && !content.Dialogues.ContainsKey(schedule.ClosedDialogueId))
        {
            errors.Add($"{prefix}: operatingHours.closedDialogueId references unknown dialogue '{schedule.ClosedDialogueId}'.");
        }

        if (schedule.AccessCondition is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedCondition(
                schedule.AccessCondition,
                $"{prefix}.operatingHours.accessCondition",
                content,
                worldIndex,
                errors);
        }
    }

    private static void ValidateTradePolicy(
        MerchantTradePolicyDefinition? policy,
        GameContent content,
        string prefix,
        List<string> errors)
    {
        if (policy is null)
        {
            errors.Add($"{prefix}: tradePolicy block is required.");
            return;
        }

        if (policy.BuyPriceMultiplier <= 0.0)
        {
            errors.Add($"{prefix}: tradePolicy.buyPriceMultiplier must be > 0.");
        }

        if (policy.SellEquipmentFraction < 0.0 || policy.SellEquipmentFraction > 2.0)
        {
            errors.Add($"{prefix}: tradePolicy.sellEquipmentFraction must be in 0..2.");
        }

        if (policy.SellValuablesFraction < 0.0 || policy.SellValuablesFraction > 2.0)
        {
            errors.Add($"{prefix}: tradePolicy.sellValuablesFraction must be in 0..2.");
        }

        if (policy.SellMagicItemFraction < 0.0 || policy.SellMagicItemFraction > 2.0)
        {
            errors.Add($"{prefix}: tradePolicy.sellMagicItemFraction must be in 0..2.");
        }

        if (policy.MinBuyValueCopper < 0)
        {
            errors.Add($"{prefix}: tradePolicy.minBuyValueCopper cannot be negative.");
        }

        if (policy.MaxBuyValueCopper.HasValue && policy.MaxBuyValueCopper.Value < policy.MinBuyValueCopper)
        {
            errors.Add($"{prefix}: tradePolicy.maxBuyValueCopper must be >= minBuyValueCopper.");
        }

        var acceptedIds = new HashSet<string>(StringComparer.Ordinal);
        if (policy.AcceptedItemIds is not null)
        {
            foreach (var itemId in policy.AcceptedItemIds)
            {
                if (!content.Items.ContainsKey(itemId))
                {
                    errors.Add($"{prefix}: tradePolicy.acceptedItemIds references unknown item '{itemId}'.");
                }

                acceptedIds.Add(itemId);
            }
        }

        if (policy.RefusedItemIds is not null)
        {
            foreach (var itemId in policy.RefusedItemIds)
            {
                if (!content.Items.ContainsKey(itemId))
                {
                    errors.Add($"{prefix}: tradePolicy.refusedItemIds references unknown item '{itemId}'.");
                }

                if (acceptedIds.Contains(itemId))
                {
                    errors.Add($"{prefix}: tradePolicy item '{itemId}' appears in both acceptedItemIds and refusedItemIds.");
                }
            }
        }

        if (policy.AcceptedItemTypes is not null && policy.RefusedItemTypes is not null)
        {
            var overlap = policy.AcceptedItemTypes.Intersect(policy.RefusedItemTypes, StringComparer.OrdinalIgnoreCase);
            foreach (var itemType in overlap)
            {
                errors.Add($"{prefix}: tradePolicy itemType '{itemType}' appears in both acceptedItemTypes and refusedItemTypes.");
            }
        }
    }

    private static void ValidateHagglePolicy(
        MerchantHagglePolicyDefinition? haggle,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        string prefix,
        List<string> errors)
    {
        if (haggle is null)
        {
            return;
        }

        if (haggle.BaseDc < 1 || haggle.BaseDc > 35)
        {
            errors.Add($"{prefix}: haggling.baseDc must be in 1..35.");
        }

        if (haggle.MaxAttemptsPerVisit < 0)
        {
            errors.Add($"{prefix}: haggling.maxAttemptsPerVisit cannot be negative.");
        }

        if (haggle.MaxDiscountPercent < 0.0 || haggle.MaxDiscountPercent > 0.75)
        {
            errors.Add($"{prefix}: haggling.maxDiscountPercent must be in 0..0.75.");
        }

        if (haggle.MaxSellBonusPercent < 0.0 || haggle.MaxSellBonusPercent > 0.75)
        {
            errors.Add($"{prefix}: haggling.maxSellBonusPercent must be in 0..0.75.");
        }

        if (haggle.AllowedSkills is not null)
        {
            foreach (var skillId in haggle.AllowedSkills)
            {
                if (!content.Skills.ContainsKey(skillId))
                {
                    errors.Add($"{prefix}: haggling.allowedSkills references unknown skill '{skillId}'.");
                }
            }
        }

        if (haggle.OnHaggleSuccessEffects is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedEffects(
                haggle.OnHaggleSuccessEffects,
                $"{prefix}.haggling.onHaggleSuccessEffects",
                content,
                worldIndex,
                errors);
        }

        if (haggle.OnHaggleFailureEffects is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedEffects(
                haggle.OnHaggleFailureEffects,
                $"{prefix}.haggling.onHaggleFailureEffects",
                content,
                worldIndex,
                errors);
        }
    }

    private static void ValidateFencePolicy(
        MerchantDefinition merchant,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        string prefix,
        List<string> errors)
    {
        if ((merchant.MerchantType == MerchantType.Fence || merchant.MerchantType == MerchantType.BlackMarket)
            && merchant.Fence is null)
        {
            errors.Add($"{prefix}: merchantType '{merchant.MerchantType}' requires a fence policy block.");
            return;
        }

        var fence = merchant.Fence;
        if (fence is null)
        {
            return;
        }

        if (fence.StolenSellFraction < 0.0 || fence.StolenSellFraction > 1.0)
        {
            errors.Add($"{prefix}: fence.stolenSellFraction must be in 0..1.");
        }

        if (fence.ContrabandSellFraction < 0.0 || fence.ContrabandSellFraction > 1.0)
        {
            errors.Add($"{prefix}: fence.contrabandSellFraction must be in 0..1.");
        }

        if (fence.LaunderingFeeFraction < 0.0 || fence.LaunderingFeeFraction > 1.0)
        {
            errors.Add($"{prefix}: fence.launderingFeeFraction must be in 0..1.");
        }

        if (fence.LaunderingMinFeeCopper < 0)
        {
            errors.Add($"{prefix}: fence.launderingMinFeeCopper cannot be negative.");
        }

        if (fence.LaunderingDurationHours < 0)
        {
            errors.Add($"{prefix}: fence.launderingDurationHours cannot be negative.");
        }

        if (fence.HeatRiskPerTransaction < 0.0 || fence.HeatRiskPerTransaction > 1.0)
        {
            errors.Add($"{prefix}: fence.heatRiskPerTransaction must be in 0..1.");
        }

        if (fence.StingRiskChance < 0.0 || fence.StingRiskChance > 1.0)
        {
            errors.Add($"{prefix}: fence.stingRiskChance must be in 0..1.");
        }

        if (!string.IsNullOrWhiteSpace(fence.ExposureCrimeId) && !content.Crimes.ContainsKey(fence.ExposureCrimeId))
        {
            errors.Add($"{prefix}: fence.exposureCrimeId references unknown crime '{fence.ExposureCrimeId}'.");
        }

        if (!string.IsNullOrWhiteSpace(fence.ContactNpcId) && !worldIndex.Npcs.ContainsKey(fence.ContactNpcId))
        {
            errors.Add($"{prefix}: fence.contactNpcId references unknown WorldState NPC '{fence.ContactNpcId}'.");
        }

        if (fence.DiscoveryCondition is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedCondition(
                fence.DiscoveryCondition,
                $"{prefix}.fence.discoveryCondition",
                content,
                worldIndex,
                errors);
        }

        if (fence.ExposureEffects is not null)
        {
            DialogueQuestContentValidator.ValidateEmbeddedEffects(
                fence.ExposureEffects,
                $"{prefix}.fence.exposureEffects",
                content,
                worldIndex,
                errors);
        }
    }

    private static void ValidatePriceModifierRules(
        IReadOnlyList<PriceModifierRuleDefinition>? rules,
        GameContent content,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        HashSet<string> allFactionIds,
        string prefix,
        List<string> errors)
    {
        if (rules is null)
        {
            return;
        }

        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            var rulePrefix = $"{prefix}.priceModifier '{rule.Id}'";
            if (string.IsNullOrWhiteSpace(rule.Id))
            {
                errors.Add($"{prefix}: priceModifier has empty id.");
            }
            else if (!seenIds.Add(rule.Id))
            {
                errors.Add($"{prefix}: duplicate priceModifier id '{rule.Id}'.");
            }

            if (rule.MultiplierDelta < -0.95 || rule.MultiplierDelta > 5.0)
            {
                errors.Add($"{rulePrefix}: multiplierDelta ({rule.MultiplierDelta}) must be in -0.95..5.0.");
            }

            ValidateLocalizationKey(rule.DisplayLabelKey, worldIndex, $"{rulePrefix}.displayLabelKey", errors);

            if (rule.RegionIds is not null)
            {
                foreach (var regionId in rule.RegionIds)
                {
                    if (!worldIndex.Regions.ContainsKey(regionId))
                    {
                        errors.Add($"{rulePrefix}: regionIds references unknown WorldState region '{regionId}'.");
                    }
                }
            }

            if (rule.FactionIds is not null)
            {
                foreach (var factionId in rule.FactionIds)
                {
                    if (!allFactionIds.Contains(factionId))
                    {
                        errors.Add($"{rulePrefix}: factionIds references unknown faction '{factionId}'.");
                    }
                }
            }

            if (rule.Condition is not null)
            {
                DialogueQuestContentValidator.ValidateEmbeddedCondition(
                    rule.Condition,
                    $"{rulePrefix}.condition",
                    content,
                    worldIndex,
                    errors);
            }
        }
    }

    private static void ValidateFactionAndRankRef(
        string? factionId,
        string? guildRankId,
        GameContent content,
        HashSet<string> allFactionIds,
        string prefix,
        List<string> errors)
    {
        if (!string.IsNullOrWhiteSpace(factionId))
        {
            if (!allFactionIds.Contains(factionId))
            {
                errors.Add($"{prefix}: requiredFactionId references unknown faction '{factionId}'.");
            }
            else if (!string.IsNullOrWhiteSpace(guildRankId)
                && content.Factions.TryGetValue(factionId, out var faction))
            {
                var ranks = faction.Membership?.Ranks;
                if (ranks is null || !ranks.Any(r => string.Equals(r.Id, guildRankId, StringComparison.Ordinal)))
                {
                    errors.Add($"{prefix}: requiredGuildRankId '{guildRankId}' does not exist in faction '{factionId}'.");
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(guildRankId))
        {
            errors.Add($"{prefix}: requiredGuildRankId '{guildRankId}' requires requiredFactionId to be set.");
        }
    }

    private static void ValidateLocalizationKey(
        string? key,
        DialogueQuestContentValidator.WorldIndex worldIndex,
        string context,
        List<string> errors)
    {
        if (!string.IsNullOrWhiteSpace(key) && worldIndex.LocalizationKeys.Count > 0 && !worldIndex.LocalizationKeys.Contains(key))
        {
            errors.Add($"{context}: references unknown localization key '{key}'.");
        }
    }

    private static void CollectRemaps(
        IReadOnlyDictionary<string, string>? remaps,
        Dictionary<string, string> target,
        string context,
        List<string> errors)
    {
        if (remaps is null)
        {
            return;
        }

        foreach (var kvp in remaps)
        {
            if (string.IsNullOrWhiteSpace(kvp.Key) || string.IsNullOrWhiteSpace(kvp.Value))
            {
                errors.Add($"{context}: remap entries must have non-empty keys and values.");
                continue;
            }

            if (string.Equals(kvp.Key, kvp.Value, StringComparison.Ordinal))
            {
                errors.Add($"{context}: self-remap '{kvp.Key}' -> '{kvp.Value}' is invalid.");
                continue;
            }

            target[kvp.Key] = kvp.Value;
        }
    }

    private static void ValidateAcyclicRemaps(
        Dictionary<string, string> remaps,
        string context,
        List<string> errors)
    {
        foreach (var start in remaps.Keys)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { start };
            var current = start;
            while (remaps.TryGetValue(current, out var next))
            {
                if (!visited.Add(next))
                {
                    errors.Add($"{context}: cyclic remap detected involving '{start}' and '{next}'.");
                    break;
                }

                current = next;
            }
        }
    }
}
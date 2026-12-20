// <copyright file="MerchantEconomyContentTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Unit tests for Merchant, Service &amp; Economy structured content loading, validation, and migrations (#40).
/// </summary>
public sealed class MerchantEconomyContentTests
{
    [Fact]
    public async Task StarterMerchantEconomyContent_LoadsAndValidatesCleanly()
    {
        var content = await LoadRealContentAsync();

        Assert.True(content.EconomyPolicies.ContainsKey("srd-default-economy"));
        Assert.True(content.Services.ContainsKey("spell-cure-wounds"));
        Assert.True(content.Services.ContainsKey("spell-identify"));
        Assert.True(content.Services.ContainsKey("lodging-modest"));
        Assert.True(content.Services.ContainsKey("hireling-skilled"));
        Assert.True(content.Services.ContainsKey("training-goblin-language"));
        Assert.True(content.CraftingRecipes.ContainsKey("brew-potion-of-healing"));
        Assert.True(content.CraftingRecipes.ContainsKey("forge-longsword"));
        Assert.True(content.Merchants.ContainsKey("watchtower-quartermaster"));
        Assert.True(content.Merchants.ContainsKey("watchtower-apothecary"));
        Assert.True(content.Merchants.ContainsKey("frontier-fence"));

        var errors = MerchantEconomyContentValidator.Validate(content);
        Assert.Empty(errors);
    }

    [Fact]
    public void MigrationHelpers_ResolveChainedIdsAcrossVersions()
    {
        var merchants = new[]
        {
            new MerchantDefinition(
                "watchtower-quartermaster",
                "Quartermaster",
                "Desc",
                MerchantType.GuildQuartermaster,
                new MerchantWealthDefinition(StartingCopper: 1000),
                new MerchantTradePolicyDefinition(),
                SchemaVersion: 3,
                Migrations: new[]
                {
                    new MerchantMigrationDefinition(
                        1,
                        2,
                        MerchantIdRemaps: new Dictionary<string, string> { ["old-quartermaster"] = "garrison-vendor" },
                        ServiceIdRemaps: new Dictionary<string, string> { ["old-inn"] = "lodging-modest" },
                        RecipeIdRemaps: new Dictionary<string, string> { ["old-sword"] = "forge-longsword" }),
                    new MerchantMigrationDefinition(
                        2,
                        3,
                        MerchantIdRemaps: new Dictionary<string, string> { ["garrison-vendor"] = "watchtower-quartermaster" }),
                }),
        };

        var policies = new[]
        {
            new EconomyPolicyDefinition(
                "srd-default-economy",
                "Default",
                "Desc",
                new EconomySettingsDefinition(),
                SchemaVersion: 2,
                Migrations: new[]
                {
                    new EconomyPolicyMigrationDefinition(
                        1,
                        2,
                        PolicyIdRemaps: new Dictionary<string, string> { ["legacy-economy"] = "srd-default-economy" }),
                }),
        };

        Assert.Equal("watchtower-quartermaster", MerchantEconomyContentValidator.ResolveMigratedMerchantId("old-quartermaster", merchants));
        Assert.Equal("lodging-modest", MerchantEconomyContentValidator.ResolveMigratedServiceId("old-inn", Array.Empty<ServiceDefinition>(), merchants));
        Assert.Equal("forge-longsword", MerchantEconomyContentValidator.ResolveMigratedRecipeId("old-sword", Array.Empty<CraftingRecipeDefinition>(), merchants));
        Assert.Equal("srd-default-economy", MerchantEconomyContentValidator.ResolveMigratedEconomyPolicyId("legacy-economy", policies));
    }

    [Fact]
    public async Task Validator_RejectsInvalidMerchantStockFenceAndCrossRefs()
    {
        var baseContent = await LoadRealContentAsync();
        var badMerchant = new MerchantDefinition(
            "broken-fence",
            "Broken Fence",
            "Invalid test merchant.",
            MerchantType.Fence,
            new MerchantWealthDefinition(StartingCopper: 500, MaxCopper: 100),
            new MerchantTradePolicyDefinition(
                AcceptedItemIds: new[] { "dagger" },
                RefusedItemIds: new[] { "dagger" }),
            FactionId: "nonexistent-faction",
            JurisdictionId: "nonexistent-jurisdiction",
            EconomyPolicyId: "nonexistent-policy",
            StockEntries: new[]
            {
                new MerchantStockEntryDefinition(
                    "unique-restock",
                    "nonexistent-item",
                    1,
                    2,
                    Unique: true,
                    RestockBehavior: StockRestockBehavior.Full),
            },
            ServiceIds: new[] { "nonexistent-service" },
            RecipeIds: new[] { "nonexistent-recipe" },
            Fence: null);

        var content = baseContent with
        {
            Merchants = new Dictionary<string, MerchantDefinition>(baseContent.Merchants)
            {
                [badMerchant.Id] = badMerchant,
            },
        };

        var errors = MerchantEconomyContentValidator.Validate(content);

        Assert.Contains(errors, e => e.Contains("maxCopper", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("nonexistent-faction", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("nonexistent-jurisdiction", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("nonexistent-policy", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("nonexistent-item", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unique stock entries must use restockBehavior 'None'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("both acceptedItemIds and refusedItemIds", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("requires a fence policy block", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("nonexistent-service", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("nonexistent-recipe", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Validator_RejectsInvalidServiceSpellLevelAndTrainingTargets()
    {
        var baseContent = await LoadRealContentAsync();
        var badSpellService = new ServiceDefinition(
            "bad-spell-service",
            "Bad Spell Service",
            "Wrong spell level.",
            ServiceCategory.Spellcasting,
            5000,
            ServiceCostUnit.Flat,
            Spellcasting: new SpellcastingServiceDefinition(SpellLevel: 3, SpellId: "cure-wounds"));

        var badTrainingService = new ServiceDefinition(
            "bad-training-service",
            "Bad Training Service",
            "Unknown language target.",
            ServiceCategory.Training,
            100,
            ServiceCostUnit.PerItemValueFraction,
            ItemValueCostFraction: null,
            Training: new TrainingServiceDefinition(TrainingType.Language, "klingon", RequiredDays: 10));

        var content = baseContent with
        {
            Services = new Dictionary<string, ServiceDefinition>(baseContent.Services)
            {
                [badSpellService.Id] = badSpellService,
                [badTrainingService.Id] = badTrainingService,
            },
        };

        var errors = MerchantEconomyContentValidator.Validate(content);

        Assert.Contains(errors, e => e.Contains("does not match spell 'cure-wounds' level", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("requires itemValueCostFraction > 0", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("is not a valid language", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Validator_RejectsInvalidCraftingRecipe()
    {
        var baseContent = await LoadRealContentAsync();
        var badRecipe = new CraftingRecipeDefinition(
            "bad-recipe",
            "Bad Recipe",
            "Invalid recipe.",
            CraftingRecipeKind.NonmagicalCrafting,
            OutputItemId: "nonexistent-output",
            OutputQuantity: 1,
            RawMaterialCostCopper: 100,
            Ingredients: new[]
            {
                new RecipeIngredientDefinition("vial", 1),
                new RecipeIngredientDefinition("vial", 2),
            },
            AllowPlayerCrafting: false,
            AllowMerchantCommission: false);

        var content = baseContent with
        {
            CraftingRecipes = new Dictionary<string, CraftingRecipeDefinition>(baseContent.CraftingRecipes)
            {
                [badRecipe.Id] = badRecipe,
            },
        };

        var errors = MerchantEconomyContentValidator.Validate(content);

        Assert.Contains(errors, e => e.Contains("nonexistent-output", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("duplicate ingredient itemId 'vial'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("allowPlayerCrafting or allowMerchantCommission", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Validator_RejectsDuplicateDefaultEconomyPolicyNonMonotonicTableAndCyclicMigrations()
    {
        var baseContent = await LoadRealContentAsync();
        var badPolicy = new EconomyPolicyDefinition(
            "second-default-economy",
            "Second Default",
            "Conflicting default policy.",
            new EconomySettingsDefinition(MinPriceMultiplier: 2.0, MaxPriceMultiplier: 1.0),
            IsDefault: true,
            SpellcastingServiceTable: new[]
            {
                new SpellcastingServiceTierDefinition(0, 5000, SettlementSize.Village),
                new SpellcastingServiceTierDefinition(1, 3000, SettlementSize.Village),
            },
            ReputationPriceModifiers: new[]
            {
                new ReputationPriceModifierDefinition("nonexistent-tier", "watch-guard"),
            },
            Migrations: new[]
            {
                new EconomyPolicyMigrationDefinition(
                    1,
                    2,
                    PolicyIdRemaps: new Dictionary<string, string>
                    {
                        ["policy-a"] = "policy-b",
                        ["policy-b"] = "policy-a",
                    }),
            });

        var content = baseContent with
        {
            EconomyPolicies = new Dictionary<string, EconomyPolicyDefinition>(baseContent.EconomyPolicies)
            {
                [badPolicy.Id] = badPolicy,
            },
        };

        var errors = MerchantEconomyContentValidator.Validate(content);

        Assert.Contains(errors, e => e.Contains("expected at most 1 default policy", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("maxPriceMultiplier", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("is less than previous tier", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("does not exist in faction 'watch-guard'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("cyclic remap detected", StringComparison.Ordinal));
    }

    private static async Task<GameContent> LoadRealContentAsync()
    {
        var root = FindContentRoot();
        var loader = new JsonContentLoader(root);
        return await loader.LoadAsync();
    }

    private static string FindContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }
}
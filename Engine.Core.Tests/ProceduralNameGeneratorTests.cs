// <copyright file="ProceduralNameGeneratorTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Tests for procedural name cultures, deterministic name resolution, uniqueness scopes, collision handling,
/// category coverage, and starter-content integration.
/// </summary>
public sealed class ProceduralNameGeneratorTests
{
    private static readonly string[] BorderlandsBiomes =
    {
        "borderland-woods", "craggy-hills", "river-marsh", "grassy-plains", "misty-moorlands",
    };

    private static readonly string[] FrostBiomes =
    {
        "frozen-timber", "glacial-crags", "wind-scoured-tundra",
    };

    /// <summary>
    /// Verifies seeded culture rosters are compatible, vary across seeds, exclude fallback cultures,
    /// and propagate a stable dominant culture per region bucket.
    /// </summary>
    [Fact]
    public void CultureSelection_SelectsCompatibleThematicRosterAndRegions()
    {
        var content = LoadProceduralContent();
        var borderlandsContent = content.WorldgenThemes["wilds-borderlands"];
        var borderlandsThemeTags = new HashSet<string>(borderlandsContent.ThemeTags ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var rosters = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 24; seed++)
        {
            var roster = NameGenerator.SelectWorldCultures(seed, content, "wilds-borderlands", BorderlandsBiomes);
            Assert.InRange(roster.Count, 2, 4);
            Assert.DoesNotContain("common-tongue", roster);
            foreach (var cultureId in roster)
            {
                var culture = content.NameCultures[cultureId];
                Assert.False(culture.IsFallback);
                if (culture.ThemeTags is { Count: > 0 })
                {
                    Assert.Contains(culture.ThemeTags, borderlandsThemeTags.Contains);
                }

                if (culture.AnyBiomeIds is { Count: > 0 })
                {
                    Assert.Contains(culture.AnyBiomeIds, BorderlandsBiomes.Contains);
                }
            }

            rosters.Add(string.Join(',', roster));
        }

        Assert.True(rosters.Count > 1, "Seeded world culture selection should vary across seeds.");

        var frostRoster = NameGenerator.SelectWorldCultures(42UL, content, "frostbound-reaches", FrostBiomes);
        Assert.InRange(frostRoster.Count, 2, 4);
        Assert.DoesNotContain("common-tongue", frostRoster);
        var frostCultures = frostRoster.Select(id => content.NameCultures[id]).ToArray();
        Assert.All(frostCultures, c =>
        {
            if (c.ThemeTags is { Count: > 0 })
            {
                Assert.Contains("frost", c.ThemeTags, StringComparer.OrdinalIgnoreCase);
            }

            if (c.AnyBiomeIds is { Count: > 0 })
            {
                Assert.Contains(c.AnyBiomeIds, FrostBiomes.Contains);
            }
        });

        // Across multiple frost seeds, the arctic-specific culture participates in some but not every roster.
        var frostRosterSamples = Enumerable.Range(1, 24)
            .Select(seed => NameGenerator.SelectWorldCultures((ulong)seed, content, "frostbound-reaches", FrostBiomes))
            .ToArray();
        Assert.Contains(frostRosterSamples, roster => roster.Contains("frostbound-nomads"));
        Assert.Contains(frostRosterSamples, roster => !roster.Contains("frostbound-nomads"));

        var map = OverlandGenerator.Generate(
            777UL,
            content,
            "wilds-borderlands",
            new WorldGenerationOptions(Size: WorldSize.Small));
        var worldRoster = NameGenerator.SelectWorldCultures(777UL, content, map);
        var context = new NameGenerationContext(777UL, content, worldRoster, registry: null, map: map);
        var site = map.GetStartingSite();
        var first = context.ResolveDominantCulture(site.X, site.Y);
        var second = context.ResolveDominantCulture(site.X, site.Y);
        Assert.NotNull(first);
        Assert.Equal(first, second);
        Assert.Contains(first!, worldRoster);
        var sameRegionSite = new OverlandSite(
            site.SiteId + "-same-region",
            "Same Region",
            site.TemplateId,
            site.SiteKind,
            site.ThemeId,
            site.BiomeId,
            site.X + 1,
            site.Y,
            site.SettlementTier,
            site.DangerTier);
        Assert.Equal(first, context.ResolveDominantCulture(sameRegionSite.X, sameRegionSite.Y));
    }

    /// <summary>
    /// Verifies explicit table overrides, culture/species compatibility filters, specificity ranking,
    /// relaxation order, and caller fallback names.
    /// </summary>
    [Fact]
    public void NameResolution_HonorsOverridesFiltersSpecificityAndRelaxation()
    {
        var baseContent = LoadProceduralContent();
        var cultures = new Dictionary<string, NameCultureDefinition>(StringComparer.Ordinal)
        {
            ["culture-a"] = new("culture-a", "Culture A", "A", Weight: 10, IsFallback: true),
            ["culture-b"] = new("culture-b", "Culture B", "B", Weight: 10),
        };
        var tables = new Dictionary<string, NameTableDefinition>(StringComparer.Ordinal)
        {
            ["person-a-human"] = MakeTable("person-a-human", NameTableCategory.Person, new[] { "culture-a" }, "Ahuman", speciesIds: new[] { "human" }),
            ["person-a-dwarf"] = MakeTable("person-a-dwarf", NameTableCategory.Person, new[] { "culture-a" }, "Adwarf", speciesIds: new[] { "dwarf" }),
            ["person-b-human"] = MakeTable("person-b-human", NameTableCategory.Person, new[] { "culture-b" }, "Bhuman", speciesIds: new[] { "human" }),
            ["person-generic-human"] = MakeTable("person-generic-human", NameTableCategory.Person, Array.Empty<string>(), "GenericHuman", speciesIds: new[] { "human" }),
            ["person-generic"] = MakeTable("person-generic", NameTableCategory.Person, Array.Empty<string>(), "Generic"),
            ["person-region"] = MakeTable("person-region", NameTableCategory.Person, new[] { "culture-a" }, "RegionHuman", speciesIds: new[] { "human" }, regionIds: new[] { "test-region" }),
            ["person-faction"] = MakeTable("person-faction", NameTableCategory.Person, new[] { "culture-a" }, "FactionHuman", speciesIds: new[] { "human" }, factionIds: new[] { "guild-x" }),
            ["item-a"] = MakeTable("item-a", NameTableCategory.Item, new[] { "culture-a" }, "Amber"),
            ["item-generic-a"] = MakeTable("item-generic-a", NameTableCategory.Item, new[] { "culture-b" }, "Bitem"),
        };
        var content = baseContent with { NameCultures = cultures, NameTables = tables };

        var contextA = new NameGenerationContext(100UL, content, new[] { "culture-a" });
        Assert.Equal("Ahuman", contextA.Generate(new NameGenerationRequest("npc/1", NameTableCategory.Person, DominantCultureId: "culture-a", SpeciesId: "human")));
        Assert.Equal("Adwarf", contextA.Generate(new NameGenerationRequest("npc/2", NameTableCategory.Person, DominantCultureId: "culture-a", SpeciesId: "dwarf")));
        Assert.Equal("Generic", contextA.Generate(new NameGenerationRequest("npc/3", NameTableCategory.Person, DominantCultureId: "culture-a", SpeciesId: "elf")));

        // Explicit override bypasses culture compatibility but still requires the requested category.
        Assert.Equal(
            "Bhuman",
            contextA.Generate(new NameGenerationRequest("npc/4", NameTableCategory.Person, ExplicitNameTableId: "person-b-human", DominantCultureId: "culture-a", SpeciesId: "human")));

        // Region filter is honored first, then dropped before faction/species relaxation.
        Assert.Equal(
            "Ahuman",
            contextA.Generate(new NameGenerationRequest("npc/5", NameTableCategory.Person, DominantCultureId: "culture-a", SpeciesId: "human", RegionId: "other-region")));
        Assert.Equal(
            "RegionHuman",
            contextA.Generate(new NameGenerationRequest("npc/6", NameTableCategory.Person, DominantCultureId: "culture-a", SpeciesId: "human", RegionId: "test-region")));
        Assert.Equal(
            "FactionHuman",
            contextA.Generate(new NameGenerationRequest("npc/7", NameTableCategory.Person, DominantCultureId: "culture-a", SpeciesId: "human", FactionIds: new[] { "guild-x" })));

        var contextB = new NameGenerationContext(101UL, content, new[] { "culture-b" });
        Assert.Equal("Bhuman", contextB.Generate(new NameGenerationRequest("npc/1", NameTableCategory.Person, DominantCultureId: "culture-b", SpeciesId: "human")));
        Assert.Equal("Bitem", contextB.Generate(new NameGenerationRequest("item/1", NameTableCategory.Item, DominantCultureId: "culture-b")));

        // Culture-agnostic fallback stage selects generic species tables when no selected-culture table matches.
        var cultureAgnosticContent = content with
        {
            NameTables = new Dictionary<string, NameTableDefinition>(StringComparer.Ordinal)
            {
                ["person-b-human"] = tables["person-b-human"],
                ["person-generic-human"] = tables["person-generic-human"],
            },
        };
        var agnosticContext = new NameGenerationContext(102UL, cultureAgnosticContent, new[] { "culture-a" });
        Assert.Equal(
            "GenericHuman",
            agnosticContext.Generate(new NameGenerationRequest("npc/1", NameTableCategory.Person, DominantCultureId: "culture-a", SpeciesId: "human")));

        // No matching category table returns the caller fallback.
        var fallbackName = contextA.Generate(new NameGenerationRequest(
            "faction/1",
            NameTableCategory.Faction,
            FallbackName: "Fallback Faction"));
        Assert.Equal("Fallback Faction", fallbackName);
    }

    /// <summary>
    /// Verifies title case, forbidden names, retries, suffix pool and numeric fallback collisions,
    /// assignment caching, and Region/Campaign/Global uniqueness scopes.
    /// </summary>
    [Fact]
    public void NameUniqueness_HandlesScopesSuffixesForbiddenNamesAndAssignments()
    {
        var baseContent = LoadProceduralContent();
        var cultures = new Dictionary<string, NameCultureDefinition>(StringComparer.Ordinal)
        {
            ["culture-a"] = new("culture-a", "Culture A", "A", Weight: 10, IsFallback: true),
        };

        var campaignPolicy = new NameUniquenessPolicy(
            EnforceUniqueWithinScope: true,
            Scope: NameUniquenessScope.Campaign,
            MaxCollisionRetries: 2,
            CollisionSuffixPoolId: "suffix",
            ForbiddenNames: new[] { "Bram" },
            TitleCase: true);
        var campaignTable = new NameTableDefinition(
            Id: "person-campaign",
            Name: "Campaign",
            Description: "Campaign",
            SchemaVersion: 2,
            Category: NameTableCategory.Person,
            Pools: new[]
            {
                new NamePool("word", new[] { new WeightedNameEntry("alden", 10), new WeightedNameEntry("bram", 10), new WeightedNameEntry("cora", 10) }),
                new NamePool("suffix", new[] { new WeightedNameEntry("the bold", 10), new WeightedNameEntry("the keen", 10) }),
            },
            Patterns: new[] { new NamePattern("{word}", 1, MinLength: 2, MaxLength: 48) },
            CultureIds: new[] { "culture-a" },
            UniquenessPolicy: campaignPolicy,
            Weight: 10);
        var campaignContent = baseContent with
        {
            NameCultures = cultures,
            NameTables = new Dictionary<string, NameTableDefinition>(StringComparer.Ordinal) { ["person-campaign"] = campaignTable },
        };
        var campaignContext = new NameGenerationContext(200UL, campaignContent, new[] { "culture-a" });
        var generated = new List<string>();
        for (var i = 0; i < 8; i++)
        {
            generated.Add(campaignContext.Generate(new NameGenerationRequest($"npc/{i}", NameTableCategory.Person, DominantCultureId: "culture-a")));
        }

        Assert.Equal(8, generated.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.DoesNotContain(generated, name => string.Equals(name, "Bram", StringComparison.OrdinalIgnoreCase));
        Assert.All(generated, name => Assert.Equal(char.ToUpperInvariant(name[0]), name[0]));
        var cached = campaignContext.Generate(new NameGenerationRequest("npc/0", NameTableCategory.Person, DominantCultureId: "culture-a"));
        Assert.Equal(generated[0], cached);

        // Single candidate + single suffix pool forces suffix on second collision, numeric suffix on third.
        var suffixTable = MakeTable(
            "person-suffix",
            NameTableCategory.Person,
            new[] { "culture-a" },
            "Alder",
            policy: new NameUniquenessPolicy(
                EnforceUniqueWithinScope: true,
                Scope: NameUniquenessScope.Campaign,
                MaxCollisionRetries: 1,
                CollisionSuffixPoolId: "suffix",
                TitleCase: true),
            extraPools: new[] { new NamePool("suffix", new[] { new WeightedNameEntry("the Bold", 10) }) });
        var suffixContent = baseContent with
        {
            NameCultures = cultures,
            NameTables = new Dictionary<string, NameTableDefinition>(StringComparer.Ordinal) { ["person-suffix"] = suffixTable },
        };
        var suffixContext = new NameGenerationContext(201UL, suffixContent, new[] { "culture-a" });
        Assert.Equal("Alder", suffixContext.Generate(new NameGenerationRequest("npc/1", NameTableCategory.Person, DominantCultureId: "culture-a")));
        Assert.Equal("Alder The Bold", suffixContext.Generate(new NameGenerationRequest("npc/2", NameTableCategory.Person, DominantCultureId: "culture-a")));
        Assert.Equal("Alder 2", suffixContext.Generate(new NameGenerationRequest("npc/3", NameTableCategory.Person, DominantCultureId: "culture-a")));

        // Region scope allows the same name in distinct regions but unique inside one region.
        var regionTable = MakeTable(
            "person-region",
            NameTableCategory.Person,
            new[] { "culture-a" },
            "Birch",
            policy: new NameUniquenessPolicy(
                EnforceUniqueWithinScope: true,
                Scope: NameUniquenessScope.Region,
                MaxCollisionRetries: 1,
                TitleCase: true));
        var regionContent = baseContent with
        {
            NameCultures = cultures,
            NameTables = new Dictionary<string, NameTableDefinition>(StringComparer.Ordinal) { ["person-region"] = regionTable },
        };
        var regionContext = new NameGenerationContext(202UL, regionContent, new[] { "culture-a" });
        var regionA1 = regionContext.Generate(new NameGenerationRequest("npc/a1", NameTableCategory.Person, RegionKey: "region-a", DominantCultureId: "culture-a"));
        var regionA2 = regionContext.Generate(new NameGenerationRequest("npc/a2", NameTableCategory.Person, RegionKey: "region-a", DominantCultureId: "culture-a"));
        var regionB1 = regionContext.Generate(new NameGenerationRequest("npc/b1", NameTableCategory.Person, RegionKey: "region-b", DominantCultureId: "culture-a"));
        Assert.Equal("Birch", regionA1);
        Assert.Equal("Birch 2", regionA2);
        Assert.Equal("Birch", regionB1);

        // Global scope is unique across categories within the same world.
        var globalPolicy = new NameUniquenessPolicy(
            EnforceUniqueWithinScope: true,
            Scope: NameUniquenessScope.Global,
            MaxCollisionRetries: 1,
            TitleCase: true);
        var globalContent = baseContent with
        {
            NameCultures = cultures,
            NameTables = new Dictionary<string, NameTableDefinition>(StringComparer.Ordinal)
            {
                ["person-global"] = MakeTable("person-global", NameTableCategory.Person, new[] { "culture-a" }, "Amber", policy: globalPolicy),
                ["item-global"] = MakeTable("item-global", NameTableCategory.Item, new[] { "culture-a" }, "Amber", policy: globalPolicy),
            },
        };
        var globalContext = new NameGenerationContext(203UL, globalContent, new[] { "culture-a" });
        Assert.Equal("Amber", globalContext.Generate(new NameGenerationRequest("npc/g1", NameTableCategory.Person, DominantCultureId: "culture-a")));
        Assert.Equal("Amber 2", globalContext.Generate(new NameGenerationRequest("item/g1", NameTableCategory.Item, DominantCultureId: "culture-a")));
    }

    /// <summary>
    /// Verifies starter-world generation uses seeded cultures across all categories, builds culture-specific
    /// tavern names, and reproduces identical names with a fresh registry and identical seed.
    /// </summary>
    [Fact]
    public void StarterWorldGeneration_IsDeterministicAndCoversNameCategories()
    {
        var content = LoadProceduralContent();
        var options = new WorldGenerationOptions(Size: WorldSize.Small, FactionCount: 3, HazardIntensity: 0, MonsterAbundance: 0, WildlifeAbundance: 0);
        var firstRegistry = new NameUniquenessRegistry();
        var firstMap = OverlandGenerator.Generate(9001UL, content, "wilds-borderlands", options, nameRegistry: firstRegistry);
        var firstCivics = CivicsGenerator.GenerateWorldCivics(9001UL, firstMap, content, firstRegistry);
        var firstNaming = new NameGenerationContext(9001UL, content, NameGenerator.SelectWorldCultures(9001UL, content, firstMap), firstRegistry, firstMap);
        var firstSite = firstMap.GetStartingSite();
        var firstSettlement = SettlementGenerator.GenerateForSite(firstMap, firstSite, content, firstNaming).Value;
        var firstPopulace = PopulaceGenerator.GenerateSettlementPopulace(9001UL, firstMap, firstSite, firstSettlement, content, firstCivics, CivicsGenerator.GenerateSettlementCivics(firstCivics, firstSite, content, true), firstRegistry);

        var secondRegistry = new NameUniquenessRegistry();
        var secondMap = OverlandGenerator.Generate(9001UL, content, "wilds-borderlands", options, nameRegistry: secondRegistry);
        var secondCivics = CivicsGenerator.GenerateWorldCivics(9001UL, secondMap, content, secondRegistry);
        var secondNaming = new NameGenerationContext(9001UL, content, NameGenerator.SelectWorldCultures(9001UL, content, secondMap), secondRegistry, secondMap);
        var secondSite = secondMap.GetStartingSite();
        var secondSettlement = SettlementGenerator.GenerateForSite(secondMap, secondSite, content, secondNaming).Value;
        var secondPopulace = PopulaceGenerator.GenerateSettlementPopulace(9001UL, secondMap, secondSite, secondSettlement, content, secondCivics, CivicsGenerator.GenerateSettlementCivics(secondCivics, secondSite, content, true), secondRegistry);

        Assert.Equal(firstMap.WorldName, secondMap.WorldName);
        Assert.Equal(firstMap.Sites.Values.Select(s => s.Name), secondMap.Sites.Values.Select(s => s.Name));
        Assert.Equal(firstCivics.Factions.Select(f => f.Definition.Name), secondCivics.Factions.Select(f => f.Definition.Name));
        Assert.Equal(firstSettlement.Buildings.Select(b => b.Name), secondSettlement.Buildings.Select(b => b.Name));
        Assert.Equal(firstPopulace.Npcs.Select(n => n.Name), secondPopulace.Npcs.Select(n => n.Name));
        Assert.DoesNotContain("Crossroads Tavern & Inn", firstSettlement.Buildings.Select(b => b.Name));
        Assert.DoesNotContain("Grand Market Tavern", firstSettlement.Buildings.Select(b => b.Name));
        Assert.NotEmpty(firstPopulace.Npcs);

        foreach (var category in Enum.GetValues<NameTableCategory>())
        {
            var request = category == NameTableCategory.Person
                ? new NameGenerationRequest($"coverage/{category}/human", category, SpeciesId: "human")
                : new NameGenerationRequest($"coverage/{category}", category);
            var generated = firstNaming.Generate(request);
            Assert.False(string.IsNullOrWhiteSpace(generated));
        }

        var campaignUniqueNames = firstPopulace.Npcs.Select(n => n.Name).ToArray();
        Assert.Equal(campaignUniqueNames.Length, campaignUniqueNames.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    /// <summary>
    /// Verifies starter culture tables always produce valid names across seeds, categories, and all SRD species.
    /// </summary>
    [Fact]
    public void StarterNameTables_ProduceValidNamesAcrossFiftySeedsAndSpecies()
    {
        var content = LoadProceduralContent();
        var speciesIds = new[] { "dragonborn", "dwarf", "elf", "gnome", "goliath", "halfling", "human", "orc", "tiefling" };
        var categories = new[]
        {
            NameTableCategory.Place,
            NameTableCategory.Settlement,
            NameTableCategory.Region,
            NameTableCategory.Tavern,
            NameTableCategory.Dungeon,
            NameTableCategory.Faction,
            NameTableCategory.Quest,
            NameTableCategory.Item,
        };
        for (ulong seed = 1; seed <= 50; seed++)
        {
            var roster = NameGenerator.SelectWorldCultures(seed, content, "wilds-borderlands", BorderlandsBiomes);
            var context = new NameGenerationContext(seed, content, roster);
            var dominant = context.ResolveDominantCulture((int)(seed % 24), (int)((seed * 7) % 24), BorderlandsBiomes[0]);
            foreach (var category in categories)
            {
                var generated = context.Generate(new NameGenerationRequest(
                    $"fuzz/{seed}/{category}",
                    category,
                    DominantCultureId: dominant));
                Assert.False(string.IsNullOrWhiteSpace(generated));
                Assert.NotEqual("Unnamed", generated);
            }

            foreach (var species in speciesIds)
            {
                var generated = context.Generate(new NameGenerationRequest(
                    $"fuzz/{seed}/person/{species}",
                    NameTableCategory.Person,
                    DominantCultureId: dominant,
                    SpeciesId: species));
                Assert.False(string.IsNullOrWhiteSpace(generated));
                Assert.NotEqual("Unnamed", generated);
            }
        }
    }

    /// <summary>
    /// Verifies validation rejects unknown culture references and content without a fallback culture.
    /// </summary>
    [Fact]
    public void NameCultureValidation_RejectsUnknownReferencesAndMissingFallback()
    {
        var content = LoadProceduralContent();
        var brokenTable = MakeTable("broken-culture-table", NameTableCategory.Person, new[] { "missing-culture" }, "Name");
        var withBrokenTable = content with
        {
            NameTables = new Dictionary<string, NameTableDefinition>(content.NameTables)
            {
                [brokenTable.Id] = brokenTable,
            },
        };
        var errors = ProceduralContentValidator.Validate(withBrokenTable);
        Assert.Contains(errors, e => e.Contains("unknown name culture 'missing-culture'", StringComparison.Ordinal));

        var withoutFallback = content with
        {
            NameCultures = content.NameCultures
                .Where(kvp => !kvp.Value.IsFallback)
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.Ordinal),
        };
        var fallbackErrors = ProceduralContentValidator.Validate(withoutFallback);
        Assert.Contains(fallbackErrors, e => e.Contains("at least one culture must set isFallback", StringComparison.Ordinal));

        var brokenCulture = new NameCultureDefinition(
            "broken-culture",
            "Broken",
            "Broken",
            Weight: 0,
            AnyBiomeIds: new[] { "nonexistent-biome" },
            SpeciesIds: new[] { "nonexistent-species" },
            IsFallback: true);
        var withBrokenCulture = content with
        {
            NameCultures = new Dictionary<string, NameCultureDefinition>(content.NameCultures)
            {
                [brokenCulture.Id] = brokenCulture,
            },
        };
        var cultureErrors = ProceduralContentValidator.Validate(withBrokenCulture);
        Assert.Contains(cultureErrors, e => e.Contains("unknown species 'nonexistent-species'", StringComparison.Ordinal));
        Assert.Contains(cultureErrors, e => e.Contains("unknown biome 'nonexistent-biome'", StringComparison.Ordinal));
        Assert.Contains(cultureErrors, e => e.Contains("weight must be >= 1", StringComparison.Ordinal));
    }

    private static NameTableDefinition MakeTable(
        string id,
        NameTableCategory category,
        IReadOnlyList<string> cultureIds,
        string name,
        NameUniquenessPolicy? policy = null,
        int weight = 10,
        IReadOnlyList<string>? speciesIds = null,
        IReadOnlyList<string>? regionIds = null,
        IReadOnlyList<string>? factionIds = null,
        IReadOnlyList<NamePool>? extraPools = null)
    {
        var pools = new List<NamePool>
        {
            new("word", new[] { new WeightedNameEntry(name, 10) }),
        };
        if (extraPools is not null)
        {
            pools.AddRange(extraPools);
        }

        return new NameTableDefinition(
            Id: id,
            Name: id,
            Description: id,
            SchemaVersion: 2,
            Category: category,
            Pools: pools,
            Patterns: new[] { new NamePattern("{word}", 1, MinLength: 2, MaxLength: 64) },
            SpeciesIds: speciesIds,
            RegionIds: regionIds,
            FactionIds: factionIds,
            CultureIds: cultureIds,
            UniquenessPolicy: policy ?? new NameUniquenessPolicy(
                EnforceUniqueWithinScope: false,
                Scope: NameUniquenessScope.None,
                MaxCollisionRetries: 1,
                TitleCase: true),
            Weight: weight);
    }

    private static GameContent LoadProceduralContent()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(
            Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
            isBuiltIn: true);
        var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        return composed.Content!;
    }

    private static string ResolveContentRoot()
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

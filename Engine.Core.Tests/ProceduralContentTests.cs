// <copyright file="ProceduralContentTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Unit tests for procedural content templates (worldgen themes, quest templates,
/// loot tables, NPC templates, name tables) and <see cref="ProceduralContentValidator"/>.
/// </summary>
public sealed class ProceduralContentTests
{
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

    /// <summary>
    /// Verifies that the starter procedural content in Content/ loads cleanly and passes validation.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public Task StarterProceduralContent_LoadsAndValidatesCleanly()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralCampaign = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId), isBuiltIn: true);
        var composed = ContentPackLoader.Compose(new[] { basePack, proceduralCampaign }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        var content = composed.Content!;

        Assert.NotEmpty(content.WorldgenThemes);
        Assert.NotEmpty(content.QuestTemplates);
        Assert.NotEmpty(content.LootTables);
        Assert.NotEmpty(content.NpcTemplates);
        Assert.NotEmpty(content.NameTables);

        Assert.Contains("wilds-borderlands", content.WorldgenThemes.Keys);
        Assert.Contains("radiant-goblin-bounty", content.QuestTemplates.Keys);
        Assert.Contains("radiant-clear-ruin", content.QuestTemplates.Keys);
        Assert.Contains("wilds-individual-loot", content.LootTables.Keys);
        Assert.Contains("wilds-ruin-hoard", content.LootTables.Keys);
        Assert.Contains("wilds-warden", content.NpcTemplates.Keys);
        Assert.Contains("frontier-wandering-scout", content.NpcTemplates.Keys);
        Assert.Equal(7, content.NameCultures.Count);
        Assert.Equal(119, content.NameTables.Count);
        Assert.Contains(content.NameCultures.Values, c => c.IsFallback);
        Assert.Contains("frontier-settlers-person-human", content.NameTables.Keys);
        Assert.Contains("frontier-settlers-dungeon", content.NameTables.Keys);
        Assert.Contains("common-tongue-item", content.NameTables.Keys);

        var errors = ProceduralContentValidator.Validate(content);
        Assert.Empty(errors);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Verifies that the Starter Procedural Generator Pack (endless-frontier) ships the full
    /// Watchtower-free building block set: 2 themes with 8 biomes and 8 site templates, 4 factions,
    /// 1 jurisdiction, 13 NPC archetypes spanning all 9 SRD species, 4 static merchants,
    /// 16 procedural merchant archetypes, 27 dialogue archetypes, 7 name cultures and 119 name tables,
    /// 60 radiant quest templates across all 11 categories, 14 CR 0-5 encounter tables,
    /// and 10 CR 0-5 loot tables.
    /// </summary>
    [Fact]
    public void StarterProceduralGeneratorPack_ContainsCompleteBuildingBlocks()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(
            Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
            isBuiltIn: true);

        Assert.NotNull(proceduralPack.Manifest.Campaign);
        Assert.Contains("wilds-borderlands", proceduralPack.Manifest.Campaign!.WorldgenThemeIds!);
        Assert.Contains("frostbound-reaches", proceduralPack.Manifest.Campaign.WorldgenThemeIds!);
        Assert.NotNull(proceduralPack.Manifest.Campaign.WorldgenPresets);
        Assert.True(proceduralPack.Manifest.Campaign.WorldgenPresets!.Count >= 3);

        var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        var content = composed.Content!;

        // 2 themes with 5 + 3 biomes and 8 distinct site templates
        Assert.Contains("wilds-borderlands", content.WorldgenThemes.Keys);
        Assert.Contains("frostbound-reaches", content.WorldgenThemes.Keys);

        var borderlands = content.WorldgenThemes["wilds-borderlands"];
        Assert.Equal(5, borderlands.Biomes.Count);
        Assert.Equal(8, borderlands.SiteTemplates.Count);
        var expectedSites = new[]
        {
            "frontier-outpost-camp",
            "crossroads-village",
            "walled-market-town",
            "ruined-border-site",
            "sunken-crypt-dungeon",
            "natural-cavern-den",
            "wilderness-shrine",
            "raider-redoubt",
        };
        foreach (var siteId in expectedSites)
        {
            Assert.Contains(borderlands.SiteTemplates, s => s.Id == siteId);
        }

        var frostbound = content.WorldgenThemes["frostbound-reaches"];
        Assert.Equal(3, frostbound.Biomes.Count);
        Assert.True(frostbound.SiteTemplates.Count >= 4);

        // 4 generic factions & 1 frontier jurisdiction
        var expectedFactions = new[] { "wilds-wardens", "free-merchants-league", "lantern-scholars", "iron-raiders" };
        foreach (var factionId in expectedFactions)
        {
            Assert.Contains(factionId, content.Factions.Keys);
            Assert.Contains(factionId, content.FactionArchetypes.Keys);
        }

        Assert.True(content.FactionArchetypes.Count >= 20);
        Assert.True(content.JurisdictionArchetypes.Count >= 10);
        Assert.True(content.EconomyArchetypes.Count >= 10);
        Assert.Contains(content.FactionArchetypes.Values, a => a.IsFallback);
        Assert.Contains(content.JurisdictionArchetypes.Values, a => a.IsFallback);
        Assert.Contains(content.EconomyArchetypes.Values, a => a.IsFallback);

        Assert.Contains("frontier-common-law", content.Jurisdictions.Keys);
        Assert.True(content.Jurisdictions["frontier-common-law"].LegalCode.Count >= 6);

        // 13 NPC templates spanning core roles and all 9 SRD species
        var expectedNpcs = new[]
        {
            "wilds-warden",
            "frontier-wandering-scout",
            "settlement-merchant",
            "tavern-innkeeper",
            "village-blacksmith",
            "temple-healer",
            "ruin-scholar",
            "frontier-commoner",
            "road-bandit",
            "wandering-adventurer",
            "frontier-magistrate",
            "frontier-guild-agent",
            "frontier-fence",
        };
        foreach (var npcId in expectedNpcs)
        {
            Assert.Contains(npcId, content.NpcTemplates.Keys);
        }

        var coveredSpecies = content.NpcTemplates.Values.SelectMany(n => n.SpeciesIds).ToHashSet(StringComparer.Ordinal);
        foreach (var speciesId in content.Species.Keys)
        {
            Assert.Contains(speciesId, coveredSpecies);
        }

        // 4 merchant archetypes
        var expectedMerchants = new[]
        {
            "frontier-camp-quartermaster",
            "settlement-blacksmith",
            "settlement-apothecary",
            "settlement-tavern-keeper",
        };
        foreach (var merchantId in expectedMerchants)
        {
            Assert.Contains(merchantId, content.Merchants.Keys);
        }

        Assert.Equal(16, content.MerchantArchetypes.Count);
        Assert.Contains(content.MerchantArchetypes.Values, a => a.IsFallback);
        Assert.Equal(27, content.DialogueArchetypes.Count);
        Assert.Contains(content.DialogueArchetypes.Values, a => a.IsFallback);
        Assert.Contains(content.DialogueArchetypes.Values, a => a.RequiresQuestTemplate);
        foreach (var role in Enum.GetValues<NpcTemplateRole>())
        {
            if (role == NpcTemplateRole.Custom)
            {
                continue;
            }

            Assert.Contains(content.DialogueArchetypes.Values, a =>
                a.RequiresQuestTemplate && a.EligibleNpcRoles?.Contains(role) == true);
        }

        // 7 name cultures (6 thematic + 1 fallback) and 119 culture-scoped tables
        Assert.Equal(7, content.NameCultures.Count);
        Assert.Equal(6, content.NameCultures.Values.Count(c => !c.IsFallback));
        Assert.Equal(1, content.NameCultures.Values.Count(c => c.IsFallback));
        Assert.Equal(119, content.NameTables.Count);
        foreach (var category in Enum.GetValues<NameTableCategory>())
        {
            if (category == NameTableCategory.Custom)
            {
                continue;
            }

            Assert.Contains(content.NameTables.Values, t => t.Category == category);
        }

        var speciesIds = new[] { "dragonborn", "dwarf", "elf", "gnome", "goliath", "halfling", "human", "orc", "tiefling" };
        foreach (var culture in content.NameCultures.Values)
        {
            foreach (var speciesId in speciesIds)
            {
                Assert.Contains(content.NameTables.Values, t =>
                    t.Category == NameTableCategory.Person &&
                    t.CultureIds?.Contains(culture.Id) == true &&
                    t.SpeciesIds?.Contains(speciesId) == true);
            }

            foreach (var category in new[]
            {
                NameTableCategory.Place,
                NameTableCategory.Settlement,
                NameTableCategory.Region,
                NameTableCategory.Tavern,
                NameTableCategory.Dungeon,
                NameTableCategory.Faction,
                NameTableCategory.Quest,
                NameTableCategory.Item,
            })
            {
                Assert.Contains(content.NameTables.Values, t =>
                    t.Category == category && t.CultureIds?.Contains(culture.Id) == true);
            }
        }

        // 60 radiant quest templates covering all 11 categories across Levels 1-5
        Assert.Equal(60, content.QuestTemplates.Count);
        Assert.Equal(Enum.GetValues<QuestTemplateCategory>().Length, content.QuestTemplates.Values.Select(q => q.Category).Distinct().Count());
        var expectedQuests = new[]
        {
            "radiant-goblin-bounty",
            "radiant-beast-hunt",
            "radiant-clear-ruin",
            "radiant-clear-cavern",
            "radiant-recover-relic",
            "radiant-scout-region",
            "radiant-supply-delivery",
            "radiant-investigate-shrine",
            "frontier-bandit-bounty",
            "frontier-clear-crypt",
            "frontier-escort-pilgrims",
            "frontier-defend-outpost",
            "frontier-gather-medicinals",
            "frontier-warden-patrol",
            "frontier-relic-hunt",
        };
        foreach (var questId in expectedQuests)
        {
            Assert.Contains(questId, content.QuestTemplates.Keys);
        }

        Assert.All(content.QuestTemplates.Values, q =>
        {
            Assert.DoesNotContain(q.Objectives, o => o.ObjectiveType is QuestTemplateObjectiveType.Escort or QuestTemplateObjectiveType.Defend or QuestTemplateObjectiveType.Survive or QuestTemplateObjectiveType.Craft);
        });

        // 14 CR 0-5 encounter tables
        var expectedEncounters = new[]
        {
            "wilds-patrol",
            "wilds-skirmishers",
            "wilds-beasts-low",
            "wilds-beasts-high",
            "ruin-undead",
            "cavern-dwellers",
            "frost-wilds-encounters",
            "frontier-boss-threats",
            "frontier-road-brigands",
            "frost-beasts",
            "ruin-constructs",
            "wilds-fey-haunts",
            "cavern-deep-threats",
            "cult-and-raiders",
        };
        foreach (var encId in expectedEncounters)
        {
            Assert.Contains(encId, content.EncounterTables.Keys);
        }

        var referencedCrs = content.EncounterTables.Values
            .SelectMany(t => t.Entries)
            .Select(e => ParseCr(content.Monsters[e.MonsterId].ChallengeRating))
            .ToList();
        Assert.Contains(referencedCrs, cr => cr <= 0.5);
        Assert.Contains(referencedCrs, cr => cr >= 4.0 && cr <= 5.0);

        // 10 CR 0-5 loot tables across Individual, Container, Hoard, Boss, and QuestReward scopes
        var expectedLoot = new[]
        {
            "wilds-individual-loot",
            "wilds-individual-tier2",
            "wilds-container-loot",
            "wilds-ruin-hoard",
            "wilds-deep-hoard",
            "wilds-boss-treasure",
            "frontier-quest-cache",
            "frostbound-hoard",
            "frontier-merchant-cache",
            "boss-stronghold-treasure",
        };
        foreach (var lootId in expectedLoot)
        {
            Assert.Contains(lootId, content.LootTables.Keys);
        }

        Assert.Empty(ProceduralContentValidator.Validate(content));
    }

    private static double ParseCr(string cr)
    {
        if (cr.Contains('/', StringComparison.Ordinal))
        {
            var parts = cr.Split('/');
            return double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture)
                / double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
        }

        return double.Parse(cr, System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Verifies that endless-frontier shares zero content IDs or lore references with watchtower-frontier.
    /// </summary>
    [Fact]
    public void EndlessFrontier_HasZeroContentOverlapOrReferencesToWatchtowerFrontier()
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralDir = Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId);
        var authoredDir = Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultStarterCampaignId);

        var proceduralPack = ContentPackLoader.ReadDescriptor(proceduralDir, isBuiltIn: true);
        var authoredPack = ContentPackLoader.ReadDescriptor(authoredDir, isBuiltIn: true);

        var composedProc = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
        Assert.True(composedProc.Success, string.Join("; ", composedProc.Errors.Select(e => e.Message)));

        var composedAuthored = ContentPackLoader.Compose(new[] { basePack, authoredPack }, validateDomainRules: true);
        Assert.True(composedAuthored.Success, string.Join("; ", composedAuthored.Errors.Select(e => e.Message)));

        // Zero shared file/record IDs across all 31 content types between endless-frontier and watchtower-frontier
        foreach (var contentType in ContentPackLoader.AllContentTypes)
        {
            var procTypeDir = Path.Combine(proceduralDir, contentType);
            var authoredTypeDir = Path.Combine(authoredDir, contentType);
            if (!Directory.Exists(procTypeDir) || !Directory.Exists(authoredTypeDir))
            {
                continue;
            }

            var procIds = Directory.GetFiles(procTypeDir, "*.json").Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var authoredIds = Directory.GetFiles(authoredTypeDir, "*.json").Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.OrdinalIgnoreCase);
            procIds.IntersectWith(authoredIds);
            Assert.True(procIds.Count == 0, $"Shared {contentType} IDs between endless-frontier and watchtower-frontier: {string.Join(", ", procIds)}");
        }

        // Zero Watchtower lore or identifier references in any endless-frontier file
        var forbiddenTokens = new[] { "watchtower", "captain-bren", "captain bren", "watch-guard", "cragmaw", "scout elara" };
        foreach (var file in Directory.GetFiles(proceduralDir, "*.json", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (var token in forbiddenTokens)
            {
                Assert.False(
                    text.Contains(token, StringComparison.OrdinalIgnoreCase),
                    $"File '{Path.GetRelativePath(proceduralDir, file)}' contains forbidden Watchtower reference '{token}'.");
            }
        }
    }

    /// <summary>
    /// Verifies that chained migration remaps resolve deterministically across all five procedural content types.
    /// </summary>
    [Fact]
    public void MigrationRemaps_ResolveChainedIds()
    {
        var themes = new[]
        {
            new WorldgenThemeDefinition(
                Id: "theme-v3",
                Name: "Theme V3",
                Description: "Migrated",
                SchemaVersion: 3,
                TerrainPalette: new[] { new TerrainPaletteEntry(".", "Floor", true) },
                Biomes: new[] { new BiomeDefinition("b1", "B1", 1.0, new[] { new WeightedTerrainSymbol(".", 1) }) },
                SiteTemplates: new[] { new SiteTemplate("s1", "S1", ProceduralSiteKind.Ruin, 1, 2, 3, 4) },
                Budget: new GenerationBudget(1, 5, 10, 2, 2, 1, 3),
                Migrations: new[]
                {
                    new WorldgenThemeMigration(1, 2, ThemeIdRemaps: new Dictionary<string, string> { ["theme-v1"] = "theme-v2" }),
                    new WorldgenThemeMigration(2, 3, ThemeIdRemaps: new Dictionary<string, string> { ["theme-v2"] = "theme-v3" }),
                }),
        };
        Assert.Equal("theme-v3", ProceduralContentValidator.ResolveMigratedWorldgenThemeId("theme-v1", themes));

        var quests = new[]
        {
            new QuestTemplateDefinition(
                Id: "qt-v3",
                Name: "QT V3",
                Description: "Migrated",
                SchemaVersion: 3,
                Category: QuestTemplateCategory.Bounty,
                MinLevel: 1,
                MaxLevel: 3,
                Weight: 10,
                TargetSelectors: new[] { new QuestTargetSelector("s", QuestTargetKind.Monster) },
                Objectives: new[] { new QuestTemplateObjective("o", QuestTemplateObjectiveType.Kill, "s", 1, 1, "Kill") },
                Rewards: new QuestTemplateReward(),
                TitleTemplate: "Title",
                Migrations: new[]
                {
                    new QuestTemplateMigration(1, 2, TemplateIdRemaps: new Dictionary<string, string> { ["qt-v1"] = "qt-v2" }),
                    new QuestTemplateMigration(2, 3, TemplateIdRemaps: new Dictionary<string, string> { ["qt-v2"] = "qt-v3" }),
                }),
        };
        Assert.Equal("qt-v3", ProceduralContentValidator.ResolveMigratedQuestTemplateId("qt-v1", quests));

        var loot = new[]
        {
            new LootTableDefinition(
                Id: "lt-v3",
                Name: "LT V3",
                Description: "Migrated",
                SchemaVersion: 3,
                Scope: LootTableScope.Individual,
                RollsMin: 1,
                RollsMax: 1,
                Entries: new[] { new LootTableEntry(LootEntryKind.Nothing, 1, 0, 0) },
                Migrations: new[]
                {
                    new LootTableMigration(1, 2, TableIdRemaps: new Dictionary<string, string> { ["lt-v1"] = "lt-v2" }),
                    new LootTableMigration(2, 3, TableIdRemaps: new Dictionary<string, string> { ["lt-v2"] = "lt-v3" }),
                }),
        };
        Assert.Equal("lt-v3", ProceduralContentValidator.ResolveMigratedLootTableId("lt-v1", loot));

        var npcs = new[]
        {
            new NpcTemplateDefinition(
                Id: "npc-v3",
                Name: "NPC V3",
                Description: "Migrated",
                SchemaVersion: 3,
                Role: NpcTemplateRole.Guard,
                SpeciesIds: new[] { "human" },
                MinLevel: 1,
                MaxLevel: 2,
                DefaultAttitude: NpcAttitude.Friendly,
                Migrations: new[]
                {
                    new NpcTemplateMigration(1, 2, TemplateIdRemaps: new Dictionary<string, string> { ["npc-v1"] = "npc-v2" }),
                    new NpcTemplateMigration(2, 3, TemplateIdRemaps: new Dictionary<string, string> { ["npc-v2"] = "npc-v3" }),
                }),
        };
        Assert.Equal("npc-v3", ProceduralContentValidator.ResolveMigratedNpcTemplateId("npc-v1", npcs));

        var names = new[]
        {
            new NameTableDefinition(
                Id: "nt-v3",
                Name: "NT V3",
                Description: "Migrated",
                SchemaVersion: 3,
                Category: NameTableCategory.Person,
                Pools: new[] { new NamePool("p", new[] { new WeightedNameEntry("A", 1) }) },
                Patterns: new[] { new NamePattern("{p}", 1) },
                Migrations: new[]
                {
                    new NameTableMigration(1, 2, TableIdRemaps: new Dictionary<string, string> { ["nt-v1"] = "nt-v2" }),
                    new NameTableMigration(2, 3, TableIdRemaps: new Dictionary<string, string> { ["nt-v2"] = "nt-v3" }),
                }),
        };
        Assert.Equal("nt-v3", ProceduralContentValidator.ResolveMigratedNameTableId("nt-v1", names));
    }

    /// <summary>
    /// Verifies that invalid name table references and missing pool tokens are caught.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task NameTableValidator_RejectsUnknownPoolTokenAndCollisionSuffix()
    {
        var content = await new JsonContentLoader(ResolveContentRoot()).LoadAsync();
        var broken = new NameTableDefinition(
            Id: "broken-names",
            Name: "Broken Names",
            Description: "Invalid",
            SchemaVersion: 1,
            Category: NameTableCategory.Person,
            Pools: new[] { new NamePool("first", new[] { new WeightedNameEntry("Alden", 1) }) },
            Patterns: new[] { new NamePattern("{first} {missing-pool}", 1) },
            SpeciesIds: new[] { "nonexistent-species" },
            UniquenessPolicy: new NameUniquenessPolicy(CollisionSuffixPoolId: "missing-suffix"));

        var mutated = content with
        {
            NameTables = new Dictionary<string, NameTableDefinition>(content.NameTables)
            {
                [broken.Id] = broken,
            },
        };

        var errors = ProceduralContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("unknown pool 'missing-pool'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("collisionSuffixPoolId 'missing-suffix'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown species 'nonexistent-species'", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that cyclic nested loot tables and invalid currency dice notation are caught.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task LootTableValidator_RejectsNestedCycleAndBadDice()
    {
        var content = await new JsonContentLoader(ResolveContentRoot()).LoadAsync();
        var cycleA = new LootTableDefinition(
            Id: "cycle-a",
            Name: "Cycle A",
            Description: "Invalid",
            SchemaVersion: 1,
            Scope: LootTableScope.Container,
            RollsMin: 1,
            RollsMax: 1,
            Entries: new[] { new LootTableEntry(LootEntryKind.NestedTable, 1, 1, 1, NestedLootTableId: "cycle-b") },
            CurrencyRolls: new[] { new LootCurrencyRoll(CoinDenomination.Gp, "not-dice", 0.5) });

        var cycleB = new LootTableDefinition(
            Id: "cycle-b",
            Name: "Cycle B",
            Description: "Invalid",
            SchemaVersion: 1,
            Scope: LootTableScope.Container,
            RollsMin: 1,
            RollsMax: 1,
            Entries: new[] { new LootTableEntry(LootEntryKind.NestedTable, 1, 1, 1, NestedLootTableId: "cycle-a") });

        var mutated = content with
        {
            LootTables = new Dictionary<string, LootTableDefinition>(content.LootTables)
            {
                [cycleA.Id] = cycleA,
                [cycleB.Id] = cycleB,
            },
        };

        var errors = ProceduralContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("nested loot table cycle", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("diceNotation 'not-dice'", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that invalid NPC template fixed abilities, schedule hours, and cross-references are caught.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task NpcTemplateValidator_RejectsInvalidFixedAbilitiesAndSchedule()
    {
        var content = await new JsonContentLoader(ResolveContentRoot()).LoadAsync();
        var brokenNpc = new NpcTemplateDefinition(
            Id: "broken-npc",
            Name: "Broken NPC",
            Description: "Invalid",
            SchemaVersion: 1,
            Role: NpcTemplateRole.Guard,
            SpeciesIds: new[] { "human" },
            MinLevel: 1,
            MaxLevel: 2,
            DefaultAttitude: NpcAttitude.Indifferent,
            AbilityMethod: NpcAbilityGenerationMethod.Fixed,
            FixedAbilities: null,
            MerchantId: "missing-merchant",
            Schedule: new[] { new NpcScheduleSlot(25, 6, "Patrol", "gate") });

        var mutated = content with
        {
            NpcTemplates = new Dictionary<string, NpcTemplateDefinition>(content.NpcTemplates)
            {
                [brokenNpc.Id] = brokenNpc,
            },
        };

        var errors = ProceduralContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("abilityMethod Fixed requires fixedAbilities", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown merchant 'missing-merchant'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("must be within [0, 23]", StringComparison.Ordinal));
    }

    /// <summary>
    /// Verifies that worldgen theme palette mismatches and quest template prerequisite cycles are caught.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task WorldgenAndQuestTemplateValidators_RejectBrokenRefsAndCycles()
    {
        var content = await new JsonContentLoader(ResolveContentRoot()).LoadAsync();

        var brokenTheme = new WorldgenThemeDefinition(
            Id: "broken-theme",
            Name: "Broken Theme",
            Description: "Invalid",
            SchemaVersion: 1,
            TerrainPalette: new[] { new TerrainPaletteEntry(".", "Floor", true) },
            Biomes: new[] { new BiomeDefinition("b1", "B1", 1.0, new[] { new WeightedTerrainSymbol("X", 10) }) },
            SiteTemplates: new[] { new SiteTemplate("s1", "S1", ProceduralSiteKind.Dungeon, 2, 4, 3, 5, FallbackSceneId: "missing-scene") },
            Budget: new GenerationBudget(1, 3, 10, 2, 2, 2, 3),
            Triggers: new[] { new GenerationTriggerRule("t1", GenerationTriggerKind.QuestDemand, "q", TargetSiteTemplateId: "missing-site") });

        var q1 = new QuestTemplateDefinition(
            Id: "cycle-q1",
            Name: "Cycle Q1",
            Description: "Invalid",
            SchemaVersion: 1,
            Category: QuestTemplateCategory.Bounty,
            MinLevel: 1,
            MaxLevel: 3,
            Weight: 10,
            TargetSelectors: new[] { new QuestTargetSelector("s1", QuestTargetKind.Monster, MonsterIds: new[] { "missing-monster" }) },
            Objectives: new[] { new QuestTemplateObjective("o1", QuestTemplateObjectiveType.Kill, "undefined-slot", 1, 1, "Kill") },
            Rewards: new QuestTemplateReward(),
            TitleTemplate: "Cycle",
            PrerequisiteTemplateIds: new[] { "cycle-q2" });

        var q2 = new QuestTemplateDefinition(
            Id: "cycle-q2",
            Name: "Cycle Q2",
            Description: "Invalid",
            SchemaVersion: 1,
            Category: QuestTemplateCategory.Bounty,
            MinLevel: 1,
            MaxLevel: 3,
            Weight: 10,
            TargetSelectors: new[] { new QuestTargetSelector("s1", QuestTargetKind.Region, RegionIds: new[] { "watchtower-outskirts" }) },
            Objectives: new[] { new QuestTemplateObjective("o1", QuestTemplateObjectiveType.Visit, "s1", 1, 1, "Visit") },
            Rewards: new QuestTemplateReward(),
            TitleTemplate: "Cycle 2",
            PrerequisiteTemplateIds: new[] { "cycle-q1" });

        var mutated = content with
        {
            WorldgenThemes = new Dictionary<string, WorldgenThemeDefinition>(content.WorldgenThemes)
            {
                [brokenTheme.Id] = brokenTheme,
            },
            QuestTemplates = new Dictionary<string, QuestTemplateDefinition>(content.QuestTemplates)
            {
                [q1.Id] = q1,
                [q2.Id] = q2,
            },
        };

        var errors = ProceduralContentValidator.Validate(mutated);
        Assert.Contains(errors, e => e.Contains("undefined palette symbol 'X'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown fallback scene 'missing-scene'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("undefined site template 'missing-site'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("unknown monster 'missing-monster'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("undefined targetSlotId 'undefined-slot'", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("quest template prerequisite cycle", StringComparison.Ordinal));
    }
}
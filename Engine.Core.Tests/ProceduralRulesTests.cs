// <copyright file="ProceduralRulesTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

public sealed class ProceduralRulesTests
{
    private static GameContent CreateMinimalContent()
    {
        return new GameContent
        {
            Classes = new Dictionary<string, ClassDefinition>(),
            Species = new Dictionary<string, SpeciesDefinition>(),
            Spells = new Dictionary<string, SpellDefinition>(),
            Items = new Dictionary<string, ItemDefinition>(),
            Monsters = new Dictionary<string, MonsterDefinition>(),
            Backgrounds = new Dictionary<string, BackgroundDefinition>(),
            Feats = new Dictionary<string, FeatDefinition>(),
            Skills = new Dictionary<string, SkillDefinition>(),
            Languages = new Dictionary<string, LanguageDefinition>(),
            Conditions = new Dictionary<string, ConditionDefinition>(),
            Scenes = new Dictionary<string, SceneDefinition>(),
            Hazards = new Dictionary<string, HazardDefinition>(),
            Version = new ContentVersion(1, 0, 0, "test"),
            LoadedAt = DateTime.UtcNow,
            LightSources = new Dictionary<string, LightSourceDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["torch"] = new("torch", "Torch", "A burning torch.", 20, 20),
            },
            Traps = new Dictionary<string, TrapDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["spike-trap"] = new("spike-trap", "Spike Trap", "Sharp spikes.", "step", 12, 12, 12, "Dexterity (Sleight of Hand)", new[] { "1d6 piercing" }),
            },
            EncounterTables = new Dictionary<string, EncounterTableDefinition>(StringComparer.OrdinalIgnoreCase)
            {
                ["wilds-patrol"] = new("wilds-patrol", "Wilds Patrol", "Patrol", new[] { new EncounterTableEntry("goblin", 1) }),
            },
        };
    }

    private static SceneDefinition CreateConnectedTwoLayerScene(bool includeStairs = true)
    {
        var ground = new SceneElevationLayer(0, 0, 10, new[]
        {
            "#####",
            "#...#",
            "#...#",
            "#####",
        });

        var upper = new SceneElevationLayer(1, 10, 10, new[]
        {
            "#####",
            "#...#",
            "#...#",
            "#####",
        });

        var connectors = includeStairs
            ? new[]
            {
                new VerticalConnector("stairs-up", VerticalConnectorKind.Stairs, new GridPosition(1, 1, 0), new GridPosition(1, 1, 1), Bidirectional: true),
            }
            : Array.Empty<VerticalConnector>();

        return new SceneDefinition(
            "proc-tower",
            "Procedural Tower",
            "Generated 2-layer tower.",
            5,
            4,
            new[] { ground, upper },
            new Dictionary<string, string> { ["#"] = "wall", ["."] = "floor" },
            new[] { new SceneLight("torch", 2, 1, Z: 0, IsLit: true) },
            Array.Empty<SceneDoor>(),
            new[] { "spike-trap" },
            "wilds-patrol",
            Array.Empty<SceneTrigger>(),
            new[] { new SceneTrapPlacement("spike-trap", 3, 2, Z: 0) },
            connectors,
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["#"] = new(true, true, false),
                ["."] = new(false, false, false),
            });
    }

    [Fact]
    public void GenerateWithValidation_RetriesDeterministicallyAndSucceedsOnValidAttempt()
    {
        var seenSeeds = new List<ulong>();

        var result = ProceduralRules.GenerateWithValidation(
            worldSeed: 777UL,
            scopeKey: SeedDerivation.SiteScope("crypt-01", "layout"),
            maxRetries: 4,
            generate: (rng, attempt) =>
            {
                seenSeeds.Add(rng.Seed);
                return attempt == 2 ? "valid-layout" : "broken-layout";
            },
            validate: value => value == "valid-layout"
                ? Array.Empty<ProceduralValidationIssue>()
                : new[] { new ProceduralValidationIssue("layout", "Not connected.") },
            createFallback: () => "fallback-layout");

        Assert.Equal("valid-layout", result.Value);
        Assert.False(result.UsedFallback);
        Assert.Equal(2, result.AttemptUsed);
        Assert.Empty(result.Issues);
        Assert.Equal(3, seenSeeds.Count);
        Assert.Equal(3, seenSeeds.Distinct().Count());
        Assert.Equal(SeedDerivation.DeriveSeed(777UL, "site/crypt-01/layout", 2), result.SeedUsed);
    }

    [Fact]
    public void GenerateWithValidation_UsesFallbackDeterministicallyWhenAllAttemptsFail()
    {
        var result = ProceduralRules.GenerateWithValidation(
            worldSeed: 999UL,
            scopeKey: SeedDerivation.SiteScope("crypt-02", "layout"),
            maxRetries: 2,
            generate: (_, _) => "always-broken",
            validate: _ => new[] { new ProceduralValidationIssue("connectivity", "Unreachable exit.") },
            createFallback: () => "safe-fallback");

        Assert.Equal("safe-fallback", result.Value);
        Assert.True(result.UsedFallback);
        Assert.Equal(2, result.AttemptUsed);
        Assert.Contains(result.Issues, i => i.Code == "connectivity");
    }

    [Fact]
    public void ValidateScene_Connected3DScene_PassesWithZeroIssues()
    {
        var content = CreateMinimalContent();
        var scene = CreateConnectedTwoLayerScene(includeStairs: true);
        var required = new[] { new GridPosition(1, 2, 0), new GridPosition(3, 1, 1) };

        var issues = ProceduralRules.ValidateScene(scene, content, required);

        Assert.Empty(issues);
    }

    [Fact]
    public void ValidateScene_DisconnectedFloorUnsafeSpawnAndMissingContentRefs_ReportsIssues()
    {
        var content = CreateMinimalContent();
        var disconnected = CreateConnectedTwoLayerScene(includeStairs: false) with
        {
            Lights = new[] { new SceneLight("missing-light", 2, 1, Z: 0, IsLit: true) },
            EncounterTableId = "missing-table",
        };
        var required = new[]
        {
            new GridPosition(3, 2, 0), // sits directly on spike-trap -> unsafe spawn
            new GridPosition(3, 1, 1), // unreachable upper floor -> connectivity failure
        };

        var issues = ProceduralRules.ValidateScene(disconnected, content, required);

        Assert.Contains(issues, i => i.Code == "connectivity");
        Assert.Contains(issues, i => i.Code == "spawn");
        Assert.Contains(issues, i => i.Code == "content_ref" && i.Message.Contains("missing-light", StringComparison.Ordinal));
        Assert.Contains(issues, i => i.Code == "content_ref" && i.Message.Contains("missing-table", StringComparison.Ordinal));
    }

    [Fact]
    public void ProceduralWorldState_RoundTripsThroughSaveCodec()
    {
        var procedural = new ProceduralWorldState(
            WorldSeed: 123456789UL,
            ThemeId: "wilds-borderlands",
            PresetId: "standard",
            GeneratorVersion: "1.0.0",
            RealizedChunkIds: new[] { "0,0", "1,0", "0,-1" },
            RealizedSites: new Dictionary<string, RealizedSiteRecord>(StringComparer.OrdinalIgnoreCase)
            {
                ["site-ruins-01"] = new("site-ruins-01", "ruined-border-site", Discovered: true, Mutated: true, RealizedAtSeconds: 3600),
            });

        var state = new GameState(
            GameId: Guid.NewGuid(),
            Party: new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()),
            Characters: new Dictionary<Guid, Character>(),
            Clock: new GameClock(3600),
            Rng: RngState.Create(42),
            CurrentSceneId: "frontier-camp",
            ProceduralWorld: procedural);

        var bytes = SaveCodec.Serialize(state, "fp-1");
        var restored = SaveCodec.Decode(bytes).State;

        Assert.NotNull(restored.ProceduralWorld);
        Assert.Equal(123456789UL, restored.ProceduralWorld!.WorldSeed);
        Assert.Equal("wilds-borderlands", restored.ProceduralWorld.ThemeId);
        Assert.Equal("standard", restored.ProceduralWorld.PresetId);
        Assert.Equal("1.0.0", restored.ProceduralWorld.GeneratorVersion);
        Assert.Equal(3, restored.ProceduralWorld.RealizedChunkIds.Count);
        Assert.Contains("1,0", restored.ProceduralWorld.RealizedChunkIds);
        Assert.True(restored.ProceduralWorld.RealizedSites.TryGetValue("site-ruins-01", out var site));
        Assert.True(site!.Discovered);
        Assert.True(site.Mutated);
        Assert.Equal(3600L, site.RealizedAtSeconds);
    }
}

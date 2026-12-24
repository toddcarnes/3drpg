// <copyright file="ProceduralWorldFuzzTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

/// <summary>
/// 100-seed property/fuzz verification suite for procedural worlds: determinism, distinctness,
/// reachability/solvability, non-empty quests/exits, save-codec round-trip determinism, and zero
/// cross-campaign (Watchtower) leakage.
/// </summary>
public sealed class ProceduralWorldFuzzTests
{
    private static readonly Lazy<GameContent> Content = new(() =>
    {
        var contentRoot = ResolveContentRoot();
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(
            Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
            isBuiltIn: true);
        var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        return composed.Content!;
    });

    private static readonly string[] ForbiddenTokens =
    {
        "watchtower",
        "captain-bren",
        "captain bren",
        "watch-guard",
        "cragmaw",
        "scout elara",
    };

    [Fact]
    public void HundredSeeds_AreDeterministicDistinctSolvableAndIsolated()
    {
        var content = Content.Value;
        var options = new WorldGenerationOptions(
            Size: WorldSize.Small,
            SettlementDensity: 0.85,
            SiteDensity: 0.85,
            RoadDensity: 0.70);
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        var settlementSignatures = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 100; seed++)
        {
            try
            {
                var worldName = $"Fuzz World {seed.ToString(CultureInfo.InvariantCulture)}";
                var map = OverlandGenerator.Generate(seed, content, "wilds-borderlands", options, worldName: worldName);
                var mapRepeat = OverlandGenerator.Generate(seed, content, "wilds-borderlands", options, worldName: worldName);
                var mapSignature = ComputeMapSignature(map);
                Assert.Equal(mapSignature, ComputeMapSignature(mapRepeat));
                Assert.True(signatures.Add(mapSignature), $"Seed {seed} produced a duplicate overland map.");

                var startingSite = map.GetStartingSite();
                Assert.NotNull(startingSite);
                Assert.True(startingSite.IsStartingSite);
                Assert.True(startingSite.IsSettlement);
                Assert.True(map.Tiles.Any(t => !t.IsWater), $"Seed {seed} generated no passable land.");

                var civics = CivicsGenerator.GenerateWorldCivics(seed, map, content);
                var civicsRepeat = CivicsGenerator.GenerateWorldCivics(seed, map, content);
                Assert.NotEmpty(civics.Factions);
                Assert.Equal(
                    civics.Factions.Select(f => $"{f.Id}:{f.Name}:{f.Alignment}"),
                    civicsRepeat.Factions.Select(f => $"{f.Id}:{f.Name}:{f.Alignment}"));

                // Starting settlement: 3D solvability, exits, and deterministic artifact.
                var settlementResult = SettlementGenerator.GenerateForSite(map, startingSite, content);
                var settlementRepeat = SettlementGenerator.GenerateForSite(map, startingSite, content);
                var settlement = settlementResult.Value;
                Assert.Empty(SettlementGenerator.ValidateSettlement(settlement, content));
                Assert.NotEmpty(settlement.OverlandExits);
                Assert.Contains(
                    settlement.Scene.Triggers,
                    trigger => string.Equals(trigger.Effect, SettlementGenerator.OverlandExitEffect, StringComparison.OrdinalIgnoreCase));
                Assert.Equal(ComputeSceneSignature(settlement.Scene), ComputeSceneSignature(settlementRepeat.Value.Scene));
                Assert.True(settlementSignatures.Add(ComputeSceneSignature(settlement.Scene)));

                // Every adventure site generates a valid, solvable 3D scene with at least one overland exit.
                foreach (var adventureSite in map.Sites.Values.Where(s => !s.IsSettlement).OrderBy(s => s.SiteId, StringComparer.Ordinal))
                {
                    var generated = DungeonGenerator.GenerateForSite(map, adventureSite, content);
                    Assert.Empty(DungeonGenerator.ValidateSite(generated.Value, content));
                    Assert.NotEmpty(generated.Value.OverlandExits);
                    Assert.NotEmpty(generated.Value.Scene.Layers);
                    Assert.NotEmpty(generated.Value.Rooms);
                }

                // Generated populace is non-empty and deterministic for the starting settlement.
                var settlementCivics = CivicsGenerator.GenerateSettlementCivics(civics, startingSite, content, isStartingSite: true);
                var populace = PopulaceGenerator.GenerateSettlementPopulace(
                    seed,
                    map,
                    startingSite,
                    settlement,
                    content,
                    civics,
                    settlementCivics);
                var populaceRepeat = PopulaceGenerator.GenerateSettlementPopulace(
                    seed,
                    map,
                    startingSite,
                    settlement,
                    content,
                    civics,
                    settlementCivics);
                Assert.NotEmpty(populace.Npcs);
                Assert.NotEmpty(populace.Dialogues);
                Assert.Equal(populace.Npcs.Select(n => n.NpcId), populaceRepeat.Npcs.Select(n => n.NpcId));
                Assert.Equal(populace.Dialogues.Select(d => d.DialogueId), populaceRepeat.Dialogues.Select(d => d.DialogueId));

                // Non-empty radiant quest offer for every seed, deterministic and fully resolved.
                var giver = populace.Npcs.FirstOrDefault(n =>
                    content.NpcTemplates.TryGetValue(n.TemplateId, out var template) &&
                    template.QuestTemplateIds is { Count: > 0 }) ?? populace.Npcs[0];
                var worldView = new RadiantQuestWorldView(
                    Map: map,
                    Civics: civics,
                    ThemeId: startingSite.ThemeId,
                    GiverNpcId: giver.NpcId,
                    GiverTemplateId: giver.TemplateId,
                    GiverSiteId: startingSite.SiteId,
                    GiverSceneId: giver.SceneId,
                    GiverFactionId: giver.FactionId,
                    PartyLevel: 3,
                    PartySize: 4,
                    GiverName: giver.Name,
                    GiverSettlementName: startingSite.Name,
                    Populaces: new[] { populace });
                var history = new RadiantQuestHistory(
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase),
                    Array.Empty<string>());
                var templateSelected = QuestRules.SelectOfferTemplate(content, worldView, history, 0, seed, 1);
                Assert.NotNull(templateSelected);
                var questId = QuestRules.BuildQuestId(templateSelected!.Id, giver.NpcId, 1);
                var built = QuestRules.BuildQuestInstance(templateSelected, content, worldView, questId, 1, 0, seed);
                Assert.True(built.Success, $"Seed {seed}: {string.Join("; ", built.Issues)}");
                var builtRepeat = QuestRules.BuildQuestInstance(templateSelected, content, worldView, questId, 1, 0, seed);
                Assert.True(builtRepeat.Success);
                var quest = built.Instance!;
                Assert.NotEmpty(quest.Targets);
                Assert.NotEmpty(quest.Objectives);
                Assert.Equal(quest.Targets.Select(t => t.TargetId), builtRepeat.Instance!.Targets.Select(t => t.TargetId));
                Assert.Equal(quest.Title, builtRepeat.Instance.Title);
                Assert.DoesNotContain("{", quest.Title, StringComparison.Ordinal);
                Assert.All(quest.Objectives, objective => Assert.DoesNotContain("{", objective.Description, StringComparison.Ordinal));

                // Deterministic encounter/loot rolls for the first generated adventure site.
                var firstAdventureSite = map.Sites.Values
                    .Where(s => !s.IsSettlement)
                    .OrderBy(s => s.SiteId, StringComparer.Ordinal)
                    .Select(s => DungeonGenerator.GenerateForSite(map, s, content).Value)
                    .FirstOrDefault();
                if (firstAdventureSite is not null && firstAdventureSite.EncounterZones.Count > 0)
                {
                    var zone = firstAdventureSite.EncounterZones[0];
                    var firstEncounter = EncounterRules.RollDeterministic(
                        content,
                        zone.EncounterTableId,
                        1,
                        4,
                        zone.DangerTier,
                        seed,
                        $"fuzz/{seed}/{firstAdventureSite.SiteId}/{zone.ZoneId}");
                    var secondEncounter = EncounterRules.RollDeterministic(
                        content,
                        zone.EncounterTableId,
                        1,
                        4,
                        zone.DangerTier,
                        seed,
                        $"fuzz/{seed}/{firstAdventureSite.SiteId}/{zone.ZoneId}");
                    Assert.Equal(
                        firstEncounter.Groups.Select(g => $"{g.MonsterId}:{g.Count}"),
                        secondEncounter.Groups.Select(g => $"{g.MonsterId}:{g.Count}"));
                }

                if (firstAdventureSite is not null && firstAdventureSite.LootPlacements.Count > 0)
                {
                    var placement = firstAdventureSite.LootPlacements[0];
                    var firstLoot = LootRules.RollSitePlacement(content, firstAdventureSite, placement, 1, seed);
                    var secondLoot = LootRules.RollSitePlacement(content, firstAdventureSite, placement, 1, seed);
                    Assert.Equal(firstLoot.Items.Select(i => i.ItemId), secondLoot.Items.Select(i => i.ItemId));
                    Assert.Equal(firstLoot.Currency.Select(c => c.Amount), secondLoot.Currency.Select(c => c.Amount));
                }

                // Save codec round-trip determinism: persisted seed/options/fog regenerate the identical world.
                var initialWorld = OverlandTravelRules.InitializeOverlandState(
                    map,
                    new ProceduralWorldState(
                        WorldSeed: seed,
                        ThemeId: "wilds-borderlands",
                        GeneratorVersion: "1.0.0",
                        GenerationOptions: options));
                var state = new GameState(
                    Guid.NewGuid(),
                    new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()),
                    new Dictionary<Guid, Character>(),
                    new GameClock(0),
                    new RngState(seed, 0),
                    ProceduralWorld: initialWorld);
                var bytes = SaveCodec.Serialize(state);
                var decoded = SaveCodec.Decode(bytes);
                Assert.NotNull(decoded.State.ProceduralWorld);
                Assert.Equal(initialWorld.WorldSeed, decoded.State.ProceduralWorld!.WorldSeed);
                Assert.Equal(initialWorld.ThemeId, decoded.State.ProceduralWorld.ThemeId);
                Assert.Equal(initialWorld.GenerationOptions, decoded.State.ProceduralWorld.GenerationOptions);
                Assert.Equal(initialWorld.PartyOverlandPosition, decoded.State.ProceduralWorld.PartyOverlandPosition);
                Assert.Equal(initialWorld.RevealedTiles.Count, decoded.State.ProceduralWorld.RevealedTiles.Count);
                Assert.Equal(initialWorld.VisitedTiles.Count, decoded.State.ProceduralWorld.VisitedTiles.Count);
                Assert.Equal(bytes, SaveCodec.Serialize(decoded.State));
                var regenerated = OverlandGenerator.Generate(
                    decoded.State.ProceduralWorld.WorldSeed,
                    content,
                    decoded.State.ProceduralWorld.ThemeId,
                    decoded.State.ProceduralWorld.GenerationOptions,
                    decoded.State.ProceduralWorld.PresetId,
                    map.WorldName);
                Assert.Equal(mapSignature, ComputeMapSignature(regenerated));

                // Zero authored-campaign (Watchtower) leakage into generated artifacts.
                var artifactText = BuildLeakCheckText(map, civics, settlement, populace, quest);
                foreach (var forbidden in ForbiddenTokens)
                {
                    Assert.DoesNotContain(forbidden, artifactText, StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex) when (ex is not Xunit.Sdk.XunitException)
            {
                throw new Xunit.Sdk.XunitException($"100-seed fuzz failed for seed {seed}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        Assert.Equal(100, signatures.Count);
        Assert.Equal(100, settlementSignatures.Count);
    }

    private static string BuildLeakCheckText(
        OverlandMap map,
        WorldCivics civics,
        GeneratedSettlement settlement,
        SettlementPopulace populace,
        RadiantQuestInstance quest)
    {
        var builder = new StringBuilder();
        foreach (var site in map.Sites.Values)
        {
            builder.Append(site.SiteId).Append('|').Append(site.Name).Append('|').Append(site.TemplateId).Append('\n');
        }

        foreach (var faction in civics.Factions)
        {
            builder.Append(faction.Id).Append('|').Append(faction.Name).Append('\n');
        }

        builder.Append(settlement.Scene.Id).Append('|').Append(settlement.Scene.Name).Append('\n');
        foreach (var npc in populace.Npcs)
        {
            builder.Append(npc.NpcId).Append('|').Append(npc.Name).Append('|').Append(npc.TemplateId).Append('\n');
        }

        foreach (var dialogue in populace.Dialogues)
        {
            builder.Append(dialogue.DialogueId).Append('\n');
            foreach (var node in dialogue.Definition.Nodes)
            {
                builder.Append(node.Text).Append('\n');
            }
        }

        builder.Append(quest.Title).Append('|').Append(quest.Summary).Append('\n');
        return builder.ToString();
    }

    private static string ComputeMapSignature(OverlandMap map)
    {
        var builder = new StringBuilder();
        builder.Append(map.WorldName).Append('|').Append(map.WorldSeed).Append('|')
            .Append(map.Width).Append('x').Append(map.Height).Append('|').Append(map.PrimaryThemeId).Append('\n');
        foreach (var tile in map.Tiles)
        {
            builder.Append(tile.BiomeId).Append(':')
                .Append(tile.Elevation.ToString("F4", CultureInfo.InvariantCulture)).Append(':')
                .Append(tile.Temperature.ToString("F4", CultureInfo.InvariantCulture)).Append(':')
                .Append(tile.Moisture.ToString("F4", CultureInfo.InvariantCulture)).Append(':')
                .Append(tile.DangerTier).Append(':')
                .Append(tile.IsWater ? 'W' : 'L').Append(':')
                .Append(tile.Road).Append(':')
                .Append(tile.HasRiver ? 'R' : '-').Append(':')
                .Append(tile.HasBridge ? 'B' : '-').Append('\n');
        }

        foreach (var site in map.Sites.Values.OrderBy(s => s.SiteId, StringComparer.Ordinal))
        {
            builder.Append(site.SiteId).Append('@').Append(site.X).Append(',').Append(site.Y)
                .Append('|').Append(site.TemplateId).Append('|').Append(site.Name).Append('|')
                .Append(site.SiteKind).Append('|').Append(site.ThemeId).Append('|').Append(site.BiomeId).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static string ComputeSceneSignature(SceneDefinition scene)
    {
        var builder = new StringBuilder();
        builder.Append(scene.Id).Append('|').Append(scene.Width).Append('x').Append(scene.Height).Append('\n');
        foreach (var layer in scene.Layers.OrderBy(l => l.Z))
        {
            builder.Append(layer.Z).Append('|').Append(layer.ElevationFeet).Append('|')
                .Append(string.Join("/", layer.TerrainRows)).Append('\n');
        }

        foreach (var door in scene.Doors.OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            builder.Append("D:").Append(door.Id).Append(':').Append(door.X).Append(',').Append(door.Y).Append(',').Append(door.Z).Append('\n');
        }

        foreach (var trigger in scene.Triggers.OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            builder.Append("T:").Append(trigger.Id).Append(':').Append(trigger.Event).Append(':')
                .Append(trigger.Effect).Append(':').Append(trigger.X).Append(',').Append(trigger.Y).Append(',').Append(trigger.Z ?? 0).Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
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

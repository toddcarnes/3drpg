// <copyright file="ProceduralWorldPersistenceAndExportTests.cs" company="toddcarnes">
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

/// <summary>
/// Tests for deterministic procedural world persistence snapshots and headless .3drpgpack export.
/// </summary>
public sealed class ProceduralWorldPersistenceAndExportTests : IDisposable
{
    private readonly string tempDir = Path.Combine(
        Path.GetTempPath(),
        $"3drpg-proc-export-tests-{Guid.NewGuid():N}");

    public ProceduralWorldPersistenceAndExportTests()
    {
        Directory.CreateDirectory(this.tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(this.tempDir))
            {
                Directory.Delete(this.tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Export_MaterializesDeterministicValidAuthoredPack()
    {
        var contentRoot = ResolveContentRoot();
        var content = LoadProceduralContent(contentRoot);
        var state = new ProceduralWorldState(
            WorldSeed: 424242UL,
            ThemeId: "wilds-borderlands",
            PresetId: "borderlands-standard",
            GeneratorVersion: "1.0.0",
            GenerationOptions: new WorldGenerationOptions(
                Size: WorldSize.Small,
                SettlementDensity: 0.85,
                SiteDensity: 0.7));
        var request = new ProceduralWorldExportRequest(
            state,
            content,
            "Export Test World",
            SourceGeneratorPackId: CoreProtectedContent.DefaultProceduralCampaignId);

        var first = ProceduralWorldExporter.Export(request);
        Assert.True(first.Success, string.Join("; ", first.Errors.Select(e => e.Message)));
        var second = ProceduralWorldExporter.Export(request);
        Assert.True(second.Success);
        Assert.Equal(first.ArchiveBytes, second.ArchiveBytes);
        Assert.Equal(first.ArchiveHash, second.ArchiveHash);
        Assert.True(first.SceneCount > 0);
        Assert.True(first.FactionCount > 0);
        Assert.True(first.MerchantCount > 0);
        Assert.True(first.DialogueCount > 0);
        Assert.True(first.WorldNpcCount > 0);

        var manifest = first.Manifest!;
        Assert.Equal(first.PackId, manifest.Id);
        Assert.StartsWith("generated-export-test-world-424242", manifest.Id, StringComparison.Ordinal);
        Assert.Equal(PackKind.Campaign, manifest.Kind);
        Assert.Equal(WorldMode.Authored, manifest.Campaign!.WorldMode);
        Assert.NotNull(manifest.Campaign.StartingSceneId);
        Assert.NotNull(manifest.Campaign.InitialWorldStateId);
        Assert.NotNull(manifest.Campaign.GeneratedWorldOrigin);
        Assert.Equal("Export Test World", manifest.Campaign.GeneratedWorldOrigin!.WorldName);
        Assert.Equal(424242UL, manifest.Campaign.GeneratedWorldOrigin.WorldSeed);
        Assert.Equal("wilds-borderlands", manifest.Campaign.GeneratedWorldOrigin.ThemeId);
        Assert.Equal("endless-frontier", manifest.Campaign.GeneratedWorldOrigin.SourceGeneratorPackId);

        var archivePath = Path.Combine(this.tempDir, "exported-world.3drpgpack");
        var written = ProceduralWorldExporter.ExportToFile(request, archivePath);
        Assert.True(written.Success);
        Assert.True(File.Exists(archivePath));
        Assert.Equal(first.ArchiveHash, written.ArchiveHash);
        Assert.Empty(ContentPackLoader.ValidateArchiveSafety(archivePath));

        var exportedDescriptor = ContentPackLoader.ReadDescriptor(archivePath);
        Assert.Equal(PackKind.Campaign, exportedDescriptor.Kind);
        Assert.Equal(manifest.Id, exportedDescriptor.Id);
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var composed = ContentPackLoader.Compose(new[] { basePack, exportedDescriptor }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        Assert.NotNull(composed.Content);
        Assert.Contains(manifest.Campaign.StartingSceneId!, composed.Content!.Scenes.Keys);
        Assert.Contains(manifest.Campaign.InitialWorldStateId!, composed.Content.WorldStates.Keys);
        Assert.Equal(first.SceneCount, composed.Content.Scenes.Count - LoadBaseSceneCount(contentRoot));
    }

    [Fact]
    public void Export_IncludesExplicitPackIdAndVersionOverrides()
    {
        var contentRoot = ResolveContentRoot();
        var content = LoadProceduralContent(contentRoot);
        var state = new ProceduralWorldState(
            WorldSeed: 7UL,
            ThemeId: "wilds-borderlands",
            GenerationOptions: new WorldGenerationOptions(
                Size: WorldSize.Small,
                SettlementDensity: 0.8,
                SiteDensity: 0.5));
        var result = ProceduralWorldExporter.Export(new ProceduralWorldExportRequest(
            state,
            content,
            "Override World",
            PackId: "my-custom-export",
            PackVersion: "2.3.4"));
        Assert.True(result.Success, string.Join("; ", result.Errors.Select(e => e.Message)));
        Assert.Equal("my-custom-export", result.Manifest!.Id);
        Assert.Equal("2.3.4", result.Manifest.Version);
    }

    [Fact]
    public void Export_RejectsUnknownTheme()
    {
        var contentRoot = ResolveContentRoot();
        var content = LoadProceduralContent(contentRoot);
        var state = new ProceduralWorldState(1UL, "does-not-exist", GenerationOptions: new WorldGenerationOptions(Size: WorldSize.Small));
        var result = ProceduralWorldExporter.Export(new ProceduralWorldExportRequest(state, content, "Bad Theme"));
        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Code == "unknown_theme");
        Assert.Empty(result.ArchiveBytes);
    }

    [Fact]
    public void SaveCodec_RoundTripsWorldRuntimeSnapshotAndRejectsSchemaV1()
    {
        var fixture = new TestCharacterFixture();
        var fighter = fixture.CreateLevelOne("fighter");
        var member = new PartyMember(fighter.Id, fighter.OwnerId);
        var radiantQuest = new RadiantQuestInstance(
            QuestId: "radiant-test-1",
            TemplateId: "radiant-goblin-bounty",
            Title: "Test Quest",
            Summary: "Summary",
            OfferText: "Offer",
            CompletionText: "Complete",
            Category: QuestTemplateCategory.Bounty,
            Status: RadiantQuestStatus.Active,
            GiverNpcId: "civic-npc-test-0",
            GiverTemplateId: "wilds-warden",
            GiverSiteId: "site-test",
            GiverSceneId: "scene-site-test",
            GiverFactionId: "faction-test",
            GiverName: "Giver",
            GiverSettlementName: "Settlement",
            Targets: new[]
            {
                new BoundQuestTarget(
                    "target",
                    QuestTargetKind.Monster,
                    RadiantTargetResolution.Bound,
                    "goblin",
                    "Goblin",
                    new[] { "goblin" },
                    DangerTier: 2),
            },
            Objectives: new[]
            {
                new RadiantQuestObjectiveState("kill", QuestTemplateObjectiveType.Kill, "target", "Kill goblins", 2, 1, false),
            },
            Rewards: new RadiantQuestRewardBundle(
                50,
                100,
                new[] { new RadiantItemGrant("torch", 2) },
                new[] { new RadiantFactionReputationGrant("faction-test", "wilds-wardens", 3) },
                Array.Empty<RolledLoot>(),
                new[] { "unlock-template" },
                new[] { "follow-up-template" },
                new[] { new EffectAction(EffectKind.GrantXp, IntValue: 10) }),
            Repeatable: true,
            CooldownHours: 24,
            TimeLimitHours: 48,
            ExpiryBehavior: QuestExpiryBehavior.Reassign,
            OfferSequence: 2,
            CreatedAtSeconds: 100,
            StartedAtSeconds: 120,
            CompletedAtSeconds: null,
            ExpiresAtSeconds: 200,
            CooldownUntilSeconds: null,
            Seed: 999UL,
            Level: 3,
            DangerTier: 2);
        var runtime = new WorldRuntimeState
        {
            Variables = new Dictionary<string, string> { ["var"] = "value" },
            FactionReputations = new Dictionary<string, int> { ["faction-test"] = 5 },
            NpcAttitudes = new Dictionary<string, NpcAttitude> { ["npc-1"] = NpcAttitude.Friendly },
            RegionStates = new Dictionary<string, string> { ["region"] = "secured" },
            Discoveries = new[] { "discovery-1" },
            Quests = new Dictionary<string, QuestRuntimeSnapshot>
            {
                ["quest-1"] = new QuestRuntimeSnapshot("quest-1", "Active", "stage-1", new Dictionary<string, int> { ["obj"] = 2 }),
            },
            Merchants = new Dictionary<string, MerchantRuntimeSnapshot>
            {
                ["merchant-1"] = new MerchantRuntimeSnapshot("merchant-1", 1234, new Dictionary<string, int> { ["torch"] = 4 }),
            },
            Jurisdictions = new Dictionary<string, JurisdictionRuntimeSnapshot>
            {
                ["jurisdiction-1"] = new JurisdictionRuntimeSnapshot("jurisdiction-1", 2, 300),
            },
            ActiveDialogues = new[] { new ActiveDialogueSnapshot(Guid.Parse("11111111-1111-1111-1111-111111111111"), "dialogue-1", "node-2") },
            RadiantQuests = new Dictionary<string, RadiantQuestInstance> { [radiantQuest.QuestId] = radiantQuest },
            PendingRadiantOffers = new Dictionary<string, RadiantQuestInstance> { ["civic-npc-test-0"] = radiantQuest with { Status = RadiantQuestStatus.Available } },
            RadiantOfferSequences = new Dictionary<string, int> { ["npc-1"] = 2 },
            UnlockedRadiantTemplates = new[] { "unlock-template" },
            RolledContainerLoot = new Dictionary<string, RolledLoot>
            {
                ["site|loot"] = new RolledLoot(
                    "table",
                    new[] { new RolledLootCurrency(CoinDenomination.Gp, 2, 200, "table") },
                    new[] { new RolledLootItem("torch", "Torch", 1, "table", "Bright Torch") },
                    new[] { new RolledLootValuable("gem", "Gem", LootValuableCategory.Gem, 10, 1, "table") },
                    new[] { "table" },
                    new[] { "diag" }),
            },
            RolledSiteEncounters = new Dictionary<string, RolledEncounter>
            {
                ["site|zone"] = new RolledEncounter(
                    "table",
                    3,
                    4,
                    2,
                    new[] { new RolledEncounterGroup("goblin", "Goblin", 2, 0.25, 50, 10) },
                    100,
                    120,
                    "Moderate",
                    false,
                    new[] { "diag" }),
            },
            SceneMutations = new Dictionary<string, SceneMutationState>
            {
                ["scene-site"] = new SceneMutationState(
                    "scene-site",
                    new Dictionary<string, DoorRuntimeState> { ["door-1"] = new DoorRuntimeState("door-1", true, false, true) },
                    new Dictionary<string, TrapRuntimeState> { ["trap-1"] = new TrapRuntimeState("trap-1", true, true, false) },
                    new[] { "scene-site" }),
            },
            PendingTravel = new PendingTravelSnapshot("site-1", null, null, Engine.Core.Rules.TravelPace.Fast, "wilderness-2-3", "Site One"),
            NameUniqueness = new NameUniquenessSnapshot(
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["campaign:person"] = new[] { "Alden Ashford", "Cora Stonebridge" },
                    ["region:region-0-0:dungeon"] = new[] { "The Grey Barrow" },
                },
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["person|npc/1/name"] = "Alden Ashford",
                    ["dungeon|site/site-poi-1/name"] = "The Grey Barrow",
                }),
        };
        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [fighter.Id] = fighter },
            new GameClock(123),
            new RngState(42, 7),
            WorldRuntime: runtime);

        var bytes = SaveCodec.Serialize(state);
        var decoded = SaveCodec.Decode(bytes).State;
        Assert.NotNull(decoded.WorldRuntime);
        var roundTripped = decoded.WorldRuntime!;
        Assert.Equal("value", roundTripped.Variables["var"]);
        Assert.Equal(5, roundTripped.FactionReputations["faction-test"]);
        Assert.Equal(NpcAttitude.Friendly, roundTripped.NpcAttitudes["npc-1"]);
        Assert.Equal("secured", roundTripped.RegionStates["region"]);
        Assert.Contains("discovery-1", roundTripped.Discoveries);
        Assert.Equal(2, roundTripped.Quests["quest-1"].ObjectiveCounts["obj"]);
        Assert.Equal(1234, roundTripped.Merchants["merchant-1"].Copper);
        Assert.Equal(4, roundTripped.Merchants["merchant-1"].Stock["torch"]);
        Assert.Equal(2, roundTripped.Jurisdictions["jurisdiction-1"].Heat);
        Assert.Equal(300, roundTripped.Jurisdictions["jurisdiction-1"].BountyCopper);
        Assert.Single(roundTripped.ActiveDialogues);
        Assert.Equal("node-2", roundTripped.ActiveDialogues[0].NodeId);
        var roundTrippedRadiant = roundTripped.RadiantQuests[radiantQuest.QuestId];
        Assert.Equal(radiantQuest.Title, roundTrippedRadiant.Title);
        Assert.Equal(RadiantQuestStatus.Active, roundTrippedRadiant.Status);
        var roundTrippedTarget = Assert.Single(roundTrippedRadiant.Targets);
        Assert.Equal("goblin", roundTrippedTarget.TargetId);
        Assert.Equal(1, roundTrippedRadiant.Objectives[0].CurrentCount);
        Assert.Equal(100, roundTrippedRadiant.Rewards.CurrencyCp);
        Assert.Equal(10, roundTrippedRadiant.Rewards.Effects[0].IntValue);
        Assert.Equal(RadiantQuestStatus.Available, roundTripped.PendingRadiantOffers["civic-npc-test-0"].Status);
        Assert.Equal(2, roundTripped.RadiantOfferSequences["npc-1"]);
        Assert.Contains("unlock-template", roundTripped.UnlockedRadiantTemplates);
        Assert.Equal(200, roundTripped.RolledContainerLoot["site|loot"].Currency[0].CopperValue);
        Assert.Equal("goblin", roundTripped.RolledSiteEncounters["site|zone"].Groups[0].MonsterId);
        var mutation = roundTripped.SceneMutations["scene-site"];
        Assert.True(mutation.Doors["door-1"].Open);
        Assert.True(mutation.Traps["trap-1"].Disarmed);
        Assert.Contains("scene-site", mutation.ClearedMarkerIds);
        Assert.Equal("wilderness-2-3", roundTripped.PendingTravel!.EncounterSceneId);
        Assert.Equal(Engine.Core.Rules.TravelPace.Fast, roundTripped.PendingTravel.Pace);
        Assert.Equal(new[] { "Alden Ashford", "Cora Stonebridge" }, roundTripped.NameUniqueness.UsedNames["campaign:person"]);
        Assert.Equal("The Grey Barrow", roundTripped.NameUniqueness.Assignments["dungeon|site/site-poi-1/name"]);

        // The current snapshot bytes are deterministic.
        Assert.Equal(bytes, SaveCodec.Serialize(decoded));

        // Previous schema versions are rejected by design (breaking pre-release cleanup, no upcasters).
        var schemaV2 = SaveCodec.Serialize(state, schemaVersion: 2);
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(schemaV2));
        var schemaV1 = SaveCodec.Serialize(state, schemaVersion: 1);
        Assert.Throws<InvalidDataException>(() => SaveCodec.Decode(schemaV1));
    }

    private static GameContent LoadProceduralContent(string contentRoot)
    {
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var proceduralPack = ContentPackLoader.ReadDescriptor(
            Path.Combine(contentRoot, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
            isBuiltIn: true);
        var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        return composed.Content!;
    }

    private static int LoadBaseSceneCount(string contentRoot)
    {
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(contentRoot, "Base"), isBuiltIn: true);
        var composed = ContentPackLoader.Compose(new[] { basePack }, validateDomainRules: false);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));
        return composed.Content!.Scenes.Count;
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

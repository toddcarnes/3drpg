namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>Regression tests for playtest batch #143-#172 pure rules behavior.</summary>
public sealed class PlaytestBatchCoreTests
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(candidate, "Base"), isBuiltIn: true);
                var campaign = ContentPackLoader.ReadDescriptor(
                    Path.Combine(candidate, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
                    isBuiltIn: true);
                var composed = ContentPackLoader.Compose(new[] { basePack, campaign }, validateDomainRules: true);
                return composed.Success && composed.Content is not null
                    ? composed.Content
                    : throw new InvalidOperationException(string.Join("; ", composed.Errors.Select(error => error.Message)));
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    });

    [Fact]
    public void NpcScheduleRules_ResolveSlotsAcrossMidnightAndKeepMerchantsAtCounters()
    {
        var schedule = new[]
        {
            new NpcScheduleSlot(22, 6, "Sleep", "home"),
            new NpcScheduleSlot(6, 22, "Socialize", "square"),
        };
        Assert.Equal("Sleep", NpcScheduleRules.ResolveActiveSlot(schedule, 23 * 3600)!.Activity);
        Assert.Equal("Sleep", NpcScheduleRules.ResolveActiveSlot(schedule, 2 * 3600)!.Activity);
        Assert.Equal("Socialize", NpcScheduleRules.ResolveActiveSlot(schedule, 12 * 3600)!.Activity);
        Assert.Null(NpcScheduleRules.ResolveActiveSlot(Array.Empty<NpcScheduleSlot>(), 100));

        var template = new NpcTemplateDefinition(
            "tester",
            "Tester",
            "Test NPC",
            1,
            NpcTemplateRole.Commoner,
            new[] { "human" },
            1,
            1,
            NpcAttitude.Friendly,
            DispositionTags: new[] { "friendly" },
            Schedule: schedule);
        var definition = new WorldNpcDefinition("npc-1", "Tess", NpcAttitude.Friendly, "Tester", null, "scene", null, 5, 5, 0);
        var baseNpc = new GeneratedNpc(
            NpcId: "npc-1",
            TemplateId: "tester",
            Name: "Tess",
            SpeciesId: "human",
            ClassId: null,
            BackgroundId: null,
            Level: 1,
            Alignment: "Neutral",
            Attitude: NpcAttitude.Friendly,
            FactionId: null,
            SceneId: "scene",
            AnchorId: "anchor",
            Position: new GridPosition(5, 5, 0),
            BuildingId: null,
            AbilityScores: new FixedAbilityBlock(),
            MaxHp: 10,
            SkillProficiencyIds: Array.Empty<string>(),
            LanguageIds: Array.Empty<string>(),
            FeatIds: Array.Empty<string>(),
            SpellIds: Array.Empty<string>(),
            StartingItemIds: Array.Empty<string>(),
            CurrencyCp: 0,
            Schedule: schedule,
            DialogueIds: Array.Empty<string>(),
            MerchantId: null,
            LootTableId: null,
            DispositionTags: template.DispositionTags!,
            Definition: definition);
        var scene = new SceneDefinition(
            "scene",
            "Scene",
            "Scene",
            11,
            11,
            new[] { new SceneElevationLayer(0, 0, 10, Enumerable.Repeat("...........", 11).ToArray()) },
            new Dictionary<string, string> { ["."] = "Floor" },
            Array.Empty<SceneLight>(),
            Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition> { ["."] = new(false, false, false) });

        var daytimeA = NpcScheduleRules.ResolvePosition(baseNpc, scene, 12 * 3600);
        var daytimeB = NpcScheduleRules.ResolvePosition(baseNpc, scene, 12 * 3600 + 1800);
        Assert.Equal(daytimeA, daytimeB);
        Assert.InRange(daytimeA.X, 0, 10);
        Assert.InRange(daytimeA.Y, 0, 10);
        Assert.Equal(new GridPosition(5, 5, 0), NpcScheduleRules.ResolvePosition(baseNpc, scene, 23 * 3600));

        var merchantNpc = baseNpc with { MerchantId = "merchant-1" };
        Assert.Equal(new GridPosition(5, 5, 0), NpcScheduleRules.ResolvePosition(merchantNpc, scene, 12 * 3600));
    }

    [Fact]
    public void EncounterRules_NeverRelaxLevelCrOrBudgetAndSkipIneligibleTables()
    {
        var content = LazyContent.Value;
        var highTable = EncounterRules.RollDeterministic(content, "wilds-beasts-high", 1, 1, 4, 12345UL, "test/high");
        Assert.True(highTable.IsEmpty);
        Assert.DoesNotContain(highTable.Groups, group => group.MonsterId is "manticore" or "owlbear");

        foreach (var tableId in content.EncounterTables.Keys)
        {
            for (var level = 1; level <= 5; level++)
            {
                for (var tier = 1; tier <= 4; tier++)
                {
                    var roll = EncounterRules.RollDeterministic(content, tableId, level, 2, tier, 98765UL, $"{tableId}/{level}/{tier}");
                    if (roll.IsEmpty)
                    {
                        continue;
                    }

                    Assert.True(roll.TotalXp <= roll.BudgetXp, $"{tableId} L{level} T{tier}: {roll.TotalXp} XP exceeds budget {roll.BudgetXp}.");
                    var maxCr = Math.Max(0.5, level - 0.75 + (tier * 0.5));
                    foreach (var group in roll.Groups)
                    {
                        var monster = content.Monsters[group.MonsterId];
                        Assert.True(EncounterRules.TryParseChallengeRating(monster.ChallengeRating, out var cr));
                        Assert.True(cr <= maxCr, $"{tableId} L{level} T{tier}: {monster.Id} CR {cr} exceeds {maxCr}.");
                        Assert.Contains(content.EncounterTables[tableId].Entries, entry =>
                            string.Equals(entry.MonsterId, group.MonsterId, StringComparison.OrdinalIgnoreCase) &&
                            (entry.MinLevel is null || level >= entry.MinLevel) &&
                            (entry.MaxLevel is null || level <= entry.MaxLevel));
                    }
                }
            }
        }

        Assert.False(EncounterRules.HasEligibleEntries(content, "wilds-beasts-high", 1, 4));
        Assert.True(EncounterRules.HasEligibleEntries(content, "wilds-patrol", 1, 1));
    }
}

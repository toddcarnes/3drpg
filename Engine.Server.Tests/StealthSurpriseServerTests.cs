namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Server;
using Xunit;

public sealed class StealthSurpriseServerTests : IDisposable
{
    private readonly string tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "3drpg-stealth-server-" + Guid.NewGuid().ToString("N"));

    public StealthSurpriseServerTests()
    {
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(this.tempDirectory))
            {
                Directory.Delete(this.tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void StartCombatWithSurprise_PassesHiddenAndSightBlockedFlagsIntoCombatState()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            rng: RngState.Create(21));
        var character = CreateFighter();
        var bushScene = new SceneDefinition(
            "bush-yard",
            "Bush Yard",
            "Stealth surprise test scene",
            5,
            3,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { "b.....", ".....", "....." }) },
            new Dictionary<string, string> { ["."] = "floor", ["b"] = "bush" },
            new[] { new SceneLight("torch", 0, 0, 0, true) },
            Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["b"] = new(false, false, true),
            });
        var wallScene = new SceneDefinition(
            "wall-yard",
            "Wall Yard",
            "Opaque sight blocker scene",
            5,
            3,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { "..T..", ".....", "....." }) },
            new Dictionary<string, string> { ["."] = "floor", ["T"] = "tree" },
            new[] { new SceneLight("torch", 0, 0, 0, true) },
            Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["T"] = new(true, true, false),
            });
        var content = runtime.Content with
        {
            Scenes = new Dictionary<string, SceneDefinition>
            {
                [bushScene.Id] = bushScene,
                [wallScene.Id] = wallScene,
            },
        };

        var hiddenState = CreateState("bush-yard", character, new GridPosition(0, 0)) with
        {
            Exploration = new ExplorationState
            {
                SceneId = "bush-yard",
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 0) },
                HiddenCreatures = new Dictionary<Guid, HiddenCreatureState>
                {
                    [character.Id] = new HiddenCreatureState(character.Id, 25),
                },
            },
        };
        var hiddenCombat = runtime.StartCombatWithSurprise(
            hiddenState,
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(2, 0)) });
        Assert.True(hiddenCombat.Success, hiddenCombat.Error);
        var hiddenGoblin = hiddenCombat.Combat.Combatants.Values.Single(c => !c.IsPlayerCharacter);
        Assert.Contains(hiddenGoblin.Id, hiddenCombat.Combat.SurprisedCombatantIds);
        Assert.DoesNotContain(character.Id, hiddenCombat.Combat.SurprisedCombatantIds);
        Assert.True(hiddenCombat.Combat.HiddenStates.ContainsKey(character.Id));

        var wallState = CreateState("wall-yard", character, new GridPosition(0, 0)) with
        {
            Exploration = new ExplorationState
            {
                SceneId = "wall-yard",
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 0) },
            },
        };
        var wallCombat = runtime.StartCombatWithSurprise(
            wallState,
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(4, 0)) });
        Assert.True(wallCombat.Success, wallCombat.Error);
        var wallGoblin = wallCombat.Combat.Combatants.Values.Single(c => !c.IsPlayerCharacter);
        Assert.Contains(character.Id, wallCombat.Combat.SurprisedCombatantIds);
        Assert.Contains(wallGoblin.Id, wallCombat.Combat.SurprisedCombatantIds);
    }

    private static Character CreateFighter() => new()
    {
        Id = Guid.NewGuid(),
        OwnerId = Guid.NewGuid(),
        Name = "Surprise Tester",
        ClassId = "fighter",
        SpeciesId = "human",
        BackgroundId = "soldier",
        AbilityScores = AbilityScores.StandardArray,
        Progression = ProgressionInputs.LevelOne("fighter") with { HitPointGains = new[] { 10 } },
        CurrentHp = 11,
        MaxHp = 11,
    };

    private static GameState CreateState(string sceneId, Character character, GridPosition position)
    {
        var member = new PartyMember(character.Id, character.OwnerId);
        return new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [character.Id] = character },
            GameClock.Zero,
            RngState.Create(55),
            sceneId,
            Exploration: new ExplorationState
            {
                SceneId = sceneId,
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = position },
            });
    }

    private static string FindContentRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, "Content");
    }
}

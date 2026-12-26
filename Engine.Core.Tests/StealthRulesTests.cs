namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

public sealed class StealthRulesTests
{
    private readonly TestContentFixture contentFixture = new();
    private readonly TestCharacterFixture characterFixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.contentFixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task TerrainRules_SeparateWallsTreesForestAndFoliage()
    {
        var scene = CreateTerrainScene(
            new[]
            {
                ".........",
                ".#tTb....",
                ".........",
            },
            new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["#"] = new(true, true, false),
                ["t"] = new(true, true, false),
                ["T"] = new(false, true, true),
                ["b"] = new(false, false, true),
            });
        var content = (await this.LoadContentAsync()) with
        {
            Scenes = new Dictionary<string, SceneDefinition> { [scene.Id] = scene },
        };
        var doors = new Dictionary<string, DoorRuntimeState>();

        Assert.True(ExplorationRules.IsBlockingTerrain(scene, 1, 1));
        Assert.True(ExplorationRules.IsBlockingTerrain(scene, 2, 1));
        Assert.False(ExplorationRules.IsBlockingTerrain(scene, 3, 1));
        Assert.False(ExplorationRules.IsBlockingTerrain(scene, 4, 1));
        Assert.True(ExplorationRules.BlocksSight(scene, 1, 1));
        Assert.True(ExplorationRules.BlocksSight(scene, 2, 1));
        Assert.True(ExplorationRules.BlocksSight(scene, 3, 1));
        Assert.False(ExplorationRules.BlocksSight(scene, 4, 1));
        Assert.True(ExplorationRules.ProvidesConcealment(scene, 3, 1));
        Assert.True(ExplorationRules.ProvidesConcealment(scene, 4, 1));
        Assert.False(ExplorationRules.ProvidesConcealment(scene, 1, 1));

        Assert.False(ExplorationRules.HasLineOfSight(scene, doors, new GridPosition(0, 1), new GridPosition(5, 1)));
        Assert.False(ExplorationRules.HasLineOfSight(scene, doors, new GridPosition(0, 1), new GridPosition(3, 1)));
        Assert.False(ExplorationRules.HasLineOfSight(scene, doors, new GridPosition(0, 1), new GridPosition(4, 1)));
        Assert.True(ExplorationRules.HasLineOfSight(scene, doors, new GridPosition(0, 0), new GridPosition(4, 0)));
        Assert.Null(ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(1, 0), new GridPosition(1, 1)));
        Assert.Null(ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(2, 0), new GridPosition(2, 1)));
        Assert.Equal(2, ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(3, 0), new GridPosition(3, 1)));
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(4, 0), new GridPosition(4, 1)));
        Assert.NotNull(content.Scenes[scene.Id]);
    }

    [Fact]
    public async Task Visibility_UsesLightSensesAndOpaqueTerrain()
    {
        var scene = CreateTerrainScene(
            new[]
            {
                "...............",
                "...............",
                "...............",
            },
            new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
            },
            lights: new[] { new SceneLight("torch", 0, 0, 0, true) },
            doors: new[] { new SceneDoor("door", 6, 2) });
        var forestScene = new SceneDefinition(
            "forest-block",
            "Forest Block",
            "Forest sight blocker",
            13,
            1,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { ".......T......." }) },
            new Dictionary<string, string> { ["."] = "floor", ["T"] = "forest" },
            Array.Empty<SceneLight>(),
            Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["T"] = new(false, true, true),
            });
        var content = (await this.LoadContentAsync()) with
        {
            Scenes = new Dictionary<string, SceneDefinition>
            {
                [scene.Id] = scene,
                [forestScene.Id] = forestScene,
            },
        };
        var exploration = new ExplorationState
        {
            SceneId = scene.Id,
            Positions = new Dictionary<Guid, GridPosition> { [Guid.NewGuid()] = new GridPosition(0, 0) },
            Doors = new Dictionary<string, DoorRuntimeState> { ["door"] = new DoorRuntimeState("door", Open: false) },
        };
        var observerId = exploration.Positions.Keys.Single();

        var lit = ExplorationRules.GetVisibility(scene, content, exploration, observerId, new GridPosition(2, 0));
        Assert.True(lit.CanSee);
        Assert.Equal(LightLevel.BrightLight, lit.Light);

        var dark = ExplorationRules.GetVisibility(scene, content, exploration, observerId, new GridPosition(14, 0));
        Assert.False(dark.CanSee);
        Assert.Equal(LightLevel.Darkness, dark.Light);

        var darkvision = ExplorationRules.GetVisibility(scene, content, exploration, observerId, new GridPosition(14, 0), new CreatureVision(DarkvisionFeet: 120));
        Assert.True(darkvision.CanSee);
        Assert.Equal(LightLevel.DimLight, darkvision.Light);

        var forestExploration = exploration with { SceneId = forestScene.Id, Doors = new Dictionary<string, DoorRuntimeState>() };
        var forestBlocked = ExplorationRules.GetVisibility(
            forestScene,
            content,
            forestExploration,
            observerId,
            new GridPosition(14, 0),
            new CreatureVision(DarkvisionFeet: 120, TruesightFeet: 120));
        Assert.False(forestBlocked.LineOfSight);
        Assert.False(forestBlocked.CanSee);
    }

    [Fact]
    public void HideEligibility_RequiresConcealmentCoverOrDarkness()
    {
        var litScene = CreateTerrainScene(
            new[]
            {
                ".....",
                ".#b..",
                ".....",
            },
            new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["#"] = new(true, true, false),
                ["b"] = new(false, false, true),
            },
            lights: new[] { new SceneLight("torch", 2, 2, 0, true) });
        var content = this.characterFixture.Content;
        var doors = new Dictionary<string, DoorRuntimeState>();

        var openExposed = StealthRules.CheckHideEligibility(
            litScene,
            content,
            doors,
            new GridPosition(4, 2),
            new[] { new GridPosition(0, 2) });
        Assert.False(openExposed.Allowed);
        Assert.Contains("enemy can see you", openExposed.Reason, StringComparison.OrdinalIgnoreCase);

        var openAlone = StealthRules.CheckHideEligibility(
            litScene,
            content,
            doors,
            new GridPosition(4, 2),
            Array.Empty<GridPosition>());
        Assert.False(openAlone.Allowed);

        var bush = StealthRules.CheckHideEligibility(
            litScene,
            content,
            doors,
            new GridPosition(2, 1),
            new[] { new GridPosition(4, 1) });
        Assert.True(bush.Allowed);

        var behindWall = StealthRules.CheckHideEligibility(
            litScene,
            content,
            doors,
            new GridPosition(0, 1),
            new[] { new GridPosition(4, 1) });
        Assert.True(behindWall.Allowed);

        var darkScene = CreateTerrainScene(
            new[] { ".....", ".....", "....." },
            new Dictionary<string, TerrainRuleDefinition> { ["."] = new(false, false, false) });
        var darkness = StealthRules.CheckHideEligibility(
            darkScene,
            content,
            doors,
            new GridPosition(2, 1),
            new[] { new GridPosition(4, 1) });
        Assert.True(darkness.Allowed);
    }

    [Fact]
    public async Task ExplorationHide_PersistsAndRevealsWhenSteppingOutOfCover()
    {
        var scene = CreateTerrainScene(
            new[]
            {
                ".....",
                "..#..",
                ".....",
            },
            new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["#"] = new(true, true, false),
            },
            lights: new[] { new SceneLight("torch", 1, 1, 0, true) });
        var content = (await this.LoadContentAsync()) with
        {
            Scenes = new Dictionary<string, SceneDefinition> { [scene.Id] = scene },
        };
        var character = this.characterFixture.CreateLevelOne(
            "rogue",
            new AbilityScores(8, 20, 14, 10, 12, 10));
        var seed = FindStealthSeed(character, content);
        var state = CreateState(character) with { Rng = RngState.Create(seed) };
        var entered = ExplorationRules.EnterScene(
            state,
            content,
            scene.Id,
            new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(1, 1) });
        Assert.True(entered.Success, entered.Error);

        var exposed = ExplorationRules.MoveCharacter(
            entered.State,
            content,
            character.Id,
            new[] { new GridPosition(0, 2) });
        Assert.True(exposed.Success, exposed.Error);
        var exposedHide = ExplorationRules.AttemptHide(exposed.State, content, character.Id);
        Assert.False(exposedHide.Success);

        var hidden = ExplorationRules.AttemptHide(entered.State, content, character.Id);
        Assert.True(hidden.Success, hidden.Error);
        Assert.Contains(hidden.Events!, ev => ev.Kind == "hide_succeeded");
        Assert.True(hidden.State.Exploration!.HiddenStates.ContainsKey(character.Id));
        Assert.False(ExplorationRules.AttemptHide(hidden.State, content, character.Id).Success);

        var stepOut = ExplorationRules.MoveCharacter(hidden.State, content, character.Id, new[] { new GridPosition(0, 0) });
        Assert.True(stepOut.Success, stepOut.Error);
        Assert.False(stepOut.State.Exploration!.HiddenStates.ContainsKey(character.Id));

        var roundTrip = SaveCodec.Decode(SaveCodec.Serialize(state with
        {
            CurrentSceneId = scene.Id,
            Exploration = new ExplorationState
            {
                SceneId = scene.Id,
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(1, 1) },
                HiddenCreatures = new Dictionary<Guid, HiddenCreatureState>
                {
                    [character.Id] = new HiddenCreatureState(character.Id, 17),
                },
            },
        }));
        Assert.Equal(17, roundTrip.State.Exploration!.HiddenStates[character.Id].CheckTotal);
    }

    [Fact]
    public async Task CombatHide_GrantsInvisibleEndsOnAttackAndRevealsBySearchOrPassive()
    {
        var scene = CreateTerrainScene(
            new[]
            {
                ".....",
                "..b..",
                ".....",
            },
            new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["b"] = new(false, false, true),
            },
            lights: new[] { new SceneLight("torch", 0, 0, 0, true) });
        var content = (await this.LoadContentAsync()) with
        {
            Scenes = new Dictionary<string, SceneDefinition> { [scene.Id] = scene },
        };
        var character = this.characterFixture.CreateLevelOne(
            "rogue",
            new AbilityScores(8, 20, 14, 10, 12, 10));
        var seed = FindStealthSeed(character, content);
        var exploration = new ExplorationState
        {
            SceneId = scene.Id,
            Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(2, 1) },
        };
        var state = CreateState(character) with { CurrentSceneId = scene.Id, Exploration = exploration };
        var started = CombatRules.StartCombat(
            state,
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(3, 1), HpOverride: 30) });
        Assert.True(started.Success, started.Error);
        var combat = started.Combat;
        var monsterId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        combat = WithTurn(combat, character.Id, monsterId);
        var context = new CombatContext(content, scene, exploration);

        var hide = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Hide, character.Id), context, RngState.Create(seed));
        Assert.True(hide.Success, hide.Error);
        Assert.Contains(hide.Events!, ev => ev.Kind == "hidden");
        Assert.True(hide.State.HiddenStates.ContainsKey(character.Id));
        Assert.Contains(
            hide.State.Combatants[character.Id].ActiveEffects,
            effect => effect.Id == StealthRules.HiddenEffectId && effect.ConditionId == "invisible");

        var attackCombat = hide.State with
        {
            Allowances = new Dictionary<Guid, CombatantAllowances>(hide.State.Allowances)
            {
                [character.Id] = CombatantAllowances.ForTurn(30),
            },
        };
        var attack = CombatRules.Apply(
            attackCombat,
            new CombatAction(
                CombatActionKind.Attack,
                character.Id,
                TargetId: monsterId,
                AttackBonus: 5,
                DamageDice: DiceExpression.Parse("1d4+3"),
                DamageType: DamageType.Bludgeoning),
            context,
            RngState.Create(99));
        Assert.True(attack.Success, attack.Error);
        Assert.Contains(attack.Events!, ev => ev.Kind == "hidden_ended");
        Assert.False(attack.State.HiddenStates.ContainsKey(character.Id));
        Assert.DoesNotContain(
            attack.State.Combatants[character.Id].ActiveEffects,
            effect => effect.Id == StealthRules.HiddenEffectId);

        var restingCombat = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.Dodge, character.Id),
            context,
            RngState.Create(5));
        Assert.True(restingCombat.Success, restingCombat.Error);
        var hiddenState = restingCombat.State.WithHiddenCreature(character.Id, 17)
            .WithCombatant(StealthRules.ApplyHiddenEffect(restingCombat.State.Combatants[character.Id]));
        var moved = CombatRules.Apply(
            hiddenState,
            new CombatAction(CombatActionKind.Move, character.Id, Destination: new GridPosition(1, 1)),
            context,
            RngState.Create(7));
        Assert.True(moved.Success, moved.Error);
        Assert.False(moved.State.HiddenStates.ContainsKey(character.Id));

        var searchCombat = WithTurn(combat, monsterId, character.Id)
            .WithHiddenCreature(character.Id, 15);
        searchCombat = searchCombat.WithCombatant(StealthRules.ApplyHiddenEffect(searchCombat.Combatants[character.Id]));
        RngState searchRng = default;
        CombatResult? searchResult = null;
        for (ulong searchSeed = 0; searchSeed < 200; searchSeed++)
        {
            var attempt = CombatRules.Apply(
                searchCombat,
                new CombatAction(CombatActionKind.Search, monsterId, SkillId: SkillIds.Perception),
                context,
                RngState.Create(searchSeed));
            if (attempt.Success && attempt.Events!.Any(ev => ev.Kind == "hidden_revealed"))
            {
                searchRng = RngState.Create(searchSeed);
                searchResult = attempt;
                break;
            }
        }

        Assert.NotNull(searchResult);
        Assert.False(searchResult!.State.HiddenStates.ContainsKey(character.Id));
        Assert.True(searchRng.Counter >= 0);

        var passiveMonster = content.Monsters.Values.First(monster => monster.Senses.PassivePerception >= 15);
        var passiveStart = CombatRules.StartCombat(
            state,
            content,
            new[] { new MonsterSpawn(passiveMonster.Id, new GridPosition(3, 1)) });
        var passiveCombat = passiveStart.Combat
            .WithHiddenCreature(character.Id, 12)
            .WithCombatant(StealthRules.ApplyHiddenEffect(passiveStart.Combat.Combatants[character.Id]));
        var refreshed = StealthRules.RefreshCombatHidden(passiveCombat, scene, content, exploration);
        Assert.False(refreshed.HiddenStates.ContainsKey(character.Id));
        Assert.DoesNotContain(
            refreshed.Combatants[character.Id].ActiveEffects,
            effect => effect.Id == StealthRules.HiddenEffectId);
    }

    [Fact]
    public async Task DetermineSurprise_UsesLineOfSightDarknessAndHiddenState()
    {
        var content = await this.LoadContentAsync();
        var character = this.characterFixture.CreateLevelOne("fighter");
        var treeScene = CreateTerrainScene(
            new[]
            {
                ".......",
                ".......",
                ".......",
            },
            new Dictionary<string, TerrainRuleDefinition> { ["."] = new(false, false, false) },
            lights: new[] { new SceneLight("torch", 0, 0, 0, true) });
        treeScene = treeScene with
        {
            TerrainLegend = new Dictionary<string, string> { ["."] = "floor", ["T"] = "tree" },
            TerrainRules = new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["T"] = new(true, true, false),
            },
            Layers = new[]
            {
                new SceneElevationLayer(0, 0, 10, new[] { ".......", "..T....", "......." }),
            },
        };
        var combatScene = treeScene with { Id = "tree-scene" };
        var state = CreateState(character) with
        {
            CurrentSceneId = combatScene.Id,
            Exploration = new ExplorationState
            {
                SceneId = combatScene.Id,
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 1) },
                Doors = new Dictionary<string, DoorRuntimeState>(),
            },
        };
        var gapSpawn = new MonsterSpawn("goblin-warrior", new GridPosition(4, 1));
        var hiddenDetermination = StealthRules.DetermineSurprise(state, content, combatScene, new[] { gapSpawn });
        Assert.True(hiddenDetermination.PlayerSurprised[character.Id]);
        Assert.True(hiddenDetermination.MonsterSurprised[0]);

        var hiddenExploration = state.Exploration with
        {
            HiddenCreatures = new Dictionary<Guid, HiddenCreatureState>
            {
                [character.Id] = new HiddenCreatureState(character.Id, 20),
            },
        };
        var bushScene = CreateTerrainScene(
            new[] { ".....", ".....", "....." },
            new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
            },
            lights: new[] { new SceneLight("torch", 0, 0, 0, true) });
        bushScene = bushScene with
        {
            TerrainLegend = new Dictionary<string, string> { ["."] = "floor", ["b"] = "bush" },
            TerrainRules = new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["b"] = new(false, false, true),
            },
            Layers = new[]
            {
                new SceneElevationLayer(0, 0, 10, new[] { "b....", ".....", "....." }),
            },
        };
        var hideState = state with
        {
            CurrentSceneId = bushScene.Id,
            Exploration = hiddenExploration with
            {
                SceneId = bushScene.Id,
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 0) },
            },
        };
        var nearSpawn = new MonsterSpawn("goblin-warrior", new GridPosition(2, 0));
        var hiddenAwareness = StealthRules.DetermineSurprise(hideState, content, bushScene, new[] { nearSpawn });
        Assert.False(hiddenAwareness.PlayerSurprised[character.Id]);
        Assert.True(hiddenAwareness.MonsterSurprised[0]);

        var darkScene = CreateTerrainScene(
            new[] { ".......", ".......", "......." },
            new Dictionary<string, TerrainRuleDefinition> { ["."] = new(false, false, false) });
        darkScene = darkScene with { Id = "dark-scene" };
        var darkState = state with
        {
            CurrentSceneId = darkScene.Id,
            Exploration = new ExplorationState
            {
                SceneId = darkScene.Id,
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 1) },
                Doors = new Dictionary<string, DoorRuntimeState>(),
            },
        };
        var darkDetermination = StealthRules.DetermineSurprise(darkState, content, darkScene, new[] { gapSpawn });
        Assert.True(darkDetermination.PlayerSurprised[character.Id]);
        Assert.False(darkDetermination.MonsterSurprised[0]);
    }

    private static GameState CreateState(params Character[] characters)
    {
        var map = characters.ToDictionary(c => c.Id, c => c);
        var members = characters.Select(c => new PartyMember(c.Id, c.OwnerId)).ToArray();
        var party = new Party(members, members);
        return new GameState(Guid.NewGuid(), party, map, GameClock.Zero, RngState.Create(42));
    }

    private static CombatState WithTurn(CombatState combat, Guid actorId, Guid otherId)
        => combat with
        {
            InitiativeOrder = new[] { actorId, otherId },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [actorId] = CombatantAllowances.ForTurn(30),
                [otherId] = CombatantAllowances.None with { Reactions = 1 },
            },
            Phase = CombatPhase.Active,
        };

    private static ulong FindStealthSeed(Character character, GameContent content)
    {
        for (ulong seed = 0; seed < 500; seed++)
        {
            var check = StealthRules.RollCharacterStealth(character, content, RngState.Create(seed));
            if (check.Success && check.Total > 9)
            {
                return seed;
            }
        }

        throw new InvalidOperationException("Could not find a successful Stealth seed.");
    }

    private static SceneDefinition CreateTerrainScene(
        string[] rows,
        IReadOnlyDictionary<string, TerrainRuleDefinition> rules,
        IReadOnlyList<SceneLight>? lights = null,
        IReadOnlyList<SceneDoor>? doors = null,
        string id = "terrain-scene")
    {
        var legend = rules.Keys.ToDictionary(
            token => token,
            token => token switch
            {
                "." => "floor",
                "#" => "wall",
                "t" => "tree",
                "T" => "forest",
                "b" => "bush",
                _ => token,
            });
        return new SceneDefinition(
            id,
            "Terrain Scene",
            "Terrain rules test scene",
            rows[0].Length,
            rows.Length,
            new[] { new SceneElevationLayer(0, 0, 10, rows) },
            legend,
            lights ?? Array.Empty<SceneLight>(),
            doors ?? Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: rules);
    }
}

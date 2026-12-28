namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class ExplorationRulesTests
{
    private readonly TestContentFixture contentFixture = new();
    private readonly TestCharacterFixture characterFixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.contentFixture.ContentRoot).LoadAsync();

    private static GameState CreateState(params Character[] characters)
    {
        var map = characters.ToDictionary(c => c.Id, c => c);
        var members = characters.Select(c => new PartyMember(c.Id, c.OwnerId)).ToArray();
        var party = new Party(members, members);
        return new GameState(Guid.NewGuid(), party, map, GameClock.Zero, RngState.Create(42));
    }

    [Fact]
    public async Task EnterScene_InitializesRuntimeStatesAndRunsTriggers()
    {
        var content = await this.LoadContentAsync();
        var character = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateState(character);
        var playerPositions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(1, 1) };

        var result = ExplorationRules.EnterScene(state, content, "collapsed-watchtower", playerPositions);

        Assert.True(result.Success, result.Error);
        Assert.Equal("collapsed-watchtower", result.State.CurrentSceneId);
        Assert.NotNull(result.State.Exploration);
        Assert.Equal(new GridPosition(1, 1), result.State.Exploration!.Positions[character.Id]);
        Assert.True(result.State.Exploration.Traps.ContainsKey("spike-trap"));
        Assert.True(result.State.Exploration.Doors.ContainsKey("entry-door"));
        var placements = content.Scenes["collapsed-watchtower"].TrapPlacements!;
        var spikePlacement = Assert.Single(placements, item => item.TrapId == "spike-trap");
        Assert.Equal(2, spikePlacement.X);
        Assert.Equal(3, spikePlacement.Y);
        Assert.Contains(placements, item => item.TrapId == "poison-needle-trap");
        Assert.Contains(result.Events!, e => e.Kind == "scene_entered");
        Assert.Contains(result.Events!, e => e.Kind == "trigger_fired");
        Assert.Contains(result.Events!, e => e.Kind == "encounter_rolled");
        Assert.True(result.State.Rng.Counter > state.Rng.Counter);
        Assert.False(ExplorationRules.EnterScene(state, content, "missing-scene").Success);
    }

    [Fact]
    public async Task Movement_ValidatesGridTerrainOccupancyDoorsAndAdvancesTime()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var wizard = this.characterFixture.CreateLevelOne("wizard");
        var state = CreateState(fighter, wizard);
        var positions = new Dictionary<Guid, GridPosition>
        {
            [fighter.Id] = new GridPosition(1, 1),
            [wizard.Id] = new GridPosition(3, 1),
        };
        state = ExplorationRules.EnterScene(state, content, "collapsed-watchtower", positions).State;

        var move = ExplorationRules.MoveCharacter(state, content, fighter.Id, new[] { new GridPosition(2, 1) });
        Assert.True(move.Success, move.Error);
        Assert.Equal(1, move.State.Clock.ElapsedSeconds);
        Assert.Equal(new GridPosition(2, 1), move.State.Exploration!.Positions[fighter.Id]);
        Assert.Contains(move.Events!, e => e.Kind == "movement_completed");

        var blockedWall = ExplorationRules.MoveCharacter(move.State, content, fighter.Id, new[] { new GridPosition(3, 0) });
        Assert.False(blockedWall.Success);

        var occupied = ExplorationRules.MoveCharacter(move.State, content, fighter.Id, new[] { new GridPosition(3, 1) });
        Assert.False(occupied.Success);

        var closedDoor = ExplorationRules.MoveCharacter(move.State, content, fighter.Id, new[] { new GridPosition(2, 2), new GridPosition(2, 3), new GridPosition(3, 3), new GridPosition(4, 3), new GridPosition(4, 4), new GridPosition(5, 4) });
        Assert.False(closedDoor.Success);
        var locked = ExplorationRules.OpenDoor(move.State, content, "entry-door");
        Assert.False(locked.Success);
        var unlocked = ExplorationRules.UnlockDoor(move.State, content, "entry-door");
        var opened = ExplorationRules.OpenDoor(unlocked.State, content, "entry-door");
        Assert.True(opened.Success);
        var throughDoor = ExplorationRules.MoveCharacter(opened.State, content, fighter.Id, new[] { new GridPosition(2, 2), new GridPosition(2, 3), new GridPosition(3, 3), new GridPosition(4, 3), new GridPosition(4, 4), new GridPosition(5, 4) });
        Assert.True(throughDoor.Success, throughDoor.Error);

        var combatBlocked = move.State with { ActiveCombat = new CombatState(Guid.NewGuid()) };
        Assert.False(ExplorationRules.MoveCharacter(combatBlocked, content, fighter.Id, new[] { new GridPosition(2, 2) }).Success);
        Assert.False(ExplorationRules.MoveCharacter(move.State, content, fighter.Id, Array.Empty<GridPosition>()).Success);
    }

    [Fact]
    public void DifficultTerrainAndDiagonalCornerBlocking_AdjustCost()
    {
        var scene = new SceneDefinition(
            "test-grid",
            "Test Grid",
            "Grid test",
            6,
            3,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { "......", ".###..", "......" }) },
            new Dictionary<string, string> { ["."] = "difficult", ["#"] = "wall" },
            Array.Empty<SceneLight>(),
            Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["#"] = new(true, true, false),
            });
        var doors = new Dictionary<string, DoorRuntimeState>();

        Assert.Equal(2, ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(0, 0), new GridPosition(1, 0)));
        Assert.Null(ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(0, 0), new GridPosition(1, 1)));
        Assert.Null(ExplorationRules.GetStepCostSquares(scene, doors, new GridPosition(0, 0), new GridPosition(2, 0)));
        Assert.Equal("wall", ExplorationRules.GetCellTerrain(scene, 2, 1));
        Assert.Equal("out-of-bounds", ExplorationRules.GetCellTerrain(scene, 99, 0));

        var normal = new SceneDefinition(
            "normal-grid",
            "Normal",
            "Grid",
            3,
            3,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { "...", "...", "..." }) },
            new Dictionary<string, string> { ["."] = "floor" },
            Array.Empty<SceneLight>(),
            Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
            });
        Assert.Null(ExplorationRules.GetStepCostSquares(normal, doors, new GridPosition(0, 0), new GridPosition(2, 0)));
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(normal, doors, new GridPosition(0, 1), new GridPosition(0, 0)));
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(normal, doors, new GridPosition(0, 0), new GridPosition(1, 1)));
        Assert.Equal(1, ExplorationRules.GetStepCostSquares(normal, doors, new GridPosition(0, 1), new GridPosition(1, 2)));
    }

    [Fact]
    public async Task TravelPaceAndForcedMarch_FollowSrdTables()
    {
        var content = await this.LoadContentAsync();
        Assert.Equal(new TravelPaceRates(400, 4, 30), ExplorationRules.GetTravelPaceRates(TravelPace.Fast));
        Assert.Equal(new TravelPaceRates(300, 3, 24), ExplorationRules.GetTravelPaceRates(TravelPace.Normal));
        Assert.Equal(new TravelPaceRates(200, 2, 18), ExplorationRules.GetTravelPaceRates(TravelPace.Slow));
        Assert.Equal(AdvantageState.Disadvantage, ExplorationRules.GetTravelPaceEffects(TravelPace.Fast).Perception);
        Assert.Equal(AdvantageState.Disadvantage, ExplorationRules.GetTravelPaceEffects(TravelPace.Normal).Stealth);
        Assert.Equal(AdvantageState.Advantage, ExplorationRules.GetTravelPaceEffects(TravelPace.Slow).Survival);
        Assert.Equal(1800, ExplorationRules.CalculateTravelSeconds(TravelPace.Fast, 2));
        Assert.Equal(3600, ExplorationRules.CalculateTravelSeconds(TravelPace.Slow, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExplorationRules.CalculateTravelSeconds(TravelPace.Normal, -1));

        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var first = ExplorationRules.ResolveForcedMarch(fighter, content, 3, RngState.Create(11));
        var second = ExplorationRules.ResolveForcedMarch(fighter, content, 3, RngState.Create(11));
        Assert.Equal(first.Rng, second.Rng);
        Assert.Equal(first.ExhaustionAdded, second.ExhaustionAdded);
        Assert.Equal(fighter.Exhaustion + first.ExhaustionAdded, first.Character.Exhaustion);
        Assert.InRange(first.ExhaustionAdded, 0, 3);
    }

    [Fact]
    public async Task VisionLightDarkvisionAndLineOfSight_UseGridRaysAndDoors()
    {
        var content = await this.LoadContentAsync();
        var observer = this.characterFixture.CreateLevelOne("fighter");
        var scene = new SceneDefinition(
            "light-grid",
            "Light Grid",
            "Long corridor",
            16,
            3,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { "................", "...#####........", "................" }) },
            new Dictionary<string, string> { ["."] = "floor", ["#"] = "wall" },
            new[] { new SceneLight("torch", 0, 0, 0, true) },
            new[] { new SceneDoor("blocking-door", 6, 2, false, false) },
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["#"] = new(true, true, false),
            });
        var exploration = new ExplorationState
        {
            SceneId = scene.Id,
            Positions = new Dictionary<Guid, GridPosition> { [observer.Id] = new GridPosition(13, 0) },
            Doors = new Dictionary<string, DoorRuntimeState> { ["blocking-door"] = new DoorRuntimeState("blocking-door") },
        };

        Assert.Equal(LightLevel.BrightLight, ExplorationRules.GetLightLevel(scene, content, exploration, new GridPosition(2, 0)));
        Assert.Equal(LightLevel.DimLight, ExplorationRules.GetLightLevel(scene, content, exploration, new GridPosition(5, 0)));
        Assert.Equal(LightLevel.Darkness, ExplorationRules.GetLightLevel(scene, content, exploration, new GridPosition(13, 0)));

        var dark = ExplorationRules.GetVisibility(scene, content, exploration, observer.Id, new GridPosition(13, 0));
        Assert.False(dark.CanSee);
        Assert.True(dark.HeavilyObscured);
        var darkvision = ExplorationRules.GetVisibility(scene, content, exploration, observer.Id, new GridPosition(13, 0), new CreatureVision(DarkvisionFeet: 60));
        Assert.True(darkvision.CanSee);
        Assert.Equal(LightLevel.DimLight, darkvision.Light);
        Assert.True(darkvision.LightlyObscured);

        var wallBlocked = ExplorationRules.GetVisibility(scene, content, exploration, observer.Id, new GridPosition(5, 1), new CreatureVision(TruesightFeet: 120));
        Assert.False(wallBlocked.CanSee);
        Assert.False(wallBlocked.LineOfSight);

        Assert.True(ExplorationRules.HasLineOfSight(scene, exploration.Doors, new GridPosition(0, 2), new GridPosition(5, 2)));
        Assert.False(ExplorationRules.HasLineOfSight(scene, exploration.Doors, new GridPosition(0, 2), new GridPosition(7, 2)));
        var openDoors = new Dictionary<string, DoorRuntimeState> { ["blocking-door"] = new DoorRuntimeState("blocking-door", Open: true) };
        Assert.True(ExplorationRules.HasLineOfSight(scene, openDoors, new GridPosition(0, 2), new GridPosition(7, 2)));
        var nearObserver = exploration with
        {
            Positions = new Dictionary<Guid, GridPosition> { [observer.Id] = new GridPosition(7, 2) },
            Doors = openDoors,
        };
        var openVisibility = ExplorationRules.GetVisibility(scene, content, nearObserver, observer.Id, new GridPosition(0, 2), new CreatureVision(TruesightFeet: 120));
        Assert.True(openVisibility.CanSee);
        Assert.True(openVisibility.LineOfSight);
    }

    [Fact]
    public async Task TrapsAndSecretDoors_DetectionSearchDisarmTriggerAndOpening()
    {
        var content = await this.LoadContentAsync();
        var rogue = this.characterFixture.CreateLevelOne("rogue", new AbilityScores(10, 16, 12, 10, 12, 10));
        rogue = rogue with
        {
            Inventory = InventoryRules.AddItem(InventoryState.Empty, content.Items, "thieves-tools").Inventory,
            ProficiencyGrants = rogue.ProficiencyGrants
                .Append(new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Perception, "test"))
                .Append(new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.SleightOfHand, "test"))
                .Append(new ProficiencyGrant(ProficiencyKind.Tool, "thieves-tools", "test"))
                .ToArray(),
        };
        var scene = new SceneDefinition(
            "trap-grid",
            "Trap Grid",
            "Trap scene",
            4,
            3,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { "....", "....", "...." }) },
            new Dictionary<string, string> { ["."] = "floor" },
            Array.Empty<SceneLight>(),
            new[] { new SceneDoor("secret-door", 3, 1, Secret: true, Locked: false, DetectionDC: 10) },
            new[] { "spike-trap", "poison-needle-trap" },
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
            });
        var contentWithScene = content with
        {
            Scenes = new Dictionary<string, SceneDefinition>(content.Scenes) { ["trap-grid"] = scene },
        };
        var state = CreateState(rogue);
        var entered = ExplorationRules.EnterScene(state, contentWithScene, "trap-grid");
        state = entered.State;

        Assert.Equal(10 + 1 + 2, ExplorationRules.GetPassivePerception(rogue, contentWithScene));
        var passive = ExplorationRules.DetectPassively(state, contentWithScene, rogue.Id);
        Assert.True(passive.Success);
        Assert.True(passive.State.Exploration!.Traps["spike-trap"].Detected);
        Assert.False(passive.State.Exploration.Traps["poison-needle-trap"].Detected);

        var search = ExplorationRules.SearchHiddenFeatures(state, contentWithScene, rogue.Id);
        Assert.True(search.Success);
        Assert.True(search.State.Exploration!.Traps["poison-needle-trap"].Detected || search.State.Exploration.Doors["secret-door"].Discovered);
        var discoveredState = search.State;
        for (ulong seed = 1; seed <= 30 && !discoveredState.Exploration!.Doors["secret-door"].Discovered; seed++)
        {
            discoveredState = ExplorationRules.SearchHiddenFeatures(state with { Rng = RngState.Create(seed) }, contentWithScene, rogue.Id).State;
        }

        Assert.True(discoveredState.Exploration!.Doors["secret-door"].Discovered);
        var openSecret = ExplorationRules.OpenDoor(discoveredState, contentWithScene, "secret-door");
        Assert.True(openSecret.Success);
        var closedSecret = ExplorationRules.CloseDoor(openSecret.State, "secret-door");
        Assert.False(closedSecret.State.Exploration!.Doors["secret-door"].Open);
        var undiscoveredState = state with { Exploration = state.Exploration! with { Doors = new Dictionary<string, DoorRuntimeState> { ["secret-door"] = new DoorRuntimeState("secret-door") } } };
        Assert.False(ExplorationRules.OpenDoor(undiscoveredState, contentWithScene, "secret-door").Success);

        var disarmState = passive.State;
        for (ulong seed = 1; seed <= 30 && !disarmState.Exploration!.Traps["spike-trap"].Disarmed; seed++)
        {
            disarmState = ExplorationRules.DisarmTrap(disarmState with { Rng = RngState.Create(seed) }, contentWithScene, rogue.Id, "spike-trap").State;
        }

        Assert.True(disarmState.Exploration!.Traps["spike-trap"].Disarmed);
        var disarmedTrigger = ExplorationRules.TriggerTrap(disarmState, contentWithScene, "spike-trap", rogue.Id);
        Assert.Empty(disarmedTrigger.Events!);
        var triggered = ExplorationRules.TriggerTrap(passive.State, contentWithScene, "spike-trap", rogue.Id);
        Assert.Contains(triggered.Events!, e => e.Kind == "trap_triggered" && e.SubjectId == "spike-trap");
        Assert.True(triggered.State.Exploration!.Traps["spike-trap"].Triggered);

        var onceTriggered = ExplorationRules.TriggerTrap(triggered.State, contentWithScene, "poison-needle-trap");
        Assert.NotEmpty(onceTriggered.Events!);
        var secondOnce = ExplorationRules.TriggerTrap(onceTriggered.State, contentWithScene, "poison-needle-trap");
        Assert.Empty(secondOnce.Events!);
    }

    [Fact]
    public async Task ShortRest_SpendsHitDieRestoresResourcesAndInterruptsWithoutBenefits()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        fighter = fighter with { CurrentHp = 5 };
        var state = CreateState(fighter);
        var secondWindMax = ProgressionRules.GetFeatureResourceStates(fighter, content).Single(r => r.FeatureId == "second-wind-1").MaxUses;
        var used = fighter;
        for (var i = 0; i < secondWindMax; i++)
        {
            used = ProgressionRules.UseFeatureResource(used, content, "second-wind-1").Character;
        }

        state = CreateState(used);
        var started = ExplorationRules.StartRest(state, content, RestKind.ShortRest);
        Assert.True(started.Success, started.Error);
        var spent = ExplorationRules.SpendHitDie(started.State, content, used.Id);
        Assert.True(spent.Success, spent.Error);
        var healed = spent.State.Characters[used.Id];
        Assert.True(healed.CurrentHp > 5 && healed.CurrentHp <= healed.MaxHp);
        Assert.Equal(1, healed.Progression.HitDiceSpent["fighter"]);
        var secondSpend = ExplorationRules.SpendHitDie(spent.State, content, used.Id);
        Assert.False(secondSpend.Success);

        var earlyComplete = ExplorationRules.CompleteRest(spent.State, content);
        Assert.False(earlyComplete.Success);
        var advanced = ExplorationRules.AdvanceTime(spent.State, 3600);
        var completed = ExplorationRules.CompleteRest(advanced, content);
        Assert.True(completed.Success, completed.Error);
        Assert.Null(completed.State.Exploration?.ActiveRest);
        Assert.Equal(secondWindMax, ProgressionRules.GetFeatureResourceStates(completed.State.Characters[used.Id], content).Single(r => r.FeatureId == "second-wind-1").RemainingUses);

        var interrupted = ExplorationRules.StartRest(CreateState(used), content, RestKind.ShortRest);
        var interruptedResult = ExplorationRules.InterruptRest(interrupted.State, content, "combat");
        Assert.True(interruptedResult.Success);
        Assert.Null(interruptedResult.State.Exploration?.ActiveRest);
        Assert.Equal(0, ProgressionRules.GetFeatureResourceStates(interruptedResult.State.Characters[used.Id], content).Single(r => r.FeatureId == "second-wind-1").RemainingUses);
        Assert.False(ExplorationRules.StartRest(CreateState(used) with { ActiveCombat = new CombatState(Guid.NewGuid()) }, content, RestKind.ShortRest).Success);
    }

    [Fact]
    public async Task LongRest_RecoversHpHitDiceExhaustionSlotsFeaturesAndWaitsSixteenHours()
    {
        var content = await this.LoadContentAsync();
        var wizard = this.characterFixture.CreateLevelOne("wizard");
        var wizardList = SpellRules.GetSpellList(wizard, content, "wizard");
        var cantrips = wizardList.Where(s => s.Level == 0).Take(3).Select(s => s.Id).ToArray();
        var prepared = wizardList.Where(s => s.Level == 1).Take(4).Select(s => s.Id).ToArray();
        var spellbook = wizardList.Where(s => s.Level == 1).Take(6).Select(s => s.Id).ToArray();
        wizard = SpellRules.InitializeSpellcasting(wizard, content, "wizard", cantrips, prepared, spellbook);
        var slotOption = SpellRules.GetCastOptions(wizard, content, prepared[0]).Options.FirstOrDefault(o => o.Source.Kind == SpellCastSourceKind.SpellSlot);
        if (slotOption is not null)
        {
            wizard = SpellRules.CastSpell(wizard, content, prepared[0], slotOption.Source).Character;
        }

        wizard = wizard with
        {
            CurrentHp = 3,
            Exhaustion = 2,
            Progression = wizard.Progression with
            {
                HitDiceSpent = new Dictionary<string, int> { ["wizard"] = 1 },
            },
        };
        var state = CreateState(wizard);
        var started = ExplorationRules.StartRest(state, content, RestKind.LongRest);
        Assert.True(started.Success, started.Error);
        var interrupted = ExplorationRules.InterruptRest(ExplorationRules.AdvanceTime(started.State, 3600), content, "noise");
        Assert.True(interrupted.Success);
        var required = ExplorationRules.AdvanceTime(interrupted.State, 9 * 3600);
        var completed = ExplorationRules.CompleteRest(required, content);
        Assert.True(completed.Success, completed.Error);
        var rested = completed.State.Characters[wizard.Id];
        Assert.Equal(rested.MaxHp, rested.CurrentHp);
        Assert.Equal(1, rested.Exhaustion);
        Assert.Empty(rested.Progression.HitDiceSpent);
        Assert.Equal(2, rested.Spellcasting.SlotsRemaining[1]);
        Assert.NotNull(completed.State.Exploration?.LastLongRestCompletedSeconds);

        var tooSoon = ExplorationRules.StartRest(completed.State, content, RestKind.LongRest);
        Assert.False(tooSoon.Success);
        var afterWait = ExplorationRules.AdvanceTime(completed.State, 16 * 3600);
        Assert.True(ExplorationRules.StartRest(afterWait, content, RestKind.LongRest).Success);
    }

    [Fact]
    public void PartyStatusHelpers_DetectDefeatedIncapacitatedAndLongRestCooldown()
    {
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var wizard = this.characterFixture.CreateLevelOne("wizard");
        var state = CreateState(fighter, wizard);
        Assert.False(ExplorationRules.IsPartyDefeated(state));
        Assert.False(ExplorationRules.IsPartyAllIncapacitated(state));
        Assert.Null(ExplorationRules.GetNextLongRestAvailableSeconds(state));

        var stableCharacters = new Dictionary<Guid, Character>
        {
            [fighter.Id] = fighter with { CurrentHp = 0 },
            [wizard.Id] = wizard with { CurrentHp = 0 },
        };
        var allStable = state with { Characters = stableCharacters };
        Assert.False(ExplorationRules.IsPartyDefeated(allStable));
        Assert.True(ExplorationRules.IsPartyAllIncapacitated(allStable));

        var deadCharacters = new Dictionary<Guid, Character>
        {
            [fighter.Id] = fighter with { CurrentHp = 0, IsDead = true },
            [wizard.Id] = wizard with { CurrentHp = 0, IsDead = true },
        };
        var defeated = state with { Characters = deadCharacters };
        Assert.True(ExplorationRules.IsPartyDefeated(defeated));
        Assert.True(ExplorationRules.IsPartyAllIncapacitated(defeated));

        var cooldownState = state with
        {
            Exploration = new ExplorationState { LastLongRestCompletedSeconds = 120 },
        };
        Assert.Equal(120 + (16 * 3600), ExplorationRules.GetNextLongRestAvailableSeconds(cooldownState));
        Assert.Equal(3600, ExplorationRules.ShortRestSeconds);
        Assert.Equal(8 * 3600, ExplorationRules.LongRestSeconds);
        Assert.Equal(16 * 3600, ExplorationRules.LongRestWaitSeconds);
    }

    [Fact]
    public async Task Encounters_AreWeightedDeterministicAndTimeGated()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateState(fighter);
        var first = ExplorationRules.RollEncounter(state, content, "goblin-warrens");
        var second = ExplorationRules.RollEncounter(state, content, "goblin-warrens");
        Assert.True(first.Success, first.Error);
        Assert.NotNull(first.Groups);
        Assert.Single(first.Groups!);
        var group = first.Groups![0];
        Assert.Contains(group.MonsterId, content.Monsters.Keys);
        Assert.InRange(group.Count, 1, 4);
        Assert.Equal(first.State.Rng, second.State.Rng);
        Assert.Equal(first.Groups![0], second.Groups![0]);
        Assert.True(first.State.Rng.Counter > state.Rng.Counter);

        var notDue = ExplorationRules.CheckEncounter(state, content, "goblin-warrens", 3600, 100);
        Assert.True(notDue.Success);
        var checkedState = notDue.State;
        Assert.Contains(notDue.Events!, e => e.Kind == "encounter_not_due" || e.Kind == "encounter_rolled");
        var immediateAgain = ExplorationRules.CheckEncounter(checkedState, content, "goblin-warrens", 3600, 100);
        Assert.Contains(immediateAgain.Events!, e => e.Kind == "encounter_not_due");
        var later = ExplorationRules.AdvanceTime(checkedState, 3600);
        var zeroChance = ExplorationRules.CheckEncounter(later, content, "goblin-warrens", 3600, 0);
        Assert.Contains(zeroChance.Events!, e => e.Kind == "encounter_not_triggered");
        var triggered = ExplorationRules.CheckEncounter(later, content, "goblin-warrens", 3600, 100);
        Assert.Contains(triggered.Events!, e => e.Kind == "encounter_rolled");
    }

    [Fact]
    public async Task Hazards_ApplyFallingDamageAndSavesExhaustion()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        fighter = fighter with { AbilityScores = new AbilityScores(16, 14, 16, 10, 10, 10) };

        var shortFall = ExplorationRules.ApplyFalling(fighter, 5, RngState.Create(1));
        Assert.Equal(0, shortFall.Damage);
        var fall = ExplorationRules.ApplyFalling(fighter, 25, RngState.Create(42));
        Assert.InRange(fall.Damage, 2, 12);
        Assert.Equal(2UL, fall.Rng.Counter);
        Assert.Contains("prone", fall.Effects);
        Assert.Equal(fighter.CurrentHp - fall.Damage, fall.Character.CurrentHp);
        var hugeFall = ExplorationRules.ApplyFalling(fighter, 1000, RngState.Create(42));
        Assert.Equal(20UL, hugeFall.Rng.Counter);
        Assert.InRange(hugeFall.Damage, 20, 120);

        var burning = ExplorationRules.ApplyHazard(fighter, content, "burning", RngState.Create(5));
        Assert.Null(burning.SaveSucceeded);
        Assert.InRange(burning.Damage, 1, 4);
        Assert.Equal(1UL, burning.Rng.Counter);

        HazardApplicationResult? dehydrationFailure = null;
        HazardApplicationResult? dehydrationSuccess = null;
        for (ulong seed = 1; seed <= 60 && (dehydrationFailure is null || dehydrationSuccess is null); seed++)
        {
            var result = ExplorationRules.ApplyHazard(fighter, content, "dehydration", RngState.Create(seed));
            if (result.SaveSucceeded == false)
            {
                dehydrationFailure = result;
                Assert.Equal(1, result.ExhaustionAdded);
                Assert.Equal(fighter.Exhaustion + 1, result.Character.Exhaustion);
            }
            else if (result.SaveSucceeded == true)
            {
                dehydrationSuccess = result;
                Assert.Equal(0, result.ExhaustionAdded);
            }
        }

        Assert.NotNull(dehydrationFailure);
        Assert.NotNull(dehydrationSuccess);
        Assert.Throws<InvalidOperationException>(() => ExplorationRules.ApplyHazard(fighter, content, "unknown-hazard", RngState.Create(1)));
    }

    [Fact]
    public async Task CloseDoor_ValidatesOpenStateOccupancyDiscoveryAndAllowsReopen()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateState(fighter);
        var scene = content.Scenes["collapsed-watchtower"];
        var door = scene.Doors.Single(candidate => candidate.Id == "entry-door");
        var adjacent = new GridPosition(door.X - 1, door.Y, door.Z);
        var entered = ExplorationRules.EnterScene(
            state,
            content,
            scene.Id,
            new Dictionary<Guid, GridPosition> { [fighter.Id] = adjacent });
        Assert.True(entered.Success, entered.Error);

        var closedBeforeOpen = ExplorationRules.CloseDoor(entered.State, content, door.Id);
        Assert.False(closedBeforeOpen.Success);
        Assert.Contains("already closed", closedBeforeOpen.Error, StringComparison.OrdinalIgnoreCase);

        var unlocked = ExplorationRules.UnlockDoor(entered.State, content, door.Id);
        Assert.True(unlocked.Success, unlocked.Error);
        var opened = ExplorationRules.OpenDoor(unlocked.State, content, door.Id);
        Assert.True(opened.Success, opened.Error);
        var openedAgain = ExplorationRules.OpenDoor(opened.State, content, door.Id);
        Assert.False(openedAgain.Success);
        Assert.Contains("already open", openedAgain.Error, StringComparison.OrdinalIgnoreCase);

        var onDoor = opened.State with
        {
            Exploration = opened.State.Exploration! with
            {
                Positions = new Dictionary<Guid, GridPosition>
                {
                    [fighter.Id] = new GridPosition(door.X, door.Y, door.Z),
                },
            },
        };
        var blocked = ExplorationRules.CloseDoor(onDoor, content, door.Id);
        Assert.False(blocked.Success);
        Assert.Contains("doorway", blocked.Error, StringComparison.OrdinalIgnoreCase);

        var clear = opened.State with
        {
            Exploration = opened.State.Exploration! with
            {
                Positions = new Dictionary<Guid, GridPosition> { [fighter.Id] = adjacent },
            },
        };
        var closed = ExplorationRules.CloseDoor(clear, content, door.Id);
        Assert.True(closed.Success, closed.Error);
        Assert.False(closed.State.Exploration!.Doors[door.Id].Open);
        Assert.Contains(closed.Events!, ev => ev.Kind == "door_closed" && ev.SubjectId == door.Id);

        var closedAgain = ExplorationRules.CloseDoor(closed.State, content, door.Id);
        Assert.False(closedAgain.Success);
        Assert.Contains("already closed", closedAgain.Error, StringComparison.OrdinalIgnoreCase);

        var reopened = ExplorationRules.OpenDoor(closed.State, content, door.Id);
        Assert.True(reopened.Success, reopened.Error);
        Assert.True(reopened.State.Exploration!.Doors[door.Id].Open);
    }

    [Fact]
    public async Task LongRest_ClearsHydratedAndNourishedSustenanceEffects()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        fighter = fighter with
        {
            CurrentHp = Math.Max(1, fighter.CurrentHp - 1),
            ActiveEffects = new[]
            {
                new ActiveEffect
                {
                    Id = "hydrated",
                    SourceId = "waterskin",
                    ConditionId = "hydrated",
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.Hours, 8, DurationBoundary.ExplorationClock),
                },
                new ActiveEffect
                {
                    Id = "nourished",
                    SourceId = "rations",
                    ConditionId = "nourished",
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.Hours, 16, DurationBoundary.ExplorationClock),
                },
                new ActiveEffect
                {
                    Id = "other",
                    SourceId = "test",
                    ConditionId = "poisoned",
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.Hours, 1, DurationBoundary.ExplorationClock),
                },
            },
        };
        var state = CreateState(fighter);
        var started = ExplorationRules.StartRest(state, content, RestKind.LongRest);
        Assert.True(started.Success, started.Error);
        var advanced = ExplorationRules.AdvanceTime(started.State, ExplorationRules.LongRestSeconds);
        var completed = ExplorationRules.CompleteRest(advanced, content);
        Assert.True(completed.Success, completed.Error);
        var updated = completed.State.Characters[fighter.Id];
        Assert.DoesNotContain(updated.ActiveEffects, effect => effect.Id is "hydrated" or "nourished");
        Assert.Contains(updated.ActiveEffects, effect => effect.Id == "other");
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool TravelTime_IsMonotonicWithDistanceAndFasterPacesAreQuicker(int rawMiles)
    {
        var miles = (Math.Abs((long)rawMiles) % 500) / 10.0;
        var fast = ExplorationRules.CalculateTravelSeconds(TravelPace.Fast, miles);
        var normal = ExplorationRules.CalculateTravelSeconds(TravelPace.Normal, miles);
        var slow = ExplorationRules.CalculateTravelSeconds(TravelPace.Slow, miles);
        var farther = ExplorationRules.CalculateTravelSeconds(TravelPace.Normal, miles + 1);
        return fast <= normal && normal <= slow && normal <= farther;
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool FallingDamage_IsBoundedByDiceCountAndConsumesRngDraws(int rawFeet, int rawSeed)
    {
        var feet = (int)(Math.Abs((long)rawFeet) % 1000);
        var seed = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var character = this.characterFixture.CreateLevelOne("fighter") with { CurrentHp = 1000, MaxHp = 1000 };
        var result = ExplorationRules.ApplyFalling(character, feet, seed);
        var dice = Math.Min(20, feet / 10);
        return result.Rng.Counter == seed.Counter + (ulong)dice
            && result.Damage >= 0
            && result.Damage <= dice * 6
            && result.Character.CurrentHp == Math.Max(0, character.CurrentHp - result.Damage);
    }
}

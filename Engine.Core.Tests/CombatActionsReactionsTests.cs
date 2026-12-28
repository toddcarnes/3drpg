namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

public sealed class CombatActionsReactionsTests
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var fixture = new TestContentFixture();
        return new JsonContentLoader(fixture.ContentRoot).LoadAsync().GetAwaiter().GetResult();
    });

    private readonly TestCharacterFixture characterFixture = new();

    private static GameContent Content => LazyContent.Value;

    private static GameState CreateGameState(Character character)
    {
        var member = new PartyMember(character.Id, character.OwnerId);
        var exploration = new ExplorationState
        {
            SceneId = "test-scene",
            Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 0) },
        };
        return new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [character.Id] = character },
            GameClock.Zero,
            RngState.Create(42),
            CurrentSceneId: "test-scene",
            Exploration: exploration);
    }

    private static CombatState CreateCombat(
        GameContent content,
        GameState state,
        Character player,
        GridPosition playerPosition,
        string monsterId,
        GridPosition monsterPosition,
        out Guid monsterEntryId,
        bool playerFirst = true,
        int monsterHp = 100,
        int monsterReactions = 1)
    {
        var start = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn(monsterId, monsterPosition, HpOverride: monsterHp) });
        Assert.True(start.Success, start.Error);
        var combat = start.Combat;
        monsterEntryId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        combat = combat.WithCombatant(combat.Combatants[player.Id] with { Position = playerPosition });
        var order = playerFirst ? new[] { player.Id, monsterEntryId } : new[] { monsterEntryId, player.Id };
        var allowances = new Dictionary<Guid, CombatantAllowances>
        {
            [order[0]] = CombatantAllowances.ForTurn(30),
            [order[1]] = CombatantAllowances.None with { Reactions = monsterReactions },
        };
        return combat with
        {
            InitiativeOrder = order,
            CurrentTurnIndex = 0,
            Allowances = allowances,
            Phase = CombatPhase.Active,
        };
    }

    private static Character CreateWizard(GameContent content, int level = 1, string[]? preparedOverride = null)
    {
        var wizard = new TestCharacterFixture().CreateCharacter("wizard", level);
        var list = SpellRules.GetSpellList(wizard, content, "wizard");
        var cantrips = list.Where(spell => spell.Level == 0).Take(3).Select(spell => spell.Id).ToArray();
        var prepared = preparedOverride ?? new[] { "magic-missile", "shield", "detect-magic", "charm-person" };
        var spellbook = prepared
            .Concat(list.Where(spell => spell.Level == 1).Select(spell => spell.Id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        wizard = wizard with { Inventory = InventoryRules.AddItem(wizard.Inventory, content.Items, "component-pouch").Inventory };
        return SpellRules.InitializeSpellcasting(wizard, content, "wizard", cantrips, prepared, spellbook);
    }

    private static SceneDefinition CreateScene(
        string? trapId = null,
        bool doorLocked = false,
        IReadOnlyList<SceneDoor>? doors = null)
    {
        var rows = Enumerable.Repeat("..........", 10).ToArray();
        var layer = new SceneElevationLayer(0, 0, 10, rows);
        return new SceneDefinition(
            "test-scene",
            "Test Scene",
            "Test scene",
            10,
            10,
            new[] { layer },
            new Dictionary<string, string>(),
            Array.Empty<SceneLight>(),
            doors ?? Array.Empty<SceneDoor>(),
            trapId is null ? Array.Empty<string>() : new[] { trapId },
            null,
            Array.Empty<SceneTrigger>(),
            trapId is null ? null : new[] { new SceneTrapPlacement(trapId, 1, 1) },
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
            });
    }

    [Fact]
    public async Task Move_LeavingReach_OpensOpportunityAttackWindowAndResumesMove()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var goblinId);

        var move = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(0, 2)),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(move.Success, move.Error);
        Assert.Equal(CombatPhase.AwaitingReaction, move.State.Phase);
        var pending = Assert.IsType<PendingReaction>(move.State.TopPendingReaction);
        Assert.Equal(PendingReactionKind.OpportunityAttack, pending.Kind);
        Assert.Equal(goblinId, pending.ReactorId);
        Assert.Equal(new GridPosition(0, 0), move.State.Combatants[fighter.Id].Position);
        Assert.Equal(30, move.State.Allowances[fighter.Id].MovementFeet);

        var accepted = CombatRules.Apply(
            move.State,
            new CombatAction(CombatActionKind.ReactionResponse, goblinId, PendingReactionId: pending.Id, AcceptReaction: true),
            new CombatContext(content),
            move.Rng);
        Assert.True(accepted.Success, accepted.Error);
        Assert.Equal(CombatPhase.Active, accepted.State.Phase);
        Assert.Equal(new GridPosition(0, 2), accepted.State.Combatants[fighter.Id].Position);
        Assert.Equal(20, accepted.State.Allowances[fighter.Id].MovementFeet);
        Assert.Equal(0, accepted.State.Allowances[goblinId].Reactions);
        Assert.Contains(accepted.Events!, ev => ev.Kind == "reaction_used");
        Assert.Contains(accepted.Events!, ev => ev.Kind == "attack_roll");
        Assert.Contains(accepted.Events!, ev => ev.Kind == "moved");

        var passedMove = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(0, 2)),
            new CombatContext(content),
            RngState.Create(2));
        var passPending = passedMove.State.TopPendingReaction!;
        var passed = CombatRules.Apply(
            passedMove.State,
            new CombatAction(CombatActionKind.ReactionResponse, goblinId, PendingReactionId: passPending.Id, AcceptReaction: false),
            new CombatContext(content),
            passedMove.Rng);
        Assert.True(passed.Success, passed.Error);
        Assert.Equal(new GridPosition(0, 2), passed.State.Combatants[fighter.Id].Position);
        Assert.Equal(1, passed.State.Allowances[goblinId].Reactions);
        Assert.Contains(passed.Events!, ev => ev.Kind == "reaction_passed");
    }

    [Fact]
    public async Task Move_DisengagedOrInvisibleMover_DoesNotProvokeOpportunityAttack()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out _);

        var disengage = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Disengage, fighter.Id), new CombatContext(content), RngState.Create(1));
        Assert.True(disengage.Success, disengage.Error);
        var disengagedMove = CombatRules.Apply(
            disengage.State,
            new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(0, 2)),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(disengagedMove.Success, disengagedMove.Error);
        Assert.Equal(CombatPhase.Active, disengagedMove.State.Phase);
        Assert.Equal(new GridPosition(0, 2), disengagedMove.State.Combatants[fighter.Id].Position);

        var invisibleCombat = combat.WithCombatant(combat.Combatants[fighter.Id] with
        {
            ActiveEffects = new[] { new ActiveEffect { Id = "invisible", SourceId = "test", ConditionId = "invisible" } },
        });
        var invisibleMove = CombatRules.Apply(
            invisibleCombat,
            new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(0, 2)),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(invisibleMove.Success, invisibleMove.Error);
        Assert.Equal(CombatPhase.Active, invisibleMove.State.Phase);
        Assert.Equal(new GridPosition(0, 2), invisibleMove.State.Combatants[fighter.Id].Position);
    }

    [Fact]
    public async Task Ready_TriggersOnEnteredRange_ExpiresAtStartOfTurn_AndDefaultsTargetToTriggerSubject()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(2, 0), out var goblinId);

        var trigger = new TriggerSpec(CombatTriggerKind.EnteredRange, CombatTriggerSubject.Hostile, RangeFeet: 5);
        var payload = new ReadiedPayload(CombatActionKind.Attack);
        var ready = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.Ready, fighter.Id, Trigger: trigger, ReadiedPayload: payload),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(ready.Success, ready.Error);
        Assert.NotNull(ready.State.Combatants[fighter.Id].ReadiedAction);
        Assert.Equal(0, ready.State.Allowances[fighter.Id].Actions);

        var endTurn = CombatRules.Apply(ready.State, new CombatAction(CombatActionKind.EndTurn, fighter.Id), new CombatContext(content), RngState.Create(1));
        Assert.True(endTurn.Success, endTurn.Error);
        Assert.Equal(goblinId, endTurn.State.CurrentActorId);

        var goblinMove = CombatRules.Apply(
            endTurn.State,
            new CombatAction(CombatActionKind.Move, goblinId, Destination: new GridPosition(1, 0)),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(goblinMove.Success, goblinMove.Error);
        Assert.Equal(CombatPhase.AwaitingReaction, goblinMove.State.Phase);
        var pending = goblinMove.State.TopPendingReaction!;
        Assert.Equal(PendingReactionKind.ReadiedAction, pending.Kind);
        Assert.Equal(fighter.Id, pending.ReactorId);

        var accepted = CombatRules.Apply(
            goblinMove.State,
            new CombatAction(CombatActionKind.ReactionResponse, fighter.Id, PendingReactionId: pending.Id, AcceptReaction: true),
            new CombatContext(content),
            goblinMove.Rng);
        Assert.True(accepted.Success, accepted.Error);
        Assert.Equal(0, accepted.State.Allowances[fighter.Id].Reactions);
        Assert.Null(accepted.State.Combatants[fighter.Id].ReadiedAction);
        Assert.Contains(accepted.Events!, ev => ev.Kind == "attack_roll");

        var expiryCombat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(2, 0), out var expiryGoblinId);
        var neverTrigger = new TriggerSpec(CombatTriggerKind.LeftRange, CombatTriggerSubject.Hostile, RangeFeet: 5);
        var readyForExpiry = CombatRules.Apply(
            expiryCombat,
            new CombatAction(CombatActionKind.Ready, fighter.Id, Trigger: neverTrigger, ReadiedPayload: new ReadiedPayload(CombatActionKind.Attack)),
            new CombatContext(content),
            RngState.Create(1));
        var endFirst = CombatRules.Apply(readyForExpiry.State, new CombatAction(CombatActionKind.EndTurn, fighter.Id), new CombatContext(content), RngState.Create(1));
        var endSecond = CombatRules.Apply(endFirst.State, new CombatAction(CombatActionKind.EndTurn, expiryGoblinId), new CombatContext(content), RngState.Create(1));
        Assert.True(endSecond.Success, endSecond.Error);
        Assert.Equal(fighter.Id, endSecond.State.CurrentActorId);
        Assert.Null(endSecond.State.Combatants[fighter.Id].ReadiedAction);
        Assert.Contains(endSecond.Events!, ev => ev.Kind == "readied_action_expired");
    }

    [Fact]
    public async Task ReadySpell_ConsumesSlotAndConcentration_ReleasesOnTrigger()
    {
        var content = Content;
        var wizard = CreateWizard(content);
        var state = CreateGameState(wizard);
        var combat = CreateCombat(content, state, wizard, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var goblinId);
        var slotsBefore = combat.Combatants[wizard.Id].Character!.Spellcasting.SlotsRemaining.GetValueOrDefault(1);
        Assert.True(slotsBefore > 0);

        var trigger = new TriggerSpec(CombatTriggerKind.TurnStarted, CombatTriggerSubject.Hostile);
        var payload = new ReadiedPayload(CombatActionKind.CastSpell, SpellId: "magic-missile");
        var ready = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.Ready, wizard.Id, Trigger: trigger, ReadiedPayload: payload),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(ready.Success, ready.Error);
        var afterReady = ready.State.Combatants[wizard.Id];
        Assert.NotNull(afterReady.ReadiedAction);
        Assert.Equal(slotsBefore - 1, afterReady.Character!.Spellcasting.SlotsRemaining.GetValueOrDefault(1));
        Assert.Equal("magic-missile", afterReady.Character.Spellcasting.ActiveConcentrationSpellId);

        var endTurn = CombatRules.Apply(ready.State, new CombatAction(CombatActionKind.EndTurn, wizard.Id), new CombatContext(content), RngState.Create(1));
        Assert.True(endTurn.Success, endTurn.Error);
        Assert.Equal(CombatPhase.AwaitingReaction, endTurn.State.Phase);
        var pending = endTurn.State.TopPendingReaction!;
        Assert.Equal(PendingReactionKind.ReadiedAction, pending.Kind);
        Assert.Equal(wizard.Id, pending.ReactorId);

        var released = CombatRules.Apply(
            endTurn.State,
            new CombatAction(CombatActionKind.ReactionResponse, wizard.Id, PendingReactionId: pending.Id, AcceptReaction: true),
            new CombatContext(content),
            endTurn.Rng);
        Assert.True(released.Success, released.Error);
        Assert.Equal(slotsBefore - 1, released.State.Combatants[wizard.Id].Character!.Spellcasting.SlotsRemaining.GetValueOrDefault(1));
        Assert.Null(released.State.Combatants[wizard.Id].Character!.Spellcasting.ActiveConcentrationSpellId);
        Assert.Contains(released.Events!, ev => ev.Kind == "spell_cast" && ev.Message == "magic-missile");
        Assert.True(released.State.Combatants[goblinId].Hp < 100);
    }

    [Fact]
    public async Task AreaAndMultiTargetSpells_AffectAllAreaCombatantsAndEnforceTargetCaps()
    {
        var content = Content;
        var wizard = CreateWizard(content, level: 5, preparedOverride: new[] { "fireball", "animate-dead", "magic-missile" });
        wizard = wizard with
        {
            Spellcasting = wizard.Spellcasting with
            {
                SlotsRemaining = new Dictionary<int, int> { [1] = 2, [2] = 1, [3] = 2 },
            },
        };
        var state = CreateGameState(wizard);
        var start = CombatRules.StartCombat(
            state,
            content,
            new[]
            {
                new MonsterSpawn("goblin-warrior", new GridPosition(6, 0), HpOverride: 100),
                new MonsterSpawn("goblin-warrior", new GridPosition(7, 0), HpOverride: 100),
            });
        Assert.True(start.Success, start.Error);
        var combat = start.Combat;
        var goblins = combat.Combatants.Values.Where(c => !c.IsPlayerCharacter).ToArray();
        var allyId = Guid.NewGuid();
        var ally = new CombatantState
        {
            Id = allyId,
            Name = "Ally",
            Team = "party",
            IsPlayerCharacter = true,
            Hp = 20,
            MaxHp = 20,
            ArmorClass = 12,
            Position = new GridPosition(6, 1),
        };
        combat = combat.WithCombatant(combat.Combatants[wizard.Id] with { Position = new GridPosition(0, 0) })
            .WithCombatant(ally) with
        {
            InitiativeOrder = new[] { wizard.Id, goblins[0].Id, goblins[1].Id, allyId },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [wizard.Id] = CombatantAllowances.ForTurn(30),
                [goblins[0].Id] = CombatantAllowances.None with { Reactions = 1 },
                [goblins[1].Id] = CombatantAllowances.None with { Reactions = 1 },
                [allyId] = CombatantAllowances.None with { Reactions = 1 },
            },
        };

        var fireball = CombatRules.Apply(
            combat,
            new CombatAction(
                CombatActionKind.CastSpell,
                wizard.Id,
                SpellId: "fireball",
                SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 3),
                Origin: new GridPosition(6, 0)),
            new CombatContext(content),
            RngState.Create(7));
        Assert.True(fireball.Success, fireball.Error);
        var fireballDamageTargets = fireball.Events!.Where(ev => ev.Kind == "damage").Select(ev => ev.TargetId).ToArray();
        Assert.Contains(goblins[0].Id, fireballDamageTargets);
        Assert.Contains(goblins[1].Id, fireballDamageTargets);
        Assert.Contains(allyId, fireballDamageTargets);
        Assert.DoesNotContain(wizard.Id, fireballDamageTargets);
        Assert.True(fireball.State.Combatants[goblins[0].Id].Hp < 100);
        Assert.True(fireball.State.Combatants[goblins[1].Id].Hp < 100);
        Assert.True(fireball.State.Combatants[allyId].Hp < 20);
        Assert.Equal(1, fireball.State.Combatants[wizard.Id].Character!.Spellcasting.SlotsRemaining.GetValueOrDefault(3));

        var multiCombat = combat
            .WithCombatant(combat.Combatants[goblins[0].Id] with { Position = new GridPosition(2, 0) })
            .WithCombatant(combat.Combatants[goblins[1].Id] with { Position = new GridPosition(0, 2) })
            .WithCombatant(combat.Combatants[allyId] with { Position = new GridPosition(1, 0) }) with
        {
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [wizard.Id] = CombatantAllowances.ForTurn(30),
                [goblins[0].Id] = CombatantAllowances.None with { Reactions = 1 },
                [goblins[1].Id] = CombatantAllowances.None with { Reactions = 1 },
                [allyId] = CombatantAllowances.None with { Reactions = 1 },
            },
        };
        var multiTarget = CombatRules.Apply(
            multiCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                wizard.Id,
                SpellId: "animate-dead",
                SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 3),
                TargetIds: new[] { wizard.Id, allyId }),
            new CombatContext(content),
            RngState.Create(3));
        Assert.True(multiTarget.Success, multiTarget.Error);
        Assert.Equal(2, multiTarget.Events!.Count(ev => ev.Kind == "spell_effect"));
        Assert.Equal(1, multiTarget.State.Combatants[wizard.Id].Character!.Spellcasting.SlotsRemaining.GetValueOrDefault(3));

        var capped = CombatRules.Apply(
            multiCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                wizard.Id,
                SpellId: "animate-dead",
                SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 3),
                TargetIds: new[] { wizard.Id, allyId, goblins[0].Id, goblins[1].Id }),
            new CombatContext(content),
            RngState.Create(3));
        Assert.False(capped.Success);
        Assert.Contains("at most 3", capped.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task SearchStudyUtilize_EmitStructuredOutcomesAndConsumeCorrectAllowances()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var goblinId);
        var scene = CreateScene(trapId: "spike-trap", doors: new[] { new SceneDoor("test-door", 1, 0) });
        var exploration = new ExplorationState
        {
            SceneId = "test-scene",
            Positions = new Dictionary<Guid, GridPosition> { [fighter.Id] = new GridPosition(0, 0) },
            Doors = new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase)
            {
                ["test-door"] = new DoorRuntimeState("test-door", Open: false, Unlocked: true),
            },
        };
        var context = new CombatContext(content, scene, exploration, Array.Empty<GroundLoot>());

        CombatResult? searchSuccess = null;
        for (ulong seed = 1; seed <= 60 && searchSuccess is null; seed++)
        {
            var attempt = CombatRules.Apply(
                combat,
                new CombatAction(CombatActionKind.Search, fighter.Id, SkillId: "perception"),
                context,
                RngState.Create(seed));
            if (attempt.Success && attempt.Events!.Any(ev => ev.Kind == "trap_detected"))
            {
                searchSuccess = attempt;
            }
        }

        Assert.NotNull(searchSuccess);
        Assert.Equal(0, searchSuccess!.State.Allowances[fighter.Id].Actions);
        Assert.Contains(searchSuccess.Events!, ev => ev.Kind == "skill_check");

        CombatResult? studySuccess = null;
        for (ulong seed = 1; seed <= 80 && studySuccess is null; seed++)
        {
            var attempt = CombatRules.Apply(
                combat,
                new CombatAction(CombatActionKind.Study, fighter.Id, TargetId: goblinId, SkillId: "investigation"),
                new CombatContext(content),
                RngState.Create(seed));
            if (attempt.Success && attempt.Events!.Any(ev => ev.Kind == "studied" && ev.Message != "failure"))
            {
                studySuccess = attempt;
            }
        }

        Assert.NotNull(studySuccess);
        Assert.Equal(0, studySuccess!.State.Allowances[fighter.Id].Actions);
        Assert.Contains(studySuccess.Events!, ev => ev.Kind == "studied" && !string.IsNullOrWhiteSpace(ev.Message));

        var utilizeOpen = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.Utilize, fighter.Id, ActionName: "open", ObjectId: "door:test-door"),
            context,
            RngState.Create(1));
        Assert.True(utilizeOpen.Success, utilizeOpen.Error);
        Assert.Contains(utilizeOpen.Events!, ev => ev.Kind == "door_opened" && ev.Message == "test-door");
        Assert.Equal(1, utilizeOpen.State.Allowances[fighter.Id].Actions);
        Assert.False(utilizeOpen.State.Allowances[fighter.Id].FreeObjectInteraction);

        var openDoorExploration = exploration with
        {
            Doors = new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase)
            {
                ["test-door"] = new DoorRuntimeState("test-door", Open: true, Unlocked: true),
            },
        };
        var blockedClose = CombatRules.Apply(
            utilizeOpen.State,
            new CombatAction(CombatActionKind.Utilize, fighter.Id, ActionName: "close", ObjectId: "door:test-door"),
            context with { Exploration = openDoorExploration },
            RngState.Create(1));
        Assert.False(blockedClose.Success);
        Assert.Contains("doorway", blockedClose.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var clearDoorwayState = utilizeOpen.State.WithCombatant(
            utilizeOpen.State.Combatants[goblinId] with { Position = new GridPosition(2, 0) });
        var utilizeClose = CombatRules.Apply(
            clearDoorwayState,
            new CombatAction(CombatActionKind.Utilize, fighter.Id, ActionName: "close", ObjectId: "door:test-door"),
            context with { Exploration = openDoorExploration },
            RngState.Create(1));
        Assert.True(utilizeClose.Success, utilizeClose.Error);
        Assert.Contains(utilizeClose.Events!, ev => ev.Kind == "door_closed" && ev.Message == "test-door");
        Assert.Equal(0, utilizeClose.State.Allowances[fighter.Id].Actions);
    }

    [Fact]
    public async Task SaveCodecV8_RoundTripsReadiedActionAndPendingReactionStack()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var goblinId);
        var trigger = new TriggerSpec(CombatTriggerKind.EnteredRange, CombatTriggerSubject.Hostile, RangeFeet: 5);
        var readied = new ReadiedAction(
            trigger,
            new ReadiedPayload(CombatActionKind.Attack, TargetId: goblinId),
            EffectiveSlotLevel: null);
        var frame = new PendingReaction(
            Guid.NewGuid(),
            PendingReactionKind.OpportunityAttack,
            "Opportunity attack against Fighter",
            fighter.Id,
            goblinId,
            Array.Empty<Guid>(),
            new SuspendedCombatStep(SuspendedStepKind.CompleteMove, fighter.Id, Destination: new GridPosition(0, 2), CostFeet: 10));
        combat = combat.WithCombatant(combat.Combatants[fighter.Id] with { ReadiedAction = readied }) with
        {
            Phase = CombatPhase.AwaitingReaction,
            PendingReactions = new[] { frame },
        };
        var savedState = state with { ActiveCombat = combat };
        var bytes = SaveCodec.Serialize(savedState);
        var decoded = SaveCodec.Decode(bytes);
        Assert.Equal(11, decoded.Envelope.SchemaVersion);
        var restoredCombat = decoded.State.ActiveCombat!;
        Assert.Equal(CombatPhase.AwaitingReaction, restoredCombat.Phase);
        var restoredReadied = restoredCombat.Combatants[fighter.Id].ReadiedAction!;
        Assert.Equal(CombatTriggerKind.EnteredRange, restoredReadied.Trigger.Kind);
        Assert.Equal(5, restoredReadied.Trigger.RangeFeet);
        Assert.Equal(CombatActionKind.Attack, restoredReadied.Payload.Kind);
        Assert.Equal(goblinId, restoredReadied.Payload.TargetId);
        var restoredFrame = Assert.Single(restoredCombat.PendingReactions);
        Assert.Equal(frame.Id, restoredFrame.Id);
        Assert.Equal(PendingReactionKind.OpportunityAttack, restoredFrame.Kind);
        Assert.Equal(goblinId, restoredFrame.ReactorId);
        Assert.NotNull(restoredFrame.SuspendedStep);
        Assert.Equal(SuspendedStepKind.CompleteMove, restoredFrame.SuspendedStep!.Kind);
        Assert.Equal(new GridPosition(0, 2), restoredFrame.SuspendedStep.Destination);
        await Task.CompletedTask;
    }
}

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class CombatRulesTests
{
    private static readonly Lazy<GameContent> LazyContent = new(() =>
    {
        var fixture = new TestContentFixture();
        return new JsonContentLoader(fixture.ContentRoot).LoadAsync().GetAwaiter().GetResult();
    });

    private readonly TestCharacterFixture characterFixture = new();

    private static GameContent Content => LazyContent.Value;

    private static GameState CreateGameState(Character character, GridPosition? position = null)
    {
        var member = new PartyMember(character.Id, character.OwnerId);
        var positions = new Dictionary<Guid, GridPosition>();
        if (position is not null)
        {
            positions[character.Id] = position.Value;
        }

        var exploration = new ExplorationState { SceneId = null, Positions = positions };
        return new GameState(Guid.NewGuid(), new Party(new[] { member }, new[] { member }), new Dictionary<Guid, Character> { [character.Id] = character }, GameClock.Zero, RngState.Create(42), Exploration: exploration);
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
        int monsterHp = 100)
    {
        var start = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn(monsterId, monsterPosition, HpOverride: monsterHp) });
        Assert.True(start.Success, start.Error);
        var combat = start.Combat;
        monsterEntryId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        combat = combat.WithCombatant(combat.Combatants[player.Id] with { Position = playerPosition });
        var order = playerFirst ? new[] { player.Id, monsterEntryId } : new[] { monsterEntryId, player.Id };
        var firstSpeed = order[0] == player.Id ? combat.Combatants[player.Id].Speed : combat.Combatants[monsterEntryId].Speed;
        var allowances = new Dictionary<Guid, CombatantAllowances>
        {
            [order[0]] = CombatantAllowances.ForTurn(firstSpeed),
            [order[1]] = CombatantAllowances.None,
        };
        return combat with
        {
            InitiativeOrder = order,
            CurrentTurnIndex = 0,
            Allowances = allowances,
            Phase = CombatPhase.Active,
        };
    }

    private static Character CreateInitializedWizard(GameContent content)
    {
        var fixture = new TestCharacterFixture();
        var wizard = fixture.CreateLevelOne("wizard");
        var list = SpellRules.GetSpellList(wizard, content, "wizard");
        var cantrips = list.Where(s => s.Level == 0).Take(3).Select(s => s.Id).ToArray();
        var prepared = new[] { "magic-missile", "shield", "detect-magic", "charm-person" };
        var spellbook = prepared.Concat(list.Where(s => s.Level == 1).Select(s => s.Id).Where(id => !prepared.Contains(id)).Take(2)).ToArray();
        return SpellRules.InitializeSpellcasting(wizard, content, "wizard", cantrips, prepared, spellbook);
    }

    [Fact]
    public async Task StartCombat_RollsDeterministicInitiativeAndInitializesAllowances()
    {
        var content = await Task.FromResult(Content);
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var first = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0)) });
        var second = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0)) });

        Assert.True(first.Success, first.Error);
        Assert.True(second.Success, second.Error);
        Assert.Equal(2, first.Combat.Combatants.Count);
        var firstInitiatives = first.Combat.Combatants.Values.OrderByDescending(c => c.Initiative).Select(c => c.Initiative).ToArray();
        var secondInitiatives = second.Combat.Combatants.Values.OrderByDescending(c => c.Initiative).Select(c => c.Initiative).ToArray();
        Assert.Equal(firstInitiatives, secondInitiatives);
        Assert.Equal(2, first.Combat.InitiativeOrder.Count);
        var orderedInit = first.Combat.InitiativeOrder.Select(id => first.Combat.Combatants[id].Initiative).ToArray();
        Assert.Equal(orderedInit.OrderByDescending(v => v), orderedInit);
        Assert.Equal(first.Combat.InitiativeOrder[0], first.Combat.CurrentActorId);
        var actorAllowances = first.Combat.Allowances[first.Combat.CurrentActorId!.Value];
        Assert.Equal(1, actorAllowances.Actions);
        Assert.Equal(1, actorAllowances.BonusActions);
        Assert.Equal(1, actorAllowances.Reactions);
        Assert.True(actorAllowances.MovementFeet >= 25);
        Assert.Contains(first.Events!, e => e.Kind == "combat_started");
        Assert.False(CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("not-a-monster", new GridPosition(0, 0)) }).Success);
    }

    [Fact]
    public async Task Attack_ResolvesHitsMissesCriticalsDamageAndActionAllowance()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 100);
        var action = new CombatAction(
            CombatActionKind.Attack,
            fighter.Id,
            TargetId: monsterId,
            AttackBonus: 50,
            DamageDice: new DiceExpression(1, 8, 0),
            DamageType: DamageType.Slashing);

        CombatResult? hitResult = null;
        for (ulong seed = 1; seed <= 40 && hitResult is null; seed++)
        {
            var result = CombatRules.Apply(combat, action, new CombatContext(content), RngState.Create(seed));
            if (result.Success && result.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "hit"))
            {
                hitResult = result;
            }
        }

        Assert.NotNull(hitResult);
        Assert.True(hitResult!.State.Combatants[monsterId].Hp < 100);
        Assert.Contains(hitResult.Events!, e => e.Kind == "damage" && e.TargetId == monsterId);
        Assert.Equal(0, hitResult.State.Allowances[fighter.Id].Actions);
        var secondAttack = CombatRules.Apply(hitResult.State, action, new CombatContext(content), RngState.Create(1));
        Assert.False(secondAttack.Success);

        var missAction = action with { AttackBonus = -20 };
        var missResult = CombatRules.Apply(combat, missAction, new CombatContext(content), RngState.Create(1));
        var miss = CombatRules.Apply(combat, missAction, new CombatContext(content), RngState.Create(2));
        for (ulong seed = 1; seed <= 100 && !miss.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "miss"); seed++)
        {
            miss = CombatRules.Apply(combat, missAction, new CombatContext(content), RngState.Create(seed));
        }

        Assert.Contains(miss.Events!, e => e.Kind == "attack_roll" && e.Message == "miss");
        Assert.Equal(100, miss.State.Combatants[monsterId].Hp);
        _ = missResult;

        CombatResult? critResult = null;
        for (ulong seed = 1; seed <= 200 && critResult is null; seed++)
        {
            var result = CombatRules.Apply(combat, action, new CombatContext(content), RngState.Create(seed));
            if (result.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "critical"))
            {
                critResult = result;
            }
        }

        Assert.NotNull(critResult);
        var critDamage = critResult!.Events!.Single(e => e.Kind == "damage").Amount!.Value;
        Assert.InRange(critDamage, 2, 16);
        Assert.Equal(3UL, critResult.Rng.Counter);
        Assert.Equal(100 - critDamage, critResult.State.Combatants[monsterId].Hp);

        var wrongActor = CombatRules.Apply(combat, action with { ActorId = monsterId }, new CombatContext(content), RngState.Create(1));
        Assert.False(wrongActor.Success);
    }

    [Fact]
    public async Task Damage_AppliesResistanceTempHpAndConditions()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 100);
        var monster = combat.Combatants[monsterId];
        combat = combat.WithCombatant(monster with { TempHp = 5, Resistances = new[] { DamageType.Slashing }, Hp = 100, MaxHp = 100 });
        var action = new CombatAction(
            CombatActionKind.Attack,
            fighter.Id,
            TargetId: monsterId,
            AttackBonus: 50,
            DamageDice: new DiceExpression(1, 1, 19),
            DamageType: DamageType.Slashing,
            ConditionId: "prone");

        CombatResult? result = null;
        for (ulong seed = 1; seed <= 50 && result is null; seed++)
        {
            var attempt = CombatRules.Apply(combat, action, new CombatContext(content), RngState.Create(seed));
            if (attempt.Success && attempt.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "hit"))
            {
                result = attempt;
            }
        }

        Assert.NotNull(result);
        // 20 damage, halved by resistance to 10: 5 absorbed by temp HP, 5 from HP.
        Assert.Equal(0, result!.State.Combatants[monsterId].TempHp);
        Assert.Equal(95, result.State.Combatants[monsterId].Hp);
        Assert.Contains(result.State.Combatants[monsterId].ActiveEffects, e => e.ConditionId == "prone");

        var immuneCombat = combat.WithCombatant(combat.Combatants[monsterId] with { Immunities = new[] { DamageType.Slashing } });
        CombatResult? immuneResult = null;
        for (ulong seed = 1; seed <= 50 && immuneResult is null; seed++)
        {
            var attempt = CombatRules.Apply(immuneCombat, action, new CombatContext(content), RngState.Create(seed));
            if (attempt.Success && attempt.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "hit"))
            {
                immuneResult = attempt;
            }
        }

        Assert.Equal(100, immuneResult!.State.Combatants[monsterId].Hp);
    }

    [Fact]
    public async Task SavingThrowAction_HalvesOnSuccessAndAppliesConditionOnFailure()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 100);
        var action = new CombatAction(
            CombatActionKind.Attack,
            fighter.Id,
            TargetId: monsterId,
            SaveAbility: Ability.Dexterity,
            SaveDC: 14,
            HalfDamageOnSuccess: true,
            DamageDice: new DiceExpression(1, 6, 0),
            DamageType: DamageType.Fire,
            ConditionId: "prone");

        CombatResult? successResult = null;
        CombatResult? failureResult = null;
        for (ulong seed = 1; seed <= 80 && (successResult is null || failureResult is null); seed++)
        {
            var result = CombatRules.Apply(combat, action, new CombatContext(content), RngState.Create(seed));
            var save = result.Events!.Single(e => e.Kind == "saving_throw");
            if (save.Message == "success")
            {
                successResult = result;
            }
            else if (save.Message == "failure")
            {
                failureResult = result;
            }
        }

        Assert.NotNull(successResult);
        Assert.NotNull(failureResult);
        var successDamage = successResult!.Events!.Single(e => e.Kind == "damage").Amount!.Value;
        var failureDamage = failureResult!.Events!.Single(e => e.Kind == "damage").Amount!.Value;
        Assert.InRange(successDamage, 0, 3);
        Assert.InRange(failureDamage, 1, 6);
        Assert.DoesNotContain(successResult.State.Combatants[monsterId].ActiveEffects, e => e.ConditionId == "prone");
        Assert.Contains(failureResult.State.Combatants[monsterId].ActiveEffects, e => e.ConditionId == "prone");
    }

    [Fact]
    public async Task MonsterAction_UseStructuredAttackMechanics()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(1, 0), "goblin-warrior", new GridPosition(0, 0), out var monsterId, playerFirst: false, monsterHp: 10);
        var monster = combat.Combatants[monsterId];
        var action = new CombatAction(CombatActionKind.Attack, monsterId, TargetId: fighter.Id, ActionName: "scimitar");

        CombatResult? hit = null;
        for (ulong seed = 1; seed <= 80 && hit is null; seed++)
        {
            var result = CombatRules.Apply(combat, action, new CombatContext(content), RngState.Create(seed));
            if (result.Success && result.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "hit"))
            {
                hit = result;
            }
        }

        Assert.NotNull(hit);
        Assert.True(hit!.State.Combatants[fighter.Id].Hp < combat.Combatants[fighter.Id].Hp);
        var unavailable = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Attack, monsterId, TargetId: fighter.Id, ActionName: "nimble-escape"), new CombatContext(content), RngState.Create(1));
        Assert.False(unavailable.Success);
    }

    [Fact]
    public void Prone_CrawlsAtDoubleCost_PersistsUntilStandUpAndRejectsInsufficientMovement()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(3, 1), out _, monsterHp: 10);
        var proneCombat = combat.WithCombatant(combat.Combatants[fighter.Id] with
        {
            ActiveEffects = new[]
            {
                new ActiveEffect
                {
                    Id = "prone",
                    SourceId = "test",
                    ConditionId = "prone",
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.UntilDispelled),
                },
            },
        });

        var crawl = CombatRules.Apply(
            proneCombat,
            new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(1, 0)),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(crawl.Success, crawl.Error);
        Assert.Equal(new GridPosition(1, 0), crawl.State.Combatants[fighter.Id].Position);
        Assert.Equal(20, crawl.State.Allowances[fighter.Id].MovementFeet);
        Assert.Contains(crawl.State.Combatants[fighter.Id].ActiveEffects, effect => effect.ConditionId == "prone");

        var stand = CombatRules.Apply(
            crawl.State,
            new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(1, 0)),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(stand.Success, stand.Error);
        Assert.Equal(new GridPosition(1, 0), stand.State.Combatants[fighter.Id].Position);
        Assert.DoesNotContain(stand.State.Combatants[fighter.Id].ActiveEffects, effect => effect.ConditionId == "prone");
        Assert.Equal(5, stand.State.Allowances[fighter.Id].MovementFeet);
        Assert.Equal(1, stand.State.Allowances[fighter.Id].Actions);
        Assert.Contains(stand.Events!, evt => evt.Kind == "stood_up");

        var lowMovement = proneCombat with
        {
            Allowances = new Dictionary<Guid, CombatantAllowances>(proneCombat.Allowances)
            {
                [fighter.Id] = proneCombat.Allowances[fighter.Id] with { MovementFeet = 10 },
            },
        };
        var insufficient = CombatRules.Apply(
            lowMovement,
            new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(0, 0)),
            new CombatContext(content),
            RngState.Create(1));
        Assert.False(insufficient.Success);
        Assert.Contains("Insufficient movement", insufficient.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Movement_DashDodgeDisengageAndSpeedZeroConditions()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 10);
        var move = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(0, 1)), new CombatContext(content), RngState.Create(1));
        Assert.True(move.Success, move.Error);
        Assert.Equal(new GridPosition(0, 1), move.State.Combatants[fighter.Id].Position);
        Assert.Equal(25, move.State.Allowances[fighter.Id].MovementFeet);

        var occupied = CombatRules.Apply(move.State, new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(1, 1)), new CombatContext(content), RngState.Create(1));
        Assert.True(occupied.Success);
        var intoMonster = CombatRules.Apply(occupied.State with { Allowances = new Dictionary<Guid, CombatantAllowances>(occupied.State.Allowances) { [fighter.Id] = CombatantAllowances.ForTurn(30) } }, new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(1, 0)), new CombatContext(content), RngState.Create(1));
        Assert.False(intoMonster.Success);

        var dash = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Dash, fighter.Id), new CombatContext(content), RngState.Create(1));
        Assert.True(dash.Success);
        Assert.Equal(60, dash.State.Allowances[fighter.Id].MovementFeet);
        Assert.Equal(0, dash.State.Allowances[fighter.Id].Actions);

        var dodge = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Dodge, fighter.Id), new CombatContext(content), RngState.Create(1));
        Assert.True(dodge.State.Combatants[fighter.Id].IsDodging);
        var disengage = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Disengage, fighter.Id), new CombatContext(content), RngState.Create(1));
        Assert.True(disengage.State.Combatants[fighter.Id].IsDisengaged);

        var grappled = combat.WithCombatant(combat.Combatants[fighter.Id] with { ActiveEffects = new[] { new ActiveEffect { Id = "grappled", SourceId = monsterId.ToString(), ConditionId = "grappled" } } });
        var blocked = CombatRules.Apply(grappled, new CombatAction(CombatActionKind.Move, fighter.Id, Destination: new GridPosition(0, 1)), new CombatContext(content), RngState.Create(1));
        Assert.False(blocked.Success);

        var help = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Help, fighter.Id, TargetId: monsterId), new CombatContext(content), RngState.Create(1));
        Assert.False(help.Success);
    }

    [Fact]
    public async Task ZeroHp_HandlesMonsterDeathPcUnconsciousnessAndCombatEnd()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 5);
        var killAction = new CombatAction(CombatActionKind.Attack, fighter.Id, TargetId: monsterId, AttackBonus: 50, DamageDice: new DiceExpression(1, 1, 20), DamageType: DamageType.Slashing);

        CombatResult? kill = null;
        for (ulong seed = 1; seed <= 50 && kill is null; seed++)
        {
            var attempt = CombatRules.Apply(combat, killAction, new CombatContext(content), RngState.Create(seed));
            if (attempt.Success && attempt.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "hit"))
            {
                kill = attempt;
            }
        }

        Assert.NotNull(kill);
        Assert.True(kill!.State.Combatants[monsterId].IsDead);
        Assert.Equal(CombatPhase.Ended, kill.State.Phase);
        Assert.False(CombatRules.Apply(kill.State, killAction, new CombatContext(content), RngState.Create(1)).Success);

        var pcCombat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var secondMonster, playerFirst: false, monsterHp: 100);
        var pcCombatant = pcCombat.Combatants[fighter.Id];
        pcCombat = pcCombat.WithCombatant(pcCombatant with { Hp = 1, MaxHp = 12 });
        var goblinAction = new CombatAction(CombatActionKind.Attack, secondMonster, TargetId: fighter.Id, AttackBonus: 50, DamageDice: new DiceExpression(1, 1, 8), DamageType: DamageType.Slashing);
        CombatResult? pcDown = null;
        for (ulong seed = 1; seed <= 50 && pcDown is null; seed++)
        {
            var attempt = CombatRules.Apply(pcCombat, goblinAction, new CombatContext(content), RngState.Create(seed));
            if (attempt.Success && attempt.Events!.Any(e => e.Kind == "attack_roll" && e.Message == "hit"))
            {
                pcDown = attempt;
            }
        }

        Assert.NotNull(pcDown);
        var downed = pcDown!.State.Combatants[fighter.Id];
        Assert.Equal(0, downed.Hp);
        Assert.False(downed.IsDead);
        Assert.Contains(downed.ActiveEffects, e => e.ConditionId == "unconscious");
        Assert.Contains(downed.ActiveEffects, e => e.ConditionId == "prone");
        Assert.Equal(0, downed.Character!.CurrentHp);
        // Solo PC at 0 HP remains in active combat to roll Death Saving Throws until recovered, stable, or dead (#49).
        Assert.Equal(CombatPhase.Active, pcDown.State.Phase);
        Assert.Contains(fighter.Id, CombatRules.GetCharacterUpdates(pcDown.State).Keys);
    }

    [Fact]
    public async Task CastSpell_UsesSpellRulesConsumesSlotAndAppliesDamageAndConcentration()
    {
        var content = Content;
        var wizard = CreateInitializedWizard(content);
        var state = CreateGameState(wizard);
        var combat = CreateCombat(content, state, wizard, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 100);
        var cast = new CombatAction(CombatActionKind.CastSpell, wizard.Id, TargetId: monsterId, SpellId: "magic-missile", SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 1));
        var result = CombatRules.Apply(combat, cast, new CombatContext(content), RngState.Create(5));

        Assert.True(result.Success, result.Error);
        Assert.Contains(result.Events!, e => e.Kind == "spell_cast" && e.Message == "magic-missile");
        var damageEvent = result.Events!.Single(e => e.Kind == "damage");
        Assert.InRange(damageEvent.Amount!.Value, 2, 5);
        Assert.Equal(100 - damageEvent.Amount.Value, result.State.Combatants[monsterId].Hp);
        Assert.Equal(1, result.State.Combatants[wizard.Id].Character!.Spellcasting.SlotsRemaining[1]);
        Assert.Equal(0, result.State.Allowances[wizard.Id].Actions);
        Assert.Equal(1UL, result.Rng.Counter);

        var secondSlotCast = CombatRules.Apply(
            result.State with { Allowances = new Dictionary<Guid, CombatantAllowances>(result.State.Allowances) { [wizard.Id] = CombatantAllowances.ForTurn(30) } },
            cast,
            new CombatContext(content),
            RngState.Create(5));
        Assert.True(secondSlotCast.Success, secondSlotCast.Error);
        var noSlots = CombatRules.Apply(
            secondSlotCast.State with { Allowances = new Dictionary<Guid, CombatantAllowances>(secondSlotCast.State.Allowances) { [wizard.Id] = CombatantAllowances.ForTurn(30) } },
            cast,
            new CombatContext(content),
            RngState.Create(5));
        Assert.False(noSlots.Success);

        var detectCombat = CombatRules.Apply(combat, new CombatAction(CombatActionKind.CastSpell, wizard.Id, SpellId: "detect-magic", SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 1)), new CombatContext(content), RngState.Create(5));
        Assert.True(detectCombat.Success, detectCombat.Error);
        Assert.Equal("detect-magic", detectCombat.State.Combatants[wizard.Id].Character!.Spellcasting.ActiveConcentrationSpellId);
        Assert.Contains(detectCombat.Events!, e => e.Kind == "concentration_started");
    }

    [Fact]
    public async Task EndTurn_AdvancesInitiativeRoundExpiryAndDeathSaves()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 10);
        var prone = combat.WithCombatant(combat.Combatants[monsterId] with
        {
            ActiveEffects = new[]
            {
                new ActiveEffect
                {
                    Id = "prone",
                    SourceId = fighter.Id.ToString(),
                    ConditionId = "prone",
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.Rounds, 1, DurationBoundary.EndOfTurn),
                },
            },
        });
        var end = CombatRules.Apply(prone, new CombatAction(CombatActionKind.EndTurn, fighter.Id), new CombatContext(content), RngState.Create(1));
        Assert.True(end.Success);
        Assert.Equal(monsterId, end.State.CurrentActorId);
        Assert.Equal(1, end.State.Allowances[monsterId].Actions);
        var endMonster = CombatRules.Apply(end.State, new CombatAction(CombatActionKind.EndTurn, monsterId), new CombatContext(content), RngState.Create(1));
        Assert.True(endMonster.Success);
        Assert.Equal(2, endMonster.State.Round);
        Assert.Empty(endMonster.State.Combatants[monsterId].ActiveEffects);

        var downedBase = combat.WithCombatant(combat.Combatants[fighter.Id] with { Hp = 0, MaxHp = 12, ActiveEffects = new[] { new ActiveEffect { Id = "unconscious", SourceId = "test", ConditionId = "unconscious" } } });
        var downed = downedBase with
        {
            CurrentTurnIndex = 1,
            Allowances = new Dictionary<Guid, CombatantAllowances>(downedBase.Allowances) { [monsterId] = CombatantAllowances.ForTurn(30) },
        };
        var skip = CombatRules.Apply(downed, new CombatAction(CombatActionKind.EndTurn, monsterId), new CombatContext(content), RngState.Create(7));
        Assert.True(skip.Success);
        Assert.Contains(skip.Events!, e => e.Kind == "death_save");
        Assert.NotEqual(fighter.Id, skip.State.CurrentActorId);
    }

    [Fact]
    public async Task GrappleShoveAndHelp_ApplyConditionsAndHelpAdvantage()
    {
        var content = Content;
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 100);
        CombatResult? shove = null;
        for (ulong seed = 1; seed <= 60 && shove is null; seed++)
        {
            var result = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Shove, fighter.Id, TargetId: monsterId), new CombatContext(content), RngState.Create(seed));
            if (result.Success && result.State.Combatants[monsterId].ActiveEffects.Any(e => e.ConditionId == "prone"))
            {
                shove = result;
            }
        }

        Assert.NotNull(shove);
        Assert.Contains(shove!.State.Combatants[monsterId].ActiveEffects, e => e.ConditionId == "prone");
        var selfHelp = CombatRules.Apply(combat, new CombatAction(CombatActionKind.Help, fighter.Id, TargetId: fighter.Id), new CombatContext(content), RngState.Create(1));
        Assert.False(selfHelp.Success);
        Assert.Contains("ally other than yourself", selfHelp.Error, StringComparison.OrdinalIgnoreCase);

        var allyId = Guid.NewGuid();
        var withAlly = combat.WithCombatant(new CombatantState
        {
            Id = allyId,
            Name = "Ally",
            Team = "party",
            IsPlayerCharacter = true,
            Hp = 10,
            MaxHp = 10,
            ArmorClass = 12,
            Position = new GridPosition(0, 1),
        });
        var help = CombatRules.Apply(withAlly, new CombatAction(CombatActionKind.Help, fighter.Id, TargetId: allyId), new CombatContext(content), RngState.Create(1));
        Assert.True(help.Success);
        Assert.True(help.State.Combatants[allyId].HasHelpAdvantage);
    }

    [Fact]
    public void SpellRangeValidation_EnforcesFeetRangeAndSelfAllyOnly()
    {
        var content = Content;
        var wizard = CreateInitializedWizard(content);
        var state = CreateGameState(wizard);
        var combat = CreateCombat(content, state, wizard, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 100);
        var farMonster = combat.Combatants[monsterId] with { Position = new GridPosition(25, 0) };
        var farCombat = combat.WithCombatant(farMonster);
        var outOfRange = CombatRules.Apply(
            farCombat,
            new CombatAction(
                CombatActionKind.CastSpell,
                wizard.Id,
                TargetId: monsterId,
                SpellId: "magic-missile",
                SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 1)),
            new CombatContext(content),
            RngState.Create(5));
        Assert.False(outOfRange.Success);
        Assert.Contains("out of range", outOfRange.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("125 ft > 120 ft", outOfRange.Error);

        var selfOnEnemy = CombatRules.Apply(
            combat,
            new CombatAction(
                CombatActionKind.CastSpell,
                wizard.Id,
                TargetId: monsterId,
                SpellId: "detect-magic",
                SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 1)),
            new CombatContext(content),
            RngState.Create(5));
        Assert.False(selfOnEnemy.Success);
        Assert.Contains("self or an ally", selfOnEnemy.Error, StringComparison.OrdinalIgnoreCase);

        var inRange = CombatRules.Apply(
            combat,
            new CombatAction(
                CombatActionKind.CastSpell,
                wizard.Id,
                TargetId: monsterId,
                SpellId: "magic-missile",
                SpellSource: new SpellCastSource(SpellCastSourceKind.SpellSlot, 1)),
            new CombatContext(content),
            RngState.Create(5));
        Assert.True(inRange.Success, inRange.Error);
    }

    [FsCheck.Xunit.Property(MaxTest = 30)]
    public bool Initiative_IsDeterministicForSameSeedAndSortedDescending(int rawSeed)
    {
        var content = Content;
        var fixture = new TestCharacterFixture();
        var fighter = fixture.CreateLevelOne("fighter");
        var seed = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var state = CreateGameState(fighter) with { Rng = seed };
        var first = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0)) });
        var second = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0)) });
        var firstInit = first.Combat.Combatants.Values.OrderByDescending(c => c.Initiative).Select(c => c.Initiative).ToArray();
        var secondInit = second.Combat.Combatants.Values.OrderByDescending(c => c.Initiative).Select(c => c.Initiative).ToArray();
        var ordered = first.Combat.InitiativeOrder.Select(id => first.Combat.Combatants[id].Initiative).ToArray();
        return firstInit.SequenceEqual(secondInit)
            && ordered.SequenceEqual(ordered.OrderByDescending(v => v));
    }

    [FsCheck.Xunit.Property(MaxTest = 40)]
    public bool AttackDamage_NeverLeavesTargetBelowZero(int rawSeed)
    {
        var content = Content;
        var fixture = new TestCharacterFixture();
        var fighter = fixture.CreateLevelOne("fighter");
        var state = CreateGameState(fighter);
        var combat = CreateCombat(content, state, fighter, new GridPosition(0, 0), "goblin-warrior", new GridPosition(1, 0), out var monsterId, monsterHp: 7);
        var action = new CombatAction(CombatActionKind.Attack, fighter.Id, TargetId: monsterId, AttackBonus: 50, DamageDice: new DiceExpression(1, 8, 0), DamageType: DamageType.Slashing);
        var rng = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var result = CombatRules.Apply(combat, action, new CombatContext(content), rng);
        var target = result.State.Combatants[monsterId];
        return target.Hp >= 0 && target.Hp <= target.MaxHp && result.State.Phase is CombatPhase.Active or CombatPhase.Ended;
    }
}

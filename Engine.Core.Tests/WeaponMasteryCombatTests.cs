namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class WeaponMasteryCombatTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    private static (GameState State, Character Pc) BuildFighterWithWeapon(
        GameContent content,
        string weaponId,
        bool mastered,
        string? secondWeaponId = null,
        AbilityScores? scores = null)
    {
        var ownerId = Guid.NewGuid();
        var inv = InventoryState.Empty;
        var added = InventoryRules.AddItem(inv, content.Items, weaponId, 1);
        inv = InventoryRules.Equip(added.Inventory, content.Items, added.Inventory.Items[0].InstanceId!, EquipmentSlot.MainHand);
        if (!string.IsNullOrWhiteSpace(secondWeaponId))
        {
            var added2 = InventoryRules.AddItem(inv, content.Items, secondWeaponId, 1);
            inv = added2.Inventory;
        }

        var pc = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Name = "MasteryHero",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = scores ?? new AbilityScores(16, 16, 14, 10, 10, 10),
            Progression = ProgressionInputs.LevelOne("fighter"),
            CurrentHp = 20,
            MaxHp = 20,
            Inventory = inv,
            ProficiencyGrants = new[]
            {
                new ProficiencyGrant(ProficiencyKind.Weapon, "Simple weapons", "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.Weapon, "Martial weapons", "class:fighter"),
            },
            WeaponMasteries = mastered ? new[] { weaponId } : Array.Empty<string>(),
        };

        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { new PartyMember(pc.Id, ownerId) }, new[] { new PartyMember(pc.Id, ownerId) }),
            new Dictionary<Guid, Character> { [pc.Id] = pc },
            GameClock.Zero,
            RngState.Create(1),
            Timestamp: DateTime.UtcNow);
        return (state, pc);
    }

    private static CombatState StartSoloCombat(
        GameContent content,
        GameState state,
        Character pc,
        params MonsterSpawn[] spawns)
    {
        var start = CombatRules.StartCombat(state, content, spawns);
        Assert.True(start.Success, start.Error);
        var combat = start.Combat;
        // Force PC to be current actor with fresh allowances for deterministic unit testing
        var idx = Array.IndexOf(combat.InitiativeOrder.ToArray(), pc.Id);
        return combat with
        {
            CurrentTurnIndex = idx,
            Allowances = new Dictionary<Guid, CombatantAllowances>(combat.Allowances)
            {
                [pc.Id] = CombatantAllowances.ForTurn(30),
            },
        };
    }

    private static CombatResult FindAttackResult(
        CombatState combat,
        Guid actorId,
        Guid targetId,
        GameContent content,
        bool wantHit)
    {
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var res = CombatRules.Apply(
                combat,
                new CombatAction(CombatActionKind.Attack, actorId, TargetId: targetId),
                new CombatContext(content),
                RngState.Create(seed));
            if (!res.Success || res.Events is null)
            {
                continue;
            }

            var atk = res.Events.FirstOrDefault(e => e.Kind == "attack_roll" && e.ActorId == actorId && e.TargetId == targetId);
            if (atk is null)
            {
                continue;
            }

            var isHit = atk.Message is "hit" or "critical";
            if (isHit == wantHit)
            {
                return res;
            }
        }

        throw new InvalidOperationException($"Could not find {(wantHit ? "hit" : "miss")} seed.");
    }

    [Fact]
    public async Task Graze_DealsAbilityModDamageOnMiss_OnlyWhenMastered()
    {
        var content = await this.LoadContentAsync();
        var (state, pc) = BuildFighterWithWeapon(content, "greatsword", mastered: true);
        var combat = StartSoloCombat(content, state, pc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var goblinId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;

        var miss = FindAttackResult(combat, pc.Id, goblinId, content, wantHit: false);
        Assert.Contains(miss.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Graze:", StringComparison.Ordinal));
        Assert.Equal(47, miss.State.Combatants[goblinId].Hp); // STR 16 (+3)

        // Without mastery, miss deals 0 damage
        var (unmasteredState, unmasteredPc) = BuildFighterWithWeapon(content, "greatsword", mastered: false);
        var unmasteredCombat = StartSoloCombat(content, unmasteredState, unmasteredPc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var goblinId2 = unmasteredCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var unmasteredMiss = FindAttackResult(unmasteredCombat, unmasteredPc.Id, goblinId2, content, wantHit: false);
        Assert.Equal(50, unmasteredMiss.State.Combatants[goblinId2].Hp);
    }

    [Fact]
    public async Task Vex_Sap_Slow_Push_And_Topple_ApplyExpectedMasteryEffectsOnHit()
    {
        var content = await this.LoadContentAsync();

        // Vex (shortsword)
        var (vexState, vexPc) = BuildFighterWithWeapon(content, "shortsword", mastered: true);
        var vexCombat = StartSoloCombat(content, vexState, vexPc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var vexGoblin = vexCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var vexHit = FindAttackResult(vexCombat, vexPc.Id, vexGoblin, content, wantHit: true);
        Assert.Equal(vexGoblin, vexHit.State.Combatants[vexPc.Id].VexTargetId);
        Assert.Contains(vexHit.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Vex:", StringComparison.Ordinal));

        // Sap (flail)
        var (sapState, sapPc) = BuildFighterWithWeapon(content, "flail", mastered: true);
        var sapCombat = StartSoloCombat(content, sapState, sapPc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var sapGoblin = sapCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var sapHit = FindAttackResult(sapCombat, sapPc.Id, sapGoblin, content, wantHit: true);
        Assert.True(sapHit.State.Combatants[sapGoblin].HasSapDisadvantage);
        Assert.Contains(sapHit.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Sap:", StringComparison.Ordinal));

        // Slow (club)
        var (slowState, slowPc) = BuildFighterWithWeapon(content, "club", mastered: true);
        var slowCombat = StartSoloCombat(content, slowState, slowPc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var slowGoblin = slowCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var slowHit = FindAttackResult(slowCombat, slowPc.Id, slowGoblin, content, wantHit: true);
        Assert.Equal(10, slowHit.State.Combatants[slowGoblin].SlowPenaltyFeet);
        Assert.Contains(slowHit.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Slow:", StringComparison.Ordinal));

        // Push (warhammer)
        var (pushState, pushPc) = BuildFighterWithWeapon(content, "warhammer", mastered: true);
        var pushCombat = StartSoloCombat(content, pushState, pushPc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var pushGoblin = pushCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var pushHit = FindAttackResult(pushCombat, pushPc.Id, pushGoblin, content, wantHit: true);
        Assert.Equal(new GridPosition(3, 0), pushHit.State.Combatants[pushGoblin].Position);
        Assert.Contains(pushHit.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Push:", StringComparison.Ordinal));

        // Topple (battleaxe) — find a hit where goblin fails Con save
        var (toppleState, topplePc) = BuildFighterWithWeapon(content, "battleaxe", mastered: true);
        var toppleCombat = StartSoloCombat(content, toppleState, topplePc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var toppleGoblin = toppleCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        CombatResult? knockedProne = null;
        for (ulong seed = 1; seed <= 200 && knockedProne is null; seed++)
        {
            var res = CombatRules.Apply(
                toppleCombat,
                new CombatAction(CombatActionKind.Attack, topplePc.Id, TargetId: toppleGoblin),
                new CombatContext(content),
                RngState.Create(seed));
            if (res.Success && res.State.Combatants[toppleGoblin].ActiveEffects.Any(e => e.ConditionId == "prone"))
            {
                knockedProne = res;
            }
        }

        Assert.NotNull(knockedProne);
        Assert.Contains(knockedProne!.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Topple:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cleave_And_Nick_TriggerOncePerTurnWithoutSpendingBonusAction()
    {
        var content = await this.LoadContentAsync();

        // Cleave (greataxe) with 2 adjacent goblins
        var (cleaveState, cleavePc) = BuildFighterWithWeapon(content, "greataxe", mastered: true);
        var cleaveCombat = StartSoloCombat(
            content,
            cleaveState,
            cleavePc,
            new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50),
            new MonsterSpawn("goblin-warrior", new GridPosition(1, 1), HpOverride: 50));
        var goblins = cleaveCombat.Combatants.Values.Where(c => !c.IsPlayerCharacter).Select(c => c.Id).ToArray();
        var cleaveHit = FindAttackResult(cleaveCombat, cleavePc.Id, goblins[0], content, wantHit: true);
        Assert.True(cleaveHit.State.Combatants[cleavePc.Id].UsedCleaveThisTurn);
        Assert.Contains(cleaveHit.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Cleave:", StringComparison.Ordinal));

        // Nick (dagger + second dagger) makes extra Light attack without using Bonus Action
        var (nickState, nickPc) = BuildFighterWithWeapon(content, "dagger", mastered: true, secondWeaponId: "dagger");
        var nickCombat = StartSoloCombat(content, nickState, nickPc, new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 50));
        var nickGoblin = nickCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        var nickHit = FindAttackResult(nickCombat, nickPc.Id, nickGoblin, content, wantHit: true);
        Assert.True(nickHit.State.Combatants[nickPc.Id].UsedNickThisTurn);
        Assert.Equal(1, nickHit.State.Allowances[nickPc.Id].BonusActions);
        Assert.Contains(nickHit.Events!, e => e.Kind == "weapon_mastery" && e.Message!.StartsWith("Nick:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LongRestSwapWeaponMastery_ReplacesMasteredWeaponAndValidatesEligibility()
    {
        var content = await this.LoadContentAsync();
        var (_, fighter) = BuildFighterWithWeapon(content, "flail", mastered: true);

        var swapped = ExplorationRules.SwapWeaponMastery(fighter, "flail", "longsword", content);
        Assert.True(swapped.Success, swapped.Error);
        Assert.Equal(new[] { "longsword" }, swapped.Character.WeaponMasteries);

        // Rejects swapping a weapon not currently mastered
        var notMastered = ExplorationRules.SwapWeaponMastery(fighter, "dagger", "longsword", content);
        Assert.False(notMastered.Success);

        // Rejects non-proficient weapon (Wizard trying to master Greatsword)
        var wizard = fighter with
        {
            ClassId = "wizard",
            ProficiencyGrants = new[] { new ProficiencyGrant(ProficiencyKind.Weapon, "Simple weapons", "class:wizard") },
            WeaponMasteries = new[] { "dagger" },
        };
        var notProficient = ExplorationRules.SwapWeaponMastery(wizard, "dagger", "greatsword", content);
        Assert.False(notProficient.Success);
    }
}

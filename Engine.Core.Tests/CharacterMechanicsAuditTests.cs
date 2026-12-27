// <copyright file="CharacterMechanicsAuditTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>Regression tests for the character feature/feat audit (#114, ADR 0041).</summary>
public sealed class CharacterMechanicsAuditTests
{
    private readonly TestCharacterFixture characters = new();

    private GameContent Content => this.characters.Content;

    private static GameState CreateState(Character character)
    {
        var member = new PartyMember(character.Id, character.OwnerId);
        return new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [character.Id] = character },
            GameClock.Zero,
            RngState.Create(42),
            Exploration: new ExplorationState
            {
                SceneId = null,
                Positions = new Dictionary<Guid, GridPosition> { [character.Id] = new GridPosition(0, 0) },
            });
    }

    [Fact]
    public void AlertInitiativeProficiency_AddsProficiencyBonusToInitiativeRoll()
    {
        var content = this.Content;
        var baseFighter = this.characters.CreateLevelOne("fighter", name: "Scout");
        var alertFighter = baseFighter with
        {
            Progression = baseFighter.Progression with { FeatIds = new[] { "alert" } },
        };

        var baseStart = CombatRules.StartCombat(
            CreateState(baseFighter),
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0)) });
        var alertStart = CombatRules.StartCombat(
            CreateState(alertFighter),
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0)) });

        Assert.True(baseStart.Success, baseStart.Error);
        Assert.True(alertStart.Success, alertStart.Error);
        var baseInitiative = baseStart.Combat.Combatants[baseFighter.Id].Initiative;
        var alertInitiative = alertStart.Combat.Combatants[alertFighter.Id].Initiative;
        Assert.Equal(baseInitiative + ProficiencyBonus.ForLevel(1), alertInitiative);
    }

    [Fact]
    public void UnarmoredDefense_UsesClassAbilityScoresUnlessArmorIsWorn()
    {
        var content = this.Content;
        var barbarian = this.characters.CreateLevelOne(
            "barbarian",
            new AbilityScores(16, 14, 16, 8, 10, 8),
            name: "Brak");
        var barbarianSheet = CharacterSheet.FromCharacter(barbarian, content);
        Assert.Equal(10 + barbarian.AbilityScores.Modifier(Ability.Dexterity) + barbarian.AbilityScores.Modifier(Ability.Constitution), barbarianSheet.ArmorClass);

        var monk = this.characters.CreateLevelOne(
            "monk",
            new AbilityScores(10, 16, 12, 10, 16, 8),
            name: "Rin");
        var monkSheet = CharacterSheet.FromCharacter(monk, content);
        Assert.Equal(10 + monk.AbilityScores.Modifier(Ability.Dexterity) + monk.AbilityScores.Modifier(Ability.Wisdom), monkSheet.ArmorClass);

        var armored = barbarian with
        {
            Inventory = InventoryRules.Equip(
                InventoryRules.AddItem(InventoryState.Empty, content.Items, "leather-armor").Inventory,
                content.Items,
                "leather-armor#1",
                EquipmentSlot.Armor),
        };
        var armoredSheet = CharacterSheet.FromCharacter(armored, content);
        Assert.Equal(11 + armored.AbilityScores.Modifier(Ability.Dexterity), armoredSheet.ArmorClass);
    }

    [Fact]
    public void GreatWeaponFighting_TreatsLowTwoHandedDamageDiceAsThree()
    {
        var content = this.Content;
        var baseFighter = this.characters.CreateLevelOne("fighter", name: "Greatsword");
        var gwfFighter = baseFighter with
        {
            Progression = baseFighter.Progression with { FeatIds = new[] { "great-weapon-fighting" } },
            Inventory = InventoryRules.Equip(
                InventoryRules.AddItem(InventoryState.Empty, content.Items, "greatsword").Inventory,
                content.Items,
                "greatsword#1",
                EquipmentSlot.MainHand),
        };
        var effects = CharacterEffectRules.Derive(gwfFighter, content);
        Assert.Contains(effects.WeaponDamageDieMinimums, rule => rule.Minimum == 3 && rule.Scope.Contains("two-handed-melee", StringComparison.Ordinal));

        var baseWithWeapon = baseFighter with
        {
            Inventory = InventoryRules.Equip(
                InventoryRules.AddItem(InventoryState.Empty, content.Items, "greatsword").Inventory,
                content.Items,
                "greatsword#1",
                EquipmentSlot.MainHand),
        };
        var baseCombat = CombatRules.StartCombat(
            CreateState(baseWithWeapon),
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 500) }).Combat;
        baseCombat = baseCombat.WithCombatant(baseCombat.Combatants[baseWithWeapon.Id] with { Position = new GridPosition(0, 0) });
        baseCombat = SetupActorTurn(baseCombat, baseWithWeapon.Id);
        var gwfCombat = CombatRules.StartCombat(
            CreateState(gwfFighter),
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 500) }).Combat;
        gwfCombat = gwfCombat.WithCombatant(gwfCombat.Combatants[gwfFighter.Id] with { Position = new GridPosition(0, 0) });
        gwfCombat = SetupActorTurn(gwfCombat, gwfFighter.Id);

        var observedImprovement = false;
        for (ulong seed = 1; seed <= 300 && !observedImprovement; seed++)
        {
            var baseResult = CombatRules.Apply(
                baseCombat,
                new CombatAction(CombatActionKind.Attack, baseWithWeapon.Id, TargetId: baseCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id),
                new CombatContext(content),
                RngState.Create(seed));
            var gwfResult = CombatRules.Apply(
                gwfCombat,
                new CombatAction(CombatActionKind.Attack, gwfFighter.Id, TargetId: gwfCombat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id),
                new CombatContext(content),
                RngState.Create(seed));
            if (!baseResult.Success || !gwfResult.Success)
            {
                continue;
            }

            var baseDamage = baseResult.Events!.FirstOrDefault(e => e.Kind == "damage")?.Amount ?? 0;
            var gwfDamage = gwfResult.Events!.FirstOrDefault(e => e.Kind == "damage")?.Amount ?? 0;
            Assert.True(gwfDamage >= baseDamage);
            observedImprovement |= gwfDamage > baseDamage;
        }

        Assert.True(observedImprovement, "Expected Great Weapon Fighting to raise low 1/2 damage dice to 3 for at least one deterministic roll.");
    }

    [Fact]
    public void SavageAttacker_RollsWeaponDamageTwiceAndMarksOncePerTurn()
    {
        var content = this.Content;
        var fighter = this.characters.CreateLevelOne("fighter", name: "Savage");
        fighter = fighter with
        {
            Progression = fighter.Progression with { FeatIds = new[] { "savage-attacker" } },
            Inventory = InventoryRules.Equip(
                InventoryRules.AddItem(InventoryState.Empty, content.Items, "greatsword").Inventory,
                content.Items,
                "greatsword#1",
                EquipmentSlot.MainHand),
        };
        var state = CreateState(fighter);
        var start = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 500) });
        Assert.True(start.Success, start.Error);
        var combat = start.Combat.WithCombatant(start.Combat.Combatants[fighter.Id] with { Position = new GridPosition(0, 0) });
        combat = SetupActorTurn(combat, fighter.Id);
        CombatResult? hit = null;
        for (ulong seed = 1; seed <= 300 && hit is null; seed++)
        {
            var targetId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
            var result = CombatRules.Apply(
                combat,
                new CombatAction(CombatActionKind.Attack, fighter.Id, TargetId: targetId),
                new CombatContext(content),
                RngState.Create(seed));
            if (result.Success && result.Events!.Any(e => e.Kind == "feat" && e.Message == "savage-attacker"))
            {
                hit = result;
            }
        }

        Assert.NotNull(hit);
        var actor = hit!.State.Combatants[fighter.Id];
        Assert.Contains("savage-attacker", actor.UsedTurnOptions, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void TwoWeaponFightingToken_DerivesLightBonusAttackFlag()
    {
        var baseFighter = this.characters.CreateLevelOne("fighter", name: "Dual");
        var twf = baseFighter with
        {
            Progression = baseFighter.Progression with { FeatIds = new[] { "two-weapon-fighting" } },
        };
        Assert.False(CharacterEffectRules.Derive(baseFighter, this.Content).LightWeaponBonusAttackAbilityDamage);
        Assert.True(CharacterEffectRules.Derive(twf, this.Content).LightWeaponBonusAttackAbilityDamage);
    }

    [Fact]
    public void CharacterEffectContentValidator_AcceptsBaseContentAndRejectsUnknownTokens()
    {
        var content = this.Content;
        Assert.Empty(CharacterEffectContentValidator.Validate(content));

        var alert = content.Feats["alert"];
        var badBenefit = alert.Benefits[0] with
        {
            Mechanics = alert.Benefits[0].Mechanics! with { Effects = new[] { "not-a-real-token" } },
        };
        var badFeat = alert with { Benefits = new[] { badBenefit } };
        var altered = content with
        {
            Feats = new Dictionary<string, FeatDefinition>(content.Feats, StringComparer.OrdinalIgnoreCase)
            {
                [alert.Id] = badFeat,
            },
        };
        var errors = CharacterEffectContentValidator.Validate(altered);
        Assert.Contains(errors, error => error.Contains("not-a-real-token", StringComparison.Ordinal));

        var badVariant = alert with
        {
            Benefits = new[]
            {
                alert.Benefits[0] with
                {
                    Mechanics = alert.Benefits[0].Mechanics! with { Effects = new[] { "extra-damage:not-sneak-attack" } },
                },
            },
        };
        var alteredVariant = content with
        {
            Feats = new Dictionary<string, FeatDefinition>(content.Feats, StringComparer.OrdinalIgnoreCase)
            {
                [alert.Id] = badVariant,
            },
        };
        Assert.Contains(
            CharacterEffectContentValidator.Validate(alteredVariant),
            error => error.Contains("extra-damage", StringComparison.Ordinal));
    }

    private static CombatState SetupActorTurn(CombatState combat, Guid actorId)
    {
        var actor = combat.Combatants[actorId];
        var order = new[] { actorId }.Concat(combat.InitiativeOrder.Where(id => id != actorId)).ToArray();
        var allowances = combat.Allowances.ToDictionary(
            pair => pair.Key,
            pair => pair.Key == actorId ? CombatantAllowances.ForTurn(actor.Speed) : CombatantAllowances.None);
        return combat with
        {
            InitiativeOrder = order,
            CurrentTurnIndex = 0,
            Allowances = allowances,
            Phase = CombatPhase.Active,
        };
    }
}

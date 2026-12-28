// <copyright file="ClassFeatureKitTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>Regression tests for the all-class feature runtime and pickpocketing (#210).</summary>
public sealed class ClassFeatureKitTests
{
    private readonly TestCharacterFixture characters = new();

    private GameContent Content => this.characters.Content;

    [Fact]
    public void AllClassAndSubclassFeatures_HavePassiveOrRuntimeDisposition_AndClassTokensAreNotDeferred()
    {
        var content = this.Content;
        var features = content.Classes.Values
            .SelectMany(c => c.LevelFeatures.Values.SelectMany(l => l.Features)
                .Concat((c.Subclasses ?? Array.Empty<SubclassDefinition>()).SelectMany(s => s.LevelFeatures.Values.SelectMany(l => l.Features))))
            .ToArray();
        Assert.Equal(315, features.Length);
        Assert.All(features, feature =>
        {
            Assert.NotNull(feature.Mechanics);
            Assert.Contains($"passive:{feature.Id}", feature.Mechanics!.Effects ?? Array.Empty<string>());
        });
        foreach (var runtimeId in ClassFeatureRules.RuntimeActionIds)
        {
            Assert.Contains(features, feature => string.Equals(feature.Id, runtimeId, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var classId in content.Classes.Keys)
        {
            var character = this.characters.CreateCharacter(classId, 20);
            var effects = CharacterEffectRules.Derive(character, content);
            Assert.DoesNotContain("rage", effects.DeferredEffects, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain("wild-shape", effects.DeferredEffects, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain("extra-action", effects.DeferredEffects, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain("channel-divinity", effects.DeferredEffects, StringComparer.OrdinalIgnoreCase);
            Assert.DoesNotContain("bardic-inspiration", effects.DeferredEffects, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void ClassResourceMaximums_ScaleWithLevelAndAbilityScores()
    {
        var content = this.Content;
        int Max(Character character, string featureId) =>
            ProgressionRules.GetFeatureResourceStates(character, content)
                .Single(state => string.Equals(state.FeatureId, featureId, StringComparison.OrdinalIgnoreCase))
                .MaxUses;

        var barbarian = this.characters.CreateCharacter("barbarian", 17);
        Assert.Equal(6, Max(barbarian, "rage-1"));
        Assert.Equal(2, Max(this.characters.CreateCharacter("barbarian", 1), "rage-1"));

        var bard = this.characters.CreateCharacter("bard", 5, new AbilityScores(10, 14, 12, 10, 10, 18));
        Assert.Equal(4, Max(bard, "bardic-inspiration-1"));
        Assert.Equal(3, Max(this.characters.CreateCharacter("cleric", 6), "channel-divinity-2"));
        Assert.Equal(4, Max(this.characters.CreateCharacter("cleric", 18), "channel-divinity-2"));
        Assert.Equal(3, Max(this.characters.CreateCharacter("paladin", 11), "channel-divinity-3"));
        Assert.Equal(4, Max(this.characters.CreateCharacter("druid", 17), "wild-shape-2"));
        Assert.Equal(7, Max(this.characters.CreateCharacter("monk", 7), "monks-focus-2"));
        Assert.Equal(2, Max(this.characters.CreateCharacter("fighter", 17), "action-surge-one-use-2"));
        Assert.Equal(3, Max(this.characters.CreateCharacter("fighter", 17), "indomitable-one-use-9"));
        Assert.Equal(50, Max(this.characters.CreateCharacter("paladin", 10), "lay-on-hands-1"));
        Assert.Equal(1, Max(this.characters.CreateCharacter("rogue", 20), "stroke-of-luck-20"));
    }

    [Fact]
    public void ShortRestRestoration_RespectsClassRechargeRules()
    {
        var content = this.Content;
        var bard1 = this.characters.CreateCharacter("bard", 1, new AbilityScores(10, 14, 12, 10, 10, 16));
        var spentBard1 = ClassFeatureRules.TrySpendResource(bard1, content, "bardic-inspiration-1", 1, out var afterBard1, out _);
        Assert.True(spentBard1);
        var shortBard1 = ProgressionRules.RestoreFeatureResources(afterBard1, content, ProgressionRestKind.ShortRest).Character;
        Assert.Equal(0, ClassFeatureRules.GetRemainingResourceUses(shortBard1, content, "bardic-inspiration-1") - (ClassFeatureRules.GetRemainingResourceUses(bard1, content, "bardic-inspiration-1")!.Value - 1));

        var bard5 = this.characters.CreateCharacter("bard", 5, new AbilityScores(10, 14, 12, 10, 10, 16));
        Assert.True(ClassFeatureRules.TrySpendResource(bard5, content, "bardic-inspiration-1", 1, out var afterBard5, out _));
        var shortBard5 = ProgressionRules.RestoreFeatureResources(afterBard5, content, ProgressionRestKind.ShortRest).Character;
        Assert.Equal(ClassFeatureRules.GetRemainingResourceUses(bard5, content, "bardic-inspiration-1"), ClassFeatureRules.GetRemainingResourceUses(shortBard5, content, "bardic-inspiration-1"));

        var monk = this.characters.CreateCharacter("monk", 5);
        Assert.True(ClassFeatureRules.TrySpendResource(monk, content, "monks-focus-2", 3, out var spentMonk, out _));
        var shortMonk = ProgressionRules.RestoreFeatureResources(spentMonk, content, ProgressionRestKind.ShortRest).Character;
        Assert.Equal(5, ClassFeatureRules.GetRemainingResourceUses(shortMonk, content, "monks-focus-2"));
    }

    [Fact]
    public void Pickpocketing_TransfersChosenItemOrCurrency_AndFailureReportsDetection()
    {
        var content = this.Content;
        var rogue = this.characters.CreateCharacter("rogue", 7, new AbilityScores(10, 18, 12, 10, 10, 12)) with
        {
            ProficiencyGrants = new[]
            {
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.SleightOfHand, "test", GrantsExpertise: true),
            },
        };
        var state = CreateState(rogue);
        var target = new PickpocketTarget(
            "merchant-1",
            "Merchant",
            "merchant",
            1,
            0,
            0,
            5,
            100,
            new[] { new PickpocketItem("potion-of-healing", "Potion of Healing", 2) });

        var success = PickpocketRules.TryPickpocket(state, content, rogue.Id, target, itemId: "potion-of-healing", quantity: 1, currencyCopper: 25);
        Assert.True(success.Success, success.Message);
        Assert.False(success.Detected);
        Assert.Equal("potion-of-healing", success.TransferredItemId);
        Assert.Equal(25, success.TransferredCurrencyCopper);
        Assert.Equal(75, success.RemainingCurrencyCopper);
        Assert.Single(success.RemainingItems!);
        Assert.Equal(1, InventoryRules.CountItem(success.State.Characters[rogue.Id].Inventory, content.Items, "potion-of-healing"));
        Assert.Equal(25, success.State.Characters[rogue.Id].Inventory.Currency.TotalCopper);

        var hardTarget = target with { Dc = 100 };
        var failure = PickpocketRules.TryPickpocket(state, content, rogue.Id, hardTarget, itemId: "potion-of-healing", quantity: 1);
        Assert.False(failure.Success);
        Assert.True(failure.Detected);
        Assert.NotNull(failure.Check);
        Assert.Equal(0, InventoryRules.CountItem(failure.State.Characters[rogue.Id].Inventory, content.Items, "potion-of-healing"));

        var outOfReach = target with { X = 2, Y = 2 };
        Assert.Contains("Move next", PickpocketRules.TryPickpocket(state, content, rogue.Id, outOfReach, currencyCopper: 5).Error, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Choose", PickpocketRules.TryPickpocket(state, content, rogue.Id, target).Error, StringComparison.OrdinalIgnoreCase);
        var combatState = state with { ActiveCombat = new CombatState(Guid.NewGuid()) };
        Assert.Contains("combat", PickpocketRules.TryPickpocket(combatState, content, rogue.Id, target, currencyCopper: 5).Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BarbarianRage_SpendsUseAndRageAndRecklessApplyCombatEffects()
    {
        var content = this.Content;
        var barbarian = this.characters.CreateCharacter("barbarian", 9, new AbilityScores(16, 14, 16, 8, 10, 8));
        var (combat, monsterId) = StartCombat(content, barbarian);
        var rage = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.UseFeature, barbarian.Id, FeatureId: "rage-1"),
            new CombatContext(content),
            RngState.Create(1));
        Assert.True(rage.Success, rage.Error);
        var rager = rage.State.Combatants[barbarian.Id];
        Assert.True(ClassFeatureRules.HasFeatureEffect(rager.ActiveEffects, "rage-1"));
        Assert.Equal(0, rage.State.Allowances[barbarian.Id].BonusActions);
        Assert.Equal(3, ClassFeatureRules.GetRemainingResourceUses(rager.Character!, content, "rage-1"));

        var reckless = CombatRules.Apply(
            rage.State,
            new CombatAction(CombatActionKind.UseFeature, barbarian.Id, FeatureId: "reckless-attack-2"),
            new CombatContext(content),
            RngState.Create(2));
        Assert.True(reckless.Success, reckless.Error);
        Assert.True(ClassFeatureRules.HasFeatureEffect(reckless.State.Combatants[barbarian.Id].ActiveEffects, "reckless-attack-2"));
        _ = monsterId;
    }

    [Fact]
    public void FighterActionSurge_GrantsExtraActionAndSpendsUses()
    {
        var content = this.Content;
        var fighter = this.characters.CreateCharacter("fighter", 2);
        var (combat, _) = StartCombat(content, fighter);
        var result = CombatRules.Apply(
            combat,
            new CombatAction(CombatActionKind.UseFeature, fighter.Id, FeatureId: "action-surge-one-use-2"),
            new CombatContext(content),
            RngState.Create(3));
        Assert.True(result.Success, result.Error);
        Assert.Equal(2, result.State.Allowances[fighter.Id].Actions);
        Assert.Equal(0, ClassFeatureRules.GetRemainingResourceUses(result.State.Combatants[fighter.Id].Character!, content, "action-surge-one-use-2"));
    }

    [Fact]
    public void RogueSteadyAimAndMonkFlurrySpendAllownancesAndFocus()
    {
        var content = this.Content;
        var rogue = this.characters.CreateCharacter("rogue", 7, new AbilityScores(10, 18, 12, 10, 10, 12));
        var (rogueCombat, _) = StartCombat(content, rogue);
        var aim = CombatRules.Apply(
            rogueCombat,
            new CombatAction(CombatActionKind.UseFeature, rogue.Id, FeatureId: "steady-aim-3"),
            new CombatContext(content),
            RngState.Create(4));
        Assert.True(aim.Success, aim.Error);
        Assert.True(ClassFeatureRules.HasFeatureEffect(aim.State.Combatants[rogue.Id].ActiveEffects, "steady-aim-3"));
        Assert.Equal(0, aim.State.Allowances[rogue.Id].BonusActions);
        Assert.Equal(0, aim.State.Allowances[rogue.Id].MovementFeet);

        var monk = this.characters.CreateCharacter("monk", 5, new AbilityScores(10, 18, 12, 10, 16, 8));
        var (monkCombat, monsterId) = StartCombat(content, monk);
        var flurry = CombatRules.Apply(
            monkCombat,
            new CombatAction(
                CombatActionKind.UseFeature,
                monk.Id,
                TargetId: monsterId,
                FeatureId: "monks-focus-2",
                FeatureOptionId: "flurry-of-blows"),
            new CombatContext(content),
            RngState.Create(5));
        Assert.True(flurry.Success, flurry.Error);
        Assert.Equal(4, ClassFeatureRules.GetRemainingResourceUses(flurry.State.Combatants[monk.Id].Character!, content, "monks-focus-2"));
        Assert.True(flurry.Events!.Count(ev => ev.Kind == "attack_roll") >= 2);
    }

    [Fact]
    public void MonkWholenessOfBody_HealsAndExpendsUsesOutsideCombat()
    {
        var content = this.Content;
        var monk = WithSubclass(
            this.characters.CreateCharacter("monk", 6, new AbilityScores(10, 16, 12, 10, 16, 8)),
            "monk",
            "warrior-of-the-open-hand");
        monk = monk with { CurrentHp = 5 };
        var state = CreateState(monk);
        var result = ClassFeatureRules.TryActivateExploration(
            state,
            content,
            monk.Id,
            new ClassFeatureActivation("wholeness-of-body"));
        Assert.True(result.Success, result.Error);
        Assert.True(result.State.Characters[monk.Id].CurrentHp > 5);
        Assert.True(ClassFeatureRules.GetRemainingResourceUses(result.State.Characters[monk.Id], content, "wholeness-of-body") <
                    ClassFeatureRules.GetRemainingResourceUses(monk, content, "wholeness-of-body"));
    }

    [Fact]
    public void ClericChannelDivinityAndPaladinLayOnHands_HealAndSpendPools()
    {
        var content = this.Content;
        var cleric = this.characters.CreateCharacter("cleric", 5, new AbilityScores(10, 12, 14, 10, 18, 10));
        var ally = this.characters.CreateCharacter("fighter", 3, name: "Ally") with { CurrentHp = 5 };
        var state = CreateState(cleric, ally);
        var spark = ClassFeatureRules.TryActivateExploration(
            state,
            content,
            cleric.Id,
            new ClassFeatureActivation("channel-divinity-2", TargetId: ally.Id, OptionId: "divine-spark"));
        Assert.True(spark.Success, spark.Error);
        Assert.True(spark.State.Characters[ally.Id].CurrentHp > 5);
        Assert.Equal(1, ClassFeatureRules.GetRemainingResourceUses(spark.State.Characters[cleric.Id], content, "channel-divinity-2"));

        var paladin = this.characters.CreateCharacter("paladin", 5, new AbilityScores(16, 10, 14, 10, 10, 16)) with { CurrentHp = 10 };
        var paladinState = CreateState(paladin);
        var lay = ClassFeatureRules.TryActivateExploration(
            paladinState,
            content,
            paladin.Id,
            new ClassFeatureActivation("lay-on-hands-1", Amount: 12));
        Assert.True(lay.Success, lay.Error);
        Assert.Equal(22, lay.State.Characters[paladin.Id].CurrentHp);
        Assert.Equal(13, ClassFeatureRules.GetRemainingResourceUses(lay.State.Characters[paladin.Id], content, "lay-on-hands-1"));
    }

    [Fact]
    public void DruidWildShape_FighterSecondWindAndPaladinAuras_WorkInCoreRules()
    {
        var content = this.Content;
        var druid = this.characters.CreateCharacter("druid", 2, new AbilityScores(10, 14, 12, 10, 16, 10));
        var form = ClassFeatureRules.GetWildShapeFormIds(content)[0];
        var shape = ClassFeatureRules.TryActivateExploration(
            CreateState(druid),
            content,
            druid.Id,
            new ClassFeatureActivation("wild-shape-2", OptionId: form));
        Assert.True(shape.Success, shape.Error);
        Assert.Contains(shape.State.Characters[druid.Id].ActiveEffects, effect => effect.Id.StartsWith(ClassFeatureRules.FeatureEffectId("wild-shape-2"), StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, ClassFeatureRules.GetRemainingResourceUses(shape.State.Characters[druid.Id], content, "wild-shape-2"));

        var fighter = this.characters.CreateCharacter("fighter", 2, new AbilityScores(16, 12, 14, 10, 10, 10)) with { CurrentHp = 3 };
        var secondWind = ClassFeatureRules.TryActivateExploration(CreateState(fighter), content, fighter.Id, new ClassFeatureActivation("second-wind-1"));
        Assert.True(secondWind.Success, secondWind.Error);
        Assert.True(secondWind.State.Characters[fighter.Id].CurrentHp > 3);

        var paladin = this.characters.CreateCharacter("paladin", 6, new AbilityScores(16, 10, 14, 10, 10, 18));
        var (combat, _) = StartCombat(content, paladin);
        var expectedBonus = paladin.AbilityScores.Modifier(Ability.Constitution) + paladin.AbilityScores.Modifier(Ability.Charisma);
        Assert.Equal(expectedBonus, combat.Combatants[paladin.Id].SavingThrowBonuses[Ability.Constitution]);
    }

    [Fact]
    public void SorcererFontOfMagic_WarlockMagicalCunningAndWizardArcaneRecovery_RecoverOrConvertSlots()
    {
        var content = this.Content;
        var sorcerer = this.characters.CreateCharacter("sorcerer", 5, new AbilityScores(10, 14, 12, 10, 10, 18));
        sorcerer = sorcerer with
        {
            Spellcasting = sorcerer.Spellcasting with { SlotsRemaining = new Dictionary<int, int> { [1] = 3 } },
        };
        var created = ClassFeatureRules.TryActivateExploration(
            CreateState(sorcerer),
            content,
            sorcerer.Id,
            new ClassFeatureActivation("font-of-magic-2", OptionId: "create-slot", SlotLevels: new[] { 1 }));
        Assert.True(created.Success, created.Error);
        Assert.Equal(3, ClassFeatureRules.GetRemainingResourceUses(created.State.Characters[sorcerer.Id], content, "sorcery-points"));
        Assert.Equal(4, created.State.Characters[sorcerer.Id].Spellcasting.SlotsRemaining[1]);

        var warlock = this.characters.CreateCharacter("warlock", 2, new AbilityScores(10, 12, 14, 10, 10, 16));
        var maxPact = ProgressionRules.GetClassSpellSlots(warlock, content, "warlock");
        warlock = warlock with
        {
            Spellcasting = warlock.Spellcasting with { SlotsRemaining = maxPact.ToDictionary(pair => pair.Key, _ => 0) },
        };
        var cunning = ClassFeatureRules.TryActivateExploration(CreateState(warlock), content, warlock.Id, new ClassFeatureActivation("magical-cunning-2"));
        Assert.True(cunning.Success, cunning.Error);
        Assert.True(cunning.State.Characters[warlock.Id].Spellcasting.SlotsRemaining.Values.Sum() >= 1);

        var wizard = this.characters.CreateCharacter("wizard", 4, new AbilityScores(10, 14, 12, 18, 12, 10));
        wizard = wizard with
        {
            Spellcasting = wizard.Spellcasting with { SlotsRemaining = new Dictionary<int, int> { [1] = 1, [2] = 0 } },
        };
        var recovery = ClassFeatureRules.TryActivateExploration(
            CreateState(wizard),
            content,
            wizard.Id,
            new ClassFeatureActivation("arcane-recovery-1", SlotLevels: new[] { 1 }));
        Assert.True(recovery.Success, recovery.Error);
        Assert.Equal(3, recovery.State.Characters[wizard.Id].Spellcasting.SlotsRemaining[1]);
        Assert.Equal(0, ClassFeatureRules.GetRemainingResourceUses(recovery.State.Characters[wizard.Id], content, "arcane-recovery-1"));
        var secondRecovery = ClassFeatureRules.TryActivateExploration(
            CreateState(recovery.State.Characters[wizard.Id]),
            content,
            wizard.Id,
            new ClassFeatureActivation("arcane-recovery-1", SlotLevels: new[] { 1 }));
        Assert.False(secondRecovery.Success);
    }

    [Fact]
    public void RogueReliableTalentSlipperyMindAndDraconicResilience_ApplyPassiveRules()
    {
        var content = this.Content;
        var rogue = this.characters.CreateCharacter("rogue", 15) with
        {
            ProficiencyGrants = new[] { new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.SleightOfHand, "test") },
        };
        var context = ClassFeatureRules.CreateCheckContext(rogue, content);
        Assert.True(context.ReliableTalent);
        var check = SkillRules.RollSkillCheck(context, SkillIds.SleightOfHand, 5, null, RngState.Create(1));
        Assert.True(check.NaturalRoll >= 10);

        var sheet = CharacterSheet.FromCharacter(rogue, content);
        Assert.Contains(Ability.Wisdom, sheet.Proficiencies.SavingThrows);
        Assert.Contains(Ability.Charisma, sheet.Proficiencies.SavingThrows);

        var sorcerer = this.characters.CreateCharacter("sorcerer", 3, new AbilityScores(10, 14, 12, 10, 10, 16));
        sorcerer = sorcerer with
        {
            Progression = sorcerer.Progression with
            {
                SubclassByClass = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["sorcerer"] = "draconic-sorcery" },
            },
        };
        var sorcererSheet = CharacterSheet.FromCharacter(sorcerer, content);
        Assert.Equal(sorcerer.MaxHp + 9, sorcererSheet.MaxHp);
        Assert.Equal(10 + sorcerer.AbilityScores.Modifier(Ability.Dexterity) + sorcerer.AbilityScores.Modifier(Ability.Charisma), sorcererSheet.ArmorClass);
    }

    [Fact]
    public void ClassActionsAndOnHitOptions_AreExposedForEveryClassWithRuntimeContent()
    {
        var content = this.Content;
        foreach (var classId in content.Classes.Keys)
        {
            var character = this.characters.CreateCharacter(classId, 20);
            var actions = ClassFeatureRules.GetFeatureActions(character, content);
            Assert.NotEmpty(actions);
        }

        var rogue = this.characters.CreateCharacter("rogue", 14);
        var cunning = ClassFeatureRules.GetFeatureActions(rogue, content).Where(action => action.Activation == "on-hit").ToArray();
        Assert.Contains(cunning, action => action.Id == "cunning-poison");
        Assert.Contains(cunning, action => action.Id == "cunning-knockout");
        var thief = WithSubclass(rogue, "rogue", "thief");
        Assert.Contains(ClassFeatureRules.GetFeatureActions(thief, content), action => action.Id == "fast-hands");

        var ranger = this.characters.CreateCharacter("ranger", 14);
        Assert.Equal(3, ClassFeatureRules.GetRemainingResourceUses(ranger, content, "favored-enemy-1"));
        Assert.Equal(6, ClassFeatureRules.GetMartialArtsDieSides(rogue));
        Assert.Equal(8, ClassFeatureRules.GetMartialArtsDieSides(this.characters.CreateCharacter("monk", 5)));
        Assert.Equal(12, ClassFeatureRules.GetMartialArtsDieSides(this.characters.CreateCharacter("monk", 17)));
    }

    [Fact]
    public void ThiefReflexesAndSecondStoryWork_ExposeExpectedRuntimeMechanics()
    {
        var content = this.Content;
        var thief = WithSubclass(this.characters.CreateCharacter("rogue", 17), "rogue", "thief");
        var start = CombatRules.StartCombat(
            CreateState(thief),
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 500) });
        Assert.True(start.Success, start.Error);
        Assert.Equal(2, start.Combat.InitiativeOrder.Count(id => id == thief.Id));
        Assert.Equal(ExplorationRules.GetCharacterSpeed(thief, content), ExplorationRules.GetCharacterClimbSpeed(thief, content));

        var ranger = this.characters.CreateCharacter("ranger", 6);
        var rangerEffects = CharacterEffectRules.Derive(ranger, content);
        Assert.True(rangerEffects.ClimbSpeedEqualsBaseSpeed);
        Assert.True(rangerEffects.SwimSpeedEqualsBaseSpeed);
    }

    [Fact]
    public void ThiefUseMagicDevice_GrantsFourthAttunementAndScrollRules()
    {
        var content = this.Content;
        var rogue = WithSubclass(this.characters.CreateCharacter("rogue", 13), "rogue", "thief");
        Assert.Equal(4, ClassFeatureRules.GetMaxAttunedItems(rogue, content));
        Assert.True(ClassFeatureRules.PreservesMagicItemCharge(rogue, content, 6));
        Assert.False(ClassFeatureRules.PreservesMagicItemCharge(rogue, content, 5));
        var lowScroll = ClassFeatureRules.GetScrollUseRule(rogue, content, 1);
        Assert.True(lowScroll.Allowed);
        Assert.False(lowScroll.RequiresArcanaCheck);
        var highScroll = ClassFeatureRules.GetScrollUseRule(rogue, content, 4);
        Assert.True(highScroll.Allowed);
        Assert.True(highScroll.RequiresArcanaCheck);
        Assert.Equal(14, highScroll.Dc);
        Assert.True(highScroll.DestroysOnFailure);
    }

    private static Character WithSubclass(Character character, string classId, string subclassId)
        => character with
        {
            Progression = character.Progression with
            {
                SubclassByClass = new Dictionary<string, string>(character.Progression.SubclassByClass, StringComparer.OrdinalIgnoreCase)
                {
                    [classId] = subclassId,
                },
            },
        };

    private static GameState CreateState(params Character[] characters)
    {
        var active = characters.Select(character => new PartyMember(character.Id, character.OwnerId)).ToArray();
        return new GameState(
            Guid.NewGuid(),
            new Party(active, active),
            characters.ToDictionary(character => character.Id),
            GameClock.Zero,
            RngState.Create(42),
            Exploration: new ExplorationState
            {
                Positions = characters.Select((character, index) => (character.Id, new GridPosition(index, index))).ToDictionary(pair => pair.Id, pair => pair.Item2),
            });
    }

    private static (CombatState Combat, Guid MonsterId) StartCombat(GameContent content, Character character)
    {
        var state = CreateState(character);
        var start = CombatRules.StartCombat(state, content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), HpOverride: 500) });
        Assert.True(start.Success, start.Error);
        var combat = start.Combat;
        var monsterId = combat.Combatants.Values.Single(combatant => !combatant.IsPlayerCharacter).Id;
        combat = combat.WithCombatant(combat.Combatants[character.Id] with { Position = new GridPosition(0, 0) });
        var allowances = new Dictionary<Guid, CombatantAllowances>
        {
            [character.Id] = CombatantAllowances.ForTurn(combat.Combatants[character.Id].Speed),
            [monsterId] = CombatantAllowances.None,
        };
        return (combat with
        {
            InitiativeOrder = new[] { character.Id, monsterId },
            CurrentTurnIndex = 0,
            Allowances = allowances,
            Phase = CombatPhase.Active,
        }, monsterId);
    }
}

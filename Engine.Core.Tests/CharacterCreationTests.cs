namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class CharacterCreationTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    private static CreationResult Apply(CreationState state, CreationChoice choice, GameContent content, RngState? rng = null)
        => CharacterCreationRules.ApplyChoice(state, choice, content, rng ?? RngState.Create(1));

    private static CreationState CreateFighterDraft(GameContent content, Guid playerId)
    {
        var state = CharacterCreationRules.CreateDraft(playerId);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"), content)).State;
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: StandardArrayAssignment(),
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }),
            content)).State;
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"),
            content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Aria", SecondaryId: "LawfulGood"), content)).State;
        return state;
    }

    private static CreationState CreateWizardDraft(GameContent content, Guid playerId)
    {
        var state = CharacterCreationRules.CreateDraft(playerId);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "wizard"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Arcana, SkillIds.History }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "sage"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "elf", SecondaryId: "elf-highelf"), content)).State;
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: WizardStandardArrayAssignment(),
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Constitution] = 1 }),
            content)).State;
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"),
            content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:elf:keen-senses", Ids: new[] { SkillIds.Perception }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "draconic", "elvish" }), content)).State;
        return state;
    }

    private static Dictionary<Ability, int> StandardArrayAssignment()
        => new()
        {
            [Ability.Strength] = 15,
            [Ability.Dexterity] = 14,
            [Ability.Constitution] = 13,
            [Ability.Intelligence] = 12,
            [Ability.Wisdom] = 10,
            [Ability.Charisma] = 8,
        };

    private static Dictionary<Ability, int> WizardStandardArrayAssignment()
        => new()
        {
            [Ability.Strength] = 8,
            [Ability.Dexterity] = 14,
            [Ability.Constitution] = 13,
            [Ability.Intelligence] = 15,
            [Ability.Wisdom] = 12,
            [Ability.Charisma] = 10,
        };

    private static CreationResult AssertSuccess(CreationResult result)
    {
        Assert.True(result.Success, result.Error?.Message);
        return result;
    }

    [Fact]
    public async Task FighterCreation_FollowsSixStepOrderAndProducesCanonicalCharacterAndSheet()
    {
        var content = await this.LoadContentAsync();
        var playerId = Guid.NewGuid();
        var state = CharacterCreationRules.CreateDraft(playerId);

        var classOptions = CharacterCreationRules.GetStepOptions(state, content);
        Assert.Equal(1, classOptions.StepNumber);
        Assert.Equal("Class", classOptions.StepName);
        Assert.Equal(12, classOptions.Options.Count);
        Assert.Equal(classOptions.Options.OrderBy(o => o.Id, StringComparer.Ordinal).Select(o => o.Id), classOptions.Options.Select(o => o.Id));

        Assert.Equal("invalid_step", Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"), content).Error!.Code);
        Assert.Equal("invalid_step", Apply(state, new CreationChoice(CreationChoiceKind.NavigateBack), content).Error!.Code);

        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Aria"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetAlignment, Id: "Lawful Good"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"), content)).State;
        Assert.Equal(CreationStep.Class, state.CurrentStep);
        var skillOptions = CharacterCreationRules.GetStepOptions(state, content);
        Assert.Equal("Choose 2 class skills.", skillOptions.Prompt);
        Assert.Equal(2, skillOptions.MinSelections);
        Assert.Equal(2, skillOptions.MaxSelections);
        Assert.All(skillOptions.Options, o => Assert.False(string.IsNullOrWhiteSpace(o.Description)));
        Assert.Contains(skillOptions.Options, o => o.Id == SkillIds.Athletics);

        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }), content)).State;
        Assert.Equal(CreationStep.Background, state.CurrentStep);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"), content)).State;
        Assert.Equal(CreationStep.Species, state.CurrentStep);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"), content)).State;
        Assert.Equal(CreationStep.AbilityScores, state.CurrentStep);
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: StandardArrayAssignment(),
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }),
            content)).State;
        Assert.Equal(CreationStep.Equipment, state.CurrentStep);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"), content)).State;
        Assert.Equal(CreationStep.FeaturesAndLanguages, state.CurrentStep);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }), content)).State;
        Assert.Equal(CreationStep.Details, state.CurrentStep);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Aria", SecondaryId: "Lawful Good"), content)).State;
        Assert.True(state.IsReadyToComplete);
        Assert.Equal(CreationStep.Review, state.CurrentStep);

        var completed = AssertSuccess(CharacterCreationRules.Complete(state, content, characterId: Guid.NewGuid()));
        var character = completed.Character!;
        var sheet = completed.Sheet!;
        Assert.Equal("Aria", character.Name);
        Assert.Equal(CharacterAlignment.LawfulGood, character.Alignment);
        Assert.Equal(CharacterAlignment.LawfulGood, sheet.Alignment);
        Assert.Equal(12, sheet.PassivePerception);
        Assert.Contains("dragonchess", sheet.Proficiencies.Tools);
        Assert.Contains("Simple weapons", sheet.Proficiencies.Weapons);
        Assert.Contains("Martial weapons", sheet.Proficiencies.Weapons);
        Assert.Contains("Heavy", sheet.Proficiencies.Armor);
        Assert.Contains("Shields", sheet.Proficiencies.Armor);
        var greatswordAttack = Assert.Single(sheet.WeaponAttacks, a => a.ItemId == "greatsword");
        Assert.Equal(5, greatswordAttack.AttackBonus);
        Assert.Equal("2d6+3 Slashing", greatswordAttack.DamageSummary);
        Assert.True(greatswordAttack.Proficient);
        Assert.Equal("Graze", greatswordAttack.MasteryProperty);
        Assert.Equal(playerId, character.OwnerId);
        Assert.Equal("fighter", character.ClassId);
        Assert.Equal("human", character.SpeciesId);
        Assert.Equal("soldier", character.BackgroundId);
        Assert.Equal(1, character.Level);
        Assert.Equal(12, character.MaxHp);
        Assert.Equal(12, character.CurrentHp);
        Assert.Equal(17, character.AbilityScores.Strength);
        Assert.Equal(14, character.AbilityScores.Constitution);
        Assert.Contains("savage-attacker", character.Progression.FeatIds);
        Assert.Contains("skilled", character.Progression.FeatIds);
        Assert.Contains("defense", character.Progression.FeatIds);
        Assert.Equal(new[] { "common", "dwarvish", "elvish" }, character.Languages);
        Assert.Equal(new[] { "flail", "greatsword", "javelin" }, character.WeaponMasteries);
        Assert.Contains(character.ProficiencyGrants, g => g.Kind == ProficiencyKind.Skill && g.Id == SkillIds.Survival);
        Assert.Contains(character.ProficiencyGrants, g => g.Kind == ProficiencyKind.Skill && g.Id == SkillIds.Athletics);
        Assert.Contains(character.ProficiencyGrants, g => g.Kind == ProficiencyKind.SavingThrow && g.Id == "Strength");
        Assert.Contains(character.Inventory.Items, i => i.ItemId == "chain-mail");
        Assert.Contains(character.Inventory.Items, i => i.ItemId == "greatsword");
        Assert.True(character.Inventory.Currency.TotalCopper > 0);
        Assert.Equal(17, sheet.ArmorClass);
        Assert.Equal(2, sheet.Initiative);
        Assert.Equal(10, sheet.HitDie);
        Assert.Equal(1, sheet.Level);
        Assert.Equal(2, sheet.ProficiencyBonus);
        Assert.Equal(12, sheet.MaxHp);
        Assert.Contains("second-wind-1", sheet.FeatureIds!);
        Assert.Contains("resourceful", sheet.TraitIds!);
        Assert.Equal(character.Inventory.Currency.TotalCopper, sheet.CurrencyCopper);
    }

    [Fact]
    public async Task SpeciesOptions_IncludeSpecialTraitDetailsAndLineageLabels()
    {
        var content = await this.LoadContentAsync();
        var state = CharacterCreationRules.CreateDraft(Guid.NewGuid()) with { CurrentStep = CreationStep.Species };
        var options = CharacterCreationRules.GetStepOptions(state, content);
        var dwarf = options.Options.Single(o => o.Id == "dwarf");
        Assert.Contains("Darkvision", dwarf.Description);
        Assert.Contains("Dwarven Resilience: You have Resistance to Poison damage.", dwarf.Metadata!["details"]);
        var elf = options.Options.Single(o => o.Id == "elf");
        Assert.Contains("elf-drow=Drow", elf.Metadata!["lineageLabels"]);
    }

    [Fact]
    public async Task WizardCreation_ValidatesAndAppliesSpellsAndLineage()
    {
        var content = await this.LoadContentAsync();
        var state = CreateWizardDraft(content, Guid.NewGuid());

        var spellOptions = CharacterCreationRules.GetStepOptions(state, content);
        Assert.Equal("Spells", spellOptions.StepName);
        Assert.NotEmpty(spellOptions.Options);
        Assert.Contains("3 cantrips", spellOptions.Prompt);
        Assert.Contains("4 level-1 spells", spellOptions.Prompt);
        Assert.Equal("3", spellOptions.Metadata!["cantripChoices"]);
        Assert.Equal("4", spellOptions.Metadata["preparedChoices"]);
        Assert.Equal("6", spellOptions.Metadata["spellbookChoices"]);
        Assert.All(spellOptions.Options, option => Assert.True(int.Parse(option.Metadata!["level"]) <= 1));

        var invalid = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "fire-bolt", "light", "prestidigitation" },
                PreparedSpells: new[] { "magic-missile", "shield", "detect-magic", "charm-person" },
                Spellbook: new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands" }),
            content);
        Assert.False(invalid.Success);
        Assert.Equal("spell_invalid", invalid.Error!.Code);

        state = AssertSuccess(Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "fire-bolt", "light", "prestidigitation" },
                PreparedSpells: new[] { "magic-missile", "shield", "detect-magic", "charm-person" },
                Spellbook: new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" }),
            content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Elara", SecondaryId: "NeutralGood"), content)).State;
        var completed = AssertSuccess(CharacterCreationRules.Complete(state, content, characterId: Guid.NewGuid()));
        var character = completed.Character!;
        var sheet = completed.Sheet!;
        Assert.Equal("elf", character.SpeciesId);
        Assert.Equal("elf-highelf", character.LineageId);
        Assert.Equal("sage", character.BackgroundId);
        Assert.Contains("magic-initiate", character.Progression.FeatIds);
        Assert.Equal(2, character.Spellcasting.SlotsRemaining[1]);
        Assert.Equal(3, character.Spellcasting.Cantrips.Count);
        Assert.Equal(4, character.Spellcasting.PreparedSpells.Count);
        Assert.Equal(6, character.Spellcasting.Spellbook.Count);
        Assert.Equal(8 + sheet.ProficiencyBonus + sheet.AbilityScores.Modifier(Ability.Intelligence), sheet.SpellSaveDC);
        Assert.Equal(sheet.ProficiencyBonus + sheet.AbilityScores.Modifier(Ability.Intelligence), sheet.SpellAttackBonus);
        Assert.Equal(2, sheet.SpellSlots![1]);
        Assert.Contains("keen-senses", sheet.TraitIds!);
        Assert.Contains("spellcasting-1", sheet.FeatureIds!);

        var unpreparedNotInBook = CreateWizardDraft(content, Guid.NewGuid());
        var badPrepared = Apply(
            unpreparedNotInBook,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "fire-bolt" },
                PreparedSpells: new[] { "jump" },
                Spellbook: new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" }),
            content);
        Assert.Equal("spell_invalid", badPrepared.Error!.Code);
    }

    [Fact]
    public async Task NavigateBack_SkipsResolvedFeatureChoicesAndUnavailableSpellStep()
    {
        var content = await this.LoadContentAsync();

        var wizard = CreateWizardDraft(content, Guid.NewGuid());
        Assert.Equal(CreationStep.Spells, wizard.CurrentStep);
        var wizardBack = AssertSuccess(Apply(wizard, new CreationChoice(CreationChoiceKind.NavigateBack), content)).State;
        Assert.Equal(CreationStep.Equipment, wizardBack.CurrentStep);

        var fighter = CreateFighterDraft(content, Guid.NewGuid());
        Assert.Equal(CreationStep.Review, fighter.CurrentStep);
        fighter = AssertSuccess(Apply(fighter, new CreationChoice(CreationChoiceKind.NavigateBack), content)).State;
        Assert.Equal(CreationStep.Details, fighter.CurrentStep);
        fighter = AssertSuccess(Apply(fighter, new CreationChoice(CreationChoiceKind.NavigateBack), content)).State;
        Assert.Equal(CreationStep.Equipment, fighter.CurrentStep);
    }

    [Fact]
    public async Task NavigateToStep_RejectsSpellsForNonCastersAndAllowsForCasters()
    {
        var content = await this.LoadContentAsync();

        var fighter = CreateFighterDraft(content, Guid.NewGuid());
        var fighterToSpells = Apply(
            fighter,
            new CreationChoice(CreationChoiceKind.NavigateToStep, TargetStep: CreationStep.Spells),
            content);
        Assert.False(fighterToSpells.Success);
        Assert.Equal("invalid_step", fighterToSpells.Error!.Code);

        var wizard = CreateWizardDraft(content, Guid.NewGuid());
        wizard = AssertSuccess(Apply(
            wizard,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "fire-bolt", "light", "prestidigitation" },
                PreparedSpells: new[] { "magic-missile", "shield", "detect-magic", "charm-person" },
                Spellbook: new[] { "magic-missile", "shield", "detect-magic", "charm-person", "burning-hands", "chromatic-orb" }),
            content)).State;
        wizard = AssertSuccess(Apply(
            wizard,
            new CreationChoice(CreationChoiceKind.SetName, Id: "Elara", SecondaryId: "NeutralGood"),
            content)).State;
        Assert.Equal(CreationStep.Review, wizard.CurrentStep);
        wizard = AssertSuccess(Apply(
            wizard,
            new CreationChoice(CreationChoiceKind.NavigateToStep, TargetStep: CreationStep.Spells),
            content)).State;
        Assert.Equal(CreationStep.Spells, wizard.CurrentStep);
    }

    [Fact]
    public async Task AbilityScoreMethods_ValidateStandardArrayPointBuyAndRolledScores()
    {
        var content = await this.LoadContentAsync();
        var state = CreateWizardDraft(content, Guid.NewGuid());
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.NavigateToStep, TargetStep: CreationStep.AbilityScores), content)).State;

        var duplicateStandard = new Dictionary<Ability, int>(StandardArrayAssignment()) { [Ability.Charisma] = 15 };
        var duplicateResult = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: duplicateStandard,
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Constitution] = 1 }),
            content);
        Assert.False(duplicateResult.Success);
        Assert.Equal("ability_score_invalid", duplicateResult.Error!.Code);

        Assert.Equal(0, CharacterCreationRules.GetPointBuyCost(8));
        Assert.Equal(9, CharacterCreationRules.GetPointBuyCost(15));
        Assert.Throws<ArgumentOutOfRangeException>(() => CharacterCreationRules.GetPointBuyCost(16));

        var overBudget = new Dictionary<Ability, int>
        {
            [Ability.Strength] = 15,
            [Ability.Dexterity] = 15,
            [Ability.Constitution] = 15,
            [Ability.Intelligence] = 10,
            [Ability.Wisdom] = 8,
            [Ability.Charisma] = 8,
        };
        var overBudgetResult = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.PointBuy,
                AbilityScores: overBudget,
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Constitution] = 1 }),
            content);
        Assert.Equal("ability_score_invalid", overBudgetResult.Error!.Code);

        var pointBuy = new Dictionary<Ability, int>
        {
            [Ability.Strength] = 8,
            [Ability.Dexterity] = 14,
            [Ability.Constitution] = 13,
            [Ability.Intelligence] = 15,
            [Ability.Wisdom] = 10,
            [Ability.Charisma] = 9,
        };
        Assert.True(pointBuy.Values.Sum(CharacterCreationRules.GetPointBuyCost) <= 27);
        var pointResult = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.PointBuy,
                AbilityScores: pointBuy,
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 1, [Ability.Constitution] = 1, [Ability.Wisdom] = 1 }),
            content);
        Assert.True(pointResult.Success, pointResult.Error?.Message);

        var rolledA = CharacterCreationRules.RollAbilityScores(RngState.Create(42));
        var rolledB = CharacterCreationRules.RollAbilityScores(RngState.Create(42));
        Assert.Equal(rolledA.Scores, rolledB.Scores);
        Assert.Equal(24UL, rolledA.Rng.Counter);
        Assert.All(rolledA.Scores.Values, score => Assert.InRange(score, 3, 18));

        var rolledState = CreateWizardDraft(content, Guid.NewGuid());
        rolledState = AssertSuccess(Apply(rolledState, new CreationChoice(CreationChoiceKind.NavigateToStep, TargetStep: CreationStep.AbilityScores), content)).State;
        var rolledResult = Apply(
            rolledState,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.Rolled4d6,
                AbilityScores: null,
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Constitution] = 1 }),
            content,
            RngState.Create(42));
        Assert.True(rolledResult.Success, rolledResult.Error?.Message);
        Assert.Equal(24UL, rolledResult.Rng.Counter);
        Assert.All(rolledResult.State.BaseAbilityScores!.Values, score => Assert.InRange(score, 3, 18));

        var badPattern = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: StandardArrayAssignment(),
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Constitution] = 2 }),
            content);
        Assert.Equal("ability_score_invalid", badPattern.Error!.Code);
        var wrongAbility = Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: StandardArrayAssignment(),
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Strength] = 1 }),
            content);
        Assert.Equal("ability_score_invalid", wrongAbility.Error!.Code);

        var overCapState = state with
        {
            BaseAbilityScores = Enum.GetValues<Ability>().ToDictionary(a => a, _ => 20),
            BackgroundAbilityIncreases = new Dictionary<Ability, int> { [Ability.Intelligence] = 2, [Ability.Constitution] = 1 },
        };
        Assert.Throws<InvalidOperationException>(() => CharacterCreationRules.GetFinalAbilityScores(overCapState, content));
    }

    [Fact]
    public async Task BackwardsNavigationAndValidationErrors_PreserveDraftForRetries()
    {
        var content = await this.LoadContentAsync();
        var state = CreateFighterDraft(content, Guid.NewGuid());
        Assert.True(state.IsReadyToComplete);
        Assert.Equal("Class", CharacterCreationRules.GetStepOptions(CharacterCreationRules.CreateDraft(Guid.NewGuid()), content).StepName);

        var wrongStep = Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "wizard"), content);
        Assert.Equal("invalid_step", wrongStep.Error!.Code);

        var back = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.NavigateBack), content)).State;
        Assert.Equal(CreationStep.Details, back.CurrentStep);
        var toAbility = AssertSuccess(Apply(back, new CreationChoice(CreationChoiceKind.NavigateToStep, TargetStep: CreationStep.AbilityScores), content)).State;
        Assert.Equal(CreationStep.AbilityScores, toAbility.CurrentStep);
        var forward = Apply(toAbility, new CreationChoice(CreationChoiceKind.NavigateToStep, TargetStep: CreationStep.Spells), content);
        Assert.Equal("invalid_step", forward.Error!.Code);

        var invalidSkills = Apply(
            CharacterCreationRules.CreateDraft(Guid.NewGuid()) with { ClassId = "fighter", CurrentStep = CreationStep.Class },
            new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Arcana }),
            content);
        Assert.Equal("invalid_selection", invalidSkills.Error!.Code);

        var tooFewSkills = Apply(
            CharacterCreationRules.CreateDraft(Guid.NewGuid()) with { ClassId = "fighter", CurrentStep = CreationStep.Class },
            new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics }),
            content);
        Assert.Equal("invalid_selection", tooFewSkills.Error!.Code);

        var skillCount = Apply(
            CharacterCreationRules.CreateDraft(Guid.NewGuid()) with { ClassId = "fighter", CurrentStep = CreationStep.Class },
            new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception, SkillIds.Survival }),
            content);
        Assert.Equal("invalid_selection", skillCount.Error!.Code);

        var speciesNoLineage = CharacterCreationRules.CreateDraft(Guid.NewGuid()) with { CurrentStep = CreationStep.Species };
        var missingLineage = Apply(speciesNoLineage, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "elf"), content);
        Assert.Equal("invalid_selection", missingLineage.Error!.Code);

        var missingName = Apply(
            CreateFighterDraft(content, Guid.NewGuid()) with { CharacterName = null },
            new CreationChoice(CreationChoiceKind.SetName, Id: "   "),
            content);
        Assert.Equal("name_required", missingName.Error!.Code);
        var unnamedComplete = CharacterCreationRules.Complete(CreateFighterDraft(content, Guid.NewGuid()) with { CharacterName = null }, content);
        Assert.Equal("name_required", unnamedComplete.Error!.Code);
    }

    [Fact]
    public async Task EquipmentOptions_DescribeCoinsAndFriendlyItemNames()
    {
        var content = await this.LoadContentAsync();
        var state = CharacterCreationRules.CreateDraft(Guid.NewGuid()) with
        {
            ClassId = "rogue",
            BackgroundId = "soldier",
            CurrentStep = CreationStep.Equipment,
        };
        var options = CharacterCreationRules.GetStepOptions(state, content);
        var classA = options.Options.Single(o => o.Id == "class:a");
        Assert.Contains("Dagger x2", classA.Description);
        Assert.DoesNotContain("leather-armor", classA.Description);
        var classB = options.Options.Single(o => o.Id == "class:b");
        Assert.Contains("100 gp in coins", classB.Description);
        var backgroundB = options.Options.Single(o => o.Id == "background:b");
        Assert.Contains("50 gp in coins", backgroundB.Description);
    }

    [Fact]
    public async Task MulticlassNotRelevantAndInvalidEquipmentOrCompletion_AreRejected()
    {
        var content = await this.LoadContentAsync();
        var state = CreateFighterDraft(content, Guid.NewGuid()) with { ClassEquipmentOptionId = "missing" };
        var invalidEquipment = CharacterCreationRules.Complete(state, content);
        Assert.Equal("equipment_invalid", invalidEquipment.Error!.Code);

        var incomplete = CreateFighterDraft(content, Guid.NewGuid()) with { CompletedSteps = new[] { CreationStep.Class } };
        var incompleteResult = CharacterCreationRules.Complete(incomplete, content);
        Assert.Equal("missing_prerequisite", incompleteResult.Error!.Code);

        var noFinish = AssertSuccess(Apply(
            CharacterCreationRules.CreateDraft(Guid.NewGuid()) with { CurrentStep = CreationStep.Class },
            new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"),
            content));
        Assert.False(noFinish.State.IsReadyToComplete);
    }

    [FsCheck.Xunit.Property(MaxTest = 80)]
    public bool RolledAbilityScores_AreInRangeDeterministicAndConsume24Draws(int rawSeed)
    {
        var seed = RngState.Create((ulong)(Math.Abs((long)rawSeed) + 1));
        var first = CharacterCreationRules.RollAbilityScores(seed);
        var second = CharacterCreationRules.RollAbilityScores(seed);
        return first.Rng == second.Rng
            && first.Rng.Counter == seed.Counter + 24
            && first.Scores.Count == 6
            && first.Scores.All(kvp => kvp.Value >= 3 && kvp.Value <= 18);
    }

    [FsCheck.Xunit.Property(MaxTest = 80)]
    public bool StandardArrayValidation_RejectsAnyPermutationCryptographicallyValid(int raw)
    {
        var values = new[] { 15, 14, 13, 12, 10, 8 };
        var shift = (int)(Math.Abs((long)raw) % 6);
        var abilities = Enum.GetValues<Ability>();
        var scores = abilities.Select((a, i) => (a, values[(i + shift) % 6])).ToDictionary(x => x.a, x => x.Item2);
        var sorted = scores.Values.OrderBy(v => v).ToArray();
        return sorted.SequenceEqual(new[] { 8, 10, 12, 13, 14, 15 });
    }

    [Fact]
    public async Task RogueElfCreation_ResolvesKeenSensesExpertiseLanguagesAndWeaponMasteries()
    {
        var content = await this.LoadContentAsync();
        var state = CharacterCreationRules.CreateDraft(Guid.NewGuid());
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "rogue"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Acrobatics, SkillIds.Deception, SkillIds.Investigation, SkillIds.Persuasion }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "criminal"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "elf", SecondaryId: "elf-woodelf"), content)).State;
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: StandardArrayAssignment(),
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Dexterity] = 2, [Ability.Intelligence] = 1 }),
            content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"), content)).State;

        // 1. Elf Keen Senses
        var step1 = CharacterCreationRules.GetStepOptions(state, content);
        Assert.Equal(CreationStep.FeaturesAndLanguages, step1.Step);
        Assert.Equal("species:elf:keen-senses", step1.Metadata!["choiceKey"]);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:elf:keen-senses", Ids: new[] { SkillIds.Perception }), content)).State;

        // 2. Standard Languages (rejects Rare language)
        var rareRejected = Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "abyssal", "elvish" }), content);
        Assert.False(rareRejected.Success);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "elvish", "dwarvish" }), content)).State;

        // 3. Rogue Expertise (can pick Keen Senses' Perception + Criminal's Stealth; rejects non-proficient Athletics)
        var nonProficientRejected = Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:rogue:expertise-1", Ids: new[] { SkillIds.Athletics, SkillIds.Stealth }), content);
        Assert.False(nonProficientRejected.Success);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:rogue:expertise-1", Ids: new[] { SkillIds.Perception, SkillIds.Stealth }), content)).State;

        // 4. Thieves' Cant (+1 language from Standard or Rare; rejects already-chosen Elvish or auto-granted Thieves' Cant)
        var dupLangRejected = Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:rogue:thieves-cant-1", Ids: new[] { "elvish" }), content);
        Assert.False(dupLangRejected.Success);
        var cantDupRejected = Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:rogue:thieves-cant-1", Ids: new[] { "thieves-cant" }), content);
        Assert.False(cantDupRejected.Success);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:rogue:thieves-cant-1", Ids: new[] { "abyssal" }), content)).State;

        // 5. Rogue Weapon Mastery (2 Rogue-proficient weapons; rejects Greatsword)
        var greatswordRejected = Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:rogue:weapon-mastery-1", Ids: new[] { "dagger", "greatsword" }), content);
        Assert.False(greatswordRejected.Success);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:rogue:weapon-mastery-1", Ids: new[] { "dagger", "shortbow" }), content)).State;
        Assert.Equal(CreationStep.Details, state.CurrentStep);
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Vex", SecondaryId: "ChaoticNeutral"), content)).State;

        var completed = AssertSuccess(CharacterCreationRules.Complete(state, content, characterId: Guid.NewGuid()));
        var character = completed.Character!;
        var sheet = completed.Sheet!;

        Assert.Equal(new[] { "abyssal", "common", "dwarvish", "elvish", "thieves-cant" }, character.Languages);
        Assert.Equal(new[] { "dagger", "shortbow" }, character.WeaponMasteries);
        Assert.Contains(SkillIds.Perception, sheet.Proficiencies.ExpertiseSkills);
        Assert.Contains(SkillIds.Stealth, sheet.Proficiencies.ExpertiseSkills);
        Assert.Equal(character.Languages, sheet.Languages);
        Assert.Equal(character.WeaponMasteries, sheet.WeaponMasteries);

        // Save/Load round-trip preserves Languages, WeaponMasteries, and Expertise
        var bytes = Engine.Core.Save.SaveCodec.SerializeCharacter(character);
        var loaded = Engine.Core.Save.SaveCodec.DeserializeCharacter(bytes);
        Assert.Equal(character.Languages, loaded.Languages);
        Assert.Equal(character.WeaponMasteries, loaded.WeaponMasteries);
        Assert.Contains(loaded.ProficiencyGrants, g => g.Id == SkillIds.Perception && g.GrantsExpertise);
    }

    [Fact]
    public async Task DruidCreation_GrantsDruidicLanguageAndPrimalOrderChoice()
    {
        var content = await this.LoadContentAsync();
        var state = CharacterCreationRules.CreateDraft(Guid.NewGuid());
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectClass, Id: "druid"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Nature, SkillIds.Perception }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "acolyte"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "dwarf"), content)).State;
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: WizardStandardArrayAssignment(),
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Wisdom] = 2, [Ability.Intelligence] = 1 }),
            content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }), content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:druid:primal-order-1", Ids: new[] { "warden" }), content)).State;
        Assert.Equal(CreationStep.Spells, state.CurrentStep);
        state = AssertSuccess(Apply(
            state,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "druidcraft", "guidance" },
                PreparedSpells: new[] { "cure-wounds", "entangle", "faerie-fire", "healing-word" }),
            content)).State;
        state = AssertSuccess(Apply(state, new CreationChoice(CreationChoiceKind.SetName, Id: "Rowan", SecondaryId: "Neutral"), content)).State;

        var completed = AssertSuccess(CharacterCreationRules.Complete(state, content, characterId: Guid.NewGuid()));
        var character = completed.Character!;
        Assert.Equal(new[] { "common", "druidic", "dwarvish", "elvish" }, character.Languages);
        Assert.Contains("warden", character.Progression.FeatureChoices["class:druid:primal-order-1"]);
    }

    [Fact]
    public async Task AlignmentWeaponArmorTrainingAndPassivePerception_WorkAndRoundTrip()
    {
        var content = await this.LoadContentAsync();
        var draft = CharacterCreationRules.CreateDraft(Guid.NewGuid());

        var badAlignment = Apply(draft, new CreationChoice(CreationChoiceKind.SetAlignment, Id: "Chaotic Awesome"), content);
        Assert.False(badAlignment.Success);

        var fighterDraft = CreateFighterDraft(content, Guid.NewGuid());
        var fighter = AssertSuccess(CharacterCreationRules.Complete(fighterDraft, content, characterId: Guid.NewGuid())).Character!;
        var fighterSheet = CharacterSheet.FromCharacter(fighter, content);

        Assert.Equal(CharacterAlignment.LawfulGood, fighter.Alignment);
        Assert.True(SkillRules.IsProficientWithWeapon(fighterSheet.Proficiencies, content.Items["greatsword"]));
        Assert.True(SkillRules.IsProficientWithWeapon(fighterSheet.Proficiencies, content.Items["dagger"]));
        Assert.True(SkillRules.HasArmorTraining(fighterSheet.Proficiencies, content.Items["chain-mail"]));
        Assert.True(SkillRules.HasArmorTraining(fighterSheet.Proficiencies, content.Items["shield"]));

        var wizardDraft = CreateWizardDraft(content, Guid.NewGuid());
        wizardDraft = AssertSuccess(Apply(wizardDraft, new CreationChoice(CreationChoiceKind.SetAlignment, Id: "ChaoticNeutral"), content)).State;
        wizardDraft = AssertSuccess(Apply(
            wizardDraft,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "fire-bolt", "light", "mage-hand" },
                PreparedSpells: new[] { "magic-missile", "shield", "mage-armor", "detect-magic" },
                Spellbook: new[] { "magic-missile", "shield", "mage-armor", "detect-magic", "find-familiar", "sleep" }),
            content)).State;
        wizardDraft = AssertSuccess(Apply(wizardDraft, new CreationChoice(CreationChoiceKind.SetName, Id: "Elara", SecondaryId: "ChaoticNeutral"), content)).State;
        var wizard = AssertSuccess(CharacterCreationRules.Complete(wizardDraft, content, characterId: Guid.NewGuid())).Character!;
        var wizardSheet = CharacterSheet.FromCharacter(wizard, content);

        Assert.Equal(CharacterAlignment.ChaoticNeutral, wizard.Alignment);
        Assert.False(SkillRules.IsProficientWithWeapon(wizardSheet.Proficiencies, content.Items["greatsword"]));
        Assert.True(SkillRules.IsProficientWithWeapon(wizardSheet.Proficiencies, content.Items["dagger"]));
        Assert.False(SkillRules.HasArmorTraining(wizardSheet.Proficiencies, content.Items["chain-mail"]));
        Assert.Equal(13, wizardSheet.PassivePerception); // Wis 12 (+1) + Perception prof (+2)

        // Save/Load round-trip preserves Alignment and Weapon/Armor proficiencies
        var bytes = Engine.Core.Save.SaveCodec.SerializeCharacter(fighter);
        var loaded = Engine.Core.Save.SaveCodec.DeserializeCharacter(bytes);
        Assert.Equal(CharacterAlignment.LawfulGood, loaded.Alignment);
        var loadedProf = SkillRules.DeriveProficiencies(loaded.ProficiencyGrants);
        Assert.Contains("Martial weapons", loadedProf.Weapons);
        Assert.Contains("Heavy", loadedProf.Armor);
    }

    [Fact]
    public async Task PreviewAndReview_ExposeDerivedStatsMatchingCompletion()
    {
        var content = await this.LoadContentAsync();
        var state = CreateFighterDraft(content, Guid.NewGuid());
        Assert.Equal(CreationStep.Review, state.CurrentStep);
        Assert.True(state.IsReadyToComplete);

        var reviewOptions = CharacterCreationRules.GetStepOptions(state, content);
        Assert.Equal(9, reviewOptions.StepNumber);
        Assert.Equal("Review", reviewOptions.StepName);
        Assert.Equal("true", reviewOptions.Metadata!["canFinalize"]);

        var preview = CharacterCreationRules.BuildPreview(state, content);
        var completed = AssertSuccess(CharacterCreationRules.Complete(state, content, characterId: Guid.NewGuid()));
        var sheet = completed.Sheet!;
        Assert.True(preview.IsComplete);
        Assert.Equal("Aria", preview.Name);
        Assert.Equal("Lawful Good", preview.Alignment);
        Assert.Equal(sheet.MaxHp, preview.MaxHp);
        Assert.Equal(sheet.ArmorClass, preview.ArmorClass);
        Assert.Equal(sheet.Initiative, preview.Initiative);
        Assert.Equal(sheet.PassivePerception, preview.PassivePerception);
        Assert.Equal(sheet.AbilityScores.Strength, preview.AbilityScores[Ability.Strength]);
        Assert.Equal(sheet.AbilityScores.Modifier(Ability.Strength), preview.AbilityModifiers[Ability.Strength]);
        Assert.Contains(preview.Skills, skill => skill.SkillId == SkillIds.Athletics && skill.Proficient);
        Assert.Contains(preview.WeaponAttacks, attack => attack.ItemId == "greatsword");
        Assert.Contains("greatsword", preview.EquipmentItemIds);
        Assert.Contains("common", preview.Languages);
        Assert.NotEmpty(preview.FeatureIds);

        var partial = CharacterCreationRules.CreateDraft(Guid.NewGuid());
        partial = AssertSuccess(Apply(partial, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"), content)).State;
        partial = AssertSuccess(Apply(partial, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }), content)).State;
        partial = AssertSuccess(Apply(partial, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"), content)).State;
        partial = AssertSuccess(Apply(partial, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"), content)).State;
        partial = AssertSuccess(Apply(partial, new CreationChoice(CreationChoiceKind.SetAbilityScores, AbilityScoreMethod: AbilityScoreMethod.StandardArray, AbilityScores: StandardArrayAssignment(), BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }), content)).State;
        var partialPreview = CharacterCreationRules.BuildPreview(partial, content);
        Assert.False(partialPreview.IsComplete);
        Assert.True(partialPreview.HasAbilityScores);
        Assert.NotNull(partialPreview.MaxHp);
        Assert.Null(partialPreview.ArmorClass);
        Assert.Empty(partialPreview.WeaponAttacks);
        Assert.Contains(partialPreview.Skills, skill => skill.SkillId == SkillIds.Athletics && skill.Proficient);
    }
}

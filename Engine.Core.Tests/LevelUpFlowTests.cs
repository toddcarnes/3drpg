namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class LevelUpFlowTests
{
    private readonly TestContentFixture contentFixture = new();
    private readonly TestCharacterFixture characterFixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.contentFixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task GetLevelUpOptions_FighterSubclassMilestone_PreviewIsBestEffortAndNonMutating()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateCharacter("fighter", 2);
        fighter = fighter with { Progression = fighter.Progression with { ExperiencePoints = 900 } };

        var options = ProgressionRules.GetLevelUpOptions(fighter, content);
        Assert.Equal("fighter", options.ClassId);
        Assert.Equal(2, options.CurrentLevel);
        Assert.Equal(3, options.NextLevel);
        Assert.Equal(10, options.HitDie);
        var hp = Assert.Single(options.PendingGroups, g => g.Key == "hit-points");
        Assert.Equal(LevelUpChoiceKind.HitPointGain, hp.Kind);
        var subclass = Assert.Single(options.PendingGroups, g => g.Key == "subclass");
        Assert.Contains(subclass.Options, o => o.Id == "champion" && o.Label == "Champion");
        Assert.Empty(options.SkippedChoiceNotes);

        var incomplete = ProgressionRules.EvaluateLevelUp(
            fighter,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage));
        Assert.False(incomplete.CanCommit);
        Assert.Empty(incomplete.Errors);
        var stillPending = Assert.Single(incomplete.PendingGroups);
        Assert.Equal("subclass", stillPending.Key);
        Assert.NotNull(incomplete.Preview);
        Assert.Null(incomplete.Preview!.SubclassId);

        var preview = ProgressionRules.EvaluateLevelUp(
            fighter,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage, SubclassId: "champion"));
        Assert.True(preview.CanCommit);
        Assert.Empty(preview.Errors);
        Assert.Empty(preview.PendingGroups);
        Assert.Equal("champion", preview.Preview!.SubclassId);
        Assert.Contains(preview.Preview.NewFeatures, f => f.Feature.Id == "improved-critical" && f.SubclassId == "champion");
        Assert.Contains(preview.Preview.NewFeatures, f => f.Feature.Id == "remarkable-athlete" && f.SubclassId == "champion");
        Assert.True(preview.Preview.HpGainMin > 0);
        Assert.Equal(preview.Preview.HpGainMin, preview.Preview.HpGainMax);
        Assert.Null(fighter.Progression.SubclassByClass.GetValueOrDefault("fighter"));
        Assert.Equal(2, fighter.Level);
    }

    [Fact]
    public async Task LevelUp_FighterOneThroughFour_SubclassAndAsiChoicesPersistAndDisplay()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        fighter = fighter with { Progression = fighter.Progression with { ExperiencePoints = 2700 } };

        var level2 = ProgressionRules.LevelUp(
            fighter,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage),
            RngState.Create(1));
        Assert.Equal(2, level2.Character.Level);

        var subclassPreview = ProgressionRules.EvaluateLevelUp(
            level2.Character,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage, SubclassId: "champion"));
        Assert.True(subclassPreview.CanCommit, string.Join("; ", subclassPreview.Errors.Select(e => e.Message)));
        var level3 = ProgressionRules.LevelUp(
            level2.Character,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage, SubclassId: "champion"),
            RngState.Create(1));
        Assert.Equal("champion", level3.Character.Progression.SubclassByClass["fighter"]);

        var asiOptions = ProgressionRules.GetLevelUpOptions(level3.Character, content);
        var asiGroup = Assert.Single(asiOptions.PendingGroups, g => g.Key == "asi-or-feat");
        Assert.Contains(asiGroup.Options, o => o.Id == "asi");
        Assert.Contains(asiGroup.Options, o => o.Id == "grappler");
        var conBefore = level3.Character.AbilityScores.Constitution;
        var hpBefore = level3.Character.MaxHp;
        var asiPreview = ProgressionRules.EvaluateLevelUp(
            level3.Character,
            content,
            new LevelUpChoices(
                "fighter",
                HitPointGainMode.FixedAverage,
                AbilityScoreIncreases: new Dictionary<Ability, int> { [Ability.Constitution] = 2 }));
        Assert.True(asiPreview.CanCommit, string.Join("; ", asiPreview.Errors.Select(e => e.Message)));
        Assert.Equal(conBefore + 2, asiPreview.Preview!.AbilityScoresAfter[Ability.Constitution]);
        Assert.Equal(asiPreview.Preview.MaxHpAfterMin, hpBefore + asiPreview.Preview.HpGainMin);

        var level4 = ProgressionRules.LevelUp(
            level3.Character,
            content,
            new LevelUpChoices(
                "fighter",
                HitPointGainMode.FixedAverage,
                AbilityScoreIncreases: new Dictionary<Ability, int> { [Ability.Constitution] = 2 }),
            RngState.Create(1));
        Assert.Equal(4, level4.Character.Level);
        Assert.Equal(conBefore + 2, level4.Character.AbilityScores.Constitution);
        Assert.Contains(level4.Character.Progression.AbilityScoreIncreases, i => i.Ability == Ability.Constitution && i.Amount == 2);
        Assert.Equal(level4.Character.MaxHp, ProgressionRules.CalculateMaxHp(level4.Character.Progression, level4.Character.AbilityScores));
        var detail = CharacterSheet.FromCharacter(level4.Character, content);
        Assert.Contains(ProgressionRules.GetUnlockedFeatures(level4.Character, content), f => f.Feature.Id == "improved-critical");
        Assert.True(detail.MaxHp > hpBefore);
    }

    [Fact]
    public async Task LevelUp_FighterFeatChoiceWithAbilityIncreaseIsValidatedAndApplied()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateCharacter("fighter", 3);
        fighter = fighter with
        {
            Progression = fighter.Progression with
            {
                ExperiencePoints = 2700,
                SubclassByClass = new Dictionary<string, string> { ["fighter"] = "champion" },
            },
        };

        var missingIncrease = ProgressionRules.EvaluateLevelUp(
            fighter,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage, FeatId: "grappler"));
        Assert.False(missingIncrease.CanCommit);
        Assert.Contains(missingIncrease.Errors, e => e.Code == "feat_ability_increase_required");

        var wrongAbility = ProgressionRules.EvaluateLevelUp(
            fighter,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage, FeatId: "grappler", FeatAbilityIncrease: Ability.Wisdom));
        Assert.False(wrongAbility.CanCommit);
        Assert.Contains(wrongAbility.Errors, e => e.Code == "invalid_feat_ability_increase");

        var both = ProgressionRules.EvaluateLevelUp(
            fighter,
            content,
            new LevelUpChoices(
                "fighter",
                HitPointGainMode.FixedAverage,
                AbilityScoreIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2 },
                FeatId: "grappler",
                FeatAbilityIncrease: Ability.Strength));
        Assert.False(both.CanCommit);
        Assert.Contains(both.Errors, e => e.Code == "invalid_feat_choice");

        var strengthBefore = fighter.AbilityScores.Strength;
        var result = ProgressionRules.LevelUp(
            fighter,
            content,
            new LevelUpChoices("fighter", HitPointGainMode.FixedAverage, FeatId: "grappler", FeatAbilityIncrease: Ability.Strength),
            RngState.Create(1));
        Assert.Contains("grappler", result.Character.Progression.FeatIds);
        Assert.Equal(strengthBefore + 1, result.Character.AbilityScores.Strength);
        Assert.Contains(result.Character.Progression.AbilityScoreIncreases, i => i.Source == "feat:grappler");
        Assert.Contains("grappler", CharacterSheet.FromCharacter(result.Character, content).FeatIds);
    }

    [Fact]
    public async Task LevelUp_WizardL2_ChoosesExpertiseCantripsSpellbookPreparedAndAddsSlotDelta()
    {
        var content = await this.LoadContentAsync();
        var wizard = this.characterFixture.CreateLevelOne("wizard");
        wizard = SpellRules.InitializeSpellcasting(
            wizard,
            content,
            "wizard",
            new[] { "acid-splash", "chill-touch", "dancing-lights" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" });
        wizard = wizard with
        {
            Progression = wizard.Progression with { ExperiencePoints = 300 },
            Spellcasting = wizard.Spellcasting with { SlotsRemaining = new Dictionary<int, int> { [1] = 1 } },
        };

        var options = ProgressionRules.GetLevelUpOptions(wizard, content);
        Assert.DoesNotContain(options.PendingGroups, g => g.Key == "cantrips");
        Assert.Contains(options.PendingGroups, g => g.Key == "hit-points");
        var scholar = Assert.Single(options.PendingGroups, g => g.Key == "class:wizard:scholar-2");
        Assert.Equal(1, scholar.MinPicks);
        Assert.All(scholar.Options, o => Assert.Contains(o.Id, new[] { "arcana", "history" }));
        var spellbook = Assert.Single(options.PendingGroups, g => g.Key == "spellbook");
        Assert.Equal(2, spellbook.MinPicks);
        Assert.Contains(options.PendingGroups, g => g.Key == "prepared-spells");

        var scholarPick = scholar.Options[0].Id;
        var bookPicks = spellbook.Options.Where(o => !new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" }.Contains(o.Id)).Take(2).Select(o => o.Id).ToArray();
        Assert.Equal(2, bookPicks.Length);

        var afterBook = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [scholar.Key] = new[] { scholarPick } },
                SpellbookChoices: bookPicks));
        Assert.False(afterBook.CanCommit);
        Assert.Empty(afterBook.Errors);
        var prepared = Assert.Single(afterBook.PendingGroups);
        Assert.Equal("prepared-spells", prepared.Key);
        Assert.True(prepared.MinPicks >= 1);
        var preparedPick = prepared.Options[0].Id;
        Assert.Contains(prepared.Options.Select(o => o.Id), id => bookPicks.Contains(id, StringComparer.OrdinalIgnoreCase));
        var chosenPreview = afterBook.Preview!;
        Assert.Contains(chosenPreview.NewSpellbookSpells, s => s.Id == bookPicks[0]);
        Assert.Contains(chosenPreview.ChosenFeatureChoices, f => f.FeatureId == "scholar-2" && f.OptionId == scholarPick && f.GrantsExpertise);
        Assert.Equal(1, chosenPreview.SlotsBefore[1]);
        Assert.Equal(2, chosenPreview.SlotsAfter[1]);
        Assert.Equal(2, chosenPreview.MaxSlotsBefore[1]);
        Assert.Equal(3, chosenPreview.MaxSlotsAfter[1]);

        var complete = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [scholar.Key] = new[] { scholarPick } },
                SpellbookChoices: bookPicks,
                PreparedSpellChoices: new[] { preparedPick }));
        Assert.True(complete.CanCommit, string.Join("; ", complete.Errors.Select(e => e.Message)));
        Assert.Empty(complete.PendingGroups);
        Assert.Single(complete.Preview!.NewPreparedSpells);
        Assert.Equal(2, complete.Preview.NewSpellbookSpells.Count);

        var result = ProgressionRules.LevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [scholar.Key] = new[] { scholarPick } },
                SpellbookChoices: bookPicks,
                PreparedSpellChoices: new[] { preparedPick }),
            RngState.Create(1));
        Assert.Equal(2, result.Character.Level);
        Assert.Equal(5, result.Character.Spellcasting.PreparedSpells.Count);
        Assert.Equal(8, result.Character.Spellcasting.Spellbook.Count);
        Assert.Equal(2, result.Character.Spellcasting.SlotsRemaining[1]);
        Assert.Contains(result.Character.ProficiencyGrants, g => g.Id == scholarPick && g.GrantsExpertise);
        Assert.Contains(scholarPick, result.Character.Progression.FeatureChoices[scholar.Key]);
        var sheet = CharacterSheet.FromCharacter(result.Character, content);
        Assert.Contains(scholarPick, sheet.Proficiencies.ExpertiseSkills);
    }

    [Fact]
    public async Task LevelUp_SpellAndFeatureValidationRejectsInvalidChoicesWithoutPartialApplication()
    {
        var content = await this.LoadContentAsync();
        var wizard = this.characterFixture.CreateLevelOne("wizard");
        wizard = SpellRules.InitializeSpellcasting(
            wizard,
            content,
            "wizard",
            new[] { "acid-splash", "chill-touch", "dancing-lights" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" });
        wizard = wizard with { Progression = wizard.Progression with { ExperiencePoints = 300 } };

        var options = ProgressionRules.GetLevelUpOptions(wizard, content);
        var scholar = Assert.Single(options.PendingGroups, g => g.Key == "class:wizard:scholar-2");
        var spellbook = Assert.Single(options.PendingGroups, g => g.Key == "spellbook");
        var bookPicks = spellbook.Options.Where(o => !new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" }.Contains(o.Id)).Take(2).Select(o => o.Id).ToArray();

        var badSkill = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [scholar.Key] = new[] { "athletics" } },
                SpellbookChoices: bookPicks));
        Assert.False(badSkill.CanCommit);
        Assert.Contains(badSkill.Errors, e => e.Code == "invalid_choice_option" && e.GroupKey == scholar.Key);

        var duplicateBook = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                SpellbookChoices: new[] { bookPicks[0], bookPicks[0] }));
        Assert.False(duplicateBook.CanCommit);
        Assert.Contains(duplicateBook.Errors, e => e.Code == "invalid_spell_choice" && e.GroupKey == "spellbook");

        var offList = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices("wizard", HitPointGainMode.FixedAverage, SpellbookChoices: new[] { "cure-wounds", bookPicks[0] }));
        Assert.False(offList.CanCommit);
        Assert.Contains(offList.Errors, e => e.Code == "invalid_spell_choice" && e.GroupKey == "spellbook");

        var unknownGroup = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { ["class:wizard:nope"] = new[] { "arcana" } }));
        Assert.False(unknownGroup.CanCommit);
        Assert.Contains(unknownGroup.Errors, e => e.Code == "unknown_feature_choice_group");

        var originalLevel = wizard.Level;
        var originalBook = wizard.Spellcasting.Spellbook.ToArray();
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [scholar.Key] = new[] { "athletics" } },
                SpellbookChoices: bookPicks),
            RngState.Create(1)));
        Assert.Equal(originalLevel, wizard.Level);
        Assert.Equal(originalBook, wizard.Spellcasting.Spellbook);
    }

    [Fact]
    public async Task LevelUp_FeatChoiceFeatureAndSkillProficiencyFeatureUseStructuredOptions()
    {
        var content = await this.LoadContentAsync();
        var paladin = this.characterFixture.CreateLevelOne("paladin");
        paladin = SpellRules.InitializeSpellcasting(
            paladin,
            content,
            "paladin",
            Array.Empty<string>(),
            new[] { "bless", "command" });
        paladin = paladin with { Progression = paladin.Progression with { ExperiencePoints = 300 } };
        var paladinOptions = ProgressionRules.GetLevelUpOptions(paladin, content);
        var fightingStyle = Assert.Single(paladinOptions.PendingGroups, g => g.Key == "asi-or-feat");
        Assert.DoesNotContain(fightingStyle.Options, o => o.Id == "asi");
        Assert.Contains(fightingStyle.Options, o => o.Id == "defense");
        var preparedGroup = Assert.Single(paladinOptions.PendingGroups, g => g.Key == "prepared-spells");
        var preparedPick = preparedGroup.Options[0].Id;
        var defensePreview = ProgressionRules.EvaluateLevelUp(
            paladin,
            content,
            new LevelUpChoices(
                "paladin",
                HitPointGainMode.FixedAverage,
                FeatId: "defense",
                PreparedSpellChoices: new[] { preparedPick }));
        Assert.True(defensePreview.CanCommit, string.Join("; ", defensePreview.Errors.Select(e => e.Message)));
        var paladinResult = ProgressionRules.LevelUp(
            paladin,
            content,
            new LevelUpChoices(
                "paladin",
                HitPointGainMode.FixedAverage,
                FeatId: "defense",
                PreparedSpellChoices: new[] { preparedPick }),
            RngState.Create(1));
        Assert.Contains("defense", paladinResult.Character.Progression.FeatIds);

        var barbarian = this.characterFixture.CreateCharacter("barbarian", 2);
        barbarian = barbarian with { Progression = barbarian.Progression with { ExperiencePoints = 900 } };
        var barbarianOptions = ProgressionRules.GetLevelUpOptions(barbarian, content);
        var subclassGroup = Assert.Single(barbarianOptions.PendingGroups, g => g.Key == "subclass");
        var primalKnowledge = Assert.Single(barbarianOptions.PendingGroups, g => g.Key == "class:barbarian:primal-knowledge-3");
        Assert.Equal(1, primalKnowledge.MinPicks);
        var proficient = SkillRules.DeriveProficiencies(barbarian.ProficiencyGrants).Skills;
        Assert.DoesNotContain(primalKnowledge.Options, o => proficient.Contains(o.Id));
        Assert.Contains(primalKnowledge.Options, o => o.Id == "perception");
        var subclassId = subclassGroup.Options[0].Id;
        var barbarianPreview = ProgressionRules.EvaluateLevelUp(
            barbarian,
            content,
            new LevelUpChoices(
                "barbarian",
                HitPointGainMode.FixedAverage,
                SubclassId: subclassId,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [primalKnowledge.Key] = new[] { "perception" } }));
        Assert.True(barbarianPreview.CanCommit, string.Join("; ", barbarianPreview.Errors.Select(e => e.Message)));
        var barbarianResult = ProgressionRules.LevelUp(
            barbarian,
            content,
            new LevelUpChoices(
                "barbarian",
                HitPointGainMode.FixedAverage,
                SubclassId: subclassId,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [primalKnowledge.Key] = new[] { "perception" } }),
            RngState.Create(1));
        Assert.Contains(barbarianResult.Character.ProficiencyGrants, g => g.Id == "perception" && !g.GrantsExpertise);
        Assert.Contains("perception", CharacterSheet.FromCharacter(barbarianResult.Character, content).Proficiencies.Skills);
    }

    [Fact]
    public async Task LevelUp_SkipsUnstructuredChoiceKindsWithExplicitNotesAndRolledHpPreviewRange()
    {
        var content = await this.LoadContentAsync();
        var sorcerer = this.characterFixture.CreateLevelOne("sorcerer");
        sorcerer = SpellRules.InitializeSpellcasting(
            sorcerer,
            content,
            "sorcerer",
            new[] { "acid-splash", "chill-touch", "dancing-lights", "elementalism" },
            new[] { "burning-hands", "charm-person" });
        sorcerer = sorcerer with { Progression = sorcerer.Progression with { ExperiencePoints = 300 } };
        var options = ProgressionRules.GetLevelUpOptions(sorcerer, content);
        Assert.Empty(options.SkippedChoiceNotes);
        var metamagicGroup = Assert.Single(options.PendingGroups, g => g.Key == "class:sorcerer:metamagic-2");
        Assert.Equal(2, metamagicGroup.MinPicks);
        Assert.Contains(metamagicGroup.Options, o => o.Id == "quickened-spell");

        var wizard = this.characterFixture.CreateLevelOne("wizard");
        wizard = SpellRules.InitializeSpellcasting(
            wizard,
            content,
            "wizard",
            new[] { "acid-splash", "chill-touch", "dancing-lights" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" });
        wizard = wizard with { Progression = wizard.Progression with { ExperiencePoints = 300 } };
        var scholar = ProgressionRules.GetLevelUpOptions(wizard, content).PendingGroups.Single(g => g.Key == "class:wizard:scholar-2");
        var book = ProgressionRules.GetLevelUpOptions(wizard, content).PendingGroups.Single(g => g.Key == "spellbook");
        var bookPicks = book.Options.Where(o => !new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" }.Contains(o.Id)).Take(2).Select(o => o.Id).ToArray();
        var draft = new LevelUpChoices(
            "wizard",
            HitPointGainMode.Rolled,
            FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [scholar.Key] = new[] { scholar.Options[0].Id } },
            SpellbookChoices: bookPicks);
        var afterBook = ProgressionRules.EvaluateLevelUp(wizard, content, draft);
        var prepared = afterBook.PendingGroups.Single(g => g.Key == "prepared-spells");
        var completeDraft = new LevelUpChoices(
            "wizard",
            HitPointGainMode.Rolled,
            FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [scholar.Key] = new[] { scholar.Options[0].Id } },
            SpellbookChoices: bookPicks,
            PreparedSpellChoices: new[] { prepared.Options[0].Id });
        var preview = ProgressionRules.EvaluateLevelUp(wizard, content, completeDraft);
        Assert.True(preview.CanCommit, string.Join("; ", preview.Errors.Select(e => e.Message)));
        Assert.True(preview.Preview!.HpGainMin < preview.Preview.HpGainMax);
        var rolled = ProgressionRules.LevelUp(wizard, content, completeDraft, RngState.Create(42));
        Assert.InRange(rolled.Character.MaxHp, preview.Preview.MaxHpAfterMin, preview.Preview.MaxHpAfterMax);
        Assert.Equal(1UL, rolled.Rng.Counter);
    }

    [Fact]
    public async Task LevelUp_SplitAsiCantripChoiceAndFeatureChoiceOptions_AreAppliedAtomically()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateCharacter("fighter", 3);
        fighter = fighter with
        {
            Progression = fighter.Progression with
            {
                ExperiencePoints = 2700,
                SubclassByClass = new Dictionary<string, string> { ["fighter"] = "champion" },
            },
        };
        var strengthBefore = fighter.AbilityScores.Strength;
        var dexterityBefore = fighter.AbilityScores.Dexterity;
        var split = ProgressionRules.LevelUp(
            fighter,
            content,
            new LevelUpChoices(
                "fighter",
                HitPointGainMode.FixedAverage,
                AbilityScoreIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 1, [Ability.Dexterity] = 1 }),
            RngState.Create(1));
        Assert.Equal(strengthBefore + 1, split.Character.AbilityScores.Strength);
        Assert.Equal(dexterityBefore + 1, split.Character.AbilityScores.Dexterity);
        Assert.Contains(split.Character.Progression.AbilityScoreIncreases, i => i.Ability == Ability.Strength && i.Amount == 1);
        Assert.Contains(split.Character.Progression.AbilityScoreIncreases, i => i.Ability == Ability.Dexterity && i.Amount == 1);

        var wizard = this.characterFixture.CreateCharacter("wizard", 3);
        wizard = SpellRules.InitializeSpellcasting(
            wizard,
            content,
            "wizard",
            new[] { "acid-splash", "chill-touch", "dancing-lights" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" },
            new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" });
        wizard = wizard with { Progression = wizard.Progression with { ExperiencePoints = 2700, SubclassByClass = new Dictionary<string, string> { ["wizard"] = "evoker" } } };
        var options = ProgressionRules.GetLevelUpOptions(wizard, content);
        var cantripGroup = Assert.Single(options.PendingGroups, g => g.Key == "cantrips");
        Assert.Equal(1, cantripGroup.MinPicks);
        var cantripPick = cantripGroup.Options[0].Id;
        var bookGroup = Assert.Single(options.PendingGroups, g => g.Key == "spellbook");
        var existingBook = wizard.Spellcasting.Spellbook.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bookPicks = bookGroup.Options.Where(o => !existingBook.Contains(o.Id)).Take(2).Select(o => o.Id).ToArray();
        var asi = new Dictionary<Ability, int> { [Ability.Constitution] = 2 };
        var afterBook = ProgressionRules.EvaluateLevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                AbilityScoreIncreases: asi,
                CantripChoices: new[] { cantripPick },
                SpellbookChoices: bookPicks));
        Assert.Empty(afterBook.Errors);
        var preparedGroup = Assert.Single(afterBook.PendingGroups);
        Assert.Equal("prepared-spells", preparedGroup.Key);
        var preparedPick = preparedGroup.Options[0].Id;
        var wizardResult = ProgressionRules.LevelUp(
            wizard,
            content,
            new LevelUpChoices(
                "wizard",
                HitPointGainMode.FixedAverage,
                AbilityScoreIncreases: asi,
                CantripChoices: new[] { cantripPick },
                SpellbookChoices: bookPicks,
                PreparedSpellChoices: new[] { preparedPick }),
            RngState.Create(1));
        Assert.Equal(4, wizardResult.Character.Level);
        Assert.Contains(cantripPick, wizardResult.Character.Spellcasting.Cantrips);
        Assert.Contains(preparedPick, wizardResult.Character.Spellcasting.PreparedSpells);
        Assert.All(bookPicks, id => Assert.Contains(id, wizardResult.Character.Spellcasting.Spellbook));

        var cleric = this.characterFixture.CreateCharacter("cleric", 6);
        var clericList = SpellRules.GetSpellList(cleric, content, "cleric");
        var clericCantrips = clericList.Where(s => s.Level == 0).OrderBy(s => s.Id, StringComparer.Ordinal).Take(4).Select(s => s.Id).ToArray();
        var clericPrepared = clericList.Where(s => s.Level is >= 1 and <= 3).OrderBy(s => s.Level).ThenBy(s => s.Id, StringComparer.Ordinal).Take(10).Select(s => s.Id).ToArray();
        cleric = SpellRules.InitializeSpellcasting(cleric, content, "cleric", clericCantrips, clericPrepared);
        cleric = cleric with { Progression = cleric.Progression with { ExperiencePoints = 23000, SubclassByClass = new Dictionary<string, string> { ["cleric"] = "life-domain" } } };
        var clericOptions = ProgressionRules.GetLevelUpOptions(cleric, content);
        var blessedStrikes = Assert.Single(clericOptions.PendingGroups, g => g.Key == "class:cleric:blessed-strikes-7");
        Assert.Equal(new[] { "divine-strike", "potent-spellcasting" }, blessedStrikes.Options.Select(o => o.Id).ToArray());
        var clericPreparedGroup = Assert.Single(clericOptions.PendingGroups, g => g.Key == "prepared-spells");
        var clericPreparedPick = clericPreparedGroup.Options.Take(clericPreparedGroup.MinPicks).Select(o => o.Id).ToArray();
        var clericResult = ProgressionRules.LevelUp(
            cleric,
            content,
            new LevelUpChoices(
                "cleric",
                HitPointGainMode.FixedAverage,
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [blessedStrikes.Key] = new[] { "potent-spellcasting" } },
                PreparedSpellChoices: clericPreparedPick),
            RngState.Create(1));
        Assert.Equal(7, clericResult.Character.Level);
        Assert.Contains("potent-spellcasting", clericResult.Character.Progression.FeatureChoices[blessedStrikes.Key]);

        var warlock = this.characterFixture.CreateCharacter("warlock", 1);
        warlock = warlock with { Progression = warlock.Progression with { ExperiencePoints = 300 } };
        var warlockOptions = ProgressionRules.GetLevelUpOptions(warlock, content);
        Assert.DoesNotContain(warlockOptions.SkippedChoiceNotes, note => note.Contains("Invocation", StringComparison.Ordinal));
        var invocationGroup = Assert.Single(warlockOptions.PendingGroups, g => g.Key == "class:warlock:invocations");
        Assert.True(invocationGroup.MinPicks >= 1);
        Assert.Contains(invocationGroup.Options, o => o.Id == "agonizing-blast");
    }

    [Fact]
    public async Task LevelUp_PaladinL2HasNoAsiAllocationAndMonkDeflectAttacksHasNoSpuriousChoice()
    {
        var content = await this.LoadContentAsync();
        var monk = this.characterFixture.CreateCharacter("monk", 2);
        monk = monk with { Progression = monk.Progression with { ExperiencePoints = 900 } };
        var monkOptions = ProgressionRules.GetLevelUpOptions(monk, content);
        Assert.DoesNotContain(monkOptions.PendingGroups, g => g.Key == "class:monk:deflect-attacks-3");
        Assert.DoesNotContain(monkOptions.SkippedChoiceNotes, note => note.Contains("Deflect Attacks", StringComparison.Ordinal));

        var paladin = this.characterFixture.CreateCharacter("paladin", 1);
        paladin = paladin with { Progression = paladin.Progression with { ExperiencePoints = 300 } };
        var paladinOptions = ProgressionRules.GetLevelUpOptions(paladin, content);
        Assert.DoesNotContain(paladinOptions.SkippedChoiceNotes, note => note.Contains("Channel Divinity", StringComparison.Ordinal));
        var cleric = this.characterFixture.CreateCharacter("cleric", 2);
        cleric = cleric with { Progression = cleric.Progression with { ExperiencePoints = 900 } };
        var clericOptions = ProgressionRules.GetLevelUpOptions(cleric, content);
        Assert.DoesNotContain(clericOptions.SkippedChoiceNotes, note => note.Contains("Channel Divinity", StringComparison.Ordinal));
    }
}

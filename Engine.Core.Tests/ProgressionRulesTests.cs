namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class ProgressionRulesTests
{
    private readonly TestContentFixture contentFixture = new();
    private readonly TestCharacterFixture characterFixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.contentFixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task Experience_AwardsThresholdsChallengeRatingsAndSplits()
    {
        var content = await this.LoadContentAsync();
        Assert.Equal(0, ProgressionRules.GetXpThreshold(1));
        Assert.Equal(300, ProgressionRules.GetXpThreshold(2));
        Assert.Equal(355000, ProgressionRules.GetXpThreshold(20));
        Assert.Equal(1, ProgressionRules.GetLevelForExperience(0));
        Assert.Equal(3, ProgressionRules.GetLevelForExperience(2699));
        Assert.Equal(4, ProgressionRules.GetLevelForExperience(2700));
        Assert.Equal(5, ProgressionRules.GetLevelForExperience(6500));
        Assert.Equal(20, ProgressionRules.GetLevelForExperience(1_000_000));
        Assert.Equal(200, ProgressionRules.GetExperienceForChallengeRating("1"));
        Assert.Equal(25, ProgressionRules.GetExperienceForChallengeRating("1/8"));
        Assert.Equal(155000, ProgressionRules.GetExperienceForChallengeRating("30"));
        Assert.Throws<ArgumentException>(() => ProgressionRules.GetExperienceForChallengeRating("99"));
        Assert.Equal(75, ProgressionRules.SplitExperience(300, 4));

        var progression = ProgressionInputs.LevelOne("fighter");
        var awarded = ProgressionRules.AwardExperience(progression, 900);
        Assert.Equal(900, awarded.Progression.ExperiencePoints);
        Assert.Equal(2, awarded.PendingLevelUps);
        Assert.Equal(3, ProgressionRules.GetLevelForExperience(900));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProgressionRules.AwardExperience(progression, -1));
        _ = content;
    }

    [Fact]
    public async Task LevelUp_AdvancesClassUnlocksFeaturesAndGainsFixedHp()
    {
        var content = await this.LoadContentAsync();
        var level1 = this.characterFixture.CreateLevelOne("fighter");
        level1 = level1 with { Progression = level1.Progression with { ExperiencePoints = 300 } };

        var result = ProgressionRules.LevelUp(level1, content, new LevelUpChoices("fighter", HitPointGainMode.FixedAverage), RngState.Create(1));

        Assert.Equal(2, result.Character.Level);
        Assert.Equal(2, result.Character.Progression.ClassLevels["fighter"]);
        Assert.Equal(2, result.Character.Progression.HitPointGains.Count);
        Assert.Equal(18, result.Character.MaxHp);
        Assert.Equal(18, result.Character.CurrentHp);
        Assert.Contains(result.UnlockedFeatures, f => f.Feature.Id == "action-surge-one-use-2");
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(level1, content, new LevelUpChoices("fighter"), RngState.Create(1), inCombat: true));
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(level1 with { CurrentHp = 0 }, content, new LevelUpChoices("fighter"), RngState.Create(1)));
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(level1 with { Progression = level1.Progression with { ExperiencePoints = 299 } }, content, new LevelUpChoices("fighter"), RngState.Create(1)));

        var maxCharacter = this.characterFixture.CreateCharacter("fighter", 20);
        maxCharacter = maxCharacter with { Progression = maxCharacter.Progression with { ExperiencePoints = 355000 } };
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(maxCharacter, content, new LevelUpChoices("fighter"), RngState.Create(1)));
    }

    [Fact]
    public async Task LevelUp_RolledHpIsDeterministicAndUsesRng()
    {
        var content = await this.LoadContentAsync();
        var level1 = this.characterFixture.CreateLevelOne("fighter");
        level1 = level1 with { Progression = level1.Progression with { ExperiencePoints = 300 } };

        var first = ProgressionRules.LevelUp(level1, content, new LevelUpChoices("fighter", HitPointGainMode.Rolled), RngState.Create(42));
        var second = ProgressionRules.LevelUp(level1, content, new LevelUpChoices("fighter", HitPointGainMode.Rolled), RngState.Create(42));
        Assert.Equal(first.Character.MaxHp, second.Character.MaxHp);
        Assert.Equal(first.Rng, second.Rng);
        Assert.Equal(1UL, first.Rng.Counter);
        var rolled = first.Character.Progression.HitPointGains[1];
        Assert.InRange(rolled, 1, 10);
        Assert.Equal(level1.MaxHp + Math.Max(1, rolled + level1.AbilityScores.Modifier(Ability.Constitution)), first.Character.MaxHp);

        var fixedResult = ProgressionRules.LevelUp(level1, content, new LevelUpChoices("fighter"), RngState.Create(42));
        Assert.Equal(0UL, fixedResult.Rng.Counter);
    }

    [Fact]
    public async Task LevelUp_RequiresSubclassWhenDueAndUnlocksSubclassFeatures()
    {
        var content = await this.LoadContentAsync();
        var level2 = this.characterFixture.CreateCharacter("fighter", 2);
        level2 = level2 with { Progression = level2.Progression with { ExperiencePoints = 900 } };

        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(level2, content, new LevelUpChoices("fighter"), RngState.Create(1)));
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(level2, content, new LevelUpChoices("fighter", SubclassId: "unknown"), RngState.Create(1)));

        var result = ProgressionRules.LevelUp(level2, content, new LevelUpChoices("fighter", SubclassId: "champion"), RngState.Create(1));
        Assert.Equal("champion", result.Character.Progression.SubclassByClass["fighter"]);
        Assert.Contains(result.UnlockedFeatures, f => f.Feature.Id == "improved-critical" && f.SubclassId == "champion");
        Assert.Contains(result.UnlockedFeatures, f => f.Feature.Id == "remarkable-athlete" && f.SubclassId == "champion");

        var unlocked = ProgressionRules.GetUnlockedFeatures(result.Character, content);
        Assert.Contains(unlocked, f => f.Feature.Id == "improved-critical");
        Assert.Contains(unlocked, f => f.Feature.Id == "action-surge-one-use-2");
    }

    [Fact]
    public async Task LevelUp_AbilityScoreImprovementRecalculatesAbilitiesAndHpRetroactively()
    {
        var content = await this.LoadContentAsync();
        var level3 = this.characterFixture.CreateCharacter("fighter", 3);
        level3 = level3 with
        {
            Progression = level3.Progression with
            {
                ExperiencePoints = 2700,
                SubclassByClass = new Dictionary<string, string> { ["fighter"] = "champion" },
            },
        };

        var beforeHp = level3.MaxHp;
        var result = ProgressionRules.LevelUp(
            level3,
            content,
            new LevelUpChoices("fighter", AbilityScoreIncreases: new Dictionary<Ability, int> { [Ability.Constitution] = 2 }),
            RngState.Create(1));

        Assert.Equal(15, result.Character.AbilityScores.Constitution);
        Assert.Equal(4, result.Character.Level);
        Assert.Equal(level3.AbilityScores.Constitution + 2, result.Character.AbilityScores.Constitution);
        Assert.Equal(beforeHp + 7 + 4, result.Character.MaxHp);
        Assert.Equal(result.Character.MaxHp, result.Character.CurrentHp);
        Assert.Contains(result.Character.Progression.AbilityScoreIncreases, i => i.Ability == Ability.Constitution && i.Amount == 2);
        Assert.Equal(result.Character.MaxHp, ProgressionRules.CalculateMaxHp(result.Character.Progression, result.Character.AbilityScores));

        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            level3,
            content,
            new LevelUpChoices("fighter", AbilityScoreIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 1 }),
            RngState.Create(1)));
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            level3,
            content,
            new LevelUpChoices("fighter", AbilityScoreIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2 }, FeatId: "grappler"),
            RngState.Create(1)));
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            level3,
            content,
            new LevelUpChoices("fighter"),
            RngState.Create(1)));
    }

    [Fact]
    public async Task LevelUp_FeatSelectionValidatesPrerequisitesAndAppliesFeatAbilityIncrease()
    {
        var content = await this.LoadContentAsync();
        var level3 = this.characterFixture.CreateCharacter("fighter", 3);
        level3 = level3 with
        {
            Progression = level3.Progression with
            {
                ExperiencePoints = 2700,
                SubclassByClass = new Dictionary<string, string> { ["fighter"] = "champion" },
            },
        };

        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            level3,
            content,
            new LevelUpChoices("fighter", FeatId: "grappler"),
            RngState.Create(1)));
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            level3,
            content,
            new LevelUpChoices("fighter", FeatId: "boon-of-truesight", FeatAbilityIncrease: Ability.Strength),
            RngState.Create(1)));

        var result = ProgressionRules.LevelUp(
            level3,
            content,
            new LevelUpChoices("fighter", FeatId: "grappler", FeatAbilityIncrease: Ability.Strength),
            RngState.Create(1));
        Assert.Contains("grappler", result.Character.Progression.FeatIds);
        Assert.Equal(16, result.Character.AbilityScores.Strength);
        Assert.Contains(result.Character.Progression.AbilityScoreIncreases, i => i.Source == "feat:grappler" && i.Amount == 1);
        Assert.Equal(4, result.Character.Level);
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            result.Character with { Progression = result.Character.Progression with { ExperiencePoints = 6500 } },
            content,
            new LevelUpChoices("fighter", FeatId: "grappler", FeatAbilityIncrease: Ability.Strength),
            RngState.Create(1)));

        var eligibleCharacter = result.Character with { Progression = result.Character.Progression with { FeatIds = Array.Empty<string>() } };
        var eligible = ProgressionRules.GetEligibleFeats(eligibleCharacter, content, FeatCategory.General);
        Assert.Contains(eligible, f => f.Id == "grappler");
        Assert.DoesNotContain(eligible, f => f.Id == "boon-of-truesight");
        Assert.Contains(ProgressionRules.GetEligibleFeats(level3, content, FeatCategory.FightingStyle), f => f.Id == "archery");
        Assert.DoesNotContain(ProgressionRules.GetEligibleFeats(level3, content, FeatCategory.General), f => f.Id == "grappler");

        var nonCaster = this.characterFixture.CreateCharacter("fighter", 19);
        Assert.Contains(ProgressionRules.GetFeatPrerequisiteErrors(nonCaster, content, content.Feats["boon-of-spell-recall"]), e => e.Contains("Spellcasting", StringComparison.OrdinalIgnoreCase));
        var fighter = this.characterFixture.CreateLevelOne("fighter") with { Progression = level3.Progression with { FeatIds = new[] { "alert" } } };
        Assert.Empty(ProgressionRules.GetFeatPrerequisiteErrors(fighter, content, content.Feats["archery"]));
        Assert.Contains(ProgressionRules.GetFeatPrerequisiteErrors(fighter, content, content.Feats["alert"]), e => e.Contains("repeatable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task LevelUp_GenericSkillChoiceFeatureRequiresAndValidatesChoice()
    {
        var content = await this.LoadContentAsync();
        var bard1 = this.characterFixture.CreateLevelOne("bard");
        bard1 = SpellRules.InitializeSpellcasting(
            bard1,
            content,
            "bard",
            new[] { "dancing-lights", "light" },
            new[] { "animal-friendship", "bane", "charm-person", "color-spray" });
        bard1 = bard1 with { Progression = bard1.Progression with { ExperiencePoints = 300 } };

        var options = ProgressionRules.GetLevelUpOptions(bard1, content);
        var expertiseGroup = Assert.Single(options.PendingGroups, g => g.Key == "class:bard:expertise-2");
        Assert.Equal(2, expertiseGroup.MinPicks);
        var preparedGroup = Assert.Single(options.PendingGroups, g => g.Key == "prepared-spells");
        Assert.True(preparedGroup.MinPicks >= 1);
        var picks = expertiseGroup.Options.Take(2).Select(o => o.Id).ToArray();
        var prepared = preparedGroup.Options.Take(preparedGroup.MinPicks).Select(o => o.Id).ToArray();

        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(bard1, content, new LevelUpChoices("bard"), RngState.Create(1)));
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            bard1,
            content,
            new LevelUpChoices(
                "bard",
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [expertiseGroup.Key] = new[] { "not-a-skill", "arcana" } },
                PreparedSpellChoices: prepared),
            RngState.Create(1)));

        var result = ProgressionRules.LevelUp(
            bard1,
            content,
            new LevelUpChoices(
                "bard",
                FeatureChoiceGroups: new Dictionary<string, IReadOnlyList<string>> { [expertiseGroup.Key] = picks },
                PreparedSpellChoices: prepared),
            RngState.Create(1));
        Assert.Equal(2, result.Character.Level);
        Assert.All(picks, pick => Assert.Contains($"{expertiseGroup.Key}:{pick}", result.Character.Progression.FeatureChoices));
        Assert.All(picks, pick => Assert.Contains(result.Character.ProficiencyGrants, g => g.Id == pick && g.GrantsExpertise));
        Assert.All(prepared, spellId => Assert.Contains(spellId, result.Character.Spellcasting.PreparedSpells));
    }

    [Fact]
    public async Task FeatureResources_RestoreOnRestAndScaleFromAbilityModifiers()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var resources = ProgressionRules.GetFeatureResourceStates(fighter, content);
        var secondWind = resources.Single(r => r.FeatureId == "second-wind-1");
        Assert.Equal(2, secondWind.MaxUses);
        Assert.Equal(2, secondWind.RemainingUses);
        Assert.Equal("short-or-long-rest", secondWind.Recharge);

        var used = ProgressionRules.UseFeatureResource(fighter, content, "second-wind-1");
        Assert.Equal(1, used.RemainingUses);
        used = ProgressionRules.UseFeatureResource(used.Character, content, "second-wind-1");
        Assert.Equal(0, used.RemainingUses);
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.UseFeatureResource(used.Character, content, "second-wind-1"));

        var shortRest = ProgressionRules.RestoreFeatureResources(used.Character, content, ProgressionRestKind.ShortRest);
        Assert.Contains("second-wind-1", shortRest.RestoredFeatureIds);
        Assert.Equal(2, ProgressionRules.GetFeatureResourceStates(shortRest.Character, content).Single(r => r.FeatureId == "second-wind-1").RemainingUses);

        var scaledFeature = new FeatureDefinition(
            "wisdom-feature",
            "Wisdom Feature",
            "Uses Wisdom modifier.",
            FeatureType.Resource,
            Mechanics: new ClassFeatureMechanics("active", Resource: "uses=your Wisdom modifier (minimum of once)", Recharge: "long-rest"));
        var lowWisdom = this.characterFixture.CreateLevelOne("fighter", new AbilityScores(16, 14, 12, 10, 8, 6));
        Assert.Equal(1, ProgressionRules.GetFeatureResourceMaximum(lowWisdom, scaledFeature));
        var highWisdom = this.characterFixture.CreateLevelOne("fighter", new AbilityScores(16, 14, 12, 10, 18, 6));
        Assert.Equal(4, ProgressionRules.GetFeatureResourceMaximum(highWisdom, scaledFeature));
    }

    [Fact]
    public async Task HitDiceSpellSlotsAndRecalculation_AreDerivedFromProgression()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateCharacter("fighter", 3);
        var pools = ProgressionRules.GetHitDice(fighter, content);
        var pool = Assert.Single(pools);
        Assert.Equal(10, pool.DieSize);
        Assert.Equal(3, pool.Total);
        Assert.Equal(0, pool.Spent);
        Assert.Equal(3, pool.Available);

        var wizard = this.characterFixture.CreateLevelOne("wizard");
        var slots = ProgressionRules.GetClassSpellSlots(wizard, content, "wizard");
        Assert.Equal(2, slots[1]);
        Assert.Single(slots);
        Assert.Empty(ProgressionRules.GetClassSpellSlots(fighter, content, "fighter"));

        var recalculated = ProgressionRules.RecalculateMaxHp(fighter with
        {
            AbilityScores = new AbilityScores(15, 14, 15, 12, 10, 8),
        });
        var expected = fighter.Progression.HitPointGains.Sum(g => Math.Max(1, g + 2));
        Assert.Equal(expected, recalculated.MaxHp);
    }

    [Fact]
    public async Task Multiclassing_IsDisabledByDefaultAndRequiresPrerequisitesWhenEnabled()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        fighter = fighter with { Progression = fighter.Progression with { ExperiencePoints = 300 } };

        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(fighter, content, new LevelUpChoices("wizard"), RngState.Create(1)));

        var lowInt = fighter with
        {
            AbilityScores = AbilityScores.StandardArray,
            Progression = fighter.Progression with { ExperiencePoints = 300 },
        };
        Assert.Throws<InvalidOperationException>(() => ProgressionRules.LevelUp(
            lowInt,
            content,
            new LevelUpChoices("wizard"),
            RngState.Create(1),
            new ProgressionSettings(MulticlassingEnabled: true)));

        var multiclassReady = lowInt with
        {
            AbilityScores = new AbilityScores(15, 14, 13, 15, 10, 8),
        };
        var settings = new ProgressionSettings(MulticlassingEnabled: true);
        var evaluation = ProgressionRules.EvaluateLevelUp(multiclassReady, content, new LevelUpChoices("wizard"), settings);
        var cantripGroup = Assert.Single(evaluation.PendingGroups, g => g.Key == "cantrips");
        var spellbookGroup = Assert.Single(evaluation.PendingGroups, g => g.Key == "spellbook");
        Assert.Contains(evaluation.PendingGroups, g => g.Key == "prepared-spells");
        var cantrips = cantripGroup.Options.Take(cantripGroup.MinPicks).Select(o => o.Id).ToArray();
        var spellbook = spellbookGroup.Options.Take(spellbookGroup.MinPicks).Select(o => o.Id).ToArray();
        var afterSpellbook = ProgressionRules.EvaluateLevelUp(
            multiclassReady,
            content,
            new LevelUpChoices("wizard", CantripChoices: cantrips, SpellbookChoices: spellbook),
            settings);
        var preparedGroup = Assert.Single(afterSpellbook.PendingGroups, g => g.Key == "prepared-spells");
        var prepared = preparedGroup.Options.Take(preparedGroup.MinPicks).Select(o => o.Id).ToArray();
        Assert.Equal(preparedGroup.MinPicks, prepared.Length);
        var result = ProgressionRules.LevelUp(
            multiclassReady,
            content,
            new LevelUpChoices(
                "wizard",
                CantripChoices: cantrips,
                SpellbookChoices: spellbook,
                PreparedSpellChoices: prepared),
            RngState.Create(1),
            settings);
        Assert.Equal(2, result.Character.Level);
        Assert.Equal(1, result.Character.Progression.ClassLevels["fighter"]);
        Assert.Equal(1, result.Character.Progression.ClassLevels["wizard"]);
        Assert.Equal(2, ProficiencyBonus.ForLevel(result.Character.Level));
        Assert.Equal(3, result.Character.Spellcasting.Cantrips.Count);
        Assert.Equal(6, result.Character.Spellcasting.Spellbook.Count);
        Assert.Equal(4, result.Character.Spellcasting.PreparedSpells.Count);
    }

    [Fact]
    public async Task MilestoneLeveling_AllowsLevelUpWithoutXpThreshold()
    {
        var content = await this.LoadContentAsync();
        var fighter = this.characterFixture.CreateLevelOne("fighter");
        var result = ProgressionRules.LevelUp(
            fighter,
            content,
            new LevelUpChoices("fighter"),
            RngState.Create(1),
            new ProgressionSettings(MilestoneLeveling: true));
        Assert.Equal(2, result.Character.Level);
        Assert.Equal(0, result.Character.Progression.ExperiencePoints);
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool XpThresholds_AreMonotonicAndRoundTrip(int rawLevel)
    {
        var level = (int)(Math.Abs((long)rawLevel) % 20) + 1;
        var threshold = ProgressionRules.GetXpThreshold(level);
        return ProgressionRules.GetLevelForExperience(threshold) >= level
            && (level == 20 || ProgressionRules.GetXpThreshold(level + 1) > threshold);
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool SplitExperience_ConservesRemainderBounds(int rawXp, int rawCount)
    {
        var xp = (int)(Math.Abs((long)rawXp) % 1_000_000);
        var count = (int)(Math.Abs((long)rawCount) % 12) + 1;
        var share = ProgressionRules.SplitExperience(xp, count);
        return share >= 0
            && (long)share * count <= xp
            && xp - (share * count) < count;
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool CalculateMaxHp_MatchesPerLevelMinimumOneRule(int rawCon, int rawGain)
    {
        var con = (int)(Math.Abs((long)rawCon) % 19) + 1;
        var gain = (int)(Math.Abs((long)rawGain) % 12) + 1;
        var abilities = new AbilityScores(10, 10, con, 10, 10, 10);
        var progression = new ProgressionInputs
        {
            ClassLevels = new Dictionary<string, int> { ["fighter"] = 2 },
            HitPointGains = new[] { gain, gain },
        };
        var conModifier = abilities.Modifier(Ability.Constitution);
        var expected = 2 * Math.Max(1, gain + conModifier);
        return ProgressionRules.CalculateMaxHp(progression, abilities) == expected;
    }
}

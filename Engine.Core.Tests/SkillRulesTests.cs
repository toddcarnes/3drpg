namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class SkillRulesTests
{
    private static readonly AbilityScores Scores = new(16, 14, 12, 10, 8, 6);

    [Fact]
    public void DeriveProficiencies_DeduplicatesRepeatedGrantsAndKeepsExpertiseOnlyWhenProficient()
    {
        var grants = new[]
        {
            new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Stealth, "rogue"),
            new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Stealth, "background"),
            new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Stealth, "expertise", GrantsExpertise: true),
            new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Stealth, "expertise-2", GrantsExpertise: true),
            new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Arcana, "rogue", GrantsExpertise: true),
            new ProficiencyGrant(ProficiencyKind.Tool, "thieves-tools", "rogue"),
            new ProficiencyGrant(ProficiencyKind.Tool, "thieves-tools", "expertise", GrantsExpertise: true),
            new ProficiencyGrant(ProficiencyKind.Tool, "herbalism-kit", "background", GrantsExpertise: true),
            new ProficiencyGrant(ProficiencyKind.SavingThrow, "Dexterity", "rogue"),
        };

        var derived = SkillRules.DeriveProficiencies(grants);

        Assert.Contains(SkillIds.Stealth, derived.Skills);
        Assert.Contains(SkillIds.Stealth, derived.ExpertiseSkills);
        Assert.DoesNotContain(SkillIds.Arcana, derived.Skills);
        Assert.DoesNotContain(SkillIds.Arcana, derived.ExpertiseSkills);
        Assert.Contains("thieves-tools", derived.Tools);
        Assert.Contains("thieves-tools", derived.ExpertiseTools);
        Assert.DoesNotContain("herbalism-kit", derived.Tools);
        Assert.DoesNotContain("herbalism-kit", derived.ExpertiseTools);
        Assert.Contains(Ability.Dexterity, derived.SavingThrows);
    }

    [Fact]
    public void RollAbilityCheck_UsesAbilityModifierAndCircumstantialBonus()
    {
        var context = new CheckContext(Scores, 1, DerivedProficiencies.Empty);
        var rng = RngState.Create(42);
        var (natural, _) = rng.NextDie(20);

        var result = SkillRules.RollAbilityCheck(
            context,
            Ability.Strength,
            10,
            new[] { new ModifierContribution("bless", 2) },
            rng);

        Assert.Equal(CheckKind.Ability, result.Kind);
        Assert.Equal(Ability.Strength, result.Ability);
        Assert.Equal(natural, result.NaturalRoll);
        Assert.Equal(natural + 3 + 2, result.Total);
        Assert.Equal(5, result.AppliedBonus);
        Assert.Equal(result.Total >= 10, result.Success);
    }

    [Fact]
    public void RollSkillCheck_AddsProficiencyBonusAndExpertiseDoublesOnce()
    {
        var proficiencies = new DerivedProficiencies(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { SkillIds.Stealth },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { SkillIds.Stealth },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<Ability>());
        var context = new CheckContext(Scores, 5, proficiencies);
        var rng = RngState.Create(100);
        var (natural, _) = rng.NextDie(20);

        var result = SkillRules.RollSkillCheck(context, SkillIds.Stealth, 15, null, rng);

        // Dex 14 (+2) + doubled PB at level 5 (3*2=6) = +8
        Assert.Equal(natural + 8, result.Total);
        Assert.Equal(8, result.AppliedBonus);
        Assert.Equal(SkillIds.Stealth, result.SkillId);
        Assert.Equal(Ability.Dexterity, result.Ability);
    }

    [Fact]
    public void RollSkillCheck_NonProficientAddsOnlyAbilityModifier()
    {
        var context = new CheckContext(Scores, 5, DerivedProficiencies.Empty);
        var rng = RngState.Create(7);
        var (natural, _) = rng.NextDie(20);

        var result = SkillRules.RollSkillCheck(context, SkillIds.Stealth, 15, null, rng);

        Assert.Equal(natural + 2, result.Total);
        Assert.Equal(2, result.AppliedBonus);
    }

    [Fact]
    public void RollSkillCheck_AbilityOverride_UsesOverrideAbility()
    {
        var context = new CheckContext(Scores, 1, DerivedProficiencies.Empty);
        var rng = RngState.Create(7);
        var (natural, _) = rng.NextDie(20);

        var result = SkillRules.RollSkillCheck(context, SkillIds.Intimidation, 10, null, rng, Ability.Strength);

        Assert.Equal(Ability.Strength, result.Ability);
        Assert.Equal(natural + 3, result.Total);
    }

    [Fact]
    public void RollSkillCheck_CustomSkillResolvesThroughCatalog()
    {
        var custom = SkillCatalog.CreateCatalog(new[] { new SkillDefinition("runecraft", "Runecraft", "Custom rune magic skill.", Ability.Intelligence) });
        var context = new CheckContext(Scores, 1, DerivedProficiencies.Empty, custom);
        var rng = RngState.Create(7);
        var (natural, _) = rng.NextDie(20);

        var result = SkillRules.RollSkillCheck(context, "runecraft", 10, null, rng);

        Assert.Equal("runecraft", result.SkillId);
        Assert.Equal(Ability.Intelligence, result.Ability);
        Assert.Equal(natural, result.Total);
    }

    [Fact]
    public void RollSkillCheck_AdvantageAndDisadvantageCancel()
    {
        var context = new CheckContext(Scores, 1, DerivedProficiencies.Empty);
        var rng = RngState.Create(42);
        var (natural, _) = rng.NextDie(20);
        var modifiers = new[]
        {
            new ModifierContribution("help", 0, AdvantageState.Advantage),
            new ModifierContribution("poison", 0, AdvantageState.Disadvantage),
        };

        var result = SkillRules.RollSkillCheck(context, SkillIds.Perception, 10, modifiers, rng);

        Assert.Equal(AdvantageState.Normal, result.Advantage);
        Assert.Equal(natural, result.NaturalRoll);
        Assert.Equal(1UL, result.NextRngState.Counter);
    }

    [Fact]
    public void RollSkillCheck_AdvantageConsumesTwoDrawsAndTakesHigher()
    {
        var context = new CheckContext(Scores, 1, DerivedProficiencies.Empty);
        var rng = RngState.Create(42);
        var (first, afterFirst) = rng.NextDie(20);
        var (second, afterSecond) = afterFirst.NextDie(20);

        var result = SkillRules.RollSkillCheck(
            context,
            SkillIds.Perception,
            10,
            new[] { new ModifierContribution("guidance", 0, AdvantageState.Advantage) },
            rng);

        Assert.Equal(Math.Max(first, second), result.NaturalRoll);
        Assert.Equal(afterSecond, result.NextRngState);
    }

    [Fact]
    public void RollSavingThrow_AddsProficiencyBonusWhenProficient()
    {
        var proficiencies = new DerivedProficiencies(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<Ability> { Ability.Constitution });
        var context = new CheckContext(Scores, 5, proficiencies);
        var rng = RngState.Create(11);
        var (natural, _) = rng.NextDie(20);

        var result = SkillRules.RollSavingThrow(context, Ability.Constitution, 12, null, rng);

        // Con 12 (+1) + PB 3 = +4
        Assert.Equal(natural + 4, result.Total);
        Assert.Equal(CheckKind.SavingThrow, result.Kind);
    }

    [Fact]
    public void RollToolCheck_UsesToolProficiencyAndExpertise()
    {
        var proficiencies = new DerivedProficiencies(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "thieves-tools" },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "thieves-tools" },
            new HashSet<Ability>());
        var context = new CheckContext(Scores, 1, proficiencies);
        var rng = RngState.Create(5);
        var (natural, _) = rng.NextDie(20);

        var result = SkillRules.RollToolCheck(context, Ability.Dexterity, "thieves-tools", 15, null, rng);

        // Dex 14 (+2) + doubled PB 2*2=4 = +6
        Assert.Equal(natural + 6, result.Total);
        Assert.Equal("thieves-tools", result.ToolId);
    }

    [Fact]
    public void PassivePerception_AddsSkillProficiencyAndModifiers()
    {
        var proficiencies = new DerivedProficiencies(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { SkillIds.Perception },
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<Ability>());
        var context = new CheckContext(Scores, 3, proficiencies);

        var passive = SkillRules.GetPassivePerception(
            context,
            new[] { new ModifierContribution("alert", 1) });

        // Wis 8 (-1) + PB 2 + 1 bonus = +2; 10 + 2 = 12
        Assert.Equal(12, passive);
    }

    [Fact]
    public void PassiveScore_AdvantageAddsFiveAndDisadvantageSubtractsFive()
    {
        var context = new CheckContext(Scores, 1, DerivedProficiencies.Empty);

        var advantage = SkillRules.GetPassiveScore(
            context,
            CheckKind.Ability,
            Ability.Wisdom,
            modifiers: new[] { new ModifierContribution("enhance", 0, AdvantageState.Advantage) });
        var disadvantage = SkillRules.GetPassiveScore(
            context,
            CheckKind.Ability,
            Ability.Wisdom,
            modifiers: new[] { new ModifierContribution("obscured", 0, AdvantageState.Disadvantage) });

        // Wis 8 (-1): 10 -1 =9; +5=14; -5=4
        Assert.Equal(14, advantage);
        Assert.Equal(4, disadvantage);
    }

    [Fact]
    public void NaturalOneAndTwenty_DoNotAutoFailOrSucceedAbilityChecks()
    {
        var context = new CheckContext(Scores, 1, DerivedProficiencies.Empty);
        var modifiers = new[] { new ModifierContribution("huge-bonus", 20) };
        var seedForOne = FindSeedWithNaturalRoll(1);
        var seedForTwenty = FindSeedWithNaturalRoll(20);

        var natOne = SkillRules.RollAbilityCheck(context, Ability.Strength, 10, modifiers, RngState.Create(seedForOne));
        var natTwentyPenalized = SkillRules.RollAbilityCheck(
            context,
            Ability.Strength,
            30,
            Array.Empty<ModifierContribution>(),
            RngState.Create(seedForTwenty));

        Assert.Equal(1, natOne.NaturalRoll);
        Assert.True(natOne.Success);
        Assert.Equal(20, natTwentyPenalized.NaturalRoll);
        Assert.False(natTwentyPenalized.Success);
    }

    [Fact]
    public void ResolveContest_HigherTotalWinsAndTieLeavesUnchanged()
    {
        var first = CreateCheckResult(15);
        var second = CreateCheckResult(12);
        var tie = CreateCheckResult(15);

        Assert.Equal(ContestOutcome.FirstWins, SkillRules.ResolveContest(first, second).Outcome);
        Assert.Equal(ContestOutcome.SecondWins, SkillRules.ResolveContest(second, first).Outcome);
        Assert.Equal(ContestOutcome.Tie, SkillRules.ResolveContest(first, tie).Outcome);
    }

    private static CheckResult CreateCheckResult(int total)
        => new(
            CheckKind.Ability,
            Ability.Strength,
            null,
            null,
            total,
            total,
            10,
            true,
            AdvantageState.Normal,
            0,
            ModifierRules.Summarize(Array.Empty<ModifierContribution>()),
            RngState.Create(1));

    private static ulong FindSeedWithNaturalRoll(int wanted)
    {
        for (ulong seed = 0; seed < 100_000; seed++)
        {
            var (value, _) = RngState.Create(seed).NextDie(20);
            if (value == wanted)
            {
                return seed;
            }
        }

        throw new InvalidOperationException($"Could not find seed for natural roll {wanted}.");
    }
}

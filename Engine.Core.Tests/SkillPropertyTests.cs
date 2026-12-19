namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;

public sealed class SkillPropertyTests
{
    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool SkillCheck_TotalEqualsNaturalPlusAppliedBonus(int rawSeed, int rawDc, int rawBonus)
    {
        var context = new CheckContext(new AbilityScores(16, 14, 12, 10, 8, 6), 5, DerivedProficiencies.Empty);
        var dc = Normalize(rawDc, 1, 30);
        var bonus = Normalize(rawBonus, -5, 10);
        var rng = RngState.Create((ulong)Normalize(rawSeed, 0, 1_000_000));

        var result = SkillRules.RollSkillCheck(
            context,
            SkillIds.Stealth,
            dc,
            new[] { new ModifierContribution("test", bonus) },
            rng);

        return result.Total == result.NaturalRoll + result.AppliedBonus
            && result.Success == (result.Total >= dc);
    }

    [FsCheck.Xunit.Property(MaxTest = 200)]
    public bool PassiveScore_MatchesTenPlusBonus(int rawSeed)
    {
        var context = new CheckContext(new AbilityScores(16, 14, 12, 10, 8, 6), 9, DerivedProficiencies.Empty);
        var passive = SkillRules.GetPassiveScore(context, CheckKind.Ability, Ability.Dexterity);

        return passive == 10 + context.AbilityScores.Modifier(Ability.Dexterity);
    }

    private static int Normalize(int value, int min, int max)
    {
        var range = max - min + 1;
        return (int)(Math.Abs((long)value) % range) + min;
    }
}

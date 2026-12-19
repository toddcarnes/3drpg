namespace Engine.Core.Tests;

using Engine.Core.Rules;
using Xunit;

public sealed class ProficiencyBonusTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(8, 3)]
    [InlineData(9, 4)]
    [InlineData(12, 4)]
    [InlineData(13, 5)]
    [InlineData(16, 5)]
    [InlineData(17, 6)]
    [InlineData(20, 6)]
    public void ForLevel_MatchesSrdProgression(int level, int expected)
    {
        Assert.Equal(expected, ProficiencyBonus.ForLevel(level));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(21)]
    public void ForLevel_OutOfRange_Throws(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProficiencyBonus.ForLevel(level));
    }
}

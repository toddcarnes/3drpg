namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Xunit;

public sealed class AbilityScoresTests
{
    [Theory]
    [InlineData(1, -5)]
    [InlineData(8, -1)]
    [InlineData(9, -1)]
    [InlineData(10, 0)]
    [InlineData(11, 0)]
    [InlineData(12, 1)]
    [InlineData(13, 1)]
    [InlineData(20, 5)]
    [InlineData(30, 10)]
    public void Modifier_MatchesSrdTable(int score, int expected)
    {
        var scores = new AbilityScores(score, score, score, score, score, score);

        Assert.Equal(expected, scores.Modifier(Ability.Strength));
        Assert.Equal(expected, scores.Modifier(Ability.Dexterity));
        Assert.Equal(expected, scores.Modifier(Ability.Constitution));
        Assert.Equal(expected, scores.Modifier(Ability.Intelligence));
        Assert.Equal(expected, scores.Modifier(Ability.Wisdom));
        Assert.Equal(expected, scores.Modifier(Ability.Charisma));
    }

    [Fact]
    public void Indexer_ReturnsEachAbilityScore()
    {
        var scores = new AbilityScores(15, 14, 13, 12, 10, 8);

        Assert.Equal(15, scores[Ability.Strength]);
        Assert.Equal(14, scores[Ability.Dexterity]);
        Assert.Equal(13, scores[Ability.Constitution]);
        Assert.Equal(12, scores[Ability.Intelligence]);
        Assert.Equal(10, scores[Ability.Wisdom]);
        Assert.Equal(8, scores[Ability.Charisma]);
    }

    [Fact]
    public void StandardArray_ReturnsExpectedValues()
    {
        var scores = AbilityScores.StandardArray;

        Assert.Equal(15, scores.Strength);
        Assert.Equal(14, scores.Dexterity);
        Assert.Equal(13, scores.Constitution);
        Assert.Equal(12, scores.Intelligence);
        Assert.Equal(10, scores.Wisdom);
        Assert.Equal(8, scores.Charisma);
    }

    [Fact]
    public void AllTen_AndAllEight_ReturnExpectedValues()
    {
        Assert.All(
            Enum.GetValues<Ability>(),
            ability => Assert.Equal(10, AbilityScores.AllTen[ability]));
        Assert.All(
            Enum.GetValues<Ability>(),
            ability => Assert.Equal(8, AbilityScores.AllEight[ability]));
    }

    [Fact]
    public void Indexer_InvalidAbility_Throws()
    {
        var scores = AbilityScores.AllTen;

        Assert.Throws<ArgumentOutOfRangeException>(() => scores[(Ability)99]);
    }
}

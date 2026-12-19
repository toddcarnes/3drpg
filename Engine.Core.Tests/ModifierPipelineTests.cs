namespace Engine.Core.Tests;

using Engine.Core.Rules;
using Xunit;

public sealed class ModifierPipelineTests
{
    [Theory]
    [InlineData(AdvantageState.Normal, AdvantageState.Normal, AdvantageState.Normal)]
    [InlineData(AdvantageState.Normal, AdvantageState.Advantage, AdvantageState.Advantage)]
    [InlineData(AdvantageState.Advantage, AdvantageState.Normal, AdvantageState.Advantage)]
    [InlineData(AdvantageState.Advantage, AdvantageState.Advantage, AdvantageState.Advantage)]
    [InlineData(AdvantageState.Disadvantage, AdvantageState.Disadvantage, AdvantageState.Disadvantage)]
    [InlineData(AdvantageState.Advantage, AdvantageState.Disadvantage, AdvantageState.Normal)]
    [InlineData(AdvantageState.Disadvantage, AdvantageState.Advantage, AdvantageState.Normal)]
    public void CombineAdvantage_FollowsNoStackAndCancelRules(
        AdvantageState first,
        AdvantageState second,
        AdvantageState expected)
    {
        Assert.Equal(expected, ModifierRules.CombineAdvantage(first, second));
    }

    [Fact]
    public void AggregateAdvantage_MultipleSameKindDoesNotStack()
    {
        var states = new[]
        {
            AdvantageState.Advantage,
            AdvantageState.Advantage,
            AdvantageState.Advantage,
        };

        Assert.Equal(AdvantageState.Advantage, ModifierRules.AggregateAdvantage(states));
    }

    [Fact]
    public void AggregateAdvantage_AnyAdvantageAndAnyDisadvantageCancel()
    {
        var states = new[]
        {
            AdvantageState.Advantage,
            AdvantageState.Disadvantage,
            AdvantageState.Advantage,
        };

        Assert.Equal(AdvantageState.Normal, ModifierRules.AggregateAdvantage(states));
    }

    [Fact]
    public void Summarize_SumsBonusesAndAggregatesAdvantageAndSources()
    {
        var contributions = new[]
        {
            new ModifierContribution("bless", 2, AdvantageState.Normal),
            new ModifierContribution("guidance", 3, AdvantageState.Advantage),
            new ModifierContribution("cover", -1, AdvantageState.Disadvantage),
        };

        var summary = ModifierRules.Summarize(contributions);

        Assert.Equal(4, summary.TotalBonus);
        Assert.Equal(AdvantageState.Normal, summary.Advantage);
        Assert.Equal(3, summary.Sources.Count);
    }

    [Fact]
    public void Summarize_Empty_ReturnsNeutralSummary()
    {
        var summary = ModifierRules.Summarize(Array.Empty<ModifierContribution>());

        Assert.Equal(0, summary.TotalBonus);
        Assert.Equal(AdvantageState.Normal, summary.Advantage);
        Assert.Empty(summary.Sources);
    }

    [Fact]
    public void Summarize_IsOrderIndependent()
    {
        var first = new[]
        {
            new ModifierContribution("a", 2, AdvantageState.Advantage),
            new ModifierContribution("b", -1, AdvantageState.Disadvantage),
        };
        var reversed = first.AsEnumerable().Reverse().ToArray();

        var summaryA = ModifierRules.Summarize(first);
        var summaryB = ModifierRules.Summarize(reversed);

        Assert.Equal(summaryA.TotalBonus, summaryB.TotalBonus);
        Assert.Equal(summaryA.Advantage, summaryB.Advantage);
    }
}

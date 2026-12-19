namespace Engine.Core.Tests;

using Engine.Core.Rules;
using Xunit;

public sealed class DiceExpressionTests
{
    [Fact]
    public void Parse_PositiveModifier()
    {
        var expr = DiceExpression.Parse("2d6+3");

        Assert.Equal(new DiceExpression(2, 6, 3), expr);
    }

    [Fact]
    public void Parse_NegativeModifier()
    {
        var expr = DiceExpression.Parse("1d20-2");

        Assert.Equal(new DiceExpression(1, 20, -2), expr);
    }

    [Fact]
    public void Parse_NoModifier()
    {
        var expr = DiceExpression.Parse("4d8");

        Assert.Equal(new DiceExpression(4, 8, 0), expr);
    }

    [Theory]
    [InlineData("2d")]
    [InlineData("d6")]
    [InlineData("abc")]
    [InlineData("2d6+")]
    public void Parse_InvalidNotation_Throws(string notation)
    {
        Assert.ThrowsAny<Exception>(() => DiceExpression.Parse(notation));
    }

    [Theory]
    [InlineData(2, 6, 3, 5)]
    [InlineData(1, 20, 0, 1)]
    [InlineData(1, 4, -1, 0)]
    public void Min_ReturnsCountPlusModifier(int count, int sides, int modifier, int expected)
    {
        Assert.Equal(expected, new DiceExpression(count, sides, modifier).Min);
    }

    [Theory]
    [InlineData(2, 6, 3, 15)]
    [InlineData(1, 20, 0, 20)]
    [InlineData(1, 4, -1, 3)]
    public void Max_ReturnsCountTimesSidesPlusModifier(int count, int sides, int modifier, int expected)
    {
        Assert.Equal(expected, new DiceExpression(count, sides, modifier).Max);
    }

    [Fact]
    public void Average_CalculatesExpectedValue()
    {
        var expr = new DiceExpression(2, 6, 3);

        Assert.Equal(10.0, expr.Average);
    }

    [Fact]
    public void ToString_FormatsPositiveAndNegativeModifiers()
    {
        Assert.Equal("2d6+3", new DiceExpression(2, 6, 3).ToString());
        Assert.Equal("2d6-2", new DiceExpression(2, 6, -2).ToString());
        Assert.Equal("1d20+0", new DiceExpression(1, 20, 0).ToString());
    }
}

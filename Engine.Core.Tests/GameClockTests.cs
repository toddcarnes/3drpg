namespace Engine.Core.Tests;

using Engine.Core.Rules;
using Xunit;

public sealed class GameClockTests
{
    [Fact]
    public void Zero_StartsAtZeroElapsedSeconds()
    {
        Assert.Equal(0, GameClock.Zero.ElapsedSeconds);
        Assert.Equal(TimeSpan.Zero, GameClock.Zero.Elapsed);
    }

    [Fact]
    public void AdvanceSeconds_AddsElapsedTime()
    {
        var clock = GameClock.Zero.AdvanceSeconds(90);

        Assert.Equal(90, clock.ElapsedSeconds);
        Assert.Equal(TimeSpan.FromSeconds(90), clock.Elapsed);
    }

    [Fact]
    public void AdvanceSeconds_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GameClock.Zero.AdvanceSeconds(-1));
    }

    [Fact]
    public void AdvanceRounds_UsesSixSecondsPerCombatRound()
    {
        var clock = GameClock.Zero.AdvanceRounds(3);

        Assert.Equal(18, clock.ElapsedSeconds);
    }

    [Fact]
    public void AdvanceRounds_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GameClock.Zero.AdvanceRounds(-1));
    }

    [Fact]
    public void AdvanceSeconds_IsAdditive()
    {
        var clock = GameClock.Zero.AdvanceSeconds(10).AdvanceSeconds(20).AdvanceSeconds(30);

        Assert.Equal(60, clock.ElapsedSeconds);
    }
}

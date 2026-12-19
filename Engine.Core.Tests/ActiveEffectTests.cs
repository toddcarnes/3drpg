namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class ActiveEffectTests
{
    [Fact]
    public void DefaultActiveEffect_HasExpectedDefaults()
    {
        var effect = new ActiveEffect { Id = "bless", SourceId = "cleric-1" };

        Assert.Equal("bless", effect.Id);
        Assert.Equal("cleric-1", effect.SourceId);
        Assert.Null(effect.ConditionId);
        Assert.Empty(effect.Modifiers);
        Assert.Equal(EffectStacking.NoStack, effect.Stacking);
        Assert.Equal(DurationType.Instantaneous, effect.Duration.Type);
        Assert.Equal(DurationBoundary.None, effect.Duration.Boundary);
    }

    [Fact]
    public void Apply_AddsEffect()
    {
        var effect = new ActiveEffect { Id = "prone", SourceId = "trip", ConditionId = "prone" };

        var result = ActiveEffectRules.Apply(Array.Empty<ActiveEffect>(), effect);

        Assert.Single(result);
        Assert.Same(effect, result[0]);
    }

    [Fact]
    public void Apply_NonStackingDuplicateId_IsIgnored()
    {
        var first = new ActiveEffect { Id = "shield", SourceId = "wizard-1" };
        var duplicate = new ActiveEffect { Id = "shield", SourceId = "wizard-2" };

        var result = ActiveEffectRules.Apply(new[] { first }, duplicate);

        Assert.Single(result);
        Assert.Same(first, result[0]);
    }

    [Fact]
    public void Apply_StackingDuplicateId_IsAppended()
    {
        var first = new ActiveEffect { Id = "bless", SourceId = "cleric-1", Stacking = EffectStacking.Stack };
        var second = new ActiveEffect { Id = "bless", SourceId = "cleric-2", Stacking = EffectStacking.Stack };

        var result = ActiveEffectRules.Apply(new[] { first }, second);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void Remove_RemovesMatchingId()
    {
        var effects = new[]
        {
            new ActiveEffect { Id = "prone", SourceId = "trip" },
            new ActiveEffect { Id = "poisoned", SourceId = "spider" },
        };

        var result = ActiveEffectRules.Remove(effects, "prone");

        Assert.Single(result);
        Assert.Equal("poisoned", result[0].Id);
    }

    [Fact]
    public void RemoveBySource_RemovesAllSourceEffects()
    {
        var effects = new[]
        {
            new ActiveEffect { Id = "a", SourceId = "spell-1" },
            new ActiveEffect { Id = "b", SourceId = "spell-1" },
            new ActiveEffect { Id = "c", SourceId = "spell-2" },
        };

        var result = ActiveEffectRules.RemoveBySource(effects, "spell-1");

        Assert.Single(result);
        Assert.Equal("c", result[0].Id);
    }

    [Fact]
    public void ExpireAtBoundary_RemovesOnlyMatchingExpiry()
    {
        var effects = new[]
        {
            new ActiveEffect
            {
                Id = "until-start",
                SourceId = "s",
                Duration = new EffectDuration(DurationType.Rounds, 1, DurationBoundary.StartOfTurn),
            },
            new ActiveEffect
            {
                Id = "until-end",
                SourceId = "s",
                Duration = new EffectDuration(DurationType.Rounds, 1, DurationBoundary.EndOfTurn),
            },
        };

        var result = ActiveEffectRules.ExpireAtBoundary(effects, DurationBoundary.StartOfTurn);

        Assert.Single(result);
        Assert.Equal("until-end", result[0].Id);
    }

    [Fact]
    public void HasCondition_MatchesCaseInsensitively()
    {
        var effects = new[]
        {
            new ActiveEffect { Id = "e", SourceId = "s", ConditionId = "Poisoned" },
        };

        Assert.True(ActiveEffectRules.HasCondition(effects, "poisoned"));
        Assert.False(ActiveEffectRules.HasCondition(effects, "prone"));
    }

    [Fact]
    public void Duration_PreservesConcentrationAndRepeatSaveDetails()
    {
        var effect = new ActiveEffect
        {
            Id = "hold-person",
            SourceId = "wizard-1",
            ConditionId = "paralyzed",
            Duration = new EffectDuration(DurationType.Minutes, 1, DurationBoundary.EndOfTurn, RequiresConcentration: true),
            RepeatSaveAbility = Ability.Wisdom,
            RepeatSaveDC = 14,
        };

        Assert.True(effect.Duration.RequiresConcentration);
        Assert.Equal(Ability.Wisdom, effect.RepeatSaveAbility);
        Assert.Equal(14, effect.RepeatSaveDC);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(5, 1, 6)]
    [InlineData(6, 1, 6)]
    [InlineData(1, -1, 0)]
    [InlineData(0, -1, 0)]
    public void AdjustExhaustion_ClampsBetweenZeroAndSix(int current, int delta, int expected)
    {
        Assert.Equal(expected, ActiveEffectRules.AdjustExhaustion(current, delta));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void AdjustExhaustion_InvalidCurrentLevel_Throws(int current)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ActiveEffectRules.AdjustExhaustion(current, 1));
    }
}

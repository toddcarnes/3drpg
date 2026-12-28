namespace Engine.Core.Tests;

using Engine.Core.Content;
using Engine.Core.Rules;
using Xunit;

public sealed class ConditionContentTests
{
    private readonly TestContentFixture fixture = new();

    [Fact]
    public async Task JsonContentLoader_LoadsSeventeenConditionDefinitions()
    {
        var loader = new JsonContentLoader(this.fixture.ContentRoot);

        var content = await loader.LoadAsync();

        Assert.Equal(17, content.Conditions.Count);
        Assert.Contains("blinded", content.Conditions.Keys);
        Assert.Contains("exhaustion", content.Conditions.Keys);
        Assert.Contains("hydrated", content.Conditions.Keys);
        Assert.Contains("nourished", content.Conditions.Keys);
    }

    [Fact]
    public async Task Conditions_ContainStructuredMechanics()
    {
        var loader = new JsonContentLoader(this.fixture.ContentRoot);
        var content = await loader.LoadAsync();

        var blinded = content.Conditions["blinded"].Mechanics;
        Assert.True(blinded.CannotSee);
        Assert.Equal(AdvantageState.Disadvantage, blinded.AttacksFrom);
        Assert.Equal(AdvantageState.Advantage, blinded.AttacksAgainst);

        var paralyzed = content.Conditions["paralyzed"].Mechanics;
        Assert.True(paralyzed.Incapacitated);
        Assert.True(paralyzed.SpeedZero);
        Assert.True(paralyzed.AutoCritWithin5Feet);
        Assert.Contains(Engine.Core.Domain.Ability.Strength, paralyzed.AutoFailSaves!);
        Assert.Contains(Engine.Core.Domain.Ability.Dexterity, paralyzed.AutoFailSaves!);

        var prone = content.Conditions["prone"].Mechanics;
        Assert.True(prone.CrawlOnly);
        Assert.Equal(AdvantageState.Disadvantage, prone.AttacksFrom);
        Assert.Equal(AdvantageState.Advantage, prone.AttacksAgainst);

        var exhaustion = content.Conditions["exhaustion"].Mechanics;
        Assert.True(exhaustion.CumulativeLevels);
        Assert.True(exhaustion.DiesAtMaxLevel);
        Assert.Equal(2, exhaustion.D20TestPenaltyPerLevel);
        Assert.Equal(5, exhaustion.SpeedPenaltyFeetPerLevel);
    }

    [Fact]
    public void ConditionSchema_IsPresent()
    {
        Assert.True(File.Exists(Path.Combine(this.fixture.ContentRoot, "Schemas", "condition.schema.json")));
        Assert.Equal(17, this.fixture.CountContentFiles("Conditions"));
    }
}

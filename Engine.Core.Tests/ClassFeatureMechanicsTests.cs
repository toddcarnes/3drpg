namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Xunit;

public sealed class ClassFeatureMechanicsTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task AllClassAndSubclassFeatures_HaveStructuredMechanics()
    {
        var content = await this.LoadAsync();
        var features = content.Classes.Values
            .SelectMany(c => c.LevelFeatures.Values.SelectMany(lf => lf.Features)
                .Concat((c.Subclasses ?? Array.Empty<SubclassDefinition>())
                    .SelectMany(sc => sc.LevelFeatures.Values.SelectMany(lf => lf.Features))))
            .ToList();

        Assert.Equal(315, features.Count);
        Assert.All(features, feature =>
        {
            Assert.NotNull(feature.Mechanics);
            Assert.False(string.IsNullOrWhiteSpace(feature.Mechanics!.Kind));
        });
    }

    [Fact]
    public async Task FighterFeatures_HaveExpectedStructuredMechanics()
    {
        var content = await this.LoadAsync();
        var fighter = content.Classes["fighter"];
        var features = fighter.LevelFeatures.Values.SelectMany(l => l.Features).ToDictionary(f => f.Id);

        var secondWind = features["second-wind-1"].Mechanics!;
        Assert.Equal("active", secondWind.Kind);
        Assert.Equal("bonus-action", secondWind.Activation);
        Assert.Equal(2, secondWind.Uses);
        Assert.Equal("short-or-long-rest", secondWind.Recharge);
        Assert.Contains("healing", secondWind.Effects!);

        var actionSurge = features["action-surge-one-use-2"].Mechanics!;
        Assert.Contains("extra-action", actionSurge.Effects!);

        var extraAttack = features["extra-attack-5"].Mechanics!;
        Assert.Contains("extra-attack:1", extraAttack.Effects!);
    }

    [Fact]
    public async Task RepresentativePassiveAndSubclassFeatures_AreStructured()
    {
        var content = await this.LoadAsync();

        var fastMovement = content.Classes["barbarian"].LevelFeatures[5].Features.Single(f => f.Id == "fast-movement-5").Mechanics!;
        Assert.Contains("speed:+10", fastMovement.Effects!);

        var dangerSense = content.Classes["barbarian"].LevelFeatures[2].Features.Single(f => f.Id == "danger-sense-2").Mechanics!;
        Assert.Contains("advantage:save:Dexterity", dangerSense.Effects!);

        var sneakAttack = content.Classes["rogue"].LevelFeatures[1].Features.Single(f => f.Id == "sneak-attack-1").Mechanics!;
        Assert.Contains("extra-damage:sneak-attack", sneakAttack.Effects!);

        var champion = content.Classes["fighter"].Subclasses!.Single(sc => sc.Id == "champion");
        Assert.All(champion.LevelFeatures.Values.SelectMany(l => l.Features), f =>
        {
            Assert.NotNull(f.Mechanics);
            Assert.False(string.IsNullOrWhiteSpace(f.Mechanics!.Kind));
        });
    }
}

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;
using Xunit;

public sealed class ProgressionContentTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task Feats_HaveCategoriesPrerequisitesRepeatableFlagsAndBenefitMechanics()
    {
        var content = await this.LoadAsync();

        Assert.Equal(17, content.Feats.Count);
        Assert.Equal(4, content.Feats.Values.Count(f => f.Category == FeatCategory.Origin));
        Assert.Equal(4, content.Feats.Values.Count(f => f.Category == FeatCategory.FightingStyle));
        Assert.Equal(2, content.Feats.Values.Count(f => f.Category == FeatCategory.General));
        Assert.Equal(7, content.Feats.Values.Count(f => f.Category == FeatCategory.EpicBoon));
        Assert.Equal(3, content.Feats.Values.Count(f => f.Repeatable));
        Assert.All(content.Feats.Values, feat =>
        {
            Assert.NotNull(feat.Prerequisites);
            Assert.NotEmpty(feat.Benefits);
            Assert.All(feat.Benefits, benefit =>
            {
                Assert.NotNull(benefit.Mechanics);
                Assert.False(string.IsNullOrWhiteSpace(benefit.Mechanics!.Kind));
            });
        });
    }

    [Fact]
    public async Task Feats_HaveExpectedStructuredPrerequisites()
    {
        var content = await this.LoadAsync();

        var asi = content.Feats["ability-score-improvement"];
        Assert.Equal(FeatCategory.General, asi.Category);
        Assert.Equal(4, asi.Prerequisites.Level);
        Assert.True(asi.Repeatable);
        Assert.True(asi.Benefits[0].Mechanics!.RequiresChoice);

        var grappler = content.Feats["grappler"];
        Assert.Equal(4, grappler.Prerequisites.Level);
        Assert.Equal(new[] { Engine.Core.Domain.Ability.Strength, Engine.Core.Domain.Ability.Dexterity }, grappler.Prerequisites.AbilityChoices!);
        Assert.Equal(13, grappler.Prerequisites.AbilityChoiceMinimum);

        var boon = content.Feats["boon-of-spell-recall"];
        Assert.Equal(FeatCategory.EpicBoon, boon.Category);
        Assert.Equal(19, boon.Prerequisites.Level);
        Assert.True(boon.Prerequisites.RequiresSpellcasting);

        var archery = content.Feats["archery"];
        Assert.Equal(FeatCategory.FightingStyle, archery.Category);
        Assert.Contains("fighting-style", archery.Prerequisites.Features!);
    }

    [Fact]
    public async Task ClassSpellcastingInfo_IncludesCantripsAndInvocationsByLevel()
    {
        var content = await this.LoadAsync();

        var wizard = content.Classes["wizard"].Spellcasting!;
        Assert.NotNull(wizard.CantripsKnownByLevel);
        Assert.Equal(3, wizard.CantripsKnownByLevel![1]);
        Assert.Equal(5, wizard.CantripsKnownByLevel[10]);
        Assert.Equal(2, wizard.SpellSlotsByLevel[1][1]);

        var warlock = content.Classes["warlock"].Spellcasting!;
        Assert.NotNull(warlock.InvocationsKnownByLevel);
        Assert.Equal(1, warlock.InvocationsKnownByLevel![1]);
        Assert.Equal(5, warlock.InvocationsKnownByLevel[5]);
        Assert.Equal(2, warlock.SpellSlotsByLevel[3][2]);
    }

    [Fact]
    public async Task ClassProgressionTables_AreStructurallyValid()
    {
        var content = await this.LoadAsync();

        foreach (var cls in content.Classes.Values)
        {
            Assert.Equal(Enumerable.Range(1, 20), cls.LevelFeatures.Keys.OrderBy(k => k));
            for (var level = 1; level <= 20; level++)
            {
                Assert.Equal(ProficiencyBonus.ForLevel(level), cls.LevelFeatures[level].ProficiencyBonus);
            }

            if (cls.Spellcasting is not null)
            {
                Assert.Equal(Enumerable.Range(1, 20), cls.Spellcasting.SpellSlotsByLevel.Keys.Where(k => k >= 1 && k <= 20).OrderBy(k => k));
                Assert.NotNull(cls.Spellcasting.CantripsKnownByLevel);
                Assert.NotNull(cls.Spellcasting.InvocationsKnownByLevel);
            }
        }
    }

    [Fact]
    public async Task ContentLoader_LoadsRepresentativeFeatDefinitions()
    {
        var loader = new JsonContentLoader(this.fixture.ContentRoot);
        var content = await loader.LoadAsync();

        Assert.Equal("Alert", content.Feats["alert"].Name);
        Assert.Equal("Magic Initiate", content.Feats["magic-initiate"].Name);
        Assert.Equal("Fighting Style", content.Feats["archery"].Category.ToString() == "FightingStyle" ? "Fighting Style" : string.Empty);
    }
}

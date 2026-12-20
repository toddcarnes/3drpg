namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Xunit;

public sealed class CreationContentMetadataTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task LanguagesCatalog_ContainsAllNineteenSrdStandardAndRareLanguages()
    {
        var content = await this.LoadAsync();

        Assert.Equal(19, content.Languages.Count);

        var standard = content.Languages.Values.Where(l => l.Category == LanguageCategory.Standard).ToList();
        var rare = content.Languages.Values.Where(l => l.Category == LanguageCategory.Rare).ToList();
        Assert.Equal(10, standard.Count);
        Assert.Equal(9, rare.Count);

        Assert.All(content.Languages.Values, lang =>
        {
            Assert.True(lang.BuiltIn);
            Assert.False(string.IsNullOrWhiteSpace(lang.Name));
            Assert.False(string.IsNullOrWhiteSpace(lang.Description));
        });

        Assert.Equal("Common", content.Languages["common"].Name);
        Assert.Equal(LanguageCategory.Standard, content.Languages["common"].Category);
        Assert.Equal(LanguageCategory.Rare, content.Languages["thieves-cant"].Category);
        Assert.Equal(LanguageCategory.Rare, content.Languages["druidic"].Category);
        Assert.Equal(
            new[] { "Aquan", "Auran", "Ignan", "Terran" },
            content.Languages["primordial"].Dialects!);
    }

    [Fact]
    public async Task WeaponItems_SeparateMasteryPropertyFromStandardWeaponProperties()
    {
        var content = await this.LoadAsync();

        var masteredWeapons = content.Items.Values
            .Where(i => i.Type == ItemType.Weapon && i.Mechanics?.Weapon?.MasteryProperty is not null)
            .ToList();

        Assert.Equal(38, masteredWeapons.Count);

        Assert.Equal(WeaponMasteryProperty.Vex, content.Items["shortsword"].Mechanics!.Weapon!.MasteryProperty);
        Assert.Equal(WeaponMasteryProperty.Nick, content.Items["dagger"].Mechanics!.Weapon!.MasteryProperty);
        Assert.Equal(WeaponMasteryProperty.Graze, content.Items["greatsword"].Mechanics!.Weapon!.MasteryProperty);
        Assert.Equal(WeaponMasteryProperty.Cleave, content.Items["greataxe"].Mechanics!.Weapon!.MasteryProperty);
        Assert.Equal(WeaponMasteryProperty.Sap, content.Items["flail"].Mechanics!.Weapon!.MasteryProperty);
        Assert.Equal(WeaponMasteryProperty.Slow, content.Items["longbow"].Mechanics!.Weapon!.MasteryProperty);
        Assert.Equal(WeaponMasteryProperty.Topple, content.Items["battleaxe"].Mechanics!.Weapon!.MasteryProperty);
        Assert.Equal(WeaponMasteryProperty.Push, content.Items["warhammer"].Mechanics!.Weapon!.MasteryProperty);

        Assert.Equal(
            new[] { WeaponProperty.Finesse, WeaponProperty.Light },
            content.Items["shortsword"].Mechanics!.Weapon!.Properties!);
        Assert.Empty(content.Items["flail"].Mechanics!.Weapon!.Properties!);
    }

    [Fact]
    public async Task LevelOneClassFeatures_HaveCompleteAndAccurateChoiceMetadata()
    {
        var content = await this.LoadAsync();

        foreach (var cls in content.Classes.Values)
        {
            var level1 = cls.LevelFeatures[1].Features;
            foreach (var feature in level1)
            {
                var mechanics = feature.Mechanics!;
                if (mechanics.RequiresChoice)
                {
                    Assert.False(string.IsNullOrWhiteSpace(mechanics.ChoiceKind));
                    Assert.True(mechanics.ChoiceCount >= 1, $"{cls.Id}/{feature.Id} missing choiceCount");
                    if (string.Equals(mechanics.ChoiceKind, "feature-choice", StringComparison.Ordinal))
                    {
                        Assert.NotEmpty(mechanics.ChoiceOptions!);
                    }
                }

                if (mechanics.GrantedLanguages is not null)
                {
                    Assert.All(mechanics.GrantedLanguages, id => Assert.Contains(id, content.Languages.Keys));
                }
            }
        }

        // Rogue level 1: Expertise (2), Thieves' Cant (fixed + 1 language), Weapon Mastery (2)
        var rogueFeatures = content.Classes["rogue"].LevelFeatures[1].Features.ToDictionary(f => f.Id);
        Assert.Equal("expertise", rogueFeatures["expertise-1"].Mechanics!.ChoiceKind);
        Assert.Equal(2, rogueFeatures["expertise-1"].Mechanics!.ChoiceCount);
        Assert.Equal(new[] { "thieves-cant" }, rogueFeatures["thieves-cant-1"].Mechanics!.GrantedLanguages!);
        Assert.Equal("language", rogueFeatures["thieves-cant-1"].Mechanics!.ChoiceKind);
        Assert.Equal(1, rogueFeatures["thieves-cant-1"].Mechanics!.ChoiceCount);
        Assert.Equal("Any", rogueFeatures["thieves-cant-1"].Mechanics!.ChoiceFilter);
        Assert.Equal("weapon-mastery", rogueFeatures["weapon-mastery-1"].Mechanics!.ChoiceKind);
        Assert.Equal(2, rogueFeatures["weapon-mastery-1"].Mechanics!.ChoiceCount);

        // Fighter level 1: Fighting Style (1 FightingStyle feat), Weapon Mastery (3)
        var fighterFeatures = content.Classes["fighter"].LevelFeatures[1].Features.ToDictionary(f => f.Id);
        Assert.Equal("feat", fighterFeatures["fighting-style-1"].Mechanics!.ChoiceKind);
        Assert.Equal(1, fighterFeatures["fighting-style-1"].Mechanics!.ChoiceCount);
        Assert.Equal("FightingStyle", fighterFeatures["fighting-style-1"].Mechanics!.ChoiceFilter);
        Assert.Equal("weapon-mastery", fighterFeatures["weapon-mastery-1"].Mechanics!.ChoiceKind);
        Assert.Equal(3, fighterFeatures["weapon-mastery-1"].Mechanics!.ChoiceCount);

        // Barbarian, Paladin, Ranger Weapon Mastery (2 each; Barbarian Melee-filtered)
        var barbMastery = content.Classes["barbarian"].LevelFeatures[1].Features.Single(f => f.Id == "weapon-mastery-1").Mechanics!;
        Assert.Equal("weapon-mastery", barbMastery.ChoiceKind);
        Assert.Equal(2, barbMastery.ChoiceCount);
        Assert.Equal("Melee", barbMastery.ChoiceFilter);

        var paladinMastery = content.Classes["paladin"].LevelFeatures[1].Features.Single(f => f.Id == "weapon-mastery-1").Mechanics!;
        Assert.Equal("weapon-mastery", paladinMastery.ChoiceKind);
        Assert.Equal(2, paladinMastery.ChoiceCount);

        var rangerMastery = content.Classes["ranger"].LevelFeatures[1].Features.Single(f => f.Id == "weapon-mastery-1").Mechanics!;
        Assert.Equal("weapon-mastery", rangerMastery.ChoiceKind);
        Assert.Equal(2, rangerMastery.ChoiceCount);

        // Cleric Divine Order & Druid Primal Order + Druidic language grant
        var divineOrder = content.Classes["cleric"].LevelFeatures[1].Features.Single(f => f.Id == "divine-order-1").Mechanics!;
        Assert.Equal("feature-choice", divineOrder.ChoiceKind);
        Assert.Equal(1, divineOrder.ChoiceCount);
        Assert.Equal(new[] { "protector", "thaumaturge" }, divineOrder.ChoiceOptions!);

        var primalOrder = content.Classes["druid"].LevelFeatures[1].Features.Single(f => f.Id == "primal-order-1").Mechanics!;
        Assert.Equal("feature-choice", primalOrder.ChoiceKind);
        Assert.Equal(1, primalOrder.ChoiceCount);
        Assert.Equal(new[] { "magician", "warden" }, primalOrder.ChoiceOptions!);

        var druidic = content.Classes["druid"].LevelFeatures[1].Features.Single(f => f.Id == "druidic-1").Mechanics!;
        Assert.Equal(new[] { "druidic" }, druidic.GrantedLanguages!);

        // Spellcasting / Pact Magic / Arcane Recovery should not be flagged as generic feature choices
        Assert.False(content.Classes["bard"].LevelFeatures[1].Features.Single(f => f.Id == "spellcasting-1").Mechanics!.RequiresChoice);
        Assert.False(content.Classes["cleric"].LevelFeatures[1].Features.Single(f => f.Id == "spellcasting-1").Mechanics!.RequiresChoice);
        Assert.False(content.Classes["sorcerer"].LevelFeatures[1].Features.Single(f => f.Id == "spellcasting-1").Mechanics!.RequiresChoice);
        Assert.False(content.Classes["warlock"].LevelFeatures[1].Features.Single(f => f.Id == "pact-magic-1").Mechanics!.RequiresChoice);
        Assert.False(content.Classes["wizard"].LevelFeatures[1].Features.Single(f => f.Id == "spellcasting-1").Mechanics!.RequiresChoice);
        Assert.False(content.Classes["wizard"].LevelFeatures[1].Features.Single(f => f.Id == "arcane-recovery-1").Mechanics!.RequiresChoice);
    }

    [Fact]
    public async Task SpeciesTraits_HaveCompleteLevelOneChoiceMetadata()
    {
        var content = await this.LoadAsync();

        var keenSenses = content.Species["elf"].Traits.Single(t => t.Id == "keen-senses").Mechanics!;
        Assert.Equal("skill-proficiency", keenSenses.ChoiceKind);
        Assert.Equal(1, keenSenses.ChoiceCount);
        Assert.Equal(new[] { "insight", "perception", "survival" }, keenSenses.SkillReferences!);

        var humanTraits = content.Species["human"].Traits.ToDictionary(t => t.Id);
        Assert.Equal("skill-proficiency", humanTraits["skillful"].Mechanics!.ChoiceKind);
        Assert.Equal(1, humanTraits["skillful"].Mechanics!.ChoiceCount);
        Assert.Equal("feat", humanTraits["versatile"].Mechanics!.ChoiceKind);
        Assert.Equal("Origin", humanTraits["versatile"].Mechanics!.ChoiceFilter);
        Assert.Equal(1, humanTraits["versatile"].Mechanics!.ChoiceCount);
    }
}

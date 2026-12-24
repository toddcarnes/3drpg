namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class SkillContentTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task ContentSkills_ContainAllEighteenBuiltInSrdSkills()
    {
        var content = await this.LoadAsync();

        Assert.Equal(18, content.Skills.Count);
        Assert.All(content.Skills.Values, skill =>
        {
            Assert.True(skill.BuiltIn);
            Assert.False(string.IsNullOrWhiteSpace(skill.Description));
            Assert.Equal(skill.DefaultAbility, SkillCatalog.BuiltIn[skill.Id].DefaultAbility);
        });
        Assert.Equal(Ability.Dexterity, content.Skills[SkillIds.Stealth].DefaultAbility);
        Assert.Equal(Ability.Wisdom, content.Skills[SkillIds.Perception].DefaultAbility);

        var catalog = SkillCatalog.CreateContentCatalog(content.Skills.Values);
        Assert.Equal(18, catalog.Count);
        Assert.Equal("Sleight of Hand", SkillCatalog.Resolve(SkillIds.SleightOfHand, catalog).Name);
    }

    [Fact]
    public async Task ClassesAndBackgrounds_UseSkillIdsAndStructuredToolReferences()
    {
        var content = await this.LoadAsync();

        var fighter = content.Classes["fighter"];
        Assert.Contains(SkillIds.Athletics, fighter.SkillOptions);
        Assert.All(fighter.SkillOptions, id => Assert.Contains(id, content.Skills.Keys));

        var soldier = content.Backgrounds["soldier"];
        Assert.Equal(new[] { SkillIds.Athletics, SkillIds.Intimidation }, soldier.SkillProficiencies);
        var gamingSet = Assert.Single(soldier.ToolProficiencies);
        Assert.Equal(ToolCategories.GamingSet, gamingSet.Category);
        Assert.Equal(1, gamingSet.Choose);

        var bard = content.Classes["bard"];
        var instruments = Assert.Single(bard.ToolProficiencies);
        Assert.Equal(ToolCategories.MusicalInstrument, instruments.Category);
        Assert.Equal(3, instruments.Choose);

        var monk = content.Classes["monk"];
        var artisanOrInstrument = Assert.Single(monk.ToolProficiencies);
        Assert.Equal(new[] { ToolCategories.ArtisansTools, ToolCategories.MusicalInstrument }, artisanOrInstrument.AnyCategory!);
        Assert.Equal(1, artisanOrInstrument.Choose);

        var rogue = content.Classes["rogue"];
        Assert.Equal("thieves-tools", Assert.Single(rogue.ToolProficiencies).ToolId);
    }

    [Fact]
    public async Task ToolItems_AreCategorizedAndAlignedWithProficiencyIds()
    {
        var content = await this.LoadAsync();
        var tools = content.Items.Values.Where(i => i.Type == ItemType.Tool).ToList();

        Assert.Equal(40, tools.Count);
        Assert.All(tools, item =>
        {
            Assert.NotNull(item.Mechanics);
            Assert.True(ToolCategories.IsValid(item.Mechanics!.ToolCategory));
            Assert.Equal(item.Id, item.Mechanics.ToolProficiencyId);
        });

        var thievesTools = content.Items["thieves-tools"].Mechanics!;
        Assert.Equal(ToolCategories.Tools, thievesTools.ToolCategory);
        Assert.True(thievesTools.IsKit);

        var musicalInstrument = content.Items["musical-instrument"].Mechanics!;
        Assert.Equal(ToolCategories.MusicalInstrument, musicalInstrument.ToolCategory);

        var lute = content.Items["lute"].Mechanics!;
        Assert.Equal(ToolCategories.MusicalInstrument, lute.ToolCategory);
    }

    [Fact]
    public async Task SpeciesAndFeatures_HaveValidatedSkillReferences()
    {
        var content = await this.LoadAsync();

        var elfKeenSenses = content.Species["elf"].Traits.Single(t => t.Id == "keen-senses");
        Assert.NotNull(elfKeenSenses.Mechanics);
        var keenSpec = elfKeenSenses.Mechanics!.ChoiceSpec!;
        Assert.Equal("skill", keenSpec.Kind);
        Assert.Equal(1, keenSpec.Count);
        Assert.Equal(new[] { SkillIds.Insight, SkillIds.Perception, SkillIds.Survival }, keenSpec.SkillReferences!);
        Assert.True(keenSpec.SkillReferencesRestricted);

        var humanSkillful = content.Species["human"].Traits.Single(t => t.Id == "skillful");
        Assert.Equal(1, humanSkillful.Mechanics!.ChoiceSpec!.Count);

        var scholar = content.Classes["wizard"].LevelFeatures[2].Features.Single(f => f.Id == "scholar-2").Mechanics!.ChoiceSpec!;
        Assert.Contains(SkillIds.Arcana, scholar.SkillReferences!);
        Assert.Contains(SkillIds.Religion, scholar.SkillReferences!);

        var expertise = content.Classes["rogue"].LevelFeatures[1].Features.Single(f => f.Id == "expertise-1").Mechanics!.ChoiceSpec!;
        Assert.Contains(SkillIds.Stealth, expertise.SkillReferences!);
    }

    [Fact]
    public void CustomSkillAuthoring_ValidatesReservedIdsAndBuiltInImmutability()
    {
        var custom = SkillContentRules.CreateCustomSkill(
            "runecraft",
            "Runecraft",
            Ability.Intelligence,
            "Channel and identify magical runes.",
            new Dictionary<string, string> { ["mod"] = "example" });

        Assert.False(custom.BuiltIn);
        Assert.Equal(Ability.Intelligence, custom.DefaultAbility);
        Assert.Empty(SkillContentRules.ValidateCustomSkill(custom));
        Assert.Empty(SkillContentRules.ValidateCatalog(SkillCatalog.BuiltIn.Values.Append(custom)));

        var reserved = Assert.Throws<ArgumentException>(() =>
            SkillContentRules.CreateCustomSkill(SkillIds.Stealth, "Custom Stealth", Ability.Dexterity, "Collision."));
        Assert.Contains("reserved", reserved.Message, StringComparison.OrdinalIgnoreCase);

        var invalidId = Assert.Throws<ArgumentException>(() =>
            SkillContentRules.CreateCustomSkill("Runecraft Magic", "Runecraft", Ability.Intelligence, "Invalid id."));
        Assert.Contains("kebab-case", invalidId.Message, StringComparison.OrdinalIgnoreCase);

        var builtIn = SkillCatalog.BuiltIn[SkillIds.Perception];
        Assert.Throws<InvalidOperationException>(() =>
            SkillContentRules.UpdateCustomSkill(builtIn, "Changed", Ability.Dexterity, "Changed."));

        var updated = SkillContentRules.UpdateCustomSkill(custom, "Greater Runecraft", Ability.Wisdom, "Updated description.");
        Assert.Equal("runecraft", updated.Id);
        Assert.Equal("Greater Runecraft", updated.Name);
        Assert.Equal(Ability.Wisdom, updated.DefaultAbility);

        var missingBuiltIn = SkillContentRules.ValidateCatalog(SkillCatalog.BuiltIn.Values.Where(s => s.Id != SkillIds.Arcana));
        Assert.Contains(missingBuiltIn, error => error.Contains(SkillIds.Arcana, StringComparison.Ordinal));
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool CustomSkillIds_GeneratedKebabCaseAreValid(int rawValue)
    {
        var suffix = (int)(Math.Abs((long)rawValue) % 100000);
        var skill = SkillContentRules.CreateCustomSkill($"custom-skill-{suffix}", "Custom Skill", Ability.Charisma, "Generated custom skill.");

        return SkillContentRules.IsValidSkillId(skill.Id)
            && !skill.BuiltIn
            && SkillContentRules.ValidateCustomSkill(skill).Count == 0;
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool MutatingBuiltInAbility_IsAlwaysRejectedByCatalogValidation(int rawAbility)
    {
        var abilities = Enum.GetValues<Ability>();
        var mutated = abilities[(int)(Math.Abs((long)rawAbility) % abilities.Length)];
        var target = SkillCatalog.BuiltIn[SkillIds.Arcana];
        var altered = target with { DefaultAbility = mutated };
        var catalog = SkillCatalog.BuiltIn.Values
            .Select(s => s.Id == SkillIds.Arcana ? altered : s)
            .ToList();
        if (mutated == target.DefaultAbility)
        {
            altered = target with { Name = "Altered Arcana" };
            catalog = SkillCatalog.BuiltIn.Values
                .Select(s => s.Id == SkillIds.Arcana ? altered : s)
                .ToList();
        }

        return SkillContentRules.ValidateCatalog(catalog).Count > 0;
    }
}

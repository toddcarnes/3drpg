namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class SkillCatalogTests
{
    [Fact]
    public void BuiltIn_ContainsEighteenSrdSkills()
    {
        Assert.Equal(18, SkillCatalog.BuiltIn.Count);
    }

    [Theory]
    [InlineData(SkillIds.Stealth, Ability.Dexterity)]
    [InlineData(SkillIds.Perception, Ability.Wisdom)]
    [InlineData(SkillIds.Arcana, Ability.Intelligence)]
    [InlineData(SkillIds.Athletics, Ability.Strength)]
    [InlineData(SkillIds.Persuasion, Ability.Charisma)]
    [InlineData(SkillIds.SleightOfHand, Ability.Dexterity)]
    [InlineData(SkillIds.Medicine, Ability.Wisdom)]
    public void BuiltIn_MapsSkillsToDefaultAbilities(string skillId, Ability expected)
    {
        Assert.True(SkillCatalog.BuiltIn.TryGetValue(skillId, out var skill));
        Assert.Equal(expected, skill.DefaultAbility);
    }

    [Fact]
    public void CreateCatalog_ExtendsWithCustomSkill()
    {
        var custom = new SkillDefinition("runecraft", "Runecraft", "Custom rune magic skill.", Ability.Intelligence);

        var catalog = SkillCatalog.CreateCatalog(new[] { custom });

        Assert.Equal(19, catalog.Count);
        Assert.True(catalog.ContainsKey("runecraft"));
        Assert.Equal(Ability.Intelligence, SkillCatalog.Resolve("runecraft", catalog).DefaultAbility);
    }

    [Fact]
    public void CreateCatalog_CustomSkillCollidingWithBuiltIn_Throws()
    {
        var collision = new SkillDefinition(SkillIds.Stealth, "Custom Stealth", "Custom collision.", Ability.Dexterity);

        Assert.Throws<ArgumentException>(() => SkillCatalog.CreateCatalog(new[] { collision }));
    }

    [Fact]
    public void CreateCatalog_DuplicateCustomSkill_Throws()
    {
        var first = new SkillDefinition("runecraft", "Runecraft", "Custom skill one.", Ability.Intelligence);
        var second = new SkillDefinition("runecraft", "Runecraft 2", "Custom skill two.", Ability.Wisdom);

        Assert.Throws<ArgumentException>(() => SkillCatalog.CreateCatalog(new[] { first, second }));
    }

    [Fact]
    public void Resolve_UnknownSkill_Throws()
    {
        Assert.Throws<ArgumentException>(() => SkillCatalog.Resolve("not-a-skill"));
    }
}

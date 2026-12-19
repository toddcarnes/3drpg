namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class CharacterSheetTests
{
    private readonly TestCharacterFixture fixture = new();

    [Fact]
    public void FromCharacter_DerivesLevelProficiencyAndProficiencies()
    {
        var character = this.fixture.CreateCharacter(
            "fighter",
            5,
            id: Guid.NewGuid(),
            ownerId: Guid.NewGuid(),
            name: "Tordek");
        character = character with
        {
            Progression = character.Progression with { FeatIds = new[] { "alert" } },
        };

        var sheet = CharacterSheet.FromCharacter(character);

        Assert.Equal(character.Id, sheet.CharacterId);
        Assert.Equal(character.OwnerId, sheet.OwnerId);
        Assert.Equal("Tordek", sheet.Name);
        Assert.Equal(5, sheet.Level);
        Assert.Equal(3, sheet.ProficiencyBonus);
        Assert.Equal(character.MaxHp, sheet.MaxHp);
        Assert.Equal(character.CurrentHp, sheet.CurrentHp);
        Assert.Equal(character.AbilityScores, sheet.AbilityScores);
        Assert.Contains("alert", sheet.FeatIds);
        Assert.NotEmpty(sheet.Proficiencies.Skills);
        Assert.Contains(Ability.Strength, sheet.Proficiencies.SavingThrows);
        Assert.Contains(Ability.Constitution, sheet.Proficiencies.SavingThrows);
    }

    [Fact]
    public void CharacterSheet_CheckContext_UsesDerivedSkills()
    {
        var character = this.fixture.CreateLevelOne("fighter");
        var sheet = CharacterSheet.FromCharacter(character);

        var context = sheet.CreateCheckContext();
        var result = SkillRules.RollSkillCheck(context, SkillIds.Athletics, 10, null, RngState.Create(42));

        Assert.Equal(CheckKind.Skill, result.Kind);
        Assert.Equal(character.AbilityScores.Modifier(Ability.Strength) + 2, result.AppliedBonus);
    }

    [Fact]
    public void Character_LevelIsDerivedFromClassLevels()
    {
        var character = this.fixture.CreateCharacter("wizard", 4);

        Assert.Equal(4, character.Level);
        Assert.Equal(2, ProficiencyBonus.ForLevel(character.Level));
    }

    [Fact]
    public void CharacterFixtures_BuildAllTwelveClassesLevelsOneThroughFive()
    {
        var all = this.fixture.CreateLevelsOneThroughFiveForAllClasses().ToArray();

        Assert.Equal(60, all.Length);
        Assert.Equal(12, all.Select(x => x.ClassId).Distinct().Count());
        Assert.All(all, item =>
        {
            var sheet = CharacterSheet.FromCharacter(item.Character);
            Assert.Equal(item.Level, item.Character.Level);
            Assert.Equal(item.Level, sheet.Level);
            Assert.True(item.Character.MaxHp >= item.Level);
            Assert.InRange(item.Character.CurrentHp, 0, item.Character.MaxHp);
            Assert.Equal(ProficiencyBonus.ForLevel(item.Level), sheet.ProficiencyBonus);
        });
    }

    [Fact]
    public void ProgressionInputs_TotalLevelSumsAllClasses()
    {
        var progression = new ProgressionInputs
        {
            ClassLevels = new Dictionary<string, int> { ["fighter"] = 3, ["wizard"] = 2 },
            ExperiencePoints = 2700,
        };

        Assert.Equal(5, progression.TotalLevel);
        Assert.Equal(2700, progression.ExperiencePoints);
    }

    [Fact]
    public void Currency_TotalCopper_UsesSrdConversionRates()
    {
        var currency = new Currency(Copper: 5, Silver: 3, Electrum: 2, Gold: 4, Platinum: 1);

        // 5 + 30 + 100 + 400 + 1000 = 1535
        Assert.Equal(1535, currency.TotalCopper);
        Assert.Equal(0, Currency.Empty.TotalCopper);
    }

    [Fact]
    public void DefaultStateRecords_AreEmptyAndUsable()
    {
        Assert.Empty(InventoryState.Empty.Items);
        Assert.Equal(0, InventoryState.Empty.Currency.TotalCopper);
        Assert.Empty(SpellcastingState.Empty.Cantrips);
        Assert.Empty(SpellcastingState.Empty.PreparedSpells);
        Assert.Empty(SpellcastingState.Empty.Spellbook);
        Assert.Empty(SpellcastingState.Empty.SlotsRemaining);
        Assert.Empty(Party.Empty.Active);
        Assert.Empty(Party.Empty.Roster);
    }
}

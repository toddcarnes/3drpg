namespace Engine.Core.Tests;

using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class TestScenarioFixtureTests
{
    private readonly TestScenarioFixture fixture = new();

    [Fact]
    public void StandardMonstersAndSpells_AllResolveFromContent()
    {
        Assert.Equal(6, this.fixture.StandardMonsters.Count);
        Assert.All(this.fixture.StandardMonsters, monster =>
        {
            Assert.False(string.IsNullOrWhiteSpace(monster.Id));
            Assert.True(monster.HitPoints > 0);
            Assert.True(monster.ArmorClass > 0);
        });

        Assert.Equal(7, this.fixture.StandardSpells.Count);
        Assert.All(this.fixture.StandardSpells, spell =>
        {
            Assert.False(string.IsNullOrWhiteSpace(spell.Id));
            Assert.True(spell.Level >= 1);
        });
    }

    [Fact]
    public void LevelsOneThroughFiveForAllClasses_HaveValidDerivedSheets()
    {
        var allCharacters = this.fixture.Characters.CreateLevelsOneThroughFiveForAllClasses().ToArray();
        Assert.Equal(this.fixture.Content.Classes.Count * 5, allCharacters.Length);

        foreach (var (_, level, character) in allCharacters)
        {
            var sheet = CharacterSheet.FromCharacter(character);
            Assert.Equal(level, sheet.Level);
            Assert.True(sheet.MaxHp >= level);
            Assert.Equal(ProficiencyBonus.ForLevel(level), sheet.ProficiencyBonus);
        }
    }

    [Fact]
    public void AmbushScenario_MarksPartySurprisedAndStartsActiveCombat()
    {
        var scenario = this.fixture.CreateAmbushScenario();

        Assert.Equal("ambush", scenario.Name);
        Assert.Equal(CombatPhase.Active, scenario.Combat.Phase);
        Assert.Equal(7, scenario.Combat.Combatants.Count);
        Assert.Equal(4, scenario.StartEvents.Count(e => e.Kind == "initiative_rolled" && e.Message == "surprised"));
    }

    [Fact]
    public void BossFightScenario_SpawnsOwlbearAgainstParty()
    {
        var scenario = this.fixture.CreateBossFightScenario();

        Assert.Equal("boss-fight", scenario.Name);
        Assert.Equal(CombatPhase.Active, scenario.Combat.Phase);
        Assert.Equal(5, scenario.Combat.Combatants.Count);
        var boss = Assert.Single(scenario.Combat.Combatants.Values, c => !c.IsPlayerCharacter);
        Assert.Equal("Alpha Owlbear", boss.Name);
        Assert.Equal(this.fixture.Owlbear.HitPoints, boss.MaxHp);
    }

    [Fact]
    public void HordeScenario_SpawnsMultipleEnemyGroupsAndSupportsTurnExecution()
    {
        var scenario = this.fixture.CreateHordeScenario();

        Assert.Equal("horde", scenario.Name);
        Assert.Equal(CombatPhase.Active, scenario.Combat.Phase);
        Assert.Equal(11, scenario.Combat.Combatants.Count);
        Assert.Equal(7, scenario.Combat.Combatants.Values.Count(c => !c.IsPlayerCharacter));

        var activeId = scenario.Combat.InitiativeOrder[scenario.Combat.CurrentTurnIndex];
        var dodge = CombatRules.Apply(
            scenario.Combat,
            new CombatAction(CombatActionKind.Dodge, activeId),
            new CombatContext(this.fixture.Content),
            scenario.Rng);
        Assert.True(dodge.Success, dodge.Error);
        Assert.True(dodge.State.Combatants[activeId].IsDodging);
    }
}
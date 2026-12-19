namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Xunit;

public sealed class MonsterMechanicsTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task AllMonsters_HaveStructuredActionAndTraitMechanics()
    {
        var content = await this.LoadAsync();

        Assert.Equal(330, content.Monsters.Count);
        foreach (var monster in content.Monsters.Values)
        {
            Assert.All(monster.Traits, trait =>
            {
                Assert.NotNull(trait.Mechanics);
                Assert.False(string.IsNullOrWhiteSpace(trait.Mechanics!.Kind));
            });
            Assert.All(monster.Actions, action =>
            {
                Assert.NotNull(action.Mechanics);
                Assert.False(string.IsNullOrWhiteSpace(action.Mechanics!.Kind));
            });
            Assert.All(monster.Reactions ?? Array.Empty<ActionDefinition>(), action => Assert.NotNull(action.Mechanics));
            Assert.All(monster.LegendaryActions ?? Array.Empty<ActionDefinition>(), action => Assert.NotNull(action.Mechanics));
        }
    }

    [Fact]
    public async Task GoblinWarrior_AttacksAndEscapeAreStructured()
    {
        var content = await this.LoadAsync();
        var monster = content.Monsters["goblin-warrior"];

        var scimitar = monster.Actions.Single(a => a.Id == "scimitar").Mechanics!;
        Assert.Equal("attack", scimitar.Kind);
        Assert.Equal(4, scimitar.AttackBonus);
        Assert.Equal(5, scimitar.ReachFeet);
        Assert.Equal(2, scimitar.Damage!.Count);
        Assert.Equal("1d6+2", scimitar.Damage[0].Dice);
        Assert.Equal(DamageType.Slashing, scimitar.Damage[0].DamageType);

        var escape = monster.Actions.Single(a => a.Id == "nimble-escape").Mechanics!;
        Assert.Equal("utility", escape.Kind);
    }

    [Fact]
    public async Task AdultRedDragon_HasStructuredBreathAttackAndLegendaryResistance()
    {
        var content = await this.LoadAsync();
        var monster = content.Monsters["adult-red-dragon"];

        var rend = monster.Actions.Single(a => a.Id == "rend").Mechanics!;
        Assert.Equal(14, rend.AttackBonus);
        Assert.Equal(10, rend.ReachFeet);
        Assert.Contains(rend.Damage!, d => d.DamageType == DamageType.Fire && d.Dice == "2d4");

        var breath = monster.Actions.Single(a => a.Id == "fire-breath").Mechanics!;
        Assert.Equal("save", breath.Kind);
        Assert.Equal(Engine.Core.Domain.Ability.Dexterity, breath.SaveAbility);
        Assert.Equal(21, breath.SaveDC);
        Assert.Equal("Cone", breath.AreaShape);
        Assert.Equal(60, breath.AreaSizeFeet);
        Assert.True(breath.HalfDamageOnSuccess);
        Assert.Contains(breath.Damage!, d => d.DamageType == DamageType.Fire && d.Dice == "17d6");

        var legendary = monster.Traits.Single(t => t.Id == "legendary-resistance").Mechanics!;
        Assert.Equal("legendary-resistance", legendary.Kind);
        Assert.Contains("save-success", legendary.Tags!);
    }

    [Fact]
    public async Task Aboleth_AttackCarriesDamageAndCondition()
    {
        var content = await this.LoadAsync();
        var tentacle = content.Monsters["aboleth"].Actions.Single(a => a.Id == "tentacle").Mechanics!;

        Assert.Equal(9, tentacle.AttackBonus);
        Assert.Equal(15, tentacle.ReachFeet);
        Assert.Contains("grappled", tentacle.Conditions!);
    }
}

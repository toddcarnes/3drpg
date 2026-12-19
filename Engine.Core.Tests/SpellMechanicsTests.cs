namespace Engine.Core.Tests;

using Engine.Core.Content;
using Xunit;

public sealed class SpellMechanicsTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<Engine.Core.Abstractions.GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task AllSpells_HaveStructuredMechanicsAndEffects()
    {
        var content = await this.LoadAsync();

        Assert.Equal(339, content.Spells.Count);
        Assert.All(content.Spells.Values, spell =>
        {
            Assert.NotNull(spell.Mechanics);
            Assert.NotNull(spell.Mechanics!.Targeting);
            Assert.NotNull(spell.Mechanics.Resolution);
            Assert.NotEmpty(spell.Mechanics.Effects);
            Assert.All(spell.Mechanics.Effects, effect => Assert.False(string.IsNullOrWhiteSpace(effect.Kind)));
        });
    }

    [Fact]
    public async Task Fireball_HasStructuredAreaSaveDamageAndScaling()
    {
        var content = await this.LoadAsync();
        var mechanics = content.Spells["fireball"].Mechanics!;

        Assert.Equal(SpellTargetKind.Area, mechanics.Targeting.Kind);
        Assert.Equal("Sphere", mechanics.Targeting.Shape);
        Assert.Equal(20, mechanics.Targeting.SizeFeet);
        Assert.Equal(SpellResolutionKind.SavingThrow, mechanics.Resolution.Kind);
        Assert.Equal(Engine.Core.Domain.Ability.Dexterity, mechanics.Resolution.SaveAbility);
        Assert.True(mechanics.Resolution.HalfOnSuccess);
        var damage = Assert.Single(mechanics.Effects);
        Assert.Equal("damage", damage.Kind);
        Assert.Equal("8d6", damage.Dice);
        Assert.Equal(DamageType.Fire, damage.DamageType);
        Assert.Equal("1d6", damage.ScalingDice);
        Assert.Equal(3, damage.ScalingBaseLevel);
    }

    [Fact]
    public async Task HealingAndAttackSpells_HaveStructuredEffects()
    {
        var content = await this.LoadAsync();

        var cure = content.Spells["cure-wounds"].Mechanics!;
        var cureHealing = Assert.Single(cure.Effects);
        Assert.Equal("healing", cureHealing.Kind);
        Assert.Equal("2d8", cureHealing.Dice);

        var missile = content.Spells["magic-missile"].Mechanics!;
        var missileDamage = Assert.Single(missile.Effects);
        Assert.Equal("damage", missileDamage.Kind);
        Assert.Equal("1d4+1", missileDamage.Dice);
        Assert.Equal(DamageType.Force, missileDamage.DamageType);

        var shield = content.Spells["shield"].Mechanics!;
        Assert.Equal(SpellResolutionKind.Automatic, shield.Resolution.Kind);
        Assert.Equal("utility", shield.Effects[0].Kind);
        Assert.Equal("protection", shield.Effects[0].UtilityTag);
    }

    [Fact]
    public async Task ConditionSpells_ReferenceStructuredConditionIds()
    {
        var content = await this.LoadAsync();
        var hold = content.Spells["hold-person"].Mechanics!;

        Assert.Equal(SpellResolutionKind.SavingThrow, hold.Resolution.Kind);
        Assert.Equal(Engine.Core.Domain.Ability.Wisdom, hold.Resolution.SaveAbility);
        Assert.Contains(hold.Effects, e => e.Kind == "condition" && e.ConditionId == "paralyzed");
    }

    [Fact]
    public async Task GmAdjudicatedSpells_AreMarkedUnsupported()
    {
        var content = await this.LoadAsync();
        var unsupported = content.Spells.Values.Where(s => s.Mechanics!.Unsupported).ToList();

        Assert.True(unsupported.Count >= 18);
        Assert.True(content.Spells["wish"].Mechanics!.Unsupported);
        Assert.False(string.IsNullOrWhiteSpace(content.Spells["wish"].Mechanics!.UnsupportedReason));
        Assert.All(unsupported, spell =>
            Assert.Contains(spell.Mechanics!.Effects, e => e.UtilityTag == "unsupported"));
    }
}

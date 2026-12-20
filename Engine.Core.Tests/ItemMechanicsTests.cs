namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Xunit;

public sealed class ItemMechanicsTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task AllItems_HaveStructuredMechanics()
    {
        var content = await this.LoadAsync();

        Assert.Equal(609, content.Items.Count);
        Assert.All(content.Items.Values, item =>
        {
            Assert.NotNull(item.Mechanics);
            Assert.True(item.Mechanics!.Slot != null || item.Mechanics.Container != null || item.Mechanics.Weapon != null ||
                        item.Mechanics.Armor != null || item.Mechanics.Magic != null || item.Mechanics.Effects != null ||
                        item.Mechanics.ToolAbility != null || item.Mechanics.ToolUse != null);
        });
    }

    [Fact]
    public async Task WeaponsAndArmor_HaveStructuredCombatData()
    {
        var content = await this.LoadAsync();

        var sword = content.Items["longsword"].Mechanics!;
        Assert.Equal("MainHand", sword.Slot);
        Assert.NotNull(sword.Weapon);
        Assert.Equal("Martial Melee", sword.Weapon!.Category);
        Assert.Equal(new Engine.Core.Rules.DiceExpression(1, 8, 0), sword.Weapon.Damage);
        Assert.Equal(DamageType.Slashing, sword.Weapon.DamageType);
        Assert.Contains(WeaponProperty.Versatile, sword.Weapon.Properties!);

        var bow = content.Items["shortbow"].Mechanics!.Weapon!;
        Assert.Equal(80, bow.RangeNormalFeet);
        Assert.Equal(320, bow.RangeLongFeet);
        Assert.Equal("Arrow", bow.AmmunitionType);

        var shield = content.Items["shield"].Mechanics!;
        Assert.Equal("OffHand", shield.Slot);
        Assert.Equal("Shield", shield.Armor!.ArmorType);
        Assert.Equal(2, shield.Armor.ArmorClassBonus);

        var mail = content.Items["chain-mail"].Mechanics!.Armor!;
        Assert.Equal("Heavy", mail.ArmorType);
        Assert.Equal(16, mail.BaseArmorClass);
        Assert.Equal(13, mail.StrengthRequirement);
        Assert.True(mail.StealthDisadvantage);
    }

    [Fact]
    public async Task Containers_HaveStructuredCapacities()
    {
        var content = await this.LoadAsync();

        var backpack = content.Items["backpack"].Mechanics!.Container!;
        Assert.Equal(30, backpack.CapacityWeightLb);
        Assert.Equal(1, backpack.CapacityVolumeCuFt);
        Assert.Equal(ItemSize.Large, backpack.MaxItemSize);
        var pouch = content.Items["pouch"].Mechanics!.Container!;
        Assert.Equal(ItemSize.Small, pouch.MaxItemSize);
        Assert.Equal(ItemSize.Small, content.Items["pouch"].Size);

        var bag = content.Items["bag-of-holding"].Mechanics!.Container!;
        Assert.Equal(500, bag.CapacityWeightLb);
        Assert.Equal(64, bag.CapacityVolumeCuFt);
        Assert.True(bag.Extradimensional);
        Assert.True(bag.WeightlessContents);

        var quiver = content.Items["quiver"].Mechanics!.Container!;
        Assert.Equal(20, quiver.CapacityCount);
        Assert.Equal("Ammunition", quiver.AllowedItemType);
    }

    [Fact]
    public async Task MagicItemsAndConsumables_HaveStructuredMagicData()
    {
        var content = await this.LoadAsync();

        var potion = content.Items["potion-of-healing"];
        Assert.Equal(ItemType.Potion, potion.Type);
        Assert.Contains(potion.Mechanics!.Effects!, e => e.StartsWith("healing:"));
        Assert.Contains("consume:bonus-action", potion.Mechanics.Effects!);

        var ring = content.Items["ring-of-protection"].Mechanics!;
        Assert.True(ring.Magic!.RequiresAttunement);
        Assert.Contains("ac:+1", ring.Effects!);
        Assert.Contains("save:+1", ring.Effects!);

        var wand = content.Items["wand-of-magic-missiles"].Mechanics!.Magic!;
        Assert.Equal(7, wand.MaxCharges);
        Assert.Equal("magic-missile", wand.SpellId);
        Assert.NotNull(wand.Recharge);

        var tools = content.Items["thieves-tools"].Mechanics!;
        Assert.Equal("Dexterity", tools.ToolAbility);
        Assert.NotEmpty(tools.ToolUse!);
    }
}

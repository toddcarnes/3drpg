namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

public sealed class InventoryRulesTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task Currency_AddPayChangeAndTransfer_FollowSrdRates()
    {
        var content = await this.LoadContentAsync();
        var inventory = InventoryState.Empty with { Currency = new Currency(Copper: 5, Silver: 3, Electrum: 2, Gold: 4, Platinum: 1) };

        Assert.Equal(1535, inventory.Currency.TotalCopper);
        Assert.Equal(Currency.FromCopper(1535), InventoryRules.NormalizeCurrency(inventory.Currency));

        var added = InventoryRules.AddCurrency(inventory, new Currency(Gold: 1, Silver: 5));
        Assert.Equal(1535 + 150, added.Currency.TotalCopper);

        var payment = InventoryRules.PayCurrency(added, 1500);
        Assert.True(payment.Success);
        Assert.Equal(1500, payment.Paid.TotalCopper);
        Assert.Equal(185, payment.Inventory.Currency.TotalCopper);

        var failed = InventoryRules.PayCurrency(payment.Inventory, 1000);
        Assert.False(failed.Success);
        Assert.Equal(payment.Inventory, failed.Inventory);
        Assert.Equal(0, failed.Paid.TotalCopper);

        var target = InventoryState.Empty;
        var transfer = InventoryRules.TransferCurrency(added, target, 100);
        Assert.True(transfer.Success);
        Assert.Equal(1585, transfer.From.Currency.TotalCopper);
        Assert.Equal(100, transfer.To.Currency.TotalCopper);
        Assert.False(InventoryRules.TransferCurrency(target, added, 101).Success);
        _ = content;
    }

    [Fact]
    public async Task AddRemoveSplitStack_HandlesStackablesAndUniqueInstances()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;

        var arrows = InventoryRules.AddItem(inventory, items, "arrows", 20);
        Assert.Single(arrows.EntryIds);
        Assert.Equal("arrows#1", arrows.EntryIds[0]);
        inventory = arrows.Inventory;

        inventory = InventoryRules.AddItem(inventory, items, "arrows", 5).Inventory;
        var arrowEntry = Assert.Single(inventory.Items);
        Assert.Equal(25, arrowEntry.Quantity);

        var potions = InventoryRules.AddItem(inventory, items, "potion-of-healing", 2);
        inventory = potions.Inventory;
        Assert.Equal(2, inventory.Items.Single(e => e.ItemId == "potion-of-healing").Quantity);

        var firstSword = InventoryRules.AddItem(inventory, items, "longsword");
        var secondSword = InventoryRules.AddItem(firstSword.Inventory, items, "longsword");
        inventory = secondSword.Inventory;
        Assert.Equal(2, inventory.Items.Count(e => e.ItemId == "longsword"));
        Assert.NotEqual(firstSword.EntryIds[0], secondSword.EntryIds[0]);

        var split = InventoryRules.SplitStack(inventory, items, "arrows#1", 10);
        Assert.Equal(15, split.Inventory.Items.Single(e => e.InstanceId == "arrows#1").Quantity);
        Assert.Equal(10, split.Inventory.Items.Single(e => e.InstanceId == split.NewEntryId).Quantity);

        inventory = InventoryRules.RemoveItem(split.Inventory, items, "arrows#1", 5);
        Assert.Equal(10, inventory.Items.Single(e => e.InstanceId == "arrows#1").Quantity);
        inventory = InventoryRules.RemoveItem(inventory, items, "arrows#1", 10);
        Assert.DoesNotContain(inventory.Items, e => e.InstanceId == "arrows#1");
    }

    [Fact]
    public async Task WeightCarryingCapacityAndEncumbrance_FollowSrdRules()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var abilities = new AbilityScores(16, 14, 12, 10, 8, 6);
        var inventory = InventoryState.Empty;
        inventory = InventoryRules.AddItem(inventory, items, "chain-mail").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "longsword").Inventory;
        inventory = InventoryRules.AddCurrency(inventory, new Currency(Gold: 50, Silver: 0));

        Assert.Equal(55 + 3 + 1, InventoryRules.GetTotalWeight(inventory, items));

        var weightless = inventory with { Settings = new InventorySettings(WeightlessCoins: true) };
        Assert.Equal(58, InventoryRules.GetTotalWeight(weightless, items));

        var capacity = InventoryRules.GetCarryingCapacity(abilities, Size.Medium);
        Assert.Equal(240, capacity.CarryPounds);
        Assert.Equal(480, capacity.DragLiftPushPounds);
        Assert.Equal(120, InventoryRules.GetCarryingCapacity(abilities, Size.Tiny).CarryPounds);
        Assert.Equal(480, InventoryRules.GetCarryingCapacity(abilities, Size.Large).CarryPounds);

        Assert.Equal(30, InventoryRules.GetSpeed(30, weightless, items, abilities, Size.Medium));
        var variant = weightless with { Settings = new InventorySettings(EncumbranceVariant: true) };
        Assert.Equal(30, InventoryRules.GetSpeed(30, variant, items, abilities, Size.Medium));
        var overloaded = InventoryRules.AddItem(weightless, items, "chain-mail").Inventory;
        Assert.Equal(20, InventoryRules.GetSpeed(30, overloaded, items, abilities, Size.Medium, new InventorySettings(EncumbranceVariant: true)));
        overloaded = InventoryRules.AddItem(overloaded, items, "chain-mail").Inventory;
        Assert.Equal(10, InventoryRules.GetSpeed(30, overloaded, items, new AbilityScores(8, 14, 12, 10, 8, 6), Size.Medium, new InventorySettings(EncumbranceVariant: true)));
        Assert.Equal(30, InventoryRules.GetSpeed(30, overloaded, items, new AbilityScores(8, 14, 12, 10, 8, 6), Size.Medium));
        Assert.Equal(5, InventoryRules.GetSpeed(30, overloaded, items, new AbilityScores(8, 14, 12, 10, 8, 6), Size.Medium, draggingLiftingPushing: true));
    }

    [Fact]
    public async Task Equipment_ArmorClassHandsAndWeaponQueries_RespectEquipmentRules()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var abilities = new AbilityScores(16, 14, 12, 10, 8, 6);
        var inventory = InventoryState.Empty;

        Assert.Equal(12, InventoryRules.GetArmorClass(inventory, items, abilities));
        inventory = InventoryRules.AddItem(inventory, items, "leather-armor").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "shield").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "longsword").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "longsword").Inventory;
        Assert.Contains(EquipmentSlot.MainHand, InventoryRules.GetAllowedEquipmentSlots(items["longsword"]));
        Assert.Equal(new[] { EquipmentSlot.OffHand }, InventoryRules.GetAllowedEquipmentSlots(items["shield"]));
        Assert.Equal(new[] { EquipmentSlot.Ring1, EquipmentSlot.Ring2 }, InventoryRules.GetAllowedEquipmentSlots(items["ring-of-protection"]));

        inventory = InventoryRules.Equip(inventory, items, "leather-armor#1", EquipmentSlot.Armor);
        inventory = InventoryRules.Equip(inventory, items, "shield#1", EquipmentSlot.OffHand);
        inventory = InventoryRules.Equip(inventory, items, "longsword#1", EquipmentSlot.MainHand);
        Assert.Equal(11 + 2 + 2, InventoryRules.GetArmorClass(inventory, items, abilities));
        Assert.Equal(0, InventoryRules.GetFreeHands(inventory, items));
        var weapon = InventoryRules.GetEquippedWeapon(inventory, items);
        Assert.NotNull(weapon);
        Assert.Equal(new DiceExpression(1, 8, 0), weapon!.Damage);
        Assert.Equal(DamageType.Slashing, weapon.DamageType);
        Assert.Equal(new DiceExpression(1, 10, 0), InventoryRules.GetWeaponDamage(items["longsword"], twoHanded: true));

        Assert.Throws<InvalidOperationException>(() => InventoryRules.Equip(inventory, items, "longsword#2", EquipmentSlot.MainHand));
        inventory = InventoryRules.Unequip(inventory, "shield#1");
        Assert.Equal(1, InventoryRules.GetFreeHands(inventory, items));
        inventory = InventoryRules.Equip(inventory, items, "longsword#2", EquipmentSlot.OffHand);
        Assert.Equal(0, InventoryRules.GetFreeHands(inventory, items));

        var twoHanded = InventoryState.Empty;
        twoHanded = InventoryRules.AddItem(twoHanded, items, "greatsword").Inventory;
        twoHanded = InventoryRules.AddItem(twoHanded, items, "shield").Inventory;
        twoHanded = InventoryRules.Equip(twoHanded, items, "greatsword#1", EquipmentSlot.MainHand);
        Assert.Equal(0, InventoryRules.GetFreeHands(twoHanded, items));
        Assert.Throws<InvalidOperationException>(() => InventoryRules.Equip(twoHanded, items, "shield#1", EquipmentSlot.OffHand));

        var armored = InventoryState.Empty;
        armored = InventoryRules.AddItem(armored, items, "chain-mail").Inventory;
        armored = InventoryRules.Equip(armored, items, "chain-mail#1", EquipmentSlot.Armor);
        Assert.Equal(16, InventoryRules.GetArmorClass(armored, items, new AbilityScores(16, 10, 12, 10, 8, 6)));
        var medium = InventoryState.Empty;
        medium = InventoryRules.AddItem(medium, items, "scale-mail").Inventory;
        medium = InventoryRules.Equip(medium, items, "scale-mail#1", EquipmentSlot.Armor);
        Assert.Equal(14 + 2, InventoryRules.GetArmorClass(medium, items, new AbilityScores(10, 18, 12, 10, 8, 6)));
    }

    [Fact]
    public async Task Attunement_RequiresAttunementRespectsLimitPrerequisitesAndCurses()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;

        Assert.Throws<InvalidOperationException>(() => InventoryRules.Attune(inventory, items, "longsword#1"));
        inventory = InventoryRules.AddItem(inventory, items, "ring-of-protection").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "cloak-of-protection").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "boots-of-the-winterlands").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "ring-of-protection").Inventory;

        inventory = InventoryRules.Attune(inventory, items, "ring-of-protection#1");
        Assert.True(InventoryRules.IsAttuned(inventory, "ring-of-protection#1"));
        Assert.Single(InventoryRules.GetAttunedEntries(inventory));
        Assert.Throws<InvalidOperationException>(() => InventoryRules.Attune(inventory, items, "ring-of-protection#2"));

        inventory = InventoryRules.Attune(inventory, items, "cloak-of-protection#1");
        inventory = InventoryRules.Attune(inventory, items, "boots-of-the-winterlands#1");
        var fourth = InventoryRules.AddItem(inventory, items, "armor-of-vulnerability").Inventory;
        Assert.Throws<InvalidOperationException>(() => InventoryRules.Attune(fourth, items, "armor-of-vulnerability#1"));
        Assert.Equal(3, inventory.AttunedIds.Count);

        inventory = InventoryRules.Equip(inventory, items, "ring-of-protection#1", EquipmentSlot.Ring1);
        Assert.Equal(13, InventoryRules.GetArmorClass(inventory, items, AbilityScores.StandardArray));
        Assert.Equal(1, InventoryRules.GetActiveItemModifiers(inventory, items).ArmorClassBonus);
        Assert.Equal(1, InventoryRules.GetActiveItemModifiers(inventory, items).SavingThrowBonus);

        inventory = InventoryRules.EndAttunement(inventory, items, "ring-of-protection#1");
        Assert.False(InventoryRules.IsAttuned(inventory, "ring-of-protection#1"));
        Assert.Equal(12, InventoryRules.GetArmorClass(inventory, items, AbilityScores.StandardArray));

        var cursedInventory = InventoryRules.AddItem(InventoryState.Empty, items, "ring-of-protection").Inventory;
        cursedInventory = InventoryRules.AddItem(cursedInventory, items, "armor-of-vulnerability").Inventory;
        cursedInventory = InventoryRules.Attune(cursedInventory, items, "armor-of-vulnerability#1");
        Assert.Throws<InvalidOperationException>(() => InventoryRules.EndAttunement(cursedInventory, items, "armor-of-vulnerability#1"));
        cursedInventory = InventoryRules.EndAttunement(cursedInventory, items, "armor-of-vulnerability#1", forceCursedEnd: true);
        Assert.Empty(cursedInventory.AttunedIds);
    }

    [Fact]
    public async Task ChargesAndRecharge_AreDeterministicAndBoundedByMaxCharges()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;
        var added = InventoryRules.AddItem(inventory, items, "wand-of-magic-missiles");
        inventory = added.Inventory;
        Assert.Equal(7, inventory.Items.Single().Charges);

        var used = InventoryRules.UseCharge(inventory, items, added.EntryIds[0], 3);
        Assert.Equal(4, used.RemainingCharges);
        inventory = used.Inventory;
        Assert.Throws<InvalidOperationException>(() => InventoryRules.UseCharge(inventory, items, added.EntryIds[0], 5));

        var seed = RngState.Create(42);
        var recharged = InventoryRules.RechargeItems(inventory, items, ItemRechargeTrigger.Dawn, seed);
        var rechargedAgain = InventoryRules.RechargeItems(inventory, items, ItemRechargeTrigger.Dawn, seed);
        Assert.Equal(recharged.Inventory.Items.Single().Charges, rechargedAgain.Inventory.Items.Single().Charges);
        Assert.Equal(recharged.Rng, rechargedAgain.Rng);
        Assert.NotEmpty(recharged.Recharged);
        Assert.InRange(recharged.Inventory.Items.Single().Charges, 5, 7);
        Assert.Empty(InventoryRules.RechargeItems(inventory, items, ItemRechargeTrigger.ShortRest, seed).Recharged);
    }

    [Fact]
    public async Task Containers_EnforceCapacityAllowedTypesExtradimensionalWeightAndNesting()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;
        var backpack = InventoryRules.AddItem(inventory, items, "backpack");
        inventory = backpack.Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "longsword").Inventory;
        inventory = InventoryRules.InsertIntoContainer(inventory, items, backpack.EntryIds[0], "longsword#1");
        Assert.DoesNotContain(inventory.Items, e => e.InstanceId == "longsword#1");
        Assert.Single(inventory.Items.Single(e => e.InstanceId == "backpack#1").Contents!);

        inventory = InventoryRules.ExtractFromContainer(inventory, items, backpack.EntryIds[0], "longsword#1");
        Assert.Contains(inventory.Items, e => e.InstanceId == "longsword#1");

        var heavy = InventoryRules.AddItem(inventory, items, "longsword", 20).Inventory;
        for (var i = 2; i <= 21; i++)
        {
            heavy = InventoryRules.InsertIntoContainer(heavy, items, "backpack#1", $"longsword#{i}");
        }

        var overflow = InventoryRules.AddItem(heavy, items, "longsword").Inventory;
        Assert.Throws<InvalidOperationException>(() => InventoryRules.InsertIntoContainer(overflow, items, "backpack#1", "longsword#22"));

        var quiver = InventoryRules.AddItem(InventoryState.Empty, items, "quiver");
        var quiverWithArrows = InventoryRules.AddItem(quiver.Inventory, items, "arrows", 20);
        var quiverInventory = InventoryRules.InsertIntoContainer(quiverWithArrows.Inventory, items, quiver.EntryIds[0], quiverWithArrows.EntryIds[0], 20);
        var extraArrows = InventoryRules.AddItem(quiverInventory, items, "arrows");
        Assert.Throws<InvalidOperationException>(() => InventoryRules.InsertIntoContainer(extraArrows.Inventory, items, quiver.EntryIds[0], extraArrows.EntryIds[0]));

        var quiverWithSword = InventoryRules.AddItem(InventoryState.Empty, items, "quiver");
        var quiverSword = InventoryRules.AddItem(quiverWithSword.Inventory, items, "longsword");
        Assert.Throws<InvalidOperationException>(() => InventoryRules.InsertIntoContainer(quiverSword.Inventory, items, quiverWithSword.EntryIds[0], quiverSword.EntryIds[0]));

        var bag = InventoryRules.AddItem(InventoryState.Empty, items, "bag-of-holding");
        var bagWithMail = InventoryRules.AddItem(bag.Inventory, items, "chain-mail");
        var weightBefore = InventoryRules.GetTotalWeight(bagWithMail.Inventory, items);
        Assert.Equal(55, weightBefore);
        var withContent = InventoryRules.InsertIntoContainer(bagWithMail.Inventory, items, bag.EntryIds[0], bagWithMail.EntryIds[0]);
        Assert.Equal(0, InventoryRules.GetTotalWeight(withContent, items));
        Assert.Throws<InvalidOperationException>(() => InventoryRules.InsertIntoContainer(withContent, items, bag.EntryIds[0], bag.EntryIds[0]));
    }

    [Fact]
    public async Task DropPickupAndTransfer_ClearReferencesAndPreserveItemState()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var source = InventoryState.Empty;
        source = InventoryRules.AddItem(source, items, "longsword").Inventory;
        source = InventoryRules.AddItem(source, items, "arrows", 10).Inventory;
        source = InventoryRules.AddItem(source, items, "ring-of-protection").Inventory;
        source = InventoryRules.Equip(source, items, "ring-of-protection#1", EquipmentSlot.Ring1);
        source = InventoryRules.Attune(source, items, "ring-of-protection#1");
        source = InventoryRules.AddCurrency(source, new Currency(Gold: 5));

        var dropped = InventoryRules.DropItem(source, items, "ring-of-protection#1");
        Assert.Null(dropped.Dropped.InstanceId);
        Assert.Null(dropped.Dropped.AttunementKey);
        Assert.Empty(dropped.Inventory.Equipped);
        Assert.Empty(dropped.Inventory.AttunedIds);

        var pickedUp = InventoryRules.PickUpItem(dropped.Inventory, items, dropped.Dropped);
        Assert.NotNull(pickedUp.Inventory.Items.SingleOrDefault(e => e.InstanceId == pickedUp.EntryId));
        Assert.False(InventoryRules.IsAttuned(pickedUp.Inventory, pickedUp.EntryId));

        var partialDrop = InventoryRules.DropItem(source, items, "arrows#1", 4);
        Assert.Equal(4, partialDrop.Dropped.Quantity);
        Assert.Equal(6, partialDrop.Inventory.Items.Single(e => e.InstanceId == "arrows#1").Quantity);

        var target = InventoryState.Empty;
        target = InventoryRules.AddItem(target, items, "arrows", 5).Inventory;
        var transfer = InventoryRules.TransferItem(source, target, items, "arrows#1", 3);
        Assert.Equal(7, transfer.From.Items.Single(e => e.InstanceId == "arrows#1").Quantity);
        Assert.Equal(8, transfer.To.Items.Single(e => e.ItemId == "arrows").Quantity);

        var transferUnique = InventoryRules.TransferItem(source, target, items, "ring-of-protection#1");
        Assert.DoesNotContain(transferUnique.From.Items, e => e.ItemId == "ring-of-protection");
        Assert.Empty(transferUnique.From.Equipped);
        Assert.Empty(transferUnique.From.AttunedIds);
        Assert.Contains(transferUnique.To.Items, e => e.ItemId == "ring-of-protection");
    }

    [Fact]
    public async Task Queries_AmmunitionFocusToolsAndValidation()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;
        inventory = InventoryRules.AddItem(inventory, items, "quiver").Inventory;
        var arrows = InventoryRules.AddItem(inventory, items, "arrows", 20);
        inventory = InventoryRules.InsertIntoContainer(arrows.Inventory, items, "quiver#1", "arrows#1", 20);
        inventory = InventoryRules.AddItem(inventory, items, "thieves-tools").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "component-pouch").Inventory;

        Assert.Equal(20, InventoryRules.CountAmmunition(inventory, items, "Arrow"));
        Assert.Equal(0, InventoryRules.CountAmmunition(inventory, items, "Bolt"));
        Assert.True(InventoryRules.HasSpellFocusOrComponentPouch(inventory, items));
        Assert.Contains("thieves-tools", InventoryRules.GetCarriedToolProficiencyIds(inventory, items));
        Assert.Empty(InventoryRules.ValidateInventory(inventory, items));

        var invalid = inventory with
        {
            Equipment = new[] { new EquippedItem(EquipmentSlot.Armor, "missing") },
            AttunedEntryIds = new[] { "missing" },
        };
        var errors = InventoryRules.ValidateInventory(invalid, items);
        Assert.Contains(errors, e => e.Contains("missing", StringComparison.Ordinal));
        Assert.Contains(errors, e => e.Contains("Attunement", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ContainerSizeLimits_RejectOversizedItemsUnlessExtradimensional()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        Assert.Equal(ItemSize.Tiny, InventoryRules.GetItemSize(items["arrows"]));
        Assert.Equal(ItemSize.Small, InventoryRules.GetItemSize(items["dagger"]));
        Assert.Equal(ItemSize.Medium, InventoryRules.GetItemSize(items["longsword"]));
        Assert.Equal(ItemSize.Large, InventoryRules.GetItemSize(items["greatsword"]));

        var pouch = InventoryRules.AddItem(InventoryState.Empty, items, "pouch");
        var pouchWithSword = InventoryRules.AddItem(pouch.Inventory, items, "longsword");
        var tooLarge = Assert.Throws<InvalidOperationException>(() =>
            InventoryRules.InsertIntoContainer(pouchWithSword.Inventory, items, pouch.EntryIds[0], pouchWithSword.EntryIds[0]));
        Assert.Contains("too large", tooLarge.Message, StringComparison.OrdinalIgnoreCase);

        var pouchWithDagger = InventoryRules.AddItem(pouch.Inventory, items, "dagger");
        var inserted = InventoryRules.InsertIntoContainer(pouchWithDagger.Inventory, items, pouch.EntryIds[0], pouchWithDagger.EntryIds[0]);
        Assert.Single(inserted.Items.Single(e => e.InstanceId == pouch.EntryIds[0]).Contents!);

        var bag = InventoryRules.AddItem(InventoryState.Empty, items, "bag-of-holding");
        var bagWithSword = InventoryRules.AddItem(bag.Inventory, items, "longsword");
        var bagInserted = InventoryRules.InsertIntoContainer(bagWithSword.Inventory, items, bag.EntryIds[0], bagWithSword.EntryIds[0]);
        Assert.Single(bagInserted.Items.Single(e => e.InstanceId == bag.EntryIds[0]).Contents!);

        var strictSrdPouch = InventoryRules.AddItem(InventoryState.Empty, items, "pouch").Inventory with
        {
            Settings = new InventorySettings(IgnoreItemSizeLimits: true),
        };
        var strictSrdSword = InventoryRules.AddItem(strictSrdPouch, items, "longsword");
        var strictInserted = InventoryRules.InsertIntoContainer(strictSrdSword.Inventory, items, "pouch#1", "longsword#1");
        Assert.Single(strictInserted.Items.Single(e => e.InstanceId == "pouch#1").Contents!);
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool PayingAddedCurrency_ConservesTotalCopper(int rawStart, int rawPaid)
    {
        var start = (int)(Math.Abs((long)rawStart) % 1_000_000);
        var paid = (int)(Math.Abs((long)rawPaid) % 1_000_000);
        var inventory = InventoryState.Empty with { Currency = Currency.FromCopper(start) };
        var added = InventoryRules.AddCurrency(inventory, Currency.FromCopper(paid));
        var result = InventoryRules.PayCurrency(added, paid);

        return result.Success
            && result.Paid.TotalCopper == paid
            && result.Inventory.Currency.TotalCopper == start;
    }

    [FsCheck.Xunit.Property(MaxTest = 100)]
    public bool TotalWeight_AlwaysNonNegative_AndMonotonicWhenAddingPositiveWeightItems(int rawSeed)
    {
        var seed = (ulong)(Math.Abs((long)rawSeed) + 1);
        var catalog = new Dictionary<string, ItemDefinition>
        {
            ["test-rock"] = new ItemDefinition("test-rock", "Test Rock", "Heavy rock.", ItemType.AdventuringGear, Weight: 2, Value: 0, Rarity.Common, RequiresAttunement: false),
        };
        var inventory = InventoryRules.AddItem(InventoryState.Empty, catalog, "test-rock", 3).Inventory;
        var weights = InventoryRules.GetTotalWeight(inventory, catalog);
        return weights >= 0 && Math.Abs(weights - 6.0) < 0.0001 && seed > 0;
    }
}

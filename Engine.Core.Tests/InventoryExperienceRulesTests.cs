namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Xunit;

public sealed class InventoryExperienceRulesTests
{
    private readonly TestContentFixture fixture = new();

    private async Task<GameContent> LoadContentAsync()
        => await new JsonContentLoader(this.fixture.ContentRoot).LoadAsync();

    [Fact]
    public async Task EquipReplacing_SwapsOccupiedSlotAndDisplacesTwoHandedConflicts()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;
        inventory = InventoryRules.AddItem(inventory, items, "longsword").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "leather-armor").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "shield").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "greatsword").Inventory;

        inventory = InventoryRules.Equip(inventory, items, "leather-armor#1", EquipmentSlot.Armor);
        inventory = InventoryRules.Equip(inventory, items, "longsword#1", EquipmentSlot.MainHand);
        Assert.Throws<InvalidOperationException>(() => InventoryRules.Equip(inventory, items, "greatsword#1", EquipmentSlot.MainHand));

        var swap = InventoryRules.EquipReplacing(inventory, items, "greatsword#1", EquipmentSlot.MainHand);
        Assert.Equal("greatsword#1", Assert.Single(swap.Inventory.Equipped, equipped => equipped.Slot == EquipmentSlot.MainHand).EntryId);
        Assert.Contains(swap.Displaced, equipped => equipped.EntryId == "longsword#1" && equipped.Slot == EquipmentSlot.MainHand);
        Assert.Contains(swap.Inventory.Items, item => item.InstanceId == "longsword#1");
        Assert.Equal(0, InventoryRules.GetFreeHands(swap.Inventory, items));

        var offHandSwap = InventoryRules.EquipReplacing(swap.Inventory, items, "shield#1", EquipmentSlot.OffHand);
        Assert.Equal("shield#1", Assert.Single(offHandSwap.Inventory.Equipped, equipped => equipped.Slot == EquipmentSlot.OffHand).EntryId);
        Assert.Contains(offHandSwap.Displaced, equipped => equipped.EntryId == "greatsword#1" && equipped.Slot == EquipmentSlot.MainHand);
        Assert.DoesNotContain(offHandSwap.Inventory.Equipped, equipped => equipped.Slot == EquipmentSlot.MainHand);
        Assert.Empty(InventoryRules.ValidateInventory(offHandSwap.Inventory, items));
    }

    [Fact]
    public async Task RestoreItem_PreservesStateAndNeverRefreshesCharges()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;
        var added = InventoryRules.AddItem(inventory, items, "wand-of-magic-missiles");
        inventory = added.Inventory;
        inventory = InventoryRules.UseCharge(inventory, items, added.EntryIds[0], 5).Inventory;
        var sold = inventory.Items.Single();

        var restored = InventoryRules.RestoreItem(InventoryState.Empty, items, sold with { InstanceId = null, AttunementKey = "stale" });
        var restoredEntry = Assert.Single(restored.Inventory.Items);
        Assert.Equal(2, restoredEntry.Charges);
        Assert.Null(restoredEntry.AttunementKey);
        Assert.Equal("wand-of-magic-missiles#1", restored.EntryId);

        var unidentified = new ItemEntry("potion-of-healing", 1, 0, null, null, Identified: false);
        var unidentifiedRestored = InventoryRules.RestoreItem(InventoryState.Empty, items, unidentified);
        Assert.False(Assert.Single(unidentifiedRestored.Inventory.Items).Identified);

        var identifiedStack = InventoryRules.AddItem(InventoryState.Empty, items, "torch", 1).Inventory;
        var unidentifiedStack = InventoryRules.RestoreItem(identifiedStack, items, new ItemEntry("torch", 2, 0, null, null, Identified: false));
        Assert.Equal(2, unidentifiedStack.Inventory.Items.Count);
        Assert.Contains(unidentifiedStack.Inventory.Items, item => item.ItemId == "torch" && !item.Identified && item.Quantity == 2);
    }

    [Fact]
    public async Task EntriesHaveSameState_IgnoresQuantityIdentityAndAttunementOnly()
    {
        var first = new ItemEntry("wand-of-magic-missiles", 1, 4, "wand-of-magic-missiles#1", "wand-of-magic-missiles");
        var same = new ItemEntry("wand-of-magic-missiles", 3, 4, "wand-of-magic-missiles#9", null);
        var differentCharges = new ItemEntry("wand-of-magic-missiles", 1, 7, "wand-of-magic-missiles#2");
        var differentIdentified = new ItemEntry("wand-of-magic-missiles", 1, 4, "wand-of-magic-missiles#3", null, Identified: false);
        Assert.True(InventoryRules.EntriesHaveSameState(first, same));
        Assert.False(InventoryRules.EntriesHaveSameState(first, differentCharges));
        Assert.False(InventoryRules.EntriesHaveSameState(first, differentIdentified));

        var weaponA = ItemEntry("longsword");
        var weaponB = ItemEntry("longsword");
        weaponB = weaponB with { Contents = new[] { new ItemEntry("torch", 1) } };
        Assert.False(InventoryRules.EntriesHaveSameState(weaponA, weaponB));

        static ItemEntry ItemEntry(string id) => new(id, 1, 0, id + "#1");
    }

    [Fact]
    public async Task ContainerUsageAndEntrySize_ReportCapacityInputs()
    {
        var content = await this.LoadContentAsync();
        var items = content.Items;
        var inventory = InventoryState.Empty;
        inventory = InventoryRules.AddItem(inventory, items, "pouch").Inventory;
        inventory = InventoryRules.AddItem(inventory, items, "arrows", 5).Inventory;
        inventory = InventoryRules.InsertIntoContainer(inventory, items, "pouch#1", "arrows#1", 5);
        var pouch = inventory.Items.Single(item => item.ItemId == "pouch");
        var usage = InventoryRules.GetContainerUsage(pouch, items);
        Assert.Equal(5, usage.UsedCount);
        Assert.Equal(5 * items["arrows"].Weight, usage.UsedWeightLb);
        Assert.Equal(ItemSize.Small, InventoryRules.GetEntrySize(pouch, items));
    }

    [Fact]
    public void SaveCodec_RoundTripsMerchantBuybackLedgerWithExactItemState()
    {
        var fixture = new TestCharacterFixture();
        var character = fixture.CreateLevelOne("fighter");
        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { new PartyMember(character.Id, character.OwnerId) }, new[] { new PartyMember(character.Id, character.OwnerId) }),
            new Dictionary<Guid, Character> { [character.Id] = character },
            new GameClock(0),
            RngState.Create(11),
            WorldRuntime: new WorldRuntimeState
            {
                Merchants = new Dictionary<string, MerchantRuntimeSnapshot>
                {
                    ["merchant-1"] = new MerchantRuntimeSnapshot(
                        "merchant-1",
                        1234,
                        new Dictionary<string, int> { ["torch"] = 4 },
                        new[]
                        {
                            new MerchantBuybackRecord(
                                "buyback-1",
                                new ItemEntry("wand-of-magic-missiles", 1, 2, null, null, Identified: true),
                                350),
                        }),
                },
            },
            Timestamp: new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc));

        var bytes = SaveCodec.Serialize(state);
        var decoded = SaveCodec.Decode(bytes);
        var merchant = decoded.State.WorldRuntime!.Merchants["merchant-1"];
        Assert.Equal(1234, merchant.Copper);
        Assert.Equal(4, merchant.Stock["torch"]);
        var entry = Assert.Single(merchant.BuybackEntries);
        Assert.Equal("buyback-1", entry.BuybackId);
        Assert.Equal(350, entry.UnitPriceCopper);
        Assert.Equal("wand-of-magic-missiles", entry.Entry.ItemId);
        Assert.Equal(2, entry.Entry.Charges);
        Assert.True(entry.Entry.Identified);
    }
}

namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class InventoryMerchantProtocolTests
{
    private static T RoundTrip<T>(T message)
    {
        var bytes = MessagePackSerializer.Serialize(message);
        var result = MessagePackSerializer.Deserialize<T>(bytes);
        Assert.NotNull(result);
        var bytesAgain = MessagePackSerializer.Serialize(result);
        Assert.Equal(bytes, bytesAgain);
        return result;
    }

    [Fact]
    public void InventoryEntryAndEquippedDetail_RoundTripAllFields()
    {
        var detail = new GameItemDetailMessage
        {
            Type = "Weapon",
            Category = "Martial Melee",
            Rarity = "Rare",
            ValueCopper = 400,
            Weight = 3,
            Size = "Medium",
            AllowedSlots = new[] { 1, 2 },
            Damage = "1d8",
            DamageType = "Slashing",
            VersatileDamage = "1d10",
            WeaponProperties = new[] { "Versatile" },
            MasteryProperty = "Sap",
            ArmorType = "Medium",
            BaseArmorClass = 14,
            ArmorClassBonus = 2,
            StrengthRequirement = 12,
            StealthDisadvantage = true,
            Effects = new[] { "ac:+1", "save:+1" },
            RequiresAttunement = true,
            AttunementPrerequisite = "a Spellcaster",
            MaxCharges = 7,
            Recharge = "1d6+1 at dawn",
            ToolCategory = "ArtisansTools",
            IsContainer = true,
            ContainerCapacityWeightLb = 30,
            ContainerUsedWeightLb = 4.5,
            ContainerCapacityCount = 20,
            ContainerUsedCount = 2,
            ContainerAllowedItemType = "Ammunition",
            ContainerMaxItemSize = "Small",
            ContainerExtradimensional = true,
            ContainerWeightlessContents = true,
            SpellId = "fireball",
            ChargesPerCast = 1,
            SpellCastLevel = 3,
            Unsupported = true,
            UnsupportedReason = "test",
            Description = "A detailed item.",
        };
        var entry = RoundTrip(new GameInventoryEntryMessage
        {
            EntryId = "longsword#1",
            ItemId = "longsword",
            Name = "Longsword",
            Quantity = 2,
            Weight = 6,
            Description = "A sword.",
            EquippedSlot = 1,
            Attuned = true,
            Charges = 2,
            IsContainer = true,
            Contents = new[]
            {
                new GameInventoryEntryMessage { EntryId = "torch#1", ItemId = "torch", Name = "Torch" },
            },
            AllowedSlots = new[] { 1, 2 },
            IsUsable = true,
            TargetsEnemy = true,
            RequiresAttunement = true,
            AttunementPrerequisite = "a Spellcaster",
            IsCursed = true,
            Detail = detail,
            AttunementPrerequisitesMet = false,
        });
        Assert.NotNull(entry.Detail);
        Assert.Equal("Martial Melee", entry.Detail!.Category);
        Assert.Equal("1d10", entry.Detail.VersatileDamage);
        Assert.Equal(new[] { "ac:+1", "save:+1" }, entry.Detail.Effects);
        Assert.Equal(30, entry.Detail.ContainerCapacityWeightLb);
        Assert.Equal(4.5, entry.Detail.ContainerUsedWeightLb);
        Assert.Equal("A detailed item.", entry.Detail.Description);
        Assert.False(entry.AttunementPrerequisitesMet);
        Assert.Equal("torch#1", Assert.Single(entry.Contents).EntryId);

        var equipped = RoundTrip(new GameEquippedItemMessage
        {
            Slot = 2,
            EntryId = "shield#1",
            ItemId = "shield",
            Name = "Shield",
            Detail = detail,
        });
        Assert.NotNull(equipped.Detail);
        Assert.Equal("test", equipped.Detail!.UnsupportedReason);
    }

    [Fact]
    public void MerchantMessages_RoundTripDetailsSellFlagsBuybackAndQuantities()
    {
        var detail = new GameItemDetailMessage { Type = "Potion", Category = "Potion", Description = "Heals." };
        var playerDetail = new GameCharacterDetailResponse
        {
            CharacterId = Guid.NewGuid(),
            Name = "Kael",
            InCombat = true,
            Inventory = new[]
            {
                new GameInventoryEntryMessage { EntryId = "torch#1", ItemId = "torch", Name = "Torch", Detail = detail },
            },
            Equipped = new[]
            {
                new GameEquippedItemMessage { Slot = 1, EntryId = "longsword#1", ItemId = "longsword", Name = "Longsword", Detail = detail },
            },
        };
        var response = RoundTrip(new MerchantInventoryResponse
        {
            MerchantId = "quartermaster",
            MerchantName = "Quartermaster",
            Description = "Supplies.",
            MerchantCopper = 25000,
            PlayerCopper = 999,
            Stock = new[]
            {
                new MerchantStockItemMessage { ItemId = "torch", Name = "Torch", Quantity = 5, PriceCopper = 1, Detail = detail },
            },
            SellableItems = new[]
            {
                new MerchantSellableItemMessage
                {
                    ItemId = "longsword",
                    Name = "Longsword",
                    Quantity = 1,
                    SellPriceCopper = 7,
                    EntryId = "longsword#1",
                    Detail = detail,
                    IsEquipped = true,
                    IsAttuned = true,
                    UnsellableReason = "Empty before selling.",
                    Charges = 2,
                },
            },
            Services = new[]
            {
                new MerchantServiceMessage { ServiceId = "lodging", Name = "Lodging", Description = "Rest.", CostCopper = 50 },
            },
            Buyback = new[]
            {
                new MerchantBuybackItemMessage
                {
                    BuybackId = "buyback-1",
                    ItemId = "wand-of-magic-missiles",
                    Name = "Wand of Magic Missiles",
                    Quantity = 1,
                    UnitPriceCopper = 200,
                    Charges = 3,
                    Detail = detail,
                },
            },
            PlayerDetail = playerDetail,
        });
        Assert.Equal(2, response.SellableItems[0].Charges);
        Assert.True(response.SellableItems[0].IsEquipped);
        Assert.True(response.SellableItems[0].IsAttuned);
        Assert.Equal("Empty before selling.", response.SellableItems[0].UnsellableReason);
        Assert.Equal("buyback-1", Assert.Single(response.Buyback).BuybackId);
        Assert.Equal(3, response.Buyback[0].Charges);
        Assert.True(response.PlayerDetail!.InCombat);
        Assert.Equal("Heals.", response.Stock[0].Detail!.Description);

        var trade = RoundTrip(new MerchantTradeRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            MerchantId = "quartermaster",
            Action = "buyback",
            TargetId = "buyback-1",
            Quantity = 2,
        });
        Assert.Equal("buyback", trade.Action);
        Assert.Equal(2, trade.Quantity);
    }
}

namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class InventoryMerchantServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public InventoryMerchantServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-inventory-server-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        this.runtime = new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            rng: RngState.Create(777));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(this.tempDirectory))
            {
                Directory.Delete(this.tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task EquipWithExplicitSlot_ReplacesAtomicallyAndBuildsDetail()
    {
        var started = await this.StartFighterSessionAsync("EquipHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        this.UpdateCharacter(started.Session, started.CharacterId, character =>
        {
            var inventory = InventoryState.Empty;
            inventory = InventoryRules.AddItem(inventory, content.Items, "leather-armor").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "longsword").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "greatsword").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "shield").Inventory;
            inventory = InventoryRules.Equip(inventory, content.Items, "leather-armor#1", EquipmentSlot.Armor);
            inventory = InventoryRules.Equip(inventory, content.Items, "longsword#1", EquipmentSlot.MainHand);
            return character with { Inventory = inventory };
        });

        var detail = await this.GetDetailAsync(started.PlayerId, started.GameId);
        var longsword = detail.Inventory.Single(item => item.ItemId == "longsword");
        Assert.NotNull(longsword.Detail);
        Assert.Equal("Weapon", longsword.Detail!.Type);
        Assert.Equal("1d8", longsword.Detail.Damage);
        Assert.Equal("Slashing", longsword.Detail.DamageType);
        Assert.Contains((int)EquipmentSlot.MainHand, longsword.Detail.AllowedSlots);
        Assert.Contains((int)EquipmentSlot.OffHand, longsword.Detail.AllowedSlots);
        Assert.NotNull(detail.Equipped.Single(item => item.ItemId == "longsword").Detail);
        Assert.False(detail.InCombat);

        var greatsword = detail.Inventory.Single(item => item.ItemId == "greatsword");
        var swap = Assert.IsType<GameInventoryActionResponse>(await this.runtime.HandleAsync(new EquipInventoryItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            EntryId = greatsword.EntryId,
            Slot = (int)EquipmentSlot.MainHand,
        }));
        Assert.True(swap.Success, swap.Message);
        Assert.Contains("unequipped", swap.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("greatsword", swap.Detail.Equipped.Single(item => item.Slot == (int)EquipmentSlot.MainHand).ItemId);
        Assert.Null(swap.Detail.Inventory.Single(item => item.ItemId == "longsword").EquippedSlot);
        Assert.Contains(swap.Detail.Inventory, item => item.ItemId == "longsword");

        var shield = swap.Detail.Inventory.Single(item => item.ItemId == "shield");
        var offHandSwap = Assert.IsType<GameInventoryActionResponse>(await this.runtime.HandleAsync(new EquipInventoryItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            EntryId = shield.EntryId,
            Slot = (int)EquipmentSlot.OffHand,
        }));
        Assert.True(offHandSwap.Success, offHandSwap.Message);
        Assert.Equal("shield", offHandSwap.Detail.Equipped.Single(item => item.Slot == (int)EquipmentSlot.OffHand).ItemId);
        Assert.DoesNotContain(offHandSwap.Detail.Equipped, item => item.Slot == (int)EquipmentSlot.MainHand);
        Assert.Null(offHandSwap.Detail.Inventory.Single(item => item.ItemId == "greatsword").EquippedSlot);
        await started.Session.ShutdownAsync();
    }

    [Fact]
    public async Task MerchantInventory_ExposesDetailsSellFlagsAndUnsellableContainers()
    {
        var started = await this.StartFighterSessionAsync("ShopHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        this.UpdateCharacter(started.Session, started.CharacterId, character =>
        {
            var inventory = character.Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "wand-of-magic-missiles").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "ring-of-protection").Inventory;
            inventory = InventoryRules.Equip(inventory, content.Items, "ring-of-protection#1", EquipmentSlot.Ring1);
            inventory = InventoryRules.Attune(inventory, content.Items, "ring-of-protection#1");
            inventory = InventoryRules.AddItem(inventory, content.Items, "backpack").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "torch").Inventory;
            inventory = InventoryRules.InsertIntoContainer(inventory, content.Items, "backpack#1", "torch#1");
            inventory = InventoryRules.AddCurrency(inventory, Currency.FromCopper(5000));
            return character with { Inventory = inventory };
        });

        var response = Assert.IsType<MerchantInventoryResponse>(await this.runtime.HandleAsync(new GetMerchantInventoryRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
        }));
        Assert.NotNull(response.PlayerDetail);
        Assert.Equal(5000, response.PlayerCopper);
        Assert.NotEmpty(response.Stock);
        Assert.All(response.Stock, item => Assert.NotNull(item.Detail));
        var torchStock = response.Stock.Single(item => item.ItemId == "torch");
        Assert.Equal("AdventuringGear", torchStock.Detail!.Type);
        Assert.NotNull(torchStock.Detail.Description);

        var wand = response.SellableItems.Single(item => item.ItemId == "wand-of-magic-missiles");
        Assert.False(string.IsNullOrWhiteSpace(wand.EntryId));
        Assert.Equal(7, wand.Charges);
        Assert.NotNull(wand.Detail);
        Assert.Equal("7", wand.Detail!.MaxCharges?.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.False(wand.IsEquipped);
        Assert.False(wand.IsAttuned);
        Assert.Null(wand.UnsellableReason);

        var ring = response.SellableItems.Single(item => item.ItemId == "ring-of-protection");
        Assert.True(ring.IsEquipped);
        Assert.True(ring.IsAttuned);
        Assert.Contains("ac:+1", ring.Detail!.Effects);
        Assert.NotNull(response.PlayerDetail!.Equipped.Single(item => item.ItemId == "ring-of-protection").Detail);

        var backpack = response.SellableItems.Single(item => item.ItemId == "backpack");
        Assert.NotNull(backpack.UnsellableReason);
        Assert.Contains("Empty", backpack.UnsellableReason, StringComparison.OrdinalIgnoreCase);
        Assert.True(backpack.Detail!.IsContainer);
        Assert.Equal(1, backpack.Detail.ContainerUsedCount);
        await started.Session.ShutdownAsync();
    }

    [Fact]
    public async Task MerchantTrade_QuantitiesAreValidatedAtomically()
    {
        var started = await this.StartFighterSessionAsync("TradeHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        this.UpdateCharacter(started.Session, started.CharacterId, character =>
            character with { Inventory = InventoryRules.AddCurrency(character.Inventory, Currency.FromCopper(10000)) });
        var world = this.runtime.TryGetWorldRuntime(started.GameId)!;
        var merchant = world.GetOrCreateMerchantState(content.Merchants["watchtower-quartermaster"]);
        var stockBefore = merchant.Stock["torch"];
        var merchantCopperBefore = merchant.Copper;
        var firstShop = Assert.IsType<MerchantInventoryResponse>(await this.runtime.HandleAsync(new GetMerchantInventoryRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
        }));
        var unitPrice = firstShop.Stock.Single(item => item.ItemId == "torch").PriceCopper;

        var buy = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "buy",
            TargetId = "torch",
            Quantity = 3,
        }));
        Assert.True(buy.Success, buy.Message);
        Assert.Equal(stockBefore - 3, merchant.Stock["torch"]);
        Assert.Equal(merchantCopperBefore + (3 * unitPrice), merchant.Copper);
        var detailAfterBuy = await this.GetDetailAsync(started.PlayerId, started.GameId);
        Assert.Equal(10000 - (3 * unitPrice), TotalCopper(detailAfterBuy.Currency));

        var tooMany = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "buy",
            TargetId = "torch",
            Quantity = 999,
        }));
        Assert.False(tooMany.Success);
        Assert.Equal(stockBefore - 3, merchant.Stock["torch"]);
        Assert.Equal(merchantCopperBefore + (3 * unitPrice), merchant.Copper);

        var nonPositive = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "buy",
            TargetId = "torch",
            Quantity = 0,
        }));
        Assert.False(nonPositive.Success);
        Assert.Equal(stockBefore - 3, merchant.Stock["torch"]);

        var service = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "service",
            TargetId = firstShop.Services.FirstOrDefault()?.ServiceId ?? "lodging-common",
            Quantity = 2,
        }));
        Assert.False(service.Success);
        Assert.Contains("one at a time", service.Message, StringComparison.OrdinalIgnoreCase);

        this.UpdateCharacter(started.Session, started.CharacterId, character => character with { Inventory = character.Inventory with { Currency = Currency.Empty } });
        var broke = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "buy",
            TargetId = "torch",
            Quantity = 1,
        }));
        Assert.False(broke.Success);
        Assert.Contains("Not enough coin", broke.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(stockBefore - 3, merchant.Stock["torch"]);
        await started.Session.ShutdownAsync();
    }

    [Fact]
    public async Task MerchantSellAndBuyback_PreservesExactStateAndStripsEquipment()
    {
        var started = await this.StartFighterSessionAsync("SellHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        this.UpdateCharacter(started.Session, started.CharacterId, character =>
        {
            var inventory = character.Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "wand-of-magic-missiles").Inventory;
            inventory = InventoryRules.UseCharge(inventory, content.Items, "wand-of-magic-missiles#1", 5).Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "ring-of-protection").Inventory;
            inventory = InventoryRules.Equip(inventory, content.Items, "ring-of-protection#1", EquipmentSlot.Ring1);
            inventory = InventoryRules.Attune(inventory, content.Items, "ring-of-protection#1");
            inventory = InventoryRules.AddItem(inventory, content.Items, "backpack").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "torch", 3).Inventory;
            inventory = InventoryRules.InsertIntoContainer(inventory, content.Items, "backpack#1", "torch#1", 1);
            return character with { Inventory = inventory };
        });

        var shop = Assert.IsType<MerchantInventoryResponse>(await this.runtime.HandleAsync(new GetMerchantInventoryRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
        }));
        var wand = shop.SellableItems.Single(item => item.ItemId == "wand-of-magic-missiles");
        Assert.Equal(2, wand.Charges);

        var sellByItemId = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "sell",
            TargetId = "wand-of-magic-missiles",
            Quantity = 1,
        }));
        Assert.False(sellByItemId.Success);
        Assert.Contains("entry", sellByItemId.Message, StringComparison.OrdinalIgnoreCase);

        var walletBefore = shop.PlayerCopper;
        var sellWand = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "sell",
            TargetId = wand.EntryId,
            Quantity = 1,
        }));
        Assert.True(sellWand.Success, sellWand.Message);
        var world = this.runtime.TryGetWorldRuntime(started.GameId)!;
        var merchant = world.GetOrCreateMerchantState(content.Merchants["watchtower-quartermaster"]);
        Assert.DoesNotContain("wand-of-magic-missiles", merchant.Stock.Keys, StringComparer.OrdinalIgnoreCase);
        var ledger = Assert.Single(merchant.Buyback, entry => entry.Entry.ItemId == "wand-of-magic-missiles");
        Assert.Equal(2, ledger.Entry.Charges);
        Assert.Equal(wand.SellPriceCopper, ledger.UnitPriceCopper);

        var afterSell = Assert.IsType<MerchantInventoryResponse>(await this.runtime.HandleAsync(new GetMerchantInventoryRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
        }));
        Assert.DoesNotContain(afterSell.SellableItems, item => item.ItemId == "wand-of-magic-missiles");
        var buyback = Assert.Single(afterSell.Buyback, item => item.ItemId == "wand-of-magic-missiles");
        Assert.Equal(2, buyback.Charges);
        Assert.Equal(wand.SellPriceCopper, buyback.UnitPriceCopper);
        Assert.Equal(walletBefore + wand.SellPriceCopper, afterSell.PlayerCopper);

        var rebuy = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "buyback",
            TargetId = buyback.BuybackId,
            Quantity = 1,
        }));
        Assert.True(rebuy.Success, rebuy.Message);
        var afterRebuy = await this.GetDetailAsync(started.PlayerId, started.GameId);
        var restoredWand = afterRebuy.Inventory.Single(item => item.ItemId == "wand-of-magic-missiles");
        Assert.Equal(2, restoredWand.Charges);
        Assert.Equal(walletBefore, TotalCopper(afterRebuy.Currency));
        Assert.DoesNotContain(merchant.Buyback, entry => entry.Entry.ItemId == "wand-of-magic-missiles");

        var afterRebuyShop = Assert.IsType<MerchantInventoryResponse>(await this.runtime.HandleAsync(new GetMerchantInventoryRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
        }));
        var ring = afterRebuyShop.SellableItems.Single(item => item.ItemId == "ring-of-protection");
        Assert.True(ring.IsEquipped);
        Assert.True(ring.IsAttuned);
        var sellRing = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "sell",
            TargetId = ring.EntryId,
            Quantity = 1,
        }));
        Assert.True(sellRing.Success, sellRing.Message);
        var afterRingSell = await this.GetDetailAsync(started.PlayerId, started.GameId);
        Assert.DoesNotContain(afterRingSell.Inventory, item => item.ItemId == "ring-of-protection");
        Assert.Equal(0, afterRingSell.AttunedCount);
        Assert.DoesNotContain(afterRingSell.Equipped, item => item.ItemId == "ring-of-protection");
        var ringBuyback = Assert.Single(merchant.Buyback, entry => entry.Entry.ItemId == "ring-of-protection");
        var ringRebuy = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "buyback",
            TargetId = ringBuyback.BuybackId,
            Quantity = 1,
        }));
        Assert.True(ringRebuy.Success, ringRebuy.Message);
        var afterRingRebuy = await this.GetDetailAsync(started.PlayerId, started.GameId);
        var restoredRing = afterRingRebuy.Inventory.Single(item => item.ItemId == "ring-of-protection");
        Assert.False(restoredRing.Attuned);
        Assert.Null(restoredRing.EquippedSlot);
        Assert.Equal(0, afterRingRebuy.AttunedCount);

        var backpack = afterRingRebuy.Inventory.Single(item => item.ItemId == "backpack");
        var sellNonEmpty = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "sell",
            TargetId = backpack.EntryId,
            Quantity = 1,
        }));
        Assert.False(sellNonEmpty.Success);
        Assert.Contains("Empty", sellNonEmpty.Message, StringComparison.OrdinalIgnoreCase);
        var stillHeld = await this.GetDetailAsync(started.PlayerId, started.GameId);
        Assert.Contains(stillHeld.Inventory, item => item.ItemId == "backpack");

        var stockBeforeTorchSales = merchant.Stock.GetValueOrDefault("torch");
        for (var i = 0; i < 2; i++)
        {
            var currentShop = Assert.IsType<MerchantInventoryResponse>(await this.runtime.HandleAsync(new GetMerchantInventoryRequest
            {
                PlayerId = started.PlayerId,
                GameId = started.GameId,
                MerchantId = "watchtower-quartermaster",
            }));
            var torchEntry = currentShop.SellableItems.Single(item => item.ItemId == "torch");
            var sellTorch = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
            {
                PlayerId = started.PlayerId,
                GameId = started.GameId,
                MerchantId = "watchtower-quartermaster",
                Action = "sell",
                TargetId = torchEntry.EntryId,
                Quantity = 1,
            }));
            Assert.True(sellTorch.Success, sellTorch.Message);
        }

        var mergedTorch = Assert.Single(merchant.Buyback, entry => entry.Entry.ItemId == "torch");
        Assert.Equal(2, mergedTorch.Entry.Quantity);
        Assert.Equal(stockBeforeTorchSales, merchant.Stock.GetValueOrDefault("torch"));

        var restoredWorld = new SessionWorldRuntime();
        restoredWorld.ImportState(world.ExportState());
        var restoredMerchant = restoredWorld.GetOrCreateMerchantState(content.Merchants["watchtower-quartermaster"]);
        Assert.Equal(2, restoredMerchant.Buyback.Single(entry => entry.Entry.ItemId == "torch").Entry.Quantity);
        Assert.Equal(stockBeforeTorchSales, restoredMerchant.Stock.GetValueOrDefault("torch"));
        await started.Session.ShutdownAsync();
    }

    private async Task<StartedFighterSession> StartFighterSessionAsync(string username)
    {
        var profile = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = username,
            Password = "secret",
        }));
        var character = await this.CreateFighterVaultCharacterAsync(profile.PlayerId, "Kael");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = username + " Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village" },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.Id,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await this.runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { character.Id },
        }));
        var session = this.runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var activeCharacterId = session.State.Party.Active[0].CharacterId;
        var current = session.State.Characters[activeCharacterId];
        var positioned = current.Inventory with { Currency = Currency.Empty };
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters)
                {
                    [activeCharacterId] = current with { Inventory = positioned },
                },
                Exploration = (session.State.Exploration ?? new ExplorationState { SceneId = "watchtower-village" }) with
                {
                    Positions = new Dictionary<Guid, GridPosition> { [activeCharacterId] = new GridPosition(2, 3) },
                },
            },
            markDirty: false);
        return new StartedFighterSession(profile.PlayerId, started.GameId, session, activeCharacterId);
    }

    private async Task<GameCharacterDetailResponse> GetDetailAsync(Guid playerId, Guid gameId)
        => Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = playerId,
            GameId = gameId,
        }));

    private void UpdateCharacter(GameSession session, Guid characterId, Func<Character, Character> update)
    {
        var state = session.State;
        var characters = new Dictionary<Guid, Character>(state.Characters)
        {
            [characterId] = update(state.Characters[characterId]),
        };
        session.SetState(state with { Characters = characters }, markDirty: false);
    }

    private async Task<Character> CreateFighterVaultCharacterAsync(Guid ownerId, string name)
    {
        var service = new CharacterCreationService(
            this.runtime.ContentLoader,
            new GameState(Guid.NewGuid(), new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()), new Dictionary<Guid, Character>(), GameClock.Zero, RngState.Create(42), null, WorldState: new WorldState(), Timestamp: DateTime.UtcNow));
        await service.StartCreationAsync(ownerId);
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"));
        await service.SubmitChoiceAsync(
            ownerId,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: new Dictionary<Ability, int>
                {
                    [Ability.Strength] = 15,
                    [Ability.Dexterity] = 14,
                    [Ability.Constitution] = 13,
                    [Ability.Intelligence] = 12,
                    [Ability.Wisdom] = 10,
                    [Ability.Charisma] = 8,
                },
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }));
        var review = await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetName, Id: name, SecondaryId: "LawfulGood"));
        Assert.True(review.Success, review.Error?.Message);
        var final = await service.FinalizeAsync(ownerId);
        Assert.True(final.Success, final.Error?.Message);
        var built = service.State.Characters.Values.Single();
        var created = await this.runtime.Vault.CreateAsync(ownerId, built);
        Assert.True(created.Success, created.Error);
        return created.Character!;
    }

    private static long TotalCopper(Dictionary<string, int> currency)
        => currency.GetValueOrDefault("cp")
            + (currency.GetValueOrDefault("sp") * 10L)
            + (currency.GetValueOrDefault("ep") * 50L)
            + (currency.GetValueOrDefault("gp") * 100L)
            + (currency.GetValueOrDefault("pp") * 1000L);

    private sealed record StartedFighterSession(Guid PlayerId, Guid GameId, GameSession Session, Guid CharacterId);
}

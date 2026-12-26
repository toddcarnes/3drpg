namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class InventoryMerchantExperienceEndToEndTests : IDisposable
{
    private readonly string tempDirectory;

    public InventoryMerchantExperienceEndToEndTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-inventory-e2e-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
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
    public async Task InventoryController_RealTcpBrowseCompareEquipSwapContainerAndUseWork()
    {
        var runtime = this.CreateRuntime("inventory-flow");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "InventoryE2E", Password = "secret" }));
        var created = await CreateFighterOverTcpAsync(client, profile.PlayerId, "Mira");
        var started = await StartSoloSessionAsync(client, runtime, profile, created.CharacterId, "watchtower-village");
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var content = await runtime.ContentLoader.LoadAsync();
        var characterId = session.State.Party.Active[0].CharacterId;
        var current = session.State.Characters[characterId];
        var inventory = InventoryState.Empty;
        inventory = InventoryRules.AddItem(inventory, content.Items, "leather-armor").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "longsword").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "greatsword").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "shield").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "backpack").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "torch", 3).Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "potion-of-healing").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "ring-of-protection").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "arrows", 5).Inventory;
        inventory = InventoryRules.AddCurrency(inventory, Currency.FromCopper(2500));
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters)
                {
                    [characterId] = current with { Inventory = inventory, CurrentHp = 1 },
                },
                Exploration = (session.State.Exploration ?? new ExplorationState { SceneId = "watchtower-village" }) with
                {
                    Positions = new Dictionary<Guid, GridPosition> { [characterId] = new GridPosition(2, 3) },
                },
            },
            markDirty: false);

        var controller = new InventoryFlowController(profile.PlayerId, started.GameId, new ClientInventoryTransport(client), new InventoryViewState("sword", InventoryFilter.All, InventorySort.NameAsc));
        Assert.True(await controller.LoadAsync());
        Assert.Contains("Search: \"sword\"", controller.GetHeaderSummary(), StringComparison.OrdinalIgnoreCase);
        var swordMatches = controller.GetVisibleEntries();
        Assert.Equal(new[] { "greatsword", "longsword" }, swordMatches.Select(entry => entry.ItemId).ToArray());
        Assert.All(swordMatches, entry => Assert.NotNull(entry.Detail));

        controller.SetSearch(string.Empty);
        controller.SetFilter(InventoryFilter.Containers);
        Assert.Equal("backpack", Assert.Single(controller.GetVisibleEntries()).ItemId);
        controller.SetFilter(InventoryFilter.Consumables);
        Assert.Contains(controller.GetVisibleEntries(), entry => entry.ItemId == "potion-of-healing");
        Assert.Contains(controller.GetVisibleEntries(), entry => entry.ItemId == "arrows");
        Assert.DoesNotContain(controller.GetVisibleEntries(), entry => entry.ItemId == "torch");
        controller.SetFilter(InventoryFilter.All);
        controller.SetSort(InventorySort.ValueDesc);
        var sorted = controller.GetVisibleEntries();
        var sortedValues = sorted.Select(entry => entry.Detail?.ValueCopper ?? 0).ToArray();
        Assert.Equal(sortedValues.OrderByDescending(value => value).ToArray(), sortedValues);
        controller.SetSort(InventorySort.EquippedFirst);

        var longsword = controller.Detail!.Inventory.Single(entry => entry.ItemId == "longsword");
        var longswordActions = controller.GetItemActions(longsword);
        Assert.Contains(longswordActions, action => action.Kind == "equip" && action.Enabled);
        Assert.Contains(longswordActions, action => action.Kind == "move-container" && action.Enabled);
        Assert.Contains(longswordActions, action => action.Kind == "drop" && action.Enabled);
        var slotOptions = controller.GetEquipSlotOptions(longsword);
        Assert.Contains(slotOptions, option => option.Slot == (int)EquipmentSlot.MainHand && option.Label.Contains("empty", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(slotOptions, option => option.Slot == (int)EquipmentSlot.OffHand);
        var longswordComparison = ItemDetailFormatter.BuildComparisonLines(controller.Detail, longsword);
        Assert.Contains(longswordComparison, line => line.Contains("Compare [MainHand]", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(longswordComparison, line => line.Contains("1d8", StringComparison.OrdinalIgnoreCase));

        var equipLongsword = await controller.EquipAsync(longsword.EntryId, (int)EquipmentSlot.MainHand);
        Assert.True(equipLongsword.Success, equipLongsword.Message);
        Assert.Equal((int)EquipmentSlot.MainHand, controller.Detail!.Inventory.Single(entry => entry.ItemId == "longsword").EquippedSlot);

        var greatsword = controller.Detail.Inventory.Single(entry => entry.ItemId == "greatsword");
        var mainHandSlots = controller.GetEquipSlotOptions(greatsword);
        Assert.Contains("Longsword", mainHandSlots.Single(option => option.Slot == (int)EquipmentSlot.MainHand).Label, StringComparison.OrdinalIgnoreCase);
        var equipGreatsword = await controller.EquipAsync(greatsword.EntryId, (int)EquipmentSlot.MainHand);
        Assert.True(equipGreatsword.Success, equipGreatsword.Message);
        Assert.Contains("unequipped", equipGreatsword.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("greatsword", controller.Detail!.Equipped.Single(entry => entry.Slot == (int)EquipmentSlot.MainHand).ItemId);
        Assert.Null(controller.Detail.Inventory.Single(entry => entry.ItemId == "longsword").EquippedSlot);

        var shield = controller.Detail.Inventory.Single(entry => entry.ItemId == "shield");
        var equipShield = await controller.EquipAsync(shield.EntryId, (int)EquipmentSlot.OffHand);
        Assert.True(equipShield.Success, equipShield.Message);
        Assert.DoesNotContain(controller.Detail!.Equipped, entry => entry.Slot == (int)EquipmentSlot.MainHand);
        Assert.Equal((int)EquipmentSlot.OffHand, controller.Detail.Inventory.Single(entry => entry.ItemId == "shield").EquippedSlot);

        var backpack = controller.GetContainerEntry(controller.Detail.Inventory.Single(entry => entry.ItemId == "backpack").EntryId)!;
        Assert.Contains("0/30 lb", InventoryFlowController.GetContainerHeaderText(backpack), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(controller.GetEligibleItemsForContainer(backpack), entry => entry.IsContainer);
        var torch = controller.Detail.Inventory.Single(entry => entry.ItemId == "torch");
        Assert.Equal(3, InventoryFlowController.GetMaxMoveQuantity(backpack, torch));
        var moveIn = await controller.MoveIntoContainerAsync(backpack.EntryId, torch.EntryId, 2);
        Assert.True(moveIn.Success, moveIn.Message);
        backpack = controller.GetContainerEntry(backpack.EntryId)!;
        Assert.Equal(2, backpack.Detail!.ContainerUsedCount);
        Assert.Equal(1, InventoryFlowController.GetMaxMoveQuantity(backpack, controller.Detail.Inventory.Single(entry => entry.ItemId == "torch")));
        var movedTorch = Assert.Single(backpack.Contents, contentItem => contentItem.ItemId == "torch");
        Assert.Equal(2, movedTorch.Quantity);
        var visibleContents = InventoryFlowController.GetVisibleContainerContents(backpack, "torch");
        Assert.Equal("torch", Assert.Single(visibleContents).ItemId);
        var takeOut = await controller.TakeFromContainerAsync(backpack.EntryId, movedTorch.EntryId, 1);
        Assert.True(takeOut.Success, takeOut.Message);
        backpack = controller.GetContainerEntry(backpack.EntryId)!;
        Assert.Equal(1, backpack.Detail!.ContainerUsedCount);
        Assert.Equal(1, Assert.Single(backpack.Contents).Quantity);

        var potion = controller.Detail.Inventory.Single(entry => entry.ItemId == "potion-of-healing");
        Assert.Contains(controller.GetItemActions(potion), action => action.Kind == "use" && action.Enabled);
        Assert.Contains(controller.GetItemActions(potion), action => action.Kind == "assign-hotbar" && action.Enabled);
        Assert.DoesNotContain(longswordActions, action => action.Kind == "assign-hotbar");
        var usePotion = await controller.UseItemAsync(potion.ItemId, characterId);
        Assert.True(usePotion.Success, usePotion.Message);
        Assert.NotNull(controller.LatestSnapshot);
        Assert.True(session.State.Characters[characterId].CurrentHp > 1);

        var ring = controller.Detail.Inventory.Single(entry => entry.ItemId == "ring-of-protection");
        Assert.Contains(controller.GetItemActions(ring), action => action.Kind == "attune" && action.Enabled);
        var attune = await controller.AttuneAsync(ring.EntryId);
        Assert.True(attune.Success, attune.Message);
        Assert.Equal(1, controller.Detail!.AttunedCount);
        Assert.Contains(controller.GetItemActions(controller.Detail.Inventory.Single(entry => entry.ItemId == "ring-of-protection")), action => action.Kind == "end-attune" && action.Enabled);

        var dropRing = await controller.DropAsync(ring.EntryId, 1);
        Assert.True(dropRing.Success, dropRing.Message);
        Assert.DoesNotContain(controller.Detail!.Inventory, entry => entry.ItemId == "ring-of-protection");
        await server.StopAsync();
    }

    [Fact]
    public async Task InventoryController_CombatContextDisablesUnsafeActionsAndContainerMoves()
    {
        var detail = new GameCharacterDetailResponse
        {
            CharacterId = Guid.NewGuid(),
            Name = "Combatant",
            InCombat = true,
            Inventory = new[]
            {
                new GameInventoryEntryMessage
                {
                    EntryId = "longsword#1",
                    ItemId = "longsword",
                    Name = "Longsword",
                    Quantity = 1,
                    AllowedSlots = new[] { 1, 2 },
                    Detail = new GameItemDetailMessage { Type = "Weapon", AllowedSlots = new[] { 1, 2 }, Description = "Sword." },
                },
                new GameInventoryEntryMessage
                {
                    EntryId = "ring-of-protection#1",
                    ItemId = "ring-of-protection",
                    Name = "Ring of Protection",
                    Quantity = 1,
                    RequiresAttunement = true,
                    Attuned = false,
                    IsUsable = false,
                    AllowedSlots = new[] { 11, 12 },
                    Detail = new GameItemDetailMessage { Type = "Ring", AllowedSlots = new[] { 11, 12 } },
                },
                new GameInventoryEntryMessage
                {
                    EntryId = "backpack#1",
                    ItemId = "backpack",
                    Name = "Backpack",
                    Quantity = 1,
                    IsContainer = true,
                    Detail = new GameItemDetailMessage { Type = "AdventuringGear", IsContainer = true, ContainerCapacityWeightLb = 30, ContainerUsedWeightLb = 26 },
                },
            },
        };
        var transport = new StaticInventoryTransport(detail);
        var controller = new InventoryFlowController(Guid.NewGuid(), Guid.NewGuid(), transport);
        Assert.True(await controller.LoadAsync());
        var swordActions = controller.GetItemActions(detail.Inventory[0]);
        Assert.Contains(swordActions, action => action.Kind == "equip" && !action.Enabled && action.DisabledReason == "Cannot change equipment during combat.");
        Assert.Contains(swordActions, action => action.Kind == "drop" && !action.Enabled && action.DisabledReason == "Cannot drop items during combat.");
        Assert.Contains(swordActions, action => action.Kind == "move-container" && !action.Enabled && action.DisabledReason == "Cannot rearrange inventory during combat.");
        var ringActions = controller.GetItemActions(detail.Inventory[1]);
        Assert.Contains(ringActions, action => action.Kind == "attune" && !action.Enabled && action.DisabledReason == "Cannot attune items during combat.");
        var backpack = detail.Inventory[2];
        var torch = new GameInventoryEntryMessage
        {
            EntryId = "torch#1",
            ItemId = "torch",
            Name = "Torch",
            Quantity = 5,
            Detail = new GameItemDetailMessage { Type = "AdventuringGear", Size = "Small", Weight = 1 },
        };
        Assert.Equal(4, InventoryFlowController.GetMaxMoveQuantity(backpack, torch));
    }

    [Fact]
    public async Task MerchantController_RealTcpBuySellBuybackServicesAndPolicyWork()
    {
        var runtime = this.CreateRuntime("merchant-flow");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "MerchantE2E", Password = "secret" }));
        var created = await CreateFighterOverTcpAsync(client, profile.PlayerId, "Kael");
        var started = await StartSoloSessionAsync(client, runtime, profile, created.CharacterId, "watchtower-village");
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var content = await runtime.ContentLoader.LoadAsync();
        var characterId = session.State.Party.Active[0].CharacterId;
        var current = session.State.Characters[characterId];
        var inventory = InventoryState.Empty;
        inventory = InventoryRules.AddItem(inventory, content.Items, "wand-of-magic-missiles").Inventory;
        inventory = InventoryRules.UseCharge(inventory, content.Items, "wand-of-magic-missiles#1", 5).Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "ring-of-protection").Inventory;
        inventory = InventoryRules.Equip(inventory, content.Items, "ring-of-protection#1", EquipmentSlot.Ring1);
        inventory = InventoryRules.Attune(inventory, content.Items, "ring-of-protection#1");
        inventory = InventoryRules.AddItem(inventory, content.Items, "backpack").Inventory;
        inventory = InventoryRules.AddItem(inventory, content.Items, "torch", 3).Inventory;
        inventory = InventoryRules.InsertIntoContainer(inventory, content.Items, "backpack#1", "torch#1", 1);
        inventory = InventoryRules.AddCurrency(inventory, Currency.FromCopper(2000));
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters)
                {
                    [characterId] = current with { Inventory = inventory },
                },
                Exploration = (session.State.Exploration ?? new ExplorationState { SceneId = "watchtower-village" }) with
                {
                    Positions = new Dictionary<Guid, GridPosition> { [characterId] = new GridPosition(2, 3) },
                },
            },
            markDirty: false);

        Assert.False(MerchantFlowController.RequiresConfirmation("buy", 1, 5));
        Assert.True(MerchantFlowController.RequiresConfirmation("buy", 2, 2));
        Assert.True(MerchantFlowController.RequiresConfirmation("buy", 1, 1000));
        Assert.True(MerchantFlowController.RequiresConfirmation("sell", 1, 5, isEquipped: true));
        Assert.True(MerchantFlowController.RequiresConfirmation("sell", 1, 5, isAttuned: true));
        Assert.True(MerchantFlowController.RequiresConfirmation("service", 1, 1));
        Assert.False(MerchantFlowController.RequiresConfirmation("buyback", 1, 5));

        var controller = new MerchantFlowController(profile.PlayerId, started.GameId, new ClientMerchantTransport(client));
        Assert.True(await controller.LoadAsync("watchtower-quartermaster"));
        var shop = controller.Inventory!;
        Assert.NotNull(shop.PlayerDetail);
        Assert.NotEmpty(shop.Stock);
        Assert.All(shop.Stock, item => Assert.NotNull(item.Detail));
        controller.SetStockSearch("torch");
        Assert.Contains(controller.GetVisibleStock(), item => item.ItemId == "torch");
        Assert.All(controller.GetVisibleStock(), item => Assert.Contains("torch", item.Name, StringComparison.OrdinalIgnoreCase));
        controller.SetStockSearch(string.Empty);
        controller.SetStockSort(MerchantSort.PriceDesc);
        var priceDesc = controller.GetVisibleStock();
        Assert.True(priceDesc.First().PriceCopper >= priceDesc.Last().PriceCopper);

        var armorStock = shop.Stock.Single(item => item.ItemId == "leather-armor");
        Assert.NotEmpty(controller.GetStockDetailLines(armorStock));
        Assert.Contains(controller.GetStockComparisonLines(armorStock), line => line.Contains("Compare [Armor]", StringComparison.OrdinalIgnoreCase));

        var torchStock = shop.Stock.Single(item => item.ItemId == "torch");
        var torchRange = controller.GetBuyRange(torchStock);
        Assert.True(torchRange.MaxQuantity >= 2);
        var walletBefore = shop.PlayerCopper;
        var buyTwo = await controller.BuyAsync("torch", 2);
        Assert.True(buyTwo.Success, buyTwo.Message);
        Assert.NotNull(buyTwo.Snapshot);
        Assert.Equal(walletBefore - (2 * torchStock.PriceCopper), controller.Inventory!.PlayerCopper);
        Assert.Equal(torchStock.Quantity - 2, controller.Inventory.Stock.Single(item => item.ItemId == "torch").Quantity);

        var wand = controller.Inventory.SellableItems.Single(item => item.ItemId == "wand-of-magic-missiles");
        Assert.Equal(2, wand.Charges);
        Assert.Contains(controller.GetSellableDetailLines(wand), line => line.Contains("Charges: 2/", StringComparison.OrdinalIgnoreCase));
        var walletBeforeSell = controller.Inventory.PlayerCopper;
        var sellWand = await controller.SellAsync(wand.EntryId, 1);
        Assert.True(sellWand.Success, sellWand.Message);
        Assert.DoesNotContain(controller.Inventory!.SellableItems, item => item.ItemId == "wand-of-magic-missiles");
        var wandBuyback = Assert.Single(controller.Inventory.Buyback, item => item.ItemId == "wand-of-magic-missiles");
        Assert.Equal(2, wandBuyback.Charges);
        Assert.Equal(walletBeforeSell + wand.SellPriceCopper, controller.Inventory.PlayerCopper);

        var buyback = await controller.BuybackAsync(wandBuyback.BuybackId, 1);
        Assert.True(buyback.Success, buyback.Message);
        Assert.DoesNotContain(controller.Inventory!.Buyback, item => item.ItemId == "wand-of-magic-missiles");
        var restoredWand = controller.Inventory.PlayerDetail!.Inventory.Single(item => item.ItemId == "wand-of-magic-missiles");
        Assert.Equal(2, restoredWand.Charges);
        Assert.Equal(walletBeforeSell, controller.Inventory.PlayerCopper);

        var ring = controller.Inventory.SellableItems.Single(item => item.ItemId == "ring-of-protection");
        Assert.True(ring.IsEquipped);
        Assert.True(ring.IsAttuned);
        Assert.Contains("equipped", controller.DescribeSell(ring, 1), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("de-attuned", controller.DescribeSell(ring, 1), StringComparison.OrdinalIgnoreCase);
        var sellRing = await controller.SellAsync(ring.EntryId, 1);
        Assert.True(sellRing.Success, sellRing.Message);
        Assert.Equal(0, controller.Inventory!.PlayerDetail!.AttunedCount);
        var ringBuyback = Assert.Single(controller.Inventory.Buyback, item => item.ItemId == "ring-of-protection");
        var ringRebuy = await controller.BuybackAsync(ringBuyback.BuybackId, 1);
        Assert.True(ringRebuy.Success, ringRebuy.Message);
        var restoredRing = controller.Inventory!.PlayerDetail!.Inventory.Single(item => item.ItemId == "ring-of-protection");
        Assert.False(restoredRing.Attuned);
        Assert.Null(restoredRing.EquippedSlot);

        var backpack = controller.Inventory.SellableItems.Single(item => item.ItemId == "backpack");
        Assert.NotNull(backpack.UnsellableReason);
        Assert.False(controller.GetSellRange(backpack).MaxQuantity > 0);
        Assert.Contains("Empty", controller.GetSellRange(backpack).UnavailableReason!, StringComparison.OrdinalIgnoreCase);
        var sellBackpack = await controller.SellAsync(backpack.EntryId, 1);
        Assert.False(sellBackpack.Success);
        Assert.Contains("Empty", sellBackpack.Message, StringComparison.OrdinalIgnoreCase);

        for (var i = 0; i < 2; i++)
        {
            var torchEntry = controller.Inventory.SellableItems.Single(item => item.ItemId == "torch");
            var sellTorch = await controller.SellAsync(torchEntry.EntryId, 1);
            Assert.True(sellTorch.Success, sellTorch.Message);
        }

        var mergedTorch = Assert.Single(controller.Inventory.Buyback, item => item.ItemId == "torch");
        Assert.Equal(2, mergedTorch.Quantity);

        var service = controller.Inventory.Services.First();
        Assert.Null(controller.GetServiceUnavailableReason(service));
        var walletBeforeService = controller.Inventory.PlayerCopper;
        var purchased = await controller.PurchaseServiceAsync(service.ServiceId);
        Assert.True(purchased.Success, purchased.Message);
        Assert.Equal(walletBeforeService - service.CostCopper, controller.Inventory.PlayerCopper);

        var secondService = controller.Inventory.Services.Skip(1).First();
        var backupPurchase = await controller.PurchaseServiceAsync(secondService.ServiceId);
        Assert.True(backupPurchase.Success, backupPurchase.Message);
        await server.StopAsync();
    }

    private GameServerRuntime CreateRuntime(string saveFolder)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            Path.Combine(this.tempDirectory, saveFolder),
            Path.Combine(this.tempDirectory, saveFolder + ".db"),
            rng: RngState.Create(654));
    }

    private static async Task<CharacterCreatedMessage> CreateFighterOverTcpAsync(GameServerClient client, Guid playerId, string name)
    {
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = playerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 3, Id = "human" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int>
            {
                ["Strength"] = 15,
                ["Dexterity"] = 14,
                ["Constitution"] = 13,
                ["Intelligence"] = 12,
                ["Wisdom"] = 10,
                ["Charisma"] = 8,
            },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 6,
            ClassEquipmentOptionId = "a",
            BackgroundEquipmentOptionId = "a",
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        return await client.CompleteCreationAsync(playerId, name, "LawfulGood");
    }

    private static async Task<LobbyStartedEvent> StartSoloSessionAsync(
        GameServerClient client,
        GameServerRuntime runtime,
        CreateProfileResponse profile,
        Guid characterId,
        string sceneId)
    {
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Inventory Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = sceneId },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = characterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        return Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { characterId },
        }));
    }

    private sealed class StaticInventoryTransport : IInventoryTransport
    {
        private readonly GameCharacterDetailResponse detail;

        public StaticInventoryTransport(GameCharacterDetailResponse detail)
        {
            this.detail = detail;
        }

        public Task<object> GetDetailAsync(Guid playerId, Guid gameId) => Task.FromResult<object>(this.detail);

        public Task<object> EquipAsync(EquipInventoryItemRequest request) => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> UnequipAsync(UnequipInventoryItemRequest request) => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> DropAsync(DropInventoryItemRequest request) => Task.FromResult<object>(new GameCharacterManagementResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> AttuneAsync(AttuneInventoryItemRequest request) => Task.FromResult<object>(new GameCharacterManagementResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> EndAttunementAsync(EndAttunementInventoryItemRequest request) => Task.FromResult<object>(new GameCharacterManagementResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> InsertIntoContainerAsync(InsertIntoContainerRequest request) => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> ExtractFromContainerAsync(ExtractFromContainerRequest request) => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> UseItemAsync(UseItemRequest request) => Task.FromResult<object>(new GameActionResponse { Success = false, Message = "unused" });
    }
}

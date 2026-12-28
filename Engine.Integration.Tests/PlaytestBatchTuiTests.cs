namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

/// <summary>TUI presentation and interaction regression tests for playtest batch #143-#172.</summary>
public sealed class PlaytestBatchTuiTests
{
    [Fact]
    public void TuiRedrawPolicy_ResizeTriggersFullRedrawWhilePingAndSaveStatusDoNot()
    {
        Assert.True(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Resize));
        Assert.True(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Snapshot));
        Assert.True(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Chat));
        Assert.True(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.SaveFailure));
        Assert.False(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Ping));
        Assert.False(TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.SaveStatus));
    }

    [Fact]
    public void KeyBindings_DiagonalsClimbAndNumPadNavigationDoNotTriggerHotbar()
    {
        var bindings = new KeyBindingSet();
        Assert.Equal(KeyActions.MoveUpLeft, bindings.MatchAction(Key('\0', ConsoleKey.NumPad7), KeyContext.LocalScene));
        Assert.Equal(KeyActions.MoveUpRight, bindings.MatchAction(Key('\0', ConsoleKey.NumPad9), KeyContext.LocalScene));
        Assert.Equal(KeyActions.MoveDownLeft, bindings.MatchAction(Key('\0', ConsoleKey.NumPad1), KeyContext.LocalScene));
        Assert.Equal(KeyActions.MoveDownRight, bindings.MatchAction(Key('\0', ConsoleKey.NumPad3), KeyContext.LocalScene));
        Assert.Equal(KeyActions.CyclePace, bindings.MatchAction(Key('g', ConsoleKey.G), KeyContext.Overland));
        Assert.Equal(KeyActions.Rest, bindings.MatchAction(Key('r', ConsoleKey.R), KeyContext.Overland));
        Assert.Equal(KeyActions.Rest, bindings.MatchAction(Key('r', ConsoleKey.R), KeyContext.LocalScene));
        Assert.Equal(KeyActions.ClimbUp, bindings.MatchAction(Key('\0', ConsoleKey.W, shift: true), KeyContext.LocalScene));
        Assert.Equal(KeyActions.ClimbDown, bindings.MatchAction(Key('\0', ConsoleKey.S, shift: true), KeyContext.LocalScene));
        Assert.Null(bindings.MatchAction(Key('b', ConsoleKey.B), KeyContext.LocalScene));

        Assert.False(HotbarRules.TryGetDigitSlot(Key('1', ConsoleKey.NumPad1), out _));
        Assert.False(HotbarRules.TryGetDigitSlot(Key('7', ConsoleKey.NumPad7), out _));
        Assert.True(HotbarRules.TryGetDigitSlot(Key('1', ConsoleKey.D1), out var topRowSlot));
        Assert.Equal(1, topRowSlot);
        Assert.True(HotbarRules.TryGetDigitSlot(Key('0', ConsoleKey.D0), out var zeroSlot));
        Assert.Equal(0, zeroSlot);
    }

    [Fact]
    public void DawnLikeTileRenderer_MapsTerrainSymbolsToDistinctNonConnectorTiles()
    {
        var keys = new Dictionary<char, string>
        {
            ['T'] = DawnLikeTileRenderer.ResolveTileKey('T'),
            ['^'] = DawnLikeTileRenderer.ResolveTileKey('^'),
            ['~'] = DawnLikeTileRenderer.ResolveTileKey('~'),
            [':'] = DawnLikeTileRenderer.ResolveTileKey(':'),
            [','] = DawnLikeTileRenderer.ResolveTileKey(','),
            ['<'] = DawnLikeTileRenderer.ResolveTileKey('<'),
            ['>'] = DawnLikeTileRenderer.ResolveTileKey('>'),
            ['H'] = DawnLikeTileRenderer.ResolveTileKey('H'),
        };
        Assert.Equal("forest", keys['T']);
        Assert.Equal("hill", keys['^']);
        Assert.Equal("water", keys['~']);
        Assert.Equal("marsh", keys[':']);
        Assert.Equal("rough", keys[',']);
        Assert.NotEqual("enemy_target", keys['T']);
        Assert.NotEqual("depth_hint", keys[':']);
        Assert.NotEqual("connector_ledge_up", keys['^']);
        Assert.Equal(keys.Count, keys.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.DoesNotContain(keys.Values, key => key == "floor");
    }

    [Fact]
    public void LocalScenePresenter_GroupsEnemyGlyphsByKindAndHighlightsTargetWithoutReplacingGlyph()
    {
        var selectedTarget = Guid.NewGuid();
        var snapshot = new GameSnapshotResponse
        {
            GameId = Guid.NewGuid(),
            SceneId = "scene",
            Width = 4,
            Height = 1,
            ActiveZ = 0,
            TerrainRows = new[] { "...." },
            Combat = new GameCombatSnapshotMessage
            {
                Combatants = new[]
                {
                    new GameCombatantSnapshotMessage { Id = Guid.NewGuid(), Name = "Goblin 1", MonsterId = "goblin-warrior", IsPlayerCharacter = false, Hp = 5, MaxHp = 7, X = 1, Y = 0, Z = 0 },
                    new GameCombatantSnapshotMessage { Id = selectedTarget, Name = "Wolf", MonsterId = "wolf", IsPlayerCharacter = false, Hp = 5, MaxHp = 11, X = 2, Y = 0, Z = 0 },
                    new GameCombatantSnapshotMessage { Id = Guid.NewGuid(), Name = "Goblin 2", MonsterId = "goblin-warrior", IsPlayerCharacter = false, Hp = 5, MaxHp = 22, X = 3, Y = 0, Z = 0 },
                },
            },
        };

        var view = LocalScenePresenter.BuildSliceView(snapshot, selectedTargetId: selectedTarget);
        Assert.Equal('a', view.EnemyGlyphByKind["goblin-warrior"]);
        Assert.Equal('b', view.EnemyGlyphByKind["wolf"]);
        Assert.Equal('a', view.Grid[0][1]);
        Assert.Equal('b', view.Grid[0][2]);
        Assert.Equal('a', view.Grid[0][3]);
        Assert.Contains((2, 0), view.EnemyTargetAt);
        Assert.DoesNotContain((1, 0), view.EnemyTargetAt);
        Assert.Equal(LocalScenePresenter.GetEnemyThreatColor(7), view.EnemyColorAt[(1, 0)]);
        Assert.Equal(LocalScenePresenter.GetEnemyThreatColor(11), view.EnemyColorAt[(2, 0)]);
        Assert.Equal(LocalScenePresenter.GetEnemyThreatColor(22), view.EnemyColorAt[(3, 0)]);
        Assert.NotEqual(view.EnemyColorAt[(1, 0)], view.EnemyColorAt[(3, 0)]);
    }

    [Fact]
    public void LocalScenePresenter_ConnectorDirectoryUsesCurrentSliceOrigin()
    {
        var snapshot = new GameSnapshotResponse
        {
            GameId = Guid.NewGuid(),
            SceneId = "scene",
            Width = 4,
            Height = 4,
            ActiveZ = 0,
            VerticalConnectors = new[]
            {
                new SceneVerticalConnectorSnapshotMessage
                {
                    ConnectorId = "stairs",
                    Kind = "Stairs",
                    FromX = 1,
                    FromY = 1,
                    FromZ = 1,
                    ToX = 2,
                    ToY = 2,
                    ToZ = 0,
                    Bidirectional = true,
                    Glyph = ">",
                },
            },
        };

        var directory = LocalScenePresenter.BuildConnectorDirectory(snapshot);
        var line = Assert.Single(directory);
        Assert.Contains("at (2,2)", line);
        Assert.Contains("Z=1", line);
    }

    [Fact]
    public async Task NpcMerchantContextMenu_OffersContextualActionsWithDisabledReasons()
    {
        var npc = new SceneNpcSnapshotMessage { NpcId = "npc1", Name = "Innkeeper", X = 1, Y = 1, Z = 0, DialogueId = "dialogue1" };
        var inventory = new MerchantInventoryResponse
        {
            MerchantId = "m1",
            MerchantName = "Crossroads Inn",
            PlayerCopper = 10,
            Stock = new[]
            {
                new MerchantStockItemMessage
                {
                    ItemId = "ale-mug",
                    Name = "Ale (mug)",
                    PriceCopper = 4,
                    Quantity = 3,
                    Detail = new GameItemDetailMessage { Type = "Food", Description = "A frothy mug." },
                },
            },
            SellableItems = new[]
            {
                new MerchantSellableItemMessage { EntryId = "torch#1", ItemId = "torch", Name = "Torch", Quantity = 1, SellPriceCopper = 1 },
            },
            Buyback = Array.Empty<MerchantBuybackItemMessage>(),
            Services = new[]
            {
                new MerchantServiceMessage { ServiceId = "lodging-modest", Name = "Modest Lodging", Description = "A bed.", CostCopper = 50 },
            },
            Recipes = new[]
            {
                new MerchantRecipeMessage { RecipeId = "cook-rations", Name = "Cook Rations", OutputItemId = "rations", OutputName = "Rations", OutputQuantity = 1, RawMaterialCostCopper = 25, CommissionFeeCopper = 10, TotalCostCopper = 35, CraftingHours = 1, RequiredTools = new[] { "Cook's Utensils" } },
            },
        };

        var options = NpcMerchantContextMenu.BuildOptions(npc, inventory);
        Assert.Contains(options, option => option.Action == "talk" && option.DisabledReason is null);
        Assert.Contains(options, option => option.Action == "buy" && option.DisabledReason is null);
        Assert.Contains(options, option => option.Action == "buyback" && option.DisabledReason is not null);
        Assert.Contains(options, option => option.Action == "services" && option.DisabledReason is null);
        Assert.Contains(options, option => option.Action == "lodging" && option.DisabledReason!.Contains("Not enough coin", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(options, option => option.Action == "food" && option.DisabledReason is null);
        Assert.Contains(options, option => option.Action == "commission" && option.DisabledReason is null);
        Assert.Contains(options, option => option.Action == "leave");

        inventory.PlayerCopper = 100;
        var affordable = NpcMerchantContextMenu.BuildOptions(npc, inventory);
        var lodging = Assert.Single(affordable, option => option.Action == "lodging");
        Assert.Null(lodging.DisabledReason);
        Assert.Contains("Rent a Room", lodging.Label, StringComparison.Ordinal);

        inventory.PlayerCopper = 10;
        var transport = new FakeMerchantTransport(inventory);
        var controller = new MerchantFlowController(Guid.NewGuid(), Guid.NewGuid(), transport);
        Assert.True(await controller.LoadAsync("m1"));
        var stockPreview = controller.GetStockPreview(inventory.Stock[0]);
        Assert.Contains("A frothy mug.", stockPreview, StringComparison.Ordinal);
        Assert.Contains("Type: Food", stockPreview, StringComparison.Ordinal);
        Assert.Contains("Not enough coin", controller.GetRecipeUnavailableReason(inventory.Recipes[0]) ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Lodging", controller.GetServicePreview(inventory.Services[0]), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Output: 1x Rations", controller.GetRecipePreview(inventory.Recipes[0]), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Tools: Cook's Utensils", controller.GetRecipePreview(inventory.Recipes[0]), StringComparison.Ordinal);
    }

    [Fact]
    public void QuestGuidanceExperience_ExplainsTerminalStatusesAndShowsTimers()
    {
        Assert.Equal("Expired (returned to job pool)", QuestGuidanceExperience.FormatQuestStatus("Reassigned"));
        Assert.Contains("returned to the job pool", QuestGuidanceExperience.DescribeQuestStatus("Reassigned", isRadiant: true), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cooldown", QuestGuidanceExperience.DescribeQuestStatus("Expired", isRadiant: true), StringComparison.OrdinalIgnoreCase);

        var activeLines = QuestGuidanceExperience.BuildQuestTimeLines(new QuestJournalEntryMessage
        {
            Status = "Active",
            RemainingSeconds = 5400,
        });
        Assert.Contains(activeLines, line => line.Contains("expires in 1h 30m", StringComparison.OrdinalIgnoreCase));

        var cooldownLines = QuestGuidanceExperience.BuildQuestTimeLines(new QuestJournalEntryMessage
        {
            Status = "Reassigned",
            CooldownRemainingSeconds = 7200,
        });
        Assert.Contains(cooldownLines, line => line.Contains("2h 0m remaining", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(cooldownLines, line => line.Contains("Replacement", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DoorInteractionExperience_ContextualETogglesUnlockedDoorsAndPreservesLockedActions()
    {
        var closedUnlocked = new GameDoorSnapshotMessage { DoorId = "door", Locked = false, Open = false };
        var openUnlocked = new GameDoorSnapshotMessage { DoorId = "door", Locked = false, Unlocked = true, Open = true };
        var locked = new GameDoorSnapshotMessage { DoorId = "locked", Locked = true, UnlockDC = 13 };

        Assert.Equal("open", DoorInteractionExperience.GetContextualAction(closedUnlocked));
        Assert.Equal("close", DoorInteractionExperience.GetContextualAction(openUnlocked));
        Assert.Null(DoorInteractionExperience.GetContextualAction(locked));
        Assert.Equal("closed", DoorInteractionExperience.FormatDoorState(closedUnlocked));
        Assert.Equal("open", DoorInteractionExperience.FormatDoorState(openUnlocked));
        Assert.Contains("DC 13", DoorInteractionExperience.FormatDoorState(locked), StringComparison.Ordinal);

        var lockedChoices = DoorInteractionExperience.BuildLockedActionChoices();
        Assert.Contains("Pick lock (Thieves' Tools)", lockedChoices);
        Assert.Contains("Pry with Smith's Tools (DC 20)", lockedChoices);
        Assert.Contains("Bash door", lockedChoices);
        Assert.Equal("pick", DoorInteractionExperience.ResolveLockedActionChoice("Pick lock (Thieves' Tools)"));
        Assert.Equal("pry", DoorInteractionExperience.ResolveLockedActionChoice("Pry with Smith's Tools (DC 20)"));
        Assert.Equal("bash", DoorInteractionExperience.ResolveLockedActionChoice("Bash door"));
        Assert.Null(DoorInteractionExperience.ResolveLockedActionChoice("Cancel"));
    }

    [Fact]
    public async Task InventoryConsumables_ShowUsabilityEffectsAndOutOfStockReason()
    {
        static GameItemDetailMessage Detail(string effectToken, string durationToken) => new()
        {
            Type = "AdventuringGear",
            Description = "Consumable.",
            Effects = new[] { "utility", effectToken, durationToken },
        };

        var waterskin = new GameInventoryEntryMessage
        {
            EntryId = "waterskin#1",
            ItemId = "waterskin",
            Name = "Waterskin",
            Quantity = 2,
            Description = "A waterskin.",
            IsUsable = true,
            Detail = Detail("consumable:water", "hydration:8h"),
        };
        var rations = new GameInventoryEntryMessage
        {
            EntryId = "rations#1",
            ItemId = "rations",
            Name = "Rations",
            Quantity = 2,
            Description = "Travel rations.",
            IsUsable = true,
            Detail = Detail("consumable:food", "nourishment:16h"),
        };
        var emptyWaterskin = new GameInventoryEntryMessage
        {
            EntryId = "waterskin#2",
            ItemId = "waterskin",
            Name = "Waterskin",
            Quantity = 0,
            Description = "An empty waterskin.",
            IsUsable = true,
            Detail = Detail("consumable:water", "hydration:8h"),
        };
        var detail = new GameCharacterDetailResponse
        {
            CharacterId = Guid.NewGuid(),
            Name = "Aria",
            Inventory = new[] { waterskin, rations, emptyWaterskin },
        };
        var controller = new InventoryFlowController(Guid.NewGuid(), Guid.NewGuid(), new StubInventoryTransport(detail));
        Assert.True(await controller.LoadAsync());

        var waterActions = controller.GetItemActions(waterskin);
        Assert.Contains(waterActions, action => action.Kind == "use" && action.Label == "Drink Water" && action.Enabled);
        Assert.Contains(waterActions, action => action.Kind == "assign-hotbar" && action.Enabled);
        var waterLines = ItemDetailFormatter.BuildDetailLines(waterskin.Detail, waterskin.Quantity, 0, false, false, waterskin.IsUsable);
        Assert.Contains(waterLines, line => line.Contains("Usable: yes", StringComparison.Ordinal) && line.Contains("Exhaustion", StringComparison.Ordinal) && line.Contains("Hydrated", StringComparison.Ordinal));
        Assert.Contains("Drink Water:", ItemUseText.BuildChoiceDescription(waterskin), StringComparison.Ordinal);

        var rationActions = controller.GetItemActions(rations);
        Assert.Contains(rationActions, action => action.Kind == "use" && action.Label == "Eat Ration" && action.Enabled);
        var rationLines = ItemDetailFormatter.BuildDetailLines(rations.Detail, rations.Quantity, 0, false, false, rations.IsUsable);
        Assert.Contains(rationLines, line => line.Contains("Usable: yes", StringComparison.Ordinal) && line.Contains("Temporary HP", StringComparison.Ordinal) && line.Contains("Well Fed", StringComparison.Ordinal));
        Assert.Contains("Eat Ration:", ItemUseText.BuildChoiceDescription(rations), StringComparison.Ordinal);

        var emptyActions = controller.GetItemActions(emptyWaterskin);
        var emptyUse = Assert.Single(emptyActions, action => action.Kind == "use");
        Assert.False(emptyUse.Enabled);
        Assert.Contains("out of stock", emptyUse.DisabledReason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        var emptyLines = ItemDetailFormatter.BuildDetailLines(emptyWaterskin.Detail, 0, 0, false, false, true);
        Assert.Contains(emptyLines, line => line.Contains("out of stock", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void VaultPresentationExperience_DistinguishesSameNameCopiesByCampaignStatusAndRecency()
    {
        var updatedTicks = new DateTime(2026, 12, 27, 12, 0, 0, DateTimeKind.Utc).Ticks;
        var original = new VaultCharacterSummaryMessage
        {
            VaultCharacterId = Guid.NewGuid(),
            Name = "Fili Greywatch",
            ClassId = "rogue",
            SpeciesId = "halfling",
            Level = 2,
            CurrentVersion = 3,
            UpdatedAtTicks = updatedTicks,
            CampaignId = "endless-frontier",
            CampaignName = "Endless Frontier (Generator Pack)",
            WorldName = "Ashen Reach",
            SourceSaveId = "save-a",
            SourceSaveName = "Ashen Run",
            IsLinked = true,
            IsOriginal = true,
            LinkedSaveNames = new[] { "Ashen Run" },
        };
        var branch = new VaultCharacterSummaryMessage
        {
            VaultCharacterId = Guid.NewGuid(),
            Name = "Fili Greywatch",
            ClassId = "rogue",
            SpeciesId = "halfling",
            Level = 1,
            CurrentVersion = 9,
            UpdatedAtTicks = new DateTime(updatedTicks, DateTimeKind.Utc).AddDays(-2).Ticks,
            CampaignId = "watchtower-frontier",
            CampaignName = "Watchtower Frontier Tutorial",
            SourceSaveId = "deleted-save",
            SourceSaveName = "Old Run",
            OriginVaultCharacterId = original.VaultCharacterId,
            IsBranch = true,
            IsOrphaned = true,
            IsLinked = false,
        };
        var standalone = new VaultCharacterSummaryMessage
        {
            VaultCharacterId = Guid.NewGuid(),
            Name = "Fili Greywatch",
            ClassId = "rogue",
            SpeciesId = "halfling",
            Level = 1,
            CurrentVersion = 1,
            UpdatedAtTicks = new DateTime(updatedTicks, DateTimeKind.Utc).AddDays(-5).Ticks,
            IsOriginal = true,
        };
        var copy = new VaultCharacterSummaryMessage
        {
            VaultCharacterId = Guid.NewGuid(),
            Name = "Fili Greywatch",
            ClassId = "rogue",
            SpeciesId = "halfling",
            Level = 1,
            CurrentVersion = 1,
            UpdatedAtTicks = new DateTime(updatedTicks, DateTimeKind.Utc).AddDays(-3).Ticks,
            OriginVaultCharacterId = standalone.VaultCharacterId,
            IsCopy = true,
            IsLinked = true,
            CampaignName = "Watchtower Frontier Tutorial",
            LinkedSaveNames = new[] { "Fresh Run" },
        };

        Assert.Equal("Ashen Reach (Endless Frontier (Generator Pack))", VaultPresentationExperience.FormatCampaignWorld(original));
        Assert.Equal("Watchtower Frontier Tutorial", VaultPresentationExperience.FormatCampaignWorld(branch));
        Assert.Equal("Standalone", VaultPresentationExperience.FormatCampaignWorld(standalone));
        Assert.Equal("Original (Linked)", VaultPresentationExperience.FormatStatus(original));
        Assert.Equal("Orphaned", VaultPresentationExperience.FormatStatus(branch));
        Assert.Equal("Original", VaultPresentationExperience.FormatStatus(standalone));
        Assert.Equal("Copy", VaultPresentationExperience.FormatStatus(copy));
        var legacy = new VaultCharacterSummaryMessage
        {
            VaultCharacterId = Guid.NewGuid(),
            Name = "Fili Greywatch",
            ClassId = "rogue",
            SpeciesId = "halfling",
            Level = 1,
            CurrentVersion = 4,
            UpdatedAtTicks = new DateTime(updatedTicks, DateTimeKind.Utc).AddDays(-4).Ticks,
        };
        var legacyLinked = new VaultCharacterSummaryMessage
        {
            VaultCharacterId = Guid.NewGuid(),
            Name = "Fili Greywatch",
            ClassId = "rogue",
            SpeciesId = "halfling",
            Level = 1,
            CurrentVersion = 9,
            UpdatedAtTicks = new DateTime(updatedTicks, DateTimeKind.Utc).AddDays(-4).Ticks,
            IsLinked = true,
        };
        Assert.Equal("Legacy", VaultPresentationExperience.FormatStatus(legacy));
        Assert.Equal("Legacy (Linked)", VaultPresentationExperience.FormatStatus(legacyLinked));
        Assert.Contains("Legacy", VaultPresentationExperience.BuildVaultLegend(), StringComparison.Ordinal);
        var expectedUpdated = new DateTime(updatedTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expectedUpdated, VaultPresentationExperience.FormatUpdated(original));
        var label = VaultPresentationExperience.BuildPromptLabel(branch);
        Assert.Contains("Fili Greywatch", label, StringComparison.Ordinal);
        Assert.Contains("Watchtower Frontier Tutorial", label, StringComparison.Ordinal);
        Assert.Contains("Orphaned", label, StringComparison.Ordinal);

        Assert.Contains(VaultPresentationExperience.BuildStagingModeChoices(), choice => choice == VaultPresentationExperience.PlayAsVaultCharacter);
        Assert.Contains(VaultPresentationExperience.BuildStagingModeChoices(), choice => choice == VaultPresentationExperience.StartFromFreshCopy);
        var details = VaultPresentationExperience.BuildStagingModeDetails(standalone);
        Assert.Contains("updates THIS Vault row", details[0], StringComparison.Ordinal);
        Assert.Contains("stays untouched", details[1], StringComparison.Ordinal);
        var copyConfirm = VaultPresentationExperience.BuildStagingConfirmText(standalone, startFromFreshCopy: true);
        Assert.Contains("stays untouched", copyConfirm, StringComparison.Ordinal);
        Assert.Contains("sync to the Copy, not the source", copyConfirm, StringComparison.Ordinal);
        var playConfirm = VaultPresentationExperience.BuildStagingConfirmText(standalone, startFromFreshCopy: false);
        Assert.Contains("UPDATE this exact Vault row", playConfirm, StringComparison.Ordinal);
        Assert.Contains("stays untouched", VaultPresentationExperience.BuildCopyConfirmText(standalone), StringComparison.Ordinal);
        var deletePrompt = VaultPresentationExperience.BuildDeletePrompt(original);
        Assert.Contains("Ashen Run", deletePrompt, StringComparison.Ordinal);
        Assert.Contains("no longer sync", deletePrompt, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cannot be undone", deletePrompt, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Delete and Unlink", deletePrompt, StringComparison.Ordinal);
        var recovery = new RecoverableVaultCharacterMessage
        {
            SourceKind = "save",
            SourceId = "save-a",
            SourceLabel = "Ashen Run",
            CampaignCharacterId = Guid.NewGuid(),
            Name = "Fili Greywatch",
            ClassId = "rogue",
            SpeciesId = "halfling",
            Level = 4,
            CampaignId = "watchtower-frontier",
            CampaignName = "Watchtower Frontier Tutorial",
        };
        var recoveryPrompt = VaultPresentationExperience.BuildRecoveryConfirmText(recovery);
        Assert.Contains("new Vault Original", recoveryPrompt, StringComparison.Ordinal);
        Assert.Contains("version 1", recoveryPrompt, StringComparison.Ordinal);
        Assert.Contains("cannot be recovered", recoveryPrompt, StringComparison.Ordinal);
        Assert.Contains("Ashen Run", VaultPresentationExperience.BuildRecoveryLabel(recovery), StringComparison.Ordinal);
    }

    private static ConsoleKeyInfo Key(char keyChar, ConsoleKey key, bool shift = false)
        => new(keyChar, key, shift, alt: false, control: false);

    private sealed class StubInventoryTransport : IInventoryTransport
    {
        private readonly GameCharacterDetailResponse detail;

        public StubInventoryTransport(GameCharacterDetailResponse detail)
        {
            this.detail = detail;
        }

        public Task<object> GetDetailAsync(Guid playerId, Guid gameId) => Task.FromResult<object>(this.detail);

        public Task<object> EquipAsync(EquipInventoryItemRequest request)
            => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> UnequipAsync(UnequipInventoryItemRequest request)
            => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> DropAsync(DropInventoryItemRequest request)
            => Task.FromResult<object>(new GameCharacterManagementResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> AttuneAsync(AttuneInventoryItemRequest request)
            => Task.FromResult<object>(new GameCharacterManagementResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> EndAttunementAsync(EndAttunementInventoryItemRequest request)
            => Task.FromResult<object>(new GameCharacterManagementResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> InsertIntoContainerAsync(InsertIntoContainerRequest request)
            => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> ExtractFromContainerAsync(ExtractFromContainerRequest request)
            => Task.FromResult<object>(new GameInventoryActionResponse { Success = false, Message = "unused", Detail = this.detail });

        public Task<object> UseItemAsync(UseItemRequest request)
            => Task.FromResult<object>(new GameActionResponse { Success = false, Message = "unused" });
    }

    private sealed class FakeMerchantTransport : IMerchantTransport
    {
        private readonly MerchantInventoryResponse inventory;

        public FakeMerchantTransport(MerchantInventoryResponse inventory)
        {
            this.inventory = inventory;
        }

        public Task<object> GetInventoryAsync(Guid playerId, Guid gameId, string merchantId) => Task.FromResult<object>(this.inventory);

        public Task<object> TradeAsync(MerchantTradeRequest request)
            => Task.FromResult<object>(new GameActionResponse { Success = false, Message = "not used" });
    }
}

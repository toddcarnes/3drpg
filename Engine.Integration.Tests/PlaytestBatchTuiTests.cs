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

    private static ConsoleKeyInfo Key(char keyChar, ConsoleKey key, bool shift = false)
        => new(keyChar, key, shift, alt: false, control: false);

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

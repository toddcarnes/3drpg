namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

/// <summary>Server runtime regression tests for playtest batch merchant, tool, service, quest, and vault fixes (#143-#172).</summary>
public sealed class PlaytestBatchServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public PlaytestBatchServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-playtest-server-" + Guid.NewGuid().ToString("N"));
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
    public async Task MerchantServices_CommissionFoodToolsAndHirelingExpiry_AreAuthoritativeAndPersistState()
    {
        var started = await this.StartFighterSessionAsync("ServicesHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        var session = started.Session;
        var clock = session.State.Clock;
        UpdateCharacter(session, started.CharacterId, character =>
        {
            var inventory = InventoryRules.AddCurrency(character.Inventory, Currency.FromCopper(100000));
            inventory = InventoryRules.AddItem(inventory, content.Items, "smiths-tools").Inventory;
            return character with { Inventory = inventory, CurrentHp = 1 };
        });

        var merchant = Assert.IsType<MerchantInventoryResponse>(await this.runtime.HandleAsync(new GetMerchantInventoryRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
        }));
        Assert.Contains(merchant.Services, service => service.ServiceId == "hireling-skilled");
        Assert.Contains(merchant.Services, service => service.ServiceId == "lodging-modest");
        var recipe = Assert.Single(merchant.Recipes, item => item.RecipeId == "forge-longsword");
        Assert.Equal("Longsword", recipe.OutputName);
        Assert.True(recipe.TotalCostCopper > 0);
        Assert.Contains(recipe.RequiredTools, tool => tool.Contains("Smith", StringComparison.OrdinalIgnoreCase) && tool.Contains("Tools", StringComparison.OrdinalIgnoreCase));

        // Inn lodging advances the game clock and applies real Long Rest recovery.
        var lodging = merchant.Services.Single(service => service.ServiceId == "lodging-modest");
        var coinBeforeLodging = TotalCopper(session.State.Characters[started.CharacterId].Inventory.Currency);
        var lodgingResult = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "service",
            TargetId = "lodging-modest",
            Quantity = 1,
        }));
        Assert.True(lodgingResult.Success, lodgingResult.Message);
        Assert.Equal(clock.ElapsedSeconds + 8 * 3600, session.State.Clock.ElapsedSeconds);
        Assert.Equal(session.State.GetCharacterSheet(started.CharacterId).MaxHp, session.State.Characters[started.CharacterId].CurrentHp);
        Assert.Equal(coinBeforeLodging - lodging.CostCopper, TotalCopper(session.State.Characters[started.CharacterId].Inventory.Currency));

        // Hireling creates an observable Active Service with duration, rejects double-hire, and can be dismissed.
        var hireling = merchant.Services.Single(service => service.ServiceId == "hireling-skilled");
        var hireResult = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "service",
            TargetId = "hireling-skilled",
            Quantity = 1,
        }));
        Assert.True(hireResult.Success, hireResult.Message);
        Assert.Contains(hireResult.Snapshot.ActiveServices, service => service.ServiceId == "hireling-skilled" && service.RemainingSeconds > 0);
        var coinAfterHire = TotalCopper(session.State.Characters[started.CharacterId].Inventory.Currency);
        var duplicateHire = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "service",
            TargetId = "hireling-skilled",
            Quantity = 1,
        }));
        Assert.False(duplicateHire.Success);
        Assert.Equal(coinAfterHire, TotalCopper(session.State.Characters[started.CharacterId].Inventory.Currency));
        var dismiss = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new DismissActiveServiceRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ServiceId = "hireling-skilled",
        }));
        Assert.True(dismiss.Success, dismiss.Message);
        Assert.Empty(dismiss.Snapshot.ActiveServices);
        var rehire = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "service",
            TargetId = "hireling-skilled",
            Quantity = 1,
        }));
        Assert.True(rehire.Success, rehire.Message);
        session.SetState(session.State with { Clock = session.State.Clock.AdvanceSeconds(25 * 3600) }, markDirty: false);
        var expiredSnapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Empty(expiredSnapshot.ActiveServices);

        // Commission consumes coin/materials, advances crafting time, and yields the forged item atomically.
        var clockBeforeCommission = session.State.Clock.ElapsedSeconds;
        var coinBeforeCommission = TotalCopper(session.State.Characters[started.CharacterId].Inventory.Currency);
        var commission = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "commission",
            TargetId = "forge-longsword",
            Quantity = 1,
        }));
        Assert.True(commission.Success, commission.Message);
        Assert.Equal(clockBeforeCommission + (16 * 3600), session.State.Clock.ElapsedSeconds);
        Assert.Equal(coinBeforeCommission - recipe.TotalCostCopper, TotalCopper(session.State.Characters[started.CharacterId].Inventory.Currency));
        Assert.True(InventoryRules.CountItem(session.State.Characters[started.CharacterId].Inventory, content.Items, "longsword") >= 1);

        UpdateCharacter(session, started.CharacterId, character => character with { Inventory = character.Inventory with { Currency = Currency.Empty } });
        var clockBeforeFailedCommission = session.State.Clock.ElapsedSeconds;
        var failedCommission = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "commission",
            TargetId = "forge-longsword",
            Quantity = 1,
        }));
        Assert.False(failedCommission.Success);
        Assert.Contains("Not enough coin", failedCommission.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(clockBeforeFailedCommission, session.State.Clock.ElapsedSeconds);

        // Buying and consuming food/drink is observable through item use.
        UpdateCharacter(session, started.CharacterId, character =>
            character with { Inventory = InventoryRules.AddCurrency(character.Inventory, Currency.FromCopper(1000)) });
        var rationsBefore = InventoryRules.CountItem(session.State.Characters[started.CharacterId].Inventory, content.Items, "rations");
        var buyFood = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            MerchantId = "watchtower-quartermaster",
            Action = "buy",
            TargetId = "rations",
            Quantity = 1,
        }));
        Assert.True(buyFood.Success, buyFood.Message);
        Assert.Equal(rationsBefore + 1, InventoryRules.CountItem(session.State.Characters[started.CharacterId].Inventory, content.Items, "rations"));
        var eat = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "rations",
        }));
        Assert.True(eat.Success, eat.Message);
        Assert.Contains("eats Rations", eat.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Well Fed", eat.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(rationsBefore, InventoryRules.CountItem(session.State.Characters[started.CharacterId].Inventory, content.Items, "rations"));

        // Generic tool-use check consumes game time and reports tool proficiency state.
        var clockBeforeTool = session.State.Clock.ElapsedSeconds;
        var toolResult = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseToolRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "smiths-tools",
            Dc = 5,
        }));
        Assert.Contains("Strength tool check", toolResult.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Smith", toolResult.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Tools", toolResult.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(clockBeforeTool + 600, session.State.Clock.ElapsedSeconds);
        var missingTool = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseToolRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "thieves-tools",
            Dc = 15,
        }));
        Assert.False(missingTool.Success);
        Assert.Contains("do not carry", missingTool.Message, StringComparison.OrdinalIgnoreCase);

        var detail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        var smithsTools = detail.Inventory.Single(item => item.ItemId == "smiths-tools");
        Assert.Equal("Tool", smithsTools.Detail!.Type);
        Assert.Equal("Strength", smithsTools.Detail.ToolAbility);
        Assert.Equal("smiths-tools", smithsTools.Detail.ToolProficiencyId);
        Assert.False(string.IsNullOrWhiteSpace(smithsTools.Detail.ToolUse));

        await started.Session.ShutdownAsync();
    }

    [Fact]
    public async Task VaultSync_ManualSaveAndManualSyncUpdateVaultLinkAndBranchOnDivergence()
    {
        var started = await this.StartFighterSessionAsync("VaultSyncHero");
        var session = started.Session;
        var vaultCharacterId = session.State.Characters[started.CharacterId].VaultCharacterId!.Value;
        Assert.NotEqual(Guid.Empty, vaultCharacterId);

        UpdateCharacter(session, started.CharacterId, character => character with
        {
            Progression = character.Progression with
            {
                ClassLevels = new Dictionary<string, int>(character.Progression.ClassLevels, StringComparer.OrdinalIgnoreCase) { ["fighter"] = 2 },
                ExperiencePoints = Math.Max(character.Progression.ExperiencePoints, 300),
            },
        });

        var save = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            SaveId = "vault-sync-save",
            DisplayName = "Vault Sync Save",
        }));
        Assert.Equal("vault-sync-save", save.SaveId);

        var vaultAfterSave = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        var summary = Assert.Single(vaultAfterSave.Characters);
        Assert.Equal(2, summary.Level);
        Assert.Equal(2, summary.CurrentVersion);
        Assert.Equal(vaultCharacterId, summary.VaultCharacterId);
        Assert.Equal(2, session.State.Characters[started.CharacterId].VaultBaseVersion);

        // Manual SyncVaultCharacterRequest is wired and returns VaultCharacterSyncedEvent.
        var manualSync = Assert.IsType<VaultCharacterSyncedEvent>(await this.runtime.HandleAsync(new SyncVaultCharacterRequest
        {
            PlayerId = started.PlayerId,
            VaultCharacterId = vaultCharacterId,
            BaseVersion = 2,
        }));
        Assert.Equal(vaultCharacterId, manualSync.VaultCharacterId);
        Assert.Equal(vaultCharacterId, manualSync.ResultVaultCharacterId);
        Assert.Equal(3, manualSync.Version);
        Assert.False(manualSync.BranchCreated);
        Assert.Equal(3, session.State.Characters[started.CharacterId].VaultBaseVersion);

        // Advance the vault externally so campaign and vault diverge.
        var fetched = await this.runtime.Vault.GetAsync(started.PlayerId, vaultCharacterId);
        Assert.True(fetched.Success, fetched.Error);
        var external = await this.runtime.Vault.SyncFromCampaignAsync(
            started.PlayerId,
            vaultCharacterId,
            fetched.Character! with { Name = fetched.Character.Name },
            3);
        Assert.True(external.Success, external.Error);
        Assert.Equal(4, external.Version);

        UpdateCharacter(session, started.CharacterId, character => character with
        {
            Progression = character.Progression with
            {
                ClassLevels = new Dictionary<string, int>(character.Progression.ClassLevels, StringComparer.OrdinalIgnoreCase) { ["fighter"] = 3 },
                ExperiencePoints = Math.Max(character.Progression.ExperiencePoints, 900),
            },
        });
        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(leave.Success);
        Assert.True(leave.SessionEnded);

        var vaultAfterDivergence = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        Assert.Equal(2, vaultAfterDivergence.Characters.Length);
        var branch = Assert.Single(vaultAfterDivergence.Characters, item => item.VaultCharacterId != vaultCharacterId);
        Assert.Equal(3, branch.Level);
        Assert.Equal(1, branch.CurrentVersion);
        Assert.Contains(vaultAfterDivergence.Characters, item => item.VaultCharacterId == vaultCharacterId && item.CurrentVersion == 4);

        // Loading the manual save restores the campaign link (vault id + base version) for future sync checks.
        var restored = Assert.IsType<GameRestoredEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = started.PlayerId,
            SaveId = "vault-sync-save",
        }));
        var restoredSession = this.runtime.Sessions.Values.Single(candidate => candidate.State.GameId == restored.GameId);
        var restoredCharacter = restoredSession.State.Characters.Values.Single();
        Assert.Equal(vaultCharacterId, restoredCharacter.VaultCharacterId);
        Assert.Equal(2, restoredCharacter.VaultBaseVersion);
        await restoredSession.ShutdownAsync();
    }

    [Fact]
    public async Task QuestJournal_RejectsActiveDismissalAndRemovesTerminalQuests()
    {
        var started = await this.StartFighterSessionAsync("JournalHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        var world = this.runtime.TryGetWorldRuntime(started.GameId);
        Assert.NotNull(world);
        var questDefinitions = content.Quests.Values.OrderBy(quest => quest.Id, StringComparer.Ordinal).ToArray();
        Assert.True(questDefinitions.Length >= 2);
        var terminalDef = questDefinitions[0];
        var activeDef = questDefinitions[1];
        world!.Quests[terminalDef.Id] = new QuestRuntimeEntry
        {
            QuestId = terminalDef.Id,
            Status = "Completed",
            StageId = terminalDef.Stages[0].Id,
        };
        world.Quests[activeDef.Id] = new QuestRuntimeEntry
        {
            QuestId = activeDef.Id,
            Status = "Active",
            StageId = activeDef.Stages[0].Id,
        };

        var before = Assert.IsType<QuestJournalResponse>(await this.runtime.HandleAsync(new GetQuestJournalRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(before.Quests, quest => quest.QuestId == terminalDef.Id && quest.Status == "Completed");
        Assert.Contains(before.Quests, quest => quest.QuestId == activeDef.Id && quest.Status == "Active");

        var activeDismiss = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new DismissQuestRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            QuestId = activeDef.Id,
        }));
        Assert.Equal("quest_not_dismissible", activeDismiss.Code);

        var dismissed = Assert.IsType<QuestJournalResponse>(await this.runtime.HandleAsync(new DismissQuestRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            QuestId = terminalDef.Id,
        }));
        Assert.DoesNotContain(dismissed.Quests, quest => quest.QuestId == terminalDef.Id);
        Assert.Contains(dismissed.Quests, quest => quest.QuestId == activeDef.Id);
        var persisted = Assert.IsType<QuestJournalResponse>(await this.runtime.HandleAsync(new GetQuestJournalRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.DoesNotContain(persisted.Quests, quest => quest.QuestId == terminalDef.Id);
        var trackDismissed = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new SetTrackedQuestRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            QuestId = terminalDef.Id,
        }));
        Assert.Equal("quest_not_trackable", trackDismissed.Code);
        await started.Session.ShutdownAsync();
    }

    [Fact]
    public async Task Consumables_WaterskinAndRationsApplyObservableEffectsAndStockFeedback()
    {
        var started = await this.StartFighterSessionAsync("ConsumablesHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        var session = started.Session;
        UpdateCharacter(session, started.CharacterId, character =>
        {
            var inventory = InventoryState.Empty;
            inventory = InventoryRules.AddItem(inventory, content.Items, "waterskin", 2).Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "rations", 2).Inventory;
            return character with { Inventory = inventory, Exhaustion = 1, TemporaryHp = 0 };
        });

        var beforeDetail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        var waterskin = beforeDetail.Inventory.Single(item => item.ItemId == "waterskin");
        var rations = beforeDetail.Inventory.Single(item => item.ItemId == "rations");
        Assert.True(waterskin.IsUsable);
        Assert.Contains("consumable:water", waterskin.Detail!.Effects);
        Assert.Contains("hydration:8h", waterskin.Detail.Effects);
        Assert.True(rations.IsUsable);
        Assert.Contains("consumable:food", rations.Detail!.Effects);
        Assert.Contains("nourishment:16h", rations.Detail.Effects);

        var waterskinsBefore = InventoryRules.CountItem(session.State.Characters[started.CharacterId].Inventory, content.Items, "waterskin");
        var drink = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "waterskin",
        }));
        Assert.True(drink.Success, drink.Message);
        Assert.Contains("drinks from Waterskin", drink.Message);
        Assert.Contains("Hydrated", drink.Message);
        Assert.Contains("Exhaustion reduced from 1 to 0", drink.Message);
        Assert.Contains("remaining", drink.Message);
        Assert.Contains(drink.Snapshot.RecentLog, line => line.Contains("drinks from Waterskin", StringComparison.Ordinal));
        var afterDrink = session.State.Characters[started.CharacterId];
        Assert.Equal(waterskinsBefore - 1, InventoryRules.CountItem(afterDrink.Inventory, content.Items, "waterskin"));
        Assert.Equal(0, afterDrink.Exhaustion);
        Assert.Contains(afterDrink.ActiveEffects, effect => effect.Id == "hydrated" && effect.ConditionId == "hydrated");

        var drinkAgain = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "waterskin",
        }));
        Assert.True(drinkAgain.Success, drinkAgain.Message);
        Assert.Equal(waterskinsBefore - 2, InventoryRules.CountItem(session.State.Characters[started.CharacterId].Inventory, content.Items, "waterskin"));
        Assert.Single(session.State.Characters[started.CharacterId].ActiveEffects, effect => effect.Id == "hydrated");
        var outOfWaterskin = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "waterskin",
        }));
        Assert.False(outOfWaterskin.Success);
        Assert.Contains("does not have", outOfWaterskin.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Waterskin", outOfWaterskin.Message, StringComparison.OrdinalIgnoreCase);

        var rationsBefore = InventoryRules.CountItem(session.State.Characters[started.CharacterId].Inventory, content.Items, "rations");
        var eat = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "rations",
        }));
        Assert.True(eat.Success, eat.Message);
        Assert.Contains("eats Rations", eat.Message);
        Assert.Contains("Well Fed", eat.Message);
        Assert.Contains("Temporary HP", eat.Message);
        Assert.Contains(eat.Snapshot.RecentLog, line => line.Contains("eats Rations", StringComparison.Ordinal));
        var afterEat = session.State.Characters[started.CharacterId];
        Assert.Equal(rationsBefore - 1, InventoryRules.CountItem(afterEat.Inventory, content.Items, "rations"));
        Assert.Equal(2, afterEat.TemporaryHp);
        Assert.Contains(afterEat.ActiveEffects, effect => effect.Id == "nourished" && effect.ConditionId == "nourished");

        var eatAgain = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "rations",
        }));
        Assert.True(eatAgain.Success, eatAgain.Message);
        Assert.Equal(2, session.State.Characters[started.CharacterId].TemporaryHp);
        Assert.Single(session.State.Characters[started.CharacterId].ActiveEffects, effect => effect.Id == "nourished");
        var outOfRations = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseItemRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            ItemId = "rations",
        }));
        Assert.False(outOfRations.Success);
        Assert.Contains("does not have", outOfRations.Message, StringComparison.OrdinalIgnoreCase);

        var afterDetail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(afterDetail.ActiveEffects, effect => effect.Name == "Hydrated" && effect.DurationText == "8 hours");
        Assert.Contains(afterDetail.ActiveEffects, effect => effect.Name == "Well Fed" && effect.DurationText == "16 hours");
        Assert.Equal(2, afterDetail.TemporaryHp);
        Assert.Equal(0, afterDetail.Exhaustion);
    }

    [Fact]
    public async Task DoorActions_ContextualOpenCloseBlockedReopenAndLogging()
    {
        var started = await this.StartFighterSessionAsync("DoorHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        var session = started.Session;
        var scene = content.Scenes["watchtower-village"];
        var door = scene.Doors.Single(candidate => candidate.Id == "watchpost-door");
        GridPosition Adjacent() => new(door.X - 1, door.Y, door.Z);
        void SetPosition(GridPosition position)
        {
            session.SetState(
                session.State with
                {
                    Exploration = session.State.Exploration! with
                    {
                        Positions = new Dictionary<Guid, GridPosition> { [started.CharacterId] = position },
                    },
                },
                markDirty: false);
        }

        SetPosition(Adjacent());
        var alreadyClosed = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationDoorActionRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            DoorId = door.Id,
            Action = "close",
        }));
        Assert.False(alreadyClosed.Success);
        Assert.Contains("already closed", alreadyClosed.Message, StringComparison.OrdinalIgnoreCase);

        var opened = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationDoorActionRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            DoorId = door.Id,
            Action = "open",
        }));
        Assert.True(opened.Success, opened.Message);
        Assert.Equal("Opened the door.", opened.Message);
        Assert.Contains(opened.Snapshot.RecentLog, line => line.Contains("Opened the door.", StringComparison.Ordinal));
        Assert.True(opened.Snapshot.Doors.Single(snapshotDoor => snapshotDoor.DoorId == door.Id).Open);

        SetPosition(new GridPosition(door.X, door.Y, door.Z));
        var blocked = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationDoorActionRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            DoorId = door.Id,
            Action = "close",
        }));
        Assert.False(blocked.Success);
        Assert.Contains("doorway", blocked.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(session.State.Exploration!.Doors[door.Id].Open);

        SetPosition(Adjacent());
        var closed = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationDoorActionRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            DoorId = door.Id,
            Action = "close",
        }));
        Assert.True(closed.Success, closed.Message);
        Assert.Equal("Closed the door.", closed.Message);
        Assert.Contains(closed.Snapshot.RecentLog, line => line.Contains("Closed the door.", StringComparison.Ordinal));
        Assert.False(closed.Snapshot.Doors.Single(snapshotDoor => snapshotDoor.DoorId == door.Id).Open);
        Assert.False(session.State.Exploration!.Doors[door.Id].Open);

        var reopened = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationDoorActionRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            DoorId = door.Id,
            Action = "open",
        }));
        Assert.True(reopened.Success, reopened.Message);
        Assert.True(reopened.Snapshot.Doors.Single(snapshotDoor => snapshotDoor.DoorId == door.Id).Open);
    }

    [Fact]
    public async Task AutosaveVaultSync_PersistsMatchingLinkVersionAndDoesNotBranchOnReload()
    {
        var started = await this.StartFighterSessionAsync("AutoVaultHero");
        var session = started.Session;
        var saveId = session.SaveId;
        var characterId = started.CharacterId;
        var vaultId = session.State.Characters[characterId].VaultCharacterId!.Value;
        Assert.Equal(1, session.State.Characters[characterId].VaultBaseVersion);

        UpdateCharacter(session, characterId, character => character with
        {
            CurrentHp = Math.Max(1, character.CurrentHp - 2),
        });
        var autosave = await session.TriggerAutosaveAsync();
        Assert.True(autosave.Success, autosave.Error);
        var afterTrigger = session.State.Characters[characterId];
        Assert.Equal(vaultId, afterTrigger.VaultCharacterId);
        Assert.Equal(2, afterTrigger.VaultBaseVersion);

        var saved = await this.runtime.SaveManager.LoadAsync(saveId);
        Assert.True(saved.Success, saved.Error);
        Assert.Equal(2, saved.State!.Characters[characterId].VaultBaseVersion);

        var vaultBeforeLeave = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        var summary = Assert.Single(vaultBeforeLeave.Characters);
        Assert.Equal(vaultId, summary.VaultCharacterId);
        Assert.Equal(2, summary.CurrentVersion);
        Assert.False(summary.IsBranch);
        Assert.False(summary.IsOrphaned);
        Assert.True(summary.IsLinked);
        Assert.Equal("watchtower-frontier", summary.CampaignId);
        Assert.Equal("Watchtower Frontier Tutorial", summary.CampaignName);
        Assert.Equal(saveId, summary.SourceSaveId);
        Assert.Equal(session.DisplayName, summary.SourceSaveName);

        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(leave.Success);

        var loaded = Assert.IsType<GameRestoredEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = started.PlayerId,
            SaveId = saveId,
        }));
        var restored = this.runtime.Sessions.Values.Single(candidate => candidate.State.GameId == loaded.GameId);
        var restoredCharacter = restored.State.Characters[characterId];
        Assert.Equal(vaultId, restoredCharacter.VaultCharacterId);
        Assert.Equal(2, restoredCharacter.VaultBaseVersion);

        var manual = Assert.IsType<VaultCharacterSyncedEvent>(await this.runtime.HandleAsync(new SyncVaultCharacterRequest
        {
            PlayerId = started.PlayerId,
            VaultCharacterId = vaultId,
            BaseVersion = 2,
        }));
        Assert.False(manual.BranchCreated);
        Assert.Equal(vaultId, manual.ResultVaultCharacterId);
        Assert.Equal(3, manual.Version);
        var vaultAfterReload = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        Assert.Single(vaultAfterReload.Characters);
        await restored.ShutdownAsync();
    }

    [Fact]
    public async Task DeletingSave_CleansOrphanedVaultBranchButKeepsOriginal()
    {
        var started = await this.StartFighterSessionAsync("VaultCleanupHero");
        var session = started.Session;
        var saveId = session.SaveId;
        var characterId = started.CharacterId;
        var vaultId = session.State.Characters[characterId].VaultCharacterId!.Value;

        UpdateCharacter(session, characterId, character => character with
        {
            CurrentHp = Math.Max(1, character.CurrentHp - 1),
        });
        var firstSave = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(saveId, firstSave.SaveId);

        var fetched = await this.runtime.Vault.GetAsync(started.PlayerId, vaultId);
        Assert.True(fetched.Success, fetched.Error);
        var external = await this.runtime.Vault.SyncFromCampaignAsync(
            started.PlayerId,
            vaultId,
            fetched.Character! with { CurrentHp = fetched.Character.CurrentHp },
            fetched.Summary!.CurrentVersion);
        Assert.True(external.Success, external.Error);

        UpdateCharacter(session, characterId, character => character with
        {
            TemporaryHp = 1,
        });
        var manual = Assert.IsType<VaultCharacterSyncedEvent>(await this.runtime.HandleAsync(new SyncVaultCharacterRequest
        {
            PlayerId = started.PlayerId,
            VaultCharacterId = vaultId,
        }));
        Assert.True(manual.BranchCreated);
        var branchId = manual.ResultVaultCharacterId;
        Assert.NotEqual(vaultId, branchId);

        var listWithUnlinkedBranch = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        var branchMessage = Assert.Single(listWithUnlinkedBranch.Characters, item => item.VaultCharacterId == branchId);
        Assert.True(branchMessage.IsBranch);
        Assert.Equal(vaultId, branchMessage.OriginVaultCharacterId);
        Assert.False(branchMessage.IsLinked);
        Assert.True(branchMessage.IsOrphaned);
        Assert.Equal("watchtower-frontier", branchMessage.CampaignId);
        Assert.Equal("Watchtower Frontier Tutorial", branchMessage.CampaignName);
        Assert.Equal(saveId, branchMessage.SourceSaveId);

        var secondSave = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(saveId, secondSave.SaveId);
        var listWithLinkedBranch = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        var linkedBranch = Assert.Single(listWithLinkedBranch.Characters, item => item.VaultCharacterId == branchId);
        Assert.True(linkedBranch.IsLinked);
        Assert.False(linkedBranch.IsOrphaned);

        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(leave.Success);

        var deleted = Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new DeleteSaveRequest
        {
            PlayerId = started.PlayerId,
            SaveId = saveId,
        }));
        Assert.DoesNotContain(deleted.Saves, save => save.SaveId == saveId);

        var vaultAfterDelete = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        Assert.DoesNotContain(vaultAfterDelete.Characters, item => item.VaultCharacterId == branchId);
        var original = Assert.Single(vaultAfterDelete.Characters);
        Assert.Equal(vaultId, original.VaultCharacterId);
        Assert.False(original.IsBranch);
    }

    [Fact]
    public async Task VaultCopy_LeavesOriginalUntouchedAndCampaignSyncsToCopy()
    {
        var profile = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "VaultCopyHero",
            Password = "secret",
        }));
        var original = await this.CreateFighterVaultCharacterAsync(profile.PlayerId, "Fili");
        var initialList = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = profile.PlayerId,
        }));
        var originalRow = Assert.Single(initialList.Characters);
        Assert.True(originalRow.IsOriginal);
        Assert.False(originalRow.IsCopy);
        Assert.Equal(1, originalRow.Level);

        var copied = Assert.IsType<VaultCharacterCopiedEvent>(await this.runtime.HandleAsync(new CopyVaultCharacterRequest
        {
            PlayerId = profile.PlayerId,
            VaultCharacterId = original.Id,
        }));
        var copyId = copied.Character.VaultCharacterId;
        Assert.NotEqual(original.Id, copyId);
        Assert.True(copied.Character.IsCopy);
        Assert.False(copied.Character.IsOriginal);
        Assert.Equal(original.Id, copied.Character.OriginVaultCharacterId);
        Assert.Equal(1, copied.Character.CurrentVersion);

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "Copy Run",
                WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" },
                SceneId = "watchtower-village",
            },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = copyId,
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
            ActivePartyCharacterIds = new[] { copyId },
        }));
        var session = this.runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        var campaignCharacter = session.State.Characters.Values.Single();
        Assert.Equal(copyId, campaignCharacter.VaultCharacterId);
        Assert.Equal(1, campaignCharacter.VaultBaseVersion);

        var startSnapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(startSnapshot.RecentLog, line => line.Contains("Vault link:", StringComparison.Ordinal) && line.Contains("Copy", StringComparison.Ordinal) && line.Contains("original remains untouched", StringComparison.OrdinalIgnoreCase));

        var updated = campaignCharacter with
        {
            CurrentHp = Math.Max(1, campaignCharacter.CurrentHp - 2),
            Progression = campaignCharacter.Progression with
            {
                ClassLevels = new Dictionary<string, int>(campaignCharacter.Progression.ClassLevels, StringComparer.OrdinalIgnoreCase) { ["fighter"] = 2 },
                ExperiencePoints = Math.Max(campaignCharacter.Progression.ExperiencePoints, 300),
            },
        };
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters) { [campaignCharacter.Id] = updated },
            },
            markDirty: false);
        var autosave = await session.TriggerAutosaveAsync();
        Assert.True(autosave.Success, autosave.Error);

        var vaultAfterPlay = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = profile.PlayerId,
        }));
        var originalAfter = Assert.Single(vaultAfterPlay.Characters, item => item.VaultCharacterId == original.Id);
        Assert.True(originalAfter.IsOriginal);
        Assert.Equal(1, originalAfter.Level);
        Assert.Equal(1, originalAfter.CurrentVersion);
        Assert.False(originalAfter.IsLinked);
        var copyAfter = Assert.Single(vaultAfterPlay.Characters, item => item.VaultCharacterId == copyId);
        Assert.True(copyAfter.IsCopy);
        Assert.True(copyAfter.IsLinked);
        Assert.Equal(2, copyAfter.Level);
        Assert.Equal(2, copyAfter.CurrentVersion);
        Assert.Equal(original.Id, copyAfter.OriginVaultCharacterId);

        var saveId = session.SaveId;
        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(leave.Success);
        Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new DeleteSaveRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = saveId,
        }));
        var vaultAfterDelete = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = profile.PlayerId,
        }));
        Assert.DoesNotContain(vaultAfterDelete.Characters, item => item.VaultCharacterId == copyId);
        var remainingOriginal = Assert.Single(vaultAfterDelete.Characters);
        Assert.Equal(original.Id, remainingOriginal.VaultCharacterId);
        Assert.True(remainingOriginal.IsOriginal);
        Assert.Equal(1, remainingOriginal.Level);
    }

    [Fact]
    public async Task VaultDeletion_BlocksLinkedCharacterUntilDeleteAndUnlink()
    {
        var started = await this.StartFighterSessionAsync("DeleteGuardHero");
        var session = started.Session;
        var vaultId = session.State.Characters[started.CharacterId].VaultCharacterId!.Value;
        var saveId = session.SaveId;

        var blocked = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new DeleteVaultCharacterRequest
        {
            PlayerId = started.PlayerId,
            VaultCharacterId = vaultId,
        }));
        Assert.Equal("vault_character_in_use", blocked.Code);
        Assert.Contains("remain playable", blocked.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Delete and Unlink", blocked.Message, StringComparison.Ordinal);
        Assert.Single(Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        })).Characters);

        var deleted = Assert.IsType<VaultCharacterDeletedEvent>(await this.runtime.HandleAsync(new DeleteVaultCharacterRequest
        {
            PlayerId = started.PlayerId,
            VaultCharacterId = vaultId,
            Unlink = true,
        }));
        Assert.True(deleted.Deleted);
        Assert.True(deleted.UnlinkedCampaignCopies > 0);
        var campaignCharacter = session.State.Characters[started.CharacterId];
        Assert.Null(campaignCharacter.VaultCharacterId);
        Assert.Null(campaignCharacter.VaultBaseVersion);

        var flush = await session.TriggerAutosaveAsync();
        Assert.True(flush.Success, flush.Error);
        var loadedSave = await this.runtime.SaveManager.LoadAsync(saveId);
        Assert.True(loadedSave.Success, loadedSave.Error);
        Assert.Null(loadedSave.State!.Characters[started.CharacterId].VaultCharacterId);
        Assert.Empty(Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        })).Characters);
        await session.ShutdownAsync();
    }

    [Fact]
    public async Task VaultDanglingLink_AutoDetachesWhenVaultRowWasDeleted()
    {
        var started = await this.StartFighterSessionAsync("DanglingVaultHero");
        var session = started.Session;
        var vaultId = session.State.Characters[started.CharacterId].VaultCharacterId!.Value;
        Assert.True(await this.runtime.Vault.DeleteAsync(started.PlayerId, vaultId));

        UpdateCharacter(session, started.CharacterId, character => character with
        {
            CurrentHp = Math.Max(1, character.CurrentHp - 2),
        });
        var autosave = await session.TriggerAutosaveAsync();
        Assert.True(autosave.Success, autosave.Error);
        var detached = session.State.Characters[started.CharacterId];
        Assert.Null(detached.VaultCharacterId);
        Assert.Null(detached.VaultBaseVersion);
        var snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(snapshot.RecentLog, line => line.Contains("now standalone", StringComparison.OrdinalIgnoreCase));
        await session.ShutdownAsync();
    }

    [Fact]
    public async Task VaultRecovery_RestoresAccidentallyDeletedCharacterFromCampaignSave()
    {
        var started = await this.StartFighterSessionAsync("VaultRecoverHero");
        var session = started.Session;
        var saveId = session.SaveId;
        var characterId = started.CharacterId;
        var vaultId = session.State.Characters[characterId].VaultCharacterId!.Value;
        UpdateCharacter(session, characterId, character => character with
        {
            CurrentHp = Math.Max(1, character.CurrentHp - 2),
            Progression = character.Progression with
            {
                ClassLevels = new Dictionary<string, int>(character.Progression.ClassLevels, StringComparer.OrdinalIgnoreCase) { ["fighter"] = 2 },
                ExperiencePoints = Math.Max(character.Progression.ExperiencePoints, 300),
            },
        });
        var save = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(saveId, save.SaveId);
        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(leave.Success);
        Assert.True(await this.runtime.Vault.DeleteAsync(started.PlayerId, vaultId));
        Assert.Empty(Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        })).Characters);

        var recoverable = Assert.IsType<ListRecoverableVaultCharactersResponse>(await this.runtime.HandleAsync(new ListRecoverableVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        var candidate = Assert.Single(
            recoverable.Candidates,
            item => item.SourceKind == "save" && item.SourceId == saveId && item.CampaignCharacterId == characterId);
        Assert.Equal("Kael", candidate.Name);
        Assert.Equal(2, candidate.Level);
        Assert.Equal(vaultId, candidate.PreviousVaultCharacterId);

        var recovered = Assert.IsType<VaultCharacterRecoveredEvent>(await this.runtime.HandleAsync(new RecoverVaultCharacterRequest
        {
            PlayerId = started.PlayerId,
            SourceKind = "save",
            SourceId = saveId,
            CampaignCharacterId = characterId,
        }));
        Assert.Equal(characterId, recovered.CampaignCharacterId);
        var restoredId = recovered.Character.VaultCharacterId;
        Assert.NotEqual(vaultId, restoredId);
        Assert.True(recovered.Character.IsOriginal);
        Assert.False(recovered.Character.IsCopy);
        Assert.Equal(2, recovered.Character.Level);
        Assert.Equal(1, recovered.Character.CurrentVersion);
        Assert.True(recovered.Character.IsLinked);
        Assert.Contains(saveId, recovered.Character.SourceSaveId ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var vaultList = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest
        {
            PlayerId = started.PlayerId,
        }));
        var restored = Assert.Single(vaultList.Characters);
        Assert.Equal(restoredId, restored.VaultCharacterId);
        Assert.True(restored.IsOriginal);
        Assert.True(restored.IsLinked);

        var loadedSave = await this.runtime.SaveManager.LoadAsync(saveId);
        Assert.True(loadedSave.Success, loadedSave.Error);
        var linkedCharacter = loadedSave.State!.Characters[characterId];
        Assert.Equal(restoredId, linkedCharacter.VaultCharacterId);
        Assert.Equal(1, linkedCharacter.VaultBaseVersion);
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
            Settings = new LobbySettingsMessage
            {
                Name = username + " Table",
                WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" },
                SceneId = "watchtower-village",
            },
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
        var session = this.runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        var activeCharacterId = session.State.Party.Active[0].CharacterId;
        session.SetState(
            session.State with
            {
                Exploration = (session.State.Exploration ?? new ExplorationState { SceneId = "watchtower-village" }) with
                {
                    Positions = new Dictionary<Guid, GridPosition> { [activeCharacterId] = new GridPosition(2, 3) },
                },
            },
            markDirty: false);
        return new StartedFighterSession(profile.PlayerId, started.GameId, session, activeCharacterId);
    }

    private static void UpdateCharacter(GameSession session, Guid characterId, Func<Character, Character> update)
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
            new GameState(
                Guid.NewGuid(),
                new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()),
                new Dictionary<Guid, Character>(),
                GameClock.Zero,
                RngState.Create(42),
                null,
                WorldState: new WorldState(),
                Timestamp: DateTime.UtcNow));
        await service.StartCreationAsync(ownerId);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"))).Success);
        Assert.True((await service.SubmitChoiceAsync(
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
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }))).Success);
        var review = await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetName, Id: name, SecondaryId: "LawfulGood"));
        Assert.True(review.Success, review.Error?.Message);
        var final = await service.FinalizeAsync(ownerId);
        Assert.True(final.Success, final.Error?.Message);
        var built = service.State.Characters.Values.Single();
        var created = await this.runtime.Vault.CreateAsync(ownerId, built);
        Assert.True(created.Success, created.Error);
        return created.Character!;
    }

    private static long TotalCopper(Currency currency) => currency.TotalCopper;

    private sealed record StartedFighterSession(Guid PlayerId, Guid GameId, GameSession Session, Guid CharacterId);
}

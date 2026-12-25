namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class SaveLoadExperienceTests : IDisposable
{
    private readonly string tempDirectory;

    public SaveLoadExperienceTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-save-ux-" + Guid.NewGuid().ToString("N"));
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
    public void TuiSaveSlotHelpers_FilterSortContinueAndFormatRichMetadata()
    {
        var corruptNewest = new SaveSlotMessage
        {
            SaveId = "s-corrupt",
            DisplayName = "Broken",
            UpdatedAtTicks = 400,
            Corrupt = true,
        };
        var autoNewest = new SaveSlotMessage
        {
            SaveId = "s-auto",
            DisplayName = "Auto Run",
            UpdatedAtTicks = 300,
            ElapsedSeconds = 90_000,
            SceneId = "wilderness-1",
            PartySummary = "Aria (L3 fighter)",
            CampaignId = "endless-frontier",
            WorldName = "Ashen Reaches",
            WorldSeed = 1234,
            ModPackIds = new[] { "lantern-mod" },
            LastSaveWasAutosave = true,
            Tag = "nightly",
            InUse = true,
        };
        var recoveredManual = new SaveSlotMessage
        {
            SaveId = "s-recovered",
            DisplayName = "Recovered Run",
            UpdatedAtTicks = 200,
            ElapsedSeconds = 125 * 60,
            SceneId = "watchtower-village",
            PartySummary = "Bram (L2 fighter)",
            Recovered = true,
            Tag = "weekly",
        };
        var migrationManual = new SaveSlotMessage
        {
            SaveId = "s-old",
            DisplayName = "Old Run",
            UpdatedAtTicks = 100,
            ElapsedSeconds = 3600,
            NeedsMigration = true,
        };
        var slots = new[] { migrationManual, corruptNewest, recoveredManual, autoNewest };

        Assert.Equal(new[] { "s-corrupt", "s-auto", "s-recovered", "s-old" }, TuiSaveSlots.FilterAndSort(slots, SaveSlotFilter.All).Select(slot => slot.SaveId));
        Assert.Equal(new[] { "s-corrupt", "s-recovered", "s-old" }, TuiSaveSlots.FilterAndSort(slots, SaveSlotFilter.Manual).Select(slot => slot.SaveId));
        Assert.Equal(new[] { "s-auto" }, TuiSaveSlots.FilterAndSort(slots, SaveSlotFilter.Autosave).Select(slot => slot.SaveId));
        Assert.Equal(new[] { "s-corrupt", "s-recovered", "s-old" }, TuiSaveSlots.FilterAndSort(slots, SaveSlotFilter.NeedsAttention).Select(slot => slot.SaveId));
        Assert.Equal("Auto Run", TuiSaveSlots.PickContinueSlot(slots)!.DisplayName);
        Assert.Null(TuiSaveSlots.PickContinueSlot(new[] { corruptNewest }));
        Assert.Equal(new[] { "All", "Manual", "Autosave", "Needs attention" }, TuiSaveSlots.Filters.Select(TuiSaveSlots.FormatFilterName));

        Assert.Equal("0m", TuiSaveSlots.FormatPlaytime(0));
        Assert.Equal("2h 05m", TuiSaveSlots.FormatPlaytime(125 * 60));
        Assert.Equal("1d 1h", TuiSaveSlots.FormatPlaytime(90_000));

        var label = TuiSaveSlots.BuildSlotLabel(autoNewest);
        Assert.Contains("Auto Run [In use, Autosave, Tag: nightly]", label);
        Assert.Contains("Playtime 1d 1h", label);
        Assert.Contains("Scene wilderness-1", label);
        Assert.Contains("Party Aria (L3 fighter)", label);
        Assert.Contains("World: Ashen Reaches", label);
        Assert.Contains("Campaign: endless-frontier", label);
        Assert.Contains("Seed: 1234", label);
        Assert.Contains("Mods: lantern-mod", label);
        var currentLabel = TuiSaveSlots.BuildSlotLabel(autoNewest, isCurrent: true);
        Assert.Contains("[Current, Autosave, Tag: nightly]", currentLabel);
        Assert.DoesNotContain("In use", currentLabel);
        Assert.Contains("[Manual, Recovered, Tag: weekly]", TuiSaveSlots.BuildSlotLabel(recoveredManual));
        Assert.Contains("[Manual, Needs migration]", TuiSaveSlots.BuildSlotLabel(migrationManual));
        Assert.Contains("[Manual, Corrupt]", TuiSaveSlots.BuildSlotLabel(corruptNewest));

        Assert.Contains("Overwrite save 'Auto Run'?", TuiSaveSlots.BuildOverwriteConfirmation(autoNewest));
        Assert.Contains("active slot", TuiSaveSlots.BuildOverwriteConfirmation(autoNewest));
        Assert.Equal("Copy of Short", TuiSaveSlots.BuildDuplicateDisplayName("Short"));
        Assert.Equal("Copy of Save", TuiSaveSlots.BuildDuplicateDisplayName("   "));
        Assert.Equal($"Copy of {new string('x', 72)}", TuiSaveSlots.BuildDuplicateDisplayName(new string('x', 100)));

        Assert.True(TuiInputValidation.TryValidateSaveTag("  boss  ", out var normalizedTag, out _));
        Assert.Equal("boss", normalizedTag);
        Assert.True(TuiInputValidation.TryValidateSaveTag("   ", out var clearedTag, out _));
        Assert.Equal(string.Empty, clearedTag);
        Assert.False(TuiInputValidation.TryValidateSaveTag(new string('x', 33), out _, out var tagError));
        Assert.Contains("32", tagError);

        var request = TuiSaveSlots.BuildLoadRequest(Guid.Parse("11111111-1111-1111-1111-111111111111"), "slot-1", resumeAsLobby: true, overrideModPackIds: new[] { "mod-a" }, confirmModChanges: true);
        Assert.True(request.ResumeAsLobby);
        Assert.True(request.ConfirmModChanges);
        Assert.Equal(new[] { "mod-a" }, request.OverrideModPackIds);
        Assert.Equal("slot-1", request.SaveId);

        var modFailed = new SaveFailedEvent { Code = "mod_changes_confirmation_required", Message = "Confirm" };
        Assert.True(TuiSaveSlots.IsModChangeConfirmationRequired(modFailed));
        Assert.False(TuiSaveSlots.IsModChangeConfirmationRequired(new SaveFailedEvent { Code = "not_found" }));
        var prompt = TuiSaveSlots.BuildModChangeConfirmationMessage(recoveredManual, Array.Empty<string>());
        Assert.Contains("Saved mods: none", prompt);
        Assert.Contains("New mods: none", prompt);
        Assert.Contains("backup", prompt, StringComparison.OrdinalIgnoreCase);
        var modPrompt = TuiSaveSlots.BuildModChangeConfirmationMessage(autoNewest, new[] { "mod-a", "mod-b" });
        Assert.Contains("Saved mods: lantern-mod", modPrompt);
        Assert.Contains("New mods: mod-a, mod-b", modPrompt);

        var restored = new GameRestoredEvent
        {
            GameId = Guid.NewGuid(),
            SaveId = "s-auto",
            Recovered = true,
            Warnings = new[] { "Created automatic pre-mod-change backup: x.db", "  " },
        };
        var warnings = TuiSaveSlots.FormatLoadWarnings(restored);
        Assert.Equal(2, warnings.Length);
        Assert.Contains("backup generation", warnings[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("pre-mod-change backup", warnings[1]);
        Assert.Empty(TuiSaveSlots.FormatLoadWarnings(new GameRestoredEvent { GameId = Guid.NewGuid(), SaveId = "clean" }));
    }

    [Fact]
    public async Task TcpSaveExperience_RichMetadataRenameTagDuplicateAndReloadWorkThroughProtocol()
    {
        var runtime = this.CreateRuntime("saves-ux-flow");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "saveux",
            Password = "secret",
        }));
        var character = await CreateFighterOverTcpAsync(client, profile.PlayerId, "Rowan");
        var started = await StartSoloSessionAsync(client, profile, character.CharacterId, "Save UX");
        var gameId = started.GameId;

        // Solo Long Rest triggers an immediate autosave marked as Autosave and InUse.
        var rest = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
        }));
        Assert.True(rest.Success, rest.Message);
        SaveListResponse? autoList = null;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && autoList is null)
        {
            var response = Assert.IsType<SaveListResponse>(await client.SendAsync(new ListSavesRequest { PlayerId = profile.PlayerId }));
            if (response.Saves.Any(slot => slot.SaveId == started.SaveId && slot.LastSaveWasAutosave && slot.InUse))
            {
                autoList = response;
                break;
            }

            await Task.Delay(25);
        }

        Assert.NotNull(autoList);

        // Save As creates a manual slot with a tag and becomes the active slot.
        var manualSave = Assert.IsType<SaveCompletedEvent>(await client.SendAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SaveId = "manual-branch",
            DisplayName = "Manual Branch",
            Tag = "weekly",
        }));
        Assert.Equal("manual-branch", manualSave.SaveId);
        var afterSave = Assert.IsType<SaveListResponse>(await client.SendAsync(new ListSavesRequest { PlayerId = profile.PlayerId }));
        var manualSlot = Assert.Single(afterSave.Saves, slot => slot.SaveId == "manual-branch");
        Assert.False(manualSlot.LastSaveWasAutosave);
        Assert.Equal("weekly", manualSlot.Tag);
        Assert.True(manualSlot.InUse);
        Assert.False(Assert.Single(afterSave.Saves, slot => slot.SaveId == started.SaveId).InUse);

        var renamed = Assert.IsType<SaveSlotOperationResponse>(await client.SendAsync(new RenameSaveRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "manual-branch",
            DisplayName = "Renamed Branch",
        }));
        Assert.True(renamed.Success);
        Assert.Equal("Renamed Branch", renamed.Slot!.DisplayName);
        Assert.Equal("weekly", renamed.Slot.Tag);

        var tagged = Assert.IsType<SaveSlotOperationResponse>(await client.SendAsync(new TagSaveRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "manual-branch",
            Tag = "boss-ready",
        }));
        Assert.True(tagged.Success);
        Assert.Equal("boss-ready", tagged.Slot!.Tag);

        // Entry point mapping: Save & Leave writes active slot, Leave frees it, Duplicate copies it manually.
        var saveAndLeave = Assert.IsType<SaveCompletedEvent>(await client.SendAsync(TuiApplication.BuildSaveAndLeaveRequest(profile.PlayerId, gameId)));
        Assert.Equal("manual-branch", saveAndLeave.SaveId);
        var left = Assert.IsType<LeaveGameResponse>(await client.SendAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(left.SessionEnded);

        var duplicate = Assert.IsType<SaveSlotOperationResponse>(await client.SendAsync(new DuplicateSaveRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "manual-branch",
            DisplayName = TuiSaveSlots.BuildDuplicateDisplayName("Renamed Branch"),
        }));
        Assert.True(duplicate.Success);
        var copySlot = duplicate.Slot!;
        Assert.NotEqual("manual-branch", copySlot.SaveId);
        Assert.Equal("Copy of Renamed Branch", copySlot.DisplayName);
        Assert.Equal("boss-ready", copySlot.Tag);
        Assert.False(copySlot.LastSaveWasAutosave);
        Assert.False(copySlot.InUse);

        var saves = Assert.IsType<SaveListResponse>(await client.SendAsync(new ListSavesRequest { PlayerId = profile.PlayerId }));
        var continueSlot = TuiSaveSlots.PickContinueSlot(saves.Saves);
        Assert.NotNull(continueSlot);
        var continueRequest = TuiSaveSlots.BuildLoadRequest(profile.PlayerId, continueSlot!.SaveId);
        var restored = Assert.IsType<GameRestoredEvent>(await client.SendAsync(continueRequest));
        Assert.Equal(continueSlot.SaveId, restored.SaveId);
        var snapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Equal(8 * 3600, snapshot.ElapsedSeconds);
        Assert.Equal("Rowan", Assert.Single(snapshot.ActiveParty).Name);
    }

    [Fact]
    public async Task TcpModChangeLoad_PromptHelpersResolveBackupConfirmationAndWarnings()
    {
        var runtime = this.CreateRuntime("saves-ux-mods");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);

        var modDirectory = Path.Combine(this.tempDirectory, "lantern-mod");
        Directory.CreateDirectory(Path.Combine(modDirectory, "LightSources"));
        File.WriteAllText(Path.Combine(modDirectory, "pack.json"), """
            { "id": "lantern-mod", "name": "Lantern Mod", "description": "Adds a light source", "kind": "mod", "version": "1.0.0" }
            """);
        File.WriteAllText(Path.Combine(modDirectory, "LightSources", "star-lantern.json"), """
            { "id": "star-lantern", "name": "Star Lantern", "description": "Bright light", "brightRadiusFeet": 45, "dimRadiusFeet": 45 }
            """);
        var archivePath = Path.Combine(this.tempDirectory, "lantern-mod.3drpgpack");
        ContentPackLoader.CreateArchiveFromDirectory(modDirectory, archivePath);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "modux",
            Password = "secret",
        }));
        var imported = Assert.IsType<ImportContentPackResponse>(await client.SendAsync(new ImportContentPackRequest
        {
            PlayerId = profile.PlayerId,
            FileName = "lantern-mod.3drpgpack",
            ArchiveBytes = await File.ReadAllBytesAsync(archivePath),
        }));
        Assert.True(imported.Success, imported.Message);

        var character = await CreateFighterOverTcpAsync(client, profile.PlayerId, "Lyra");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "Modded Run",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = "watchtower-frontier",
                    ModPackIds = new[] { "lantern-mod" },
                },
            },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.CharacterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { character.CharacterId },
        }));
        Assert.IsType<SaveCompletedEvent>(await client.SendAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            SaveId = "modded-save",
            DisplayName = "Modded Save",
        }));
        Assert.IsType<LeaveGameResponse>(await client.SendAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));

        var saves = Assert.IsType<SaveListResponse>(await client.SendAsync(new ListSavesRequest { PlayerId = profile.PlayerId }));
        var moddedSlot = Assert.Single(saves.Saves, slot => slot.SaveId == "modded-save");
        Assert.Equal(new[] { "lantern-mod" }, moddedSlot.ModPackIds);

        var blocked = await client.SendAsync(TuiSaveSlots.BuildLoadRequest(
            profile.PlayerId,
            "modded-save",
            overrideModPackIds: Array.Empty<string>(),
            confirmModChanges: false));
        var failed = Assert.IsType<SaveFailedEvent>(blocked);
        Assert.Equal("mod_changes_confirmation_required", failed.Code);
        Assert.True(TuiSaveSlots.IsModChangeConfirmationRequired(failed));
        var prompt = TuiSaveSlots.BuildModChangeConfirmationMessage(moddedSlot, Array.Empty<string>());
        Assert.Contains("Saved mods: lantern-mod", prompt);
        Assert.Contains("New mods: none", prompt);
        Assert.Contains("backup", prompt, StringComparison.OrdinalIgnoreCase);

        var restored = Assert.IsType<GameRestoredEvent>(await client.SendAsync(TuiSaveSlots.BuildLoadRequest(
            profile.PlayerId,
            "modded-save",
            overrideModPackIds: Array.Empty<string>(),
            confirmModChanges: true)));
        var warnings = TuiSaveSlots.FormatLoadWarnings(restored);
        Assert.Contains(warnings, line => line.Contains("backup", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(restored.Warnings, line => line.Contains("backup", StringComparison.OrdinalIgnoreCase));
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
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        return Assert.IsType<CharacterCreatedMessage>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 0,
            CharacterName = name,
            Id = name,
            SecondaryId = "LawfulGood",
        }));
    }

    private static async Task<LobbyStartedEvent> StartSoloSessionAsync(GameServerClient client, CreateProfileResponse profile, Guid characterId, string name)
    {
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = name,
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" },
            },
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

    private GameServerRuntime CreateRuntime(string folder)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        var baseDir = Path.Combine(this.tempDirectory, folder);
        var storage = new ServerStoragePaths(
            baseDir,
            Path.Combine(baseDir, "saves"),
            Path.Combine(baseDir, "packs"),
            Path.Combine(baseDir, "profiles.db"),
            Path.Combine(baseDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        return new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            rng: RngState.Create(909),
            storagePaths: storage);
    }
}

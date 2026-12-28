namespace Engine.Integration.Tests;

using System.Net;
using System.Net.Sockets;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class TuiClientEndToEndTests : IDisposable
{
    private readonly string tempDirectory;

    public TuiClientEndToEndTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-tui-e2e-" + Guid.NewGuid().ToString("N"));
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
    public async Task TuiClient_CreatesVaultCharacterStartsLobbyGameAndSavesSession()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        var runtime = new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"));
        var options = new ServerOptions { BindAddress = "127.0.0.1", Port = 0 };
        await using var server = new TcpGameServer(runtime, options);
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);
        Assert.True(client.IsConnected);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "TuiTester", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "human" }));
        var scores = new Dictionary<string, int>
        {
            ["Strength"] = 15,
            ["Dexterity"] = 14,
            ["Constitution"] = 13,
            ["Intelligence"] = 12,
            ["Wisdom"] = 10,
            ["Charisma"] = 8,
        };
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = scores,
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        var featuresStep = Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 6,
            ClassEquipmentOptionId = "a",
            BackgroundEquipmentOptionId = "a",
        }));
        Assert.Equal("FeaturesAndLanguages", featuresStep.StepName);
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        var detailsStep = Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        Assert.Equal("Details", detailsStep.StepName);
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Aria", "LawfulGood");
        Assert.Equal("Aria", created.Name);
        Assert.Equal(12, created.MaxHp);
        Assert.Equal(17, created.ArmorClass);

        var vault = Assert.IsType<VaultListResponse>(await client.SendAsync(new ListVaultCharactersRequest { PlayerId = profile.PlayerId }));
        Assert.Equal(created.CharacterId, Assert.Single(vault.Characters).VaultCharacterId);

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "TUI Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" },
        }));
        var lobbyId = lobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = created.CharacterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { created.CharacterId },
        }));
        Assert.Equal(1, started.Lobby.Status);
        Assert.NotEqual(Guid.Empty, started.GameId);
        Assert.False(string.IsNullOrWhiteSpace(started.SaveId));
        Assert.NotEmpty(runtime.Sessions);
        Assert.NotEmpty(runtime.Sessions.Values.Single().State.Characters);
        var saves = await runtime.SaveManager.ListSavesAsync();
        Assert.Contains(saves, s => s.SaveId == started.SaveId);

        var snapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal("collapsed-watchtower", snapshot.SceneId);
        Assert.Equal(11, snapshot.Width);
        Assert.Equal(8, snapshot.Height);
        Assert.Contains(snapshot.Doors, door => door.DoorId == "entry-door" && door.Locked && !door.Unlocked);
        Assert.Contains(snapshot.Doors, door => door.DoorId == "secret-passage" && door.Secret);
        Assert.Contains(snapshot.Traps, trap => trap.TrapId == "spike-trap" && trap.DisarmDC == 13 && trap.X == 2 && trap.Y == 3);
        Assert.Contains(snapshot.Traps, trap => trap.TrapId == "poison-needle-trap" && trap.X == 7 && trap.Y == 3);
        Assert.Equal(0, snapshot.ActiveParty[0].Z);
        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal("Aria", detail.Name);
        Assert.Equal("Lawful Good", detail.Alignment);
        Assert.Equal(12, detail.PassivePerception);
        Assert.Equal(new[] { "Common", "Dwarvish", "Elvish" }, detail.Languages);
        Assert.Equal(new[] { "Flail (Sap)", "Greatsword (Graze)", "Javelin (Slow)" }, detail.WeaponMasteries);
        Assert.Contains("Heavy", detail.ArmorTraining);
        Assert.Contains("Martial weapons", detail.WeaponProficiencies);
        Assert.Contains("Dragonchess", detail.ToolProficiencies);
        Assert.Contains("Savage Attacker", detail.Feats);
        Assert.Contains("Resourceful", detail.Traits);
        Assert.Contains("Greatsword: +5 to hit, 2d6+3 Slashing [Graze]", detail.WeaponAttacks);
        Assert.Contains(detail.Features, f => f.Id == "fighting-style-1" && f.Description.Contains("[Chosen: Defense]", StringComparison.Ordinal));
        Assert.Contains(detail.Features, f => f.Id == "weapon-mastery-1" && f.Description.Contains("[Chosen: Flail (Sap), Greatsword (Graze), Javelin (Slow)]", StringComparison.Ordinal));
        Assert.NotEmpty(detail.Inventory);
        Assert.NotEmpty(detail.Equipped);
        Assert.True(detail.CarryCapacity > 0);
        var lockedEquip = Assert.IsType<GameInventoryActionResponse>(await client.SendAsync(new EquipInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            EntryId = detail.Inventory.First(item => item.EquippedSlot is null).EntryId,
        }));
        Assert.False(lockedEquip.Success);
        Assert.Contains("combat", lockedEquip.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(snapshot.InCombat);
        Assert.NotNull(snapshot.Combat);
        Assert.Contains("second-wind", snapshot.Combat!.AvailableBonusActions);
        var bonus = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatBonusActionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Action = "second-wind",
        }));
        Assert.True(bonus.Success, bonus.Message);
        snapshot = bonus.Snapshot;
        Assert.NotNull(snapshot.Combat);
        var enemy = Assert.Single(snapshot.Combat!.Combatants, c => !c.IsPlayerCharacter && !c.IsDead);
        var attack = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatAttackRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            TargetId = enemy.Id,
        }));
        Assert.True(attack.Success, attack.Message);

        await server.StopAsync();
    }

    [Fact]
    public void PixelTileRenderer_LoadsOfficialDawnLikeSpritesAndRendersGrid()
    {
        var renderer = PixelTileRenderer.TryLoad(MapRenderMode.DawnLikeNative16);
        Assert.NotNull(renderer);
        var grid = new[]
        {
            new[] { '#', '>', '#' },
            new[] { '#', '@', 'N' },
            new[] { '#', 'M', 'a' },
        };
        var lines = renderer!.RenderGrid(grid, centerX: 1, centerY: 1, maxCols: 120, maxRows: 40);
        Assert.Equal(24, lines.Count); // 3 rows * 8 half-block rows per native 16x16 tile
        Assert.All(lines, line => Assert.Contains("▀", line));
    }

    [Fact]
    public void SoloLobbySettings_ArePrivateSinglePlayerWithNoSpectators()
    {
        var settings = TuiApplication.CreateSoloLobbySettings("Todd", "watchtower-frontier");
        Assert.Equal("Todd's Solo Campaign", settings.Name);
        Assert.Equal(2, settings.Visibility);
        Assert.Equal(1, settings.MaxPlayers);
        Assert.Equal(0, settings.MaxSpectators);
        Assert.Equal("watchtower-frontier", settings.WorldCreation.CampaignId);
        Assert.Null(settings.SceneId);
    }

    [Fact]
    public async Task TuiApplication_AutoStartsLocalServerWhenNoneIsRunning()
    {
        var contentRoot = FindContentRoot();
        var port = GetFreePort();
        var app = new TuiApplication(
            "127.0.0.1",
            port,
            contentRoot,
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            autoStartServer: true,
            idleShutdownSeconds: 2,
            requestTimeout: TestClient.RequestTimeout);
        await app.EnsureConnectedAsync();
        Assert.True(app.Client.IsConnected);
        Assert.True(app.IsHostingLocalServer);
        var created = Assert.IsType<CreateProfileResponse>(await app.Client.SendAsync(new CreateProfileRequest { Username = "LocalHost", Password = "secret" }));
        Assert.Equal("LocalHost", created.Username);

        // A second client connects while the host is connected
        await using var secondClient = TestClient.Create();
        await secondClient.ConnectAsync("127.0.0.1", port);

        // Host exits its TUI — standalone server stays alive for the second client!
        await app.ShutdownAsync();
        Assert.False(app.Client.IsConnected);
        var secondProfile = Assert.IsType<CreateProfileResponse>(await secondClient.SendAsync(new CreateProfileRequest { Username = "Survivor", Password = "secret" }));
        Assert.Equal("Survivor", secondProfile.Username);

        // Once the last client disconnects, the standalone server shuts itself down after idleShutdownSeconds (2s)
        await secondClient.DisposeAsync();
        await Task.Delay(3500);
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            using var probe = new TcpClient();
            await probe.ConnectAsync(IPAddress.Loopback, port);
        });
    }

    [Fact]
    public async Task TuiClient_LegacyVaultCharacter_BlockedOnStageUntilRepairedAndSaved()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-repair"),
            Path.Combine(this.tempDirectory, "profiles-repair.db"),
            rng: RngState.Create(99));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "LegacyPlayer", Password = "secret" }));
        var legacyChar = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = profile.PlayerId,
            Name = "LegacyAria",
            Alignment = null,
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = new AbilityScores(17, 14, 14, 12, 10, 8),
            Progression = ProgressionInputs.LevelOne("fighter") with
            {
                HitPointGains = new[] { 10 },
                FeatIds = new[] { "savage-attacker" },
            },
            CurrentHp = 12,
            MaxHp = 12,
            ProficiencyGrants = new[]
            {
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Athletics, "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Perception, "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Intimidation, "background:soldier"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Strength", "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Constitution", "class:fighter"),
            },
            Languages = Array.Empty<string>(),
            WeaponMasteries = Array.Empty<string>(),
        };
        var stored = await runtime.Vault.CreateAsync(profile.PlayerId, legacyChar);
        Assert.True(stored.Success, stored.Error);
        var vaultCharId = stored.Summary!.VaultCharacterId;

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Repair Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" },
        }));

        // Staging incomplete legacy character is blocked with character_incomplete
        var blocked = Assert.IsType<LobbyErrorEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = vaultCharId,
        }));
        Assert.Equal("character_incomplete", blocked.Code);

        // Run interactive repair flow over TCP until complete
        var step = Assert.IsType<CharacterRepairStepResponse>(await client.SendAsync(new StartCharacterRepairRequest
        {
            PlayerId = profile.PlayerId,
            VaultCharacterId = vaultCharId,
        }));
        Assert.False(step.IsComplete);
        Assert.NotEmpty(step.AutoAppliedSummaries);

        var guard = 0;
        while (!step.IsComplete && guard++ < 15)
        {
            var picked = step.Options.Take(step.MinSelections).Select(o => o.Id).ToArray();
            step = Assert.IsType<CharacterRepairStepResponse>(await client.SendAsync(new SubmitCharacterRepairChoiceRequest
            {
                PlayerId = profile.PlayerId,
                VaultCharacterId = vaultCharId,
                ChoiceKey = step.ChoiceKey!,
                Ids = picked,
            }));
        }

        Assert.True(step.IsComplete);

        // Staging now succeeds and Vault version incremented to 2
        var staged = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = vaultCharId,
        }));
        Assert.Equal(vaultCharId, staged.Lobby.Members.Single(m => m.PlayerId == profile.PlayerId).StagedCharacterId);

        var reloaded = await runtime.Vault.GetAsync(profile.PlayerId, vaultCharId);
        Assert.True(reloaded.Success);
        Assert.Equal(2, reloaded.Summary!.CurrentVersion);
        Assert.NotNull(reloaded.Character!.Alignment);
        Assert.Contains("common", reloaded.Character.Languages);
        Assert.Equal(3, reloaded.Character.WeaponMasteries.Count);
    }

    [Fact]
    public async Task SaveManager_LoadAsync_AuditsAutoRepairsAndFlagsIncompleteCharacters()
    {
        var contentRoot = FindContentRoot();
        var content = await new JsonContentLoader(contentRoot).LoadAsync();
        var savesDir = Path.Combine(this.tempDirectory, "saves-audit");
        var saveManager = new SaveManager(savesDir, content);

        var ownerId = Guid.NewGuid();
        var legacyChar = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Name = "SavedLegacy",
            Alignment = null,
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = new AbilityScores(16, 14, 14, 10, 12, 8),
            Progression = ProgressionInputs.LevelOne("fighter") with
            {
                HitPointGains = new[] { 10 },
                FeatIds = new[] { "savage-attacker" },
            },
            CurrentHp = 12,
            MaxHp = 12,
            ProficiencyGrants = new[]
            {
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Athletics, "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Perception, "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.Intimidation, "background:soldier"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Strength", "class:fighter"),
                new ProficiencyGrant(ProficiencyKind.SavingThrow, "Constitution", "class:fighter"),
            },
            Languages = Array.Empty<string>(),
            WeaponMasteries = Array.Empty<string>(),
            CustomChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["guild-rank"] = new[] { "Initiate" },
            },
        };

        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { new PartyMember(legacyChar.Id, ownerId) }, new[] { new PartyMember(legacyChar.Id, ownerId) }),
            new Dictionary<Guid, Character> { [legacyChar.Id] = legacyChar },
            GameClock.Zero,
            RngState.Create(5),
            CurrentSceneId: "collapsed-watchtower",
            Timestamp: DateTime.UtcNow);

        var now = DateTime.UtcNow;
        var saveResult = await saveManager.SaveSlotAsync(
            state,
            new SaveMetadata("legacy-slot", "Legacy Save", now, now, 0, state.GameId, "collapsed-watchtower", "SavedLegacy", content.Version.Hash, 1));
        Assert.True(saveResult.Success, saveResult.Error);

        var loaded = await saveManager.LoadAsync("legacy-slot");
        Assert.True(loaded.Success, loaded.Error);
        Assert.NotNull(loaded.State);
        Assert.True(loaded.Metadata!.NeedsMigration);
        Assert.Contains(legacyChar.Id, loaded.IncompleteCharacterIds!);
        Assert.Contains(loaded.Warnings!, w => w.Contains("Auto-repaired deterministic grants", StringComparison.Ordinal));
        Assert.Contains(loaded.Warnings!, w => w.Contains("needs repair", StringComparison.Ordinal));

        var restored = loaded.State!.Characters[legacyChar.Id];
        Assert.Contains("common", restored.Languages);
        Assert.Equal(new[] { "Initiate" }, restored.CustomChoices["guild-rank"]);
        var derived = SkillRules.DeriveProficiencies(restored.ProficiencyGrants);
        Assert.Contains("Martial weapons", derived.Weapons);
        Assert.Contains("Heavy", derived.Armor);
    }

    [Fact]
    public async Task ExplorationActions_AreBlockedWhenCharacterIsAtZeroHp()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-downed"),
            Path.Combine(this.tempDirectory, "profiles-downed.db"),
            rng: RngState.Create(55));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "DownedTester", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "human" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 15, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 12, ["Wisdom"] = 10, ["Charisma"] = 8 },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Fallen", "Neutral");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest { PlayerId = profile.PlayerId, DisplayName = profile.DisplayName, Settings = new LobbySettingsMessage { Name = "Downed Test", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" } }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, TargetPlayerId = profile.PlayerId, CharacterId = created.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, ActivePartyCharacterIds = new[] { created.CharacterId } }));

        // Drop character to 0 HP in the active session
        var session = runtime.Sessions.Values.Single();
        var ch = session.State.Characters.Values.Single();
        session.SetState(
            session.State with
            {
                ActiveCombat = null,
                Characters = new Dictionary<Guid, Character> { [ch.Id] = ch with { CurrentHp = 0 } },
            },
            markDirty: false);

        var downedSnapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.True(downedSnapshot.PartyAllIncapacitated);
        Assert.False(downedSnapshot.PartyDefeated);
        Assert.True(downedSnapshot.ActiveParty[0].IsStable);
        Assert.NotNull(downedSnapshot.Rest);
        var downedDetail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.True(downedDetail.IsStable);
        Assert.False(downedDetail.IsDead);

        var move = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationMoveRequest { PlayerId = profile.PlayerId, GameId = started.GameId, Dx = 1, Dy = 0 }));
        Assert.False(move.Success);
        Assert.Contains("0 HP", move.Message);

        var search = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationSearchRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.False(search.Success);
        Assert.Contains("0 HP", search.Message);

        var door = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationDoorActionRequest { PlayerId = profile.PlayerId, GameId = started.GameId, DoorId = "entry-door", Action = "open" }));
        Assert.False(door.Success);
        Assert.Contains("0 HP", door.Message);

        var disarm = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationDisarmTrapRequest { PlayerId = profile.PlayerId, GameId = started.GameId, TrapId = "spike-trap" }));
        Assert.False(disarm.Success);
        Assert.Contains("0 HP", disarm.Message);

        // Stable 0 HP character can wait 1d4 hours to regain 1 HP
        var recover = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRecoverStableRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.True(recover.Success, recover.Message);
        Assert.Equal(1, recover.Snapshot.ActiveParty[0].CurrentHp);
        Assert.False(recover.Snapshot.ActiveParty[0].IsDead);

        // Dead character cannot recover
        var currentCh = session.State.Characters.Values.Single();
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character> { [currentCh.Id] = currentCh with { CurrentHp = 0, IsDead = true } },
            },
            markDirty: false);
        var deadRecover = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRecoverStableRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.False(deadRecover.Success);
        Assert.True(deadRecover.Snapshot.ActiveParty[0].IsDead);
        Assert.True(deadRecover.Snapshot.PartyDefeated);
        Assert.True(deadRecover.Snapshot.PartyAllIncapacitated);
        var deadDetail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.True(deadDetail.IsDead);
        Assert.False(deadDetail.IsStable);
    }

    [Fact]
    public async Task ExplorationRest_ShortRestSpendsHitDiceAndLongRestRestoresAndEnforcesCooldown()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-rest"),
            Path.Combine(this.tempDirectory, "profiles-rest.db"),
            rng: RngState.Create(77));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "RestTester", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "human" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 15, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 12, ["Wisdom"] = 10, ["Charisma"] = 8 },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Rested", "Neutral");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest { PlayerId = profile.PlayerId, DisplayName = profile.DisplayName, Settings = new LobbySettingsMessage { Name = "Rest Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" } }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, TargetPlayerId = profile.PlayerId, CharacterId = created.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, ActivePartyCharacterIds = new[] { created.CharacterId } }));

        // Injure character to 4 HP out of combat
        var session = runtime.Sessions.Values.Single();
        var ch = session.State.Characters.Values.Single();
        session.SetState(
            session.State with
            {
                ActiveCombat = null,
                Characters = new Dictionary<Guid, Character> { [ch.Id] = ch with { CurrentHp = 4 } },
            },
            markDirty: false);

        // Short Rest spending 1 Hit Die heals and consumes 1 Hit Die
        var shortRest = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            RestKind = 0,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = ch.Id,
                    HitDiceToSpend = 1,
                },
            },
        }));
        Assert.True(shortRest.Success, shortRest.Message);
        Assert.True(shortRest.Snapshot.ActiveParty[0].CurrentHp > 4);
        Assert.Equal(0, shortRest.Snapshot.ActiveParty[0].HitDiceRemaining);
        Assert.Equal(1, shortRest.Snapshot.ActiveParty[0].HitDiceTotal);

        var detailBeforeSwap = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(detailBeforeSwap.WeaponMasteryReplaceOptions, option => option.ItemId == "flail" && option.Name == "Flail" && option.MasteryProperty == "Sap");
        Assert.Contains(detailBeforeSwap.WeaponMasteryLearnOptions, option => option.ItemId == "longsword" && option.Name == "Longsword" && option.MasteryProperty == "Sap");
        Assert.DoesNotContain(detailBeforeSwap.WeaponMasteryLearnOptions, option => option.ItemId is "greatsword" or "javelin" or "flail");

        // Injure again, then Long Rest restores full HP and Hit Dice
        ch = session.State.Characters.Values.Single();
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character> { [ch.Id] = ch with { CurrentHp = 5 } },
            },
            markDirty: false);
        var longRest = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            RestKind = 1,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = ch.Id,
                    SwapOutWeaponMasteryId = "flail",
                    SwapInWeaponMasteryId = "longsword",
                },
            },
        }));
        Assert.True(longRest.Success, longRest.Message);
        Assert.Equal(longRest.Snapshot.ActiveParty[0].MaxHp, longRest.Snapshot.ActiveParty[0].CurrentHp);
        Assert.Equal(1, longRest.Snapshot.ActiveParty[0].HitDiceRemaining);
        Assert.Contains("Longsword", longRest.Message);

        var detailAfterSwap = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains("Longsword (Sap)", detailAfterSwap.WeaponMasteries);
        Assert.DoesNotContain("Flail (Sap)", detailAfterSwap.WeaponMasteries);
        Assert.Contains(detailAfterSwap.WeaponMasteryReplaceOptions, option => option.ItemId == "longsword");
        Assert.DoesNotContain(detailAfterSwap.WeaponMasteryReplaceOptions, option => option.ItemId == "flail");
        Assert.Contains(detailAfterSwap.WeaponMasteryLearnOptions, option => option.ItemId == "flail");

        // Immediate second Long Rest is blocked by SRD 16-hour cooldown
        var tooSoon = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            RestKind = 1,
        }));
        Assert.False(tooSoon.Success);
        Assert.Contains("16", tooSoon.Message);
    }

    [Fact]
    public async Task CombatCastSpell_And_UseHealingPotion_WorkOverTcp()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-cast"),
            Path.Combine(this.tempDirectory, "profiles-cast.db"),
            rng: RngState.Create(88));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "MageTester", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "wizard" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "arcana", "history" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "sage" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "elf", SecondaryId = "elf-highelf" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 8, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 15, ["Wisdom"] = 12, ["Charisma"] = 10 },
            BackgroundIncreases = new Dictionary<string, int> { ["Intelligence"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:elf:keen-senses", Ids = new[] { "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "draconic", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 7,
            Cantrips = new[] { "fire-bolt", "light", "mage-hand" },
            PreparedSpells = new[] { "magic-missile", "shield", "mage-armor", "detect-magic" },
            Spellbook = new[] { "magic-missile", "shield", "mage-armor", "detect-magic", "find-familiar", "sleep" },
        }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Elara", "NeutralGood");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest { PlayerId = profile.PlayerId, DisplayName = profile.DisplayName, Settings = new LobbySettingsMessage { Name = "Mage Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" } }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, TargetPlayerId = profile.PlayerId, CharacterId = created.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, ActivePartyCharacterIds = new[] { created.CharacterId } }));

        // Verify GetCharacterDetailResponse exposes CastableSpells and SpellSlots
        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.Contains(detail.CastableSpells, s => s.SpellId == "magic-missile");
        Assert.Equal(2, detail.SpellSlots[1]);

        // Set up an active combat where Elara is current actor with a Potion of Healing and 2 HP
        var session = runtime.Sessions.Values.Single();
        var wiz = session.State.Characters.Values.Single();
        var invWithFreeHand = wiz.Inventory;
        var offhand = invWithFreeHand.Equipped.FirstOrDefault(e => e.Slot == EquipmentSlot.OffHand);
        if (offhand is not null)
        {
            invWithFreeHand = InventoryRules.Unequip(invWithFreeHand, offhand.EntryId);
        }

        var invWithPotion = InventoryRules.AddItem(invWithFreeHand, runtime.Content.Items, "potion-of-healing", 1).Inventory;
        var injuredWiz = wiz with { CurrentHp = 2, IsDead = false, Inventory = invWithPotion };
        var preCombatState = session.State with
        {
            Characters = new Dictionary<Guid, Character> { [injuredWiz.Id] = injuredWiz },
        };
        var combatStart = CombatRules.StartCombat(preCombatState, runtime.Content, new[] { new MonsterSpawn("goblin-warrior", new GridPosition(2, 0), HpOverride: 50) });
        var combat = combatStart.Combat;
        var wizIndex = Array.IndexOf(combat.InitiativeOrder.ToArray(), injuredWiz.Id);
        combat = combat with
        {
            CurrentTurnIndex = wizIndex,
            Allowances = new Dictionary<Guid, CombatantAllowances>(combat.Allowances)
            {
                [injuredWiz.Id] = CombatantAllowances.ForTurn(30),
            },
        };
        var goblinId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        session.SetState(preCombatState with { ActiveCombat = combat }, markDirty: false);

        // 1. Drink Potion of Healing (Bonus Action)
        var usedPotion = Assert.IsType<GameActionResponse>(await client.SendAsync(new UseItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            ItemId = "potion-of-healing",
        }));
        Assert.True(usedPotion.Success, usedPotion.Message);
        Assert.True(usedPotion.Snapshot.ActiveParty[0].CurrentHp > 2);
        Assert.Equal(0, usedPotion.Snapshot.Combat!.Combatants.Single(c => c.Id == injuredWiz.Id).BonusActions);

        // 2. Cast Magic Missile (Action) at the goblin
        var castResult = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatCastSpellRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            SpellId = "magic-missile",
            TargetId = goblinId,
        }));
        Assert.True(castResult.Success, castResult.Message);
        Assert.True(castResult.Snapshot.Combat!.Combatants.Single(c => c.Id == goblinId).Hp < 50);

        var detailAfter = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.Equal(1, detailAfter.SpellSlots[1]);
    }

    [Fact]
    public async Task CoopServerPush_BroadcastsChatLobbyStartAndInGameActionsToOtherClients()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-push"),
            Path.Combine(this.tempDirectory, "profiles-push.db"),
            rng: RngState.Create(99));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();

        await using var hostClient = TestClient.Create();
        await using var guestClient = TestClient.Create();
        await hostClient.ConnectAsync("127.0.0.1", port);
        await guestClient.ConnectAsync("127.0.0.1", port);

        var host = Assert.IsType<CreateProfileResponse>(await hostClient.SendAsync(new CreateProfileRequest { Username = "PushHost", Password = "secret" }));
        var guest = Assert.IsType<CreateProfileResponse>(await guestClient.SendAsync(new CreateProfileRequest { Username = "PushGuest", Password = "secret" }));

        static async Task<CharacterCreatedMessage> CreateFighterOverTcpAsync(GameServerClient c, Guid playerId, string name)
        {
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationStartRequest { PlayerId = playerId }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 1, Id = "fighter" }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 4, Id = "soldier" }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 3, Id = "human" }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest
            {
                PlayerId = playerId,
                Kind = 5,
                AbilityScoreMethod = 0,
                AbilityScores = new Dictionary<string, int> { ["Strength"] = 15, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 12, ["Wisdom"] = 10, ["Charisma"] = 8 },
                BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
            }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
            Assert.IsType<CreationStepResponse>(await c.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
            return await c.CompleteCreationAsync(playerId, name, "Neutral");
        }

        var hostChar = await CreateFighterOverTcpAsync(hostClient, host.PlayerId, "HostHero");
        var guestChar = await CreateFighterOverTcpAsync(guestClient, guest.PlayerId, "GuestHero");

        var createdLobby = Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = host.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Push Coop", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower", Visibility = 0, MaxPlayers = 4 },
        }));
        var lobbyId = createdLobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            DisplayName = guest.DisplayName,
            JoinCode = createdLobby.Lobby.JoinCode,
        }));

        // 1. Host sends lobby chat -> Guest receives pushed LobbyStateUpdatedEvent with RecentChat
        Assert.IsType<LobbyChatMessageEvent>(await hostClient.SendAsync(new LobbyChatRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            Channel = 0,
            Text = "Ready to roll?",
        }));

        LobbyStateUpdatedEvent? pushedChat = null;
        for (var i = 0; i < 40 && pushedChat is null; i++)
        {
            while (guestClient.TryDequeuePush(out var msg))
            {
                if (msg is LobbyStateUpdatedEvent ev && ev.Lobby.RecentChat.Any(c => c.Text == "Ready to roll?"))
                {
                    pushedChat = ev;
                }
            }

            if (pushedChat is null)
            {
                await Task.Delay(25);
            }
        }

        Assert.NotNull(pushedChat);

        // Stage characters and ready up
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, TargetPlayerId = host.PlayerId, CharacterId = hostChar.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, TargetPlayerId = guest.PlayerId, CharacterId = guestChar.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));

        // 2. Host starts game -> Guest receives pushed LobbyStartedEvent
        var started = Assert.IsType<LobbyStartedEvent>(await hostClient.SendAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { hostChar.CharacterId, guestChar.CharacterId },
        }));

        LobbyStartedEvent? pushedStart = null;
        for (var i = 0; i < 40 && pushedStart is null; i++)
        {
            while (guestClient.TryDequeuePush(out var msg))
            {
                if (msg is LobbyStartedEvent ev && ev.GameId == started.GameId)
                {
                    pushedStart = ev;
                }
            }

            if (pushedStart is null)
            {
                await Task.Delay(25);
            }
        }

        Assert.NotNull(pushedStart);

        // 3. Active player performs a combat action -> other client immediately receives pushed GameSnapshotResponse
        var session = runtime.Sessions.Values.Single();
        var currentActorId = session.State.ActiveCombat!.CurrentActorId;
        var hostIsActive = currentActorId is { } actorGuid &&
            session.State.Characters.TryGetValue(actorGuid, out var activeCharacter) &&
            activeCharacter.OwnerId == host.PlayerId;
        var activeClient = hostIsActive ? hostClient : guestClient;
        var activePlayerId = hostIsActive ? host.PlayerId : guest.PlayerId;
        var observerClient = hostIsActive ? guestClient : hostClient;

        var dodge = Assert.IsType<GameActionResponse>(await activeClient.SendAsync(new CombatSpecialActionRequest
        {
            PlayerId = activePlayerId,
            GameId = started.GameId,
            Action = "dodge",
        }));
        Assert.True(dodge.Success, dodge.Message);

        GameSnapshotResponse? pushedSnapshot = null;
        for (var i = 0; i < 40 && pushedSnapshot is null; i++)
        {
            while (observerClient.TryDequeuePush(out var msg))
            {
                if (msg is GameSnapshotResponse snap && snap.GameId == started.GameId && snap.RecentLog.Any(l => l.Contains("Dodge", StringComparison.OrdinalIgnoreCase)))
                {
                    pushedSnapshot = snap;
                }
            }

            if (pushedSnapshot is null)
            {
                await Task.Delay(25);
            }
        }

        Assert.NotNull(pushedSnapshot);
    }

    [Fact]
    public async Task CombatVictory_AwardsXpAndLoot_PickupAndLevelUpWorkOverTcp()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-loot"),
            Path.Combine(this.tempDirectory, "profiles-loot.db"),
            rng: RngState.Create(123));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "LootHero", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "human" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 15, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 12, ["Wisdom"] = 10, ["Charisma"] = 8 },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Conan", "ChaoticGood");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest { PlayerId = profile.PlayerId, DisplayName = profile.DisplayName, Settings = new LobbySettingsMessage { Name = "Loot Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" } }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, TargetPlayerId = profile.PlayerId, CharacterId = created.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, ActivePartyCharacterIds = new[] { created.CharacterId } }));

        // Weakening the goblin to 1 HP & adjacent so one attack ends combat and triggers XP + loot
        var session = runtime.Sessions.Values.Single();
        var combat = session.State.ActiveCombat!;
        var pc = combat.Combatants.Values.Single(c => c.IsPlayerCharacter);
        var goblin = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter);
        var updatedCombatants = new Dictionary<Guid, CombatantState>(combat.Combatants)
        {
            [goblin.Id] = goblin with { Hp = 1, ArmorClass = 5, Position = new GridPosition(pc.Position.X + 1, pc.Position.Y) },
        };
        var pcIndex = combat.InitiativeOrder.ToList().IndexOf(pc.Id);
        session.SetState(
            session.State with
            {
                ActiveCombat = combat with { Combatants = updatedCombatants, CurrentTurnIndex = pcIndex },
            },
            markDirty: false);

        var attack = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatAttackRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            TargetId = goblin.Id,
        }));
        Assert.True(attack.Success, attack.Message);
        Assert.False(attack.Snapshot.InCombat);
        Assert.True(attack.Snapshot.ActiveParty[0].ExperiencePoints > 0);
        Assert.NotEmpty(attack.Snapshot.Loot);

        // Pick up the dropped loot
        var drop = attack.Snapshot.Loot[0];
        var pickup = Assert.IsType<GameActionResponse>(await client.SendAsync(new PickupLootRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            LootId = drop.LootId,
        }));
        Assert.True(pickup.Success, pickup.Message);
        Assert.Empty(pickup.Snapshot.Loot);

        // Award enough XP to reach Level 2 (300 XP) and level up over TCP
        var hero = session.State.Characters[pc.Id];
        var boosted = ProgressionRules.AwardExperience(hero.Progression, 300).Progression;
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters) { [pc.Id] = hero with { Progression = boosted } },
            },
            markDirty: false);

        var detailBeforeLevelUp = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            CharacterId = pc.Id,
        }));
        Assert.True(detailBeforeLevelUp.ExperiencePoints >= 300);
        Assert.Equal(300, detailBeforeLevelUp.NextLevelXp);
        Assert.True(detailBeforeLevelUp.PendingLevelUps >= 1);

        var levelUp = Assert.IsType<GameActionResponse>(await client.SendAsync(new LevelUpCharacterRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = new LevelUpSelectionMessage { HitPointGainMode = 0 },
        }));
        Assert.True(levelUp.Success, levelUp.Message);
        Assert.Equal(2, levelUp.Snapshot.ActiveParty[0].Level);
        Assert.True(levelUp.Snapshot.ActiveParty[0].MaxHp > created.MaxHp);
        Assert.Contains("Level 2", levelUp.Message);

        var detailAfterLevelUp = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            CharacterId = pc.Id,
        }));
        Assert.Equal(2, detailAfterLevelUp.Level);
        Assert.Equal(900, detailAfterLevelUp.NextLevelXp);
        Assert.Equal(0, detailAfterLevelUp.PendingLevelUps);
    }

    [Fact]
    public async Task StarterVillage_FullGameplayLoop_DialogueQuestMerchantTravelFactionsAndSave()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-village"),
            Path.Combine(this.tempDirectory, "profiles-village.db"),
            rng: RngState.Create(55));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "villager", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "human" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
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
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Bram", "LawfulGood");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Villager",
            Settings = TuiApplication.CreateSoloLobbySettings("Villager", "watchtower-frontier"),
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, TargetPlayerId = profile.PlayerId, CharacterId = created.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId }));

        // 1. Starts in Watchtower Village with NPCs, Merchants, Exit, and the auto-tracked tutorial quest
        var snap = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.Equal("watchtower-village", snap.SceneId);
        Assert.True(snap.IsTutorialCampaign);
        Assert.NotNull(snap.TrackedQuest);
        Assert.Equal("watchtower-tutorial", snap.TrackedQuest!.QuestId);
        Assert.Equal("Meet Captain Bren", snap.TrackedQuest.StageName);
        Assert.Contains(snap.Npcs, n => n.NpcId == "captain-bren");
        Assert.Contains(snap.Merchants, m => m.MerchantId == "watchtower-quartermaster");
        Assert.Contains(snap.Exits, e => e.TargetSceneId == "collapsed-watchtower");
        var initialJournal = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        var initialTutorial = Assert.Single(initialJournal.Quests, q => q.QuestId == "watchtower-tutorial");
        Assert.Equal("Active", initialTutorial.Status);
        Assert.True(initialTutorial.IsTracked);
        Assert.Equal("Meet Captain Bren", initialTutorial.StageName);

        // 1b. Verify adjacency enforcement & NPC collision
        var tooFarTalk = Assert.IsType<LobbyErrorEvent>(await client.SendAsync(new StartDialogueRequest { PlayerId = profile.PlayerId, GameId = started.GameId, NpcId = "captain-bren" }));
        Assert.Equal("too_far", tooFarTalk.Code);
        var tooFarShop = Assert.IsType<LobbyErrorEvent>(await client.SendAsync(new GetMerchantInventoryRequest { PlayerId = profile.PlayerId, GameId = started.GameId, MerchantId = "watchtower-quartermaster" }));
        Assert.Equal("too_far", tooFarShop.Code);

        // Position player adjacent to Captain Bren (2,2,0) & Quartermaster (3,2,0) at (2,3,0)
        var villageSession = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var villagePcId = villageSession.State.Party.Active[0].CharacterId;
        villageSession.SetState(
            villageSession.State with
            {
                Exploration = villageSession.State.Exploration! with
                {
                    Positions = new Dictionary<Guid, GridPosition> { [villagePcId] = new GridPosition(2, 3, 0) },
                },
            },
            markDirty: false);

        // Walking directly onto Captain Bren's tile (2,2,0) is blocked by NPC collision
        var blockedMove = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationMoveRequest { PlayerId = profile.PlayerId, GameId = started.GameId, Dx = 0, Dy = -1 }));
        Assert.False(blockedMove.Success);
        Assert.Contains("Captain Bren", blockedMove.Message);

        // 2. Talk to Captain Bren & accept quest (now adjacent!)
        var dlg1 = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new StartDialogueRequest { PlayerId = profile.PlayerId, GameId = started.GameId, NpcId = "captain-bren" }));
        Assert.Contains(dlg1.Choices, c => c.ChoiceId == "ask-situation" && c.Available);
        var dlg2 = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new ChooseDialogueOptionRequest { PlayerId = profile.PlayerId, GameId = started.GameId, DialogueId = dlg1.DialogueId, ChoiceId = "ask-situation" }));
        var dlg3 = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new ChooseDialogueOptionRequest { PlayerId = profile.PlayerId, GameId = started.GameId, DialogueId = dlg2.DialogueId, ChoiceId = "accept-standard" }));
        Assert.Contains(dlg3.Feedback, f => f.Contains("Clear the Collapsed Watchtower", StringComparison.OrdinalIgnoreCase));

        // 3. Quest Journal shows active job quest and tutorial advanced to village preparation
        var journal = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        var quest = Assert.Single(journal.Quests, q => q.QuestId == "clear-the-watchtower");
        Assert.Equal("Active", quest.Status);
        var tutorialPrepared = Assert.Single(journal.Quests, q => q.QuestId == "watchtower-tutorial");
        Assert.Equal("Prepare in the Village", tutorialPrepared.StageName);

        // 4. Merchant inventory & buy item (also records the optional tutorial Quartermaster visit)
        var shop = Assert.IsType<MerchantInventoryResponse>(await client.SendAsync(new GetMerchantInventoryRequest { PlayerId = profile.PlayerId, GameId = started.GameId, MerchantId = "watchtower-quartermaster" }));
        Assert.Contains(shop.Stock, s => s.ItemId == "torch");
        var buy = Assert.IsType<GameActionResponse>(await client.SendAsync(new MerchantTradeRequest { PlayerId = profile.PlayerId, GameId = started.GameId, MerchantId = "watchtower-quartermaster", Action = "buy", TargetId = "torch", Quantity = 1 }));
        Assert.True(buy.Success, buy.Message);
        var journalAfterShop = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        var tutorialShop = Assert.Single(journalAfterShop.Quests, q => q.QuestId == "watchtower-tutorial");
        Assert.Equal(1, tutorialShop.Objectives.Single(o => o.ObjectiveId == "visit-quartermaster").CurrentCount);

        // 5. Factions & Law status
        var factions = Assert.IsType<FactionsAndBountyResponse>(await client.SendAsync(new GetFactionsAndBountyRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.Contains(factions.Factions, f => f.FactionId == "watch-guard");
        Assert.Contains(factions.Jurisdictions, j => j.JurisdictionId == "watchtower-frontier");

        // 6. Save Game manually
        var saved = Assert.IsType<SaveCompletedEvent>(await client.SendAsync(new SaveGameRequest { PlayerId = profile.PlayerId, GameId = started.GameId, SaveId = "village-e2e", DisplayName = "Village E2E" }));
        Assert.Equal("village-e2e", saved.SaveId);

        // 7. Travel through North Gate to Collapsed Watchtower -> combat with Goblin Warrior
        var travel = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationTravelRequest { PlayerId = profile.PlayerId, GameId = started.GameId, TargetSceneId = "collapsed-watchtower" }));
        Assert.True(travel.Success, travel.Message);
        Assert.Equal("collapsed-watchtower", travel.Snapshot.SceneId);
        Assert.True(travel.Snapshot.InCombat);
        var journalAfterTravel = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        var tutorialTravel = Assert.Single(journalAfterTravel.Quests, q => q.QuestId == "watchtower-tutorial");
        Assert.Equal("Clear the Collapsed Watchtower", tutorialTravel.StageName);

        // Weaken the Goblin Warrior to 1 HP adjacent so one attack defeats it and advances the quest
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var combat = session.State.ActiveCombat!;
        var pc = combat.Combatants.Values.Single(c => c.IsPlayerCharacter);
        var goblin = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter);
        Assert.StartsWith("goblin", goblin.MonsterId);
        var updatedCombatants = new Dictionary<Guid, CombatantState>(combat.Combatants)
        {
            [goblin.Id] = goblin with { Hp = 1, ArmorClass = 5, Position = new GridPosition(pc.Position.X + 1, pc.Position.Y) },
        };
        session.SetState(
            session.State with
            {
                ActiveCombat = combat with { Combatants = updatedCombatants, CurrentTurnIndex = combat.InitiativeOrder.ToList().IndexOf(pc.Id) },
            },
            markDirty: false);

        var kill = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatAttackRequest { PlayerId = profile.PlayerId, GameId = started.GameId, TargetId = goblin.Id }));
        Assert.True(kill.Success, kill.Message);
        Assert.False(kill.Snapshot.InCombat);

        // 8. Search Collapsed Watchtower to recover the optional Garrison Ledger
        var search = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationSearchRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.Contains("Garrison Ledger", search.Message, StringComparison.OrdinalIgnoreCase);

        // 9. Quest journal shows stage advanced to Report to Captain Bren (both job quest and tutorial)
        var journalMid = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        var qMid = Assert.Single(journalMid.Quests, q => q.QuestId == "clear-the-watchtower");
        Assert.Equal("Report to Captain Bren", qMid.StageName);
        var tutorialMid = Assert.Single(journalMid.Quests, q => q.QuestId == "watchtower-tutorial");
        Assert.Equal("Report to Captain Bren", tutorialMid.StageName);
        Assert.Equal(0, tutorialMid.Objectives.Single(o => o.ObjectiveId == "report-victory").CurrentCount);

        // 10. Return to Watchtower Village, move adjacent to Captain Bren, and turn in quest
        var ret = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationTravelRequest { PlayerId = profile.PlayerId, GameId = started.GameId, TargetSceneId = "watchtower-village" }));
        Assert.Equal("watchtower-village", ret.Snapshot.SceneId);
        villageSession.SetState(
            villageSession.State with
            {
                Exploration = villageSession.State.Exploration! with
                {
                    Positions = new Dictionary<Guid, GridPosition> { [villagePcId] = new GridPosition(2, 3, 0) },
                },
            },
            markDirty: false);
        var turnIn1 = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new StartDialogueRequest { PlayerId = profile.PlayerId, GameId = started.GameId, NpcId = "captain-bren" }));
        Assert.Contains(turnIn1.Choices, c => c.ChoiceId == "report-victory" && c.Available);
        var turnIn2 = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new ChooseDialogueOptionRequest { PlayerId = profile.PlayerId, GameId = started.GameId, DialogueId = turnIn1.DialogueId, ChoiceId = "report-victory" }));
        Assert.True(turnIn2.Ended);
        Assert.Contains("1 raiders", turnIn2.Text);

        var journalDone = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        var qDone = Assert.Single(journalDone.Quests, q => q.QuestId == "clear-the-watchtower");
        Assert.Equal("Completed", qDone.Status);
        var tutorialDone = Assert.Single(journalDone.Quests, q => q.QuestId == "watchtower-tutorial");
        Assert.Equal("Completed", tutorialDone.Status);
        Assert.Equal("Tutorial Complete", tutorialDone.StageName);
        Assert.Null(journalDone.TrackedQuestId);
        Assert.Null(journalDone.Snapshot!.TrackedQuest);
        Assert.True(journalDone.Snapshot.IsTutorialCampaign);
        var doneSnapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest { PlayerId = profile.PlayerId, GameId = started.GameId }));
        Assert.True(doneSnapshot.IsTutorialCampaign);

        await server.StopAsync();
    }

    private static string FindContentRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "Content");
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}

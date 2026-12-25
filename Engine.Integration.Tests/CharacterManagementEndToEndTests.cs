namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class CharacterManagementEndToEndTests : IDisposable
{
    private readonly string tempDirectory;

    public CharacterManagementEndToEndTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-management-e2e-" + Guid.NewGuid().ToString("N"));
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
    public async Task CoopLongRest_PostRestPreparationWindowWorksForBothPlayersAndPushesManagementSnapshots()
    {
        var runtime = this.CreateRuntime("saves-coop");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var hostClient = new GameServerClient();
        await using var guestClient = new GameServerClient();
        await hostClient.ConnectAsync("127.0.0.1", port);
        await guestClient.ConnectAsync("127.0.0.1", port);

        var host = Assert.IsType<CreateProfileResponse>(await hostClient.SendAsync(new CreateProfileRequest { Username = "coop-host", Password = "secret" }));
        var guest = Assert.IsType<CreateProfileResponse>(await guestClient.SendAsync(new CreateProfileRequest { Username = "coop-guest", Password = "secret" }));
        var hostChar = await CreateWizardOverTcpAsync(hostClient, host.PlayerId, "HostWizard");
        var guestChar = await CreateWizardOverTcpAsync(guestClient, guest.PlayerId, "GuestWizard");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = host.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Prep Co-op", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village", Visibility = 0, MaxPlayers = 4 },
        }));
        var lobbyId = lobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            DisplayName = guest.DisplayName,
            JoinCode = lobby.Lobby.JoinCode,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, TargetPlayerId = host.PlayerId, CharacterId = hostChar.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, TargetPlayerId = guest.PlayerId, CharacterId = guestChar.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await hostClient.SendAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { hostChar.CharacterId, guestChar.CharacterId },
        }));

        var hostRest = Assert.IsType<GameActionResponse>(await hostClient.SendAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
            RestKind = (int)RestKind.LongRest,
        }));
        Assert.True(hostRest.Success, hostRest.Message);
        var pendingRest = Assert.IsType<GamePendingSharedTimeActionMessage>(hostRest.Snapshot.PendingSharedTimeAction);
        Assert.Equal("long_rest", pendingRest.Kind);
        Assert.Equal(2, pendingRest.EligibleCount);
        Assert.Equal(1, pendingRest.YesVotes);
        Assert.Equal(0, hostRest.Snapshot.ElapsedSeconds);

        var approvedRest = Assert.IsType<GameActionResponse>(await guestClient.SendAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = started.GameId,
            ActionId = pendingRest.ActionId,
            Approve = true,
        }));
        Assert.True(approvedRest.Success, approvedRest.Message);
        Assert.Null(approvedRest.Snapshot.PendingSharedTimeAction);
        Assert.Equal(8 * 3600, approvedRest.Snapshot.ElapsedSeconds);

        var hostDetail = Assert.IsType<GameCharacterDetailResponse>(await hostClient.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
        }));
        var guestDetail = Assert.IsType<GameCharacterDetailResponse>(await guestClient.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = guest.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(hostDetail.CanPrepareSpells);
        Assert.True(guestDetail.CanPrepareSpells);

        var hostPrepared = Assert.IsType<GameCharacterManagementResponse>(await hostClient.SendAsync(new PrepareSpellsRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
            PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
        }));
        Assert.True(hostPrepared.Success, hostPrepared.Message);
        Assert.False(hostPrepared.Detail.CanPrepareSpells);
        Assert.Contains("Color Spray", hostPrepared.Detail.PreparedSpells);

        GameSnapshotResponse? guestPush = null;
        for (var i = 0; i < 40 && guestPush is null; i++)
        {
            while (guestClient.TryDequeuePush(out var message))
            {
                if (message is GameSnapshotResponse snapshot && snapshot.GameId == started.GameId && snapshot.RecentLog.Any(line => line.Contains("updated prepared spells", StringComparison.OrdinalIgnoreCase)))
                {
                    guestPush = snapshot;
                }
            }

            if (guestPush is null)
            {
                await Task.Delay(25);
            }
        }

        Assert.NotNull(guestPush);

        var guestPrepared = Assert.IsType<GameCharacterManagementResponse>(await guestClient.SendAsync(new PrepareSpellsRequest
        {
            PlayerId = guest.PlayerId,
            GameId = started.GameId,
            PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
        }));
        Assert.True(guestPrepared.Success, guestPrepared.Message);
        Assert.False(guestPrepared.Detail.CanPrepareSpells);
        Assert.Contains("Color Spray", guestPrepared.Detail.PreparedSpells);
    }

    [Fact]
    public async Task TcpWizard_AttunementDropPickupAndStatusSurfacesWorkThroughRealPlayerPath()
    {
        var runtime = this.CreateRuntime("saves-management");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "ManagementHero", Password = "secret" }));
        var created = await CreateWizardOverTcpAsync(client, profile.PlayerId, "Mira");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Management Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village" },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, TargetPlayerId = profile.PlayerId, CharacterId = created.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest { PlayerId = profile.PlayerId, LobbyId = lobby.Lobby.LobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { created.CharacterId },
        }));
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var content = await runtime.ContentLoader.LoadAsync();
        var characterId = session.State.Party.Active[0].CharacterId;
        var state = session.State;
        var character = state.Characters[characterId];
        var inventory = InventoryRules.AddItem(character.Inventory, content.Items, "ring-of-protection").Inventory;
        inventory = InventoryRules.Equip(inventory, content.Items, "ring-of-protection#1", EquipmentSlot.Ring1);
        character = character with
        {
            Inventory = inventory,
            Exhaustion = 1,
            TemporaryHp = 3,
            ActiveEffects = new[]
            {
                new ActiveEffect
                {
                    Id = "prone",
                    SourceId = "combat",
                    ConditionId = "prone",
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.Rounds, 2, DurationBoundary.EndOfTurn),
                },
            },
            Spellcasting = character.Spellcasting with
            {
                ActiveConcentrationSpellId = "detect-magic",
                ActiveConcentrationDuration = new EffectDuration(Engine.Core.Domain.DurationType.Minutes, 10, DurationBoundary.ExplorationClock, true),
            },
        };
        session.SetState(
            state with
            {
                Characters = new Dictionary<Guid, Character>(state.Characters) { [characterId] = character },
            },
            markDirty: false);

        var before = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(1, before.Exhaustion);
        Assert.Equal(3, before.TemporaryHp);
        Assert.Equal("Detect Magic", before.ConcentrationSpellName);
        var prone = Assert.Single(before.ActiveEffects);
        Assert.Equal("Prone", prone.Name);
        Assert.Equal("2 rounds", prone.DurationText);
        Assert.Equal("Environment", prone.SourceName);
        var ring = Assert.Single(before.Inventory, item => item.ItemId == "ring-of-protection");
        Assert.True(ring.RequiresAttunement);
        Assert.False(ring.Attuned);
        var armorClassBefore = before.ArmorClass;
        var clockBefore = session.State.Clock.ElapsedSeconds;

        var attuned = Assert.IsType<GameCharacterManagementResponse>(await client.SendAsync(new AttuneInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(attuned.Success, attuned.Message);
        Assert.Equal(clockBefore + 3600, attuned.Snapshot.ElapsedSeconds);
        Assert.Equal(armorClassBefore + 1, attuned.Detail.ArmorClass);
        Assert.Equal(1, attuned.Detail.AttunedCount);

        var dropped = Assert.IsType<GameCharacterManagementResponse>(await client.SendAsync(new DropInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(dropped.Success, dropped.Message);
        Assert.Equal(armorClassBefore, dropped.Detail.ArmorClass);
        var loot = Assert.Single(dropped.Snapshot.Loot, item => item.ItemId == "ring-of-protection");

        var pickup = Assert.IsType<GameActionResponse>(await client.SendAsync(new PickupLootRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            LootId = loot.LootId,
        }));
        Assert.True(pickup.Success, pickup.Message);
        Assert.Empty(pickup.Snapshot.Loot);
        var party = Assert.Single(pickup.Snapshot.ActiveParty);
        Assert.Equal(1, party.Exhaustion);
        Assert.Equal(3, party.TemporaryHp);
        Assert.Equal("Detect Magic", party.ConcentrationSpellName);
        Assert.Contains(party.ActiveEffects, effect => effect.Name == "Prone");
    }

    [Fact]
    public void TuiStatusFormatters_RenderConditionsExhaustionConcentrationAndCombatFlags()
    {
        var party = new GamePartyMemberSnapshotMessage
        {
            CurrentHp = 10,
            MaxHp = 10,
            ActiveEffects = new[] { new GameActiveEffectMessage { Name = "Prone" }, new GameActiveEffectMessage { Name = "Poisoned" } },
            Exhaustion = 2,
            ConcentrationSpellName = "Bless",
        };
        Assert.Equal("Prone, Poisoned, Exh 2, Conc: Bless", TuiApplication.FormatPartyStatusSummary(party));

        var stablePartyMember = new GamePartyMemberSnapshotMessage
        {
            CurrentHp = 0,
            MaxHp = 10,
            IsStable = true,
        };
        Assert.Equal("Stable 0 HP", TuiApplication.FormatPartyStatusSummary(stablePartyMember, inCombat: true));

        var combatant = new GameCombatantSnapshotMessage
        {
            Hp = 0,
            MaxHp = 10,
            ActiveEffects = new[] { new GameActiveEffectMessage { Name = "Grappled" } },
            ConcentrationSpellName = "Shield of Faith",
            Exhaustion = 1,
            TemporaryHp = 5,
            IsStable = true,
            IsDodging = true,
            IsDisengaged = true,
            HasHelpAdvantage = true,
            DeathSaveSuccesses = 1,
            DeathSaveFailures = 2,
        };
        Assert.Equal("Stable 0 HP, Grappled, Conc: Shield of Faith, Exh 1, Temp HP 5, Dodging, Disengaged, Help", TuiApplication.FormatCombatantStatusSummary(combatant));

        var dyingCombatant = new GameCombatantSnapshotMessage
        {
            Hp = 0,
            MaxHp = 10,
            IsStable = false,
            DeathSaveSuccesses = 1,
            DeathSaveFailures = 2,
        };
        Assert.Equal("Dying 1/2", TuiApplication.FormatCombatantStatusSummary(dyingCombatant));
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
            rng: RngState.Create(321));
    }

    private static async Task<CharacterCreatedMessage> CreateWizardOverTcpAsync(GameServerClient client, Guid playerId, string name)
    {
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = playerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 1, Id = "wizard" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 2, Ids = new[] { "arcana", "history" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 3, Id = "human" }));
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
            PlayerId = playerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = scores,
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
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 7,
            Cantrips = new[] { "acid-splash", "chill-touch", "dancing-lights" },
            PreparedSpells = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
            Spellbook = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" },
            Invocations = Array.Empty<string>(),
        }));
        return await client.CompleteCreationAsync(playerId, name, "LawfulGood");
    }
}

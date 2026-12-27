namespace Engine.Integration.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class SessionAuthorityEndToEndTests : IDisposable
{
    private readonly string tempDirectory;

    public SessionAuthorityEndToEndTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-authority-e2e-" + Guid.NewGuid().ToString("N"));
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
    public async Task TcpMultiProfile_EnforcesOwnershipSpectatorReadOnlyAndPartyVoting()
    {
        var runtime = this.CreateRuntime("saves-authority");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var hostClient = TestClient.Create();
        await using var guestClient = TestClient.Create();
        await using var spectatorClient = TestClient.Create();
        await hostClient.ConnectAsync("127.0.0.1", port);
        await guestClient.ConnectAsync("127.0.0.1", port);
        await spectatorClient.ConnectAsync("127.0.0.1", port);

        var host = Assert.IsType<CreateProfileResponse>(await hostClient.SendAsync(new CreateProfileRequest { Username = "auth-host", Password = "secret" }));
        var guest = Assert.IsType<CreateProfileResponse>(await guestClient.SendAsync(new CreateProfileRequest { Username = "auth-guest", Password = "secret" }));
        var spectator = Assert.IsType<CreateProfileResponse>(await spectatorClient.SendAsync(new CreateProfileRequest { Username = "auth-spectator", Password = "secret" }));
        var hostVault = await CreateWizardOverTcpAsync(hostClient, host.PlayerId, "HostWizard");
        var guestVault = await CreateWizardOverTcpAsync(guestClient, guest.PlayerId, "GuestWizard");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = host.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Authority Co-op", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village", Visibility = 0, MaxPlayers = 4 },
        }));
        var lobbyId = lobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            DisplayName = guest.DisplayName,
            JoinCode = lobby.Lobby.JoinCode,
            Role = 0,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await spectatorClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = spectator.PlayerId,
            DisplayName = spectator.DisplayName,
            JoinCode = lobby.Lobby.JoinCode,
            Role = 1,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, TargetPlayerId = host.PlayerId, CharacterId = hostVault.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, TargetPlayerId = guest.PlayerId, CharacterId = guestVault.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await hostClient.SendAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { hostVault.CharacterId, guestVault.CharacterId },
        }));
        var gameId = started.GameId;

        var spectatorSnapshot = Assert.IsType<GameSnapshotResponse>(await spectatorClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal(2, spectatorSnapshot.ActiveParty.Length);
        var spectatorMove = Assert.IsType<LobbyErrorEvent>(await spectatorClient.SendAsync(new ExplorationMoveRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
            Dx = 1,
        }));
        Assert.Equal("not_a_player", spectatorMove.Code);

        var hostCharacterId = spectatorSnapshot.ActiveParty.Single(member => member.OwnerId == host.PlayerId).CharacterId;
        var proposal = Assert.IsType<GameActionResponse>(await hostClient.SendAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = hostCharacterId,
                    PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
                },
            },
        }));
        Assert.True(proposal.Success, proposal.Message);
        var pending = Assert.IsType<GamePendingSharedTimeActionMessage>(proposal.Snapshot.PendingSharedTimeAction);
        Assert.Equal(2, pending.EligibleCount);
        var hostView = TuiApplication.FormatPendingSharedTimeAction(pending, host.PlayerId, DateTime.UtcNow, includeControls: true);
        Assert.Contains("[C] Cancel", hostView);
        var guestView = TuiApplication.FormatPendingSharedTimeAction(pending, guest.PlayerId, DateTime.UtcNow, includeControls: true);
        Assert.Contains("1/2 yes", guestView);
        Assert.Contains("approved", guestView);
        Assert.Contains("waiting", guestView);
        Assert.Contains("[Y] Approve", guestView);
        Assert.Contains("[N] Reject", guestView);
        Assert.DoesNotContain("[C] Cancel", guestView);
        var observerView = TuiApplication.FormatPendingSharedTimeAction(pending, guest.PlayerId, DateTime.UtcNow, includeControls: false);
        Assert.DoesNotContain("[Y]", observerView);
        Assert.Contains("approved", observerView);

        var blockedMove = Assert.IsType<LobbyErrorEvent>(await guestClient.SendAsync(new ExplorationMoveRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
            Dx = 1,
        }));
        Assert.Equal("shared_time_pending", blockedMove.Code);
        var spectatorPending = Assert.IsType<GameSnapshotResponse>(await spectatorClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
        }));
        Assert.NotNull(spectatorPending.PendingSharedTimeAction);

        var approved = Assert.IsType<GameActionResponse>(await guestClient.SendAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
            ActionId = pending.ActionId,
            Approve = true,
        }));
        Assert.True(approved.Success, approved.Message);
        Assert.Null(approved.Snapshot.PendingSharedTimeAction);
        Assert.Equal(8 * 3600, approved.Snapshot.ElapsedSeconds);

        var hostPush = await WaitForSnapshotPushAsync(hostClient, gameId, snapshot => snapshot.PendingSharedTimeAction is null && snapshot.ElapsedSeconds == 8 * 3600);
        Assert.NotNull(hostPush);
        Assert.Contains(hostPush!.RecentLog, line => line.Contains("Long Rest (8h) completed", StringComparison.OrdinalIgnoreCase));
        var spectatorPush = await WaitForSnapshotPushAsync(spectatorClient, gameId, snapshot => snapshot.PendingSharedTimeAction is null && snapshot.ElapsedSeconds == 8 * 3600);
        Assert.NotNull(spectatorPush);

        var saved = Assert.IsType<SaveCompletedEvent>(await hostClient.SendAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
            SaveId = "tcp-owned-slot",
            DisplayName = "TCP Owned",
        }));
        Assert.Equal("tcp-owned-slot", saved.SaveId);
        var guestSaves = Assert.IsType<SaveListResponse>(await guestClient.SendAsync(new ListSavesRequest { PlayerId = guest.PlayerId }));
        Assert.Empty(guestSaves.Saves);
        var guestLoad = Assert.IsType<SaveFailedEvent>(await guestClient.SendAsync(new LoadGameRequest
        {
            PlayerId = guest.PlayerId,
            SaveId = "tcp-owned-slot",
        }));
        Assert.Equal("not_owner", guestLoad.Code);
        var guestDelete = Assert.IsType<SaveFailedEvent>(await guestClient.SendAsync(new DeleteSaveRequest
        {
            PlayerId = guest.PlayerId,
            SaveId = "tcp-owned-slot",
        }));
        Assert.Equal("not_owner", guestDelete.Code);
        var guestSave = Assert.IsType<SaveFailedEvent>(await guestClient.SendAsync(new SaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
            SaveId = "tcp-owned-slot",
        }));
        Assert.Equal("not_host", guestSave.Code);
        var hostCurrentSave = Assert.IsType<SaveCompletedEvent>(await hostClient.SendAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
        }));
        var hostInUseLoad = Assert.IsType<SaveFailedEvent>(await hostClient.SendAsync(new LoadGameRequest
        {
            PlayerId = host.PlayerId,
            SaveId = hostCurrentSave.SaveId,
        }));
        Assert.Equal("save_in_use", hostInUseLoad.Code);

        var spectatorLeave = Assert.IsType<LeaveGameResponse>(await spectatorClient.SendAsync(new LeaveGameRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
        }));
        Assert.False(spectatorLeave.SessionEnded);
        var guestLeave = Assert.IsType<LeaveGameResponse>(await guestClient.SendAsync(new LeaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
        }));
        Assert.False(guestLeave.SessionEnded);
        var hostLeave = Assert.IsType<LeaveGameResponse>(await hostClient.SendAsync(new LeaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
        }));
        Assert.True(hostLeave.SessionEnded);
        Assert.DoesNotContain(runtime.Sessions.Values, session => session.State.GameId == gameId);

        var restored = Assert.IsType<GameRestoredEvent>(await hostClient.SendAsync(new LoadGameRequest
        {
            PlayerId = host.PlayerId,
            SaveId = "tcp-owned-slot",
        }));
        var restoredSnapshot = Assert.IsType<GameSnapshotResponse>(await hostClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Null(restoredSnapshot.PendingSharedTimeAction);
        Assert.Equal(8 * 3600, restoredSnapshot.ElapsedSeconds);
    }

    private static async Task<GameSnapshotResponse?> WaitForSnapshotPushAsync(
        GameServerClient client,
        Guid gameId,
        Func<GameSnapshotResponse, bool> predicate)
    {
        for (var i = 0; i < 60; i++)
        {
            while (client.TryDequeuePush(out var pushed))
            {
                if (pushed is GameSnapshotResponse snapshot && snapshot.GameId == gameId && predicate(snapshot))
                {
                    return snapshot;
                }
            }

            await Task.Delay(25);
        }

        return null;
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

namespace Engine.Integration.Tests;

using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class FailureRecoveryAndInputSafetyTests : IDisposable
{
    private readonly string tempDirectory;

    public FailureRecoveryAndInputSafetyTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-failure-e2e-" + Guid.NewGuid().ToString("N"));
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
    public void InputValidation_AndRecoveryPolicies_RejectMalformedValuesWithoutThrowing()
    {
        Assert.True(TuiInputValidation.TryParseBaseAbilityScores(0, "15,14,13,12,10,8", out var standard, out _));
        Assert.Equal(15, standard["Strength"]);
        Assert.Equal(8, standard["Charisma"]);
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(0, "15,14,13,12,10", out _, out var countError));
        Assert.Contains("six", countError, StringComparison.OrdinalIgnoreCase);
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(0, "abc,def,ghi,jkl,mno,pqr", out _, out var parseError));
        Assert.Contains("whole number", parseError, StringComparison.OrdinalIgnoreCase);
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(0, "15,15,13,12,10,8", out _, out var arrayError));
        Assert.Contains("Standard Array", arrayError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("exactly once", arrayError, StringComparison.OrdinalIgnoreCase);
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(1, "15,15,15,15,8,8", out _, out var budgetError));
        Assert.Contains("27-point", budgetError);
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(1, "7,15,15,8,8,8", out _, out var rangeError));
        Assert.Contains("8 and 15", rangeError);
        Assert.True(TuiInputValidation.TryParseBaseAbilityScores(1, "15,15,15,8,8,8", out var pointBuy, out _));
        Assert.Equal(15, pointBuy["Dexterity"]);

        var allowed = new[] { "Strength", "Dexterity", "Constitution" };
        Assert.True(TuiInputValidation.TryParseBackgroundIncreases("Strength:2,Dexterity:1", allowed, out var plusTwoOne, out _));
        Assert.Equal(2, plusTwoOne["Strength"]);
        Assert.True(TuiInputValidation.TryParseBackgroundIncreases("Strength:1,Dexterity:1,Constitution:1", allowed, out var plusOnes, out _));
        Assert.Equal(3, plusOnes.Count);
        Assert.False(TuiInputValidation.TryParseBackgroundIncreases("Strength:2,Strength:1", allowed, out _, out var duplicateError));
        Assert.Contains("repeated", duplicateError, StringComparison.OrdinalIgnoreCase);
        Assert.False(TuiInputValidation.TryParseBackgroundIncreases("Strength:3", allowed, out _, out var patternError));
        Assert.Contains("+2/+1", patternError);
        Assert.False(TuiInputValidation.TryParseBackgroundIncreases("Strength:x", allowed, out _, out var amountError));
        Assert.Contains("Ability:Amount", amountError);
        Assert.False(TuiInputValidation.TryParseBackgroundIncreases("Strength:-1", allowed, out _, out var negativeError));
        Assert.Contains("non-negative", negativeError);
        Assert.False(TuiInputValidation.TryParseBackgroundIncreases("Wisdom:2", allowed, out _, out var allowedError));
        Assert.Contains("Strength", allowedError);

        Assert.False(TuiInputValidation.TryValidateSaveDisplayName("   ", out _, out var blankNameError));
        Assert.Contains("blank", blankNameError, StringComparison.OrdinalIgnoreCase);
        Assert.False(TuiInputValidation.TryValidateSaveDisplayName(new string('x', 81), out _, out _));
        Assert.True(TuiInputValidation.TryValidateSaveDisplayName("  My Campaign  ", out var normalizedName, out _));
        Assert.Equal("My Campaign", normalizedName);
        var now = new DateTime(2026, 12, 24, 12, 30, 0, DateTimeKind.Utc);
        var slotId = TuiInputValidation.GenerateSaveSlotId("My Campaign! / 2026", now, Guid.Parse("12345678-0000-0000-0000-000000000000"));
        Assert.Matches(new Regex("^[A-Za-z0-9._-]+$"), slotId);
        Assert.StartsWith("my-campaign-2026-20261224-123000-123456", slotId);
        var fallbackSlotId = TuiInputValidation.GenerateSaveSlotId("***", now, Guid.Parse("abcdef12-0000-0000-0000-000000000000"));
        Assert.StartsWith("save-20261224-123000-abcdef", fallbackSlotId);

        Assert.Equal("Longsword (Sap)", TuiApplication.FormatWeaponMasteryOption(new GameWeaponMasteryOptionMessage { ItemId = "longsword", Name = "Longsword", MasteryProperty = "Sap" }));
        Assert.Equal("Mystery Blade", TuiApplication.FormatWeaponMasteryOption(new GameWeaponMasteryOptionMessage { ItemId = "mystery", Name = "Mystery Blade" }));

        Assert.True(TuiRecovery.IsConnectionException(new IOException("closed")));
        Assert.True(TuiRecovery.IsConnectionException(new SocketException()));
        Assert.True(TuiRecovery.IsConnectionException(new TimeoutException()));
        Assert.True(TuiRecovery.IsConnectionException(new ObjectDisposedException("client")));
        Assert.True(TuiRecovery.IsConnectionException(new InvalidOperationException("Client is not connected.")));
        Assert.False(TuiRecovery.IsConnectionException(new InvalidOperationException("invalid choice")));
        Assert.Equal(new[] { "Retry", "Reconnect & Resume", "Return to Main Menu" }, TuiRecovery.BuildRecoveryOptions(timedOut: true, inActiveGame: true));
        Assert.Equal(new[] { "Reconnect & Resume", "Return to Main Menu" }, TuiRecovery.BuildRecoveryOptions(timedOut: false, inActiveGame: true));
        Assert.Equal(new[] { "Reconnect & Resume", "Return to Main Menu" }, TuiRecovery.BuildRecoveryOptions(timedOut: true, inActiveGame: false));
        Assert.Contains("autosaves", TuiRecovery.DescribeConnectionFailure(new IOException("drop"), inActiveGame: true), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("did not respond", TuiRecovery.DescribeConnectionFailure(new TimeoutException(), inActiveGame: true), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RequestTimeout_IsClassifiedAsRecoverableConnectionProblem()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var acceptTask = listener.AcceptTcpClientAsync();
        await using var client = TestClient.Create();
        var connectTask = client.ConnectAsync("127.0.0.1", port);
        using var accepted = await acceptTask;
        using var acceptedStream = accepted.GetStream();
        await HandshakeTestHelpers.ReadHelloAsync(acceptedStream);
        await HandshakeTestHelpers.SendHandshakeAsync(acceptedStream, HandshakeTestHelpers.CreateWelcome());
        await connectTask;
        var exception = await Assert.ThrowsAsync<TimeoutException>(() => client.SendAsync(
            new ListFriendsRequest { PlayerId = Guid.NewGuid() },
            timeout: TimeSpan.FromMilliseconds(100)));
        Assert.True(TuiRecovery.IsConnectionException(exception));
        Assert.Contains("Retry", TuiRecovery.BuildRecoveryOptions(exception is TimeoutException, inActiveGame: true));
    }

    [Fact]
    public async Task Reconnect_RestoresLobbyPresenceAndResumesActiveGameplay_AndProfileSearchFeedsPicker()
    {
        var runtime = this.CreateRuntime("saves-recovery");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var hostClient = TestClient.Create();
        await using var guestClient = TestClient.Create();
        await hostClient.ConnectAsync("127.0.0.1", port);
        await guestClient.ConnectAsync("127.0.0.1", port);

        var host = Assert.IsType<CreateProfileResponse>(await hostClient.SendAsync(new CreateProfileRequest { Username = "recover-host", Password = "secret" }));
        var guest = Assert.IsType<CreateProfileResponse>(await guestClient.SendAsync(new CreateProfileRequest { Username = "recover-guest", Password = "secret" }));

        var search = Assert.IsType<ProfileSearchResponse>(await guestClient.SendAsync(new SearchProfilesRequest
        {
            PlayerId = guest.PlayerId,
            Query = "recover-host",
        }));
        var foundHost = Assert.Single(search.Results);
        Assert.Equal(host.PlayerId, foundHost.PlayerId);
        Assert.Equal(host.FriendTag, foundHost.FriendTag);

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = host.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Recovery Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village", Visibility = 0, MaxPlayers = 4 },
        }));
        var lobbyId = lobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            DisplayName = guest.DisplayName,
            JoinCode = lobby.Lobby.JoinCode,
            Role = 0,
        }));

        hostClient.Disconnect();
        var offlineUpdate = await WaitForLobbyPushAsync(guestClient, lobbyId, state => state.Members.Any(member => member.PlayerId == host.PlayerId && !member.IsOnline));
        Assert.NotNull(offlineUpdate);

        await using var wrongPasswordClient = TestClient.Create();
        var wrongPassword = await TuiRecovery.ReconnectAndAuthenticateAsync(wrongPasswordClient, "127.0.0.1", port, "recover-host", "wrong");
        Assert.True(wrongPassword.Success);
        Assert.False(wrongPassword.Authenticated);
        Assert.False(wrongPassword.ConnectionFailed);
        Assert.Contains("Login failed", wrongPassword.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        await using var reconnectHost = TestClient.Create();
        var reconnect = await TuiRecovery.ReconnectAndAuthenticateAsync(reconnectHost, "127.0.0.1", port, "recover-host", "secret");
        Assert.True(reconnect.Success);
        Assert.True(reconnect.Authenticated);
        Assert.Equal(host.PlayerId, reconnect.PlayerId);
        Assert.Equal(host.DisplayName, reconnect.DisplayName);
        var onlineUpdate = await WaitForLobbyPushAsync(guestClient, lobbyId, state => state.Members.Any(member => member.PlayerId == host.PlayerId && member.IsOnline));
        Assert.NotNull(onlineUpdate);

        var hostVault = await CreateWizardOverTcpAsync(reconnectHost, host.PlayerId, "RecoverHost");
        var guestVault = await CreateWizardOverTcpAsync(guestClient, guest.PlayerId, "RecoverGuest");
        Assert.IsType<LobbyStateUpdatedEvent>(await reconnectHost.SendAsync(new AssignLobbyCharacterRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, TargetPlayerId = host.PlayerId, CharacterId = hostVault.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, TargetPlayerId = guest.PlayerId, CharacterId = guestVault.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await reconnectHost.SendAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await reconnectHost.SendAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { hostVault.CharacterId, guestVault.CharacterId },
        }));

        var initialSnapshot = Assert.IsType<GameSnapshotResponse>(await reconnectHost.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(started.GameId, initialSnapshot.GameId);

        // Simulate a mid-gameplay connection loss while a request is in flight.
        reconnectHost.Disconnect();
        var disconnectException = await Assert.ThrowsAnyAsync<Exception>(() => reconnectHost.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(TuiRecovery.IsConnectionException(disconnectException));

        await using var resumedHost = TestClient.Create();
        var resumed = await TuiRecovery.ReconnectAndAuthenticateAsync(resumedHost, "127.0.0.1", port, "recover-host", "secret");
        Assert.True(resumed.Success);
        Assert.True(resumed.Authenticated);
        Assert.Equal(host.PlayerId, resumed.PlayerId);
        var resumedSnapshot = Assert.IsType<GameSnapshotResponse>(await resumedHost.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(started.GameId, resumedSnapshot.GameId);
        Assert.Equal(2, resumedSnapshot.ActiveParty.Length);

        var partyChat = Assert.IsType<GameChatMessageEvent>(await resumedHost.SendAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
            Channel = GameChatChannel.Party,
            Text = "welcome back",
        }));
        Assert.Equal("welcome back", partyChat.Text);
        var pushedParty = await WaitForChatPushAsync(guestClient, chat => chat.MessageId == partyChat.MessageId);
        Assert.NotNull(pushedParty);
        var guestHistory = Assert.IsType<GameChatHistoryResponse>(await guestClient.SendAsync(new GetGameChatRequest
        {
            PlayerId = guest.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(guestHistory.Messages, chat => chat.MessageId == partyChat.MessageId);

        var whisper = Assert.IsType<GameChatMessageEvent>(await resumedHost.SendAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
            Channel = GameChatChannel.Whisper,
            RecipientName = guest.DisplayName,
            Text = "private",
        }));
        Assert.Equal(guest.PlayerId, whisper.RecipientId);
        var pushedWhisper = await WaitForChatPushAsync(guestClient, chat => chat.MessageId == whisper.MessageId);
        Assert.NotNull(pushedWhisper);
        Assert.Contains(guestHistory.Messages, chat => chat.MessageId == partyChat.MessageId);

        var pong = Assert.IsType<PingResponse>(await resumedHost.SendAsync(new PingRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
            ClientUtcTicks = 123,
        }));
        Assert.Equal(123, pong.ClientUtcTicks);
        Assert.NotEqual(0, pong.ServerUtcTicks);
    }

    private static async Task<GameChatMessageEvent?> WaitForChatPushAsync(
        GameServerClient client,
        Func<GameChatMessageEvent, bool> predicate)
    {
        for (var i = 0; i < 80; i++)
        {
            while (client.TryDequeuePush(out var pushed))
            {
                if (pushed is GameChatMessageEvent chat && predicate(chat))
                {
                    return chat;
                }
            }

            await Task.Delay(25);
        }

        return null;
    }

    private static async Task<LobbyStateMessage?> WaitForLobbyPushAsync(
        GameServerClient client,
        Guid lobbyId,
        Func<LobbyStateMessage, bool> predicate)
    {
        for (var i = 0; i < 80; i++)
        {
            while (client.TryDequeuePush(out var pushed))
            {
                if (pushed is LobbyStateUpdatedEvent update && update.Lobby.LobbyId == lobbyId && predicate(update.Lobby))
                {
                    return update.Lobby;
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

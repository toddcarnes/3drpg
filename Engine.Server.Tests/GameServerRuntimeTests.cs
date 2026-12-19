namespace Engine.Server.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class GameServerRuntimeTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public GameServerRuntimeTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-runtime-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        var contentRoot = Path.Combine(directory!.FullName, "Content");
        this.runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"));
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
    public async Task ProfileAndFriendshipMessages_DispatchThroughRuntime()
    {
        var createA = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest { DisplayName = "Aria" }));
        var createB = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest { DisplayName = "Borin" }));
        Assert.NotEqual(Guid.Empty, createA.PlayerId);
        Assert.False(string.IsNullOrWhiteSpace(createA.AuthToken));

        var auth = Assert.IsType<ProfileAuthenticatedResponse>(await this.runtime.HandleAsync(new AuthenticateProfileRequest { PlayerId = createA.PlayerId, AuthToken = createA.AuthToken }));
        Assert.Equal("Aria", auth.DisplayName);
        var badAuth = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new AuthenticateProfileRequest { PlayerId = createA.PlayerId, AuthToken = "bad" }));
        Assert.Equal("invalid_token", badAuth.Code);

        var requestEvent = Assert.IsType<FriendRequestReceivedEvent>(await this.runtime.HandleAsync(new SendFriendRequestMessage { PlayerId = createA.PlayerId, TargetPlayerId = createB.PlayerId }));
        Assert.Equal(createA.PlayerId, requestEvent.FromPlayerId);
        var accepted = Assert.IsType<FriendListUpdatedEvent>(await this.runtime.HandleAsync(new RespondFriendRequestMessage { PlayerId = createB.PlayerId, FromPlayerId = createA.PlayerId, Accept = true }));
        Assert.Single(accepted.Friends);
        Assert.Equal(createA.PlayerId, accepted.Friends[0].PlayerId);

        this.runtime.Social.SetPresence(createA.PlayerId, PlayerPresence.InGame);
        var list = Assert.IsType<FriendListUpdatedEvent>(await this.runtime.HandleAsync(new ListFriendsRequest { PlayerId = createB.PlayerId }));
        Assert.Equal((int)PlayerPresence.InGame, list.Friends[0].Presence);
        var blocked = Assert.IsType<FriendListUpdatedEvent>(await this.runtime.HandleAsync(new BlockPlayerMessage { PlayerId = createB.PlayerId, TargetPlayerId = createA.PlayerId }));
        Assert.Empty(blocked.Friends);
        var sendAfterBlock = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new SendFriendRequestMessage { PlayerId = createA.PlayerId, TargetPlayerId = createB.PlayerId }));
        Assert.Equal("blocked", sendAfterBlock.Code);
    }

    [Fact]
    public async Task LobbyMessages_DispatchStateMutationsStartAndChat()
    {
        var host = Guid.NewGuid();
        var second = Guid.NewGuid();
        var created = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = host,
            DisplayName = "Host",
            Settings = new LobbySettingsMessage { Name = "Campaign", MaxPlayers = 2, MaxSpectators = 2 },
        }));
        var lobbyId = created.Lobby.LobbyId;
        var joinCode = created.Lobby.JoinCode;
        Assert.Equal(0, created.Lobby.Status);

        var joined = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new JoinLobbyRequest
        {
            PlayerId = second,
            JoinCode = joinCode,
            DisplayName = "Second",
            Role = 0,
        }));
        Assert.Equal(2, joined.Lobby.Members.Length);

        var char1 = Guid.NewGuid();
        var char2 = Guid.NewGuid();
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest { PlayerId = host, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest { PlayerId = second, LobbyId = lobbyId, Ready = true }));
        _ = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new StartLobbyRequest { PlayerId = host, LobbyId = lobbyId }));

        Assert.True(this.runtime.Lobbies.AssignCharacter(lobbyId, host, host, char1).Success);
        Assert.True(this.runtime.Lobbies.AssignCharacter(lobbyId, second, second, char2).Success);
        Assert.True(this.runtime.Lobbies.SetReady(lobbyId, host, true).Success);
        Assert.True(this.runtime.Lobbies.SetReady(lobbyId, second, true).Success);
        var started = Assert.IsType<LobbyStartedEvent>(await this.runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = host,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { char1, char2 },
        }));
        Assert.Equal(1, started.Lobby.Status);
        Assert.Equal(Guid.Empty, started.GameId);

        var chat = Assert.IsType<LobbyChatMessageEvent>(await this.runtime.HandleAsync(new LobbyChatRequest
        {
            PlayerId = host,
            LobbyId = lobbyId,
            Channel = 2,
            Text = "  hello\u0007 ",
        }));
        Assert.Equal("hello", chat.Text);
        Assert.Equal(2, chat.Channel);

        var invalid = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest { PlayerId = host, LobbyId = lobbyId, Ready = false }));
        Assert.Equal("lobby_error", invalid.Code);
        var transfer = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new TransferLobbyHostRequest { PlayerId = host, LobbyId = lobbyId, TargetPlayerId = second }));
        Assert.Equal("lobby_error", transfer.Code);
        var unsupported = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new object()));
        Assert.Equal("unsupported_message", unsupported.Code);
    }

    [Fact]
    public async Task VaultMessages_ListImportAndDelete()
    {
        var owner = Guid.NewGuid();
        var character = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = owner,
            Name = "Vault Hero",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = AbilityScores.StandardArray,
            Progression = ProgressionInputs.LevelOne("fighter") with { HitPointGains = new[] { 10 } },
            CurrentHp = 11,
            MaxHp = 11,
        };
        var created = await this.runtime.Vault.CreateAsync(owner, character);
        Assert.True(created.Success, created.Error);

        var list = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest { PlayerId = owner }));
        var summary = Assert.Single(list.Characters);
        Assert.Equal(character.Id, summary.VaultCharacterId);
        Assert.Equal("Vault Hero", summary.Name);

        var campaignId = Guid.NewGuid();
        var imported = Assert.IsType<ImportVaultCharacterResponse>(await this.runtime.HandleAsync(new ImportVaultCharacterRequest
        {
            PlayerId = owner,
            VaultCharacterId = character.Id,
            CampaignCharacterId = campaignId,
        }));
        Assert.Equal(campaignId, imported.CampaignCharacterId);
        Assert.Equal(1, imported.BaseVersion);

        var deleted = Assert.IsType<VaultCharacterDeletedEvent>(await this.runtime.HandleAsync(new DeleteVaultCharacterRequest
        {
            PlayerId = owner,
            VaultCharacterId = character.Id,
        }));
        Assert.True(deleted.Deleted);
        var emptyList = Assert.IsType<VaultListResponse>(await this.runtime.HandleAsync(new ListVaultCharactersRequest { PlayerId = owner }));
        Assert.Empty(emptyList.Characters);
    }
}

namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using UI.TUI;
using Xunit;

public sealed class WorldExportProtocolAndTuiTests : IDisposable
{
    private readonly string tempDirectory;

    public WorldExportProtocolAndTuiTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-world-export-integration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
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
    public void TuiExportHelpers_BuildRequestsDetectProceduralSavesAndResolveLocalPath()
    {
        Assert.True(TuiApplication.IsProceduralSaveSlot(new SaveSlotMessage { WorldSeed = 1UL }));
        Assert.True(TuiApplication.IsProceduralSaveSlot(new SaveSlotMessage { WorldName = "Generated" }));
        Assert.True(TuiApplication.IsProceduralSaveSlot(new SaveSlotMessage { WorldgenThemeId = "wilds-borderlands" }));
        Assert.False(TuiApplication.IsProceduralSaveSlot(new SaveSlotMessage { WorldSeed = null, WorldName = null, WorldgenThemeId = null }));

        var playerId = Guid.NewGuid();
        var request = TuiApplication.CreateExportRequest(
            playerId,
            gameId: null,
            saveId: "slot-1",
            packId: " ",
            packVersion: "2.0.0",
            fileName: null,
            overwrite: true,
            installInPackRegistry: true);
        Assert.Equal(playerId, request.PlayerId);
        Assert.Equal(Guid.Empty, request.GameId);
        Assert.Equal("slot-1", request.SaveId);
        Assert.Null(request.PackId);
        Assert.Equal("2.0.0", request.PackVersion);
        Assert.Null(request.FileName);
        Assert.True(request.Overwrite);
        Assert.True(request.InstallInPackRegistry);

        Assert.Equal(
            Path.Combine(Environment.CurrentDirectory, "world.3drpgpack"),
            TuiApplication.GetDefaultLocalExportPath("world.3drpgpack"));
    }

    [Fact]
    public async Task ExportProceduralWorld_TcpRoundTripReturnsArchiveAndLocalCopySeamWritesFile()
    {
        var contentRoot = FindContentRoot();
        var storage = new ServerStoragePaths(
            this.tempDirectory,
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "packs"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            Path.Combine(this.tempDirectory, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);
        var options = new ServerOptions { BindAddress = "127.0.0.1", Port = 0 };
        await using var server = new TcpGameServer(runtime, options);
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "exporttester",
            Password = "secret",
        }));
        await CreateSimpleVaultCharacterAsync(client, profile.PlayerId, "Aria");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "TCP Export Lobby",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "TCP Export World",
                    WorldgenThemeId = "wilds-borderlands",
                    WorldSeed = 424242UL,
                    WorldSize = 0,
                    Options = new WorldGenerationOptionsMessage
                    {
                        SettlementDensity = 0.85,
                        SiteDensity = 0.7,
                    },
                },
            },
        }));
        await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = Assert.Single(Assert.IsType<VaultListResponse>(await client.SendAsync(new ListVaultCharactersRequest { PlayerId = profile.PlayerId })).Characters).VaultCharacterId,
        });
        await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        });
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
        }));

        var response = Assert.IsType<ExportProceduralWorldResponse>(await client.SendAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = profile.PlayerId,
                GameId = started.GameId,
                FileName = "tcp-export",
                InstallInPackRegistry = true,
            },
            timeout: TimeSpan.FromSeconds(60)));

        Assert.True(response.Success, response.Message);
        Assert.Equal("active", response.SourceKind);
        Assert.Equal("tcp-export.3drpgpack", response.ArchiveFileName);
        Assert.True(response.Installed);
        Assert.Equal("generated-tcp-export-world-424242", response.PackId);
        Assert.True(response.ArchiveBytes.Length > 0);
        Assert.Equal(response.ArchiveBytes.LongLength, response.ArchiveSizeBytes);
        Assert.True(File.Exists(response.ArchivePath));

        var localPath = Path.Combine(this.tempDirectory, "client-copy", response.ArchiveFileName);
        var savedPath = await TuiApplication.SaveExportedArchiveLocallyAsync(response.ArchiveBytes, localPath);
        Assert.Equal(Path.GetFullPath(localPath), savedPath);
        Assert.Equal(response.ArchiveBytes, await File.ReadAllBytesAsync(localPath));

        await server.StopAsync();
    }

    private static async Task CreateSimpleVaultCharacterAsync(GameServerClient client, Guid playerId, string characterName)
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
        var created = Assert.IsType<CharacterCreatedMessage>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 0,
            CharacterName = characterName,
            Id = characterName,
            SecondaryId = "LawfulGood",
        }));
        Assert.Equal(characterName, created.Name);
    }

    private static string FindContentRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, "Content");
    }
}

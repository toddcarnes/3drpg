namespace Engine.Integration.Tests;

using System.Net;
using System.Net.Sockets;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Engine.Protocol;
using Engine.Server;
using UI.TUI;
using Xunit;

public sealed class OverlandPlaytestTuiTests : IDisposable
{
    private readonly string tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "3drpg-overland-playtest-" + Guid.NewGuid().ToString("N"));

    public OverlandPlaytestTuiTests()
    {
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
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
    public void OverlandMapView_RendersFogAwarePartyCenteredViewportAndSiteSummaries()
    {
        var map = new OverlandMapSnapshotMessage
        {
            WorldName = "View Test",
            ThemeId = "wilds-borderlands",
            Width = 10,
            Height = 10,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 5, Y = 5 },
            Tiles = new[]
            {
                new OverlandTileMessage
                {
                    X = 5, Y = 5, Visibility = "Visited", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1, IsPassable = true,
                },
                new OverlandTileMessage
                {
                    X = 6, Y = 5, Visibility = "Revealed", BiomeId = "borderland-woods", BiomeName = "Borderland Woods", DangerTier = 2, IsPassable = true,
                },
                new OverlandTileMessage
                {
                    X = 5, Y = 6, Visibility = "Visited", BiomeId = "craggy-hills", BiomeName = "Craggy Hills", HasRiver = true, RoadKind = "Road", DangerTier = 2, IsPassable = true,
                },
                new OverlandTileMessage
                {
                    X = 4, Y = 5, Visibility = "Visited", BiomeId = "ocean", BiomeName = "Ocean", IsWater = true, IsPassable = false, DangerTier = 1,
                },
            },
            Sites = new[]
            {
                new OverlandSiteMessage
                {
                    SiteId = "site-haven", Name = "Haven", SiteKind = "Settlement", X = 5, Y = 5, SettlementTier = 1, DangerTier = 1, IsSettlement = true, IsStartingSite = true,
                },
                new OverlandSiteMessage
                {
                    SiteId = "site-keep", Name = "Old Keep", SiteKind = "Ruin", X = 7, Y = 7, DangerTier = 3, IsSettlement = false,
                },
            },
        };

        var viewport = OverlandMapView.BuildViewport(map, 9, 9);
        Assert.Equal(1, viewport.StartX);
        Assert.Equal(1, viewport.StartY);
        Assert.Equal(9, viewport.Width);
        Assert.Equal(9, viewport.Height);
        var partyCell = viewport.Cells[4][4];
        Assert.Equal('@', partyCell.Glyph);
        Assert.True(partyCell.IsParty);
        var forestCell = viewport.Cells[4][5];
        Assert.Equal('"', forestCell.Glyph);
        Assert.True(forestCell.RevealedOnly);
        var riverRoadCell = viewport.Cells[5][4];
        Assert.Equal('r', riverRoadCell.Glyph);
        Assert.False(riverRoadCell.RevealedOnly);
        var waterCell = viewport.Cells[4][3];
        Assert.Equal('~', waterCell.Glyph);
        var ruinCell = viewport.Cells[6][6];
        Assert.Equal('R', ruinCell.Glyph);
        Assert.True(ruinCell.IsSite);
        Assert.True(viewport.Cells[1][1].IsUnexplored);
        Assert.Equal(' ', viewport.Cells[1][1].Glyph);

        var plainLines = OverlandMapView.RenderPlainLines(map, 9, 9);
        Assert.Equal(9, plainLines.Count);
        Assert.Equal('@', plainLines[4][4]);
        Assert.Contains('R', plainLines[6]);
        var markupLines = OverlandMapView.RenderMarkupLines(map, 9, 9);
        Assert.Equal(9, markupLines.Count);
        Assert.Contains("[bold yellow]@[/]", markupLines[4]);
        Assert.Contains("[grey42]\"[/]", markupLines[4]);

        var entries = OverlandMapView.GetSiteEntries(map);
        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].IsCurrent);
        Assert.Equal("Haven", entries[0].Name);
        Assert.Equal("Old Keep", entries[1].Name);
        Assert.Equal(3, entries[1].DangerTier);
        Assert.True(entries[1].DistanceMiles > 0);
        var destinations = OverlandMapView.GetTravelDestinations(map);
        Assert.Single(destinations);
        Assert.Equal("site-keep", destinations[0].SiteId);
        Assert.Equal('S', OverlandMapView.GetSiteGlyph("Settlement"));
        Assert.Equal('D', OverlandMapView.GetSiteGlyph("Dungeon"));
        Assert.Equal('V', OverlandMapView.GetSiteGlyph("Cave"));
    }

    [Fact]
    public void OverlandPlayController_RoutesKeysPaceAndExitRequests()
    {
        var controller = new OverlandPlayController();
        Assert.Equal(OverlandTravelPace.Normal, controller.Pace);
        Assert.Equal(OverlandTravelPace.Slow, controller.CyclePace());
        Assert.Equal(OverlandTravelPace.Fast, controller.CyclePace());
        Assert.Equal(OverlandTravelPace.Normal, controller.CyclePace());
        Assert.Equal(OverlandTravelPace.Slow, controller.CyclePace());
        Assert.Equal("Slow", OverlandPlayController.FormatPace(controller.Pace));

        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var explore = controller.BuildExploreRequest(playerId, gameId, 1, -1);
        Assert.Equal(1, explore.Dx);
        Assert.Equal(-1, explore.Dy);
        Assert.Equal(OverlandTravelPace.Slow, explore.TravelPace);
        var travel = controller.BuildTravelRequest(playerId, gameId, "site-keep");
        Assert.Equal("site-keep", travel.TargetSiteId);
        Assert.Equal(OverlandTravelPace.Slow, travel.TravelPace);
        controller.Reset();
        Assert.Equal(OverlandTravelPace.Normal, controller.Pace);
        Assert.Equal(OverlandTravelPace.Normal, controller.BuildExploreRequest(playerId, gameId, 1, 0).TravelPace);

        var map = new OverlandMapSnapshotMessage
        {
            PartyPosition = new OverlandCoordinateMessage { X = 4, Y = 6 },
            Sites = new[]
            {
                new OverlandSiteMessage { SiteId = "site-here", Name = "Here", SiteKind = "Dungeon", X = 4, Y = 6 },
            },
        };
        Assert.Equal("site-here", OverlandPlayController.FindCurrentSite(map)?.SiteId);
        var dropIn = controller.BuildDropInRequest(playerId, gameId, map);
        Assert.Equal(4, dropIn.X);
        Assert.Equal(6, dropIn.Y);
        var enter = controller.BuildEnterSiteRequest(playerId, gameId, "site-here");
        Assert.Equal("site-here", enter.SiteId);
        Assert.Equal(gameId, controller.BuildContinueTravelRequest(playerId, gameId).GameId);

        var overlandExit = new SceneExitSnapshotMessage
        {
            TriggerId = "exit",
            TargetSceneId = "overland",
            TargetSceneName = "Overland Map",
        };
        Assert.IsType<OverlandLeaveToOverlandRequest>(OverlandPlayController.BuildExitRequest(playerId, gameId, overlandExit));
        var sceneExit = new SceneExitSnapshotMessage
        {
            TriggerId = "door",
            TargetSceneId = "collapsed-watchtower",
            TargetSceneName = "Collapsed Watchtower",
        };
        var sceneRequest = Assert.IsType<ExplorationTravelRequest>(
            OverlandPlayController.BuildExitRequest(playerId, gameId, sceneExit));
        Assert.Equal("collapsed-watchtower", sceneRequest.TargetSceneId);

        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, 0), OverlandPlayController.ResolveKey(ConsoleKey.D));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.DropIn), OverlandPlayController.ResolveKey(ConsoleKey.X));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.Travel), OverlandPlayController.ResolveKey(ConsoleKey.O));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.EnterSite), OverlandPlayController.ResolveKey(ConsoleKey.E));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.Rest), OverlandPlayController.ResolveKey(ConsoleKey.R));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.CyclePace), OverlandPlayController.ResolveKey(ConsoleKey.G));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.ContinueTravel), OverlandPlayController.ResolveKey(ConsoleKey.Enter));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.Quit), OverlandPlayController.ResolveKey(ConsoleKey.Q));
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.None), OverlandPlayController.ResolveKey(ConsoleKey.Z));
    }

    [Fact]
    public void LocalScenePresenter_FiltersEntitiesToActiveSliceAndResolvesVerticalTraversal()
    {
        var playerId = Guid.NewGuid();
        var snapshot = new GameSnapshotResponse
        {
            GameId = Guid.NewGuid(),
            SceneId = "dungeon",
            SceneName = "Test Dungeon",
            Width = 5,
            Height = 2,
            ActiveZ = 1,
            ElevationFeet = 10,
            CeilingHeightFeet = 12,
            TerrainRows = new[] { "..:..", "....." },
            ActiveParty = new[]
            {
                new GamePartyMemberSnapshotMessage { CharacterId = Guid.NewGuid(), OwnerId = playerId, Name = "Aria", X = 1, Y = 1, Z = 1, CurrentHp = 10, MaxHp = 10 },
                new GamePartyMemberSnapshotMessage { CharacterId = Guid.NewGuid(), OwnerId = playerId, Name = "Borin", X = 2, Y = 1, Z = 0, CurrentHp = 10, MaxHp = 10 },
            },
            Doors = new[]
            {
                new GameDoorSnapshotMessage { DoorId = "up-door", X = 0, Y = 1, Z = 1, Open = true },
                new GameDoorSnapshotMessage { DoorId = "down-door", X = 0, Y = 0, Z = 0, Locked = true },
            },
            Traps = new[]
            {
                new GameTrapSnapshotMessage { TrapId = "up-trap", Name = "Up Trap", X = 3, Y = 1, Z = 1, Detected = true },
                new GameTrapSnapshotMessage { TrapId = "down-trap", Name = "Down Trap", X = 1, Y = 0, Z = 0, Detected = true },
            },
            Exits = new[]
            {
                new SceneExitSnapshotMessage { TriggerId = "overland", TargetSceneId = "overland", TargetSceneName = "Overland Map", X = 4, Y = 0, Z = 1 },
                new SceneExitSnapshotMessage { TriggerId = "lower", TargetSceneId = "other", TargetSceneName = "Other", X = 3, Y = 0, Z = 0 },
            },
            Npcs = new[]
            {
                new SceneNpcSnapshotMessage { NpcId = "npc-up", Name = "Up NPC", X = 3, Y = 0, Z = 1, DialogueId = "d1" },
                new SceneNpcSnapshotMessage { NpcId = "npc-down", Name = "Down NPC", X = 2, Y = 1, Z = 0, DialogueId = "d2" },
            },
            Merchants = new[]
            {
                new SceneMerchantSnapshotMessage { MerchantId = "merchant-up", Name = "Up Shop", X = 0, Y = 0, Z = 1, MerchantType = "General" },
            },
            Loot = new[]
            {
                new GameLootDropMessage { LootId = Guid.NewGuid(), Label = "Up Loot", X = 1, Y = 0, Z = 1 },
                new GameLootDropMessage { LootId = Guid.NewGuid(), Label = "Down Loot", X = 4, Y = 1, Z = 0 },
            },
            VerticalConnectors = new[]
            {
                new SceneVerticalConnectorSnapshotMessage
                {
                    ConnectorId = "stairs-1-0",
                    Kind = "Stairs",
                    FromX = 1,
                    FromY = 1,
                    FromZ = 1,
                    ToX = 1,
                    ToY = 1,
                    ToZ = 0,
                    Bidirectional = true,
                    Glyph = ">",
                },
            },
            Combat = new GameCombatSnapshotMessage
            {
                Combatants = new[]
                {
                    new GameCombatantSnapshotMessage { Id = Guid.NewGuid(), Name = "Up Goblin", IsPlayerCharacter = false, Hp = 5, MaxHp = 5, X = 4, Y = 1, Z = 1 },
                    new GameCombatantSnapshotMessage { Id = Guid.NewGuid(), Name = "Down Goblin", IsPlayerCharacter = false, Hp = 5, MaxHp = 5, X = 2, Y = 1, Z = 0 },
                },
            },
        };

        var view = LocalScenePresenter.BuildSliceView(snapshot);
        Assert.Equal(1, view.ActiveZ);
        Assert.Equal(':', view.Grid[0][2]);
        Assert.Equal('@', view.Grid[1][1]);
        Assert.Equal('.', view.Grid[1][2]);
        Assert.Equal('M', view.Grid[0][0]);
        Assert.Equal('$', view.Grid[0][1]);
        Assert.Equal('N', view.Grid[0][3]);
        Assert.Equal('>', view.Grid[0][4]);
        Assert.Equal('\'', view.Grid[1][0]);
        Assert.Equal('!', view.Grid[1][3]);
        Assert.Equal('a', view.Grid[1][4]);
        Assert.Single(view.Npcs);
        Assert.Equal("npc-up", view.Npcs[0].NpcId);
        Assert.Single(view.Merchants);
        Assert.Equal("merchant-up", view.Merchants[0].MerchantId);
        Assert.Single(view.Exits);
        Assert.Equal("overland", view.Exits[0].TargetSceneId);
        Assert.Single(view.Doors);
        Assert.Equal("up-door", view.Doors[0].DoorId);
        Assert.Single(view.Traps);
        Assert.Equal("up-trap", view.Traps[0].TrapId);
        Assert.Single(view.Loot);
        Assert.Equal("Up Loot", view.Loot[0].Label);
        Assert.Equal(0, view.PartyColorIndexAt[(1, 1)]);
        Assert.False(view.PartyColorIndexAt.ContainsKey((2, 1)));

        var indicator = LocalScenePresenter.BuildSliceIndicator(snapshot);
        Assert.Contains("Z=1", indicator);
        Assert.Contains("Floor 10 ft", indicator);
        Assert.Contains("Ceiling 12 ft", indicator);
        Assert.Contains("< up", LocalScenePresenter.BuildConnectorLegend());
        Assert.Contains(": drop", LocalScenePresenter.BuildConnectorLegend());

        var down = LocalScenePresenter.FindVerticalConnector(snapshot, playerId, -1);
        Assert.NotNull(down);
        Assert.Equal("stairs-1-0", down!.ConnectorId);
        Assert.Null(LocalScenePresenter.FindVerticalConnector(snapshot, playerId, 1));
        var verticalRequest = LocalScenePresenter.BuildVerticalMoveRequest(snapshot, playerId, playerId, snapshot.GameId, -1);
        Assert.NotNull(verticalRequest);
        Assert.Equal(0, verticalRequest!.Dx);
        Assert.Equal(0, verticalRequest.Dy);
        Assert.Equal(-1, verticalRequest.Dz);
        Assert.Null(LocalScenePresenter.BuildVerticalMoveRequest(snapshot, playerId, playerId, snapshot.GameId, 1));
        var hints = LocalScenePresenter.BuildConnectorHints(snapshot, playerId);
        Assert.Single(hints);
        Assert.Contains("stairs", hints[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Shift+S", hints[0]);
        Assert.DoesNotContain("PgDn", hints[0]);
        Assert.Contains("to Z=0", hints[0]);

        var focused = LocalScenePresenter.GetFocusMember(snapshot, playerId);
        Assert.NotNull(focused);
        Assert.Equal("Aria", focused!.Name);
    }

    [Fact]
    public void DawnLikeTileRenderer_MapsElevationGlyphsToDistinctTiles()
    {
        var keys = new[]
        {
            DawnLikeTileRenderer.ResolveTileKey('<'),
            DawnLikeTileRenderer.ResolveTileKey('='),
            DawnLikeTileRenderer.ResolveTileKey('H'),
            DawnLikeTileRenderer.ResolveTileKey('^'),
            DawnLikeTileRenderer.ResolveTileKey('v'),
            DawnLikeTileRenderer.ResolveTileKey(':'),
        };
        Assert.DoesNotContain("floor", keys);
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("connector_up", DawnLikeTileRenderer.ResolveTileKey('<'));
        Assert.Equal("marsh", DawnLikeTileRenderer.ResolveTileKey(':'));
        Assert.Equal("exit", DawnLikeTileRenderer.ResolveTileKey('>'));
    }

    [Fact]
    public async Task TwoSeeds_ProceduralWorldTuiPlaytest_DistinctIsolatedPlayableAndSaveReload()
    {
        var first = await RunSeedPlaytestAsync(
            seed: 1UL,
            worldName: "Emerald Reach",
            username: "tuiplay1");
        var second = await RunSeedPlaytestAsync(
            seed: 2UL,
            worldName: "Ashen Reach",
            username: "tuiplay2");

        Assert.NotEqual(first.WorldFingerprint, second.WorldFingerprint);
        Assert.NotEqual(first.DiscoveredSiteSignature, second.DiscoveredSiteSignature);
        Assert.NotEqual(first.WorldName, second.WorldName);
        Assert.NotEqual(first.GeneratedSceneSignature, second.GeneratedSceneSignature);
        Assert.Equal(first.MapAfterReloadFingerprint, first.WorldFingerprint);
        Assert.Equal(second.MapAfterReloadFingerprint, second.WorldFingerprint);
    }

    [Fact]
    public async Task WildernessEncounter_PendingTravelPromptAndContinuationWorkThroughTuiController()
    {
        var contentRoot = FindContentRoot();
        var dataDir = Path.Combine(this.tempDirectory, "encounter-flow");
        var storage = new ServerStoragePaths(
            dataDir,
            Path.Combine(dataDir, "saves"),
            Path.Combine(dataDir, "packs"),
            Path.Combine(dataDir, "profiles.db"),
            Path.Combine(dataDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            rng: RngState.Create(9001),
            storagePaths: storage);
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "encountertui",
            Password = "secret",
        }));
        var character = await CreateFighterAsync(client, profile.PlayerId, "Bram");
        var worldCreation = new WorldCreationSettingsMessage
        {
            CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
            WorldName = "Encounter Frontier",
            WorldgenPresetId = "raider-gauntlet",
            WorldSize = (int)WorldSize.Small,
            Options = new WorldGenerationOptionsMessage
            {
                SettlementDensity = 0.85,
                SiteDensity = 0.75,
                MonsterAbundance = 1.0,
                WildlifeAbundance = 1.0,
                HazardIntensity = 0.0,
            },
        };
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = TuiApplication.CreateSoloLobbySettings(profile.DisplayName, worldCreation),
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
        }));
        var gameId = started.GameId;
        var snapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var exitRequest = OverlandPlayController.BuildExitRequest(
            profile.PlayerId,
            gameId,
            snapshot.Exits.First(exit => exit.TargetSceneId == "overland"));
        var leave = Assert.IsType<OverlandActionResponse>(await client.SendAsync(exitRequest));
        Assert.True(leave.Success, leave.Message);
        var overland = leave.Overland!;
        var controller = new OverlandPlayController();
        var startingSite = overland.Sites.First(site => site.IsStartingSite);
        var otherSite = overland.Sites
            .Where(site => !string.Equals(site.SiteId, startingSite.SiteId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(site => Math.Max(Math.Abs(site.X - overland.PartyPosition.X), Math.Abs(site.Y - overland.PartyPosition.Y)))
            .First();
        OverlandActionResponse? encounter = null;
        for (var attempt = 0; attempt < 12 && encounter is null; attempt++)
        {
            var map = Assert.IsType<OverlandMapResponse>(await client.SendAsync(new GetOverlandMapRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            })).Overland;
            var atOther = map.PartyPosition.X == otherSite.X && map.PartyPosition.Y == otherSite.Y;
            var destination = atOther ? startingSite : otherSite;
            var travel = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                controller.BuildTravelRequest(profile.PlayerId, gameId, destination.SiteId)));
            Assert.True(travel.Success, travel.Message);
            if (travel.EncounterTriggered)
            {
                encounter = travel;
            }
        }

        Assert.NotNull(encounter);
        Assert.True(encounter!.EncounterTriggered);
        Assert.NotNull(encounter.PendingTravel);
        Assert.NotNull(encounter.Snapshot);
        Assert.True(encounter.Snapshot!.InCombat);
        Assert.Equal(GameViewMode.LocalScene, encounter.Snapshot.ViewMode);
        Assert.StartsWith("wilderness-", encounter.Snapshot.SceneId, StringComparison.Ordinal);
        Assert.Equal(OverlandKeyActionKind.ContinueTravel, OverlandPlayController.ResolveKey(ConsoleKey.Enter).Kind);
        var pendingLabel = encounter.PendingTravel!.DestinationLabel;
        Assert.False(string.IsNullOrWhiteSpace(pendingLabel));

        OverlandActionResponse? arrived = null;
        for (var attempt = 0; attempt < 12 && arrived is null; attempt++)
        {
            var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
            if (session.State.ActiveCombat is not null)
            {
                session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
            }

            var continued = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                controller.BuildContinueTravelRequest(profile.PlayerId, gameId)));
            Assert.True(continued.Success, continued.Message);
            Assert.Equal(GameViewMode.Overland, continued.Snapshot!.ViewMode);
            if (continued.EncounterTriggered)
            {
                Assert.NotNull(continued.PendingTravel);
                continue;
            }

            if (continued.Arrived)
            {
                arrived = continued;
            }
        }

        Assert.NotNull(arrived);
        Assert.Null(arrived!.PendingTravel);
        Assert.Null(arrived.Snapshot!.PendingTravel);
        Assert.Equal(GameViewMode.Overland, arrived.Snapshot.ViewMode);
        Assert.NotNull(arrived.Overland);
        await server.StopAsync();
    }

    [Fact]
    public async Task SaveAndLeave_PersistsProgressAfterLastManualSaveAndEmitsSaveStatusEvents()
    {
        var contentRoot = FindContentRoot();
        var dataDir = Path.Combine(this.tempDirectory, "save-leave-flow");
        var storage = new ServerStoragePaths(
            dataDir,
            Path.Combine(dataDir, "saves"),
            Path.Combine(dataDir, "packs"),
            Path.Combine(dataDir, "profiles.db"),
            Path.Combine(dataDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            rng: RngState.Create(424242),
            storagePaths: storage)
        {
            AutoSaveInterval = TimeSpan.FromHours(1),
        };
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "saveleavetui",
            Password = "secret",
        }));
        var character = await CreateFighterAsync(client, profile.PlayerId, "Bram");
        var worldCreation = new WorldCreationSettingsMessage
        {
            CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
            WorldName = "Save & Leave Frontier",
            WorldgenPresetId = "raider-gauntlet",
            WorldSize = (int)WorldSize.Small,
            Options = new WorldGenerationOptionsMessage
            {
                SettlementDensity = 0.85,
                SiteDensity = 0.75,
                MonsterAbundance = 1.0,
                WildlifeAbundance = 1.0,
                HazardIntensity = 0.0,
            },
        };
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = TuiApplication.CreateSoloLobbySettings(profile.DisplayName, worldCreation),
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
        }));
        var gameId = started.GameId;
        var snapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var leave = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
            OverlandPlayController.BuildExitRequest(
                profile.PlayerId,
                gameId,
                snapshot.Exits.First(exit => exit.TargetSceneId == "overland"))));
        Assert.True(leave.Success, leave.Message);

        var manualSave = Assert.IsType<SaveCompletedEvent>(await client.SendAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SaveId = started.SaveId,
            DisplayName = "Manual Baseline",
        }));
        Assert.Equal(started.SaveId, manualSave.SaveId);

        // Progress after the last manual save: drop into a generated wilderness scene (also a scene-transition autosave trigger).
        var controller = new OverlandPlayController();
        var dropIn = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
            controller.BuildDropInRequest(profile.PlayerId, gameId, leave.Overland)));
        Assert.True(dropIn.Success, dropIn.Message);
        Assert.NotNull(dropIn.Snapshot);
        Assert.Equal(GameViewMode.LocalScene, dropIn.Snapshot!.ViewMode);
        Assert.StartsWith("wilderness-", dropIn.Snapshot.SceneId, StringComparison.Ordinal);

        var saveEvents = new List<object>();
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && !saveEvents.OfType<AutoSaveCompletedEvent>().Any())
        {
            while (client.TryDequeuePush(out var pushed))
            {
                saveEvents.Add(pushed);
            }

            if (!saveEvents.OfType<AutoSaveCompletedEvent>().Any())
            {
                await Task.Delay(20);
            }
        }

        Assert.Contains(saveEvents, evt => evt is AutoSaveStartedEvent startedEvent && startedEvent.SaveId == started.SaveId);
        var completedEvents = saveEvents.OfType<AutoSaveCompletedEvent>().ToArray();
        Assert.NotEmpty(completedEvents);
        Assert.All(completedEvents, completed =>
        {
            Assert.Equal(started.SaveId, completed.SaveId);
            Assert.True(completed.UpdatedAtTicks > 0);
        });

        var saveAndLeaveRequest = TuiApplication.BuildSaveAndLeaveRequest(profile.PlayerId, gameId);
        Assert.Equal(profile.PlayerId, saveAndLeaveRequest.PlayerId);
        Assert.Equal(gameId, saveAndLeaveRequest.GameId);
        Assert.Equal(string.Empty, saveAndLeaveRequest.SaveId);
        var saved = Assert.IsType<SaveCompletedEvent>(await client.SendAsync(saveAndLeaveRequest));
        Assert.Equal(started.SaveId, saved.SaveId);
        var left = Assert.IsType<LeaveGameResponse>(await client.SendAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(left.Success);

        var restored = Assert.IsType<GameRestoredEvent>(await client.SendAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = started.SaveId,
        }));
        var restoredSnapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Equal(GameViewMode.LocalScene, restoredSnapshot.ViewMode);
        Assert.StartsWith("wilderness-", restoredSnapshot.SceneId, StringComparison.Ordinal);
        await server.StopAsync();
    }

    private static async Task<SeedPlaytestResult> RunSeedPlaytestAsync(
        ulong seed,
        string worldName,
        string username)
    {
        var contentRoot = FindContentRoot();
        var dataDir = Path.Combine(Path.GetTempPath(), "3drpg-overland-run-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dataDir);
        try
        {
            var storage = new ServerStoragePaths(
                dataDir,
                Path.Combine(dataDir, "saves"),
                Path.Combine(dataDir, "packs"),
                Path.Combine(dataDir, "profiles.db"),
                Path.Combine(dataDir, "settings.json"));
            storage.EnsureDirectoriesExist();
            var runtime = new GameServerRuntime(
                new JsonContentLoader(contentRoot),
                storage.SavesDirectory,
                storage.ProfileDatabasePath,
                rng: RngState.Create(seed ^ 0x5DEECE66DUL),
                storagePaths: storage);
            await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
            var port = await server.StartAsync();
            await using var client = TestClient.Create();
            await client.ConnectAsync("127.0.0.1", port);

            var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
            {
                Username = username,
                Password = "secret",
            }));
            var createdCharacter = await CreateFighterAsync(client, profile.PlayerId, "Aria");
            var draft = new WorldSetupDraft
            {
                CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                WorldName = worldName,
                WorldSeed = seed,
                WorldgenThemeId = "wilds-borderlands",
                WorldSize = (int)WorldSize.Small,
            };
            draft.Options.SettlementDensity = 0.85;
            draft.Options.MonsterAbundance = 0.0;
            draft.Options.WildlifeAbundance = 0.0;
            draft.Options.HazardIntensity = 0.0;
            var worldSettings = draft.ToWorldCreationMessage();
            var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
            {
                PlayerId = profile.PlayerId,
                DisplayName = profile.DisplayName,
                Settings = TuiApplication.CreateSoloLobbySettings(profile.DisplayName, worldSettings),
            }));
            Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
            {
                PlayerId = profile.PlayerId,
                LobbyId = lobby.Lobby.LobbyId,
                TargetPlayerId = profile.PlayerId,
                CharacterId = createdCharacter.CharacterId,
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
            }));
            var gameId = started.GameId;

            // 1. Starts in a generated starting settlement with generated NPCs, merchants, and an overland exit.
            var snapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                ProjectionMode = SceneProjectionMode.LayerSlice2D,
            }));
            Assert.Equal(GameViewMode.LocalScene, snapshot.ViewMode);
            Assert.StartsWith("scene-", snapshot.SceneId, StringComparison.Ordinal);
            Assert.NotEmpty(snapshot.Npcs);
            Assert.All(snapshot.Npcs, npc => Assert.StartsWith("civic-npc-", npc.NpcId, StringComparison.Ordinal));
            Assert.NotEmpty(snapshot.Merchants);
            Assert.All(snapshot.Merchants, merchant => Assert.StartsWith("civic-merchant-", merchant.MerchantId, StringComparison.Ordinal));
            Assert.Contains(snapshot.Exits, exit => exit.TargetSceneId == "overland");
            Assert.DoesNotContain(snapshot.Npcs, npc => npc.NpcId.Contains("watchtower", StringComparison.OrdinalIgnoreCase));
            var settlementSlice = LocalScenePresenter.BuildSliceView(snapshot);
            Assert.NotEmpty(settlementSlice.Grid);
            Assert.Contains(settlementSlice.Grid.SelectMany(row => row), cell => cell == '@');
            Assert.Contains("Z=0", LocalScenePresenter.BuildSliceIndicator(snapshot));
            var generatedSceneSignature = string.Join('|', snapshot.Npcs.OrderBy(n => n.NpcId).Select(n => $"{n.NpcId}:{n.Name}"));

            var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
            var world = runtime.TryGetWorldRuntime(gameId);
            Assert.NotNull(world);
            var content = session.EffectiveContent ?? runtime.Content;
            Assert.Equal(CoreProtectedContent.DefaultProceduralCampaignId, session.CampaignId);
            Assert.Equal(seed, session.WorldSeed ?? 0UL);
            Assert.DoesNotContain(content.Scenes.Keys, id => id.Contains("watchtower", StringComparison.OrdinalIgnoreCase));

            // 2. Generated NPC dialogue, radiant quest accept/progress/turn-in, and journal integration.
            var actorId = session.State.Party.Active[0].CharacterId;
            SceneNpcSnapshotMessage? giver = null;
            foreach (var npc in snapshot.Npcs)
            {
                var dialogue = world!.FindGeneratedDialogue(npc.NpcId);
                if (dialogue is null ||
                    !content.DialogueArchetypes.TryGetValue(dialogue.ArchetypeId, out var archetype) ||
                    !(archetype.RequiresQuestTemplate ||
                      (archetype.EligibleQuestTemplateCategories is { Count: > 0 }) ||
                      (archetype.EligibleQuestTemplateIds is { Count: > 0 })))
                {
                    continue;
                }

                if (world.PrepareRadiantOffer(session.State, session.State.Characters[actorId], content, npc.NpcId) is not null)
                {
                    giver = npc;
                    break;
                }
            }

            Assert.True(
                giver is not null,
                $"No radiant quest giver among {snapshot.Npcs.Length} NPCs: " +
                string.Join(", ", snapshot.Npcs.Select(n =>
                {
                    var dialogue = world!.FindGeneratedDialogue(n.NpcId);
                    return $"{n.NpcId}:{dialogue?.ArchetypeId ?? "none"}";
                })));
            var positions = new Dictionary<Guid, GridPosition>(session.State.Exploration!.Positions)
            {
                [actorId] = new GridPosition(giver!.X, giver.Y, giver.Z),
            };
            session.SetState(
                session.State with { Exploration = session.State.Exploration with { Positions = positions } },
                markDirty: false);

            var dialogueResponse = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new StartDialogueRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                NpcId = giver.NpcId,
            }));
            Assert.DoesNotContain("{npc.", dialogueResponse.Text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("{settlement.", dialogueResponse.Text, StringComparison.OrdinalIgnoreCase);
            var detailChoice = dialogueResponse.Choices.FirstOrDefault(choice => !choice.EndsDialogue && choice.ChoiceId != "radiant-turn-in");
            Assert.NotNull(detailChoice);
            var details = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new ChooseDialogueOptionRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                DialogueId = dialogueResponse.DialogueId,
                ChoiceId = detailChoice!.ChoiceId,
            }));
            Assert.DoesNotContain("{quest.", details.Text, StringComparison.OrdinalIgnoreCase);
            var acceptChoice = details.Choices.FirstOrDefault(choice => string.Equals(choice.ChoiceId, "accept", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(acceptChoice);
            _ = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new ChooseDialogueOptionRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                DialogueId = details.DialogueId,
                ChoiceId = acceptChoice!.ChoiceId,
            }));
            Assert.Empty(world!.PendingRadiantOffers);
            var quest = Assert.Single(world.RadiantQuests.Values, item => item.Status == RadiantQuestStatus.Active);
            Assert.StartsWith("radiant-", quest.QuestId, StringComparison.Ordinal);

            var activeJournal = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            // Starting kits now expand into real inventory (#109), so a collect quest can be satisfied immediately
            // when the journal syncs against carried items; either active or ready-to-turn-in is valid here.
            Assert.Contains(activeJournal.Quests, entry => entry.QuestId == quest.QuestId && (entry.Status == "Active" || entry.Status == "ReadyToTurnIn"));

            var state = session.State;
            var actor = state.Characters[actorId];
            var progressFeedback = new List<string>();
            foreach (var objective in quest.Objectives.Where(item => !item.Optional))
            {
                var target = quest.FindTarget(objective.TargetSlotId)!;
                switch (objective.ObjectiveType)
                {
                    case QuestTemplateObjectiveType.Kill:
                        for (var i = 0; i < objective.RequiredCount; i++)
                        {
                            (state, actor) = world.ApplyRadiantEvent(
                                new RadiantQuestEvent(RadiantQuestEventKind.MonsterKilled, target.TargetId),
                                state,
                                actor,
                                content,
                                progressFeedback);
                        }

                        break;
                    case QuestTemplateObjectiveType.Clear:
                        (state, actor) = world.RecordSiteCleared(target.SceneId ?? target.TargetId, state, actor, content, progressFeedback);
                        break;
                    case QuestTemplateObjectiveType.Visit:
                        (state, actor) = world.RecordSceneVisited(target.SceneId ?? target.TargetId, state, actor, content, progressFeedback);
                        break;
                    case QuestTemplateObjectiveType.Investigate:
                        (state, actor) = world.RecordInvestigation(target.SceneId ?? target.TargetId, state, actor, content, progressFeedback);
                        break;
                    case QuestTemplateObjectiveType.Collect:
                        actor = actor with
                        {
                            Inventory = InventoryRules.AddItem(actor.Inventory, content.Items, target.TargetId, objective.RequiredCount).Inventory,
                        };
                        state = state with { Characters = new Dictionary<Guid, Character>(state.Characters) { [actorId] = actor } };
                        (state, actor) = world.SyncRadiantInventory(state, actor, content, progressFeedback);
                        break;
                    case QuestTemplateObjectiveType.Deliver:
                    case QuestTemplateObjectiveType.Talk:
                        (state, actor) = world.RecordNpcInteracted(target.TargetId, state, actor, content, progressFeedback);
                        break;
                    default:
                        (state, actor) = world.ApplyRadiantEvent(
                            new RadiantQuestEvent(RadiantQuestEventKind.ExplicitProgress, ObjectiveId: objective.ObjectiveId),
                            state,
                            actor,
                            content,
                            progressFeedback);
                        break;
                }
            }

            session.SetState(state, markDirty: false);
            Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, world.RadiantQuests[quest.QuestId].Status);
            var turnInDialogue = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new StartDialogueRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                NpcId = giver.NpcId,
            }));
            Assert.Contains(turnInDialogue.Choices, choice => choice.ChoiceId == "radiant-turn-in");
            var turnedIn = Assert.IsType<DialogueStateResponse>(await client.SendAsync(new ChooseDialogueOptionRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                DialogueId = turnInDialogue.DialogueId,
                ChoiceId = "radiant-turn-in",
            }));
            Assert.True(turnedIn.Ended);
            Assert.Contains(turnedIn.Feedback, line => line.Contains("Quest Reward", StringComparison.OrdinalIgnoreCase));
            var completedJournal = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            Assert.Contains(completedJournal.Quests, entry => entry.QuestId == quest.QuestId && entry.Status == "Completed");

            // 3. Working local overland exit routes to the overland map via TUI exit request mapping.
            snapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                ProjectionMode = SceneProjectionMode.LayerSlice2D,
            }));
            var overlandExit = snapshot.Exits.First(exit => exit.TargetSceneId == "overland");
            var exitRequest = OverlandPlayController.BuildExitRequest(profile.PlayerId, gameId, overlandExit);
            Assert.IsType<OverlandLeaveToOverlandRequest>(exitRequest);
            var leaveResponse = Assert.IsType<OverlandActionResponse>(await client.SendAsync(exitRequest));
            Assert.True(leaveResponse.Success, leaveResponse.Message);
            Assert.Equal(GameViewMode.Overland, leaveResponse.Snapshot!.ViewMode);
            Assert.NotNull(leaveResponse.Overland);
            var overland = leaveResponse.Overland!;
            Assert.Equal(worldName, overland.WorldName);
            Assert.Equal(24, overland.Width);
            Assert.Equal(24, overland.Height);
            Assert.NotEmpty(overland.Tiles);
            Assert.True(overland.Tiles.Length < overland.Width * overland.Height);
            Assert.Contains(overland.Sites, site => site.IsStartingSite);
            Assert.DoesNotContain(overland.Sites, site => site.Name.Contains("watchtower", StringComparison.OrdinalIgnoreCase));
            var overlandViewport = OverlandMapView.BuildViewport(overland, 80, 24);
            Assert.Contains(overlandViewport.Cells.SelectMany(row => row), cell => cell.IsParty && cell.Glyph == '@');

            var controller = new OverlandPlayController();
            Assert.Equal(OverlandTravelPace.Normal, controller.Pace);

            // 4. Free directional exploration with the TUI controller changes position and lifts fog.
            OverlandActionResponse? exploreResponse = null;
            foreach (var (dx, dy) in new[] { (1, 0), (0, 1), (-1, 0), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) })
            {
                var explore = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                    controller.BuildExploreRequest(profile.PlayerId, gameId, dx, dy)));
                if (explore.Success)
                {
                    exploreResponse = explore;
                    break;
                }
            }

            Assert.NotNull(exploreResponse);
            Assert.False(exploreResponse!.EncounterTriggered);
            Assert.NotNull(exploreResponse.Overland);
            overland = exploreResponse.Overland!;
            var previousPosition = leaveResponse.Overland.PartyPosition;
            Assert.True(
                overland.PartyPosition.X != previousPosition.X ||
                overland.PartyPosition.Y != previousPosition.Y);

            // 5. Wilderness drop-in via TUI controller enters a generated clearing and returns to overland.
            var dropInResponse = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                controller.BuildDropInRequest(profile.PlayerId, gameId, overland)));
            Assert.True(dropInResponse.Success, dropInResponse.Message);
            Assert.StartsWith("wilderness-", dropInResponse.EnteredSceneId, StringComparison.Ordinal);
            Assert.Equal(GameViewMode.LocalScene, dropInResponse.Snapshot!.ViewMode);
            Assert.Equal(dropInResponse.EnteredSceneId, dropInResponse.Snapshot.SceneId);
            var clearingSlice = LocalScenePresenter.BuildSliceView(dropInResponse.Snapshot);
            Assert.Equal(dropInResponse.Snapshot.ActiveZ, clearingSlice.ActiveZ);
            var returnResponse = Assert.IsType<OverlandActionResponse>(await client.SendAsync(new OverlandLeaveToOverlandRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            Assert.True(returnResponse.Success, returnResponse.Message);
            overland = returnResponse.Overland!;

            // 6. One-action destination travel to a discovered site.
            var destinations = OverlandMapView.GetTravelDestinations(overland);
            if (destinations.Count == 0)
            {
                overland = await ExploreToDiscoverAnotherSiteAsync(client, profile.PlayerId, gameId, controller, runtime, content, gameId, overland);
                destinations = OverlandMapView.GetTravelDestinations(overland);
            }

            Assert.NotEmpty(destinations);
            var travelTarget = destinations[0];
            var travelResponse = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                controller.BuildTravelRequest(profile.PlayerId, gameId, travelTarget.SiteId)));
            Assert.True(travelResponse.Success, travelResponse.Message);
            Assert.True(travelResponse.Arrived);
            Assert.False(travelResponse.EncounterTriggered);
            overland = travelResponse.Overland!;
            Assert.Equal(travelTarget.X, overland.PartyPosition.X);
            Assert.Equal(travelTarget.Y, overland.PartyPosition.Y);

            // 7. Discover and enter an adventure site, then trigger and win a dungeon encounter through protocol actions.
            var adventureSite = overland.Sites.FirstOrDefault(site =>
                !site.IsSettlement &&
                !(overland.PartyPosition.X == site.X && overland.PartyPosition.Y == site.Y));
            if (adventureSite is null)
            {
                overland = await ExploreToNearestAdventureSiteAsync(
                    client,
                    profile.PlayerId,
                    runtime,
                    content,
                    gameId,
                    controller,
                    overland);
                adventureSite = overland.Sites.FirstOrDefault(site => !site.IsSettlement);
            }

            Assert.NotNull(adventureSite);
            if (overland.PartyPosition.X != adventureSite!.X || overland.PartyPosition.Y != adventureSite.Y)
            {
                var adventureTravel = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                    controller.BuildTravelRequest(profile.PlayerId, gameId, adventureSite.SiteId)));
                Assert.True(adventureTravel.Success, adventureTravel.Message);
                Assert.True(adventureTravel.Arrived);
                Assert.False(adventureTravel.EncounterTriggered);
                overland = adventureTravel.Overland!;
            }

            var enterResponse = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                controller.BuildEnterSiteRequest(profile.PlayerId, gameId, adventureSite.SiteId)));
            Assert.True(enterResponse.Success, enterResponse.Message);
            Assert.Equal(adventureSite.SiteId, enterResponse.EnteredSceneId);
            Assert.Equal(GameViewMode.LocalScene, enterResponse.Snapshot!.ViewMode);
            Assert.Equal(adventureSite.SiteId, enterResponse.Snapshot.SceneId);

            session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
            content = session.EffectiveContent ?? runtime.Content;
            var realMap = world.OverlandMap!;
            var realSite = realMap.Sites[adventureSite.SiteId];
            var generated = DungeonGenerator.GenerateForSite(realMap, realSite, content).Value;
            Assert.NotNull(generated);
            Assert.NotEmpty(generated!.EncounterZones);
            var zone = generated.EncounterZones[0];
            var room = generated.Rooms.Single(r => string.Equals(r.RoomId, zone.RoomId, StringComparison.OrdinalIgnoreCase));
            var siteScene = content.Scenes[adventureSite.SiteId];
            var startCell = zone.SpawnPosition;
            var moveTarget = FindAdjacentWalkableRoomCell(siteScene, room, startCell);
            Assert.NotNull(moveTarget);
            var actorPosition = new Dictionary<Guid, GridPosition>(session.State.Exploration!.Positions)
            {
                [actorId] = startCell,
            };
            session.SetState(
                session.State with { Exploration = session.State.Exploration with { Positions = actorPosition } },
                markDirty: false);
            var encounterMove = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationMoveRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                Dx = moveTarget!.Value.X - startCell.X,
                Dy = moveTarget.Value.Y - startCell.Y,
                Dz = moveTarget.Value.Z - startCell.Z,
            }));
            Assert.True(encounterMove.Success, encounterMove.Message);
            Assert.True(encounterMove.Snapshot.InCombat);
            Assert.NotNull(encounterMove.Snapshot.Combat);
            Assert.Contains(encounterMove.Snapshot.Combat!.Combatants, combatant => !combatant.IsPlayerCharacter && !combatant.IsDead);
            Assert.Contains("Encounter", encounterMove.Message, StringComparison.OrdinalIgnoreCase);
            Assert.True(world.IsSceneMarkerCleared(adventureSite.SiteId, zone.ZoneId));

            // Weaken the encounter through a server test seam, then resolve it with a real combat attack request.
            session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
            var combat = session.State.ActiveCombat!;
            var playerCombatant = combat.Combatants.Values.Single(c => c.IsPlayerCharacter);
            var enemies = combat.Combatants.Values.Where(c => !c.IsPlayerCharacter).OrderBy(c => c.Id).ToArray();
            var survivingEnemy = enemies[0];
            var updatedCombatants = new Dictionary<Guid, CombatantState>(combat.Combatants);
            foreach (var enemy in enemies.Skip(1))
            {
                updatedCombatants[enemy.Id] = enemy with { Hp = 0, IsDead = true };
            }

            updatedCombatants[survivingEnemy.Id] = survivingEnemy with
            {
                Hp = 1,
                ArmorClass = 5,
                Position = new GridPosition(playerCombatant.Position.X + 1, playerCombatant.Position.Y, playerCombatant.Position.Z),
            };
            session.SetState(
                session.State with
                {
                    ActiveCombat = combat with
                    {
                        Combatants = updatedCombatants,
                        CurrentTurnIndex = combat.InitiativeOrder.ToList().IndexOf(playerCombatant.Id),
                    },
                },
                markDirty: false);
            var attackResponse = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatAttackRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                TargetId = survivingEnemy.Id,
            }));
            Assert.True(attackResponse.Success, attackResponse.Message);
            Assert.False(attackResponse.Snapshot.InCombat);
            Assert.Contains("Combat ended", attackResponse.Message, StringComparison.OrdinalIgnoreCase);
            var clearedMarkerCaptured = runtime.TryGetWorldRuntime(gameId)!.IsSceneMarkerCleared(adventureSite.SiteId, adventureSite.SiteId);
            Assert.True(clearedMarkerCaptured);

            // Leave the generated site through its overland exit.
            var siteExit = attackResponse.Snapshot.Exits.First(exit => exit.TargetSceneId == "overland");
            var siteLeave = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                OverlandPlayController.BuildExitRequest(profile.PlayerId, gameId, siteExit)));
            Assert.True(siteLeave.Success, siteLeave.Message);
            Assert.Equal(GameViewMode.Overland, siteLeave.Snapshot!.ViewMode);
            overland = siteLeave.Overland!;
            var preSaveFingerprint = BuildMapFingerprint(overland);
            var preSaveSiteSignature = BuildSiteSignature(overland);
            var preSavePosition = overland.PartyPosition;

            // 8. Save and reload restores the same generated world, position, fog state, and completed radiant quest.
            var saveResponse = await client.SendAsync(new SaveGameRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                SaveId = $"playtest-{seed}",
                DisplayName = $"{worldName} Playtest",
            });
            Assert.True(
                saveResponse is SaveCompletedEvent,
                saveResponse is SaveFailedEvent failure ? $"{failure.Code}: {failure.Message}" : saveResponse.GetType().Name);
            var leaveForReload = Assert.IsType<LeaveGameResponse>(await client.SendAsync(new LeaveGameRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            Assert.True(leaveForReload.Success);
            var restored = Assert.IsType<GameRestoredEvent>(await client.SendAsync(new LoadGameRequest
            {
                PlayerId = profile.PlayerId,
                SaveId = $"playtest-{seed}",
            }));
            gameId = restored.GameId;
            var restoredSnapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                ProjectionMode = SceneProjectionMode.LayerSlice2D,
            }));
            Assert.Equal(GameViewMode.Overland, restoredSnapshot.ViewMode);
            Assert.Null(restoredSnapshot.SceneId);
            Assert.Equal(preSavePosition.X, restoredSnapshot.OverlandPosition?.X);
            Assert.Equal(preSavePosition.Y, restoredSnapshot.OverlandPosition?.Y);
            var restoredMapResponse = Assert.IsType<OverlandMapResponse>(await client.SendAsync(new GetOverlandMapRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            Assert.Equal(preSaveFingerprint, BuildMapFingerprint(restoredMapResponse.Overland));
            Assert.Equal(preSaveSiteSignature, BuildSiteSignature(restoredMapResponse.Overland));
            var restoredWorld = runtime.TryGetWorldRuntime(gameId);
            Assert.NotNull(restoredWorld);
            Assert.Equal(seed, runtime.Sessions.Values.Single(s => s.State.GameId == gameId).WorldSeed ?? 0UL);
            var restoredJournal = Assert.IsType<QuestJournalResponse>(await client.SendAsync(new GetQuestJournalRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            Assert.Contains(restoredJournal.Quests, entry => entry.QuestId == quest.QuestId && entry.Status == "Completed");
            Assert.Equal(RadiantQuestStatus.Completed, restoredWorld!.RadiantQuests[quest.QuestId].Status);

            await server.StopAsync();
            return new SeedPlaytestResult(
                worldName,
                preSaveFingerprint,
                BuildMapFingerprint(restoredMapResponse.Overland),
                preSaveSiteSignature,
                generatedSceneSignature,
                quest.QuestId);
        }
        finally
        {
            try
            {
                if (Directory.Exists(dataDir))
                {
                    Directory.Delete(dataDir, recursive: true);
                }
            }
            catch (IOException)
            {
            }
        }
    }

    private static async Task<OverlandMapSnapshotMessage> ExploreToDiscoverAnotherSiteAsync(
        GameServerClient client,
        Guid playerId,
        Guid gameId,
        OverlandPlayController controller,
        GameServerRuntime runtime,
        GameContent content,
        Guid sessionGameId,
        OverlandMapSnapshotMessage map)
    {
        var world = runtime.TryGetWorldRuntime(sessionGameId)!;
        var realMap = world.OverlandMap!;
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == sessionGameId);
        var actorId = session.State.Party.Active[0].CharacterId;
        var start = session.State.ProceduralWorld!.PartyOverlandPosition!.Value;
        var candidate = realMap.Sites.Values
            .Where(site => site.X != start.X || site.Y != start.Y)
            .OrderBy(site => Math.Max(Math.Abs(site.X - start.X), Math.Abs(site.Y - start.Y)))
            .FirstOrDefault();
        if (candidate is null)
        {
            return map;
        }

        var path = OverlandTravelRules.FindPath(realMap, content, start.X, start.Y, candidate.X, candidate.Y);
        if (path is null)
        {
            return map;
        }

        foreach (var step in path)
        {
            var current = session.State.ProceduralWorld!.PartyOverlandPosition!.Value;
            var dx = step.X - current.X;
            var dy = step.Y - current.Y;
            if (dx == 0 && dy == 0)
            {
                continue;
            }

            var response = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                controller.BuildExploreRequest(playerId, gameId, dx, dy)));
            Assert.True(response.Success, response.Message);
            Assert.False(response.EncounterTriggered);
            map = response.Overland!;
            session = runtime.Sessions.Values.Single(s => s.State.GameId == sessionGameId);
            if (OverlandMapView.GetTravelDestinations(map).Count > 0)
            {
                break;
            }
        }

        _ = actorId;
        return map;
    }

    private static async Task<OverlandMapSnapshotMessage> ExploreToNearestAdventureSiteAsync(
        GameServerClient client,
        Guid playerId,
        GameServerRuntime runtime,
        GameContent content,
        Guid sessionGameId,
        OverlandPlayController controller,
        OverlandMapSnapshotMessage map)
    {
        var world = runtime.TryGetWorldRuntime(sessionGameId)!;
        var realMap = world.OverlandMap!;
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == sessionGameId);
        var initialStart = session.State.ProceduralWorld!.PartyOverlandPosition!.Value;
        var candidates = realMap.Sites.Values
            .Where(site => !site.IsSettlement)
            .OrderBy(site => Math.Max(Math.Abs(site.X - initialStart.X), Math.Abs(site.Y - initialStart.Y)))
            .ToArray();
        foreach (var candidate in candidates)
        {
            var start = runtime.Sessions.Values.Single(s => s.State.GameId == sessionGameId)
                .State.ProceduralWorld!.PartyOverlandPosition!.Value;
            var path = OverlandTravelRules.FindPath(realMap, content, start.X, start.Y, candidate.X, candidate.Y);
            if (path is null)
            {
                continue;
            }

            foreach (var step in path)
            {
                var current = runtime.Sessions.Values.Single(s => s.State.GameId == sessionGameId)
                    .State.ProceduralWorld!.PartyOverlandPosition!.Value;
                var dx = step.X - current.X;
                var dy = step.Y - current.Y;
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                var response = Assert.IsType<OverlandActionResponse>(await client.SendAsync(
                    controller.BuildExploreRequest(playerId, sessionGameId, dx, dy)));
                Assert.True(response.Success, response.Message);
                Assert.False(response.EncounterTriggered);
                map = response.Overland!;
                if (map.Sites.Any(site => !site.IsSettlement))
                {
                    return map;
                }
            }
        }

        return map;
    }

    private static GridPosition? FindAdjacentWalkableRoomCell(
        SceneDefinition scene,
        SiteRoom room,
        GridPosition origin)
    {
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) })
        {
            var x = origin.X + dx;
            var y = origin.Y + dy;
            if (x < room.X || x >= room.X + room.Width || y < room.Y || y >= room.Y + room.Height)
            {
                continue;
            }

            var cell = new GridPosition(x, y, room.Z);
            if (!ExplorationRules.IsBlockingTerrain(scene, x, y, room.Z))
            {
                return cell;
            }
        }

        for (var y = room.Y; y < room.Y + room.Height; y++)
        {
            for (var x = room.X; x < room.X + room.Width; x++)
            {
                var cell = new GridPosition(x, y, room.Z);
                if (cell != origin && !ExplorationRules.IsBlockingTerrain(scene, x, y, room.Z))
                {
                    return cell;
                }
            }
        }

        return null;
    }

    private static string BuildMapFingerprint(OverlandMapSnapshotMessage map)
        => string.Join(
            ";",
            map.Tiles
                .OrderBy(tile => tile.Y)
                .ThenBy(tile => tile.X)
                .Select(tile => $"{tile.X},{tile.Y}:{tile.Visibility}:{tile.BiomeId}:{tile.Elevation:0.0000}:{tile.HasRiver}:{tile.RoadKind}:{tile.DangerTier}"));

    private static string BuildSiteSignature(OverlandMapSnapshotMessage map)
        => string.Join(
            ";",
            map.Sites
                .OrderBy(site => site.SiteId, StringComparer.Ordinal)
                .Select(site => $"{site.SiteId}:{site.Name}:{site.SiteKind}:{site.X},{site.Y}:{site.DangerTier}"));

    private static async Task<CharacterCreatedMessage> CreateFighterAsync(
        GameServerClient client,
        Guid playerId,
        string name)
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
        return await client.CompleteCreationAsync(playerId, name, "LawfulGood");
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

    private sealed record SeedPlaytestResult(
        string WorldName,
        string WorldFingerprint,
        string MapAfterReloadFingerprint,
        string DiscoveredSiteSignature,
        string GeneratedSceneSignature,
        string QuestId);
}

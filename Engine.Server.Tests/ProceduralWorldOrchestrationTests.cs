// <copyright file="ProceduralWorldOrchestrationTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Xunit;

/// <summary>
/// Verifies procedural world lobby creation, overland protocol/snapshot orchestration, travel/exploration,
/// encounter interruption/continuation, generated local scene transitions, and deterministic save restore.
/// </summary>
public sealed class ProceduralWorldOrchestrationTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), $"3drpg-overland-tests-{Guid.NewGuid():N}");

    public ProceduralWorldOrchestrationTests()
    {
        Directory.CreateDirectory(this.tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(this.tempDir))
        {
            try
            {
                Directory.Delete(this.tempDir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    [Fact]
    public async Task ProceduralLobby_UsesNestedWorldCreationExposesPresetsAndStartsInGeneratedSettlement()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "preset and options",
            new LobbySettingsMessage
            {
                Name = "Procedural World Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Ashen Test",
                    WorldgenPresetId = "raider-gauntlet",
                    WorldSize = (int)WorldSize.Small,
                    Options = new WorldGenerationOptionsMessage
                    {
                        SettlementDensity = 0.85,
                        MonsterAbundance = 1.0,
                        WildlifeAbundance = 1.0,
                    },
                },
            },
            includeGameIdOnly: true);
        Assert.NotEqual(Guid.Empty, gameId);

        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        Assert.Equal("Ashen Test", session.WorldName);
        Assert.Equal(424242UL, session.WorldSeed);
        Assert.Equal("wilds-borderlands", session.WorldgenThemeId);
        Assert.Equal("raider-gauntlet", session.WorldgenPresetId);
        Assert.NotNull(session.State.ProceduralWorld);
        Assert.Equal(424242UL, session.State.ProceduralWorld!.WorldSeed);
        Assert.Equal("wilds-borderlands", session.State.ProceduralWorld.ThemeId);
        Assert.Equal("raider-gauntlet", session.State.ProceduralWorld.PresetId);
        Assert.Equal(WorldSize.Small, session.State.ProceduralWorld.GenerationOptions.Size);
        Assert.Equal(0.85, session.State.ProceduralWorld.GenerationOptions.SettlementDensity, 3);
        Assert.NotNull(session.State.ProceduralWorld.PartyOverlandPosition);
        Assert.NotNull(session.State.CurrentSceneId);
        Assert.StartsWith("scene-", session.State.CurrentSceneId, StringComparison.Ordinal);
        Assert.True(session.EffectiveContent!.Scenes.ContainsKey(session.State.CurrentSceneId!));
        var settlementScene = session.EffectiveContent.Scenes[session.State.CurrentSceneId!];
        Assert.NotNull(settlementScene.Layers);
        Assert.NotEmpty(settlementScene.Layers);

        var snapshot = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            ProjectionMode = SceneProjectionMode.Full3D,
        }));
        Assert.Equal(GameViewMode.LocalScene, snapshot.ViewMode);
        Assert.Equal(session.State.CurrentSceneId, snapshot.SceneId);
        Assert.NotEmpty(snapshot.Layers);
        Assert.NotEmpty(snapshot.Npcs);
        Assert.All(snapshot.Npcs, n => Assert.StartsWith("civic-npc-", n.NpcId, StringComparison.Ordinal));
        Assert.NotEmpty(snapshot.Merchants);
        Assert.All(snapshot.Merchants, m => Assert.StartsWith("civic-merchant-", m.MerchantId, StringComparison.Ordinal));
        Assert.Contains(snapshot.Exits, e => e.TargetSceneId == "overland");

        var packs = Assert.IsType<ListContentPacksResponse>(await runtime.HandleAsync(new ListContentPacksRequest
        {
            PlayerId = profile.PlayerId,
        }));
        var generator = Assert.Single(packs.Packs, p => p.Id == CoreProtectedContent.DefaultProceduralCampaignId);
        Assert.Equal("procedural", generator.WorldMode);
        Assert.Contains("wilds-borderlands", generator.WorldgenThemeIds);
        Assert.Contains("frostbound-reaches", generator.WorldgenThemeIds);
        Assert.Contains(generator.WorldgenPresets, p => p.Id == "raider-gauntlet" && p.Seed == 424242UL);
        Assert.Contains(generator.WorldgenPresets, p => p.Id == "frozen-frontier" && p.ThemeId == "frostbound-reaches");

        // Additive validation errors
        var badPreset = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Bad Preset",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldgenPresetId = "does-not-exist",
                },
            },
        }));
        Assert.Equal("invalid_worldgen_preset", badPreset.Code);

        var badTheme = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Bad Theme",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldgenThemeId = "not-a-theme",
                },
            },
        }));
        Assert.Equal("invalid_worldgen_theme", badTheme.Code);

        var badSize = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Bad Size",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldSize = 99,
                },
            },
        }));
        Assert.Equal("invalid_world_size", badSize.Code);

        var badOptions = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Bad Options",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    Options = new WorldGenerationOptionsMessage { WaterCoverage = 5.0 },
                },
            },
        }));
        Assert.Equal("invalid_worldgen_options", badOptions.Code);
    }

    [Fact]
    public async Task OverlandProtocol_ExposesSparseFogOfWarTravelExploreDropInAndEncounterContinuation()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "overland",
            new LobbySettingsMessage
            {
                Name = "Overland Protocol Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Testing Frontier",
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
                },
            },
            includeGameIdOnly: true);

        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var startingSceneId = session.State.CurrentSceneId!;
        var startingSiteId = startingSceneId["scene-".Length..];

        var mapResponse = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var overland = mapResponse.Overland;
        Assert.Equal("Testing Frontier", overland.WorldName);
        Assert.Equal("wilds-borderlands", overland.ThemeId);
        Assert.Equal(16, overland.Width);
        Assert.Equal(16, overland.Height);
        Assert.True(overland.Tiles.Length > 0);
        Assert.True(overland.Tiles.Length < overland.Width * overland.Height);
        Assert.All(overland.Tiles, tile =>
        {
            Assert.NotEqual("Unexplored", tile.Visibility);
            Assert.InRange(tile.Elevation, 0.0, 1.0);
            Assert.False(string.IsNullOrWhiteSpace(tile.BiomeId));
            Assert.False(string.IsNullOrWhiteSpace(tile.BiomeName));
        });
        Assert.Contains(overland.Sites, site => site.SiteId == startingSiteId && site.IsStartingSite);
        var discoveredIds = overland.Sites.Select(s => s.SiteId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(overland.Routes, route =>
        {
            Assert.Contains(route.FromSiteId, discoveredIds);
            Assert.Contains(route.ToSiteId, discoveredIds);
            Assert.NotEmpty(route.Path);
        });
        var startPosition = overland.PartyPosition;

        // Leave starting settlement to overland map.
        var leave = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(leave.Success, leave.Message);
        Assert.Equal(GameViewMode.Overland, leave.Snapshot!.ViewMode);
        Assert.Null(leave.Snapshot.SceneId);
        Assert.NotNull(leave.Overland);
        Assert.Equal(startPosition.X, leave.Overland!.PartyPosition.X);
        Assert.Equal(startPosition.Y, leave.Overland.PartyPosition.Y);

        // Travel/Explore/drop-in require overland mode; enter site returns to local scene.
        var enter = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandEnterSiteRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SiteId = startingSiteId,
        }));
        Assert.True(enter.Success, enter.Message);
        Assert.Equal(startingSceneId, enter.EnteredSceneId);
        Assert.Equal(GameViewMode.LocalScene, enter.Snapshot!.ViewMode);
        Assert.Equal(startingSceneId, enter.Snapshot.SceneId);

        var travelWhileInScene = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            TargetSiteId = startingSiteId,
        }));
        Assert.False(travelWhileInScene.Success);
        Assert.Equal("must_be_on_overland", travelWhileInScene.Code);

        var leaveAgain = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(leaveAgain.Success);

        // Drop-in at current tile creates deterministic wilderness clearing.
        var dropIn = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandDropInRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            X = startPosition.X,
            Y = startPosition.Y,
        }));
        Assert.True(dropIn.Success, dropIn.Message);
        Assert.NotNull(dropIn.EnteredSceneId);
        Assert.StartsWith("wilderness-", dropIn.EnteredSceneId, StringComparison.Ordinal);
        Assert.Equal(GameViewMode.LocalScene, dropIn.Snapshot!.ViewMode);
        Assert.Equal(dropIn.EnteredSceneId, dropIn.Snapshot.SceneId);

        var badDropIn = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandDropInRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            X = startPosition.X + 1,
        }));
        Assert.False(badDropIn.Success);
        Assert.Equal("must_be_on_overland", badDropIn.Code);

        var leaveClearing = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(leaveClearing.Success);

        // Explore requests are one 8-way step and lift fog of war.
        var beforeExplore = leaveClearing.Overland!.Tiles.Length;
        OverlandActionResponse? exploreSuccess = null;
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
        {
            var explore = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandExploreRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                Dx = dx,
                Dy = dy,
            }));
            if (explore.Success)
            {
                exploreSuccess = explore;
                Assert.True(explore.ElapsedSeconds > 0);
                break;
            }
        }

        Assert.NotNull(exploreSuccess);
        if (!exploreSuccess!.EncounterTriggered)
        {
            Assert.True(exploreSuccess.Overland!.Tiles.Length >= beforeExplore);
        }
        else
        {
            // Encounter triggered on first explore; clear combat to return to overland for travel test.
            session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
            var clearEncounter = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            if (!clearEncounter.Success && clearEncounter.Code == "in_combat")
            {
                session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
            }
        }

        // Ensure we are on overland mode before travel tests.
        if (session.State.CurrentSceneId is not null)
        {
            session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
            _ = await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            });
        }

        // Travel directly to the nearest other discovered site and find an encounter interruption deterministically.
        OverlandActionResponse? encounterResponse = null;
        var currentMap = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var targetSite = currentMap.Overland.Sites
            .Where(s => !string.Equals(s.SiteId, startingSiteId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => Math.Max(Math.Abs(s.X - currentMap.Overland.PartyPosition.X), Math.Abs(s.Y - currentMap.Overland.PartyPosition.Y)))
            .FirstOrDefault();
        if (targetSite is not null)
        {
            for (var attempt = 0; attempt < 12 && encounterResponse is null; attempt++)
            {
                var current = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
                {
                    PlayerId = profile.PlayerId,
                    GameId = gameId,
                }));
                var goToOther = !string.Equals(current.Overland.PartyPosition.X.ToString(), targetSite.X.ToString(), StringComparison.Ordinal) ||
                                current.Overland.PartyPosition.Y != targetSite.Y;
                var destination = goToOther
                    ? targetSite
                    : current.Overland.Sites.First(s => string.Equals(s.SiteId, startingSiteId, StringComparison.OrdinalIgnoreCase));
                var travel = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandTravelRequest
                {
                    PlayerId = profile.PlayerId,
                    GameId = gameId,
                    TargetSiteId = destination.SiteId,
                    TravelPace = OverlandTravelPace.Normal,
                }));
                if (!travel.Success)
                {
                    break;
                }

                if (travel.EncounterTriggered)
                {
                    encounterResponse = travel;
                    break;
                }

                Assert.True(travel.Arrived);
            }
        }

        Assert.NotNull(encounterResponse);
        Assert.True(encounterResponse!.EncounterTriggered);
        Assert.NotEmpty(encounterResponse.EncounterGroups);
        Assert.True(encounterResponse.Snapshot!.InCombat);
        Assert.NotNull(encounterResponse.EnteredSceneId);
        Assert.StartsWith("wilderness-", encounterResponse.EnteredSceneId, StringComparison.Ordinal);
        Assert.Equal(encounterResponse.EnteredSceneId, encounterResponse.Snapshot.SceneId);
        Assert.NotNull(encounterResponse.PendingTravel);
        Assert.Equal(encounterResponse.EnteredSceneId, encounterResponse.PendingTravel!.EncounterSceneId);
        var encounterSnapshot3D = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            ProjectionMode = SceneProjectionMode.Full3D,
        }));
        Assert.NotEmpty(encounterSnapshot3D.Layers);
        Assert.Contains(encounterSnapshot3D.Layers, layer => layer.Z >= 0);

        var blockedContinue = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandContinueTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.False(blockedContinue.Success);
        Assert.Equal("in_combat", blockedContinue.Code);

        // Persist and restore while travel is interrupted so pending travel survives SQLite save/reload.
        var pendingSave = await runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SaveId = "pending-encounter-save",
            DisplayName = "Pending Encounter",
        });
        Assert.True(
            pendingSave is SaveCompletedEvent,
            pendingSave is SaveFailedEvent pendingFailed ? $"{pendingFailed.Code}: {pendingFailed.Message}" : pendingSave.GetType().Name);
        var pendingLeave = Assert.IsType<LeaveGameResponse>(await runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(pendingLeave.Success);
        var pendingLoad = Assert.IsType<GameRestoredEvent>(await runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "pending-encounter-save",
        }));
        session = runtime.Sessions.Values.Single(s => s.State.GameId == pendingLoad.GameId);
        gameId = pendingLoad.GameId;
        Assert.NotNull(session.State.WorldRuntime?.PendingTravel);
        Assert.Equal(encounterResponse.EnteredSceneId, session.State.WorldRuntime!.PendingTravel!.EncounterSceneId);
        var restoredPendingSnapshot = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal(encounterResponse.EnteredSceneId, restoredPendingSnapshot.PendingTravel?.EncounterSceneId);

        // Resolve encounter combat (test seam: clear active combat) and continue travel to destination.
        session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
        OverlandActionResponse? arrived = null;
        for (var i = 0; i < 12; i++)
        {
            var continued = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandContinueTravelRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            Assert.True(continued.Success, continued.Message);
            if (continued.EncounterTriggered)
            {
                session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
                continue;
            }

            if (continued.Arrived)
            {
                arrived = continued;
                break;
            }
        }

        Assert.NotNull(arrived);
        Assert.Null(arrived!.PendingTravel);
        Assert.Equal(GameViewMode.Overland, arrived.Snapshot!.ViewMode);
        Assert.Null(arrived.Snapshot.SceneId);
    }

    [Fact]
    public async Task ProceduralScene_LegacyOverlandExitAndReplacingPendingTravelWork()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "legacy exit and pending replacement",
            new LobbySettingsMessage
            {
                Name = "Pending Replacement Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Replacement Frontier",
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
                },
            },
            includeGameIdOnly: true);

        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var startingSceneId = session.State.CurrentSceneId!;
        var startingSiteId = startingSceneId["scene-".Length..];
        var legacyExit = Assert.IsType<GameActionResponse>(await runtime.HandleAsync(new ExplorationTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            TargetSceneId = "overland",
        }));
        Assert.True(legacyExit.Success, legacyExit.Message);
        Assert.Equal(GameViewMode.Overland, legacyExit.Snapshot.ViewMode);
        Assert.Null(legacyExit.Snapshot.SceneId);

        var mapResponse = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var overland = mapResponse.Overland;
        var targetSite = overland.Sites
            .Where(s => !string.Equals(s.SiteId, startingSiteId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(s => Math.Max(Math.Abs(s.X - overland.PartyPosition.X), Math.Abs(s.Y - overland.PartyPosition.Y)))
            .First();
        OverlandActionResponse? encounter = null;
        for (var attempt = 0; attempt < 12 && encounter is null; attempt++)
        {
            var current = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            var atTarget = current.Overland.PartyPosition.X == targetSite.X && current.Overland.PartyPosition.Y == targetSite.Y;
            var destination = atTarget
                ? current.Overland.Sites.First(s => string.Equals(s.SiteId, startingSiteId, StringComparison.OrdinalIgnoreCase))
                : targetSite;
            var travel = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandTravelRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                TargetSiteId = destination.SiteId,
                TravelPace = OverlandTravelPace.Normal,
            }));
            Assert.True(travel.Success, travel.Message);
            if (travel.EncounterTriggered)
            {
                encounter = travel;
            }
        }

        Assert.NotNull(encounter);
        Assert.NotNull(encounter!.PendingTravel);
        var oldDestinationLabel = encounter.PendingTravel!.DestinationLabel;
        session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
        var leaveClearing = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(leaveClearing.Success, leaveClearing.Message);
        Assert.NotNull(leaveClearing.PendingTravel);
        Assert.Equal(oldDestinationLabel, leaveClearing.PendingTravel!.DestinationLabel);

        // Starting a different travel replaces the old pending route rather than leaving it stale.
        var startingSite = overland.Sites.Single(s => string.Equals(s.SiteId, startingSiteId, StringComparison.OrdinalIgnoreCase));
        var replacement = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            TargetSiteId = startingSiteId,
            TravelPace = OverlandTravelPace.Fast,
        }));
        Assert.True(replacement.Success, replacement.Message);
        if (replacement.EncounterTriggered)
        {
            Assert.NotNull(replacement.PendingTravel);
            Assert.Equal(OverlandTravelPace.Fast, replacement.PendingTravel!.TravelPace);
            Assert.NotEqual(oldDestinationLabel, replacement.PendingTravel.DestinationLabel);
            Assert.Equal(startingSite.Name, replacement.PendingTravel.DestinationLabel);
        }
        else
        {
            Assert.True(replacement.Arrived);
            Assert.Null(replacement.PendingTravel);
            var staleContinue = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandContinueTravelRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            }));
            Assert.False(staleContinue.Success);
            Assert.Equal("no_pending_travel", staleContinue.Code);
        }
    }

    [Fact]
    public async Task ProceduralWorld_PersistsRuntimeMutationsHiddenInteriorsAndExportsPack()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "persistence",
            new LobbySettingsMessage
            {
                Name = "Procedural Persistence Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Persistence World",
                    WorldgenThemeId = "wilds-borderlands",
                    WorldSeed = 424242UL,
                    WorldSize = (int)WorldSize.Small,
                    Options = new WorldGenerationOptionsMessage
                    {
                        SettlementDensity = 0.85,
                        SiteDensity = 0.75,
                        HazardIntensity = 0.0,
                        MonsterAbundance = 0.0,
                        WildlifeAbundance = 0.0,
                    },
                },
            },
            includeGameIdOnly: true);

        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var content = session.EffectiveContent!;
        var procedural = session.State.ProceduralWorld!;
        var nameRegistry = new NameUniquenessRegistry();
        var map = OverlandGenerator.Generate(
            procedural.WorldSeed,
            content,
            procedural.ThemeId,
            procedural.GenerationOptions,
            procedural.PresetId,
            session.WorldName,
            nameRegistry);
        var worldCivics = CivicsGenerator.GenerateWorldCivics(procedural.WorldSeed, map, content, nameRegistry);
        var customRuntime = SessionWorldRuntime.CreateForProceduralWorld(content, worldCivics, nameRegistry);
        customRuntime.SetOverlandMap(map);
        var startingSite = map.GetStartingSite();
        var settlement = SettlementGenerator.GenerateForSite(map, startingSite, content, customRuntime.CreateNamingContext(content)).Value;
        _ = customRuntime.GetOrGenerateSettlementCivics(startingSite, content, isStartingSite: true);
        var populace = customRuntime.GetOrGenerateSettlementPopulace(startingSite, map, content, isStartingSite: true, settlement);
        Assert.NotEmpty(populace.Npcs);
        Assert.NotEmpty(populace.Merchants);

        var factionId = worldCivics.Factions[0].Id;
        customRuntime.FactionReputations[factionId] = 37;
        var npcId = populace.Npcs[0].NpcId;
        customRuntime.NpcAttitudes[npcId] = NpcAttitude.Hostile;
        var merchantId = populace.Merchants[0].MerchantId;
        var merchantState = customRuntime.Merchants[merchantId];
        merchantState.Copper = 4321;
        var stockItemId = merchantState.Stock.Keys.First();
        merchantState.Stock[stockItemId] = 99;
        runtime.AttachSessionWorldRuntime(gameId, customRuntime);

        // Mutate a local scene (open a door) so the site mutation overlay is populated.
        var sceneId = session.State.CurrentSceneId!;
        var scene = content.Scenes[sceneId];
        var door = scene.Doors.FirstOrDefault();
        Assert.NotNull(door);
        var opened = ExplorationRules.OpenDoor(session.State, content, door!.Id);
        if (!opened.Success)
        {
            var unlocked = ExplorationRules.UnlockDoor(session.State, content, door.Id);
            opened = ExplorationRules.OpenDoor(unlocked.State, content, door.Id);
        }

        Assert.True(opened.Success, opened.Error ?? "Could not open starting scene door.");
        session.SetState(opened.State, markDirty: false);
        var stateRuntime = session.State.WorldRuntime!;
        Assert.Equal(37, stateRuntime.FactionReputations[factionId]);
        Assert.Equal(NpcAttitude.Hostile, stateRuntime.NpcAttitudes[npcId]);
        Assert.Equal(4321, stateRuntime.Merchants[merchantId].Copper);
        Assert.Equal(99, stateRuntime.Merchants[merchantId].Stock[stockItemId]);
        Assert.True(stateRuntime.SceneMutations[sceneId].Doors[door.Id].Open);
        Assert.True(session.State.ProceduralWorld!.RealizedSites[startingSite.SiteId].Mutated);

        // An unvisited discovered settlement is not materialized until entry.
        var discoveredMap = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var otherSettlement = discoveredMap.Overland.Sites.FirstOrDefault(s =>
            s.IsSettlement && !string.Equals(s.SiteId, startingSite.SiteId, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(otherSettlement);
        var otherSceneId = $"scene-{otherSettlement!.SiteId}";
        Assert.False(session.EffectiveContent!.Scenes.ContainsKey(otherSceneId));

        // Capture generated names and uniqueness assignments before saving.
        var savedNameState = customRuntime.NameRegistry.ExportState();
        Assert.True(savedNameState.Assignments.Count > 0);
        var expectedNpcAssignmentKey = $"person|npc/civic-npc-{startingSite.SiteId}-0/name".ToLowerInvariant();
        Assert.Equal(populace.Npcs[0].Name, savedNameState.Assignments[expectedNpcAssignmentKey]);

        var saveResponse = await runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SaveId = "proc-persist",
            DisplayName = "Runtime Persistence",
        });
        Assert.True(
            saveResponse is SaveCompletedEvent,
            saveResponse is SaveFailedEvent failed ? $"{failed.Code}: {failed.Message}" : saveResponse.GetType().Name);
        var persistLeave = Assert.IsType<LeaveGameResponse>(await runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(persistLeave.Success);

        var restored = Assert.IsType<GameRestoredEvent>(await runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "proc-persist",
        }));
        var restoredSession = runtime.Sessions.Values.Single(s => s.State.GameId == restored.GameId);
        var restoredRuntime = restoredSession.State.WorldRuntime!;
        Assert.Equal(37, restoredRuntime.FactionReputations[factionId]);
        Assert.Equal(NpcAttitude.Hostile, restoredRuntime.NpcAttitudes[npcId]);
        Assert.Equal(4321, restoredRuntime.Merchants[merchantId].Copper);
        Assert.Equal(99, restoredRuntime.Merchants[merchantId].Stock[stockItemId]);
        Assert.True(restoredRuntime.SceneMutations[sceneId].Doors[door.Id].Open);
        Assert.True(restoredSession.State.ProceduralWorld!.RealizedSites[startingSite.SiteId].Mutated);

        // Name registry assignments and used scopes survive save/reload so restored entities keep exact names.
        Assert.Equal(savedNameState.Assignments.Count, restoredRuntime.NameUniqueness.Assignments.Count);
        foreach (var (key, value) in savedNameState.Assignments)
        {
            Assert.Equal(value, restoredRuntime.NameUniqueness.Assignments[key]);
        }

        Assert.Equal(savedNameState.UsedNames.Count, restoredRuntime.NameUniqueness.UsedNames.Count);
        foreach (var (scopeKey, names) in savedNameState.UsedNames)
        {
            Assert.Equal(names, restoredRuntime.NameUniqueness.UsedNames[scopeKey]);
        }

        var restoredFactions = Assert.IsType<FactionsAndBountyResponse>(await runtime.HandleAsync(new GetFactionsAndBountyRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Contains(restoredFactions.Factions, f => f.FactionId == factionId && f.Reputation == 37);

        // Export the restored world into a valid standalone authored pack archive.
        var exportRequest = new ProceduralWorldExportRequest(
            restoredSession.State.ProceduralWorld!,
            restoredSession.EffectiveContent!,
            restoredSession.WorldName ?? "Persistence World",
            SourceGeneratorPackId: CoreProtectedContent.DefaultProceduralCampaignId);
        var exportPath = Path.Combine(this.tempDir, "persistence-export.3drpgpack");
        var exported = ProceduralWorldExporter.ExportToFile(exportRequest, exportPath);
        Assert.True(exported.Success, string.Join("; ", exported.Errors.Select(e => e.Message)));
        Assert.Empty(ContentPackLoader.ValidateArchiveSafety(exportPath));
        var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(FindContentRoot(), "Base"), isBuiltIn: true);
        var exportedPack = ContentPackLoader.ReadDescriptor(exportPath);
        var composed = ContentPackLoader.Compose(new[] { basePack, exportedPack }, validateDomainRules: true);
        Assert.True(composed.Success, string.Join("; ", composed.Errors.Select(e => e.Message)));

        // Leaving and re-entering the restored starting scene re-applies its persisted door mutation.
        var leaveStarting = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.True(leaveStarting.Success, leaveStarting.Message);
        var reenterStarting = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandEnterSiteRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
            SiteId = startingSite.SiteId,
        }));
        Assert.True(reenterStarting.Success, reenterStarting.Message);
        Assert.Equal(sceneId, reenterStarting.EnteredSceneId);
        Assert.True(restoredSession.State.Exploration!.Doors[door.Id].Open);

        // Lazy interior generation: entering the previously unvisited settlement materializes its scene on demand.
        var leave = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.True(leave.Success, leave.Message);
        var travel = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
            TargetSiteId = otherSettlement.SiteId,
            TravelPace = OverlandTravelPace.Normal,
        }));
        Assert.True(travel.Success, travel.Message);
        Assert.True(travel.Arrived, travel.Message);
        Assert.False(travel.EncounterTriggered);
        Assert.False(restoredSession.EffectiveContent!.Scenes.ContainsKey(otherSceneId));
        var enter = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandEnterSiteRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
            SiteId = otherSettlement.SiteId,
        }));
        Assert.True(enter.Success, enter.Message);
        Assert.Equal(otherSceneId, enter.EnteredSceneId);
        Assert.Contains(otherSceneId, restoredSession.EffectiveContent!.Scenes.Keys);
    }

    [Fact]
    public async Task ProceduralWorld_SavesWorldNameAndRestoresDeterministically()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "save and restore",
            new LobbySettingsMessage
            {
                Name = "Procedural Save Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Save Test World",
                    WorldgenThemeId = "wilds-borderlands",
                    WorldSeed = 424242UL,
                    WorldSize = (int)WorldSize.Small,
                    Options = new WorldGenerationOptionsMessage { SettlementDensity = 0.85 },
                },
            },
            includeGameIdOnly: true);

        var before = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var sceneId = before.State.CurrentSceneId;
        var beforeSnapshot = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var beforeNpcNames = beforeSnapshot.Npcs.Select(n => n.Name).ToArray();
        var beforeMap = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var beforeSiteNames = beforeMap.Overland.Sites.Select(s => s.Name).ToArray();
        var saveResponse = await runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SaveId = "proc-save",
            DisplayName = "Procedural Checkpoint",
        });
        Assert.True(
            saveResponse is SaveCompletedEvent,
            saveResponse is SaveFailedEvent failed ? $"{failed.Code}: {failed.Message}" : saveResponse.GetType().Name);
        var saved = Assert.IsType<SaveCompletedEvent>(saveResponse);
        Assert.Equal("proc-save", saved.SaveId);
        var leaveBeforeLoad = Assert.IsType<LeaveGameResponse>(await runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(leaveBeforeLoad.Success);

        var saves = Assert.IsType<SaveListResponse>(await runtime.HandleAsync(new ListSavesRequest { PlayerId = profile.PlayerId }));
        var slot = Assert.Single(saves.Saves, s => s.SaveId == "proc-save");
        Assert.Equal("Save Test World", slot.WorldName);
        Assert.Equal(424242UL, slot.WorldSeed);

        var restored = Assert.IsType<GameRestoredEvent>(await runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "proc-save",
        }));
        var restoredSession = runtime.Sessions.Values.Single(s => s.State.GameId == restored.GameId);
        Assert.Equal("Save Test World", restoredSession.WorldName);
        Assert.NotNull(restoredSession.State.ProceduralWorld);
        Assert.Equal(424242UL, restoredSession.State.ProceduralWorld!.WorldSeed);
        Assert.Equal(sceneId, restoredSession.State.CurrentSceneId);
        Assert.NotNull(restoredSession.EffectiveContent);
        Assert.True(restoredSession.EffectiveContent!.Scenes.ContainsKey(sceneId!));

        var snapshot = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Equal(GameViewMode.LocalScene, snapshot.ViewMode);
        Assert.Equal(sceneId, snapshot.SceneId);
        Assert.NotEmpty(snapshot.SceneName);
        Assert.NotEmpty(snapshot.Npcs);
        Assert.NotEmpty(snapshot.Merchants);
        Assert.Equal(beforeNpcNames, snapshot.Npcs.Select(n => n.Name).ToArray());
        Assert.NotNull(restoredSession.State.WorldRuntime?.NameUniqueness);
        Assert.NotEmpty(restoredSession.State.WorldRuntime!.NameUniqueness.Assignments);
        Assert.Contains(restoredSession.State.WorldRuntime.NameUniqueness.Assignments.Values, beforeNpcNames.Contains);

        var map = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Equal("Save Test World", map.Overland.WorldName);
        Assert.Equal(beforeSiteNames, map.Overland.Sites.Select(s => s.Name).ToArray());
        Assert.True(map.Overland.Tiles.Length > 0);
    }

    [Fact]
    public async Task ProceduralLobby_UpdateWorldSettingsValidatesAndAppliesToStartedWorld()
    {
        var universalModDir = Path.Combine(this.tempDir, "packs", "mods", "universal-gear");
        Directory.CreateDirectory(universalModDir);
        File.WriteAllText(Path.Combine(universalModDir, "pack.json"), """
            { "id": "universal-gear", "name": "Universal Gear", "description": "SRD-only gear", "kind": "mod", "version": "1.0.0", "dependencies": [{ "id": "base-srd" }] }
            """);
        var storage = new ServerStoragePaths(
            this.tempDir,
            Path.Combine(this.tempDir, "saves"),
            Path.Combine(this.tempDir, "packs"),
            Path.Combine(this.tempDir, "profiles.db"),
            Path.Combine(this.tempDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);
        var host = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "settingshost",
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, host.PlayerId, "Kael");

        LobbySettingsMessage SettingsFor(WorldCreationSettingsMessage world) => new()
        {
            Name = "Settings Lobby",
            Visibility = 2,
            MaxPlayers = 1,
            MaxSpectators = 4,
            Password = "pw",
            MulticlassingEnabled = true,
            MilestoneLeveling = true,
            EncumbranceVariant = true,
            WorldCreation = world,
        };

        var created = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = "Host",
            Settings = SettingsFor(new WorldCreationSettingsMessage
            {
                CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                WorldName = "Before",
                WorldSize = (int)WorldSize.Small,
            }),
        }));
        var lobbyId = created.Lobby.LobbyId;

        var guestId = Guid.NewGuid();
        Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new JoinLobbyRequest
        {
            PlayerId = guestId,
            LobbyId = lobbyId,
            DisplayName = "Guest",
            Role = 1,
            Password = "pw",
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new SetLobbyReadyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            Ready = true,
        }));

        var updatedWorld = new WorldCreationSettingsMessage
        {
            CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
            ModPackIds = new[] { "universal-gear" },
            WorldName = "After",
            WorldgenPresetId = "frozen-frontier",
            WorldgenThemeId = "frostbound-reaches",
            WorldSeed = 777UL,
            WorldSize = (int)WorldSize.Large,
            Options = new WorldGenerationOptionsMessage
            {
                WaterCoverage = 0.30,
                TemperatureBias = -0.50,
                MoistureBias = 0.25,
                Ruggedness = 0.80,
                RiverDensity = 0.65,
                SettlementDensity = 0.90,
                SiteDensity = 0.75,
                RoadDensity = 0.55,
                MonsterAbundance = 0.45,
                WildlifeAbundance = 0.35,
                HazardIntensity = 0.60,
                MaxDangerTier = 12,
                MultiClimateWorld = false,
                FactionCount = 7,
            },
        };
        var updated = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new UpdateLobbySettingsRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            Settings = SettingsFor(updatedWorld),
        }));
        Assert.Equal("After", updated.Lobby.Settings.WorldCreation.WorldName);
        Assert.Equal("frozen-frontier", updated.Lobby.Settings.WorldCreation.WorldgenPresetId);
        Assert.Equal("frostbound-reaches", updated.Lobby.Settings.WorldCreation.WorldgenThemeId);
        Assert.Equal(777UL, updated.Lobby.Settings.WorldCreation.WorldSeed);
        Assert.Equal((int)WorldSize.Large, updated.Lobby.Settings.WorldCreation.WorldSize);
        Assert.Equal(new[] { "universal-gear" }, updated.Lobby.Settings.WorldCreation.ModPackIds);
        Assert.Equal(0.30, updated.Lobby.Settings.WorldCreation.Options!.WaterCoverage);
        Assert.Equal(12, updated.Lobby.Settings.WorldCreation.Options.MaxDangerTier);
        Assert.False(updated.Lobby.Settings.WorldCreation.Options.MultiClimateWorld);
        Assert.Equal(7, updated.Lobby.Settings.WorldCreation.Options.FactionCount);
        Assert.False(Assert.Single(updated.Lobby.Members, m => m.PlayerId == host.PlayerId).IsReady);

        // Non-host cannot update world settings.
        var denied = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new UpdateLobbySettingsRequest
        {
            PlayerId = guestId,
            LobbyId = lobbyId,
            Settings = SettingsFor(updatedWorld),
        }));
        Assert.Equal("lobby_error", denied.Code);

        // Validation failures leave the applied settings untouched.
        var badOptionCases = new (WorldCreationSettingsMessage World, string ExpectedCode)[]
        {
            (new WorldCreationSettingsMessage { CampaignId = CoreProtectedContent.DefaultProceduralCampaignId, Options = new WorldGenerationOptionsMessage { WaterCoverage = 0.9 } }, "invalid_worldgen_options"),
            (new WorldCreationSettingsMessage { CampaignId = CoreProtectedContent.DefaultProceduralCampaignId, Options = new WorldGenerationOptionsMessage { FactionCount = 13 } }, "invalid_worldgen_options"),
            (new WorldCreationSettingsMessage { CampaignId = CoreProtectedContent.DefaultProceduralCampaignId, WorldgenPresetId = "missing-preset" }, "invalid_worldgen_preset"),
            (new WorldCreationSettingsMessage { CampaignId = CoreProtectedContent.DefaultProceduralCampaignId, WorldgenThemeId = "missing-theme" }, "invalid_worldgen_theme"),
            (new WorldCreationSettingsMessage { CampaignId = CoreProtectedContent.DefaultProceduralCampaignId, WorldSize = 99 }, "invalid_world_size"),
        };
        foreach (var (badWorld, expectedCode) in badOptionCases)
        {
            var rejected = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new UpdateLobbySettingsRequest
            {
                PlayerId = host.PlayerId,
                LobbyId = lobbyId,
                Settings = SettingsFor(badWorld),
            }));
            Assert.Equal(expectedCode, rejected.Code);
        }

        var unchanged = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new GetLobbyStateRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
        }));
        Assert.Equal("After", unchanged.Lobby.Settings.WorldCreation.WorldName);
        Assert.Equal(777UL, unchanged.Lobby.Settings.WorldCreation.WorldSeed);

        await runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = host.PlayerId,
            CharacterId = character.Id,
        });
        Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new SetLobbyReadyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
        }));
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        Assert.Equal("After", session.WorldName);
        Assert.Equal(777UL, session.WorldSeed);
        Assert.Equal("frostbound-reaches", session.WorldgenThemeId);
        Assert.Equal("frozen-frontier", session.WorldgenPresetId);
        Assert.Equal(new[] { "universal-gear" }, session.ModPackIds);
        Assert.NotNull(session.State.ProceduralWorld);
        var options = session.State.ProceduralWorld!.GenerationOptions;
        Assert.Equal(WorldSize.Large, options.Size);
        Assert.Equal(0.30, options.WaterCoverage, 3);
        Assert.Equal(-0.50, options.TemperatureBias, 3);
        Assert.Equal(0.25, options.MoistureBias, 3);
        Assert.Equal(0.80, options.Ruggedness, 3);
        Assert.Equal(0.65, options.RiverDensity, 3);
        Assert.Equal(0.90, options.SettlementDensity, 3);
        Assert.Equal(0.75, options.SiteDensity, 3);
        Assert.Equal(0.55, options.RoadDensity, 3);
        Assert.Equal(0.45, options.MonsterAbundance, 3);
        Assert.Equal(0.35, options.WildlifeAbundance, 3);
        Assert.Equal(0.60, options.HazardIntensity, 3);
        Assert.Equal(12, options.MaxDangerTier);
        Assert.False(options.MultiClimateWorld);
        Assert.Equal(7, options.FactionCount);
        Assert.Equal(7, options.GetEffectiveFactionCount());

        // Starting the game locks settings.
        var afterStart = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new UpdateLobbySettingsRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            Settings = SettingsFor(updatedWorld),
        }));
        Assert.Equal("lobby_error", afterStart.Code);
    }

    [Fact]
    public async Task RuntimeAutosave_TriggersOnLongRestAndFlushesOnPlayerDisconnect()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "autosave triggers",
            new LobbySettingsMessage
            {
                Name = "Autosave Frontier",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Autosave Frontier",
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
                },
            });

        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var started = new TaskCompletionSource<AutoSaveStartedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = new TaskCompletionSource<AutoSaveCompletedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        runtime.SessionEventProduced += (eventGameId, evt) =>
        {
            if (eventGameId != gameId)
            {
                return;
            }

            if (evt is AutoSaveStartedEvent saveStarted)
            {
                started.TrySetResult(saveStarted);
            }
            else if (evt is AutoSaveCompletedEvent saveCompleted)
            {
                completed.TrySetResult(saveCompleted);
            }
        };

        var clockBefore = session.State.Clock.ElapsedSeconds;
        var rest = Assert.IsType<GameActionResponse>(await runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
        }));
        Assert.True(rest.Success, rest.Message);

        var startedEvent = await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var completedEvent = await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(session.SaveId, startedEvent.SaveId);
        Assert.Equal(session.SaveId, completedEvent.SaveId);
        Assert.True(completedEvent.UpdatedAtTicks > 0);

        var savedAfterRest = await runtime.SaveManager.LoadAsync(session.SaveId);
        Assert.True(savedAfterRest.Success, savedAfterRest.Error);
        Assert.True(savedAfterRest.State!.Clock.ElapsedSeconds >= clockBefore + (8 * 3600));

        // A dirty state without an explicit trigger is flushed when the player disconnects.
        var dirtyClock = session.State.Clock.ElapsedSeconds + 123;
        session.SetState(session.State with { Clock = new GameClock(dirtyClock) });
        var flushed = await runtime.FlushAutosaveForPlayerAsync(profile.PlayerId);
        Assert.NotNull(flushed);
        Assert.True(flushed!.Success, flushed.Error);
        var savedAfterDisconnect = await runtime.SaveManager.LoadAsync(session.SaveId);
        Assert.True(savedAfterDisconnect.Success, savedAfterDisconnect.Error);
        Assert.Equal(dirtyClock, savedAfterDisconnect.State!.Clock.ElapsedSeconds);

        await session.ShutdownAsync();
    }

    [Fact]
    public async Task OverlandTravelPreview_IsReadOnly_AndAbandonClearsPendingTravel()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "preview and abandon",
            new LobbySettingsMessage
            {
                Name = "Preview And Abandon Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Preview Frontier",
                    WorldgenPresetId = "raider-gauntlet",
                    WorldSize = (int)WorldSize.Small,
                    Options = new WorldGenerationOptionsMessage
                    {
                        SettlementDensity = 0.85,
                        SiteDensity = 0.75,
                        MonsterAbundance = 1.0,
                        WildlifeAbundance = 1.0,
                        HazardIntensity = 0.2,
                    },
                },
            });
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var startingSceneId = session.State.CurrentSceneId!;
        var startingSiteId = startingSceneId["scene-".Length..];
        _ = Assert.IsType<GameActionResponse>(await runtime.HandleAsync(new ExplorationTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            TargetSceneId = "overland",
        }));

        var map = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        })).Overland;
        var targetSite = map.Sites
            .Where(site => !string.Equals(site.SiteId, startingSiteId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(site => Math.Max(Math.Abs(site.X - map.PartyPosition.X), Math.Abs(site.Y - map.PartyPosition.Y)))
            .First();
        var beforeClock = session.State.Clock;
        var beforeRng = session.State.Rng;
        var beforeRevealed = session.State.ProceduralWorld!.RevealedTiles.Count;
        var preview = Assert.IsType<OverlandTravelPreviewResponse>(await runtime.HandleAsync(new OverlandTravelPreviewRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            TargetSiteId = targetSite.SiteId,
            TravelPace = OverlandTravelPace.Normal,
        }));
        Assert.True(preview.Success, preview.Message);
        Assert.Equal(targetSite.Name, preview.TargetLabel);
        Assert.Equal(OverlandTravelPace.Normal, preview.SelectedPace);
        Assert.True(preview.DistanceMiles > 0);
        Assert.Contains("mi", preview.RouteSummary, StringComparison.Ordinal);
        Assert.Equal(3, preview.Paces.Length);
        Assert.True(preview.Paces.Single(p => p.Pace == OverlandTravelPace.Fast).ElapsedSeconds <
                    preview.Paces.Single(p => p.Pace == OverlandTravelPace.Normal).ElapsedSeconds);
        Assert.True(preview.Paces.Single(p => p.Pace == OverlandTravelPace.Normal).ElapsedSeconds <
                    preview.Paces.Single(p => p.Pace == OverlandTravelPace.Slow).ElapsedSeconds);
        Assert.Equal(1, preview.MaxEncounterInterruptions);
        Assert.Equal(beforeClock, session.State.Clock);
        Assert.Equal(beforeRng, session.State.Rng);
        Assert.Equal(beforeRevealed, session.State.ProceduralWorld!.RevealedTiles.Count);

        var unknownPreview = Assert.IsType<OverlandTravelPreviewResponse>(await runtime.HandleAsync(new OverlandTravelPreviewRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            TargetSiteId = "missing-site",
            TravelPace = OverlandTravelPace.Normal,
        }));
        Assert.False(unknownPreview.Success);
        Assert.Equal("unknown_site", unknownPreview.Code);

        OverlandActionResponse? encounter = null;
        for (var attempt = 0; attempt < 16 && encounter is null; attempt++)
        {
            var current = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
            })).Overland;
            var atTarget = current.PartyPosition.X == targetSite.X && current.PartyPosition.Y == targetSite.Y;
            var destination = atTarget
                ? current.Sites.First(site => string.Equals(site.SiteId, startingSiteId, StringComparison.OrdinalIgnoreCase))
                : targetSite;
            var travel = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandTravelRequest
            {
                PlayerId = profile.PlayerId,
                GameId = gameId,
                TargetSiteId = destination.SiteId,
                TravelPace = OverlandTravelPace.Normal,
            }));
            Assert.True(travel.Success, travel.Message);
            if (travel.EncounterTriggered)
            {
                encounter = travel;
            }
        }

        Assert.NotNull(encounter);
        Assert.NotNull(encounter!.PendingTravel);
        session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        session.SetState(session.State with { ActiveCombat = null }, markDirty: false);
        var clockBeforeAbandon = session.State.Clock;
        var positionBeforeAbandon = session.State.ProceduralWorld!.PartyOverlandPosition;
        var abandon = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandAbandonTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(abandon.Success, abandon.Message);
        Assert.Null(abandon.PendingTravel);
        Assert.Null(abandon.Snapshot!.PendingTravel);
        Assert.Equal(clockBeforeAbandon, session.State.Clock);
        Assert.Equal(positionBeforeAbandon, session.State.ProceduralWorld!.PartyOverlandPosition);
        var staleContinue = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandContinueTravelRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.False(staleContinue.Success);
        Assert.Equal("no_pending_travel", staleContinue.Code);
    }

    [Fact]
    public async Task QuestJournal_ResolvesAuthoredStageLocation_RevealsTargetSite_AndTracksQuest()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "authored quest location",
            new LobbySettingsMessage
            {
                Name = "Authored Quest Location Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Guidance Frontier",
                    WorldgenPresetId = "raider-gauntlet",
                    WorldSize = (int)WorldSize.Small,
                    Options = new WorldGenerationOptionsMessage
                    {
                        SettlementDensity = 0.85,
                        SiteDensity = 0.85,
                        MonsterAbundance = 0.0,
                        WildlifeAbundance = 0.0,
                        HazardIntensity = 0.0,
                    },
                },
            });
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var world = runtime.TryGetWorldRuntime(gameId)!;
        var content = session.EffectiveContent ?? runtime.Content;
        var map = world.OverlandMap!;
        var startingSceneId = session.State.CurrentSceneId!;
        var start = session.State.ProceduralWorld!.PartyOverlandPosition!.Value;
        var targetSite = map.Sites.Values
            .Where(site => !site.IsStartingSite)
            .Where(site => OverlandTravelRules.FindPath(map, content, start.X, start.Y, site.X, site.Y) is not null)
            .OrderBy(site => Math.Max(Math.Abs(site.X - start.X), Math.Abs(site.Y - start.Y)))
            .First();
        var targetSceneId = targetSite.IsSettlement ? $"scene-{targetSite.SiteId}" : targetSite.SiteId;
        var quest = new QuestDefinition(
            Id: "authored-location-test",
            Name: "Authored Location Test",
            Description: "Tests stage guidance.",
            EntryStageId: "main",
            Stages: new[]
            {
                new QuestStageDefinition(
                    Id: "main",
                    Name: "Find the Site",
                    Description: "Visit the target site.",
                    Objectives: new[]
                    {
                        new QuestObjectiveDefinition("visit", "Reach the site", QuestObjectiveKind.DialogueChoice, TargetId: "confirm"),
                    },
                    Transitions: new[]
                    {
                        new QuestTransitionDefinition(
                            "done",
                            Condition: new ConditionExpression(ConditionKind.ObjectiveComplete, TargetId: "authored-location-test", SecondaryId: "visit")),
                    },
                    LocationSceneId: targetSceneId),
                new QuestStageDefinition(
                    Id: "done",
                    Name: "Done",
                    Description: "Completed.",
                    IsTerminal: true,
                    Outcome: QuestOutcome.Completed),
            });
        var contentWithQuest = content with
        {
            Quests = new Dictionary<string, QuestDefinition>(content.Quests)
            {
                [quest.Id] = quest,
            },
        };
        session.EffectiveContent = contentWithQuest;
        var actor = session.State.Characters[session.State.Party.Active[0].CharacterId];
        var feedback = new List<string>();
        var (updated, updatedActor) = world.ApplyEffects(
            new[] { new EffectAction(EffectKind.StartQuest, TargetId: quest.Id) },
            session.State,
            actor,
            contentWithQuest,
            feedback);
        _ = updatedActor;
        session.SetState(updated);
        Assert.Equal(quest.Id, session.State.TrackedQuestId);
        Assert.True(session.State.ProceduralWorld!.RealizedSites[targetSite.SiteId].Discovered);
        Assert.Equal(OverlandTileVisibility.Revealed, session.State.ProceduralWorld.GetTileVisibility(targetSite.X, targetSite.Y));

        var journal = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new GetQuestJournalRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var entry = Assert.Single(journal.Quests, q => q.QuestId == quest.Id);
        Assert.True(entry.IsTracked);
        Assert.Equal(quest.Id, journal.TrackedQuestId);
        Assert.NotNull(entry.Location);
        Assert.Equal(targetSite.SiteId, entry.Location!.SiteId);
        Assert.Equal("OverlandSite", entry.Location.Kind);
        Assert.True(entry.Location.IsKnown);
        Assert.Equal(targetSite.X, entry.Location.X);
        Assert.NotNull(entry.Location.DistanceMiles);
        Assert.False(string.IsNullOrWhiteSpace(entry.Location.BearingLabel));
        Assert.NotNull(journal.Snapshot!.TrackedQuest);
        Assert.Equal(quest.Id, journal.Snapshot.TrackedQuest!.QuestId);
        Assert.Equal("Find the Site", journal.Snapshot.TrackedQuest.StageName);
        Assert.Contains("Reach the site", journal.Snapshot.TrackedQuest.ObjectiveText, StringComparison.Ordinal);

        var mapSnapshot = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        })).Overland;
        var mapSite = mapSnapshot.Sites.Single(site => site.SiteId == targetSite.SiteId);
        Assert.True(mapSite.IsTrackedQuestTarget);
        Assert.Contains(quest.Id, mapSite.ActiveQuestIds);
        var startSite = mapSnapshot.Sites.Single(site => site.SiteId == map.GetStartingSite().SiteId);
        Assert.True(startSite.IsVisited);

        var untracked = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new SetTrackedQuestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            QuestId = null,
        }));
        Assert.Null(untracked.TrackedQuestId);
        Assert.Null(untracked.Snapshot!.TrackedQuest);
        var invalid = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new SetTrackedQuestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            QuestId = "missing-quest",
        }));
        Assert.Equal("quest_not_trackable", invalid.Code);
        var trackedAgain = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new SetTrackedQuestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            QuestId = quest.Id,
        }));
        Assert.Equal(quest.Id, trackedAgain.TrackedQuestId);

        // Clearing the target site surfaces in the map snapshot and journal metadata.
        var clearedFeedback = new List<string>();
        var clearedActor = session.State.Characters[session.State.Party.Active[0].CharacterId];
        var (clearedState, _) = world.RecordSiteCleared(targetSceneId, session.State, clearedActor, contentWithQuest, clearedFeedback);
        session.SetState(clearedState);
        var clearedMap = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        })).Overland;
        Assert.True(clearedMap.Sites.Single(site => site.SiteId == targetSite.SiteId).IsCleared);
        var clearedJournal = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new GetQuestJournalRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(clearedJournal.Quests.Single(q => q.QuestId == quest.Id).Location!.IsCleared);
    }

    [Fact]
    public async Task RunDiagnostics_HostGating_SnapshotLightingAndPreviewRoutePathsAreSafeAndPopulated()
    {
        var (runtime, profile, gameId) = await StartProceduralSessionAsync(
            "diagnostics",
            new LobbySettingsMessage
            {
                Name = "Diagnostics Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = "Diagnostic Frontier",
                    WorldgenPresetId = "raider-gauntlet",
                    WorldSize = (int)WorldSize.Small,
                    Options = new WorldGenerationOptionsMessage
                    {
                        SettlementDensity = 0.85,
                        SiteDensity = 0.75,
                        MonsterAbundance = 1.0,
                        WildlifeAbundance = 1.0,
                        HazardIntensity = 0.1,
                    },
                },
            });
        var session = runtime.Sessions.Values.Single(candidate => candidate.State.GameId == gameId);
        var snapshot = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            ProjectionMode = SceneProjectionMode.LayerSlice2D,
        }));
        Assert.True(snapshot.LayerCount >= 1);
        Assert.True(snapshot.HighestZ >= snapshot.LowestZ);
        Assert.NotEmpty(snapshot.Lights);
        Assert.All(snapshot.Lights, light => Assert.Equal(snapshot.ActiveZ, light.Z));
        Assert.Contains(snapshot.Lights, light => light.IsLit && !string.IsNullOrWhiteSpace(light.LightSourceId) && !string.IsNullOrWhiteSpace(light.Name));
        Assert.False(string.IsNullOrWhiteSpace(snapshot.CurrentLightLevel));

        var hostDiagnostics = Assert.IsType<RunDiagnosticsResponse>(await runtime.HandleAsync(new GetRunDiagnosticsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(hostDiagnostics.Success, hostDiagnostics.Message);
        Assert.True(hostDiagnostics.IsHost);
        Assert.True(hostDiagnostics.IsProceduralWorld);
        Assert.Equal(424242UL, hostDiagnostics.WorldSeed);
        Assert.NotNull(hostDiagnostics.TotalSiteCount);
        Assert.NotNull(hostDiagnostics.UndiscoveredSiteCount);
        Assert.NotNull(hostDiagnostics.RealizedSiteCount);
        Assert.Equal("Diagnostic Frontier", hostDiagnostics.WorldName);
        Assert.Equal("wilds-borderlands", hostDiagnostics.ThemeId);
        Assert.Equal("raider-gauntlet", hostDiagnostics.PresetId);
        Assert.Equal(16, hostDiagnostics.Width);
        Assert.Equal(16, hostDiagnostics.Height);
        Assert.Equal(snapshot.SceneId, hostDiagnostics.CurrentSceneId);
        Assert.Equal(snapshot.ActiveZ, hostDiagnostics.ActiveZ);
        Assert.Equal(snapshot.ElevationFeet, hostDiagnostics.ActiveElevationFeet);
        Assert.Equal(snapshot.CeilingHeightFeet, hostDiagnostics.ActiveCeilingHeightFeet);
        Assert.True(hostDiagnostics.SceneLayerCount >= 1);
        Assert.True(hostDiagnostics.SceneLightCount >= 1);
        Assert.True(hostDiagnostics.FocusX.HasValue);
        Assert.False(string.IsNullOrWhiteSpace(hostDiagnostics.TileBiomeName));
        Assert.StartsWith("region-", hostDiagnostics.RegionKey, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(hostDiagnostics.RegionCultureId));
        Assert.False(string.IsNullOrWhiteSpace(hostDiagnostics.RegionCultureName));

        var leave = Assert.IsType<OverlandActionResponse>(await runtime.HandleAsync(new OverlandLeaveToOverlandRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(leave.Success, leave.Message);
        session = runtime.Sessions.Values.Single(candidate => candidate.State.GameId == gameId);
        var map = Assert.IsType<OverlandMapResponse>(await runtime.HandleAsync(new GetOverlandMapRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        })).Overland;
        Assert.All(map.Routes, route =>
        {
            Assert.NotEmpty(route.Path);
            Assert.All(route.Path, coordinate =>
            {
                var visibility = session.State.ProceduralWorld!.GetTileVisibility(coordinate.X, coordinate.Y);
                var isKnownEndpoint = map.Sites.Any(site =>
                    (site.SiteId == route.FromSiteId || site.SiteId == route.ToSiteId) &&
                    site.X == coordinate.X && site.Y == coordinate.Y);
                Assert.True(visibility != OverlandTileVisibility.Unexplored || isKnownEndpoint);
            });
        });
        var targetSite = map.Sites
            .Where(site => !string.Equals(site.SiteId, map.Sites.Single(s => s.IsStartingSite).SiteId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(site => Math.Max(Math.Abs(site.X - map.PartyPosition.X), Math.Abs(site.Y - map.PartyPosition.Y)))
            .First();
        var preview = Assert.IsType<OverlandTravelPreviewResponse>(await runtime.HandleAsync(new OverlandTravelPreviewRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            TargetSiteId = targetSite.SiteId,
            TravelPace = OverlandTravelPace.Normal,
        }));
        Assert.True(preview.Success, preview.Message);
        Assert.NotEmpty(preview.RoutePath);
        Assert.Contains(preview.RoutePath, coordinate => coordinate.X == targetSite.X && coordinate.Y == targetSite.Y);
        Assert.All(preview.RoutePath, coordinate =>
        {
            var visibility = session.State.ProceduralWorld!.GetTileVisibility(coordinate.X, coordinate.Y);
            var isKnown = (coordinate.X == map.PartyPosition.X && coordinate.Y == map.PartyPosition.Y) ||
                          (coordinate.X == targetSite.X && coordinate.Y == targetSite.Y);
            Assert.True(visibility != OverlandTileVisibility.Unexplored || isKnown);
        });

        session.HostPlayerId = Guid.NewGuid();
        var nonHostDiagnostics = Assert.IsType<RunDiagnosticsResponse>(await runtime.HandleAsync(new GetRunDiagnosticsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(nonHostDiagnostics.Success, nonHostDiagnostics.Message);
        Assert.False(nonHostDiagnostics.IsHost);
        Assert.Null(nonHostDiagnostics.WorldSeed);
        Assert.Null(nonHostDiagnostics.TotalSiteCount);
        Assert.Null(nonHostDiagnostics.UndiscoveredSiteCount);
        Assert.Null(nonHostDiagnostics.RealizedSiteCount);
        Assert.Equal(hostDiagnostics.WorldName, nonHostDiagnostics.WorldName);
        Assert.Equal(hostDiagnostics.DiscoveredSiteCount, nonHostDiagnostics.DiscoveredSiteCount);
        Assert.NotNull(nonHostDiagnostics.PartyPosition);
        session.HostPlayerId = profile.PlayerId;
    }

    [Fact]
    public async Task PreviewProceduralWorld_ReturnsRankedGeneratedSites_AndSelectedSiteBecomesStart()
    {
        var storage = new ServerStoragePaths(
            this.tempDir,
            Path.Combine(this.tempDir, "saves"),
            Path.Combine(this.tempDir, "packs"),
            Path.Combine(this.tempDir, "profiles.db"),
            Path.Combine(this.tempDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);
        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "previewtester",
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Kael");
        var worldRequest = new WorldCreationSettingsMessage
        {
            CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
            WorldName = "Selected Start Test",
            WorldSeed = 123456789UL,
            WorldSize = (int)WorldSize.Medium,
        };

        var preview = Assert.IsType<PreviewProceduralWorldResponse>(await runtime.HandleAsync(new PreviewProceduralWorldRequest
        {
            PlayerId = profile.PlayerId,
            WorldCreation = worldRequest,
        }));
        Assert.True(preview.Success, preview.Message);
        Assert.Equal(123456789UL, preview.WorldSeed);
        Assert.Equal("Selected Start Test", preview.WorldName);
        Assert.Equal(WorldGenerationOptions.GetDimensionForSize(WorldSize.Medium), preview.Width);
        Assert.Equal(preview.Width, preview.Height);
        Assert.NotEmpty(preview.Candidates);
        Assert.Contains(preview.Candidates, candidate => candidate.IsEligible);
        Assert.All(preview.Candidates, candidate =>
        {
            Assert.False(string.IsNullOrWhiteSpace(candidate.SiteId));
            Assert.Contains(candidate.DifficultyTier, new[] { "Comfortable", "Balanced", "Hard" });
            Assert.NotEmpty(candidate.Reasons);
        });
        Assert.True(
            preview.Candidates.Where(candidate => candidate.IsEligible)
                .Select(candidate => candidate.DifficultyScore)
                .SequenceEqual(preview.Candidates.Where(candidate => candidate.IsEligible).Select(candidate => candidate.DifficultyScore).OrderBy(score => score)));

        var chosen = preview.Candidates.FirstOrDefault(candidate => candidate.IsEligible && candidate.SiteId != "site-start-settlement")
            ?? preview.Candidates.First(candidate => candidate.IsEligible);
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Selected Start Lobby",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = worldRequest.CampaignId,
                    WorldName = worldRequest.WorldName,
                    WorldSeed = preview.WorldSeed,
                    WorldSize = worldRequest.WorldSize,
                    StartingSiteId = chosen.SiteId,
                },
            },
        }));
        Assert.Equal(chosen.SiteId, lobby.Lobby.Settings.WorldCreation.StartingSiteId);
        await runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.Id,
        });
        await runtime.HandleAsync(new SetLobbyReadyRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            Ready = true,
        });
        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
        }));
        var session = runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        Assert.Equal($"scene-{chosen.SiteId}", session.State.CurrentSceneId);
        Assert.Equal(chosen.SiteId, session.State.ProceduralWorld!.StartingSiteId);
        Assert.Equal(new OverlandCoordinate(chosen.X, chosen.Y), session.State.ProceduralWorld.PartyOverlandPosition!.Value);
        var worldRuntime = runtime.TryGetWorldRuntime(started.GameId);
        Assert.NotNull(worldRuntime?.OverlandMap);
        Assert.Equal(chosen.SiteId, worldRuntime!.OverlandMap!.StartingSiteId);
        Assert.True(worldRuntime.OverlandMap.Sites[chosen.SiteId].IsStartingSite);
    }

    private async Task<(GameServerRuntime Runtime, CreateProfileResponse Profile, Guid GameId)> StartProceduralSessionAsync(
        string seedLabel,
        LobbySettingsMessage settings,
        bool includeGameIdOnly = false)
    {
        _ = seedLabel;
        _ = includeGameIdOnly;
        var storage = new ServerStoragePaths(
            this.tempDir,
            Path.Combine(this.tempDir, "saves"),
            Path.Combine(this.tempDir, "packs"),
            Path.Combine(this.tempDir, "profiles.db"),
            Path.Combine(this.tempDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);

        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "worldtester",
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Kael");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = settings,
        }));
        await runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.Id,
        });
        await runtime.HandleAsync(new SetLobbyReadyRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            Ready = true,
        });
        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
        }));
        return (runtime, profile, started.GameId);
    }

    private static string FindContentRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }

    private static async Task<Character> CreateSimpleVaultCharacterAsync(GameServerRuntime runtime, Guid ownerId, string name)
    {
        var service = new CharacterCreationService(
            runtime.ContentLoader,
            new GameState(Guid.NewGuid(), new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()), new Dictionary<Guid, Character>(), GameClock.Zero, RngState.Create(42), null, WorldState: new WorldState(), Timestamp: DateTime.UtcNow));
        await service.StartCreationAsync(ownerId);
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"));
        await service.SubmitChoiceAsync(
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
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }));
        var review = await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetName, Id: name, SecondaryId: "LawfulGood"));
        Assert.True(review.Success, review.Error?.Message);
        var final = await service.FinalizeAsync(ownerId);
        Assert.True(final.Success, final.Error?.Message);
        var built = service.State.Characters.Values.Single();
        var created = await runtime.Vault.CreateAsync(ownerId, built);
        Assert.True(created.Success, created.Error);
        return created.Character!;
    }
}

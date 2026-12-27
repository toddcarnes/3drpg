// <copyright file="TuiPresentationPolishTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

public sealed class TuiPresentationPolishTests
{
    [Fact]
    public void OverlandOverviewViewport_DownsamplesLargeWorldAndAggregatesFogAndSites()
    {
        var map = new OverlandMapSnapshotMessage
        {
            WorldName = "Huge Frontier",
            Width = 64,
            Height = 64,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 10, Y = 10 },
            Tiles = new[]
            {
                new OverlandTileMessage { X = 35, Y = 35, Visibility = "Visited", BiomeId = "borderland-woods", BiomeName = "Borderland Woods", DangerTier = 2 },
                new OverlandTileMessage { X = 3, Y = 3, Visibility = "Revealed", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1 },
            },
            Sites = new[]
            {
                new OverlandSiteMessage
                {
                    SiteId = "site-target",
                    Name = "Cinder Keep",
                    SiteKind = "Dungeon",
                    X = 60,
                    Y = 60,
                    DangerTier = 4,
                    ActiveQuestIds = new[] { "clear-keep" },
                    IsTrackedQuestTarget = true,
                },
            },
            Routes = new[]
            {
                new OverlandRouteMessage
                {
                    FromSiteId = "site-start",
                    ToSiteId = "site-target",
                    Path = new[] { new OverlandCoordinateMessage { X = 35, Y = 35 } },
                },
            },
        };

        var viewport = OverlandMapView.BuildViewport(
            map,
            20,
            10,
            OverlandViewMode.Overview,
            new[] { (35, 35) });

        Assert.True(viewport.IsOverview);
        Assert.Equal(7, viewport.OverviewScale);
        Assert.True(viewport.Width <= 20);
        Assert.True(viewport.Height <= 10);
        Assert.Equal('@', viewport.Cells[1][1].Glyph);
        Assert.True(viewport.Cells[1][1].IsParty);
        var trackedCell = viewport.Cells[8][8];
        Assert.Equal('!', trackedCell.Glyph);
        Assert.True(trackedCell.IsSite);
        Assert.True(trackedCell.IsTrackedQuestTarget);
        Assert.Equal("Dungeon", trackedCell.SiteKind);
        var visitedCell = viewport.Cells[5][5];
        Assert.Equal('"', visitedCell.Glyph);
        Assert.False(visitedCell.RevealedOnly);
        Assert.True(visitedCell.IsRoutePreview);
        var revealedCell = viewport.Cells[0][0];
        Assert.Equal('.', revealedCell.Glyph);
        Assert.True(revealedCell.RevealedOnly);
        Assert.True(viewport.Cells[9][9].IsUnexplored);
        Assert.Equal(' ', viewport.Cells[9][9].Glyph);

        var summary = OverlandMapView.BuildViewportSummary(viewport);
        Assert.Contains("Overview x7", summary);
        Assert.Equal(viewport.Height, OverlandMapView.RenderPlainLines(map, 20, 10, OverlandViewMode.Overview).Count);
        Assert.Contains("[bold magenta]![/]", OverlandMapView.RenderMarkupLines(map, 20, 10, OverlandViewMode.Overview)[8]);
    }

    [Fact]
    public void OverlandMapView_PaletteLegendRoutePreviewAndCameraCenter()
    {
        var map = new OverlandMapSnapshotMessage
        {
            WorldName = "Styled Frontier",
            Width = 10,
            Height = 10,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 5, Y = 5 },
            Tiles = new[]
            {
                new OverlandTileMessage { X = 4, Y = 5, Visibility = "Visited", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1 },
                new OverlandTileMessage { X = 5, Y = 5, Visibility = "Visited", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1 },
                new OverlandTileMessage { X = 6, Y = 5, Visibility = "Visited", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1, RoadKind = "Road" },
                new OverlandTileMessage { X = 7, Y = 5, Visibility = "Revealed", BiomeId = "borderland-woods", BiomeName = "Borderland Woods", DangerTier = 2 },
            },
        };
        var route = new[] { (5, 5), (6, 5), (7, 5) };
        var viewport = OverlandMapView.BuildViewport(map, 5, 5, OverlandViewMode.Local, route);
        Assert.False(viewport.IsOverview);
        var routeCell = viewport.Cells[2][3];
        Assert.True(routeCell.IsRoutePreview);
        Assert.Equal('-', routeCell.Glyph);
        var lines = OverlandMapView.RenderMarkupLines(map, 5, 5, OverlandViewMode.Local, route);
        Assert.Contains("[bold cyan on #1b3a4b]-[/]", lines[2], StringComparison.Ordinal);
        Assert.Contains("[bold cyan on #1b3a4b]\"[/]", lines[2], StringComparison.Ordinal);
        var nonRouteLines = OverlandMapView.RenderMarkupLines(map, 5, 5);
        Assert.Contains("[grey42]\"[/]", nonRouteLines[2], StringComparison.Ordinal);
        Assert.Contains("[green].[/]", nonRouteLines[2], StringComparison.Ordinal);
        Assert.Contains("[bold yellow]@[/]", nonRouteLines[2], StringComparison.Ordinal);

        var legend = OverlandMapView.BuildLegend();
        Assert.Contains("route preview=highlighted", legend, StringComparison.Ordinal);
        Assert.Contains("dim=revealed", legend, StringComparison.Ordinal);
        Assert.Contains("bright=visited", legend, StringComparison.Ordinal);
        Assert.Contains("S settlement", legend, StringComparison.Ordinal);
        Assert.Contains("= bridge", legend, StringComparison.Ordinal);
        Assert.Contains("# highway", legend, StringComparison.Ordinal);

        var panned = OverlandMapView.BuildViewport(map, 5, 5, OverlandViewMode.Local, cameraCenter: (0, 0));
        Assert.Equal(0, panned.StartX);
        Assert.Equal(0, panned.StartY);
        Assert.DoesNotContain(panned.Cells.SelectMany(row => row), cell => cell.IsParty);
        Assert.Contains("Local view x0..4 y0..4", OverlandMapView.BuildViewportSummary(panned), StringComparison.Ordinal);
    }

    [Fact]
    public void OverlandMapView_GoldenHeadlessSnapshot_MatchesExpectedVisualLines()
    {
        var map = new OverlandMapSnapshotMessage
        {
            WorldName = "Golden Frontier",
            Width = 3,
            Height = 3,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 1, Y = 1 },
            Tiles = new[]
            {
                new OverlandTileMessage { X = 0, Y = 0, Visibility = "Visited", BiomeId = "borderland-woods", BiomeName = "Borderland Woods", DangerTier = 2 },
                new OverlandTileMessage { X = 1, Y = 0, Visibility = "Revealed", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1 },
                new OverlandTileMessage { X = 2, Y = 0, Visibility = "Visited", BiomeId = "ocean", BiomeName = "Ocean", DangerTier = 1, IsWater = true },
                new OverlandTileMessage { X = 0, Y = 1, Visibility = "Visited", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1, HasBridge = true },
                new OverlandTileMessage { X = 1, Y = 1, Visibility = "Visited", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1 },
                new OverlandTileMessage { X = 2, Y = 1, Visibility = "Visited", BiomeId = "grassy-plains", BiomeName = "Grassy Plains", DangerTier = 1, HasRiver = true, RoadKind = "Road" },
                new OverlandTileMessage { X = 0, Y = 2, Visibility = "Visited", BiomeId = "craggy-hills", BiomeName = "Craggy Hills", DangerTier = 2 },
                new OverlandTileMessage { X = 1, Y = 2, Visibility = "Visited", BiomeId = "hollow-marsh", BiomeName = "Hollow Marsh", DangerTier = 2 },
            },
            Sites = new[]
            {
                new OverlandSiteMessage { SiteId = "site-dungeon", Name = "Old Keep", SiteKind = "Dungeon", X = 2, Y = 2, DangerTier = 3 },
            },
        };

        var plain = OverlandMapView.RenderPlainLines(map, 3, 3);
        Assert.Equal(new[] { "\".~", "=@r", "^,D" }, plain);
        var markup = OverlandMapView.RenderMarkupLines(map, 3, 3);
        Assert.Equal(
            new[]
            {
                "[green]\"[/][grey42].[/][blue]~[/]",
                "[blue]=[/][bold yellow]@[/][blue]r[/]",
                "[khaki1]^[/][darkolivegreen3],[/][bold red]D[/]",
            },
            markup);
        var routeMarkup = OverlandMapView.RenderMarkupLines(map, 3, 3, OverlandViewMode.Local, new[] { (0, 1) });
        Assert.Equal("[bold cyan on #1b3a4b]=[/][bold yellow]@[/][blue]r[/]", routeMarkup[1]);
    }

    [Fact]
    public void LocalScenePresenter_ShowsLightsLayerInfoLegendAndConnectorDirectory()
    {
        var ownerId = Guid.NewGuid();
        var snapshot = new GameSnapshotResponse
        {
            GameId = Guid.NewGuid(),
            SceneId = "lantern-hall",
            SceneName = "Lantern Hall",
            Width = 4,
            Height = 2,
            ActiveZ = 1,
            ElevationFeet = 10,
            CeilingHeightFeet = 12,
            LayerCount = 3,
            LowestZ = -1,
            HighestZ = 1,
            CurrentLightLevel = "Bright",
            TerrainRows = new[] { "....", "...." },
            ActiveParty = new[]
            {
                new GamePartyMemberSnapshotMessage { CharacterId = Guid.NewGuid(), OwnerId = ownerId, Name = "Aria", X = 1, Y = 1, Z = 1, CurrentHp = 10, MaxHp = 10 },
            },
            Doors = new[]
            {
                new GameDoorSnapshotMessage { DoorId = "open-door", X = 0, Y = 1, Z = 1, Open = true },
            },
            Traps = new[]
            {
                new GameTrapSnapshotMessage { TrapId = "detected", Name = "Dart", X = 2, Y = 1, Z = 1, Detected = true },
                new GameTrapSnapshotMessage { TrapId = "triggered", Name = "Pit", X = 3, Y = 1, Z = 1, Triggered = true },
            },
            Lights = new[]
            {
                new GameSceneLightMessage { X = 2, Y = 0, Z = 1, LightSourceId = "torch", Name = "Torch", IsLit = true, BrightRadiusFeet = 20, DimRadiusFeet = 20 },
                new GameSceneLightMessage { X = 3, Y = 0, Z = 1, LightSourceId = "candle", Name = "Candle", IsLit = false },
                new GameSceneLightMessage { X = 1, Y = 0, Z = 0, LightSourceId = "torch", Name = "Downstairs Torch", IsLit = true },
            },
            VerticalConnectors = new[]
            {
                new SceneVerticalConnectorSnapshotMessage
                {
                    ConnectorId = "stairs-down",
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
        };

        var view = LocalScenePresenter.BuildSliceView(snapshot);
        Assert.Equal('L', view.Grid[0][2]);
        Assert.Equal('.', view.Grid[0][3]);
        Assert.Equal('\'', view.Grid[1][0]);
        Assert.Equal('@', view.Grid[1][1]);
        Assert.Equal('!', view.Grid[1][2]);
        Assert.Equal('*', view.Grid[1][3]);
        Assert.Equal(2, view.Lights.Count);

        var indicator = LocalScenePresenter.BuildSliceIndicator(snapshot);
        Assert.Contains("Z=1", indicator, StringComparison.Ordinal);
        Assert.Contains("Layers Z=-1..1 (3 total)", indicator, StringComparison.Ordinal);
        Assert.Contains("Light Bright", indicator, StringComparison.Ordinal);
        var legend = LocalScenePresenter.BuildSceneLegend();
        Assert.Contains("L light", legend, StringComparison.Ordinal);
        Assert.Contains("D locked", legend, StringComparison.Ordinal);
        Assert.Contains("' open", legend, StringComparison.Ordinal);
        Assert.Contains("* triggered", legend, StringComparison.Ordinal);
        Assert.Contains("x disarmed", legend, StringComparison.Ordinal);
        Assert.Contains("? last known", legend, StringComparison.Ordinal);
        Assert.Contains("< up", legend, StringComparison.Ordinal);
        var directory = LocalScenePresenter.BuildConnectorDirectory(snapshot);
        var connector = Assert.Single(directory);
        Assert.Contains("stairs (>) at (1,1) -> Z=0", connector, StringComparison.Ordinal);
        Assert.Equal("light", DawnLikeTileRenderer.ResolveTileKey('L'));
        Assert.NotEqual(DawnLikeTileRenderer.ResolveTileKey('.'), DawnLikeTileRenderer.ResolveTileKey('L'));

        // Classic ASCII uses a compact camera-centered viewport rather than emitting 8-column blocks (#116).
        var compact = LocalMapViewport.Compute(mapWidth: 40, mapHeight: 30, centerX: 25, centerY: 20, viewportCols: 18, viewportRows: 10);
        Assert.Equal(18, compact.Width);
        Assert.Equal(10, compact.Height);
        Assert.Equal(16, compact.StartX);
        Assert.Equal(15, compact.StartY);
        Assert.InRange(compact.StartX + compact.Width, 0, 40);
        Assert.InRange(compact.StartY + compact.Height, 0, 30);
        var clamped = LocalMapViewport.Compute(mapWidth: 12, mapHeight: 8, centerX: 0, centerY: 0, viewportCols: 20, viewportRows: 20);
        Assert.Equal(new LocalMapViewportBounds(0, 0, 12, 8), clamped);
    }

    [Fact]
    public void OverlandControllerAndKeyBindings_ExposeViewCycleAndInspector()
    {
        var controller = new OverlandPlayController();
        Assert.Equal(OverlandViewMode.Local, controller.ViewMode);
        Assert.Equal(OverlandViewMode.Overview, controller.CycleViewMode());
        Assert.Equal("Overview", OverlandPlayController.FormatViewMode(controller.ViewMode));
        Assert.Equal(OverlandViewMode.Local, controller.CycleViewMode());
        controller.SetPace(OverlandTravelPace.Fast);
        controller.CycleViewMode();
        controller.Reset();
        Assert.Equal(OverlandTravelPace.Normal, controller.Pace);
        Assert.Equal(OverlandViewMode.Local, controller.ViewMode);
        Assert.Equal(new OverlandKeyAction(OverlandKeyActionKind.CycleView), OverlandPlayController.ResolveKey(ConsoleKey.M));

        var bindings = new KeyBindingSet();
        Assert.Equal("M", bindings.FormatKey(KeyActions.CycleOverlandView));
        Assert.Equal("F4", bindings.FormatKey(KeyActions.ToggleInspector));
        Assert.Equal(KeyActions.CycleOverlandView, bindings.MatchAction(KeyOf('M', ConsoleKey.M), KeyContext.Overland));
        Assert.Equal(KeyActions.Spellbook, bindings.MatchAction(KeyOf('M', ConsoleKey.M), KeyContext.LocalScene));
        Assert.Equal(KeyActions.ToggleInspector, bindings.MatchAction(KeyOf('\0', ConsoleKey.F4), KeyContext.Overland));
        Assert.Equal(KeyActions.ToggleInspector, bindings.MatchAction(KeyOf('\0', ConsoleKey.F4), KeyContext.LocalScene));
        Assert.Equal(KeyActions.ToggleInspector, bindings.MatchAction(KeyOf('\0', ConsoleKey.F4), KeyContext.Combat));

        var overlandHelp = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.Overland, bindings));
        Assert.Contains("Map View (Local/Overview): M", overlandHelp, StringComparison.Ordinal);
        Assert.Contains("Inspector overlay: F4", overlandHelp, StringComparison.Ordinal);
        Assert.Contains("route preview highlighted", overlandHelp, StringComparison.Ordinal);
        var localHelp = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.LocalScene, bindings));
        Assert.Contains("Inspector overlay: F4", localHelp, StringComparison.Ordinal);
        Assert.Contains("L light", localHelp, StringComparison.Ordinal);
        var onboarding = string.Join('\n', TuiOnboardingText.BuildGameplayHintLines(bindings));
        Assert.Contains("M toggles Local/Overview", onboarding, StringComparison.Ordinal);
        Assert.Contains("F4 toggles the Inspector", onboarding, StringComparison.Ordinal);
    }

    [Fact]
    public void TuiMapMarkup_LocalSceneCellNeverEmitsDuplicateBackground()
    {
        var token = TuiMapMarkup.FormatLocalSceneCell('a', "bold white on #7a1f1f", "#1b232b");
        Assert.Equal("[bold white on #1b232b]a [/]", token);
        Assert.Equal(1, token.Split(" on ", StringSplitOptions.None).Length - 1);
        Assert.Equal("[bold red on #1b232b]! [/]", TuiMapMarkup.FormatLocalSceneCell('!', "bold red", "#1b232b"));
    }

    [Fact]
    public void TuiInspector_ShowsActiveRuleVariantsOrDefault()
    {
        Assert.Equal("Default (none)", TuiInspector.FormatRuleVariants(null));
        Assert.Equal("Default (none)", TuiInspector.FormatRuleVariants(new Engine.Protocol.GameRuleVariantsMessage()));
        Assert.Equal(
            "Multiclassing, Milestone Leveling, Encumbrance Variant, Weightless Coins",
            TuiInspector.FormatRuleVariants(new Engine.Protocol.GameRuleVariantsMessage
            {
                MulticlassingEnabled = true,
                MilestoneLeveling = true,
                EncumbranceVariant = true,
                WeightlessCoins = true,
            }));
        var snapshot = new Engine.Protocol.GameSnapshotResponse
        {
            RuleVariants = new Engine.Protocol.GameRuleVariantsMessage { WeightlessCoins = true },
        };
        var text = string.Join('\n', TuiInspector.BuildLines(snapshot, null, null, OverlandViewMode.Local, OverlandTravelPace.Normal));
        Assert.Contains("Rules Variants: Weightless Coins", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TuiInspector_RendersGatedSeedTileRegionSceneAndPendingTravelDiagnostics()
    {
        var map = new OverlandMapSnapshotMessage
        {
            WorldName = "Frontier",
            ThemeId = "wilds-borderlands",
            PresetId = "raider-gauntlet",
            Width = 24,
            Height = 24,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 3, Y = 4 },
            Tiles = new[]
            {
                new OverlandTileMessage { X = 3, Y = 4, Visibility = "Visited", BiomeId = "plains", BiomeName = "Plains", DangerTier = 2, RoadKind = "Road", HasRiver = true, Elevation = 0.4 },
                new OverlandTileMessage { X = 4, Y = 4, Visibility = "Revealed", BiomeId = "woods", BiomeName = "Woods", DangerTier = 2, Elevation = 0.5 },
            },
            Sites = new[]
            {
                new OverlandSiteMessage
                {
                    SiteId = "site-1",
                    Name = "Haven",
                    SiteKind = "Settlement",
                    TemplateId = "frontier-town",
                    ThemeId = "wilds-borderlands",
                    BiomeId = "plains",
                    X = 3,
                    Y = 4,
                    SettlementTier = 2,
                    IsVisited = true,
                    IsCleared = false,
                    IsTrackedQuestTarget = false,
                },
            },
            Routes = new[] { new OverlandRouteMessage { FromSiteId = "site-1", ToSiteId = "site-2", Path = new[] { new OverlandCoordinateMessage { X = 3, Y = 4 } } } },
            PendingTravel = new PendingTravelMessage
            {
                DestinationLabel = "Old Keep",
                TravelPace = OverlandTravelPace.Slow,
                EncounterSceneId = "clearing-1",
            },
        };
        var snapshot = new GameSnapshotResponse
        {
            GameId = Guid.NewGuid(),
            ViewMode = GameViewMode.Overland,
            OverlandPosition = new OverlandCoordinateMessage { X = 3, Y = 4 },
            ElapsedSeconds = 3661,
            PendingTravel = map.PendingTravel,
        };
        var diagnostics = new RunDiagnosticsResponse
        {
            Success = true,
            IsHost = true,
            IsProceduralWorld = true,
            WorldName = "Frontier",
            ThemeId = "wilds-borderlands",
            PresetId = "raider-gauntlet",
            GeneratorVersion = "1.0.0",
            Width = 24,
            Height = 24,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 3, Y = 4 },
            TileBiomeId = "plains",
            TileBiomeName = "Plains",
            TileDangerTier = 2,
            TileRoadKind = "Road",
            TileHasRiver = true,
            TileElevation = 0.4,
            RegionKey = "region-0-0",
            RegionCultureId = "borderlander",
            RegionCultureName = "Borderlander",
            RevealedTileCount = 4,
            VisitedTileCount = 2,
            DiscoveredSiteCount = 2,
            KnownRouteCount = 1,
            WorldSeed = 987654321UL,
            TotalSiteCount = 9,
            UndiscoveredSiteCount = 7,
            RealizedSiteCount = 1,
        };

        var hostText = string.Join('\n', TuiInspector.BuildLines(snapshot, map, diagnostics, OverlandViewMode.Overview, OverlandTravelPace.Normal));
        Assert.Contains("Mode Overland | Combat no | Clock 01:01:01 | Snapshot projection LayerSlice2D", hostText, StringComparison.Ordinal);
        Assert.Contains("Run: Frontier | Theme wilds-borderlands | Preset raider-gauntlet | 24x24 tiles @ 6 mi/tile", hostText, StringComparison.Ordinal);
        Assert.Contains("View: Overview | Pace Normal", hostText, StringComparison.Ordinal);
        Assert.Contains("Seed: 987654321 | Host: yes | Generator 1.0.0", hostText, StringComparison.Ordinal);
        Assert.Contains("Tile (3,4) Plains (plains) | Danger T2 | Road Road | Water no River yes Bridge no | Elev 0.40", hostText, StringComparison.Ordinal);
        Assert.Contains("Region: region-0-0 | Culture: Borderlander", hostText, StringComparison.Ordinal);
        Assert.Contains("Site: Haven (site-1) | Settlement | Template frontier-town | Tier 2 | Theme wilds-borderlands | Biome plains | Visited yes Cleared no Tracked no", hostText, StringComparison.Ordinal);
        Assert.Contains("Fog: 1 revealed, 1 visited | Sites 1 discovered | Routes 1 known", hostText, StringComparison.Ordinal);
        Assert.Contains("Host totals: 9 sites (7 undiscovered) | 1 realized records", hostText, StringComparison.Ordinal);
        Assert.Contains("Pending travel: Old Keep | pace Slow | encounter scene clearing-1", hostText, StringComparison.Ordinal);

        diagnostics.IsHost = false;
        diagnostics.WorldSeed = null;
        diagnostics.TotalSiteCount = null;
        diagnostics.UndiscoveredSiteCount = null;
        diagnostics.RealizedSiteCount = null;
        var nonHostText = string.Join('\n', TuiInspector.BuildLines(snapshot, map, diagnostics, OverlandViewMode.Local, OverlandTravelPace.Normal));
        Assert.Contains("Seed: hidden (host only) | Host: no | Generator 1.0.0", nonHostText, StringComparison.Ordinal);
        Assert.DoesNotContain("987654321", nonHostText, StringComparison.Ordinal);
        Assert.DoesNotContain("Host totals:", nonHostText, StringComparison.Ordinal);

        var localSnapshot = new GameSnapshotResponse
        {
            GameId = Guid.NewGuid(),
            ViewMode = GameViewMode.LocalScene,
            SceneId = "dungeon-1",
            SceneName = "Dungeon",
            Width = 10,
            Height = 8,
            ActiveZ = 1,
            ElevationFeet = 10,
            CeilingHeightFeet = 12,
            LayerCount = 3,
            LowestZ = -1,
            HighestZ = 1,
            CurrentLightLevel = "Dim",
            ActiveParty = new[]
            {
                new GamePartyMemberSnapshotMessage { CharacterId = Guid.NewGuid(), OwnerId = Guid.NewGuid(), Name = "Aria", X = 2, Y = 3, Z = 1, CurrentHp = 10, MaxHp = 10 },
            },
            Lights = new[] { new GameSceneLightMessage { X = 2, Y = 2, Z = 1, LightSourceId = "torch", Name = "Torch", IsLit = true } },
            Doors = new[] { new GameDoorSnapshotMessage { DoorId = "door-1", X = 4, Y = 3, Z = 1 } },
            Traps = new[] { new GameTrapSnapshotMessage { TrapId = "trap-1", Name = "Dart", X = 5, Y = 3, Z = 1, Detected = true } },
            VerticalConnectors = new[]
            {
                new SceneVerticalConnectorSnapshotMessage { ConnectorId = "stairs", Kind = "Stairs", FromX = 2, FromY = 3, FromZ = 1, ToX = 2, ToY = 3, ToZ = 0, Bidirectional = true, Glyph = ">" },
            },
        };
        var localLines = string.Join('\n', TuiInspector.BuildLines(localSnapshot, null, null, OverlandViewMode.Local, OverlandTravelPace.Normal));
        Assert.Contains("Scene: dungeon-1 \"Dungeon\" 10x8 | Slice Z=1 Floor 10 ft Ceiling 12 ft | Layers 3 (Z=-1..1)", localLines, StringComparison.Ordinal);
        Assert.Contains("Focus: Aria (2,3,1) | Party 1 | Combatants 0", localLines, StringComparison.Ordinal);
        Assert.Contains("Lighting: focus Dim | lights 1 on slice (1 lit) | doors 1 | traps 1/1 detected | connectors 1", localLines, StringComparison.Ordinal);
        Assert.Contains("Pending travel: none", localLines, StringComparison.Ordinal);
    }

    [Fact]
    public void TuiPresentationFeedback_ReportsSceneAndOverlandTransitions()
    {
        var map = new OverlandMapSnapshotMessage
        {
            WorldName = "Frontier",
            PartyPosition = new OverlandCoordinateMessage { X = 5, Y = 6 },
        };
        var overland = new GameSnapshotResponse
        {
            ViewMode = GameViewMode.Overland,
            OverlandPosition = new OverlandCoordinateMessage { X = 5, Y = 6 },
        };
        var first = TuiPresentationFeedback.DetectTransition(null, overland, map);
        Assert.Null(first.Notice);
        Assert.Equal("Overland|", first.SceneKey);

        var local = new GameSnapshotResponse
        {
            ViewMode = GameViewMode.LocalScene,
            SceneId = "cave",
            SceneName = "Cave",
            ActiveZ = 1,
            ElevationFeet = 10,
            CeilingHeightFeet = 12,
        };
        var entered = TuiPresentationFeedback.DetectTransition(first.SceneKey, local, map);
        Assert.Equal("LocalScene|cave", entered.SceneKey);
        Assert.Equal("Entered Cave (Z=1, Floor 10 ft, Ceiling 12 ft).", entered.Notice);

        var keep = new GameSnapshotResponse
        {
            ViewMode = GameViewMode.LocalScene,
            SceneId = "keep",
            SceneName = "Keep",
            ActiveZ = 0,
            ElevationFeet = 0,
            CeilingHeightFeet = 10,
        };
        var traveled = TuiPresentationFeedback.DetectTransition(entered.SceneKey, keep, map);
        Assert.Equal("Traveled to Keep (Z=0, Floor 0 ft, Ceiling 10 ft).", traveled.Notice);

        var returned = TuiPresentationFeedback.DetectTransition(traveled.SceneKey, overland, map);
        Assert.Equal("Returned to overland: Frontier (5,6).", returned.Notice);
        Assert.Null(TuiPresentationFeedback.DetectTransition(returned.SceneKey, overland, map).Notice);
        Assert.Equal(
            "Old Keep | pace Fast | encounter scene clearing-1",
            TuiPresentationFeedback.FormatPendingTravel(new PendingTravelMessage
            {
                DestinationLabel = "Old Keep",
                TravelPace = OverlandTravelPace.Fast,
                EncounterSceneId = "clearing-1",
            }));
        Assert.Equal("none", TuiPresentationFeedback.FormatPendingTravel(null));
    }

    private static ConsoleKeyInfo KeyOf(char keyChar, ConsoleKey key, bool shift = false)
        => new(keyChar, key, shift, alt: false, control: false);
}

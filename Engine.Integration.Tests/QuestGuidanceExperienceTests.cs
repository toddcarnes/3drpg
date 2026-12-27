// <copyright file="QuestGuidanceExperienceTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

/// <summary>Tests for tracked quest HUD, journal travel guards, travel previews, and map/site guidance markers.</summary>
public sealed class QuestGuidanceExperienceTests
{
    [Fact]
    public void Hud_FormatsTrackedQuestLocationAndEmptyHint()
    {
        var empty = new GameSnapshotResponse();
        Assert.Equal("No tracked quest - [J] Journal", QuestGuidanceExperience.BuildHudLine(empty, OverlandTravelPace.Normal));
        Assert.Equal("No tracked quest", QuestGuidanceExperience.BuildHudLine(empty, OverlandTravelPace.Normal, narrow: true));

        var snapshot = new GameSnapshotResponse
        {
            ViewMode = GameViewMode.Overland,
            TrackedQuest = new GameTrackedQuestMessage
            {
                QuestId = "q1",
                Name = "Clear the Watchtower",
                StageName = "Clear the Goblin Patrol",
                Status = "Active",
                ObjectiveText = "Defeat the goblins (0/1)",
                Location = new QuestLocationMessage
                {
                    SiteId = "site-ruin",
                    Name = "Old Ruin",
                    Kind = "OverlandSite",
                    IsKnown = true,
                    BearingLabel = "NE",
                    DistanceMiles = 18.5,
                    EtaFastSeconds = 14400,
                    EtaNormalSeconds = 5400,
                    EtaSlowSeconds = 10800,
                },
            },
        };

        var full = QuestGuidanceExperience.BuildHudLine(snapshot, OverlandTravelPace.Normal);
        Assert.Contains("Clear the Watchtower", full, StringComparison.Ordinal);
        Assert.Contains("Clear the Goblin Patrol", full, StringComparison.Ordinal);
        Assert.Contains("Defeat the goblins (0/1)", full, StringComparison.Ordinal);
        Assert.Contains("Old Ruin, 18.5 mi, 1h30m, NE", full, StringComparison.Ordinal);
        Assert.DoesNotContain("return to overland", full, StringComparison.Ordinal);

        var narrow = QuestGuidanceExperience.BuildHudLine(snapshot, OverlandTravelPace.Fast, narrow: true);
        Assert.Equal("Tracked: Clear the Watchtower - Old Ruin, 18.5 mi, 4h, NE", narrow);
        Assert.Contains("1h30m", QuestGuidanceExperience.BuildHudLine(snapshot, OverlandTravelPace.Normal));
        Assert.Contains("3h", QuestGuidanceExperience.BuildHudLine(snapshot, OverlandTravelPace.Slow));
        Assert.Contains("[bold yellow]", QuestGuidanceExperience.BuildHudMarkup(snapshot, OverlandTravelPace.Normal), StringComparison.Ordinal);

        snapshot.ViewMode = GameViewMode.LocalScene;
        Assert.Contains("(return to overland)", QuestGuidanceExperience.BuildHudLine(snapshot, OverlandTravelPace.Normal), StringComparison.Ordinal);

        snapshot.ViewMode = GameViewMode.Overland;
        snapshot.TrackedQuest!.Location!.IsHere = true;
        Assert.Contains("Old Ruin (here)", QuestGuidanceExperience.BuildHudLine(snapshot, OverlandTravelPace.Normal), StringComparison.Ordinal);
    }

    [Fact]
    public void TravelAvailability_ReportsGuardsForJournalDirectTravel()
    {
        var overland = new GameSnapshotResponse { ViewMode = GameViewMode.Overland };
        var location = new QuestLocationMessage
        {
            SiteId = "site-ruin",
            Name = "Old Ruin",
            Kind = "OverlandSite",
            IsKnown = true,
        };
        Assert.True(QuestGuidanceExperience.GetTravelAvailability(overland, location).Allowed);
        Assert.Equal("No target location.", QuestGuidanceExperience.GetTravelAvailability(overland, null).Reason);

        var scene = new QuestLocationMessage { Name = "Old Ruin", Kind = "Scene", IsKnown = true };
        Assert.Equal("Scene target - use scene exits.", QuestGuidanceExperience.GetTravelAvailability(overland, scene).Reason);
        var unknown = new QuestLocationMessage { SiteId = "site-ruin", Name = "Old Ruin", Kind = "OverlandSite", IsKnown = false };
        Assert.Equal("Target site is undiscovered.", QuestGuidanceExperience.GetTravelAvailability(overland, unknown).Reason);
        Assert.Equal("Cannot travel while in combat.", QuestGuidanceExperience.GetTravelAvailability(new GameSnapshotResponse { ViewMode = GameViewMode.Overland, InCombat = true }, location).Reason);
        Assert.Equal("Return to the overland map to travel.", QuestGuidanceExperience.GetTravelAvailability(new GameSnapshotResponse { ViewMode = GameViewMode.LocalScene }, location).Reason);
        Assert.Equal("Target is here in Old Ruin - use scene exits or talk to the target.", QuestGuidanceExperience.GetTravelAvailability(overland, new QuestLocationMessage { SiteId = "site-ruin", Name = "Old Ruin", Kind = "OverlandSite", IsKnown = true, IsHere = true }).Reason);
    }

    [Fact]
    public void TravelPreviewLines_ShowPaceComparisonRiskAndInterruptionCap()
    {
        var preview = new OverlandTravelPreviewResponse
        {
            Success = true,
            TargetLabel = "Old Ruin",
            SelectedPace = OverlandTravelPace.Normal,
            RouteSummary = "18.5 mi (9.0 highway, 9.5 off-road; 1 bridge(s), 0 river crossing(s))",
            MaxEncounterInterruptions = 1,
            Paces = new[]
            {
                new OverlandPacePreviewMessage
                {
                    Pace = OverlandTravelPace.Fast,
                    ElapsedSeconds = 16650,
                    EncounterRiskChance = 0.22,
                    EncounterRiskLabel = "Moderate",
                    HazardRiskChance = 0.04,
                    HazardRiskLabel = "Low",
                    DifficultyLabel = "Low-Moderate",
                    EffectsSummary = "Perception Disadvantage, Survival Disadvantage, Stealth Disadvantage",
                },
                new OverlandPacePreviewMessage
                {
                    Pace = OverlandTravelPace.Normal,
                    ElapsedSeconds = 22200,
                    EncounterRiskChance = 0.22,
                    EncounterRiskLabel = "Moderate",
                    HazardRiskChance = 0.04,
                    HazardRiskLabel = "Low",
                    DifficultyLabel = "Low-Moderate",
                    EffectsSummary = "Perception Normal, Survival Normal, Stealth Disadvantage",
                },
                new OverlandPacePreviewMessage
                {
                    Pace = OverlandTravelPace.Slow,
                    ElapsedSeconds = 33300,
                    EncounterRiskChance = 0.22,
                    EncounterRiskLabel = "Moderate",
                    HazardRiskChance = 0.04,
                    HazardRiskLabel = "Low",
                    DifficultyLabel = "Low-Moderate",
                    EffectsSummary = "Perception Advantage, Survival Advantage, Stealth Normal",
                },
            },
        };
        var lines = QuestGuidanceExperience.BuildTravelPreviewLines(preview);
        Assert.Contains(lines, line => line.Contains("Selected pace: Normal", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Route: 18.5 mi", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("  Fast:", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("> Normal:", StringComparison.Ordinal) && line.Contains("~22%", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.StartsWith("  Slow:", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("at most 1 encounter interruption", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Difficulty: Low-Moderate", StringComparison.Ordinal));
    }

    [Fact]
    public void Controller_SetsPaceAndBuildsAbandonRequest()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var controller = new OverlandPlayController();
        controller.SetPace(OverlandTravelPace.Fast);
        Assert.Equal(OverlandTravelPace.Fast, controller.Pace);
        var abandon = controller.BuildAbandonTravelRequest(playerId, gameId);
        Assert.Equal(playerId, abandon.PlayerId);
        Assert.Equal(gameId, abandon.GameId);
    }

    [Fact]
    public void OverlandSiteEntries_PinTrackedTargetAndExposeBadges()
    {
        var map = new OverlandMapSnapshotMessage
        {
            Width = 20,
            Height = 20,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 10, Y = 10 },
            Sites = new[]
            {
                new OverlandSiteMessage
                {
                    SiteId = "near",
                    Name = "Near Camp",
                    SiteKind = "Camp",
                    X = 11,
                    Y = 10,
                    DangerTier = 1,
                    IsVisited = true,
                },
                new OverlandSiteMessage
                {
                    SiteId = "tracked",
                    Name = "Distant Ruin",
                    SiteKind = "Ruin",
                    X = 18,
                    Y = 10,
                    DangerTier = 3,
                    IsVisited = true,
                    IsCleared = true,
                    ActiveQuestIds = new[] { "q1" },
                    IsTrackedQuestTarget = true,
                },
            },
        };
        var entries = OverlandMapView.GetSiteEntries(map);
        Assert.Equal("tracked", entries[0].SiteId);
        Assert.True(entries[0].IsTrackedQuestTarget);
        Assert.True(entries[0].HasActiveQuest);
        Assert.True(entries[0].IsVisited);
        Assert.True(entries[0].IsCleared);
        Assert.Equal("[Quest] [Tracked] [Visited] [Cleared]", QuestGuidanceExperience.FormatSiteBadges(entries[0]));
        Assert.Equal("[Visited]", QuestGuidanceExperience.FormatSiteBadges(entries[1]));
    }

    [Fact]
    public void OverlandViewport_ShowsTrackedMarkerAndOffScreenEdgeBearing()
    {
        var map = new OverlandMapSnapshotMessage
        {
            Width = 20,
            Height = 20,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 10, Y = 10 },
            Tiles = new[]
            {
                new OverlandTileMessage { X = 10, Y = 10, Visibility = "Visited", BiomeId = "grassy-plains", IsPassable = true },
                new OverlandTileMessage { X = 12, Y = 10, Visibility = "Visited", BiomeId = "grassy-plains", IsPassable = true },
            },
            Sites = new[]
            {
                new OverlandSiteMessage
                {
                    SiteId = "visible",
                    Name = "Visible Ruin",
                    SiteKind = "Ruin",
                    X = 12,
                    Y = 10,
                    IsTrackedQuestTarget = true,
                    ActiveQuestIds = new[] { "q1" },
                },
            },
        };
        var visibleViewport = OverlandMapView.BuildViewport(map, 5, 5);
        var trackedCell = visibleViewport.Cells[2][4];
        Assert.Equal('!', trackedCell.Glyph);
        Assert.True(trackedCell.IsTrackedQuestTarget);
        Assert.True(trackedCell.IsQuestRelevant);
        Assert.Contains("[bold magenta]![/]", OverlandMapView.RenderMarkupLines(map, 5, 5)[2], StringComparison.Ordinal);

        map.Sites = new[]
        {
            new OverlandSiteMessage
            {
                SiteId = "far",
                Name = "Far Ruin",
                SiteKind = "Ruin",
                X = 19,
                Y = 10,
                IsTrackedQuestTarget = true,
                ActiveQuestIds = new[] { "q1" },
            },
        };
        var edgeViewport = OverlandMapView.BuildViewport(map, 5, 5);
        var edgeCell = edgeViewport.Cells[2][4];
        Assert.Equal('>', edgeCell.Glyph);
        Assert.True(edgeCell.IsWaypointEdge);
        Assert.True(edgeCell.IsTrackedQuestTarget);
        Assert.Equal('>', OverlandMapView.RenderPlainLines(map, 5, 5)[2][4]);
        Assert.Contains("[bold magenta]>[/]", OverlandMapView.RenderMarkupLines(map, 5, 5)[2], StringComparison.Ordinal);
    }
}

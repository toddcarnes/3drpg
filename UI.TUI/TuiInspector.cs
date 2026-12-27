// <copyright file="TuiInspector.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Pure transition-feedback helpers for entering/leaving scenes and returning to overland.</summary>
internal static class TuiPresentationFeedback
{
    /// <summary>Detects view/scene transitions and produces a concise player-facing notice.</summary>
    /// <param name="previousSceneKey">Previous transition key returned by this method, or null on first render.</param>
    /// <param name="snapshot">New game snapshot.</param>
    /// <param name="map">Optional overland map snapshot for world name/coordinates.</param>
    /// <returns>New transition key and an optional notice when the view or scene changed.</returns>
    public static (string SceneKey, string? Notice) DetectTransition(
        string? previousSceneKey,
        GameSnapshotResponse snapshot,
        OverlandMapSnapshotMessage? map)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var currentKey = string.Create(
            CultureInfo.InvariantCulture,
            $"{snapshot.ViewMode}|{snapshot.SceneId ?? string.Empty}");
        if (previousSceneKey is null || string.Equals(previousSceneKey, currentKey, StringComparison.Ordinal))
        {
            return (currentKey, null);
        }

        var wasOverland = previousSceneKey.StartsWith("Overland|", StringComparison.Ordinal);
        if (snapshot.ViewMode == GameViewMode.Overland)
        {
            var worldName = string.IsNullOrWhiteSpace(map?.WorldName) ? "Overland Map" : map!.WorldName;
            var x = snapshot.OverlandPosition?.X ?? map?.PartyPosition?.X ?? 0;
            var y = snapshot.OverlandPosition?.Y ?? map?.PartyPosition?.Y ?? 0;
            var prefix = wasOverland ? "Overland map" : "Returned to overland";
            return (currentKey, string.Create(CultureInfo.InvariantCulture, $"{prefix}: {worldName} ({x},{y})."));
        }

        var sceneName = string.IsNullOrWhiteSpace(snapshot.SceneName) ? "scene" : snapshot.SceneName;
        var action = wasOverland ? "Entered" : "Traveled to";
        return (
            currentKey,
            string.Create(
                CultureInfo.InvariantCulture,
                $"{action} {sceneName} (Z={snapshot.ActiveZ}, Floor {snapshot.ElevationFeet} ft, Ceiling {snapshot.CeilingHeightFeet} ft)."));
    }

    /// <summary>Formats a compact pending-travel summary for diagnostics and headers.</summary>
    /// <param name="pending">Pending interrupted travel, or null.</param>
    /// <returns>Display label.</returns>
    public static string FormatPendingTravel(PendingTravelMessage? pending)
    {
        if (pending is null)
        {
            return "none";
        }

        var label = !string.IsNullOrWhiteSpace(pending.DestinationLabel)
            ? pending.DestinationLabel
            : !string.IsNullOrWhiteSpace(pending.TargetSiteId)
                ? pending.TargetSiteId
                : pending.TargetX.HasValue && pending.TargetY.HasValue
                    ? string.Create(CultureInfo.InvariantCulture, $"({pending.TargetX.Value},{pending.TargetY.Value})")
                    : "unknown";
        var pace = pending.TravelPace switch
        {
            OverlandTravelPace.Fast => "Fast",
            OverlandTravelPace.Slow => "Slow",
            _ => "Normal",
        };
        var encounter = string.IsNullOrWhiteSpace(pending.EncounterSceneId)
            ? string.Empty
            : $" | encounter scene {pending.EncounterSceneId}";
        return string.Create(CultureInfo.InvariantCulture, $"{label} | pace {pace}{encounter}");
    }
}

/// <summary>Builds plain-text inspector/diagnostics overlay lines from snapshots and gated server diagnostics.</summary>
internal static class TuiInspector
{
    /// <summary>Builds inspector lines for the active view mode.</summary>
    /// <param name="snapshot">Game snapshot.</param>
    /// <param name="map">Optional overland snapshot.</param>
    /// <param name="diagnostics">Optional host-gated run diagnostics.</param>
    /// <param name="viewMode">Current overland map view mode.</param>
    /// <param name="pace">Current overland travel pace.</param>
    /// <param name="playerId">Local player id for focus resolution.</param>
    /// <returns>Ordered plain-text diagnostic lines.</returns>
    public static IReadOnlyList<string> BuildLines(
        GameSnapshotResponse snapshot,
        OverlandMapSnapshotMessage? map,
        RunDiagnosticsResponse? diagnostics,
        OverlandViewMode viewMode,
        OverlandTravelPace pace,
        Guid? playerId = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var lines = new List<string>
        {
            string.Create(
                CultureInfo.InvariantCulture,
                $"Mode {snapshot.ViewMode} | Combat {(snapshot.InCombat ? "yes" : "no")} | Clock {TimeSpan.FromSeconds(snapshot.ElapsedSeconds):hh\\:mm\\:ss} | Snapshot projection {snapshot.ProjectionMode}"),
        };

        if (snapshot.ViewMode == GameViewMode.Overland)
        {
            lines.AddRange(BuildOverlandLines(snapshot, map, diagnostics, viewMode, pace));
        }
        else
        {
            lines.AddRange(BuildLocalSceneLines(snapshot, diagnostics, playerId));
        }

        lines.Add($"Rules Variants: {FormatRuleVariants(snapshot.RuleVariants)}");
        return lines;
    }

    internal static string FormatRuleVariants(GameRuleVariantsMessage? variants)
    {
        if (variants is null)
        {
            return "Default (none)";
        }

        var active = new List<string>();
        if (variants.MulticlassingEnabled)
        {
            active.Add("Multiclassing");
        }

        if (variants.MilestoneLeveling)
        {
            active.Add("Milestone Leveling");
        }

        if (variants.EncumbranceVariant)
        {
            active.Add("Encumbrance Variant");
        }

        if (variants.WeightlessCoins)
        {
            active.Add("Weightless Coins");
        }

        return active.Count == 0 ? "Default (none)" : string.Join(", ", active);
    }

    private static IEnumerable<string> BuildOverlandLines(
        GameSnapshotResponse snapshot,
        OverlandMapSnapshotMessage? map,
        RunDiagnosticsResponse? diagnostics,
        OverlandViewMode viewMode,
        OverlandTravelPace pace)
    {
        var worldName = FirstNonEmpty(diagnostics?.WorldName, map?.WorldName, snapshot.SceneDescription, "Overland Map");
        var themeId = FirstNonEmpty(diagnostics?.ThemeId, map?.ThemeId, "-");
        var presetId = FirstNonEmpty(diagnostics?.PresetId, map?.PresetId, "-");
        var width = diagnostics?.Width ?? map?.Width ?? 0;
        var height = diagnostics?.Height ?? map?.Height ?? 0;
        var tileMiles = diagnostics?.TileMiles ?? map?.TileMiles ?? 0;
        yield return string.Create(
            CultureInfo.InvariantCulture,
            $"Run: {worldName} | Theme {themeId} | Preset {presetId} | {width}x{height} tiles @ {tileMiles:0.#} mi/tile");
        yield return string.Create(
            CultureInfo.InvariantCulture,
            $"View: {OverlandPlayController.FormatViewMode(viewMode)} | Pace {OverlandPlayController.FormatPace(pace)} | Routes {map?.Routes?.Length ?? 0} known");
        if (diagnostics is null)
        {
            yield return "Seed: diagnostics pending | Host: unknown";
        }
        else
        {
            var seedText = diagnostics.WorldSeed.HasValue
                ? diagnostics.WorldSeed.Value.ToString(CultureInfo.InvariantCulture)
                : "hidden (host only)";
            yield return string.Create(
                CultureInfo.InvariantCulture,
                $"Seed: {seedText} | Host: {(diagnostics.IsHost ? "yes" : "no")} | Generator {FirstNonEmpty(diagnostics.GeneratorVersion, "-")}");
        }

        var posX = snapshot.OverlandPosition?.X ?? diagnostics?.PartyPosition?.X ?? map?.PartyPosition?.X ?? 0;
        var posY = snapshot.OverlandPosition?.Y ?? diagnostics?.PartyPosition?.Y ?? map?.PartyPosition?.Y ?? 0;
        var tile = map?.Tiles?.FirstOrDefault(candidate => candidate.X == posX && candidate.Y == posY);
        if (tile is null && diagnostics?.TileBiomeId is null)
        {
            yield return string.Create(CultureInfo.InvariantCulture, $"Tile ({posX},{posY}) unexplored / no local tile data");
        }
        else
        {
            var biomeName = FirstNonEmpty(diagnostics?.TileBiomeName, tile?.BiomeName, diagnostics?.TileBiomeId, tile?.BiomeId, "unknown");
            var biomeId = FirstNonEmpty(diagnostics?.TileBiomeId, tile?.BiomeId, "-");
            var danger = diagnostics?.TileDangerTier ?? tile?.DangerTier ?? 0;
            var road = FirstNonEmpty(diagnostics?.TileRoadKind, tile?.RoadKind, "None");
            var water = diagnostics?.TileIsWater ?? tile?.IsWater ?? false;
            var river = diagnostics?.TileHasRiver ?? tile?.HasRiver ?? false;
            var bridge = diagnostics?.TileHasBridge ?? tile?.HasBridge ?? false;
            var elevation = diagnostics?.TileElevation ?? tile?.Elevation ?? 0;
            yield return string.Create(
                CultureInfo.InvariantCulture,
                $"Tile ({posX},{posY}) {biomeName} ({biomeId}) | Danger T{danger} | Road {road} | Water {(water ? "yes" : "no")} River {(river ? "yes" : "no")} Bridge {(bridge ? "yes" : "no")} | Elev {elevation:0.00}");
        }

        yield return string.Create(
            CultureInfo.InvariantCulture,
            $"Region: {FirstNonEmpty(diagnostics?.RegionKey, "-")} | Culture: {FirstNonEmpty(diagnostics?.RegionCultureName, diagnostics?.RegionCultureId, "-")}");
        var currentSite = map?.Sites?.FirstOrDefault(site => site.X == posX && site.Y == posY);
        if (currentSite is null)
        {
            yield return "Site: none on current tile";
        }
        else
        {
            yield return string.Create(
                CultureInfo.InvariantCulture,
                $"Site: {currentSite.Name} ({currentSite.SiteId}) | {currentSite.SiteKind} | Template {FirstNonEmpty(currentSite.TemplateId, "-")} | Tier {currentSite.SettlementTier} | Theme {FirstNonEmpty(currentSite.ThemeId, "-")} | Biome {FirstNonEmpty(currentSite.BiomeId, "-")} | Visited {(currentSite.IsVisited ? "yes" : "no")} Cleared {(currentSite.IsCleared ? "yes" : "no")} Tracked {(currentSite.IsTrackedQuestTarget ? "yes" : "no")}");
        }

        var revealed = map?.Tiles?.Count(candidate => string.Equals(candidate.Visibility, "Revealed", StringComparison.OrdinalIgnoreCase)) ??
            diagnostics?.RevealedTileCount ?? 0;
        var visited = map?.Tiles?.Count(candidate => string.Equals(candidate.Visibility, "Visited", StringComparison.OrdinalIgnoreCase)) ??
            diagnostics?.VisitedTileCount ?? 0;
        var discovered = map?.Sites?.Length ?? diagnostics?.DiscoveredSiteCount ?? 0;
        yield return string.Create(
            CultureInfo.InvariantCulture,
            $"Fog: {revealed} revealed, {visited} visited | Sites {discovered} discovered | Routes {map?.Routes?.Length ?? diagnostics?.KnownRouteCount ?? 0} known");
        if (diagnostics?.TotalSiteCount.HasValue == true)
        {
            yield return string.Create(
                CultureInfo.InvariantCulture,
                $"Host totals: {diagnostics.TotalSiteCount.Value} sites ({diagnostics.UndiscoveredSiteCount ?? 0} undiscovered) | {diagnostics.RealizedSiteCount ?? 0} realized records");
        }

        yield return $"Pending travel: {TuiPresentationFeedback.FormatPendingTravel(snapshot.PendingTravel ?? map?.PendingTravel)}";
    }

    private static IEnumerable<string> BuildLocalSceneLines(
        GameSnapshotResponse snapshot,
        RunDiagnosticsResponse? diagnostics,
        Guid? playerId)
    {
        var sceneId = FirstNonEmpty(snapshot.SceneId, diagnostics?.CurrentSceneId, "-");
        var sceneName = FirstNonEmpty(snapshot.SceneName, diagnostics?.CurrentSceneName, "No Scene");
        var layerText = snapshot.LayerCount > 0
            ? string.Create(CultureInfo.InvariantCulture, $"Layers {snapshot.LayerCount} (Z={snapshot.LowestZ}..{snapshot.HighestZ})")
            : diagnostics is not null && diagnostics.SceneLayerCount > 0
                ? string.Create(CultureInfo.InvariantCulture, $"Layers {diagnostics.SceneLayerCount} (Z={diagnostics.ActiveZ})")
                : "Layers unknown";
        yield return string.Create(
            CultureInfo.InvariantCulture,
            $"Scene: {sceneId} \"{sceneName}\" {snapshot.Width}x{snapshot.Height} | Slice Z={snapshot.ActiveZ} Floor {snapshot.ElevationFeet} ft Ceiling {snapshot.CeilingHeightFeet} ft | {layerText}");
        var focus = playerId is { } owner
            ? snapshot.ActiveParty.FirstOrDefault(member => member.OwnerId == owner) ?? snapshot.ActiveParty.FirstOrDefault()
            : snapshot.ActiveParty.FirstOrDefault();
        if (focus is not null)
        {
            yield return string.Create(
                CultureInfo.InvariantCulture,
                $"Focus: {focus.Name} ({focus.X},{focus.Y},{focus.Z}) | Party {snapshot.ActiveParty.Length} | Combatants {snapshot.Combat?.Combatants.Length ?? 0}");
        }
        else
        {
            yield return "Focus: none";
        }

        var litLights = (snapshot.Lights ?? Array.Empty<GameSceneLightMessage>()).Count(light => light.IsLit);
        yield return string.Create(
            CultureInfo.InvariantCulture,
            $"Lighting: focus {FirstNonEmpty(snapshot.CurrentLightLevel, "unknown")} | lights {snapshot.Lights?.Length ?? 0} on slice ({litLights} lit) | doors {snapshot.Doors.Length} | traps {snapshot.Traps.Count(trap => trap.Detected || trap.Triggered)}/{snapshot.Traps.Length} detected | connectors {snapshot.VerticalConnectors.Length}");
        if (diagnostics is not null && diagnostics.SceneLayerCount > 0)
        {
            yield return string.Create(
                CultureInfo.InvariantCulture,
                $"Scene diag: {diagnostics.SceneLayerCount} layers | doors {diagnostics.SceneDoorCount} | traps {diagnostics.SceneTrapCount} ({diagnostics.SceneDetectedTrapCount} detected) | lights {diagnostics.SceneLightCount} | connectors {diagnostics.SceneConnectorCount} | in combat {(diagnostics.InCombat ? "yes" : "no")}");
        }

        if (snapshot.Combat is { } combat)
        {
            var current = combat.Combatants.FirstOrDefault(combatant => combatant.IsCurrentTurn);
            yield return string.Create(
                CultureInfo.InvariantCulture,
                $"Combat: round {combat.Round} | current {FirstNonEmpty(current?.Name, "-")} | hidden creatures {combat.Combatants.Count(candidate => candidate.IsHidden)}");
        }

        yield return $"Pending travel: {TuiPresentationFeedback.FormatPendingTravel(snapshot.PendingTravel)}";
    }

    private static string FirstNonEmpty(params string?[] values)
        => values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "-";
}

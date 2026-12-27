// <copyright file="SettlementGenerator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Text;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure deterministic 3D-native procedural settlement generator and strict reachability validator.
/// Generates Tier 1 Camps (Z = 0), Tier 2 Crossroads Villages (Z = 0..1), and Tier 3 Walled Market Towns
/// (Z = 0..2 with watchtower entrances on Z = 0, walkable battlements on Z = 1, and lookout posts on Z = 2).
/// </summary>
public static class SettlementGenerator
{
    /// <summary>Canonical scope prefix for settlement seed derivation.</summary>
    public const string ScopePrefix = "settlement";

    /// <summary>Canonical scene trigger event for departing a settlement to the overland map.</summary>
    public const string OverlandExitEvent = "exit-overland";

    /// <summary>Canonical scene trigger effect for departing a settlement to the overland map.</summary>
    public const string OverlandExitEffect = "return-to-overland";

    private const int DefaultMaxRetries = 6;
    private const char ExitGlyph = '>';

    /// <summary>
    /// Deterministically generates and validates a 3D-native settlement for a site on an <see cref="OverlandMap"/>,
    /// automatically orienting perimeter overland exits toward incoming road directions.
    /// </summary>
    /// <param name="map">Generated overland world map.</param>
    /// <param name="site">Settlement site on <paramref name="map"/>.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="naming">Optional shared procedural naming context.</param>
    /// <returns>Validated generation result containing the settlement.</returns>
    public static ProceduralGenerationResult<GeneratedSettlement> GenerateForSite(
        OverlandMap map,
        OverlandSite site,
        GameContent content,
        NameGenerationContext? naming = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(content);

        var incomingDirections = DetectIncomingRoadDirections(map, site.X, site.Y);
        var tier = Math.Clamp(site.SettlementTier > 0 ? site.SettlementTier : 1, 1, 3);
        var request = new SettlementGenerationRequest(
            WorldSeed: map.WorldSeed,
            SiteId: site.SiteId,
            Name: site.Name,
            TemplateId: site.TemplateId,
            ThemeId: site.ThemeId,
            BiomeId: site.BiomeId,
            SettlementTier: tier,
            IncomingRoadDirections: incomingDirections,
            DangerTier: site.DangerTier,
            OverlandX: site.X,
            OverlandY: site.Y);

        naming ??= new NameGenerationContext(
            map.WorldSeed,
            content,
            NameGenerator.SelectWorldCultures(map.WorldSeed, content, map),
            registry: null,
            map: map);
        return Generate(request, content, naming);
    }

    /// <summary>
    /// Deterministically generates and validates a 3D-native settlement from a <see cref="SettlementGenerationRequest"/>.
    /// </summary>
    /// <param name="request">Settlement generation specification.</param>
    /// <param name="content">Loaded game content.</param>
    /// <param name="naming">Optional shared procedural naming context.</param>
    /// <returns>Validated generation result containing the generated settlement (or deterministic fallback).</returns>
    public static ProceduralGenerationResult<GeneratedSettlement> Generate(
        SettlementGenerationRequest request,
        GameContent content,
        NameGenerationContext? naming = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(content);
        naming ??= new NameGenerationContext(request.WorldSeed, content);

        var normalizedTier = Math.Clamp(request.SettlementTier, 1, 3);
        var normalizedRequest = request with { SettlementTier = normalizedTier };

        var theme = ResolveTheme(content, normalizedRequest.ThemeId);
        var template = ResolveSiteTemplate(theme, content, normalizedRequest.TemplateId);
        var maxRetries = Math.Max(0, theme?.Budget.MaxRetries ?? DefaultMaxRetries);
        var scopeKey = SeedDerivation.SiteScope(normalizedRequest.SiteId, $"{ScopePrefix}-tier-{normalizedTier}");

        return ProceduralRules.GenerateWithValidation(
            worldSeed: normalizedRequest.WorldSeed,
            scopeKey: scopeKey,
            maxRetries: maxRetries,
            generate: (rng, _) => GenerateCandidate(normalizedRequest, content, theme, template, rng, naming),
            validate: candidate => ValidateSettlement(candidate, content),
            createFallback: () => BuildFallbackSettlement(normalizedRequest, content));
    }

    /// <summary>
    /// Validates a generated settlement against base 3D scene rules plus strict settlement invariants:
    /// spawn safety, explicit <c>&gt;</c> overland exits, lighting, zero traps/encounters, valid content references,
    /// and unlocked-door-only 3D BFS reachability to every exit, merchant, NPC, and upper-layer landing.
    /// </summary>
    /// <param name="settlement">Settlement to validate.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Validation issues; empty when valid.</returns>
    public static IReadOnlyList<ProceduralValidationIssue> ValidateSettlement(
        GeneratedSettlement settlement,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(settlement);
        ArgumentNullException.ThrowIfNull(content);

        var scene = settlement.Scene;
        var issues = new List<ProceduralValidationIssue>();

        // Collect required points for base structural validation
        var requiredPoints = new List<GridPosition> { settlement.SpawnPosition };
        foreach (var exit in settlement.OverlandExits)
        {
            requiredPoints.Add(exit.Position);
        }

        foreach (var anchor in settlement.MerchantAnchors)
        {
            requiredPoints.Add(anchor.Position);
        }

        foreach (var anchor in settlement.NpcAnchors)
        {
            requiredPoints.Add(anchor.Position);
        }

        issues.AddRange(ProceduralRules.ValidateScene(scene, content, requiredPoints));

        // 1. Safe settlement invariants: no traps, no hostile encounter tables, at least 1 lit light
        if (scene.TrapIds.Count > 0 || (scene.TrapPlacements is not null && scene.TrapPlacements.Count > 0))
        {
            issues.Add(new ProceduralValidationIssue("safety", $"Settlement '{settlement.SiteId}' must not contain traps."));
        }

        if (!string.IsNullOrWhiteSpace(scene.EncounterTableId))
        {
            issues.Add(new ProceduralValidationIssue("safety", $"Settlement '{settlement.SiteId}' must not assign a hostile encounter table."));
        }

        if (!scene.Lights.Any(l => l.IsLit))
        {
            issues.Add(new ProceduralValidationIssue("lighting", $"Settlement '{settlement.SiteId}' must contain at least one lit light source."));
        }

        // 2. Spawn safety: must be on Z = 0 and have >= 2 walkable adjacent neighbors
        if (settlement.SpawnPosition.Z != 0)
        {
            issues.Add(new ProceduralValidationIssue("spawn", $"Settlement '{settlement.SiteId}' spawn must be on ground layer Z=0."));
        }

        var walkableNeighbors = CountWalkableNeighborsOnLayer(scene, settlement.SpawnPosition);
        if (walkableNeighbors < 2)
        {
            issues.Add(new ProceduralValidationIssue(
                "spawn",
                $"Settlement '{settlement.SiteId}' spawn ({settlement.SpawnPosition.X},{settlement.SpawnPosition.Y},0) has only {walkableNeighbors} walkable neighbors (minimum 2)."));
        }

        // 3. Explicit '>' overland exits with matching exit-overland triggers
        if (settlement.OverlandExits.Count == 0)
        {
            issues.Add(new ProceduralValidationIssue("exit", $"Settlement '{settlement.SiteId}' must define at least one overland exit (>)."));
        }
        else
        {
            var groundLayer = scene.GetLayer(0);
            foreach (var exit in settlement.OverlandExits)
            {
                if (exit.Position.Z != 0)
                {
                    issues.Add(new ProceduralValidationIssue("exit", $"Overland exit '{exit.TriggerId}' must be on Z=0."));
                    continue;
                }

                if (groundLayer is null
                    || exit.Position.Y < 0 || exit.Position.Y >= groundLayer.TerrainRows.Count
                    || exit.Position.X < 0 || exit.Position.X >= groundLayer.TerrainRows[exit.Position.Y].Length
                    || groundLayer.TerrainRows[exit.Position.Y][exit.Position.X] != ExitGlyph)
                {
                    issues.Add(new ProceduralValidationIssue(
                        "exit",
                        $"Overland exit at ({exit.Position.X},{exit.Position.Y}) must display '{ExitGlyph}' on layer Z=0."));
                }

                var hasTrigger = scene.Triggers.Any(t =>
                    string.Equals(t.Id, exit.TriggerId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(t.Event, OverlandExitEvent, StringComparison.OrdinalIgnoreCase)
                    && t.X == exit.Position.X
                    && t.Y == exit.Position.Y
                    && (t.Z ?? 0) == 0);
                if (!hasTrigger)
                {
                    issues.Add(new ProceduralValidationIssue(
                        "exit",
                        $"Overland exit '{exit.TriggerId}' at ({exit.Position.X},{exit.Position.Y}) is missing a matching '{OverlandExitEvent}' scene trigger."));
                }
            }
        }

        // 4. Content reference validation for merchant & NPC anchors
        foreach (var merchantAnchor in settlement.MerchantAnchors)
        {
            if ((content.Merchants.Count > 0 || content.MerchantArchetypes.Count > 0) &&
                !content.MerchantArchetypes.ContainsKey(merchantAnchor.ReferenceId) &&
                !content.Merchants.ContainsKey(merchantAnchor.ReferenceId))
            {
                issues.Add(new ProceduralValidationIssue(
                    "content_ref",
                    $"Settlement '{settlement.SiteId}' merchant anchor '{merchantAnchor.AnchorId}' references unknown merchant '{merchantAnchor.ReferenceId}'."));
            }
        }

        foreach (var npcAnchor in settlement.NpcAnchors)
        {
            if (content.NpcTemplates.Count > 0 && !content.NpcTemplates.ContainsKey(npcAnchor.ReferenceId))
            {
                issues.Add(new ProceduralValidationIssue(
                    "content_ref",
                    $"Settlement '{settlement.SiteId}' NPC anchor '{npcAnchor.AnchorId}' references unknown NPC template '{npcAnchor.ReferenceId}'."));
            }
        }

        // Connector source/destination landings must remain clear for traversal.
        if (scene.VerticalConnectors is not null)
        {
            foreach (var connector in scene.VerticalConnectors)
            {
                foreach (var anchor in settlement.NpcAnchors.Concat(settlement.MerchantAnchors))
                {
                    if (anchor.Position == connector.From || anchor.Position == connector.To)
                    {
                        issues.Add(new ProceduralValidationIssue(
                            "connector_clearance",
                            $"Anchor '{anchor.AnchorId}' at ({anchor.Position.X},{anchor.Position.Y},{anchor.Position.Z}) blocks connector '{connector.Id}'."));
                    }
                }
            }
        }

        // 5. Strict unlocked-door-only 3D BFS from SpawnPosition
        if (IsWalkableWithoutUnlocking(scene, settlement.SpawnPosition))
        {
            var reachable = ComputeUnlockedReachable3DCells(scene, settlement.SpawnPosition);

            foreach (var exit in settlement.OverlandExits)
            {
                if (!reachable.Contains(exit.Position))
                {
                    issues.Add(new ProceduralValidationIssue(
                        "connectivity",
                        $"Overland exit '{exit.TriggerId}' at ({exit.Position.X},{exit.Position.Y},{exit.Position.Z}) is not reachable without unlocking doors."));
                }
            }

            foreach (var merchant in settlement.MerchantAnchors)
            {
                if (!reachable.Contains(merchant.Position))
                {
                    issues.Add(new ProceduralValidationIssue(
                        "connectivity",
                        $"Merchant anchor '{merchant.AnchorId}' at ({merchant.Position.X},{merchant.Position.Y},{merchant.Position.Z}) is not reachable without unlocking doors."));
                }
            }

            foreach (var npc in settlement.NpcAnchors)
            {
                if (!reachable.Contains(npc.Position))
                {
                    issues.Add(new ProceduralValidationIssue(
                        "connectivity",
                        $"NPC anchor '{npc.AnchorId}' at ({npc.Position.X},{npc.Position.Y},{npc.Position.Z}) is not reachable without unlocking doors."));
                }
            }

            if (scene.VerticalConnectors is not null)
            {
                foreach (var connector in scene.VerticalConnectors)
                {
                    if (!reachable.Contains(connector.From) || !reachable.Contains(connector.To))
                    {
                        issues.Add(new ProceduralValidationIssue(
                            "connectivity",
                            $"Vertical connector '{connector.Id}' ({connector.From.Z}->{connector.To.Z}) is not reachable from spawn without unlocking doors."));
                    }
                }
            }
        }

        return issues;
    }

    /// <summary>
    /// Builds a deterministic, pre-validated fallback camp settlement guaranteed to pass
    /// <see cref="ValidateSettlement"/> if all procedural retry attempts fail.
    /// </summary>
    /// <param name="request">Settlement generation specification.</param>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Guaranteed valid fallback settlement.</returns>
    public static GeneratedSettlement BuildFallbackSettlement(
        SettlementGenerationRequest request,
        GameContent content)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(content);

        const int width = 15;
        const int height = 11;
        var grid = CreateFilledGrid(width, height, '.');

        // Perimeter palisade with South gate
        for (var x = 0; x < width; x++)
        {
            grid[0, x] = '#';
            grid[height - 1, x] = '#';
        }

        for (var y = 0; y < height; y++)
        {
            grid[y, 0] = '#';
            grid[y, width - 1] = '#';
        }

        grid[height - 1, 6] = '-';
        grid[height - 1, 7] = ExitGlyph;
        grid[height - 1, 8] = '-';
        grid[height - 2, 7] = '-';
        grid[5, 7] = '+';

        var spawn = new GridPosition(7, 8, 0);
        var exitPos = new GridPosition(7, height - 1, 0);
        var exitTriggerId = $"{request.SiteId}-exit-south";

        var lightId = ResolveLightSourceId(content, null, preferred: "torch");
        var lights = new List<SceneLight> { new(lightId, 7, 5, 0, IsLit: true) };
        var triggers = new List<SceneTrigger>
        {
            new(exitTriggerId, OverlandExitEvent, OverlandExitEffect, X: exitPos.X, Y: exitPos.Y, Z: 0),
        };

        var merchantAnchors = new List<SettlementAnchor>();
        var fallbackMerchant = content.MerchantArchetypes.Count > 0
            ? content.MerchantArchetypes.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault()
            : content.Merchants.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(fallbackMerchant))
        {
            var merchantPos = new GridPosition(4, 4, 0);
            merchantAnchors.Add(new SettlementAnchor(
                AnchorId: $"{request.SiteId}-merchant-0",
                Kind: SettlementAnchorKind.Merchant,
                ReferenceId: fallbackMerchant,
                Position: merchantPos));
            triggers.Add(new SceneTrigger(
                Id: $"{request.SiteId}-interact-merchant-0",
                Event: "interact-merchant",
                Effect: $"open-merchant:{fallbackMerchant}",
                Condition: $"merchant:{fallbackMerchant}",
                X: merchantPos.X,
                Y: merchantPos.Y,
                Z: 0));
        }

        var npcAnchors = new List<SettlementAnchor>();
        var fallbackNpc = content.NpcTemplates.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(fallbackNpc))
        {
            npcAnchors.Add(new SettlementAnchor(
                AnchorId: $"{request.SiteId}-npc-0",
                Kind: SettlementAnchorKind.Npc,
                ReferenceId: fallbackNpc,
                Position: new GridPosition(10, 4, 0)));
        }

        var scene = new SceneDefinition(
            Id: $"scene-{request.SiteId}",
            Name: request.Name,
            Description: $"A sturdy frontier refuge at {request.Name}.",
            Width: width,
            Height: height,
            Layers: new[] { new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 20, TerrainRows: ToRows(grid, width, height)) },
            TerrainLegend: BuildStandardTerrainLegend(),
            Lights: lights,
            Doors: Array.Empty<SceneDoor>(),
            TrapIds: Array.Empty<string>(),
            EncounterTableId: null,
            Triggers: triggers,
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: Array.Empty<VerticalConnector>(),
            TerrainRules: BuildStandardTerrainRules());

        return new GeneratedSettlement(
            SiteId: request.SiteId,
            Name: request.Name,
            TemplateId: request.TemplateId,
            ThemeId: request.ThemeId,
            BiomeId: request.BiomeId,
            SettlementTier: Math.Clamp(request.SettlementTier, 1, 3),
            Scene: scene,
            SpawnPosition: spawn,
            OverlandExits: new[] { new SettlementExit(exitPos, "South", exitTriggerId) },
            Buildings: new[] { new SettlementBuilding($"{request.SiteId}-campfire", "Central Campfire", SettlementBuildingKind.Campfire, 6, 4, 3, 3) },
            NpcAnchors: npcAnchors,
            MerchantAnchors: merchantAnchors);
    }

    private static GeneratedSettlement GenerateCandidate(
        SettlementGenerationRequest request,
        GameContent content,
        WorldgenThemeDefinition? theme,
        SiteTemplate? template,
        RngState rng,
        NameGenerationContext naming)
    {
        return request.SettlementTier switch
        {
            1 => GenerateTier1Camp(request, content, theme, template, rng),
            2 => GenerateTier2Village(request, content, theme, template, rng, naming),
            _ => GenerateTier3WalledTown(request, content, theme, template, rng, naming),
        };
    }

    private static GeneratedSettlement GenerateTier1Camp(
        SettlementGenerationRequest request,
        GameContent content,
        WorldgenThemeDefinition? theme,
        SiteTemplate? template,
        RngState rng)
    {
        const int width = 19;
        const int height = 15;
        var grid = CreateBiomeBackdrop(width, height, request.BiomeId, ref rng);

        // Timber palisade at x=2, x=16, y=2, y=12
        DrawRectBorder(grid, 2, 2, 15, 11, '#');
        FillRect(grid, 3, 3, 13, 9, '.');

        var activeDirs = ResolveActiveExitDirections(request.IncomingRoadDirections, minExits: 1, maxExits: 3, ref rng);
        var exits = new List<SettlementExit>();
        var triggers = new List<SceneTrigger>();

        // Carve roads from exits into central clearing (9, 7)
        foreach (var dir in activeDirs)
        {
            CarveCampExit(grid, width, height, request.SiteId, dir, exits, triggers);
        }

        // Ensure central clearing and E-W / N-S camp paths are clear
        for (var x = 3; x <= 15; x++)
        {
            grid[7, x] = '-';
        }

        for (var y = 3; y <= 11; y++)
        {
            grid[y, 9] = '-';
        }

        // Central campfire
        grid[7, 9] = '+';
        var spawn = new GridPosition(9, 10, 0);

        var buildings = new List<SettlementBuilding>
        {
            new($"{request.SiteId}-campfire", "Central Campfire", SettlementBuildingKind.Campfire, 8, 6, 3, 3, BaseZ: 0, Floors: 1),
        };
        var doors = new List<SceneDoor>();
        var lights = new List<SceneLight>
        {
            new(ResolveLightSourceId(content, template, "torch"), 9, 7, 0, IsLit: true),
            new(ResolveLightSourceId(content, template, "hooded-lantern"), 8, 11, 0, IsLit: true),
        };
        var merchantAnchors = new List<SettlementAnchor>();
        var npcAnchors = new List<SettlementAnchor>();

        // 4 quadrant tent/shelter slots around the clearing (none touch x=8..10 or y=7)
        var slots = new List<(int X, int Y, int W, int H, int DoorX, int DoorY)>
        {
            (3, 3, 5, 4, 5, 6),    // NW
            (11, 3, 5, 4, 13, 6),  // NE
            (3, 8, 5, 4, 5, 8),    // SW
            (11, 8, 5, 4, 13, 8),  // SE
        };
        Shuffle(slots, ref rng);

        var (tentCount, r1) = rng.NextInt(2, 3);
        rng = r1;

        var merchants = ResolveMerchantIds(template, request, theme, content, maxCount: 1, ref rng);
        var npcs = ResolveNpcIds(template, content, maxCount: 3);

        for (var i = 0; i < tentCount; i++)
        {
            var slot = slots[i];
            var kind = i == 0 ? SettlementBuildingKind.Quartermaster : SettlementBuildingKind.SupplyTent;
            var name = i == 0 ? "Quartermaster Pavilion" : $"Wayfarer Shelter {i}";
            var bId = $"{request.SiteId}-bldg-{i}";

            BuildGroundRoom(grid, slot.X, slot.Y, slot.W, slot.H, slot.DoorX, slot.DoorY, bId, doors);
            buildings.Add(new SettlementBuilding(
                bId,
                name,
                kind,
                slot.X,
                slot.Y,
                slot.W,
                slot.H,
                BaseZ: 0,
                Floors: 1,
                Entrance: new GridPosition(slot.DoorX, slot.DoorY, 0)));

            var interiorPos = new GridPosition(slot.X + 2, slot.Y + 1 + (slot.DoorY == slot.Y ? 1 : 0), 0);
            if (i == 0 && merchants.Count > 0)
            {
                AddMerchantAnchor(request.SiteId, merchants[0], interiorPos, bId, merchantAnchors, triggers);
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "hooded-lantern"), slot.X + 1, interiorPos.Y, 0, IsLit: true));
            }
            else if (npcAnchors.Count < npcs.Count)
            {
                npcAnchors.Add(new SettlementAnchor(
                    $"{request.SiteId}-npc-{npcAnchors.Count}",
                    SettlementAnchorKind.Npc,
                    npcs[npcAnchors.Count],
                    interiorPos,
                    bId));
            }
        }

        // Place remaining NPCs around campfire / gate
        var outdoorSpots = new[]
        {
            new GridPosition(7, 7, 0),
            new GridPosition(11, 7, 0),
            new GridPosition(9, 5, 0),
        };
        var spotIdx = 0;
        while (npcAnchors.Count < npcs.Count && spotIdx < outdoorSpots.Length)
        {
            npcAnchors.Add(new SettlementAnchor(
                $"{request.SiteId}-npc-{npcAnchors.Count}",
                SettlementAnchorKind.Npc,
                npcs[npcAnchors.Count],
                outdoorSpots[spotIdx++]));
        }

        var scene = new SceneDefinition(
            Id: $"scene-{request.SiteId}",
            Name: request.Name,
            Description: BuildSettlementDescription(request, theme, "expedition camp"),
            Width: width,
            Height: height,
            Layers: new[]
            {
                new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: 20, TerrainRows: ToRows(grid, width, height)),
            },
            TerrainLegend: BuildStandardTerrainLegend(),
            Lights: lights,
            Doors: doors,
            TrapIds: Array.Empty<string>(),
            EncounterTableId: null,
            Triggers: triggers,
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: Array.Empty<VerticalConnector>(),
            TerrainRules: BuildStandardTerrainRules());

        return new GeneratedSettlement(
            SiteId: request.SiteId,
            Name: request.Name,
            TemplateId: request.TemplateId,
            ThemeId: request.ThemeId,
            BiomeId: request.BiomeId,
            SettlementTier: 1,
            Scene: scene,
            SpawnPosition: spawn,
            OverlandExits: exits,
            Buildings: buildings,
            NpcAnchors: npcAnchors,
            MerchantAnchors: merchantAnchors);
    }

    private static GeneratedSettlement GenerateTier2Village(
        SettlementGenerationRequest request,
        GameContent content,
        WorldgenThemeDefinition? theme,
        SiteTemplate? template,
        RngState rng,
        NameGenerationContext naming)
    {
        var (widthRoll, rngAfterWidth) = rng.NextInt(0, 4);
        rng = rngAfterWidth;
        var width = 27 + (widthRoll * 2);
        var (heightRoll, rngAfterHeight) = rng.NextInt(0, 3);
        rng = rngAfterHeight;
        var height = 21 + (heightRoll * 2);
        var centerX = width / 2;
        var centerY = height / 2;
        var ground = CreateBiomeBackdrop(width, height, request.BiomeId, ref rng);
        var upper = CreateFilledGrid(width, height, ' ');

        // Clear village interior apron
        FillRect(ground, 2, 2, width - 4, height - 4, '.');

        // Main crossroads roads and central village square
        FillRect(ground, centerX - 1, 2, 3, height - 4, '-');
        FillRect(ground, 2, centerY - 1, width - 4, 3, '-');
        FillRect(ground, centerX - 3, centerY - 2, 7, 5, '-');
        ground[centerY, centerX] = '+';

        var activeDirs = ResolveActiveExitDirections(request.IncomingRoadDirections, minExits: 2, maxExits: 4, ref rng);
        var exits = new List<SettlementExit>();
        var triggers = new List<SceneTrigger>();
        foreach (var dir in activeDirs)
        {
            CarveVillageExit(ground, width, height, centerX, centerY, request.SiteId, dir, exits, triggers);
        }

        var spawnOptions = new[]
        {
            new GridPosition(centerX, centerY + 3, 0),
            new GridPosition(centerX, centerY - 3, 0),
            new GridPosition(centerX - 4, centerY, 0),
            new GridPosition(centerX + 4, centerY, 0),
        };
        var (spawnPick, spawnRng) = rng.NextInt(0, spawnOptions.Length - 1);
        rng = spawnRng;
        var spawn = spawnOptions[spawnPick];
        var buildings = new List<SettlementBuilding>();
        var doors = new List<SceneDoor>();
        var connectors = new List<VerticalConnector>();
        var lights = new List<SceneLight>
        {
            new(ResolveLightSourceId(content, template, "torch"), centerX, centerY, 0, IsLit: true),
            new(ResolveLightSourceId(content, template, "hooded-lantern"), Math.Clamp(spawn.X - 1, 2, width - 3), Math.Clamp(spawn.Y + 1, 2, height - 3), 0, IsLit: true),
        };
        var merchantAnchors = new List<SettlementAnchor>();
        var npcAnchors = new List<SettlementAnchor>();

        var (extraRoll, extraRng) = rng.NextInt(0, 1);
        rng = extraRng;
        var includeExtraBuilding = width >= 33 && extraRoll == 0;
        var (coreWidthRoll, coreWidthRng) = rng.NextInt(0, includeExtraBuilding ? 0 : 1);
        rng = coreWidthRng;
        var coreWidth = includeExtraBuilding ? 6 : 7 + coreWidthRoll;
        const int coreHeight = 5;
        var topMin = 3;
        var topMax = Math.Max(topMin, centerY - coreHeight - 2);
        var (topY, topYRng) = rng.NextInt(topMin, topMax);
        rng = topYRng;
        var bottomMin = centerY + 3;
        var bottomMax = Math.Max(bottomMin, height - 3 - coreHeight);
        var (bottomY, bottomYRng) = rng.NextInt(bottomMin, bottomMax);
        rng = bottomYRng;
        var leftMin = 3;
        var leftMax = Math.Max(leftMin, centerX - 2 - coreWidth);
        var (leftXRoll, leftXRng) = rng.NextInt(leftMin, leftMax);
        rng = leftXRng;
        var leftX = includeExtraBuilding ? leftMin : leftXRoll;
        var rightMin = centerX + 3;
        var rightMax = Math.Max(rightMin, width - 3 - coreWidth);
        var (rightXRoll, rightXRng) = rng.NextInt(rightMin, rightMax);
        rng = rightXRng;
        var rightX = includeExtraBuilding ? rightMin : rightXRoll;

        var slots = new List<(int X, int Y, int W, int H, int DoorX, int DoorY)>
        {
            (leftX, topY, coreWidth, coreHeight, leftX + (coreWidth / 2), topY + coreHeight - 1),
            (rightX, topY, coreWidth, coreHeight, rightX + (coreWidth / 2), topY + coreHeight - 1),
            (leftX, bottomY, coreWidth, coreHeight, leftX + (coreWidth / 2), bottomY),
            (rightX, bottomY, coreWidth, coreHeight, rightX + (coreWidth / 2), bottomY),
        };
        if (includeExtraBuilding)
        {
            var (extraQuadrant, quadrantRng) = rng.NextInt(0, 3);
            rng = quadrantRng;
            var extraX = extraQuadrant is 0 or 2 ? leftX + coreWidth + 1 : rightX + coreWidth + 1;
            var extraY = extraQuadrant is 0 or 1 ? topY + 1 : bottomY;
            slots.Add((extraX, extraY, 4, 4, extraX + 2, extraQuadrant is 0 or 1 ? extraY + 3 : extraY));
        }

        Shuffle(slots, ref rng);

        var roles = new List<(SettlementBuildingKind Kind, string Name, int Floors)>
        {
            (SettlementBuildingKind.Tavern, "Crossroads Tavern & Inn", 2),
            (SettlementBuildingKind.Smithy, "Village Smithy", 1),
            (SettlementBuildingKind.Apothecary, "Healer's Shrine & Apothecary", 1),
            (SettlementBuildingKind.Watchtower, "Timber Watchtower", 2),
        };
        if (includeExtraBuilding)
        {
            var (extraRoleRoll, extraRoleRng) = rng.NextInt(0, 1);
            rng = extraRoleRng;
            roles.Add(extraRoleRoll == 0
                ? (SettlementBuildingKind.Residence, "Wayfarer Cottage", 1)
                : (SettlementBuildingKind.Shrine, "Roadside Shrine", 1));
        }

        var merchants = ResolveMerchantIds(template, request, theme, content, maxCount: 3, ref rng);
        var npcs = ResolveNpcIds(template, content, maxCount: 5);
        var merchantIdx = 0;
        var usedMerchants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < roles.Count; i++)
        {
            var slot = slots[i];
            var (kind, name, floors) = roles[i];
            var bId = $"{request.SiteId}-bldg-{i}";
            if (kind == SettlementBuildingKind.Tavern)
            {
                name = naming.Generate(new NameGenerationRequest(
                    EntityKey: $"tavern/{bId}/name",
                    Category: NameTableCategory.Tavern,
                    FallbackName: name,
                    RegionKey: NameGenerationContext.ResolveRegionKey(request.OverlandX, request.OverlandY),
                    DominantCultureId: naming.ResolveDominantCulture(request.OverlandX, request.OverlandY, request.BiomeId)));
            }

            BuildGroundRoom(ground, slot.X, slot.Y, slot.W, slot.H, slot.DoorX, slot.DoorY, bId, doors);
            buildings.Add(new SettlementBuilding(
                bId,
                name,
                kind,
                slot.X,
                slot.Y,
                slot.W,
                slot.H,
                BaseZ: 0,
                Floors: floors,
                Entrance: new GridPosition(slot.DoorX, slot.DoorY, 0)));

            var centerPos = new GridPosition(slot.X + (slot.W / 2), slot.Y + (slot.H / 2), 0);

            if (kind == SettlementBuildingKind.Tavern)
            {
                // Upper loft on Z=1 connected by stairs
                DrawRectBorder(upper, slot.X, slot.Y, slot.W, slot.H, '#');
                FillRect(upper, slot.X + 1, slot.Y + 1, slot.W - 2, slot.H - 2, '.');
                var stairX = slot.X + 1;
                var stairY = slot.Y + 2;
                connectors.Add(new VerticalConnector(
                    Id: $"{bId}-stairs-0-1",
                    Kind: VerticalConnectorKind.Stairs,
                    From: new GridPosition(stairX, stairY, 0),
                    To: new GridPosition(stairX, stairY, 1)));
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "candle"), slot.X + 3, slot.Y + 2, 0, IsLit: true));
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "candle"), slot.X + Math.Max(3, slot.W - 3), slot.Y + 2, 1, IsLit: true));

                var tavernMerchant = PickMerchantForBuilding(merchants, content, SettlementBuildingKind.Tavern, usedMerchants, ref merchantIdx);
                if (tavernMerchant is not null)
                {
                    AddMerchantAnchor(request.SiteId, tavernMerchant, centerPos, bId, merchantAnchors, triggers);
                }
            }
            else if (kind == SettlementBuildingKind.Watchtower)
            {
                // Elevated open watch platform on Z=1 connected by ladder
                DrawRectBorder(upper, slot.X + 1, slot.Y, 5, 5, '#');
                FillRect(upper, slot.X + 2, slot.Y + 1, 3, 3, '.');
                var ladderX = slot.X + 3;
                var ladderY = slot.Y + 2;
                connectors.Add(new VerticalConnector(
                    Id: $"{bId}-ladder-0-1",
                    Kind: VerticalConnectorKind.Ladder,
                    From: new GridPosition(ladderX, ladderY, 0),
                    To: new GridPosition(ladderX, ladderY, 1)));
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "torch"), ladderX + 1, ladderY, 1, IsLit: true));

                if (npcAnchors.Count < npcs.Count)
                {
                    npcAnchors.Add(new SettlementAnchor(
                        $"{request.SiteId}-npc-{npcAnchors.Count}",
                        SettlementAnchorKind.Npc,
                        npcs[npcAnchors.Count],
                        new GridPosition(ladderX + 1, ladderY, 1),
                        bId));
                }
            }
            else if (kind == SettlementBuildingKind.Smithy)
            {
                ground[slot.Y + 1, slot.X + 1] = '+';
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "torch"), slot.X + 1, slot.Y + 1, 0, IsLit: true));
                var smithMerchant = PickMerchantForBuilding(merchants, content, SettlementBuildingKind.Smithy, usedMerchants, ref merchantIdx);
                if (smithMerchant is not null)
                {
                    AddMerchantAnchor(request.SiteId, smithMerchant, centerPos, bId, merchantAnchors, triggers);
                }
            }
            else if (kind == SettlementBuildingKind.Apothecary)
            {
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "hooded-lantern"), slot.X + 1, slot.Y + 1, 0, IsLit: true));
                var apothMerchant = PickMerchantForBuilding(merchants, content, SettlementBuildingKind.Apothecary, usedMerchants, ref merchantIdx);
                if (apothMerchant is not null)
                {
                    AddMerchantAnchor(request.SiteId, apothMerchant, centerPos, bId, merchantAnchors, triggers);
                }
            }
            else
            {
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "hooded-lantern"), slot.X + 1, slot.Y + 1, 0, IsLit: true));
                if (npcAnchors.Count < npcs.Count)
                {
                    npcAnchors.Add(new SettlementAnchor(
                        $"{request.SiteId}-npc-{npcAnchors.Count}",
                        SettlementAnchorKind.Npc,
                        npcs[npcAnchors.Count],
                        centerPos,
                        bId));
                }
            }
        }

        // Place remaining NPCs around the village square and buildings
        var villageSpots = new[]
        {
            new GridPosition(centerX - 2, centerY, 0),
            new GridPosition(centerX + 2, centerY, 0),
            new GridPosition(centerX, centerY - 2, 0),
            new GridPosition(centerX, centerY + 2, 0),
        };
        var vIdx = 0;
        while (npcAnchors.Count < npcs.Count && vIdx < villageSpots.Length)
        {
            npcAnchors.Add(new SettlementAnchor(
                $"{request.SiteId}-npc-{npcAnchors.Count}",
                SettlementAnchorKind.Npc,
                npcs[npcAnchors.Count],
                villageSpots[vIdx++]));
        }

        var scene = new SceneDefinition(
            Id: $"scene-{request.SiteId}",
            Name: request.Name,
            Description: BuildSettlementDescription(request, theme, "crossroads village"),
            Width: width,
            Height: height,
            Layers: new[]
            {
                new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: SceneDefinition.DefaultLayerHeightFeet, TerrainRows: ToRows(ground, width, height)),
                new SceneElevationLayer(Z: 1, ElevationFeet: SceneDefinition.DefaultLayerHeightFeet, CeilingHeightFeet: SceneDefinition.DefaultLayerHeightFeet, TerrainRows: ToRows(upper, width, height)),
            },
            TerrainLegend: BuildStandardTerrainLegend(),
            Lights: lights,
            Doors: doors,
            TrapIds: Array.Empty<string>(),
            EncounterTableId: null,
            Triggers: triggers,
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: connectors,
            TerrainRules: BuildStandardTerrainRules());

        return new GeneratedSettlement(
            SiteId: request.SiteId,
            Name: request.Name,
            TemplateId: request.TemplateId,
            ThemeId: request.ThemeId,
            BiomeId: request.BiomeId,
            SettlementTier: 2,
            Scene: scene,
            SpawnPosition: spawn,
            OverlandExits: exits,
            Buildings: buildings,
            NpcAnchors: npcAnchors,
            MerchantAnchors: merchantAnchors);
    }

    private static GeneratedSettlement GenerateTier3WalledTown(
        SettlementGenerationRequest request,
        GameContent content,
        WorldgenThemeDefinition? theme,
        SiteTemplate? template,
        RngState rng,
        NameGenerationContext naming)
    {
        const int width = 35;
        const int height = 27;
        var ground = CreateBiomeBackdrop(width, height, request.BiomeId, ref rng);
        var layer1 = CreateFilledGrid(width, height, ' ');
        var layer2 = CreateFilledGrid(width, height, ' ');

        // Stone curtain wall on Z=0 at x=2..32, y=2..24
        DrawRectBorder(ground, 2, 2, width - 4, height - 4, '#');
        FillRect(ground, 3, 3, width - 6, height - 6, '.');

        // Walkable stone wall battlements on Z=1 (outer parapet on ring 2, walkable wall-walk on ring 3)
        DrawRectBorder(layer1, 2, 2, width - 4, height - 4, '#');
        DrawRectBorder(layer1, 3, 3, width - 6, height - 6, '.');

        // Main paved avenues & central market square on Z=0
        FillRect(ground, 16, 3, 3, height - 6, '-');
        FillRect(ground, 3, 12, width - 6, 3, '-');
        FillRect(ground, 14, 11, 7, 5, '-');

        var activeDirs = ResolveActiveExitDirections(request.IncomingRoadDirections, minExits: 2, maxExits: 4, ref rng);
        var exits = new List<SettlementExit>();
        var triggers = new List<SceneTrigger>();
        var buildings = new List<SettlementBuilding>();
        var doors = new List<SceneDoor>();
        var connectors = new List<VerticalConnector>();
        var lights = new List<SceneLight>
        {
            new(ResolveLightSourceId(content, template, "torch"), 15, 12, 0, IsLit: true),
            new(ResolveLightSourceId(content, template, "torch"), 19, 14, 0, IsLit: true),
            new(ResolveLightSourceId(content, template, "hooded-lantern"), 17, 22, 0, IsLit: true),
        };
        var merchantAnchors = new List<SettlementAnchor>();
        var npcAnchors = new List<SettlementAnchor>();

        // Carve fortified gatehouses & overland exits
        foreach (var dir in activeDirs)
        {
            CarveTownGateExit(ground, width, height, request.SiteId, dir, exits, triggers, buildings);
        }

        // Two 3-story Watchtowers (Z=0 entrance -> Z=1 battlement access -> Z=2 lookout post)
        var (diagonalChoice, r1) = rng.NextInt(0, 1);
        rng = r1;
        var towerCorners = diagonalChoice == 0
            ? new[] { ("SW", 2, 20), ("NE", 28, 2) }
            : new[] { ("NW", 2, 2), ("SE", 28, 20) };

        for (var t = 0; t < towerCorners.Length; t++)
        {
            var (cornerLabel, tx, ty) = towerCorners[t];
            var towerId = $"{request.SiteId}-watchtower-{t}";
            BuildThreeStoryWatchtower(
                ground,
                layer1,
                layer2,
                tx,
                ty,
                cornerLabel,
                towerId,
                content,
                template,
                doors,
                connectors,
                lights,
                buildings);
        }

        var spawn = new GridPosition(17, 21, 0);

        // 8 non-overlapping interior building slots (4 inner 6x5 slots, 4 outer 5x5 slots)
        var innerSlots = new List<(int X, int Y, int W, int H, int DoorX, int DoorY)>
        {
            (10, 5, 6, 5, 12, 9),   // NW-Inner
            (19, 5, 6, 5, 21, 9),   // NE-Inner
            (10, 17, 6, 5, 12, 17), // SW-Inner
            (19, 17, 6, 5, 21, 17), // SE-Inner
        };
        var outerSlots = new List<(int X, int Y, int W, int H, int DoorX, int DoorY)>
        {
            (4, 7, 5, 5, 6, 11),    // W-North
            (26, 7, 5, 5, 28, 11),  // E-North
            (4, 15, 5, 5, 6, 15),   // W-South
            (26, 15, 5, 5, 28, 15), // E-South
        };
        Shuffle(innerSlots, ref rng);
        Shuffle(outerSlots, ref rng);

        var orderedSlots = new List<(int X, int Y, int W, int H, int DoorX, int DoorY)>();
        orderedSlots.AddRange(innerSlots);
        orderedSlots.AddRange(outerSlots);

        var (buildingCount, r2) = rng.NextInt(6, 7);
        rng = r2;

        var townRoles = new[]
        {
            (SettlementBuildingKind.Tavern, "Grand Market Tavern", 2),
            (SettlementBuildingKind.Smithy, "Master Smithy & Forge", 1),
            (SettlementBuildingKind.Apothecary, "Town Apothecary", 1),
            (SettlementBuildingKind.Quartermaster, "Chartered Trade Hall", 1),
            (SettlementBuildingKind.Shrine, "Sanctuary Shrine", 1),
            (SettlementBuildingKind.Guildhall, "Warden Guildhall", 1),
            (SettlementBuildingKind.Residence, "Wayfarer Lodge", 1),
        };

        var merchants = ResolveMerchantIds(template, request, theme, content, maxCount: 4, ref rng);
        var npcs = ResolveNpcIds(template, content, maxCount: 6);
        var merchantIdx = 0;
        var usedMerchants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < buildingCount && i < townRoles.Length && i < orderedSlots.Count; i++)
        {
            var slot = orderedSlots[i];
            var (kind, name, floors) = townRoles[i];
            var bId = $"{request.SiteId}-bldg-{i}";
            if (kind == SettlementBuildingKind.Tavern)
            {
                name = naming.Generate(new NameGenerationRequest(
                    EntityKey: $"tavern/{bId}/name",
                    Category: NameTableCategory.Tavern,
                    FallbackName: name,
                    RegionKey: NameGenerationContext.ResolveRegionKey(request.OverlandX, request.OverlandY),
                    DominantCultureId: naming.ResolveDominantCulture(request.OverlandX, request.OverlandY, request.BiomeId)));
            }

            BuildGroundRoom(ground, slot.X, slot.Y, slot.W, slot.H, slot.DoorX, slot.DoorY, bId, doors);
            buildings.Add(new SettlementBuilding(
                bId,
                name,
                kind,
                slot.X,
                slot.Y,
                slot.W,
                slot.H,
                BaseZ: 0,
                Floors: floors,
                Entrance: new GridPosition(slot.DoorX, slot.DoorY, 0)));

            var anchorPos = new GridPosition(slot.X + (slot.W / 2), slot.Y + 2, 0);

            if (kind == SettlementBuildingKind.Tavern)
            {
                // 2-story tavern with upper floor on Z=1
                DrawRectBorder(layer1, slot.X, slot.Y, slot.W, slot.H, '#');
                FillRect(layer1, slot.X + 1, slot.Y + 1, slot.W - 2, slot.H - 2, '.');
                var stairX = slot.X + 1;
                var stairY = slot.Y + 2;
                connectors.Add(new VerticalConnector(
                    Id: $"{bId}-stairs-0-1",
                    Kind: VerticalConnectorKind.Stairs,
                    From: new GridPosition(stairX, stairY, 0),
                    To: new GridPosition(stairX, stairY, 1)));
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "candle"), slot.X + 2, slot.Y + 2, 0, IsLit: true));
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "candle"), slot.X + 3, slot.Y + 2, 1, IsLit: true));

                var m = PickMerchantForBuilding(merchants, content, SettlementBuildingKind.Tavern, usedMerchants, ref merchantIdx);
                if (m is not null)
                {
                    AddMerchantAnchor(request.SiteId, m, anchorPos, bId, merchantAnchors, triggers);
                }
            }
            else if (kind == SettlementBuildingKind.Smithy)
            {
                ground[slot.Y + 1, slot.X + 1] = '+';
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "torch"), slot.X + 1, slot.Y + 1, 0, IsLit: true));
                var m = PickMerchantForBuilding(merchants, content, SettlementBuildingKind.Smithy, usedMerchants, ref merchantIdx);
                if (m is not null)
                {
                    AddMerchantAnchor(request.SiteId, m, anchorPos, bId, merchantAnchors, triggers);
                }
            }
            else if (kind == SettlementBuildingKind.Apothecary)
            {
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "hooded-lantern"), slot.X + 1, slot.Y + 2, 0, IsLit: true));
                var m = PickMerchantForBuilding(merchants, content, SettlementBuildingKind.Apothecary, usedMerchants, ref merchantIdx);
                if (m is not null)
                {
                    AddMerchantAnchor(request.SiteId, m, anchorPos, bId, merchantAnchors, triggers);
                }
            }
            else if (kind == SettlementBuildingKind.Quartermaster)
            {
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "hooded-lantern"), slot.X + 1, slot.Y + 2, 0, IsLit: true));
                var m = PickMerchantForBuilding(merchants, content, SettlementBuildingKind.Quartermaster, usedMerchants, ref merchantIdx);
                if (m is not null)
                {
                    AddMerchantAnchor(request.SiteId, m, anchorPos, bId, merchantAnchors, triggers);
                }
            }
            else if (npcAnchors.Count < npcs.Count)
            {
                lights.Add(new SceneLight(ResolveLightSourceId(content, template, "candle"), slot.X + 1, slot.Y + 2, 0, IsLit: true));
                npcAnchors.Add(new SettlementAnchor(
                    $"{request.SiteId}-npc-{npcAnchors.Count}",
                    SettlementAnchorKind.Npc,
                    npcs[npcAnchors.Count],
                    anchorPos,
                    bId));
            }
        }

        // Station watchmen on the watchtower lookout (Z=2) and market square (Z=0)
        var firstTower = towerCorners[0];
        var townNpcSpots = new[]
        {
            new GridPosition(firstTower.Item2 + 3, firstTower.Item3 + 3, 2), // Watchtower Z=2 lookout (clear of ladder landing)
            new GridPosition(15, 13, 0),
            new GridPosition(19, 13, 0),
            new GridPosition(17, 11, 0),
            new GridPosition(17, 15, 0),
            new GridPosition(firstTower.Item2 + 3, firstTower.Item3 + 3, 1), // Battlement level Z=1 (clear of stairs landing)
        };
        var nIdx = 0;
        while (npcAnchors.Count < npcs.Count && nIdx < townNpcSpots.Length)
        {
            npcAnchors.Add(new SettlementAnchor(
                $"{request.SiteId}-npc-{npcAnchors.Count}",
                SettlementAnchorKind.Npc,
                npcs[npcAnchors.Count],
                townNpcSpots[nIdx++]));
        }

        var scene = new SceneDefinition(
            Id: $"scene-{request.SiteId}",
            Name: request.Name,
            Description: BuildSettlementDescription(request, theme, "walled market town"),
            Width: width,
            Height: height,
            Layers: new[]
            {
                new SceneElevationLayer(Z: 0, ElevationFeet: 0, CeilingHeightFeet: SceneDefinition.DefaultLayerHeightFeet, TerrainRows: ToRows(ground, width, height)),
                new SceneElevationLayer(Z: 1, ElevationFeet: SceneDefinition.DefaultLayerHeightFeet, CeilingHeightFeet: SceneDefinition.DefaultLayerHeightFeet, TerrainRows: ToRows(layer1, width, height)),
                new SceneElevationLayer(Z: 2, ElevationFeet: SceneDefinition.DefaultLayerHeightFeet * 2, CeilingHeightFeet: SceneDefinition.DefaultLayerHeightFeet, TerrainRows: ToRows(layer2, width, height)),
            },
            TerrainLegend: BuildStandardTerrainLegend(),
            Lights: lights,
            Doors: doors,
            TrapIds: Array.Empty<string>(),
            EncounterTableId: null,
            Triggers: triggers,
            TrapPlacements: Array.Empty<SceneTrapPlacement>(),
            VerticalConnectors: connectors,
            TerrainRules: BuildStandardTerrainRules());

        return new GeneratedSettlement(
            SiteId: request.SiteId,
            Name: request.Name,
            TemplateId: request.TemplateId,
            ThemeId: request.ThemeId,
            BiomeId: request.BiomeId,
            SettlementTier: 3,
            Scene: scene,
            SpawnPosition: spawn,
            OverlandExits: exits,
            Buildings: buildings,
            NpcAnchors: npcAnchors,
            MerchantAnchors: merchantAnchors);
    }

    private static void BuildThreeStoryWatchtower(
        char[,] ground,
        char[,] layer1,
        char[,] layer2,
        int tx,
        int ty,
        string cornerLabel,
        string towerId,
        GameContent content,
        SiteTemplate? template,
        List<SceneDoor> doors,
        List<VerticalConnector> connectors,
        List<SceneLight> lights,
        List<SettlementBuilding> buildings)
    {
        const int size = 5;

        // Z=0: Ground-floor stone watchtower chamber with unlocked entrance opening into the courtyard
        DrawRectBorder(ground, tx, ty, size, size, '#');
        FillRect(ground, tx + 1, ty + 1, size - 2, size - 2, '.');

        var doorX = cornerLabel is "NW" or "SW" ? tx + size - 1 : tx;
        var doorY = ty + 2;
        ground[doorY, doorX] = '.';
        doors.Add(new SceneDoor($"{towerId}-door", doorX, doorY, Secret: false, Locked: false, Z: 0));

        // Z=1: 2nd-floor chamber opening directly onto the walkable curtain-wall battlements
        DrawRectBorder(layer1, tx, ty, size, size, '#');
        FillRect(layer1, tx + 1, ty + 1, size - 2, size - 2, '.');

        // Open battlement accessways from tower Z=1 onto the perimeter wall-walk (x=3, x=31, y=3, y=23)
        if (cornerLabel == "NW")
        {
            layer1[ty + size - 1, 3] = '.'; // South along West battlement
            layer1[3, tx + size - 1] = '.'; // East along North battlement
        }
        else if (cornerLabel == "NE")
        {
            layer1[ty + size - 1, 31] = '.'; // South along East battlement
            layer1[3, tx] = '.';             // West along North battlement
        }
        else if (cornerLabel == "SW")
        {
            layer1[ty, 3] = '.';             // North along West battlement
            layer1[23, tx + size - 1] = '.'; // East along South battlement
        }
        else
        {
            layer1[ty, 31] = '.';            // North along East battlement
            layer1[23, tx] = '.';            // West along South battlement
        }

        // Z=2: Elevated Watchtower Lookout Post (20 ft)
        DrawRectBorder(layer2, tx, ty, size, size, '#');
        FillRect(layer2, tx + 1, ty + 1, size - 2, size - 2, '.');

        // Vertical connectors: Stairs Z=0 <-> Z=1, Ladder Z=1 <-> Z=2
        var stairPos0 = new GridPosition(tx + 2, ty + 2, 0);
        var stairPos1 = new GridPosition(tx + 2, ty + 2, 1);
        var ladderPos1 = new GridPosition(tx + 2, ty + 1, 1);
        var ladderPos2 = new GridPosition(tx + 2, ty + 1, 2);

        connectors.Add(new VerticalConnector($"{towerId}-stairs-0-1", VerticalConnectorKind.Stairs, stairPos0, stairPos1));
        connectors.Add(new VerticalConnector($"{towerId}-ladder-1-2", VerticalConnectorKind.Ladder, ladderPos1, ladderPos2));

        lights.Add(new SceneLight(ResolveLightSourceId(content, template, "bullseye-lantern"), tx + 2, ty + 3, 2, IsLit: true));
        lights.Add(new SceneLight(ResolveLightSourceId(content, template, "torch"), tx + 3, ty + 2, 1, IsLit: true));

        buildings.Add(new SettlementBuilding(
            BuildingId: towerId,
            Name: $"{cornerLabel} Watchtower",
            Kind: SettlementBuildingKind.Watchtower,
            X: tx,
            Y: ty,
            Width: size,
            Height: size,
            BaseZ: 0,
            Floors: 3,
            Entrance: new GridPosition(doorX, doorY, 0)));
    }

    private static void CarveCampExit(
        char[,] grid,
        int width,
        int height,
        string siteId,
        string direction,
        List<SettlementExit> exits,
        List<SceneTrigger> triggers)
    {
        GridPosition exitPos;
        switch (direction)
        {
            case "North":
                for (var y = 0; y <= 3; y++)
                {
                    grid[y, 9] = '-';
                }

                grid[2, 8] = '-';
                grid[2, 10] = '-';
                exitPos = new GridPosition(9, 0, 0);
                break;
            case "West":
                for (var x = 0; x <= 3; x++)
                {
                    grid[7, x] = '-';
                }

                grid[6, 2] = '-';
                grid[8, 2] = '-';
                exitPos = new GridPosition(0, 7, 0);
                break;
            case "East":
                for (var x = width - 4; x < width; x++)
                {
                    grid[7, x] = '-';
                }

                grid[6, width - 3] = '-';
                grid[8, width - 3] = '-';
                exitPos = new GridPosition(width - 1, 7, 0);
                break;
            default:
                for (var y = height - 4; y < height; y++)
                {
                    grid[y, 9] = '-';
                }

                grid[height - 3, 8] = '-';
                grid[height - 3, 10] = '-';
                exitPos = new GridPosition(9, height - 1, 0);
                break;
        }

        RegisterOverlandExit(grid, siteId, direction, exitPos, exits, triggers);
    }

    private static void CarveVillageExit(
        char[,] grid,
        int width,
        int height,
        int centerX,
        int centerY,
        string siteId,
        string direction,
        List<SettlementExit> exits,
        List<SceneTrigger> triggers)
    {
        GridPosition exitPos;
        switch (direction)
        {
            case "North":
                FillRect(grid, centerX - 1, 0, 3, 3, '-');
                exitPos = new GridPosition(centerX, 0, 0);
                break;
            case "West":
                FillRect(grid, 0, centerY - 1, 3, 3, '-');
                exitPos = new GridPosition(0, centerY, 0);
                break;
            case "East":
                FillRect(grid, width - 3, centerY - 1, 3, 3, '-');
                exitPos = new GridPosition(width - 1, centerY, 0);
                break;
            default:
                FillRect(grid, centerX - 1, height - 3, 3, 3, '-');
                exitPos = new GridPosition(centerX, height - 1, 0);
                break;
        }

        RegisterOverlandExit(grid, siteId, direction, exitPos, exits, triggers);
    }

    private static void CarveTownGateExit(
        char[,] grid,
        int width,
        int height,
        string siteId,
        string direction,
        List<SettlementExit> exits,
        List<SceneTrigger> triggers,
        List<SettlementBuilding> buildings)
    {
        GridPosition exitPos;
        switch (direction)
        {
            case "North":
                FillRect(grid, 16, 0, 3, 4, '-');
                exitPos = new GridPosition(17, 0, 0);
                buildings.Add(new SettlementBuilding($"{siteId}-gate-north", "North Gatehouse", SettlementBuildingKind.Gatehouse, 15, 2, 5, 2, 0, 2, new GridPosition(17, 2, 0)));
                break;
            case "West":
                FillRect(grid, 0, 12, 4, 3, '-');
                exitPos = new GridPosition(0, 13, 0);
                buildings.Add(new SettlementBuilding($"{siteId}-gate-west", "West Gatehouse", SettlementBuildingKind.Gatehouse, 2, 11, 2, 5, 0, 2, new GridPosition(2, 13, 0)));
                break;
            case "East":
                FillRect(grid, width - 4, 12, 4, 3, '-');
                exitPos = new GridPosition(width - 1, 13, 0);
                buildings.Add(new SettlementBuilding($"{siteId}-gate-east", "East Gatehouse", SettlementBuildingKind.Gatehouse, width - 4, 11, 2, 5, 0, 2, new GridPosition(width - 3, 13, 0)));
                break;
            default:
                FillRect(grid, 16, height - 4, 3, 4, '-');
                exitPos = new GridPosition(17, height - 1, 0);
                buildings.Add(new SettlementBuilding($"{siteId}-gate-south", "South Gatehouse", SettlementBuildingKind.Gatehouse, 15, height - 4, 5, 2, 0, 2, new GridPosition(17, height - 3, 0)));
                break;
        }

        RegisterOverlandExit(grid, siteId, direction, exitPos, exits, triggers);
    }

    private static void RegisterOverlandExit(
        char[,] grid,
        string siteId,
        string direction,
        GridPosition exitPos,
        List<SettlementExit> exits,
        List<SceneTrigger> triggers)
    {
        grid[exitPos.Y, exitPos.X] = ExitGlyph;
        var triggerId = $"{siteId}-exit-{direction.ToLowerInvariant()}";
        exits.Add(new SettlementExit(exitPos, direction, triggerId));
        triggers.Add(new SceneTrigger(
            Id: triggerId,
            Event: OverlandExitEvent,
            Effect: OverlandExitEffect,
            Condition: $"direction:{direction}",
            X: exitPos.X,
            Y: exitPos.Y,
            Z: 0));
    }

    private static void BuildGroundRoom(
        char[,] grid,
        int x,
        int y,
        int w,
        int h,
        int doorX,
        int doorY,
        string buildingId,
        List<SceneDoor> doors)
    {
        DrawRectBorder(grid, x, y, w, h, '#');
        FillRect(grid, x + 1, y + 1, w - 2, h - 2, '.');
        grid[doorY, doorX] = '.';
        doors.Add(new SceneDoor($"{buildingId}-door", doorX, doorY, Secret: false, Locked: false, Z: 0));
    }

    private static void AddMerchantAnchor(
        string siteId,
        string merchantId,
        GridPosition pos,
        string buildingId,
        List<SettlementAnchor> merchantAnchors,
        List<SceneTrigger> triggers)
    {
        var idx = merchantAnchors.Count;
        merchantAnchors.Add(new SettlementAnchor(
            AnchorId: $"{siteId}-merchant-{idx}",
            Kind: SettlementAnchorKind.Merchant,
            ReferenceId: merchantId,
            Position: pos,
            BuildingId: buildingId));
        triggers.Add(new SceneTrigger(
            Id: $"{siteId}-interact-merchant-{idx}",
            Event: "interact-merchant",
            Effect: $"open-merchant:{merchantId}",
            Condition: $"merchant:{merchantId}",
            X: pos.X,
            Y: pos.Y,
            Z: pos.Z));
    }

    private static IReadOnlyList<string> DetectIncomingRoadDirections(OverlandMap map, int x, int y)
    {
        var dirs = new List<string>();
        if (map.InBounds(x, y - 1) && map.GetTile(x, y - 1).Road != RoadKind.None)
        {
            dirs.Add("North");
        }

        if (map.InBounds(x, y + 1) && map.GetTile(x, y + 1).Road != RoadKind.None)
        {
            dirs.Add("South");
        }

        if (map.InBounds(x + 1, y) && map.GetTile(x + 1, y).Road != RoadKind.None)
        {
            dirs.Add("East");
        }

        if (map.InBounds(x - 1, y) && map.GetTile(x - 1, y).Road != RoadKind.None)
        {
            dirs.Add("West");
        }

        return dirs;
    }

    private static List<string> ResolveActiveExitDirections(
        IReadOnlyList<string>? incomingDirections,
        int minExits,
        int maxExits,
        ref RngState rng)
    {
        var ordered = new List<string> { "South" };
        if (incomingDirections is not null)
        {
            foreach (var dir in incomingDirections)
            {
                if (dir is "North" or "South" or "East" or "West" && !ordered.Contains(dir, StringComparer.OrdinalIgnoreCase))
                {
                    ordered.Add(dir);
                }
            }
        }

        var extras = new List<string> { "North", "East", "West" }
            .Where(d => !ordered.Contains(d, StringComparer.OrdinalIgnoreCase))
            .ToList();
        Shuffle(extras, ref rng);

        var (targetCount, nextRng) = rng.NextInt(minExits, maxExits);
        rng = nextRng;

        foreach (var extra in extras)
        {
            if (ordered.Count >= targetCount)
            {
                break;
            }

            ordered.Add(extra);
        }

        return ordered;
    }

    private static char[,] CreateBiomeBackdrop(int width, int height, string biomeId, ref RngState rng)
    {
        var grid = new char[height, width];
        var (primary, accent) = biomeId.ToLowerInvariant() switch
        {
            var b when b.Contains("wood") || b.Contains("timber") => ('.', 'T'),
            var b when b.Contains("marsh") => (':', '~'),
            var b when b.Contains("hill") || b.Contains("crag") => ('.', '^'),
            var b when b.Contains("plain") => (',', '.'),
            var b when b.Contains("moor") => (':', '^'),
            var b when b.Contains("tundra") => ('.', '^'),
            _ => ('.', 'T'),
        };

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (roll, nextRng) = rng.NextInt(0, 99);
                rng = nextRng;
                grid[y, x] = roll < 38 ? accent : primary;
            }
        }

        return grid;
    }

    private static char[,] CreateFilledGrid(int width, int height, char fill)
    {
        var grid = new char[height, width];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                grid[y, x] = fill;
            }
        }

        return grid;
    }

    private static void DrawRectBorder(char[,] grid, int x, int y, int width, int height, char symbol)
    {
        for (var ix = x; ix < x + width; ix++)
        {
            grid[y, ix] = symbol;
            grid[y + height - 1, ix] = symbol;
        }

        for (var iy = y; iy < y + height; iy++)
        {
            grid[iy, x] = symbol;
            grid[iy, x + width - 1] = symbol;
        }
    }

    private static void FillRect(char[,] grid, int x, int y, int width, int height, char symbol)
    {
        for (var iy = y; iy < y + height; iy++)
        {
            for (var ix = x; ix < x + width; ix++)
            {
                grid[iy, ix] = symbol;
            }
        }
    }

    private static List<string> ToRows(char[,] grid, int width, int height)
    {
        var rows = new List<string>(height);
        for (var y = 0; y < height; y++)
        {
            var sb = new StringBuilder(width);
            for (var x = 0; x < width; x++)
            {
                sb.Append(grid[y, x]);
            }

            rows.Add(sb.ToString());
        }

        return rows;
    }

    private static void Shuffle<T>(List<T> items, ref RngState rng)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var (j, nextRng) = rng.NextInt(0, i);
            rng = nextRng;
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static WorldgenThemeDefinition? ResolveTheme(GameContent content, string themeId)
    {
        if (!string.IsNullOrWhiteSpace(themeId) && content.WorldgenThemes.TryGetValue(themeId, out var found))
        {
            return found;
        }

        return content.WorldgenThemes.Values.OrderBy(t => t.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    private static SiteTemplate? ResolveSiteTemplate(
        WorldgenThemeDefinition? theme,
        GameContent content,
        string templateId)
    {
        if (theme is not null)
        {
            var inTheme = theme.SiteTemplates.FirstOrDefault(t => string.Equals(t.Id, templateId, StringComparison.OrdinalIgnoreCase));
            if (inTheme is not null)
            {
                return inTheme;
            }
        }

        foreach (var candidateTheme in content.WorldgenThemes.Values)
        {
            var match = candidateTheme.SiteTemplates.FirstOrDefault(t => string.Equals(t.Id, templateId, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    private static string ResolveLightSourceId(GameContent content, SiteTemplate? template, string preferred)
    {
        if (content.LightSources.ContainsKey(preferred))
        {
            return preferred;
        }

        if (template?.LightSourceIds is not null)
        {
            foreach (var id in template.LightSourceIds)
            {
                if (content.LightSources.ContainsKey(id))
                {
                    return id;
                }
            }
        }

        return content.LightSources.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault() ?? preferred;
    }

    private static List<string> ResolveMerchantIds(
        SiteTemplate? template,
        SettlementGenerationRequest request,
        WorldgenThemeDefinition? theme,
        GameContent content,
        int maxCount,
        ref RngState rng)
    {
        var useArchetypes = content.MerchantArchetypes.Count > 0;
        var universe = useArchetypes ? content.MerchantArchetypes.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase) : content.Merchants.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var allowedIds = new List<string>();
        if (template?.MerchantIds is not null)
        {
            foreach (var id in template.MerchantIds)
            {
                if (universe.Contains(id) && !allowedIds.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    allowedIds.Add(id);
                }
            }
        }

        if (allowedIds.Count == 0)
        {
            allowedIds.AddRange(universe.OrderBy(k => k, StringComparer.Ordinal));
        }

        if (!useArchetypes)
        {
            return allowedIds.Take(maxCount).ToList();
        }

        var themeTags = theme?.ThemeTags is not null
            ? new HashSet<string>(theme.ThemeTags, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tier = Math.Clamp(request.SettlementTier, 1, 3);
        var danger = Math.Clamp(request.DangerTier, 1, 4);
        var allowedSet = allowedIds.ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool IsCompatible(MerchantArchetypeDefinition archetype)
        {
            if (archetype.Weight < 1 || !allowedSet.Contains(archetype.Id))
            {
                return false;
            }

            if (archetype.ThemeTags is { Count: > 0 } &&
                (themeTags.Count == 0 || !archetype.ThemeTags.Any(themeTags.Contains)))
            {
                return false;
            }

            if (archetype.AnyBiomeIds is { Count: > 0 } &&
                !archetype.AnyBiomeIds.Contains(request.BiomeId, StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }

            if (archetype.EligibleSettlementTiers is { Count: > 0 } && !archetype.EligibleSettlementTiers.Contains(tier))
            {
                return false;
            }

            return danger >= archetype.MinDangerTier && danger <= archetype.MaxDangerTier;
        }

        var compatible = allowedIds
            .Where(id => content.MerchantArchetypes.TryGetValue(id, out var archetype) && IsCompatible(archetype))
            .Select(id => content.MerchantArchetypes[id])
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        var normal = compatible.Where(a => !a.IsFallback).ToList();
        var pool = normal.Count > 0 ? normal : compatible.Where(a => a.IsFallback).ToList();
        if (pool.Count == 0)
        {
            pool = allowedIds
                .Where(id => content.MerchantArchetypes.ContainsKey(id))
                .Select(id => content.MerchantArchetypes[id])
                .OrderBy(a => a.Id, StringComparer.Ordinal)
                .ToList();
        }

        if (pool.Count == 0)
        {
            return allowedIds.Take(maxCount).ToList();
        }

        var roleGroups = maxCount switch
        {
            1 => new[]
            {
                new[] { MerchantType.GuildQuartermaster, MerchantType.GeneralStore, MerchantType.TravelingMerchant, MerchantType.Artisan, MerchantType.Apothecary, MerchantType.Blacksmith },
            },
            3 => new[]
            {
                new[] { MerchantType.Tavern, MerchantType.Inn },
                new[] { MerchantType.Blacksmith, MerchantType.Armorer, MerchantType.Artisan },
                new[] { MerchantType.Apothecary, MerchantType.Alchemist, MerchantType.Temple },
            },
            _ => new[]
            {
                new[] { MerchantType.Tavern, MerchantType.Inn },
                new[] { MerchantType.Blacksmith, MerchantType.Armorer, MerchantType.Artisan },
                new[] { MerchantType.Apothecary, MerchantType.Alchemist, MerchantType.Temple },
                new[] { MerchantType.GuildQuartermaster, MerchantType.GeneralStore, MerchantType.TravelingMerchant, MerchantType.ArcaneShop, MerchantType.Fence, MerchantType.BlackMarket },
            },
        };

        var remaining = new List<MerchantArchetypeDefinition>(pool);
        var selected = new List<string>();
        foreach (var group in roleGroups)
        {
            if (selected.Count >= maxCount || remaining.Count == 0)
            {
                break;
            }

            var matching = remaining.Where(a => group.Contains(a.MerchantType)).OrderBy(a => a.Id, StringComparer.Ordinal).ToList();
            var candidates = matching.Count > 0 ? matching : remaining.OrderBy(a => a.Id, StringComparer.Ordinal).ToList();
            var totalWeight = candidates.Sum(a => Math.Max(1, a.Weight));
            var roll = rng.NextInt(0, Math.Max(0, totalWeight - 1));
            rng = roll.Next;
            var cumulative = 0;
            MerchantArchetypeDefinition? picked = null;
            foreach (var candidate in candidates)
            {
                cumulative += Math.Max(1, candidate.Weight);
                if (roll.Value < cumulative)
                {
                    picked = candidate;
                    break;
                }
            }

            picked ??= candidates[0];
            remaining.Remove(picked);
            selected.Add(picked.Id);
        }

        return selected;
    }

    private static string? PickMerchantForBuilding(
        List<string> merchants,
        GameContent content,
        SettlementBuildingKind kind,
        HashSet<string> used,
        ref int fallbackIdx)
    {
        var acceptableTypes = kind switch
        {
            SettlementBuildingKind.Tavern => new[] { MerchantType.Tavern, MerchantType.Inn },
            SettlementBuildingKind.Smithy => new[] { MerchantType.Blacksmith, MerchantType.Armorer, MerchantType.Artisan },
            SettlementBuildingKind.Apothecary => new[] { MerchantType.Apothecary, MerchantType.Alchemist, MerchantType.Temple },
            SettlementBuildingKind.Quartermaster => new[] { MerchantType.GuildQuartermaster, MerchantType.GeneralStore, MerchantType.TravelingMerchant, MerchantType.ArcaneShop, MerchantType.Fence, MerchantType.BlackMarket, MerchantType.Artisan },
            _ => Array.Empty<MerchantType>(),
        };

        foreach (var merchantId in merchants)
        {
            if (used.Contains(merchantId))
            {
                continue;
            }

            MerchantType? merchantType = null;
            if (content.MerchantArchetypes.TryGetValue(merchantId, out var archetype))
            {
                merchantType = archetype.MerchantType;
            }
            else if (content.Merchants.TryGetValue(merchantId, out var legacy))
            {
                merchantType = legacy.MerchantType;
            }

            if (merchantType is { } type && acceptableTypes.Contains(type))
            {
                used.Add(merchantId);
                return merchantId;
            }
        }

        foreach (var merchantId in merchants)
        {
            if (used.Add(merchantId))
            {
                fallbackIdx++;
                return merchantId;
            }
        }

        return null;
    }

    private static List<string> ResolveNpcIds(SiteTemplate? template, GameContent content, int maxCount)
    {
        static bool IsBuildingBoundServiceRole(NpcTemplateDefinition definition)
            => definition.Role is NpcTemplateRole.Innkeeper
                or NpcTemplateRole.Artisan
                or NpcTemplateRole.Merchant
                or NpcTemplateRole.Priest
                or NpcTemplateRole.Fence;

        var result = new List<string>();
        if (template?.NpcTemplateIds is not null)
        {
            foreach (var id in template.NpcTemplateIds)
            {
                if (content.NpcTemplates.TryGetValue(id, out var definition) &&
                    !IsBuildingBoundServiceRole(definition) &&
                    !result.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    result.Add(id);
                }
            }
        }

        if (result.Count == 0)
        {
            result.AddRange(content.NpcTemplates.Values
                .Where(definition => !IsBuildingBoundServiceRole(definition))
                .Select(definition => definition.Id)
                .OrderBy(key => key, StringComparer.Ordinal)
                .Take(maxCount));
        }

        return result.Take(maxCount).ToList();
    }

    private static string? PickPreferredMerchant(List<string> merchants, string keyword, ref int fallbackIdx)
    {
        var preferred = merchants.FirstOrDefault(m => m.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        if (preferred is not null)
        {
            return preferred;
        }

        if (merchants.Count == 0)
        {
            return null;
        }

        var chosen = merchants[fallbackIdx % merchants.Count];
        fallbackIdx++;
        return chosen;
    }

    private static string BuildSettlementDescription(
        SettlementGenerationRequest request,
        WorldgenThemeDefinition? theme,
        string tierLabel)
    {
        var biomeName = theme?.Biomes
            .FirstOrDefault(b => string.Equals(b.Id, request.BiomeId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? request.BiomeId;

        var article = tierLabel.Length > 0 && "aeiouAEIOU".Contains(tierLabel[0]) ? "An" : "A";
        return $"{article} {tierLabel} named {request.Name}, nestled in the {biomeName}.";
    }

    private static Dictionary<string, string> BuildStandardTerrainLegend() => new(StringComparer.Ordinal)
    {
        ["."] = "Floor",
        ["#"] = "Wall",
        ["-"] = "Road",
        [","] = "Grassland",
        [":"] = "Marsh",
        ["T"] = "Forest",
        ["^"] = "Hill",
        ["~"] = "Water",
        ["+"] = "Brazier",
        [">"] = "OverlandExit",
        [" "] = "Void",
    };

    private static Dictionary<string, TerrainRuleDefinition> BuildStandardTerrainRules() => new(StringComparer.Ordinal)
    {
        ["."] = new(false, false, false),
        ["#"] = new(true, true, false),
        ["-"] = new(false, false, false),
        [","] = new(false, false, false),
        [":"] = new(false, false, false),
        ["T"] = new(false, true, true),
        ["^"] = new(false, false, false),
        ["~"] = new(false, false, false),
        ["+"] = new(false, false, false),
        [">"] = new(false, false, false),
        [" "] = new(true, true, false),
    };

    private static int CountWalkableNeighborsOnLayer(SceneDefinition scene, GridPosition pos)
    {
        var count = 0;
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                var neighbor = new GridPosition(pos.X + dx, pos.Y + dy, pos.Z);
                if (IsWalkableWithoutUnlocking(scene, neighbor))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool IsWalkableWithoutUnlocking(SceneDefinition scene, GridPosition pos)
    {
        if (pos.X < 0 || pos.Y < 0 || pos.X >= scene.Width || pos.Y >= scene.Height)
        {
            return false;
        }

        if (scene.GetLayer(pos.Z) is null)
        {
            return false;
        }

        var door = scene.Doors.FirstOrDefault(d => d.X == pos.X && d.Y == pos.Y && d.Z == pos.Z);
        if (door is not null)
        {
            return !door.Locked && !door.Secret;
        }

        return !ExplorationRules.IsBlockingTerrain(scene, pos.X, pos.Y, pos.Z);
    }

    private static HashSet<GridPosition> ComputeUnlockedReachable3DCells(SceneDefinition scene, GridPosition start)
    {
        // Only unlocked, non-secret doors are treated as passable for settlement service/exit reachability.
        var unlockedDoorsOpen = scene.Doors.ToDictionary(
            d => d.Id,
            d => new DoorRuntimeState(d.Id, Open: !d.Locked && !d.Secret, Discovered: !d.Secret, Unlocked: !d.Locked),
            StringComparer.OrdinalIgnoreCase);

        var visited = new HashSet<GridPosition> { start };
        var queue = new Queue<GridPosition>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    var next = new GridPosition(current.X + dx, current.Y + dy, current.Z);
                    if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, unlockedDoorsOpen, current, next) is not null)
                    {
                        visited.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }

            foreach (var connector in scene.GetConnectorsFrom(current))
            {
                var next = connector.From == current ? connector.To : connector.From;
                if (!visited.Contains(next) && ExplorationRules.GetStepCostSquares(scene, unlockedDoorsOpen, current, next) is not null)
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }
}

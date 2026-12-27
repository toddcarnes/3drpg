// <copyright file="StartingSiteRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Generated starting-location candidate with eligibility, difficulty rating, and explanation.</summary>
/// <param name="SiteId">Generated site id.</param>
/// <param name="Name">Generated site name.</param>
/// <param name="TemplateId">Site template id.</param>
/// <param name="SiteKind">Site kind.</param>
/// <param name="ThemeId">Worldgen theme id.</param>
/// <param name="BiomeId">Biome id.</param>
/// <param name="X">Overland tile X coordinate.</param>
/// <param name="Y">Overland tile Y coordinate.</param>
/// <param name="SettlementTier">Settlement tier (1 camp, 2 village, 3 town).</param>
/// <param name="DangerTier">Site danger tier.</param>
/// <param name="IsEligible">Whether the site meets preferred starting-location criteria.</param>
/// <param name="DifficultyTier">Qualitative difficulty rating (Comfortable, Balanced, Hard).</param>
/// <param name="DifficultyScore">Numeric difficulty score (lower is easier).</param>
/// <param name="Reasons">Human-readable contributing factors.</param>
public sealed record StartingSiteCandidate(
    string SiteId,
    string Name,
    string TemplateId,
    ProceduralSiteKind SiteKind,
    string ThemeId,
    string BiomeId,
    int X,
    int Y,
    int SettlementTier,
    int DangerTier,
    bool IsEligible,
    string DifficultyTier,
    int DifficultyScore,
    IReadOnlyList<string> Reasons);

/// <summary>
/// Pure deterministic ranking of generated settlements as candidate starting locations.
/// </summary>
public static class StartingSiteRules
{
    /// <summary>
    /// Ranks generated settlement sites by starting suitability using real generated settlement
    /// services/buildings, road connectivity, nearby settlements, and danger tier.
    /// </summary>
    /// <param name="map">Generated overland map.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="naming">Optional shared naming context.</param>
    /// <returns>Candidates ordered eligible-first from easiest to hardest.</returns>
    public static IReadOnlyList<StartingSiteCandidate> RankCandidates(
        OverlandMap map,
        GameContent content,
        NameGenerationContext? naming = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);

        var candidates = new List<StartingSiteCandidate>();
        foreach (var site in map.Sites.Values
                     .Where(site => site.IsSettlement)
                     .OrderBy(site => site.SiteId, StringComparer.OrdinalIgnoreCase))
        {
            var settlement = SettlementGenerator.GenerateForSite(map, site, content, naming).Value;
            var kinds = settlement.Buildings.Select(building => building.Kind).ToHashSet();
            var reasons = new List<string>();
            var score = 0;

            if (site.SettlementTier >= 3)
            {
                score -= 2;
                reasons.Add("market town");
            }
            else if (site.SettlementTier == 2)
            {
                score -= 1;
                reasons.Add("crossroads village");
            }
            else
            {
                score += 2;
                reasons.Add("minor camp/outpost");
            }

            var services = new List<string>();
            if (kinds.Contains(SettlementBuildingKind.Tavern))
            {
                score -= 1;
                services.Add("inn/tavern");
            }
            else
            {
                score += 1;
                reasons.Add("no tavern/inn");
            }

            if (kinds.Contains(SettlementBuildingKind.Smithy))
            {
                score -= 1;
                services.Add("smithy");
            }
            else
            {
                score += 1;
                reasons.Add("no smithy");
            }

            if (kinds.Contains(SettlementBuildingKind.Apothecary))
            {
                score -= 1;
                services.Add("apothecary/healing");
            }
            else
            {
                score += 1;
                reasons.Add("no apothecary");
            }

            if (kinds.Contains(SettlementBuildingKind.Watchtower))
            {
                services.Add("watchtower");
            }

            if (services.Count > 0)
            {
                reasons.Add("services: " + string.Join(", ", services));
            }

            var adjacentRoads = CountAdjacentRoadTiles(map, site.X, site.Y);
            if (adjacentRoads == 0)
            {
                score += 2;
                reasons.Add("isolated from roads");
            }
            else if (adjacentRoads >= 2)
            {
                score -= 1;
                reasons.Add("at a road junction");
            }
            else
            {
                reasons.Add("connected to a road");
            }

            var nearbySettlements = CountNearbySettlements(map, site, radius: 12);
            if (nearbySettlements == 0)
            {
                score += 2;
                reasons.Add("remote from other settlements");
            }
            else if (nearbySettlements >= 2)
            {
                score -= 1;
                reasons.Add("nearby settlements");
            }

            if (site.DangerTier > 1)
            {
                score += site.DangerTier - 1;
                reasons.Add($"danger tier {site.DangerTier}");
            }

            if (settlement.MerchantAnchors.Count == 0)
            {
                score += 2;
                reasons.Add("no merchants");
            }

            var hasCoreService = kinds.Contains(SettlementBuildingKind.Tavern)
                || kinds.Contains(SettlementBuildingKind.Smithy)
                || kinds.Contains(SettlementBuildingKind.Apothecary);
            var eligible = site.SettlementTier >= 2 && hasCoreService && settlement.MerchantAnchors.Count > 0;
            var difficulty = score <= -3 ? "Comfortable" : score <= 2 ? "Balanced" : "Hard";

            candidates.Add(new StartingSiteCandidate(
                site.SiteId,
                site.Name,
                site.TemplateId,
                site.SiteKind,
                site.ThemeId,
                site.BiomeId,
                site.X,
                site.Y,
                site.SettlementTier,
                site.DangerTier,
                eligible,
                difficulty,
                score,
                reasons));
        }

        return candidates
            .OrderByDescending(candidate => candidate.IsEligible)
            .ThenBy(candidate => candidate.DifficultyScore)
            .ThenByDescending(candidate => candidate.SettlementTier)
            .ThenBy(candidate => candidate.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.SiteId, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static int CountAdjacentRoadTiles(OverlandMap map, int x, int y)
    {
        var count = 0;
        foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
        {
            var nx = x + dx;
            var ny = y + dy;
            if (map.InBounds(nx, ny) && map.GetTile(nx, ny).Road != RoadKind.None)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountNearbySettlements(OverlandMap map, OverlandSite origin, int radius)
        => map.Sites.Values.Count(site =>
            site.IsSettlement &&
            !string.Equals(site.SiteId, origin.SiteId, StringComparison.OrdinalIgnoreCase) &&
            Math.Abs(site.X - origin.X) <= radius &&
            Math.Abs(site.Y - origin.Y) <= radius);
}

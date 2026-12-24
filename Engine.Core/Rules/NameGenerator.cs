// <copyright file="NameGenerator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Input request for a single deterministic name generation call.
/// </summary>
/// <param name="EntityKey">Stable entity key used for seed derivation and assignment caching.</param>
/// <param name="Category">Requested name table category.</param>
/// <param name="ExplicitNameTableId">Optional explicit author override table id.</param>
/// <param name="FallbackName">Optional deterministic fallback when no table/pattern can produce a name.</param>
/// <param name="RegionKey">Optional region key for region-scoped uniqueness/culture resolution.</param>
/// <param name="RegionId">Optional authored region id for table region filters.</param>
/// <param name="DominantCultureId">Optional dominant culture id for the containing region.</param>
/// <param name="SpeciesId">Optional species id for person-name filtering.</param>
/// <param name="FactionIds">Optional faction identifiers (id/archetype/tags) for table faction filtering.</param>
public sealed record NameGenerationRequest(
    string EntityKey,
    NameTableCategory Category,
    string? ExplicitNameTableId = null,
    string? FallbackName = null,
    string? RegionKey = null,
    string? RegionId = null,
    string? DominantCultureId = null,
    string? SpeciesId = null,
    IReadOnlyList<string>? FactionIds = null);

/// <summary>
/// Per-world naming context carrying content, seed, seeded culture roster, map context, and uniqueness registry.
/// </summary>
public sealed class NameGenerationContext
{
    /// <summary>Initializes a new naming context.</summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="cultureRoster">Optional explicit culture roster; computed from map/fallback when null.</param>
    /// <param name="registry">Optional shared uniqueness registry; a fresh transient registry is used when null.</param>
    /// <param name="map">Optional overland map for biome/theme culture selection.</param>
    public NameGenerationContext(
        ulong worldSeed,
        GameContent content,
        IReadOnlyList<string>? cultureRoster = null,
        NameUniquenessRegistry? registry = null,
        OverlandMap? map = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        this.WorldSeed = worldSeed;
        this.Content = content;
        this.Map = map;
        this.Registry = registry ?? new NameUniquenessRegistry();
        var roster = cultureRoster ?? (map is not null
            ? NameGenerator.SelectWorldCultures(worldSeed, content, map)
            : NameGenerator.SelectFallbackCultures(content));
        this.CultureRoster = roster
            .Where(id => content.NameCultures.Count == 0 || content.NameCultures.ContainsKey(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>Gets master deterministic world seed.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Gets composed game content.</summary>
    public GameContent Content { get; }

    /// <summary>Gets selected world culture roster.</summary>
    public IReadOnlyList<string> CultureRoster { get; }

    /// <summary>Gets the shared uniqueness registry.</summary>
    public NameUniquenessRegistry Registry { get; }

    /// <summary>Gets optional overland map context.</summary>
    public OverlandMap? Map { get; }

    /// <summary>Gets the region key for a tile coordinate.</summary>
    /// <param name="x">Overland tile X.</param>
    /// <param name="y">Overland tile Y.</param>
    /// <returns>Stable region key.</returns>
    public static string ResolveRegionKey(int x, int y) => NameGenerator.GetRegionKey(x, y);

    /// <summary>Resolves the dominant culture for a tile coordinate.</summary>
    /// <param name="x">Overland tile X.</param>
    /// <param name="y">Overland tile Y.</param>
    /// <param name="regionBiomeOverride">Optional explicit region biome (used when no map is attached).</param>
    /// <returns>Dominant culture id or null when no cultures are available.</returns>
    public string? ResolveDominantCulture(int x, int y, string? regionBiomeOverride = null)
    {
        string? biomeId = regionBiomeOverride;
        if (biomeId is null && this.Map is not null)
        {
            var (bucketX, bucketY) = NameGenerator.GetRegionBucket(x, y);
            var centerX = Math.Clamp((bucketX * NameGenerator.RegionBucketSize) + (NameGenerator.RegionBucketSize / 2), 0, Math.Max(0, this.Map.Width - 1));
            var centerY = Math.Clamp((bucketY * NameGenerator.RegionBucketSize) + (NameGenerator.RegionBucketSize / 2), 0, Math.Max(0, this.Map.Height - 1));
            if (this.Map.Width > 0 && this.Map.Height > 0 && this.Map.Tiles.Count > ((centerY * this.Map.Width) + centerX))
            {
                biomeId = this.Map.Tiles[(centerY * this.Map.Width) + centerX].BiomeId;
            }
        }

        return NameGenerator.SelectRegionCulture(this.WorldSeed, this.Content, this.CultureRoster, x, y, biomeId);
    }

    /// <summary>Generates a deterministic name using this context.</summary>
    /// <param name="request">Name generation request.</param>
    /// <returns>Generated display name.</returns>
    public string Generate(NameGenerationRequest request) => NameGenerator.GenerateName(this, request);
}

/// <summary>
/// Shared deterministic procedural name engine honoring culture rosters, compatibility filters,
/// weighted patterns, title case, length bounds, forbidden names, uniqueness scopes, retries, and suffix fallback.
/// </summary>
public static class NameGenerator
{
    /// <summary>Region bucket size in overland tiles.</summary>
    public const int RegionBucketSize = 16;

    private const string CultureRosterScope = "names/cultures";
    private const string RegionCultureScopePrefix = "names/region-culture";

    private static readonly Regex PoolTokenRegex = new(@"\{([a-z0-9-]+)\}", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Gets the region bucket coordinate and key for a tile coordinate.</summary>
    /// <param name="x">Overland tile X.</param>
    /// <param name="y">Overland tile Y.</param>
    /// <returns>Bucket coordinates.</returns>
    public static (int BucketX, int BucketY) GetRegionBucket(int x, int y)
    {
        static int FloorDivide(int value, int divisor)
        {
            var quotient = value / divisor;
            var remainder = value % divisor;
            return remainder < 0 ? quotient - 1 : quotient;
        }

        return (FloorDivide(x, RegionBucketSize), FloorDivide(y, RegionBucketSize));
    }

    /// <summary>Gets the stable region key for a tile coordinate.</summary>
    /// <param name="x">Overland tile X.</param>
    /// <param name="y">Overland tile Y.</param>
    /// <returns>Stable region key.</returns>
    public static string GetRegionKey(int x, int y)
    {
        var (bucketX, bucketY) = GetRegionBucket(x, y);
        return string.Create(CultureInfo.InvariantCulture, $"region-{bucketX}-{bucketY}");
    }

    /// <summary>Selects the seeded world culture roster from map theme/biome context.</summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="map">Generated overland map.</param>
    /// <returns>Selected culture ids sorted ordinally.</returns>
    public static IReadOnlyList<string> SelectWorldCultures(ulong worldSeed, GameContent content, OverlandMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var biomes = map.Tiles.Where(t => !t.IsWater && !string.IsNullOrWhiteSpace(t.BiomeId)).Select(t => t.BiomeId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        return SelectWorldCultures(worldSeed, content, map.PrimaryThemeId, biomes);
    }

    /// <summary>Selects the seeded world culture roster from theme id and world biome ids.</summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="themeId">Worldgen theme id.</param>
    /// <param name="worldBiomeIds">Biome ids present in the world.</param>
    /// <returns>Selected culture ids sorted ordinally.</returns>
    public static IReadOnlyList<string> SelectWorldCultures(
        ulong worldSeed,
        GameContent content,
        string? themeId,
        IEnumerable<string>? worldBiomeIds)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.NameCultures.Count == 0)
        {
            return Array.Empty<string>();
        }

        var themeTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(themeId) && content.WorldgenThemes.TryGetValue(themeId, out var theme) && theme.ThemeTags is not null)
        {
            foreach (var tag in theme.ThemeTags)
            {
                themeTags.Add(tag);
            }
        }

        var biomes = new HashSet<string>(
            (worldBiomeIds ?? Array.Empty<string>()).Where(id => !string.IsNullOrWhiteSpace(id)),
            StringComparer.OrdinalIgnoreCase);
        var species = new HashSet<string>(content.Species.Keys, StringComparer.OrdinalIgnoreCase);

        var eligible = content.NameCultures.Values
            .Where(c => c.Weight > 0 && !c.IsFallback)
            .Where(c => IsCultureCompatible(c, themeTags, biomes, species))
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .ToList();
        if (eligible.Count == 0)
        {
            return SelectFallbackCultures(content);
        }

        var rng = SeedDerivation.DeriveRng(worldSeed, CultureRosterScope);
        var maxSelect = Math.Min(4, eligible.Count);
        var minSelect = Math.Min(2, maxSelect);
        int targetCount;
        if (minSelect == maxSelect)
        {
            targetCount = maxSelect;
        }
        else
        {
            var (rolledCount, nextRng) = rng.NextInt(minSelect, maxSelect);
            targetCount = rolledCount;
            rng = nextRng;
        }

        var selected = new List<string>(targetCount);
        var remaining = eligible.ToList();
        for (var i = 0; i < targetCount && remaining.Count > 0; i++)
        {
            var picked = PickWeightedCulture(remaining, ref rng);
            selected.Add(picked.Id);
            remaining.Remove(picked);
        }

        return selected.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    }

    /// <summary>Gets the fallback cultures used when no thematic culture matches a world or context.</summary>
    /// <param name="content">Composed content.</param>
    /// <returns>Fallback culture ids sorted ordinally.</returns>
    public static IReadOnlyList<string> SelectFallbackCultures(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var fallback = content.NameCultures.Values
            .Where(c => c.IsFallback && c.Weight > 0)
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .Select(c => c.Id)
            .Take(4)
            .ToArray();
        if (fallback.Length > 0)
        {
            return fallback;
        }

        return content.NameCultures.Values
            .Where(c => c.Weight > 0)
            .OrderBy(c => c.Id, StringComparer.Ordinal)
            .Select(c => c.Id)
            .Take(4)
            .ToArray();
    }

    /// <summary>Selects the dominant culture for the region containing a tile.</summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="roster">Selected world culture roster.</param>
    /// <param name="x">Overland tile X.</param>
    /// <param name="y">Overland tile Y.</param>
    /// <param name="regionBiomeId">Optional biome id sampled at the region bucket center.</param>
    /// <returns>Dominant culture id, or null when no roster cultures exist in content.</returns>
    public static string? SelectRegionCulture(
        ulong worldSeed,
        GameContent content,
        IReadOnlyList<string> roster,
        int x,
        int y,
        string? regionBiomeId = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        var candidates = roster
            .Where(id => content.NameCultures.ContainsKey(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        if (candidates.Count == 1)
        {
            return candidates[0];
        }

        var (bucketX, bucketY) = GetRegionBucket(x, y);
        var rng = SeedDerivation.DeriveRng(
            worldSeed,
            string.Create(CultureInfo.InvariantCulture, $"{RegionCultureScopePrefix}/{bucketX},{bucketY}"));
        var total = candidates.Sum(id =>
        {
            var culture = content.NameCultures[id];
            var weight = Math.Max(1, culture.Weight);
            if (!string.IsNullOrWhiteSpace(regionBiomeId) &&
                culture.AnyBiomeIds is { Count: > 0 } &&
                culture.AnyBiomeIds.Contains(regionBiomeId, StringComparer.OrdinalIgnoreCase))
            {
                weight *= 2;
            }

            return weight;
        });
        var (roll, _) = rng.NextInt(0, Math.Max(0, total - 1));
        var cumulative = 0;
        foreach (var id in candidates)
        {
            var culture = content.NameCultures[id];
            var weight = Math.Max(1, culture.Weight);
            if (!string.IsNullOrWhiteSpace(regionBiomeId) &&
                culture.AnyBiomeIds is { Count: > 0 } &&
                culture.AnyBiomeIds.Contains(regionBiomeId, StringComparer.OrdinalIgnoreCase))
            {
                weight *= 2;
            }

            cumulative += weight;
            if (roll < cumulative)
            {
                return id;
            }
        }

        return candidates[0];
    }

    /// <summary>Generates a deterministic name for a request using the supplied context.</summary>
    /// <param name="context">Name generation context.</param>
    /// <param name="request">Name generation request.</param>
    /// <returns>Generated display name.</returns>
    public static string GenerateName(NameGenerationContext context, NameGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.EntityKey))
        {
            throw new ArgumentException("Entity key cannot be null or whitespace.", nameof(request));
        }

        var categoryKey = request.Category.ToString().ToLowerInvariant();
        var assignmentKey = $"{categoryKey}|{request.EntityKey}".ToLowerInvariant();
        if (context.Registry.TryGetAssignment(assignmentKey, out var cached) && !string.IsNullOrWhiteSpace(cached))
        {
            return cached;
        }

        var rng = SeedDerivation.DeriveRng(context.WorldSeed, $"names/{request.EntityKey}");
        var table = ResolveTable(context, request, ref rng);
        if (table is null || table.Patterns is null || table.Patterns.Count == 0)
        {
            return RecordFallbackName(context, assignmentKey, request);
        }

        var poolsById = new Dictionary<string, NamePool>(StringComparer.OrdinalIgnoreCase);
        foreach (var pool in table.Pools ?? Array.Empty<NamePool>())
        {
            poolsById[pool.PoolId] = pool;
        }

        var policy = table.UniquenessPolicy ?? new NameUniquenessPolicy();
        var enforceUnique = policy.EnforceUniqueWithinScope && policy.Scope != NameUniquenessScope.None;
        var attempts = Math.Max(1, policy.MaxCollisionRetries);
        string? lastValidCandidate = null;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            var pattern = PickWeightedPattern(table.Patterns, ref rng);
            var candidate = ApplyFormatting(ExpandPattern(pattern.Pattern, poolsById, ref rng), policy);
            if (!IsCandidateAcceptable(candidate, pattern, policy))
            {
                continue;
            }

            lastValidCandidate = candidate;
            if (!enforceUnique)
            {
                context.Registry.RecordAssignment(assignmentKey, candidate);
                return candidate;
            }

            if (IsUnique(context, request, policy, categoryKey, candidate))
            {
                RecordUniqueUsage(context, request, policy, categoryKey, candidate);
                context.Registry.RecordAssignment(assignmentKey, candidate);
                return candidate;
            }
        }

        if (lastValidCandidate is null)
        {
            return RecordFallbackName(context, assignmentKey, request);
        }

        if (!string.IsNullOrWhiteSpace(policy.CollisionSuffixPoolId) &&
            poolsById.TryGetValue(policy.CollisionSuffixPoolId, out var suffixPool) &&
            suffixPool.Entries is { Count: > 0 })
        {
            var suffixAttempts = Math.Max(1, policy.MaxCollisionRetries);
            for (var attempt = 0; attempt < suffixAttempts; attempt++)
            {
                var suffix = PickWeightedEntry(suffixPool.Entries, ref rng);
                var suffixed = ApplyFormatting($"{lastValidCandidate} {suffix}", policy);
                if (IsForbidden(suffixed, policy))
                {
                    continue;
                }

                if (!enforceUnique || IsUnique(context, request, policy, categoryKey, suffixed))
                {
                    if (enforceUnique)
                    {
                        RecordUniqueUsage(context, request, policy, categoryKey, suffixed);
                    }

                    context.Registry.RecordAssignment(assignmentKey, suffixed);
                    return suffixed;
                }
            }
        }

        for (var suffixNumber = 2; suffixNumber < 100000; suffixNumber++)
        {
            var numbered = $"{lastValidCandidate} {suffixNumber.ToString(CultureInfo.InvariantCulture)}";
            if (IsForbidden(numbered, policy))
            {
                continue;
            }

            if (!enforceUnique || IsUnique(context, request, policy, categoryKey, numbered))
            {
                if (enforceUnique)
                {
                    RecordUniqueUsage(context, request, policy, categoryKey, numbered);
                }

                context.Registry.RecordAssignment(assignmentKey, numbered);
                return numbered;
            }
        }

        return RecordFallbackName(context, assignmentKey, request);
    }

    private static bool IsCultureCompatible(
        NameCultureDefinition culture,
        HashSet<string> themeTags,
        HashSet<string> biomes,
        HashSet<string> species)
    {
        if (culture.ThemeTags is { Count: > 0 } &&
            (themeTags.Count == 0 || !culture.ThemeTags.Any(themeTags.Contains)))
        {
            return false;
        }

        if (culture.AnyBiomeIds is { Count: > 0 } &&
            (biomes.Count == 0 || !culture.AnyBiomeIds.Any(biomes.Contains)))
        {
            return false;
        }

        if (culture.SpeciesIds is { Count: > 0 } &&
            species.Count > 0 &&
            !culture.SpeciesIds.Any(species.Contains))
        {
            return false;
        }

        return true;
    }

    private static NameCultureDefinition PickWeightedCulture(IReadOnlyList<NameCultureDefinition> cultures, ref RngState rng)
    {
        var total = cultures.Sum(c => Math.Max(1, c.Weight));
        var (roll, nextRng) = rng.NextInt(0, Math.Max(0, total - 1));
        rng = nextRng;
        var cumulative = 0;
        foreach (var culture in cultures)
        {
            cumulative += Math.Max(1, culture.Weight);
            if (roll < cumulative)
            {
                return culture;
            }
        }

        return cultures[0];
    }

    private static NameTableDefinition? ResolveTable(
        NameGenerationContext context,
        NameGenerationRequest request,
        ref RngState rng)
    {
        if (!string.IsNullOrWhiteSpace(request.ExplicitNameTableId) &&
            context.Content.NameTables.TryGetValue(request.ExplicitNameTableId, out var explicitTable) &&
            explicitTable.Category == request.Category)
        {
            return explicitTable;
        }

        var categoryTables = context.Content.NameTables.Values
            .Where(t => t.Category == request.Category)
            .Where(t => t.Patterns is { Count: > 0 })
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .ToList();
        if (categoryTables.Count == 0)
        {
            return null;
        }

        var effectiveCultures = new HashSet<string>(context.CultureRoster, StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(request.DominantCultureId))
        {
            effectiveCultures.Add(request.DominantCultureId);
        }

        var dominant = request.DominantCultureId;
        var factionSet = new HashSet<string>(
            (request.FactionIds ?? Array.Empty<string>()).Where(id => !string.IsNullOrWhiteSpace(id)),
            StringComparer.OrdinalIgnoreCase);
        var regionIds = new[] { request.RegionId, request.RegionKey }
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        bool CultureMatches(NameTableDefinition t) =>
            t.CultureIds is null || t.CultureIds.Count == 0 || t.CultureIds.Any(effectiveCultures.Contains);

        bool IsCultureAgnostic(NameTableDefinition t) =>
            t.CultureIds is null || t.CultureIds.Count == 0;

        int CulturePriority(NameTableDefinition t)
        {
            if (t.CultureIds is null || t.CultureIds.Count == 0)
            {
                return 0;
            }

            if (!string.IsNullOrWhiteSpace(dominant) &&
                t.CultureIds.Contains(dominant, StringComparer.OrdinalIgnoreCase))
            {
                return 2;
            }

            return t.CultureIds.Any(effectiveCultures.Contains) ? 1 : -1;
        }

        bool SpeciesMatches(NameTableDefinition t) =>
            t.SpeciesIds is null || t.SpeciesIds.Count == 0 ||
            (!string.IsNullOrWhiteSpace(request.SpeciesId) &&
             t.SpeciesIds.Contains(request.SpeciesId, StringComparer.OrdinalIgnoreCase));

        bool FactionMatches(NameTableDefinition t) =>
            t.FactionIds is null || t.FactionIds.Count == 0 ||
            t.FactionIds.Any(factionSet.Contains);

        bool RegionMatches(NameTableDefinition t) =>
            t.RegionIds is null || t.RegionIds.Count == 0 ||
            t.RegionIds.Any(regionIds.Contains);

        int Specificity(NameTableDefinition t) =>
            (t.CultureIds is { Count: > 0 } ? 1 : 0) +
            (t.SpeciesIds is { Count: > 0 } ? 1 : 0) +
            (t.FactionIds is { Count: > 0 } ? 1 : 0) +
            (t.RegionIds is { Count: > 0 } ? 1 : 0);

        for (var stage = 1; stage <= 6; stage++)
        {
            List<NameTableDefinition> candidates = stage switch
            {
                1 => categoryTables.Where(t => CultureMatches(t) && SpeciesMatches(t) && FactionMatches(t) && RegionMatches(t)).ToList(),
                2 => categoryTables.Where(t => CultureMatches(t) && SpeciesMatches(t) && FactionMatches(t)).ToList(),
                3 => categoryTables.Where(t => CultureMatches(t) && SpeciesMatches(t)).ToList(),
                4 => categoryTables.Where(t => IsCultureAgnostic(t) && SpeciesMatches(t)).ToList(),
                5 => categoryTables.Where(IsCultureAgnostic).ToList(),
                _ => categoryTables,
            };
            if (candidates.Count == 0)
            {
                continue;
            }

            if (stage <= 3)
            {
                var maxCulturePriority = candidates.Max(CulturePriority);
                var topCulture = candidates.Where(t => CulturePriority(t) == maxCulturePriority).ToList();
                var maxSpecificity = topCulture.Max(Specificity);
                var topSpecificity = topCulture.Where(t => Specificity(t) == maxSpecificity).ToList();
                return PickWeightedTable(topSpecificity.Count > 0 ? topSpecificity : topCulture, ref rng);
            }

            if (stage == 4)
            {
                var maxSpecificity = candidates.Max(Specificity);
                var topSpecificity = candidates.Where(t => Specificity(t) == maxSpecificity).ToList();
                return PickWeightedTable(topSpecificity.Count > 0 ? topSpecificity : candidates, ref rng);
            }

            return PickWeightedTable(candidates, ref rng);
        }

        return null;
    }

    private static NameTableDefinition PickWeightedTable(IReadOnlyList<NameTableDefinition> tables, ref RngState rng)
    {
        var total = tables.Sum(t => Math.Max(1, t.Weight));
        var (roll, nextRng) = rng.NextInt(0, Math.Max(0, total - 1));
        rng = nextRng;
        var cumulative = 0;
        foreach (var table in tables)
        {
            cumulative += Math.Max(1, table.Weight);
            if (roll < cumulative)
            {
                return table;
            }
        }

        return tables[0];
    }

    private static NamePattern PickWeightedPattern(IReadOnlyList<NamePattern> patterns, ref RngState rng)
    {
        var total = patterns.Sum(p => Math.Max(1, p.Weight));
        var (roll, nextRng) = rng.NextInt(0, Math.Max(0, total - 1));
        rng = nextRng;
        var cumulative = 0;
        foreach (var pattern in patterns)
        {
            cumulative += Math.Max(1, pattern.Weight);
            if (roll < cumulative)
            {
                return pattern;
            }
        }

        return patterns[0];
    }

    private static string PickWeightedEntry(IReadOnlyList<WeightedNameEntry> entries, ref RngState rng)
    {
        var total = entries.Sum(e => Math.Max(1, e.Weight));
        var (roll, nextRng) = rng.NextInt(0, Math.Max(0, total - 1));
        rng = nextRng;
        var cumulative = 0;
        foreach (var entry in entries)
        {
            cumulative += Math.Max(1, entry.Weight);
            if (roll < cumulative)
            {
                return entry.Text;
            }
        }

        return entries[0].Text;
    }

    private static string ExpandPattern(string pattern, Dictionary<string, NamePool> poolsById, ref RngState rng)
    {
        var matches = PoolTokenRegex.Matches(pattern);
        if (matches.Count == 0)
        {
            return pattern;
        }

        var builder = new StringBuilder(pattern.Length + 16);
        var cursor = 0;
        foreach (Match match in matches)
        {
            builder.Append(pattern, cursor, match.Index - cursor);
            var poolId = match.Groups[1].Value;
            if (poolsById.TryGetValue(poolId, out var pool) && pool.Entries is { Count: > 0 })
            {
                builder.Append(PickWeightedEntry(pool.Entries, ref rng));
            }
            else
            {
                builder.Append(match.Value);
            }

            cursor = match.Index + match.Length;
        }

        builder.Append(pattern, cursor, pattern.Length - cursor);
        return builder.ToString();
    }

    private static string ApplyFormatting(string candidate, NameUniquenessPolicy policy)
    {
        var normalized = NormalizeWhitespace(candidate);
        return policy.TitleCase ? TitleCaseName(normalized) : normalized;
    }

    private static string NormalizeWhitespace(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string TitleCaseName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            if (words[i].Length > 0)
            {
                words[i] = char.ToUpperInvariant(words[i][0]) + words[i][1..];
            }
        }

        return string.Join(' ', words);
    }

    private static bool IsCandidateAcceptable(string candidate, NamePattern pattern, NameUniquenessPolicy policy)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        if (pattern.MinLength is { } minLength && candidate.Length < minLength)
        {
            return false;
        }

        if (pattern.MaxLength is { } maxLength && candidate.Length > maxLength)
        {
            return false;
        }

        return !IsForbidden(candidate, policy);
    }

    private static bool IsForbidden(string candidate, NameUniquenessPolicy policy)
    {
        if (policy.ForbiddenNames is null || policy.ForbiddenNames.Count == 0)
        {
            return false;
        }

        var normalized = NormalizeWhitespace(candidate);
        foreach (var forbidden in policy.ForbiddenNames)
        {
            if (string.Equals(normalized, NormalizeWhitespace(forbidden), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUnique(
        NameGenerationContext context,
        NameGenerationRequest request,
        NameUniquenessPolicy policy,
        string categoryKey,
        string candidate)
    {
        var normalized = NormalizeWhitespace(candidate);
        switch (policy.Scope)
        {
            case NameUniquenessScope.None:
                return true;
            case NameUniquenessScope.Region:
                return !context.Registry.IsUsed(GetRegionScopeKey(request.RegionKey, categoryKey), normalized);
            case NameUniquenessScope.Campaign:
                return !context.Registry.IsUsed(GetCampaignScopeKey(categoryKey), normalized);
            case NameUniquenessScope.Global:
                return !context.Registry.IsUsed(GetGlobalScopeKey(), normalized) &&
                       !context.Registry.IsUsed(GetCampaignScopeKey(categoryKey), normalized);
            default:
                return true;
        }
    }

    private static void RecordUniqueUsage(
        NameGenerationContext context,
        NameGenerationRequest request,
        NameUniquenessPolicy policy,
        string categoryKey,
        string candidate)
    {
        var normalized = NormalizeWhitespace(candidate);
        switch (policy.Scope)
        {
            case NameUniquenessScope.Region:
                context.Registry.MarkUsed(GetRegionScopeKey(request.RegionKey, categoryKey), normalized);
                break;
            case NameUniquenessScope.Campaign:
                context.Registry.MarkUsed(GetCampaignScopeKey(categoryKey), normalized);
                break;
            case NameUniquenessScope.Global:
                context.Registry.MarkUsed(GetGlobalScopeKey(), normalized);
                context.Registry.MarkUsed(GetCampaignScopeKey(categoryKey), normalized);
                break;
        }
    }

    private static string GetRegionScopeKey(string? regionKey, string categoryKey)
    {
        var key = string.IsNullOrWhiteSpace(regionKey) ? "world" : regionKey.Trim();
        return $"region:{key}:{categoryKey}";
    }

    private static string GetCampaignScopeKey(string categoryKey) => $"campaign:{categoryKey}";

    private static string GetGlobalScopeKey() => "campaign:*";

    private static string RecordFallbackName(NameGenerationContext context, string assignmentKey, NameGenerationRequest request)
    {
        var fallback = NormalizeWhitespace(request.FallbackName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(fallback))
        {
            fallback = "Unnamed";
        }

        context.Registry.RecordAssignment(assignmentKey, fallback);
        return fallback;
    }
}

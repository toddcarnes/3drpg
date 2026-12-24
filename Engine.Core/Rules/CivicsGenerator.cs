// <copyright file="CivicsGenerator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using System.Text;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure deterministic procedural civic generator producing world-level local factions and
/// per-settlement jurisdictions and economy policies from archetype content and <see cref="RngState"/>.
/// </summary>
public static class CivicsGenerator
{
    /// <summary>Canonical scope key for world-level generated factions.</summary>
    public const string WorldFactionsScope = "world/civics/factions";

    private static readonly FactionCategory[] AuthorityCategories =
    {
        FactionCategory.Militia,
        FactionCategory.Town,
        FactionCategory.City,
        FactionCategory.Region,
    };

    /// <summary>Generates the world-level generated faction roster from a world seed, overland map, and archetype content.</summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="map">Generated overland map providing size options, theme, and biome context.</param>
    /// <param name="content">Composed game content containing faction archetypes and name tables.</param>
    /// <returns>Deterministic generated world civic roster.</returns>
    public static WorldCivics GenerateWorldCivics(ulong worldSeed, OverlandMap map, GameContent content)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);

        var options = (map.Options ?? WorldGenerationOptions.Default).Normalize();
        var targetCount = options.GetEffectiveFactionCount();
        var themeId = map.PrimaryThemeId;
        if (content.FactionArchetypes.Count == 0)
        {
            return new WorldCivics(worldSeed, themeId, 0, Array.Empty<GeneratedFaction>());
        }

        var themeTags = content.WorldgenThemes.TryGetValue(themeId, out var theme) && theme.ThemeTags is not null
            ? new HashSet<string>(theme.ThemeTags, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var biomeIds = new HashSet<string>(
            map.Tiles.Where(t => !t.IsWater).Select(t => t.BiomeId),
            StringComparer.OrdinalIgnoreCase);
        var rng = SeedDerivation.DeriveRng(worldSeed, WorldFactionsScope);

        var eligible = content.FactionArchetypes.Values
            .Where(a => a.Weight > 0 && IsFactionEligibleForWorld(a, themeTags, biomeIds))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        if (eligible.Count == 0)
        {
            eligible = content.FactionArchetypes.Values
                .Where(a => a.Weight > 0)
                .OrderBy(a => a.Id, StringComparer.Ordinal)
                .ToList();
        }

        if (eligible.Count == 0)
        {
            return new WorldCivics(worldSeed, themeId, 0, Array.Empty<GeneratedFaction>());
        }

        var eligibleById = eligible.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
        var selected = SelectFactionArchetypes(eligible, eligibleById, targetCount, ref rng, worldSeed);

        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in content.Factions.Values)
        {
            usedNames.Add(existing.Name);
        }

        var generated = new List<GeneratedFaction>(selected.Count);
        var idCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var archetype in selected)
        {
            idCounts[archetype.Id] = idCounts.GetValueOrDefault(archetype.Id) + 1;
            var suffix = idCounts[archetype.Id] > 1 ? $"-{idCounts[archetype.Id]}" : string.Empty;
            var factionId = $"civic-faction-{archetype.Id}{suffix}";
            var name = GenerateName(content, archetype.NameTableId, "frontier-faction-names", archetype.Name, ref rng, usedNames);
            var tags = new List<string> { "procedural", $"archetype-{archetype.Id}", $"alignment-{Slugify(archetype.Alignment)}" };
            if (archetype.Tags is not null)
            {
                tags.AddRange(archetype.Tags);
            }

            var definition = new FactionDefinition(
                Id: factionId,
                Name: name,
                Description: archetype.Description,
                Category: archetype.Category,
                ReputationScale: CloneReputationScale(archetype.ReputationScale),
                Tags: tags.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                Version: 1);
            generated.Add(new GeneratedFaction(archetype.Id, archetype.Alignment, definition));
        }

        var relationEdges = BuildRelations(generated, content, ref rng);
        var finalFactions = new List<GeneratedFaction>(generated.Count);
        for (var i = 0; i < generated.Count; i++)
        {
            var current = generated[i];
            var updatedDefinition = current.Definition with
            {
                Relations = relationEdges.TryGetValue(current.Definition.Id, out var edges)
                    ? edges
                    : Array.Empty<FactionRelationDefinition>(),
            };
            finalFactions.Add(current with { Definition = updatedDefinition });
        }

        return new WorldCivics(worldSeed, themeId, finalFactions.Count, finalFactions);
    }

    /// <summary>Generates a settlement's controlling faction, jurisdiction, and economy policy deterministically from the world civics and site metadata.</summary>
    /// <param name="world">World-level generated civic roster.</param>
    /// <param name="site">Settlement overland site.</param>
    /// <param name="content">Composed game content containing archetypes, crimes, monsters, and policies.</param>
    /// <param name="isStartingSite">Whether this is the party's starting settlement (guarantees a civic authority controller).</param>
    /// <returns>Deterministic settlement civics artifact.</returns>
    public static SettlementCivics GenerateSettlementCivics(
        WorldCivics world,
        OverlandSite site,
        GameContent content,
        bool isStartingSite = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(content);

        if (world.Factions.Count == 0)
        {
            throw new InvalidOperationException("Cannot generate settlement civics without a generated faction roster.");
        }

        var tier = Math.Clamp(site.SettlementTier > 0 ? site.SettlementTier : 1, 1, 3);
        var civicsRng = SeedDerivation.DeriveRng(world.WorldSeed, SeedDerivation.SiteScope(site.SiteId, "civics"));
        var controlling = SelectControllingFaction(world, content, site, tier, isStartingSite, ref civicsRng);
        var controllingArch = content.FactionArchetypes.TryGetValue(controlling.ArchetypeId, out var ca)
            ? ca
            : content.FactionArchetypes.Values
                .OrderBy(a => a.Id, StringComparer.Ordinal)
                .FirstOrDefault(a => string.Equals(a.Id, controlling.ArchetypeId, StringComparison.OrdinalIgnoreCase));

        var jurisdictionArch = SelectJurisdictionArchetype(world, content, site, tier, controlling, ref civicsRng);
        var jurisdiction = BuildJurisdiction(world, site, tier, controlling, jurisdictionArch, content);

        var economyRng = SeedDerivation.DeriveRng(world.WorldSeed, SeedDerivation.SiteScope(site.SiteId, "economy"));
        var economyArch = SelectEconomyArchetype(world, content, site, tier, controlling, jurisdictionArch, ref economyRng);
        var economyPolicy = BuildEconomyPolicy(site, controlling, economyArch, content);

        return new SettlementCivics(
            SiteId: site.SiteId,
            SettlementName: site.Name,
            SettlementTier: tier,
            ControllingFactionId: controlling.Id,
            ControllingFactionArchetypeId: controlling.ArchetypeId,
            JurisdictionArchetypeId: jurisdictionArch.Id,
            EconomyArchetypeId: economyArch.Id,
            Jurisdiction: jurisdiction,
            EconomyPolicy: economyPolicy);
    }

    private static bool IsFactionEligibleForWorld(
        FactionArchetypeDefinition archetype,
        HashSet<string> themeTags,
        HashSet<string> worldBiomes)
    {
        if (archetype.ThemeTags is { Count: > 0 } &&
            (themeTags.Count == 0 || !archetype.ThemeTags.Any(themeTags.Contains)))
        {
            return false;
        }

        if (archetype.AnyBiomeIds is { Count: > 0 } &&
            !archetype.AnyBiomeIds.Any(worldBiomes.Contains))
        {
            return false;
        }

        return true;
    }

    private static List<FactionArchetypeDefinition> SelectFactionArchetypes(
        List<FactionArchetypeDefinition> eligible,
        Dictionary<string, FactionArchetypeDefinition> eligibleById,
        int targetCount,
        ref RngState rng,
        ulong worldSeed)
    {
        var selected = new List<FactionArchetypeDefinition>(targetCount);
        var selectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var authorityCandidates = eligible.Where(a => IsAuthority(a.Category)).ToList();
        if (selected.Count < targetCount && authorityCandidates.Count > 0)
        {
            var first = PickWeighted(authorityCandidates, selected, a => Math.Max(1, a.Weight), ref rng);
            AddWithRequirements(first, selected, selectedIds, eligibleById, targetCount);
        }

        var guard = 0;
        while (selected.Count < targetCount && guard++ < 256)
        {
            var candidates = eligible
                .Where(a => !selectedIds.Contains(a.Id))
                .Where(a => CanSelect(a, selected, eligibleById))
                .ToList();
            if (candidates.Count == 0)
            {
                break;
            }

            FactionArchetypeDefinition picked;
            if (selected.Count == 0 && authorityCandidates.Count > 0)
            {
                var authorityOnly = candidates.Where(a => IsAuthority(a.Category)).ToList();
                picked = authorityOnly.Count > 0
                    ? PickWeighted(authorityOnly, selected, a => Math.Max(1, a.Weight), ref rng)
                    : PickWeighted(candidates, selected, a => EffectiveFactionWeight(a, selected), ref rng);
            }
            else
            {
                picked = PickWeighted(candidates, selected, a => EffectiveFactionWeight(a, selected), ref rng);
            }

            AddWithRequirements(picked, selected, selectedIds, eligibleById, targetCount);
        }

        // If the pool is smaller than target count, allow deterministic duplicate instantiations.
        guard = 0;
        while (selected.Count < targetCount && guard++ < 64)
        {
            var candidates = eligible
                .Where(a => CanSelect(a, selected, eligibleById, allowDuplicate: true))
                .ToList();
            if (candidates.Count == 0)
            {
                candidates = eligible;
            }

            var picked = PickWeighted(candidates, selected, a => EffectiveFactionWeight(a, selected), ref rng);
            selected.Add(picked);
        }

        // Guarantee opposition variety: if every pick is an authority and a non-authority exists, swap the last pick.
        if (selected.Count >= 2 && selected.All(a => IsAuthority(a.Category)))
        {
            var nonAuthority = eligible
                .Where(a => !IsAuthority(a.Category))
                .Where(a => CanSelect(a, selected.SkipLast(1).ToList(), eligibleById))
                .ToList();
            if (nonAuthority.Count > 0)
            {
                var replacement = PickWeighted(nonAuthority, selected, a => Math.Max(1, a.Weight), ref rng);
                selected[^1] = replacement;
            }
        }

        return selected;
    }

    private static void AddWithRequirements(
        FactionArchetypeDefinition picked,
        List<FactionArchetypeDefinition> selected,
        HashSet<string> selectedIds,
        Dictionary<string, FactionArchetypeDefinition> eligibleById,
        int targetCount)
    {
        if (selected.Count >= targetCount || !selectedIds.Add(picked.Id))
        {
            return;
        }

        selected.Add(picked);
        if (picked.RequiredArchetypeIds is not null)
        {
            foreach (var requiredId in picked.RequiredArchetypeIds)
            {
                if (selected.Count >= targetCount)
                {
                    break;
                }

                if (eligibleById.TryGetValue(requiredId, out var required) &&
                    !selectedIds.Contains(required.Id) &&
                    CanSelect(required, selected, eligibleById))
                {
                    selectedIds.Add(required.Id);
                    selected.Add(required);
                }
            }
        }
    }

    private static bool CanSelect(
        FactionArchetypeDefinition candidate,
        List<FactionArchetypeDefinition> selected,
        Dictionary<string, FactionArchetypeDefinition> eligibleById,
        bool allowDuplicate = false)
    {
        if (!allowDuplicate && selected.Any(a => string.Equals(a.Id, candidate.Id, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        foreach (var existing in selected)
        {
            if (candidate.ExcludedArchetypeIds is not null &&
                candidate.ExcludedArchetypeIds.Any(id => string.Equals(id, existing.Id, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            if (existing.ExcludedArchetypeIds is not null &&
                existing.ExcludedArchetypeIds.Any(id => string.Equals(id, candidate.Id, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
        }

        if (candidate.RequiredArchetypeIds is not null)
        {
            foreach (var requiredId in candidate.RequiredArchetypeIds)
            {
                if (!eligibleById.ContainsKey(requiredId))
                {
                    return false;
                }

                if (!allowDuplicate && selected.Any(a => (a.ExcludedArchetypeIds ?? Array.Empty<string>())
                    .Any(id => string.Equals(id, requiredId, StringComparison.OrdinalIgnoreCase))))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static double EffectiveFactionWeight(FactionArchetypeDefinition candidate, List<FactionArchetypeDefinition> selected)
    {
        var weight = Math.Max(1.0, candidate.Weight);
        if (selected.Any(a => a.Category == candidate.Category))
        {
            weight *= 0.35;
        }

        return Math.Max(0.01, weight);
    }

    private static FactionArchetypeDefinition PickWeighted(
        List<FactionArchetypeDefinition> candidates,
        List<FactionArchetypeDefinition> selected,
        Func<FactionArchetypeDefinition, double> weightSelector,
        ref RngState rng)
    {
        var weights = candidates.Select(c => Math.Max(0.01, weightSelector(c))).ToArray();
        var total = weights.Sum();
        var roll = total >= int.MaxValue
            ? (rng.NextInt(0, int.MaxValue - 1).Value / (double)int.MaxValue) * total
            : NextBoundedRoll(ref rng, total);
        var cumulative = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            cumulative += weights[i];
            if (roll < cumulative)
            {
                return candidates[i];
            }
        }

        return candidates[^1];
    }

    private static double NextBoundedRoll(ref RngState rng, double maxExclusive)
    {
        var scaled = (int)Math.Clamp(Math.Ceiling(maxExclusive), 1, int.MaxValue);
        var (value, next) = rng.NextInt(0, scaled - 1);
        rng = next;
        return value;
    }

    private static Dictionary<string, List<FactionRelationDefinition>> BuildRelations(
        List<GeneratedFaction> factions,
        GameContent content,
        ref RngState rng)
    {
        var result = new Dictionary<string, List<FactionRelationDefinition>>(StringComparer.OrdinalIgnoreCase);
        foreach (var faction in factions)
        {
            result[faction.Id] = new List<FactionRelationDefinition>();
        }

        var anyNonNeutral = false;
        var pairs = new List<(int A, int B, FactionRelationType Type, double Coefficient)>();
        for (var i = 0; i < factions.Count; i++)
        {
            for (var j = i + 1; j < factions.Count; j++)
            {
                var a = factions[i];
                var b = factions[j];
                var archA = ResolveArchetype(content, a.ArchetypeId);
                var archB = ResolveArchetype(content, b.ArchetypeId);
                var relationType = PickRelationType(archA, archB, ref rng);
                if (relationType != FactionRelationType.Neutral)
                {
                    anyNonNeutral = true;
                }

                var baseCoeff = RelationCoefficient(relationType);
                var jitterRoll = rng.NextInt(-5, 5);
                rng = jitterRoll.Next;
                var coeff = Math.Clamp(Math.Round(baseCoeff + (jitterRoll.Value * 0.01), 2), -0.95, 0.95);
                pairs.Add((i, j, relationType, coeff));
            }
        }

        if (!anyNonNeutral && pairs.Count > 0)
        {
            var first = pairs[0];
            pairs[0] = (first.A, first.B, FactionRelationType.Unfriendly, -0.25);
        }

        foreach (var (a, b, type, coeff) in pairs)
        {
            var fa = factions[a];
            var fb = factions[b];
            result[fa.Id].Add(new FactionRelationDefinition(
                TargetFactionId: fb.Id,
                RelationType: type,
                PropagationCoefficient: coeff,
                Symmetric: true,
                MaxPropagationDepth: 1,
                PropagationFilter: FactionPropagationFilter.All));
            result[fb.Id].Add(new FactionRelationDefinition(
                TargetFactionId: fa.Id,
                RelationType: type,
                PropagationCoefficient: coeff,
                Symmetric: true,
                MaxPropagationDepth: 1,
                PropagationFilter: FactionPropagationFilter.All));
        }

        return result;
    }

    private static FactionArchetypeDefinition? ResolveArchetype(GameContent content, string archetypeId)
        => content.FactionArchetypes.TryGetValue(archetypeId, out var archetype) ? archetype : null;

    private static FactionRelationType PickRelationType(
        FactionArchetypeDefinition? a,
        FactionArchetypeDefinition? b,
        ref RngState rng)
    {
        var weights = new Dictionary<FactionRelationType, double>();
        AddPreferenceWeights(weights, a?.RelationPreferences, b);
        AddPreferenceWeights(weights, b?.RelationPreferences, a);
        if (weights.Count == 0)
        {
            var defaultStance = DefaultRelationStance(a?.Category, b?.Category);
            weights[defaultStance] = 70;
            weights[FactionRelationType.Neutral] = 15;
            var neighbor = defaultStance switch
            {
                FactionRelationType.Ally => FactionRelationType.Friendly,
                FactionRelationType.Friendly => FactionRelationType.Neutral,
                FactionRelationType.Neutral => FactionRelationType.Friendly,
                FactionRelationType.Unfriendly => FactionRelationType.Rival,
                FactionRelationType.Hostile => FactionRelationType.Rival,
                FactionRelationType.Rival => FactionRelationType.Hostile,
                FactionRelationType.AtWar => FactionRelationType.Hostile,
                _ => FactionRelationType.Neutral,
            };
            weights[neighbor] = weights.GetValueOrDefault(neighbor) + 15;
        }

        var total = weights.Values.Sum();
        var roll = NextBoundedRoll(ref rng, total);
        var cumulative = 0.0;
        foreach (var kvp in weights.OrderBy(w => w.Key))
        {
            cumulative += kvp.Value;
            if (roll < cumulative)
            {
                return kvp.Key;
            }
        }

        return weights.Keys.First();
    }

    private static void AddPreferenceWeights(
        Dictionary<FactionRelationType, double> weights,
        IReadOnlyList<FactionRelationPreference>? preferences,
        FactionArchetypeDefinition? target)
    {
        if (preferences is null || target is null)
        {
            return;
        }

        foreach (var pref in preferences)
        {
            var matchesCategory = pref.TargetCategory is null || pref.TargetCategory == target.Category;
            var matchesArchetype = string.IsNullOrWhiteSpace(pref.TargetArchetypeId) ||
                string.Equals(pref.TargetArchetypeId, target.Id, StringComparison.OrdinalIgnoreCase);
            if (matchesCategory && matchesArchetype)
            {
                weights[pref.RelationType] = weights.GetValueOrDefault(pref.RelationType) + Math.Max(1, pref.Weight);
            }
        }
    }

    private static FactionRelationType DefaultRelationStance(FactionCategory? a, FactionCategory? b)
    {
        if (a is null || b is null)
        {
            return FactionRelationType.Neutral;
        }

        if (a == b)
        {
            return a is FactionCategory.Guild or FactionCategory.Order or FactionCategory.MerchantLeague
                ? FactionRelationType.Neutral
                : FactionRelationType.Neutral;
        }

        var left = a.Value;
        var right = b.Value;
        if (IsAuthority(left) && IsAuthority(right))
        {
            return FactionRelationType.Friendly;
        }

        if ((IsOutlaw(left) && IsAuthority(right)) || (IsAuthority(left) && IsOutlaw(right)))
        {
            return FactionRelationType.Hostile;
        }

        if ((left == FactionCategory.Cult && IsAuthority(right)) || (right == FactionCategory.Cult && IsAuthority(left)))
        {
            return FactionRelationType.Rival;
        }

        if (IsGuildLike(left) && IsGuildLike(right))
        {
            return FactionRelationType.Friendly;
        }

        if (left == FactionCategory.Cult && right == FactionCategory.Cult)
        {
            return FactionRelationType.Rival;
        }

        if ((IsGuildLike(left) && IsAuthority(right)) || (IsAuthority(left) && IsGuildLike(right)))
        {
            return FactionRelationType.Friendly;
        }

        if ((left == FactionCategory.Tribe && IsAuthority(right)) || (IsAuthority(left) && right == FactionCategory.Tribe))
        {
            return FactionRelationType.Unfriendly;
        }

        if (IsOutlaw(left) || IsOutlaw(right))
        {
            return FactionRelationType.Unfriendly;
        }

        return FactionRelationType.Neutral;
    }

    private static double RelationCoefficient(FactionRelationType relationType) => relationType switch
    {
        FactionRelationType.Ally => 0.50,
        FactionRelationType.Friendly => 0.25,
        FactionRelationType.Neutral => 0.0,
        FactionRelationType.Unfriendly => -0.25,
        FactionRelationType.Rival => -0.40,
        FactionRelationType.Hostile => -0.50,
        FactionRelationType.AtWar => -0.75,
        _ => 0.0,
    };

    private static GeneratedFaction SelectControllingFaction(
        WorldCivics world,
        GameContent content,
        OverlandSite site,
        int tier,
        bool isStartingSite,
        ref RngState rng)
    {
        var candidates = world.Factions
            .Select(f => (Faction: f, Arch: ResolveArchetype(content, f.ArchetypeId)))
            .Where(x => x.Arch is not null)
            .Where(x => x.Arch!.EligibleSettlementTiers is null || x.Arch.EligibleSettlementTiers.Contains(tier))
            .ToList();
        if (candidates.Count == 0)
        {
            candidates = world.Factions.Select(f => (f, ResolveArchetype(content, f.ArchetypeId))).Where(x => x.Item2 is not null).ToList();
        }

        if (isStartingSite)
        {
            var authority = candidates.Where(x => IsAuthority(x.Item2!.Category)).ToList();
            if (authority.Count > 0)
            {
                candidates = authority;
            }
            else
            {
                var civic = candidates.Where(x => IsGuildLike(x.Item2!.Category)).ToList();
                if (civic.Count > 0)
                {
                    candidates = civic;
                }
            }
        }

        if (tier >= 3)
        {
            var civilTier3 = candidates.Where(x => IsAuthority(x.Item2!.Category) || IsGuildLike(x.Item2!.Category)).ToList();
            if (civilTier3.Count > 0)
            {
                candidates = civilTier3;
            }
        }

        var weights = candidates.Select(x => ControllerWeight(x.Item2!, tier, isStartingSite)).ToArray();
        var total = weights.Sum();
        var roll = NextBoundedRoll(ref rng, Math.Max(0.01, total));
        var cumulative = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            cumulative += weights[i];
            if (roll < cumulative)
            {
                return candidates[i].Item1;
            }
        }

        return candidates[^1].Item1;
    }

    private static double ControllerWeight(FactionArchetypeDefinition archetype, int tier, bool isStartingSite)
    {
        var weight = Math.Max(1.0, archetype.Weight);
        if (IsAuthority(archetype.Category))
        {
            weight *= tier switch { 1 => 1.5, 2 => 3.0, _ => 5.0 };
        }
        else if (IsGuildLike(archetype.Category))
        {
            weight *= tier switch { 1 => 1.2, 2 => 1.5, _ => 1.5 };
        }
        else if (IsOutlaw(archetype.Category))
        {
            weight *= tier switch { 1 => 0.8, 2 => 0.3, _ => 0.05 };
        }
        else if (archetype.Category == FactionCategory.Cult)
        {
            weight *= tier switch { 1 => 0.7, 2 => 0.25, _ => 0.05 };
        }
        else if (archetype.Category == FactionCategory.Tribe)
        {
            weight *= tier switch { 1 => 1.0, 2 => 0.6, _ => 0.15 };
        }

        if (isStartingSite && IsAuthority(archetype.Category))
        {
            weight *= 2.0;
        }

        return Math.Max(0.01, weight);
    }

    private static JurisdictionArchetypeDefinition SelectJurisdictionArchetype(
        WorldCivics world,
        GameContent content,
        OverlandSite site,
        int tier,
        GeneratedFaction controlling,
        ref RngState rng)
    {
        var candidates = content.JurisdictionArchetypes.Values
            .Where(a => a.Weight > 0)
            .Where(a => MatchesTheme(a.ThemeTags, a.Id, content, site.ThemeId))
            .Where(a => MatchesBiome(a.AnyBiomeIds, site.BiomeId))
            .Where(a => a.EligibleSettlementTiers is null || a.EligibleSettlementTiers.Contains(tier))
            .Where(a => MatchesFactionEligibility(a.EligibleFactionCategories, a.ExcludedFactionCategories, a.EligibleFactionTags, a.EligibleFactionArchetypeIds, a.ExcludedFactionArchetypeIds, controlling))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            var fallback = content.JurisdictionArchetypes.Values
                .OrderByDescending(a => a.IsFallback)
                .ThenBy(a => a.Id, StringComparer.Ordinal)
                .First();
            return fallback;
        }

        var weights = candidates.Select(a => Math.Max(0.01, a.Weight * JurisdictionAffinityMultiplier(a.Affinities, controlling, content))).ToArray();
        var total = weights.Sum();
        var roll = NextBoundedRoll(ref rng, total);
        var cumulative = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            cumulative += weights[i];
            if (roll < cumulative)
            {
                return candidates[i];
            }
        }

        return candidates[^1];
    }

    private static EconomyArchetypeDefinition SelectEconomyArchetype(
        WorldCivics world,
        GameContent content,
        OverlandSite site,
        int tier,
        GeneratedFaction controlling,
        JurisdictionArchetypeDefinition jurisdiction,
        ref RngState rng)
    {
        var candidates = content.EconomyArchetypes.Values
            .Where(a => a.Weight > 0)
            .Where(a => MatchesTheme(a.ThemeTags, a.Id, content, site.ThemeId))
            .Where(a => MatchesBiome(a.AnyBiomeIds, site.BiomeId))
            .Where(a => a.EligibleSettlementTiers is null || a.EligibleSettlementTiers.Contains(tier))
            .Where(a => MatchesFactionEligibility(a.EligibleFactionCategories, a.ExcludedFactionCategories, a.EligibleFactionTags, null, null, controlling))
            .Where(a => a.EligibleJurisdictionArchetypeIds is null ||
                a.EligibleJurisdictionArchetypeIds.Count == 0 ||
                a.EligibleJurisdictionArchetypeIds.Contains(jurisdiction.Id, StringComparer.OrdinalIgnoreCase))
            .Where(a => a.ExcludedJurisdictionArchetypeIds is null ||
                !a.ExcludedJurisdictionArchetypeIds.Contains(jurisdiction.Id, StringComparer.OrdinalIgnoreCase))
            .Where(a => a.EligibleJurisdictionTags is null ||
                a.EligibleJurisdictionTags.Count == 0 ||
                (jurisdiction.Tags is not null && a.EligibleJurisdictionTags.Any(t => jurisdiction.Tags.Contains(t, StringComparer.OrdinalIgnoreCase))))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            return content.EconomyArchetypes.Values
                .OrderByDescending(a => a.IsFallback)
                .ThenBy(a => a.Id, StringComparer.Ordinal)
                .First();
        }

        var weights = candidates.Select(a => Math.Max(0.01, a.Weight * EconomyAffinityMultiplier(a.Affinities, controlling, jurisdiction))).ToArray();
        var total = weights.Sum();
        var roll = NextBoundedRoll(ref rng, total);
        var cumulative = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            cumulative += weights[i];
            if (roll < cumulative)
            {
                return candidates[i];
            }
        }

        return candidates[^1];
    }

    private static JurisdictionDefinition BuildJurisdiction(
        WorldCivics world,
        OverlandSite site,
        int tier,
        GeneratedFaction controlling,
        JurisdictionArchetypeDefinition archetype,
        GameContent content)
    {
        var namePattern = string.IsNullOrWhiteSpace(archetype.NamePattern) ? "{settlement} {name}" : archetype.NamePattern;
        var name = namePattern
            .Replace("{settlement}", site.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{name}", archetype.Name, StringComparison.OrdinalIgnoreCase)
            .Trim();
        var scope = tier switch
        {
            1 => JurisdictionScope.Outpost,
            2 => JurisdictionScope.Settlement,
            _ => JurisdictionScope.Town,
        };

        var legalCode = new List<JurisdictionLawEntryDefinition>();
        foreach (var crime in content.Crimes.Values.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            var rule = MatchCrimePolicy(archetype.LawPolicy, crime);
            var status = rule?.LegalStatus ?? archetype.DefaultLegalStatus;
            var bountyMult = rule?.BountyMultiplier ?? archetype.BountyMultiplier;
            var heatMult = rule?.HeatMultiplier ?? archetype.HeatMultiplier;
            var jailMult = rule?.JailHoursMultiplier ?? archetype.JailHoursMultiplier;
            var permitted = status == LawEnforcementStatus.Permitted;
            var bounty = permitted ? 0 : Math.Max(0, (int)Math.Round(crime.BaseBountyCopper * bountyMult, MidpointRounding.AwayFromZero));
            var heat = permitted ? 0 : Math.Max(0, (int)Math.Round(crime.BaseHeat * heatMult, MidpointRounding.AwayFromZero));
            var jail = permitted ? 0 : Math.Max(0, (int)Math.Round(crime.BaseJailHours * jailMult, MidpointRounding.AwayFromZero));
            legalCode.Add(new JurisdictionLawEntryDefinition(
                CrimeId: crime.Id,
                LegalStatus: status,
                BountyOverrideCopper: bounty,
                HeatOverride: heat,
                JailHoursOverride: jail,
                AllowBail: rule?.AllowBail ?? archetype.DefaultAllowBail,
                BailMultiplier: rule?.BailMultiplier ?? archetype.DefaultBailMultiplier,
                RequiresTrial: rule?.RequiresTrial ?? archetype.DefaultRequiresTrial));
        }

        var authorities = new List<AuthorityGuardTemplateDefinition>();
        if (archetype.Authorities is not null)
        {
            foreach (var template in archetype.Authorities)
            {
                var monsterId = ResolveMonsterId(template, content);
                authorities.Add(new AuthorityGuardTemplateDefinition(
                    Id: $"{site.SiteId}-{template.Id}",
                    Name: template.Name,
                    Role: template.Role,
                    MonsterTemplateId: monsterId,
                    PatrolSceneIds: new[] { $"scene-{site.SiteId}" },
                    PreferNonlethalCapture: template.PreferNonlethalCapture,
                    Corruptible: template.Corruptible,
                    BribeDc: template.BribeDc,
                    AlertEscalationMinutes: template.AlertEscalationMinutes,
                    BackupCount: template.BackupCount + Math.Max(0, tier - 1)));
            }
        }

        var contrabandRules = archetype.ContrabandRules?
            .Select(r => r with { Id = $"{site.SiteId}-{r.Id}" })
            .ToArray();

        var tags = new List<string> { "procedural", $"archetype-{archetype.Id}" };
        if (archetype.Tags is not null)
        {
            tags.AddRange(archetype.Tags);
        }

        return new JurisdictionDefinition(
            Id: $"civic-jurisdiction-{site.SiteId}",
            Name: name,
            Description: archetype.Description,
            Scope: scope,
            ControllingFactionId: controlling.Id,
            WantedScale: archetype.WantedScale,
            DecayPolicy: archetype.DecayPolicy,
            LegalCode: legalCode,
            WitnessRules: archetype.WitnessRules,
            TrialProcedure: archetype.TrialProcedure,
            SceneIds: new[] { $"scene-{site.SiteId}" },
            Authorities: authorities,
            ContrabandRules: contrabandRules,
            Tags: tags.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            Version: 1);
    }

    private static CrimePolicyRule? MatchCrimePolicy(IReadOnlyList<CrimePolicyRule>? rules, CrimeDefinition crime)
    {
        if (rules is null || rules.Count == 0)
        {
            return null;
        }

        CrimePolicyRule? best = null;
        var bestScore = -1;
        foreach (var rule in rules)
        {
            if (rule.Category is not null && rule.Category != crime.Category)
            {
                continue;
            }

            if (rule.Severity is not null && rule.Severity != crime.Severity)
            {
                continue;
            }

            var score = (rule.Category is not null ? 2 : 0) + (rule.Severity is not null ? 2 : 0);
            if (score > bestScore)
            {
                best = rule;
                bestScore = score;
            }
        }

        return best;
    }

    private static string? ResolveMonsterId(JurisdictionAuthorityTemplate template, GameContent content)
    {
        if (!string.IsNullOrWhiteSpace(template.MonsterTemplateId) && content.Monsters.ContainsKey(template.MonsterTemplateId))
        {
            return template.MonsterTemplateId;
        }

        if (template.FallbackMonsterTemplateIds is not null)
        {
            foreach (var candidate in template.FallbackMonsterTemplateIds)
            {
                if (!string.IsNullOrWhiteSpace(candidate) && content.Monsters.ContainsKey(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static EconomyPolicyDefinition BuildEconomyPolicy(
        OverlandSite site,
        GeneratedFaction controlling,
        EconomyArchetypeDefinition archetype,
        GameContent content)
    {
        EconomyPolicyDefinition? basePolicy = null;
        if (!string.IsNullOrWhiteSpace(archetype.BasePolicyId))
        {
            content.EconomyPolicies.TryGetValue(archetype.BasePolicyId, out basePolicy);
        }

        basePolicy ??= content.EconomyPolicies.Values
            .OrderByDescending(p => p.IsDefault)
            .ThenBy(p => p.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        var baseSettings = basePolicy?.Settings ?? new EconomySettingsDefinition();
        var delta = archetype.Settings ?? new EconomySettingsDelta();
        var minMul = Math.Clamp(delta.MinPriceMultiplier ?? baseSettings.MinPriceMultiplier, 0.05, 10.0);
        var maxMul = Math.Clamp(delta.MaxPriceMultiplier ?? baseSettings.MaxPriceMultiplier, 0.05, 10.0);
        if (maxMul < minMul)
        {
            maxMul = minMul;
        }

        var settings = new EconomySettingsDefinition(
            HagglingEnabled: delta.HagglingEnabled ?? baseSettings.HagglingEnabled,
            FiniteMerchantWealth: delta.FiniteMerchantWealth ?? baseSettings.FiniteMerchantWealth,
            DefaultBuyPriceMultiplier: Math.Clamp(delta.BuyPriceMultiplier ?? baseSettings.DefaultBuyPriceMultiplier, 0.1, 10.0),
            DefaultEquipmentSellFraction: Math.Clamp(delta.EquipmentSellFraction ?? baseSettings.DefaultEquipmentSellFraction, 0.0, 2.0),
            DefaultValuablesSellFraction: Math.Clamp(delta.ValuablesSellFraction ?? baseSettings.DefaultValuablesSellFraction, 0.0, 2.0),
            DefaultMagicItemSellFraction: Math.Clamp(delta.MagicItemSellFraction ?? baseSettings.DefaultMagicItemSellFraction, 0.0, 2.0),
            MinPriceMultiplier: minMul,
            MaxPriceMultiplier: maxMul,
            EnforceContrabandConfiscation: delta.EnforceContrabandConfiscation ?? baseSettings.EnforceContrabandConfiscation,
            AllowFenceLaundering: delta.AllowFenceLaundering ?? baseSettings.AllowFenceLaundering,
            RoundingMode: delta.RoundingMode ?? baseSettings.RoundingMode);

        var spellcastingTable = new List<SpellcastingServiceTierDefinition>();
        if (basePolicy?.SpellcastingServiceTable is not null)
        {
            var costMultiplier = Math.Clamp(delta.SpellcastingCostMultiplier ?? 1.0, 0.1, 10.0);
            foreach (var entry in basePolicy.SpellcastingServiceTable)
            {
                if (delta.MaxSpellLevel is { } maxLevel && entry.SpellLevel > maxLevel)
                {
                    continue;
                }

                spellcastingTable.Add(entry with
                {
                    BaseCostCopper = Math.Max(0, (int)Math.Round(entry.BaseCostCopper * costMultiplier, MidpointRounding.AwayFromZero)),
                });
            }
        }

        var repModifiers = MergeReputationModifiers(basePolicy?.ReputationPriceModifiers, archetype.ReputationPriceModifiers);
        var attitudeModifiers = MergeAttitudeModifiers(basePolicy?.AttitudePriceModifiers, archetype.AttitudePriceModifiers);
        var priceModifiers = (archetype.PriceModifiers ?? Array.Empty<PriceModifierRuleDefinition>())
            .Select(t => BindPriceModifier(t, site.SiteId, controlling.Id))
            .ToArray();

        return new EconomyPolicyDefinition(
            Id: $"civic-economy-{site.SiteId}",
            Name: $"{archetype.Name} ({site.Name})",
            Description: archetype.Description,
            Settings: settings,
            SchemaVersion: 1,
            IsDefault: false,
            SpellcastingServiceTable: spellcastingTable,
            ReputationPriceModifiers: repModifiers,
            AttitudePriceModifiers: attitudeModifiers,
            PriceModifiers: priceModifiers,
            RestockIntervalHoursMultiplier: Math.Clamp(delta.RestockIntervalHoursMultiplier ?? 1.0, 0.25, 5.0),
            ServiceTierShift: Math.Clamp(delta.ServiceTierShift ?? 0, -3, 3));
    }

    private static IReadOnlyList<ReputationPriceModifierDefinition> MergeReputationModifiers(
        IReadOnlyList<ReputationPriceModifierDefinition>? baseModifiers,
        IReadOnlyList<ReputationPriceModifierDefinition>? archetypeModifiers)
    {
        var result = new Dictionary<string, ReputationPriceModifierDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in baseModifiers ?? Array.Empty<ReputationPriceModifierDefinition>())
        {
            result[$"{entry.ReputationTierId}|{entry.FactionId ?? "*"}"] = entry;
        }

        foreach (var entry in archetypeModifiers ?? Array.Empty<ReputationPriceModifierDefinition>())
        {
            result[$"{entry.ReputationTierId}|{entry.FactionId ?? "*"}"] = entry with
            {
                BuyMultiplierDelta = Math.Clamp(entry.BuyMultiplierDelta, -0.9, 5.0),
                SellMultiplierDelta = Math.Clamp(entry.SellMultiplierDelta, -0.9, 5.0),
                ServiceMultiplierDelta = Math.Clamp(entry.ServiceMultiplierDelta, -0.9, 5.0),
            };
        }

        return result.Values
            .OrderBy(m => m.ReputationTierId, StringComparer.Ordinal)
            .ThenBy(m => m.FactionId ?? string.Empty, StringComparer.Ordinal)
            .ToArray();
    }

    private static IReadOnlyList<AttitudePriceModifierDefinition> MergeAttitudeModifiers(
        IReadOnlyList<AttitudePriceModifierDefinition>? baseModifiers,
        IReadOnlyList<AttitudePriceModifierDefinition>? archetypeModifiers)
    {
        var result = new Dictionary<MerchantAttitudeTier, AttitudePriceModifierDefinition>();
        foreach (var entry in baseModifiers ?? Array.Empty<AttitudePriceModifierDefinition>())
        {
            result[entry.Attitude] = entry;
        }

        foreach (var entry in archetypeModifiers ?? Array.Empty<AttitudePriceModifierDefinition>())
        {
            result[entry.Attitude] = entry with
            {
                BuyMultiplierDelta = Math.Clamp(entry.BuyMultiplierDelta, -0.9, 5.0),
                SellMultiplierDelta = Math.Clamp(entry.SellMultiplierDelta, -0.9, 5.0),
                ServiceMultiplierDelta = Math.Clamp(entry.ServiceMultiplierDelta, -0.9, 5.0),
                HaggleDcDelta = Math.Clamp(entry.HaggleDcDelta, -10, 15),
            };
        }

        return result.Values.OrderBy(m => m.Attitude).ToArray();
    }

    private static PriceModifierRuleDefinition BindPriceModifier(PriceModifierRuleDefinition template, string siteId, string controllerId)
        => template with
        {
            RegionIds = BindTokens(template.RegionIds, siteId, controllerId),
            FactionIds = BindTokens(template.FactionIds, siteId, controllerId),
        };

    private static IReadOnlyList<string>? BindTokens(IReadOnlyList<string>? values, string siteId, string controllerId)
    {
        if (values is null)
        {
            return null;
        }

        return values
            .Select(v => v
                .Replace("{siteId}", siteId, StringComparison.OrdinalIgnoreCase)
                .Replace("{controller}", controllerId, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private static double JurisdictionAffinityMultiplier(
        IReadOnlyList<ArchetypeAffinity>? affinities,
        GeneratedFaction controlling,
        GameContent content)
    {
        var multiplier = 1.0;
        if (affinities is null)
        {
            return multiplier;
        }

        var archetype = ResolveArchetype(content, controlling.ArchetypeId);
        foreach (var affinity in affinities)
        {
            var matches = affinity.TargetKind switch
            {
                ArchetypeTargetKind.FactionArchetype => string.Equals(affinity.TargetValue, controlling.ArchetypeId, StringComparison.OrdinalIgnoreCase),
                ArchetypeTargetKind.FactionCategory => archetype is not null && string.Equals(affinity.TargetValue, archetype.Category.ToString(), StringComparison.OrdinalIgnoreCase),
                ArchetypeTargetKind.FactionTag => archetype?.Tags?.Contains(affinity.TargetValue, StringComparer.OrdinalIgnoreCase) == true ||
                    controlling.Definition.Tags?.Contains(affinity.TargetValue, StringComparer.OrdinalIgnoreCase) == true,
                _ => false,
            };
            if (matches)
            {
                multiplier *= Math.Max(0.01, affinity.WeightMultiplier);
            }
        }

        return multiplier;
    }

    private static double EconomyAffinityMultiplier(
        IReadOnlyList<ArchetypeAffinity>? affinities,
        GeneratedFaction controlling,
        JurisdictionArchetypeDefinition jurisdiction)
    {
        var multiplier = 1.0;
        if (affinities is null)
        {
            return multiplier;
        }

        foreach (var affinity in affinities)
        {
            var matches = affinity.TargetKind switch
            {
                ArchetypeTargetKind.FactionArchetype => string.Equals(affinity.TargetValue, controlling.ArchetypeId, StringComparison.OrdinalIgnoreCase),
                ArchetypeTargetKind.FactionCategory => string.Equals(affinity.TargetValue, controlling.Definition.Category.ToString(), StringComparison.OrdinalIgnoreCase),
                ArchetypeTargetKind.FactionTag => controlling.Definition.Tags?.Contains(affinity.TargetValue, StringComparer.OrdinalIgnoreCase) == true,
                ArchetypeTargetKind.JurisdictionArchetype => string.Equals(affinity.TargetValue, jurisdiction.Id, StringComparison.OrdinalIgnoreCase),
                ArchetypeTargetKind.JurisdictionTag => jurisdiction.Tags?.Contains(affinity.TargetValue, StringComparer.OrdinalIgnoreCase) == true,
                _ => false,
            };
            if (matches)
            {
                multiplier *= Math.Max(0.01, affinity.WeightMultiplier);
            }
        }

        return multiplier;
    }

    private static bool MatchesFactionEligibility(
        IReadOnlyList<FactionCategory>? eligibleCategories,
        IReadOnlyList<FactionCategory>? excludedCategories,
        IReadOnlyList<string>? eligibleTags,
        IReadOnlyList<string>? eligibleArchetypeIds,
        IReadOnlyList<string>? excludedArchetypeIds,
        GeneratedFaction controlling)
    {
        var definition = controlling.Definition;
        if (eligibleCategories is { Count: > 0 } && !eligibleCategories.Contains(definition.Category))
        {
            return false;
        }

        if (excludedCategories is { Count: > 0 } && excludedCategories.Contains(definition.Category))
        {
            return false;
        }

        if (eligibleTags is { Count: > 0 } &&
            !eligibleTags.Any(t => definition.Tags?.Contains(t, StringComparer.OrdinalIgnoreCase) == true))
        {
            return false;
        }

        if (eligibleArchetypeIds is { Count: > 0 } &&
            !eligibleArchetypeIds.Contains(controlling.ArchetypeId, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (excludedArchetypeIds is { Count: > 0 } &&
            excludedArchetypeIds.Contains(controlling.ArchetypeId, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool MatchesTheme(IReadOnlyList<string>? archetypeThemeTags, string archetypeId, GameContent content, string siteThemeId)
    {
        if (archetypeThemeTags is null || archetypeThemeTags.Count == 0)
        {
            return true;
        }

        if (!content.WorldgenThemes.TryGetValue(siteThemeId, out var theme) || theme.ThemeTags is null || theme.ThemeTags.Count == 0)
        {
            return true;
        }

        return archetypeThemeTags.Any(t => theme.ThemeTags.Contains(t, StringComparer.OrdinalIgnoreCase));
    }

    private static bool MatchesBiome(IReadOnlyList<string>? anyBiomeIds, string biomeId)
    {
        if (anyBiomeIds is null || anyBiomeIds.Count == 0)
        {
            return true;
        }

        return anyBiomeIds.Contains(biomeId, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsAuthority(FactionCategory category) => AuthorityCategories.Contains(category);

    private static bool IsOutlaw(FactionCategory category) =>
        category is FactionCategory.CriminalOrganization or FactionCategory.Cult;

    private static bool IsGuildLike(FactionCategory category) =>
        category is FactionCategory.Guild or FactionCategory.Order or FactionCategory.MerchantLeague;

    private static FactionReputationScaleDefinition CloneReputationScale(FactionReputationScaleDefinition scale)
        => new(scale.MinValue, scale.MaxValue, scale.DefaultValue, scale.Tiers, scale.StartingValue);

    private static string GenerateName(
        GameContent content,
        string? primaryTableId,
        string? fallbackTableId,
        string defaultName,
        ref RngState rng,
        HashSet<string> usedNames)
    {
        NameTableDefinition? table = null;
        if (!string.IsNullOrWhiteSpace(primaryTableId) && content.NameTables.TryGetValue(primaryTableId, out var t1))
        {
            table = t1;
        }
        else if (!string.IsNullOrWhiteSpace(fallbackTableId) && content.NameTables.TryGetValue(fallbackTableId, out var t2))
        {
            table = t2;
        }

        if (table is null || table.Patterns.Count == 0)
        {
            return MakeUnique(defaultName, usedNames);
        }

        var poolsById = table.Pools.ToDictionary(p => p.PoolId, StringComparer.OrdinalIgnoreCase);
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var pattern = PickWeightedPattern(table.Patterns, ref rng);
            var candidate = ExpandPattern(pattern.Pattern, poolsById, ref rng).Trim();
            if (!string.IsNullOrWhiteSpace(candidate) && usedNames.Add(candidate))
            {
                return candidate;
            }
        }

        return MakeUnique(defaultName, usedNames);
    }

    private static string MakeUnique(string baseName, HashSet<string> usedNames)
    {
        if (usedNames.Add(baseName))
        {
            return baseName;
        }

        var suffix = 2;
        while (!usedNames.Add($"{baseName} {suffix}"))
        {
            suffix++;
        }

        return $"{baseName} {suffix}";
    }

    private static NamePattern PickWeightedPattern(IReadOnlyList<NamePattern> patterns, ref RngState rng)
    {
        var total = patterns.Sum(p => Math.Max(1, p.Weight));
        var roll = NextBoundedRoll(ref rng, Math.Max(0.01, total));
        var cumulative = 0.0;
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

    private static string ExpandPattern(string pattern, Dictionary<string, NamePool> poolsById, ref RngState rng)
    {
        var result = pattern;
        foreach (var (poolId, pool) in poolsById)
        {
            var token = $"{{{poolId}}}";
            while (result.Contains(token, StringComparison.OrdinalIgnoreCase) && pool.Entries.Count > 0)
            {
                var replacement = PickWeightedEntry(pool.Entries, ref rng);
                var idx = result.IndexOf(token, StringComparison.OrdinalIgnoreCase);
                result = string.Concat(result.AsSpan(0, idx), replacement, result.AsSpan(idx + token.Length));
            }
        }

        return result;
    }

    private static string PickWeightedEntry(IReadOnlyList<WeightedNameEntry> entries, ref RngState rng)
    {
        var total = entries.Sum(e => Math.Max(1, e.Weight));
        var roll = rng.NextInt(0, Math.Max(0, total - 1));
        rng = roll.Next;
        var cumulative = 0;
        foreach (var entry in entries)
        {
            cumulative += Math.Max(1, entry.Weight);
            if (roll.Value < cumulative)
            {
                return entry.Text;
            }
        }

        return entries[0].Text;
    }

    private static string Slugify(string value)
    {
        var builder = new StringBuilder();
        foreach (var ch in value.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        return builder.ToString().Trim('-');
    }
}

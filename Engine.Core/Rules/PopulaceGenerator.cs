// <copyright file="PopulaceGenerator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure deterministic procedural populace generator producing named NPCs, merchants, and
/// template-driven dialogue graphs for a settlement from archetype content and seed scopes.
/// </summary>
public static class PopulaceGenerator
{
    private static readonly Regex TokenRegex = new(@"\{([A-Za-z0-9._-]+)\}", RegexOptions.Compiled);
    private static readonly Regex NamePoolTokenRegex = new(@"\{([a-z0-9-]+)\}", RegexOptions.Compiled);
    private static readonly int[] StandardArray = { 15, 14, 13, 12, 10, 8 };

    /// <summary>Gets the canonical scope key for a settlement's generated populace.</summary>
    /// <param name="siteId">Settlement site id.</param>
    /// <returns>Canonical site populace scope key.</returns>
    public static string PopulaceScope(string siteId) => SeedDerivation.SiteScope(siteId, "populace");

    /// <summary>
    /// Generates a settlement populace by first deterministically generating its <see cref="GeneratedSettlement"/>.
    /// </summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="map">Generated overland map.</param>
    /// <param name="site">Settlement overland site.</param>
    /// <param name="content">Composed game content.</param>
    /// <param name="worldCivics">Generated world civic roster.</param>
    /// <param name="civics">Generated settlement civics.</param>
    /// <returns>Deterministic settlement populace.</returns>
    public static SettlementPopulace GenerateSettlementPopulace(
        ulong worldSeed,
        OverlandMap map,
        OverlandSite site,
        GameContent content,
        WorldCivics worldCivics,
        SettlementCivics civics)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(content);
        var settlement = SettlementGenerator.GenerateForSite(map, site, content).Value;
        return GenerateSettlementPopulace(worldSeed, map, site, settlement, content, worldCivics, civics);
    }

    /// <summary>
    /// Generates a settlement populace deterministically from world seed, map, site, generated settlement anchors,
    /// archetype content, world civics, and settlement civics.
    /// </summary>
    /// <param name="worldSeed">Master deterministic world seed.</param>
    /// <param name="map">Generated overland map.</param>
    /// <param name="site">Settlement overland site.</param>
    /// <param name="settlement">Generated settlement providing validated NPC and merchant anchors.</param>
    /// <param name="content">Composed game content.</param>
    /// <param name="worldCivics">Generated world civic roster.</param>
    /// <param name="civics">Generated settlement civics.</param>
    /// <returns>Deterministic settlement populace.</returns>
    public static SettlementPopulace GenerateSettlementPopulace(
        ulong worldSeed,
        OverlandMap map,
        OverlandSite site,
        GeneratedSettlement settlement,
        GameContent content,
        WorldCivics worldCivics,
        SettlementCivics civics)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(settlement);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(worldCivics);
        ArgumentNullException.ThrowIfNull(civics);

        var tier = Math.Clamp(site.SettlementTier > 0 ? site.SettlementTier : settlement.SettlementTier, 1, 3);
        var dangerTier = Math.Clamp(site.DangerTier, 1, 4);
        var themeId = string.IsNullOrWhiteSpace(site.ThemeId) ? map.PrimaryThemeId : site.ThemeId;
        var theme = content.WorldgenThemes.TryGetValue(themeId, out var foundTheme) ? foundTheme : null;
        var themeTags = theme?.ThemeTags is not null
            ? new HashSet<string>(theme.ThemeTags, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var worldBiomes = new HashSet<string>(
            map.Tiles.Where(t => !t.IsWater).Select(t => t.BiomeId),
            StringComparer.OrdinalIgnoreCase);
        if (worldBiomes.Count == 0 && !string.IsNullOrWhiteSpace(site.BiomeId))
        {
            worldBiomes.Add(site.BiomeId);
        }

        var controlling = worldCivics.Factions.FirstOrDefault(f => string.Equals(f.Id, civics.ControllingFactionId, StringComparison.OrdinalIgnoreCase))
            ?? worldCivics.Factions.FirstOrDefault();
        var economyArch = content.EconomyArchetypes.TryGetValue(civics.EconomyArchetypeId, out var foundEconomy)
            ? foundEconomy
            : content.EconomyArchetypes.Values.FirstOrDefault(a => string.Equals(a.Id, civics.EconomyArchetypeId, StringComparison.OrdinalIgnoreCase));

        var rng = SeedDerivation.DeriveRng(worldSeed, PopulaceScope(site.SiteId));
        var sceneId = $"scene-{site.SiteId}";
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var context = new GenerationContext(
            worldSeed, map, site, settlement, content, worldCivics, civics, tier, dangerTier, themeId, theme, themeTags, worldBiomes, controlling, economyArch, sceneId);

        var npcs = new List<GeneratedNpc>();
        var generatedMerchants = new List<GeneratedMerchant>();

        foreach (var anchor in settlement.NpcAnchors.Where(a => a.Kind == SettlementAnchorKind.Npc))
        {
            if (!content.NpcTemplates.TryGetValue(anchor.ReferenceId, out var template))
            {
                continue;
            }

            var npcId = $"civic-npc-{site.SiteId}-{npcs.Count}";
            var npc = BuildNpc(context, template, npcId, anchor.AnchorId, anchor.Position, anchor.BuildingId, merchantId: null, ref rng, usedNames);
            npcs.Add(npc);
        }

        var merchantIndex = 0;
        foreach (var anchor in settlement.MerchantAnchors)
        {
            var archetype = ResolveMerchantArchetype(context, anchor.ReferenceId, ref rng);
            if (archetype is null)
            {
                continue;
            }

            var merchantId = $"civic-merchant-{site.SiteId}-{merchantIndex}";
            merchantIndex++;
            var keeperTemplate = SelectKeeperTemplate(archetype, content, ref rng);
            var keeperId = $"civic-npc-{site.SiteId}-{npcs.Count}";
            var keeper = BuildNpc(context, keeperTemplate, keeperId, anchor.AnchorId, anchor.Position, anchor.BuildingId, merchantId, ref rng, usedNames);
            npcs.Add(keeper);

            var merchant = BuildMerchant(context, archetype, keeper, merchantId, anchor, ref rng);
            generatedMerchants.Add(merchant);
        }

        var localPoi = PickLocalPoi(map, site, ref rng);
        var regionName = GenerateRegionName(context);
        var dialogues = new List<GeneratedDialogue>();
        var updatedNpcs = new List<GeneratedNpc>(npcs.Count);
        foreach (var npc in npcs)
        {
            NpcTemplateDefinition? template = content.NpcTemplates.TryGetValue(npc.TemplateId, out var foundTemplate) ? foundTemplate : null;
            var boundQuest = SelectBoundQuestTemplate(template, content, themeId, context.ThemeTags, npc.Level, ref rng);
            var archetype = SelectDialogueArchetype(context, npc, template, boundQuest, ref rng);
            if (archetype is null)
            {
                updatedNpcs.Add(npc);
                continue;
            }

            var tokens = BuildDialogueTokens(context, npc, template, boundQuest, generatedMerchants, npcs, localPoi, regionName);
            var definition = InstantiateDialogue(archetype, npc, tokens);
            var generatedDialogue = new GeneratedDialogue(definition.Id, archetype.Id, npc.NpcId, definition, boundQuest?.Id);
            dialogues.Add(generatedDialogue);
            updatedNpcs.Add(npc with
            {
                DialogueIds = new[] { definition.Id },
                Definition = npc.Definition with { DefaultDialogueId = definition.Id },
            });
        }

        return new SettlementPopulace(
            SiteId: site.SiteId,
            SettlementName: site.Name,
            SettlementTier: tier,
            SceneId: sceneId,
            DangerTier: dangerTier,
            Npcs: updatedNpcs,
            Merchants: generatedMerchants,
            Dialogues: dialogues);
    }

    private static GeneratedNpc BuildNpc(
        GenerationContext context,
        NpcTemplateDefinition template,
        string npcId,
        string anchorId,
        GridPosition position,
        string? buildingId,
        string? merchantId,
        ref RngState rng,
        HashSet<string> usedNames)
    {
        var speciesIds = template.SpeciesIds is { Count: > 0 }
            ? template.SpeciesIds.Where(id => context.Content.Species.Count == 0 || context.Content.Species.ContainsKey(id)).ToArray()
            : Array.Empty<string>();
        if (speciesIds.Length == 0 && template.SpeciesIds is { Count: > 0 })
        {
            speciesIds = template.SpeciesIds.ToArray();
        }

        if (speciesIds.Length == 0)
        {
            var fallbackSpecies = context.Content.Species.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault() ?? "human";
            speciesIds = new[] { fallbackSpecies };
        }

        var speciesId = PickString(speciesIds, ref rng);
        var factionId = ResolveNpcFaction(template, context, ref rng);
        var name = GenerateNpcName(context.Content, template, speciesId, factionId, ref rng, usedNames);
        var minLevel = Math.Clamp(template.MinLevel, 1, 20);
        var maxLevel = Math.Clamp(Math.Max(template.MinLevel, template.MaxLevel), minLevel, 20);
        var level = NextInt(ref rng, minLevel, maxLevel);
        var classId = template.ClassIds is { Count: > 0 } ? PickString(template.ClassIds, ref rng) : null;
        var backgroundId = template.BackgroundIds is { Count: > 0 } ? PickString(template.BackgroundIds, ref rng) : null;
        var alignment = template.AlignmentOptions is { Count: > 0 } ? PickString(template.AlignmentOptions, ref rng) : "Neutral";
        var abilities = GenerateAbilityScores(template, classId, speciesId, context.Content);
        var maxHp = ComputeMaxHp(context.Content, classId, level, abilities.Constitution);
        var currencyCp = template.CurrencyCpMax >= template.CurrencyCpMin
            ? NextInt(ref rng, Math.Max(0, template.CurrencyCpMin), Math.Max(0, template.CurrencyCpMax))
            : Math.Max(0, template.CurrencyCpMin);

        var definition = new WorldNpcDefinition(
            Id: npcId,
            Name: name,
            DefaultAttitude: template.DefaultAttitude,
            Title: template.Name,
            FactionId: factionId,
            SceneId: context.SceneId,
            DefaultDialogueId: null,
            X: position.X,
            Y: position.Y,
            Z: position.Z);

        return new GeneratedNpc(
            NpcId: npcId,
            TemplateId: template.Id,
            Name: name,
            SpeciesId: speciesId,
            ClassId: classId,
            BackgroundId: backgroundId,
            Level: level,
            Alignment: alignment,
            Attitude: template.DefaultAttitude,
            FactionId: factionId,
            SceneId: context.SceneId,
            AnchorId: anchorId,
            Position: position,
            BuildingId: buildingId,
            AbilityScores: abilities,
            MaxHp: maxHp,
            SkillProficiencyIds: template.SkillProficiencyIds?.ToArray() ?? Array.Empty<string>(),
            LanguageIds: template.LanguageIds?.ToArray() ?? Array.Empty<string>(),
            FeatIds: template.FeatIds?.ToArray() ?? Array.Empty<string>(),
            SpellIds: template.SpellIds?.ToArray() ?? Array.Empty<string>(),
            StartingItemIds: template.StartingItemIds?.ToArray() ?? Array.Empty<string>(),
            CurrencyCp: currencyCp,
            Schedule: template.Schedule?.ToArray() ?? Array.Empty<NpcScheduleSlot>(),
            DialogueIds: Array.Empty<string>(),
            MerchantId: merchantId,
            LootTableId: template.LootTableId,
            DispositionTags: template.DispositionTags?.ToArray() ?? Array.Empty<string>(),
            Definition: definition);
    }

    private static string? ResolveNpcFaction(NpcTemplateDefinition template, GenerationContext context, ref RngState rng)
    {
        var hasSelectors = template.EligibleFactionCategories is { Count: > 0 } || template.EligibleFactionTags is { Count: > 0 };
        var hasStaticFaction = !string.IsNullOrWhiteSpace(template.FactionId);
        if (!hasSelectors && !hasStaticFaction)
        {
            return null;
        }

        if (hasSelectors && context.WorldCivics.Factions.Count > 0)
        {
            var candidates = context.WorldCivics.Factions
                .Where(f => MatchesNpcFactionSelectors(template, f.Definition))
                .OrderBy(f => f.Id, StringComparer.Ordinal)
                .ToList();
            if (candidates.Count > 0)
            {
                var totalWeight = candidates.Sum(f => FactionSelectionWeight(f, context.Content));
                var roll = NextInt(ref rng, 0, Math.Max(0, totalWeight - 1));
                var cumulative = 0;
                foreach (var candidate in candidates)
                {
                    cumulative += FactionSelectionWeight(candidate, context.Content);
                    if (roll < cumulative)
                    {
                        return candidate.Id;
                    }
                }

                return candidates[0].Id;
            }
        }

        return context.Controlling?.Id ?? context.Civics.ControllingFactionId;
    }

    private static int FactionSelectionWeight(GeneratedFaction faction, GameContent content)
    {
        if (content.FactionArchetypes.TryGetValue(faction.ArchetypeId, out var archetype))
        {
            return Math.Max(1, archetype.Weight);
        }

        return 1;
    }

    private static bool MatchesNpcFactionSelectors(NpcTemplateDefinition template, FactionDefinition faction)
    {
        if (template.EligibleFactionCategories is { Count: > 0 } &&
            !template.EligibleFactionCategories.Contains(faction.Category))
        {
            return false;
        }

        if (template.EligibleFactionTags is { Count: > 0 })
        {
            var tags = faction.Tags ?? Array.Empty<string>();
            if (!template.EligibleFactionTags.Any(tag => tags.Contains(tag, StringComparer.OrdinalIgnoreCase)))
            {
                return false;
            }
        }

        return true;
    }

    private static string GenerateNpcName(
        GameContent content,
        NpcTemplateDefinition template,
        string speciesId,
        string? factionId,
        ref RngState rng,
        HashSet<string> usedNames)
    {
        var table = ResolveNameTable(content, template.NameTableId, "frontier-human-names", NameTableCategory.Person, speciesId, factionId);
        if (table is null)
        {
            return MakeUnique(template.Name, usedNames);
        }

        var policy = table.UniquenessPolicy ?? new NameUniquenessPolicy();
        var poolsById = table.Pools.ToDictionary(p => p.PoolId, p => p, StringComparer.OrdinalIgnoreCase);
        var maxAttempts = Math.Max(1, policy.MaxCollisionRetries);
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var pattern = PickWeightedPattern(table.Patterns, ref rng);
            var candidate = ExpandPattern(pattern.Pattern, poolsById, ref rng).Trim();
            if (policy.TitleCase)
            {
                candidate = TitleCaseName(candidate);
            }

            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            if (pattern.MinLength is { } minLen && candidate.Length < minLen)
            {
                continue;
            }

            if (pattern.MaxLength is { } maxLen && candidate.Length > maxLen)
            {
                continue;
            }

            if (policy.ForbiddenNames is not null && policy.ForbiddenNames.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!policy.EnforceUniqueWithinScope || usedNames.Add(candidate))
            {
                return candidate;
            }

            if (!string.IsNullOrWhiteSpace(policy.CollisionSuffixPoolId) &&
                poolsById.TryGetValue(policy.CollisionSuffixPoolId, out var suffixPool) &&
                suffixPool.Entries.Count > 0)
            {
                var suffix = PickWeightedEntry(suffixPool.Entries, ref rng);
                var suffixed = $"{candidate} {suffix}".Trim();
                if (usedNames.Add(suffixed))
                {
                    return suffixed;
                }
            }
        }

        return MakeUnique(string.IsNullOrWhiteSpace(template.Name) ? "Traveler" : template.Name, usedNames);
    }

    private static NameTableDefinition? ResolveNameTable(
        GameContent content,
        string? preferredTableId,
        string? fallbackTableId,
        NameTableCategory preferredCategory,
        string speciesId,
        string? factionId)
    {
        if (!string.IsNullOrWhiteSpace(preferredTableId) && content.NameTables.TryGetValue(preferredTableId, out var preferred))
        {
            return preferred;
        }

        var compatible = content.NameTables.Values
            .Where(t => t.Category == preferredCategory)
            .Where(t => t.SpeciesIds is null || t.SpeciesIds.Count == 0 || t.SpeciesIds.Contains(speciesId, StringComparer.OrdinalIgnoreCase))
            .Where(t => string.IsNullOrWhiteSpace(factionId) || t.FactionIds is null || t.FactionIds.Count == 0 || t.FactionIds.Contains(factionId, StringComparer.OrdinalIgnoreCase))
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .ToList();
        if (compatible.Count > 0)
        {
            return compatible[0];
        }

        if (!string.IsNullOrWhiteSpace(fallbackTableId) && content.NameTables.TryGetValue(fallbackTableId, out var fallback))
        {
            return fallback;
        }

        return content.NameTables.Values
            .Where(t => t.Category == preferredCategory)
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static NamePattern PickWeightedPattern(IReadOnlyList<NamePattern> patterns, ref RngState rng)
    {
        var total = patterns.Sum(p => Math.Max(1, p.Weight));
        var roll = NextInt(ref rng, 0, Math.Max(0, total - 1));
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

    private static string ExpandPattern(string pattern, Dictionary<string, NamePool> poolsById, ref RngState rng)
    {
        var result = pattern;
        foreach (Match match in NamePoolTokenRegex.Matches(pattern))
        {
            var token = match.Value;
            var poolId = match.Groups[1].Value;
            if (!poolsById.TryGetValue(poolId, out var pool) || pool.Entries.Count == 0)
            {
                continue;
            }

            var replacement = PickWeightedEntry(pool.Entries, ref rng);
            var index = result.IndexOf(token, StringComparison.OrdinalIgnoreCase);
            if (index >= 0)
            {
                result = string.Concat(result.AsSpan(0, index), replacement, result.AsSpan(index + token.Length));
            }
        }

        return result;
    }

    private static string PickWeightedEntry(IReadOnlyList<WeightedNameEntry> entries, ref RngState rng)
    {
        var total = entries.Sum(e => Math.Max(1, e.Weight));
        var roll = NextInt(ref rng, 0, Math.Max(0, total - 1));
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

    private static string TitleCaseName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            if (words[i].Length == 0)
            {
                continue;
            }

            words[i] = char.ToUpperInvariant(words[i][0]) + words[i][1..];
        }

        return string.Join(' ', words);
    }

    private static string MakeUnique(string baseName, HashSet<string> usedNames)
    {
        var candidate = string.IsNullOrWhiteSpace(baseName) ? "Traveler" : baseName.Trim();
        if (usedNames.Add(candidate))
        {
            return candidate;
        }

        var suffix = 2;
        while (!usedNames.Add($"{candidate} {suffix}"))
        {
            suffix++;
        }

        return $"{candidate} {suffix}";
    }

    private static FixedAbilityBlock GenerateAbilityScores(
        NpcTemplateDefinition template,
        string? classId,
        string speciesId,
        GameContent content)
    {
        if (template.AbilityMethod == NpcAbilityGenerationMethod.Fixed && template.FixedAbilities is not null)
        {
            return template.FixedAbilities;
        }

        var primary = classId is not null && content.Classes.TryGetValue(classId, out var classDef)
            ? classDef.PrimaryAbility
            : Ability.Strength;
        var order = new[]
        {
            primary,
            Ability.Constitution,
            Ability.Dexterity,
            Ability.Wisdom,
            Ability.Intelligence,
            Ability.Charisma,
        }
        .Distinct()
        .Concat(new[] { Ability.Strength, Ability.Dexterity, Ability.Constitution, Ability.Intelligence, Ability.Wisdom, Ability.Charisma }.Distinct())
        .Distinct()
        .ToArray();

        var values = new Dictionary<Ability, int>();
        for (var i = 0; i < order.Length && i < StandardArray.Length; i++)
        {
            values[order[i]] = StandardArray[i];
        }

        if (content.Species.TryGetValue(speciesId, out var species) && species.AbilityScoreIncreases is not null)
        {
            foreach (var (ability, increase) in species.AbilityScoreIncreases)
            {
                values[ability] = values.GetValueOrDefault(ability, 10) + increase;
            }
        }

        return new FixedAbilityBlock(
            Strength: values.GetValueOrDefault(Ability.Strength, 10),
            Dexterity: values.GetValueOrDefault(Ability.Dexterity, 10),
            Constitution: values.GetValueOrDefault(Ability.Constitution, 10),
            Intelligence: values.GetValueOrDefault(Ability.Intelligence, 10),
            Wisdom: values.GetValueOrDefault(Ability.Wisdom, 10),
            Charisma: values.GetValueOrDefault(Ability.Charisma, 10));
    }

    private static int ComputeMaxHp(GameContent content, string? classId, int level, int constitution)
    {
        var hitDie = classId is not null && content.Classes.TryGetValue(classId, out var classDef)
            ? Math.Max(1, classDef.HitDie)
            : 8;
        var conMod = (int)Math.Floor((constitution - 10) / 2.0);
        var perLevel = Math.Max(1, (hitDie / 2) + 1 + conMod);
        var hp = hitDie + conMod + Math.Max(0, level - 1) * perLevel;
        return Math.Max(1, hp);
    }

    private static MerchantArchetypeDefinition? ResolveMerchantArchetype(GenerationContext context, string referenceId, ref RngState rng)
    {
        MerchantArchetypeDefinition? direct = null;
        if (context.Content.MerchantArchetypes.TryGetValue(referenceId, out var foundDirect))
        {
            direct = foundDirect;
            if (IsMerchantArchetypeCompatible(direct, context))
            {
                return direct;
            }
        }

        var compatible = context.Content.MerchantArchetypes.Values
            .Where(a => IsMerchantArchetypeCompatible(a, context))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        if (compatible.Count == 0)
        {
            return null;
        }

        if (direct is not null)
        {
            var directTypeMatches = compatible.Where(a => a.MerchantType == direct.MerchantType && !a.IsFallback).ToList();
            if (directTypeMatches.Count == 0)
            {
                directTypeMatches = compatible.Where(a => a.MerchantType == direct.MerchantType).ToList();
            }

            if (directTypeMatches.Count > 0)
            {
                return PickWeightedMerchantArchetype(directTypeMatches, ref rng);
            }
        }

        if (context.Content.Merchants.TryGetValue(referenceId, out var legacyMerchant))
        {
            var legacyMatches = compatible.Where(a => a.MerchantType == legacyMerchant.MerchantType).ToList();
            if (legacyMatches.Count > 0)
            {
                return PickWeightedMerchantArchetype(legacyMatches, ref rng);
            }
        }

        var normal = compatible.Where(a => !a.IsFallback).ToList();
        var pool = normal.Count > 0 ? normal : compatible.Where(a => a.IsFallback).ToList();
        if (pool.Count == 0)
        {
            pool = compatible;
        }

        return PickWeightedMerchantArchetype(pool, ref rng);
    }

    private static bool IsMerchantArchetypeCompatible(MerchantArchetypeDefinition archetype, GenerationContext context)
    {
        if (archetype.Weight < 1)
        {
            return false;
        }

        if (archetype.ThemeTags is { Count: > 0 } &&
            (context.ThemeTags.Count == 0 || !archetype.ThemeTags.Any(context.ThemeTags.Contains)))
        {
            return false;
        }

        if (archetype.AnyBiomeIds is { Count: > 0 } && !archetype.AnyBiomeIds.Any(context.WorldBiomes.Contains))
        {
            return false;
        }

        if (archetype.EligibleSettlementTiers is { Count: > 0 } && !archetype.EligibleSettlementTiers.Contains(context.Tier))
        {
            return false;
        }

        if (context.DangerTier < archetype.MinDangerTier || context.DangerTier > archetype.MaxDangerTier)
        {
            return false;
        }

        var factionDef = context.Controlling?.Definition;
        if (factionDef is not null)
        {
            if (archetype.EligibleFactionCategories is { Count: > 0 } && !archetype.EligibleFactionCategories.Contains(factionDef.Category))
            {
                return false;
            }

            if (archetype.ExcludedFactionCategories is { Count: > 0 } && archetype.ExcludedFactionCategories.Contains(factionDef.Category))
            {
                return false;
            }

            if (archetype.EligibleFactionTags is { Count: > 0 } &&
                !archetype.EligibleFactionTags.Any(tag => (factionDef.Tags ?? Array.Empty<string>()).Contains(tag, StringComparer.OrdinalIgnoreCase)))
            {
                return false;
            }
        }
        else if (archetype.EligibleFactionCategories is { Count: > 0 } || archetype.EligibleFactionTags is { Count: > 0 })
        {
            return false;
        }

        if (archetype.EligibleEconomyArchetypeIds is { Count: > 0 } &&
            (context.EconomyArchetype is null || !archetype.EligibleEconomyArchetypeIds.Contains(context.EconomyArchetype.Id, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (archetype.EligibleEconomyTags is { Count: > 0 })
        {
            var econTags = context.EconomyArchetype?.Tags ?? Array.Empty<string>();
            if (!archetype.EligibleEconomyTags.Any(tag => econTags.Contains(tag, StringComparer.OrdinalIgnoreCase)))
            {
                return false;
            }
        }

        return true;
    }

    private static MerchantArchetypeDefinition PickWeightedMerchantArchetype(List<MerchantArchetypeDefinition> candidates, ref RngState rng)
    {
        var total = candidates.Sum(c => Math.Max(1, c.Weight));
        var roll = NextInt(ref rng, 0, Math.Max(0, total - 1));
        var cumulative = 0;
        foreach (var candidate in candidates)
        {
            cumulative += Math.Max(1, candidate.Weight);
            if (roll < cumulative)
            {
                return candidate;
            }
        }

        return candidates[0];
    }

    private static NpcTemplateDefinition SelectKeeperTemplate(MerchantArchetypeDefinition archetype, GameContent content, ref RngState rng)
    {
        if (archetype.NpcTemplateIds is { Count: > 0 })
        {
            var explicitTemplates = archetype.NpcTemplateIds
                .Where(id => content.NpcTemplates.ContainsKey(id))
                .Select(id => content.NpcTemplates[id])
                .DistinctBy(t => t.Id)
                .ToList();
            if (explicitTemplates.Count > 0)
            {
                return explicitTemplates[NextInt(ref rng, 0, explicitTemplates.Count - 1)];
            }
        }

        var role = archetype.MerchantType switch
        {
            MerchantType.Tavern or MerchantType.Inn => NpcTemplateRole.Innkeeper,
            MerchantType.Blacksmith or MerchantType.Armorer or MerchantType.Artisan => NpcTemplateRole.Artisan,
            MerchantType.Temple => NpcTemplateRole.Priest,
            MerchantType.Fence or MerchantType.BlackMarket => NpcTemplateRole.Fence,
            _ => NpcTemplateRole.Merchant,
        };
        var roleMatches = content.NpcTemplates.Values
            .Where(t => t.Role == role)
            .OrderBy(t => t.Id, StringComparer.Ordinal)
            .ToList();
        if (roleMatches.Count == 0)
        {
            roleMatches = content.NpcTemplates.Values
                .Where(t => t.Role is NpcTemplateRole.Merchant or NpcTemplateRole.Innkeeper or NpcTemplateRole.Artisan or NpcTemplateRole.Priest or NpcTemplateRole.Fence or NpcTemplateRole.Commoner)
                .OrderBy(t => t.Id, StringComparer.Ordinal)
                .ToList();
        }

        if (roleMatches.Count == 0)
        {
            roleMatches = content.NpcTemplates.Values.OrderBy(t => t.Id, StringComparer.Ordinal).Take(1).ToList();
        }

        if (roleMatches.Count > 0)
        {
            return roleMatches[NextInt(ref rng, 0, roleMatches.Count - 1)];
        }

        var speciesId = content.Species.Keys.OrderBy(k => k, StringComparer.Ordinal).FirstOrDefault() ?? "human";
        return new NpcTemplateDefinition(
            Id: "generic-keeper",
            Name: "Local Keeper",
            Description: "Fallback settlement keeper.",
            SchemaVersion: 1,
            Role: NpcTemplateRole.Merchant,
            SpeciesIds: new[] { speciesId },
            MinLevel: 1,
            MaxLevel: 1,
            DefaultAttitude: NpcAttitude.Friendly,
            AbilityMethod: NpcAbilityGenerationMethod.Fixed,
            FixedAbilities: new FixedAbilityBlock());
    }

    private static GeneratedMerchant BuildMerchant(
        GenerationContext context,
        MerchantArchetypeDefinition archetype,
        GeneratedNpc keeper,
        string merchantId,
        SettlementAnchor anchor,
        ref RngState rng)
    {
        var content = context.Content;
        var policy = context.Civics.EconomyPolicy;
        var settings = policy.Settings;
        var scale = 1.0 + (0.35 * (context.Tier - 1)) + (0.15 * (context.DangerTier - 1));
        var baseWealth = archetype.Wealth ?? new MerchantWealthDefinition();
        var wealth = new MerchantWealthDefinition(
            Unlimited: baseWealth.Unlimited || !settings.FiniteMerchantWealth,
            StartingCopper: ScaleCopper(baseWealth.StartingCopper, scale, settings.RoundingMode),
            MaxCopper: baseWealth.MaxCopper.HasValue ? ScaleCopper(baseWealth.MaxCopper.Value, scale, settings.RoundingMode) : null,
            RestockCopperDelta: ScaleCopper(baseWealth.RestockCopperDelta, scale, settings.RoundingMode),
            RestockTargetCopper: baseWealth.RestockTargetCopper.HasValue ? ScaleCopper(baseWealth.RestockTargetCopper.Value, scale, settings.RoundingMode) : null);

        var baseTrade = archetype.TradePolicy ?? new MerchantTradePolicyDefinition();
        var buyMult = Math.Clamp(
            baseTrade.BuyPriceMultiplier * settings.DefaultBuyPriceMultiplier,
            settings.MinPriceMultiplier,
            settings.MaxPriceMultiplier);
        var equipSell = ScaleSellFraction(baseTrade.SellEquipmentFraction, settings.DefaultEquipmentSellFraction, 0.5);
        var valuablesSell = ScaleSellFraction(baseTrade.SellValuablesFraction, settings.DefaultValuablesSellFraction, 1.0);
        var magicSell = ScaleSellFraction(baseTrade.SellMagicItemFraction, settings.DefaultMagicItemSellFraction, 0.5);
        var acceptsContraband = baseTrade.AcceptsContraband && !settings.EnforceContrabandConfiscation;
        var acceptsStolen = baseTrade.AcceptsStolenGoods && settings.AllowFenceLaundering && archetype.Fence is not null;
        var tradePolicy = baseTrade with
        {
            BuyPriceMultiplier = buyMult,
            SellEquipmentFraction = equipSell,
            SellValuablesFraction = valuablesSell,
            SellMagicItemFraction = magicSell,
            AcceptsContraband = acceptsContraband,
            AcceptsStolenGoods = acceptsStolen,
        };

        MerchantHagglePolicyDefinition? haggling = null;
        if (archetype.Haggling is not null)
        {
            haggling = archetype.Haggling with { AllowHaggling = archetype.Haggling.AllowHaggling && settings.HagglingEnabled };
        }

        FencePolicyDefinition? fence = archetype.Fence is null
            ? null
            : archetype.Fence with { LaunderingEnabled = archetype.Fence.LaunderingEnabled && settings.AllowFenceLaundering };

        var baseRestock = archetype.RestockSchedule ?? new RestockScheduleDefinition(RestockScheduleMode.DailyDawn, 24);
        var intervalMultiplier = policy.RestockIntervalHoursMultiplier > 0 ? policy.RestockIntervalHoursMultiplier : 1.0;
        var restock = baseRestock.Mode == RestockScheduleMode.Never
            ? baseRestock
            : baseRestock with
            {
                IntervalHours = Math.Max(0, RoundScaled(baseRestock.IntervalHours, intervalMultiplier, settings.RoundingMode)),
            };
        var hours = archetype.OperatingHours ?? new ShopScheduleDefinition(AlwaysOpen: true);

        var stockEntries = RollStockEntries(context, archetype, policy, ref rng);
        var services = FilterServices(context, archetype.ServiceIds, ref rng);
        var recipes = (archetype.RecipeIds ?? Array.Empty<string>())
            .Where(id => content.CraftingRecipes.ContainsKey(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var priceModifiers = BuildMerchantPriceModifiers(context, archetype, policy);

        var tags = new List<string> { "procedural", $"archetype-{archetype.Id}", $"tier-{context.Tier}", $"danger-{context.DangerTier}" };
        if (archetype.Tags is not null)
        {
            tags.AddRange(archetype.Tags);
        }

        var definition = new MerchantDefinition(
            Id: merchantId,
            Name: $"{keeper.Name}'s {archetype.Name}",
            Description: archetype.Description,
            MerchantType: archetype.MerchantType,
            Wealth: wealth,
            TradePolicy: tradePolicy,
            SchemaVersion: archetype.SchemaVersion,
            Specializations: archetype.Specializations?.ToArray(),
            NpcId: keeper.NpcId,
            RegionId: context.Site.SiteId,
            SceneId: context.SceneId,
            JurisdictionId: context.Civics.Jurisdiction.Id,
            FactionId: context.Civics.ControllingFactionId,
            SettlementSize: SettlementSizeForTier(context.Tier),
            StockEntries: stockEntries,
            StockProfiles: archetype.StockProfiles?.ToArray(),
            RestockSchedule: restock,
            OperatingHours: hours,
            Haggling: haggling,
            Fence: fence,
            ServiceIds: services,
            RecipeIds: recipes.Length > 0 ? recipes : null,
            EconomyPolicyId: policy.Id,
            PriceModifiers: priceModifiers.Length > 0 ? priceModifiers : null,
            Tags: tags.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            X: anchor.Position.X,
            Y: anchor.Position.Y,
            Z: anchor.Position.Z);

        return new GeneratedMerchant(
            MerchantId: merchantId,
            ArchetypeId: archetype.Id,
            NpcId: keeper.NpcId,
            SceneId: context.SceneId,
            AnchorId: anchor.AnchorId,
            Position: anchor.Position,
            BuildingId: anchor.BuildingId,
            Definition: definition);
    }

    private static MerchantStockEntryDefinition[] RollStockEntries(
        GenerationContext context,
        MerchantArchetypeDefinition archetype,
        EconomyPolicyDefinition policy,
        ref RngState rng)
    {
        var content = context.Content;
        var settings = policy.Settings;
        var scale = 1.0 + (0.25 * (context.Tier - 1)) + (0.15 * (context.DangerTier - 1));
        var entries = new List<MerchantStockEntryDefinition>();

        foreach (var poolEntry in archetype.StockEntries ?? Array.Empty<MerchantStockPoolEntryDefinition>())
        {
            if (context.Tier < poolEntry.MinSettlementTier || context.Tier > poolEntry.MaxSettlementTier)
            {
                continue;
            }

            if (context.DangerTier < poolEntry.MinDangerTier || context.DangerTier > poolEntry.MaxDangerTier)
            {
                continue;
            }

            if (poolEntry.IsContraband && settings.EnforceContrabandConfiscation)
            {
                continue;
            }

            if (poolEntry.IsStolen && (!settings.AllowFenceLaundering || archetype.Fence is null))
            {
                continue;
            }

            string? itemId = null;
            if (!string.IsNullOrWhiteSpace(poolEntry.ItemId))
            {
                if (content.Items.ContainsKey(poolEntry.ItemId))
                {
                    itemId = poolEntry.ItemId;
                }
            }
            else if (poolEntry.ItemIds is { Count: > 0 })
            {
                var candidateIds = poolEntry.ItemIds.Where(id => content.Items.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal).ToArray();
                if (candidateIds.Length > 0)
                {
                    itemId = candidateIds[NextInt(ref rng, 0, candidateIds.Length - 1)];
                }
            }

            if (itemId is null)
            {
                continue;
            }

            var rolled = NextInt(ref rng, Math.Max(0, poolEntry.MinQuantity), Math.Max(poolEntry.MinQuantity, poolEntry.MaxQuantity));
            var scaled = rolled <= 0 ? 0 : Math.Max(1, (int)Math.Round(rolled * scale, MidpointRounding.AwayFromZero));
            if (scaled <= 0)
            {
                continue;
            }

            MergeStockEntry(entries, new MerchantStockEntryDefinition(
                EntryId: poolEntry.EntryId,
                ItemId: itemId,
                MinQuantity: scaled,
                MaxQuantity: scaled,
                Weight: Math.Max(1, poolEntry.Weight),
                Unique: poolEntry.Unique,
                Limited: poolEntry.Limited,
                RestockBehavior: poolEntry.RestockBehavior,
                RestockChance: poolEntry.RestockChance,
                RestockAmount: poolEntry.RestockAmount,
                PriceMultiplierOverride: poolEntry.PriceMultiplierOverride,
                IsContraband: poolEntry.IsContraband,
                IsStolen: poolEntry.IsStolen));
        }

        foreach (var profile in archetype.StockProfiles ?? Array.Empty<StockTableProfileDefinition>())
        {
            var rollCount = NextInt(ref rng, Math.Max(0, profile.MinRolls), Math.Max(profile.MinRolls, profile.MaxRolls));
            if (rollCount <= 0)
            {
                continue;
            }

            IEnumerable<ItemDefinition> candidates = content.Items.Values.OrderBy(i => i.Id, StringComparer.Ordinal);
            if (profile.AllowedItemIds is { Count: > 0 })
            {
                var allowed = new HashSet<string>(profile.AllowedItemIds, StringComparer.OrdinalIgnoreCase);
                candidates = candidates.Where(i => allowed.Contains(i.Id));
            }

            if (profile.ExcludedItemIds is { Count: > 0 })
            {
                var excluded = new HashSet<string>(profile.ExcludedItemIds, StringComparer.OrdinalIgnoreCase);
                candidates = candidates.Where(i => !excluded.Contains(i.Id));
            }

            if (profile.Categories is { Count: > 0 })
            {
                var categories = new HashSet<string>(profile.Categories, StringComparer.OrdinalIgnoreCase);
                candidates = candidates.Where(i => categories.Contains(i.Type.ToString()));
            }

            if (profile.Rarities is { Count: > 0 })
            {
                var rarities = new HashSet<string>(profile.Rarities, StringComparer.OrdinalIgnoreCase);
                candidates = candidates.Where(i => rarities.Contains(i.Rarity.ToString()));
            }

            var pool = candidates.ToList();
            var budget = profile.BudgetCopper;
            for (var roll = 0; roll < rollCount && pool.Count > 0; roll++)
            {
                var affordable = budget.HasValue ? pool.Where(i => Math.Max(1, i.Value) <= budget.Value).ToList() : pool;
                if (affordable.Count == 0)
                {
                    break;
                }

                var chosen = affordable[NextInt(ref rng, 0, affordable.Count - 1)];
                if (budget.HasValue)
                {
                    budget = Math.Max(0, budget.Value - Math.Max(1, chosen.Value));
                }

                MergeStockEntry(entries, new MerchantStockEntryDefinition(
                    EntryId: $"{profile.ProfileId}-{roll}-{chosen.Id}",
                    ItemId: chosen.Id,
                    MinQuantity: 1,
                    MaxQuantity: 1,
                    Weight: 1,
                    RestockBehavior: StockRestockBehavior.Full));
            }
        }

        return entries.ToArray();
    }

    private static void MergeStockEntry(List<MerchantStockEntryDefinition> entries, MerchantStockEntryDefinition next)
    {
        var existingIndex = entries.FindIndex(e => string.Equals(e.ItemId, next.ItemId, StringComparison.OrdinalIgnoreCase));
        if (existingIndex >= 0)
        {
            var existing = entries[existingIndex];
            var mergedQty = existing.MinQuantity + next.MinQuantity;
            entries[existingIndex] = existing with { MinQuantity = mergedQty, MaxQuantity = mergedQty };
            return;
        }

        entries.Add(next);
    }

    private static string[] FilterServices(GenerationContext context, IReadOnlyList<string>? serviceIds, ref RngState rng)
    {
        var content = context.Content;
        var policy = context.Civics.EconomyPolicy;
        var effectiveSizeIndex = Math.Clamp((int)SettlementSizeForTier(context.Tier) + policy.ServiceTierShift, 0, (int)SettlementSize.Metropolis);
        var spellTable = policy.SpellcastingServiceTable;
        var maxSpellLevel = spellTable is { Count: > 0 } ? spellTable.Max(t => t.SpellLevel) : -1;
        var result = new List<string>();
        foreach (var serviceId in serviceIds ?? Array.Empty<string>())
        {
            if (!content.Services.TryGetValue(serviceId, out var service) || result.Contains(serviceId, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var minSize = service.MinSettlementSize;
            if (minSize is { } requiredSize && (int)requiredSize > effectiveSizeIndex)
            {
                continue;
            }

            if (service.Category == ServiceCategory.Spellcasting)
            {
                if (spellTable is null || spellTable.Count == 0 || service.Spellcasting is null)
                {
                    continue;
                }

                var level = service.Spellcasting.SpellLevel;
                if (level > maxSpellLevel)
                {
                    continue;
                }

                var levelEntry = spellTable.FirstOrDefault(t => t.SpellLevel == level);
                if (levelEntry is null || (int)levelEntry.MinSettlementSize > effectiveSizeIndex)
                {
                    continue;
                }
            }

            result.Add(serviceId);
        }

        return result.ToArray();
    }

    private static PriceModifierRuleDefinition[] BuildMerchantPriceModifiers(
        GenerationContext context,
        MerchantArchetypeDefinition archetype,
        EconomyPolicyDefinition policy)
    {
        var result = new List<PriceModifierRuleDefinition>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var modifier in archetype.PriceModifiers ?? Array.Empty<PriceModifierRuleDefinition>())
        {
            var bound = BindPriceModifier(modifier, context.Site.SiteId, context.Civics.ControllingFactionId);
            if (seenIds.Add(bound.Id))
            {
                result.Add(bound);
            }
        }

        foreach (var modifier in policy.PriceModifiers ?? Array.Empty<PriceModifierRuleDefinition>())
        {
            var bound = BindPriceModifier(modifier, context.Site.SiteId, context.Civics.ControllingFactionId);
            if (seenIds.Add(bound.Id))
            {
                result.Add(bound);
            }
        }

        return result.ToArray();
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

    private static SettlementSize SettlementSizeForTier(int tier) => tier switch
    {
        <= 1 => SettlementSize.Outpost,
        2 => SettlementSize.Village,
        _ => SettlementSize.Town,
    };

    private static int ScaleCopper(int baseCopper, double scale, EconomyRoundingMode roundingMode)
        => Math.Max(0, RoundScaled(baseCopper, scale, roundingMode));

    private static int RoundScaled(int baseValue, double scale, EconomyRoundingMode roundingMode)
    {
        var raw = baseValue * scale;
        return roundingMode switch
        {
            EconomyRoundingMode.RoundUpCopper => (int)Math.Ceiling(raw - 1e-9),
            EconomyRoundingMode.RoundDownCopper => (int)Math.Floor(raw + 1e-9),
            _ => (int)Math.Round(raw, MidpointRounding.AwayFromZero),
        };
    }

    private static double ScaleSellFraction(double baseFraction, double economyFraction, double baseline)
    {
        var adjusted = baseline > 0 ? baseFraction * (economyFraction / baseline) : economyFraction;
        return Math.Clamp(adjusted, 0.0, 2.0);
    }

    private static OverlandSite? PickLocalPoi(OverlandMap map, OverlandSite site, ref RngState rng)
    {
        var candidates = map.Sites.Values
            .Where(s => !string.Equals(s.SiteId, site.SiteId, StringComparison.OrdinalIgnoreCase) && !s.IsSettlement)
            .OrderBy(s => string.Equals(s.ThemeId, site.ThemeId, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(s => s.SiteId, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            candidates = map.Sites.Values
                .Where(s => !string.Equals(s.SiteId, site.SiteId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.SiteId, StringComparer.Ordinal)
                .ToList();
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates[NextInt(ref rng, 0, candidates.Count - 1)];
    }

    private static string GenerateRegionName(GenerationContext context)
    {
        var table = context.Content.NameTables.Values
            .Where(t => t.Category == NameTableCategory.Region)
            .OrderBy(t => string.Equals(t.Id, "frontier-region-names", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(t => t.Id, StringComparer.Ordinal)
            .FirstOrDefault();
        if (table is not null && table.Patterns.Count > 0)
        {
            var bucketX = context.Site.X / 16;
            var bucketY = context.Site.Y / 16;
            var rng = SeedDerivation.DeriveRng(context.WorldSeed, string.Create(CultureInfo.InvariantCulture, $"world/region/{bucketX},{bucketY}"));
            var poolsById = table.Pools.ToDictionary(p => p.PoolId, p => p, StringComparer.OrdinalIgnoreCase);
            var name = ExpandPattern(PickWeightedPattern(table.Patterns, ref rng).Pattern, poolsById, ref rng).Trim();
            if (!string.IsNullOrWhiteSpace(name))
            {
                return TitleCaseName(name);
            }
        }

        return context.Theme?.Name ?? context.Map.WorldName;
    }

    private static QuestTemplateDefinition? SelectBoundQuestTemplate(
        NpcTemplateDefinition? template,
        GameContent content,
        string themeId,
        HashSet<string> themeTags,
        int npcLevel,
        ref RngState rng)
    {
        if (template?.QuestTemplateIds is not { Count: > 0 })
        {
            return null;
        }

        var existing = template.QuestTemplateIds
            .Where(id => content.QuestTemplates.ContainsKey(id))
            .Select(id => content.QuestTemplates[id])
            .DistinctBy(q => q.Id)
            .ToList();
        if (existing.Count == 0)
        {
            return null;
        }

        var themeMatches = existing
            .Where(q => q.WorldgenThemeIds is null || q.WorldgenThemeIds.Count == 0 || q.WorldgenThemeIds.Contains(themeId, StringComparer.OrdinalIgnoreCase))
            .Where(q => q.ThemeTags is null || q.ThemeTags.Count == 0 || themeTags.Count == 0 || q.ThemeTags.Any(themeTags.Contains))
            .ToList();
        var pool = themeMatches.Count > 0 ? themeMatches : existing;
        var total = pool.Sum(q => Math.Max(1, q.Weight));
        var roll = NextInt(ref rng, 0, Math.Max(0, total - 1));
        var cumulative = 0;
        foreach (var candidate in pool.OrderBy(q => q.Id, StringComparer.Ordinal))
        {
            cumulative += Math.Max(1, candidate.Weight);
            if (roll < cumulative)
            {
                return candidate;
            }
        }

        return pool[0];
    }

    private static DialogueArchetypeDefinition? SelectDialogueArchetype(
        GenerationContext context,
        GeneratedNpc npc,
        NpcTemplateDefinition? template,
        QuestTemplateDefinition? boundQuest,
        ref RngState rng)
    {
        IEnumerable<DialogueArchetypeDefinition> source = context.Content.DialogueArchetypes.Values;
        if (template?.DialogueIds is { Count: > 0 })
        {
            var explicitArchetypes = new List<DialogueArchetypeDefinition>();
            foreach (var dialogueId in template.DialogueIds)
            {
                if (context.Content.DialogueArchetypes.TryGetValue(dialogueId, out var found) &&
                    !explicitArchetypes.Contains(found))
                {
                    explicitArchetypes.Add(found);
                }
            }

            if (explicitArchetypes.Count > 0)
            {
                source = explicitArchetypes;
            }
        }

        var compatible = source
            .Where(a => IsDialogueArchetypeCompatible(context, npc, template, boundQuest, a))
            .OrderBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        if (compatible.Count == 0)
        {
            return null;
        }

        var normal = compatible.Where(a => !a.IsFallback).ToList();
        var pool = normal.Count > 0 ? normal : compatible.Where(a => a.IsFallback).ToList();
        if (pool.Count == 0)
        {
            return null;
        }

        var total = pool.Sum(a => Math.Max(1, a.Weight));
        var roll = NextInt(ref rng, 0, Math.Max(0, total - 1));
        var cumulative = 0;
        foreach (var candidate in pool)
        {
            cumulative += Math.Max(1, candidate.Weight);
            if (roll < cumulative)
            {
                return candidate;
            }
        }

        return pool[0];
    }

    private static bool IsDialogueArchetypeCompatible(
        GenerationContext context,
        GeneratedNpc npc,
        NpcTemplateDefinition? template,
        QuestTemplateDefinition? boundQuest,
        DialogueArchetypeDefinition archetype)
    {
        if (archetype.Weight < 1)
        {
            return false;
        }

        if (archetype.ThemeTags is { Count: > 0 } &&
            (context.ThemeTags.Count == 0 || !archetype.ThemeTags.Any(context.ThemeTags.Contains)))
        {
            return false;
        }

        if (archetype.AnyBiomeIds is { Count: > 0 } && !archetype.AnyBiomeIds.Any(context.WorldBiomes.Contains))
        {
            return false;
        }

        if (archetype.EligibleSettlementTiers is { Count: > 0 } && !archetype.EligibleSettlementTiers.Contains(context.Tier))
        {
            return false;
        }

        if (archetype.EligibleNpcRoles is { Count: > 0 } && (template is null || !archetype.EligibleNpcRoles.Contains(template.Role)))
        {
            return false;
        }

        FactionDefinition? faction = null;
        if (!string.IsNullOrWhiteSpace(npc.FactionId))
        {
            faction = context.WorldCivics.Factions.FirstOrDefault(f => string.Equals(f.Id, npc.FactionId, StringComparison.OrdinalIgnoreCase))?.Definition;
        }

        if (faction is not null)
        {
            if (archetype.EligibleFactionCategories is { Count: > 0 } && !archetype.EligibleFactionCategories.Contains(faction.Category))
            {
                return false;
            }

            if (archetype.ExcludedFactionCategories is { Count: > 0 } && archetype.ExcludedFactionCategories.Contains(faction.Category))
            {
                return false;
            }

            if (archetype.EligibleFactionTags is { Count: > 0 } &&
                !archetype.EligibleFactionTags.Any(tag => (faction.Tags ?? Array.Empty<string>()).Contains(tag, StringComparer.OrdinalIgnoreCase)))
            {
                return false;
            }
        }
        else if (archetype.EligibleFactionCategories is { Count: > 0 } || archetype.EligibleFactionTags is { Count: > 0 })
        {
            return false;
        }

        if (archetype.RequiresQuestTemplate && boundQuest is null)
        {
            return false;
        }

        if (archetype.EligibleQuestTemplateIds is { Count: > 0 } &&
            (boundQuest is null || !archetype.EligibleQuestTemplateIds.Contains(boundQuest.Id, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (archetype.EligibleQuestTemplateCategories is { Count: > 0 } &&
            (boundQuest is null || !archetype.EligibleQuestTemplateCategories.Contains(boundQuest.Category)))
        {
            return false;
        }

        return true;
    }

    private static Dictionary<string, string> BuildDialogueTokens(
        GenerationContext context,
        GeneratedNpc npc,
        NpcTemplateDefinition? template,
        QuestTemplateDefinition? boundQuest,
        IReadOnlyList<GeneratedMerchant> merchants,
        IReadOnlyList<GeneratedNpc> npcs,
        OverlandSite? localPoi,
        string regionName)
    {
        var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["npc.name"] = npc.Name,
            ["npc.title"] = template?.Name ?? npc.Definition.Title ?? npc.TemplateId,
            ["npc.role"] = template?.Role.ToString() ?? "Commoner",
            ["npc.id"] = npc.NpcId,
            ["settlement.name"] = context.Site.Name,
            ["settlement.id"] = context.Site.SiteId,
            ["settlement.tier"] = context.Tier.ToString(CultureInfo.InvariantCulture),
            ["world.name"] = context.Map.WorldName,
            ["region.name"] = regionName,
            ["controller.name"] = context.Controlling?.Name ?? context.Civics.ControllingFactionId,
            ["controller.id"] = context.Controlling?.Id ?? context.Civics.ControllingFactionId,
            ["jurisdiction.name"] = context.Civics.Jurisdiction.Name,
            ["jurisdiction.id"] = context.Civics.Jurisdiction.Id,
            ["economy.name"] = context.Civics.EconomyPolicy.Name,
            ["economy.id"] = context.Civics.EconomyPolicy.Id,
            ["site.name"] = localPoi?.Name ?? context.Site.Name,
            ["site.id"] = localPoi?.SiteId ?? context.Site.SiteId,
        };

        var faction = npc.FactionId is not null
            ? context.WorldCivics.Factions.FirstOrDefault(f => string.Equals(f.Id, npc.FactionId, StringComparison.OrdinalIgnoreCase))
            : context.Controlling;
        tokens["faction.name"] = faction?.Name ?? context.Controlling?.Name ?? "No Faction";
        tokens["faction.id"] = faction?.Id ?? context.Controlling?.Id ?? string.Empty;

        var npcMerchant = npc.MerchantId is not null
            ? merchants.FirstOrDefault(m => string.Equals(m.MerchantId, npc.MerchantId, StringComparison.OrdinalIgnoreCase))
            : null;
        var displayMerchant = npcMerchant ?? merchants.FirstOrDefault();
        tokens["merchant.name"] = displayMerchant?.Definition.Name ?? "local merchants";
        tokens["merchant.id"] = displayMerchant?.MerchantId ?? string.Empty;
        tokens["target.name"] = localPoi?.Name ?? context.Site.Name;
        tokens["target.id"] = localPoi?.SiteId ?? context.Site.SiteId;

        if (boundQuest is not null)
        {
            var questTokens = DescribeQuestTemplate(context, boundQuest, npcs, merchants, localPoi);
            foreach (var (key, value) in questTokens)
            {
                tokens[key] = value;
            }
        }
        else
        {
            tokens["quest.templateId"] = string.Empty;
            tokens["quest.title"] = "a local matter";
            tokens["quest.summary"] = "Local troubles need looking into.";
            tokens["quest.offer"] = "There is work to be done if you are willing.";
            tokens["quest.completion"] = "Thank you for your help.";
            tokens["quest.target"] = localPoi?.Name ?? context.Site.Name;
        }

        return tokens;
    }

    private static Dictionary<string, string> DescribeQuestTemplate(
        GenerationContext context,
        QuestTemplateDefinition quest,
        IReadOnlyList<GeneratedNpc> npcs,
        IReadOnlyList<GeneratedMerchant> merchants,
        OverlandSite? localPoi)
    {
        var slotLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? firstTargetName = null;
        string? firstTargetId = null;
        foreach (var selector in quest.TargetSelectors ?? Array.Empty<QuestTargetSelector>())
        {
            var (label, id) = selector.TargetKind switch
            {
                QuestTargetKind.Merchant => ResolveMerchantTarget(selector, merchants, context.Content),
                QuestTargetKind.NpcTemplate => ResolveNpcTemplateTarget(selector, npcs, context.Content),
                QuestTargetKind.Npc => (selector.NpcIds?.FirstOrDefault() ?? "a local contact", selector.NpcIds?.FirstOrDefault() ?? string.Empty),
                QuestTargetKind.Faction => ResolveFactionTarget(selector, context.WorldCivics),
                QuestTargetKind.Item => ResolveItemTarget(selector, context.Content),
                QuestTargetKind.Monster => ResolveMonsterTarget(selector, context.Content),
                QuestTargetKind.MonsterType => (selector.MonsterTypes?.FirstOrDefault() ?? "the beasts", selector.MonsterTypes?.FirstOrDefault() ?? string.Empty),
                QuestTargetKind.Region => (context.Theme?.Name ?? context.Map.WorldName, context.ThemeId),
                QuestTargetKind.Poi or QuestTargetKind.Site => (localPoi?.Name ?? context.Site.Name, localPoi?.SiteId ?? context.Site.SiteId),
                _ => (localPoi?.Name ?? "the frontier", localPoi?.SiteId ?? context.Site.SiteId),
            };
            slotLabels[selector.SlotId] = label;
            firstTargetName ??= label;
            firstTargetId ??= id;
        }

        var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["quest.templateId"] = quest.Id,
            ["quest.title"] = ResolveQuestText(quest.TitleTemplate, slotLabels, quest.Name),
            ["quest.summary"] = ResolveQuestText(quest.SummaryTemplate ?? quest.Description, slotLabels, quest.Description),
            ["quest.offer"] = ResolveQuestText(quest.OfferDialogueTemplate ?? quest.Description, slotLabels, quest.Description),
            ["quest.completion"] = ResolveQuestText(quest.CompletionDialogueTemplate ?? "Thank you for your help.", slotLabels, "Thank you for your help."),
        };

        tokens["quest.target"] = !string.IsNullOrWhiteSpace(firstTargetName)
            ? firstTargetName
            : localPoi?.Name ?? context.Site.Name;
        if (!string.IsNullOrWhiteSpace(firstTargetName))
        {
            tokens["target.name"] = firstTargetName;
            tokens["target.id"] = firstTargetId ?? string.Empty;
        }

        return tokens;
    }

    private static (string Label, string Id) ResolveMerchantTarget(
        QuestTargetSelector selector,
        IReadOnlyList<GeneratedMerchant> merchants,
        GameContent content)
    {
        if (selector.MerchantIds is { Count: > 0 })
        {
            var match = merchants.FirstOrDefault(m => selector.MerchantIds.Contains(m.ArchetypeId, StringComparer.OrdinalIgnoreCase) ||
                selector.MerchantIds.Contains(m.MerchantId, StringComparer.OrdinalIgnoreCase));
            if (match is not null)
            {
                return (match.Definition.Name, match.MerchantId);
            }

            var staticName = selector.MerchantIds
                .Where(id => content.Merchants.ContainsKey(id) || content.MerchantArchetypes.ContainsKey(id))
                .Select(id => content.Merchants.TryGetValue(id, out var merchant) ? merchant.Name : content.MerchantArchetypes[id].Name)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(staticName))
            {
                return (staticName!, selector.MerchantIds[0]);
            }
        }

        if (merchants.Count > 0)
        {
            return (merchants[0].Definition.Name, merchants[0].MerchantId);
        }

        return ("a local merchant", string.Empty);
    }

    private static (string Label, string Id) ResolveNpcTemplateTarget(
        QuestTargetSelector selector,
        IReadOnlyList<GeneratedNpc> npcs,
        GameContent content)
    {
        if (selector.NpcTemplateIds is { Count: > 0 })
        {
            var match = npcs.FirstOrDefault(n => selector.NpcTemplateIds.Contains(n.TemplateId, StringComparer.OrdinalIgnoreCase));
            if (match is not null)
            {
                return (match.Name, match.NpcId);
            }

            var templateName = selector.NpcTemplateIds
                .Where(id => content.NpcTemplates.ContainsKey(id))
                .Select(id => content.NpcTemplates[id].Name)
                .FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(templateName))
            {
                return (templateName!, selector.NpcTemplateIds[0]);
            }
        }

        if (npcs.Count > 0)
        {
            return (npcs[0].Name, npcs[0].NpcId);
        }

        return ("a local contact", string.Empty);
    }

    private static (string Label, string Id) ResolveFactionTarget(QuestTargetSelector selector, WorldCivics world)
    {
        if (selector.FactionIds is { Count: > 0 })
        {
            var match = world.Factions.FirstOrDefault(f => selector.FactionIds.Contains(f.Id, StringComparer.OrdinalIgnoreCase) ||
                selector.FactionIds.Contains(f.ArchetypeId, StringComparer.OrdinalIgnoreCase));
            if (match is not null)
            {
                return (match.Name, match.Id);
            }
        }

        if (world.Factions.Count > 0)
        {
            return (world.Factions[0].Name, world.Factions[0].Id);
        }

        return ("the local powers", string.Empty);
    }

    private static (string Label, string Id) ResolveItemTarget(QuestTargetSelector selector, GameContent content)
    {
        if (selector.ItemIds is { Count: > 0 })
        {
            var itemId = selector.ItemIds[0];
            var name = content.Items.TryGetValue(itemId, out var item) ? item.Name : itemId;
            return (name, itemId);
        }

        return ("the goods", string.Empty);
    }

    private static (string Label, string Id) ResolveMonsterTarget(QuestTargetSelector selector, GameContent content)
    {
        if (selector.MonsterIds is { Count: > 0 })
        {
            var monsterId = selector.MonsterIds[0];
            var name = content.Monsters.TryGetValue(monsterId, out var monster) ? monster.Name : monsterId;
            return (name, monsterId);
        }

        return ("the creatures", string.Empty);
    }

    private static string ResolveQuestText(string? template, Dictionary<string, string> slotLabels, string fallback)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return fallback;
        }

        var result = template;
        foreach (var (slotId, label) in slotLabels)
        {
            result = result.Replace($"{{{slotId}}}", label, StringComparison.OrdinalIgnoreCase);
        }

        return result;
    }

    private static DialogueDefinition InstantiateDialogue(
        DialogueArchetypeDefinition archetype,
        GeneratedNpc npc,
        Dictionary<string, string> tokens)
    {
        var preserveQuestTokens = archetype.RequiresQuestTemplate ||
                                  archetype.EligibleQuestTemplateCategories is { Count: > 0 } ||
                                  archetype.EligibleQuestTemplateIds is { Count: > 0 };
        var nodes = archetype.Nodes.Select(node => InstantiateNode(node, npc, tokens, preserveQuestTokens)).ToArray();
        return new DialogueDefinition(
            Id: $"civic-dialogue-{npc.NpcId}",
            Name: $"{npc.Name} - {archetype.Name}",
            Description: archetype.Description,
            NpcId: npc.NpcId,
            EntryNodeId: archetype.EntryNodeId,
            Nodes: nodes,
            EntryConditions: archetype.EntryConditions is null ? null : TransformCondition(archetype.EntryConditions, tokens, preserveQuestTokens),
            OnEnterEffects: archetype.OnEnterEffects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray(),
            OnExitEffects: archetype.OnExitEffects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray());
    }

    private static DialogueNodeDefinition InstantiateNode(
        DialogueNodeDefinition node,
        GeneratedNpc npc,
        Dictionary<string, string> tokens,
        bool preserveQuestTokens)
    {
        var speaker = Substitute(node.Speaker, tokens, preserveQuestTokens);
        if (string.IsNullOrWhiteSpace(speaker))
        {
            speaker = npc.Name;
        }

        return node with
        {
            Speaker = speaker,
            Text = Substitute(node.Text, tokens, preserveQuestTokens),
            OnEnterEffects = node.OnEnterEffects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray(),
            Choices = node.Choices?.Select(c => InstantiateChoice(c, tokens, preserveQuestTokens)).ToArray(),
        };
    }

    private static DialogueChoiceDefinition InstantiateChoice(
        DialogueChoiceDefinition choice,
        Dictionary<string, string> tokens,
        bool preserveQuestTokens)
    {
        var skillCheck = choice.SkillCheck is null
            ? null
            : choice.SkillCheck with
            {
                SuccessEffects = choice.SkillCheck.SuccessEffects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray(),
                FailureEffects = choice.SkillCheck.FailureEffects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray(),
            };
        return choice with
        {
            Text = Substitute(choice.Text, tokens, preserveQuestTokens),
            DisabledReason = choice.DisabledReason is null ? null : Substitute(choice.DisabledReason, tokens, preserveQuestTokens),
            Condition = choice.Condition is null ? null : TransformCondition(choice.Condition, tokens, preserveQuestTokens),
            Effects = choice.Effects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray(),
            SkillCheck = skillCheck,
        };
    }

    private static ConditionExpression TransformCondition(ConditionExpression condition, Dictionary<string, string> tokens, bool preserveQuestTokens)
        => condition with
        {
            Key = SubstituteNullable(condition.Key, tokens, preserveQuestTokens),
            TargetId = SubstituteNullable(condition.TargetId, tokens, preserveQuestTokens),
            SecondaryId = SubstituteNullable(condition.SecondaryId, tokens, preserveQuestTokens),
            StringValue = SubstituteNullable(condition.StringValue, tokens, preserveQuestTokens),
            Children = condition.Children?.Select(c => TransformCondition(c, tokens, preserveQuestTokens)).ToArray(),
            Child = condition.Child is null ? null : TransformCondition(condition.Child, tokens, preserveQuestTokens),
        };

    private static EffectAction TransformEffect(EffectAction effect, Dictionary<string, string> tokens, bool preserveQuestTokens)
        => effect with
        {
            Key = SubstituteNullable(effect.Key, tokens, preserveQuestTokens),
            TargetId = SubstituteNullable(effect.TargetId, tokens, preserveQuestTokens),
            SecondaryId = SubstituteNullable(effect.SecondaryId, tokens, preserveQuestTokens),
            StringValue = SubstituteNullable(effect.StringValue, tokens, preserveQuestTokens),
            Condition = effect.Condition is null ? null : TransformCondition(effect.Condition, tokens, preserveQuestTokens),
            ThenEffects = effect.ThenEffects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray(),
            ElseEffects = effect.ElseEffects?.Select(e => TransformEffect(e, tokens, preserveQuestTokens)).ToArray(),
        };

    private static string? SubstituteNullable(string? value, Dictionary<string, string> tokens, bool preserveQuestTokens = false)
        => value is null ? null : Substitute(value, tokens, preserveQuestTokens);

    private static string Substitute(string text, Dictionary<string, string> tokens, bool preserveQuestTokens = false)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{', StringComparison.Ordinal))
        {
            return text;
        }

        return TokenRegex.Replace(text, match =>
        {
            var token = match.Groups[1].Value;
            if (preserveQuestTokens && IsTalkTimeQuestToken(token))
            {
                return match.Value;
            }

            if (tokens.TryGetValue(token, out var value))
            {
                return value;
            }

            if (token.StartsWith("counter.", StringComparison.OrdinalIgnoreCase) ||
                token.StartsWith("speaker.", StringComparison.OrdinalIgnoreCase))
            {
                return match.Value;
            }

            return token.ToLowerInvariant() switch
            {
                "merchant.name" => "local merchants",
                "site.name" => "the frontier",
                "region.name" => "the frontier",
                "target.name" => "the frontier",
                "quest.title" => "a local matter",
                "quest.target" => "the frontier",
                "quest.summary" or "quest.offer" or "quest.completion" or "quest.templateId" => string.Empty,
                _ => match.Value,
            };
        });
    }

    private static bool IsTalkTimeQuestToken(string token)
    {
        var normalized = token.ToLowerInvariant();
        return normalized.StartsWith("quest.", StringComparison.Ordinal) ||
               normalized is "site.name" or "site.id" or "target.name" or "target.id" or "region.name" or "merchant.name";
    }

    private static string PickString(IReadOnlyList<string> values, ref RngState rng)
        => values[NextInt(ref rng, 0, values.Count - 1)];

    private static int NextInt(ref RngState rng, int minInclusive, int maxInclusive)
    {
        if (maxInclusive <= minInclusive)
        {
            return minInclusive;
        }

        var (value, next) = rng.NextInt(minInclusive, maxInclusive);
        rng = next;
        return value;
    }

    private sealed record GenerationContext(
        ulong WorldSeed,
        OverlandMap Map,
        OverlandSite Site,
        GeneratedSettlement Settlement,
        GameContent Content,
        WorldCivics WorldCivics,
        SettlementCivics Civics,
        int Tier,
        int DangerTier,
        string ThemeId,
        WorldgenThemeDefinition? Theme,
        HashSet<string> ThemeTags,
        HashSet<string> WorldBiomes,
        GeneratedFaction? Controlling,
        EconomyArchetypeDefinition? EconomyArchetype,
        string SceneId);
}

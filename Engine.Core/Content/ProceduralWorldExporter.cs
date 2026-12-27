// <copyright file="ProceduralWorldExporter.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

/// <summary>Input describing a generated procedural world to materialize as a standalone authored Campaign pack.</summary>
/// <param name="WorldState">Persisted procedural world state (seed, theme, preset, generation options).</param>
/// <param name="Content">Composed GameContent containing base rules and generator pack content.</param>
/// <param name="WorldName">Player-facing world name for the exported pack and generated world.</param>
/// <param name="PackId">Optional explicit pack id; derived deterministically from world name and seed when null.</param>
/// <param name="PackVersion">Optional pack SemVer; defaults to "1.0.0".</param>
/// <param name="SourceGeneratorPackId">Optional source Generator Pack id recorded as provenance metadata.</param>
public sealed record ProceduralWorldExportRequest(
    ProceduralWorldState WorldState,
    GameContent Content,
    string WorldName,
    string? PackId = null,
    string? PackVersion = null,
    string? SourceGeneratorPackId = null);

/// <summary>Result of materializing and exporting a procedural world into a deterministic .3drpgpack archive.</summary>
/// <param name="Success">Whether export completed successfully.</param>
/// <param name="ArchiveBytes">Deterministic archive bytes (empty on failure).</param>
/// <param name="Manifest">Exported pack manifest (null on failure).</param>
/// <param name="PackId">Resolved pack id.</param>
/// <param name="ArchiveHash">Lowercase SHA-256 hex hash of <paramref name="ArchiveBytes"/>.</param>
/// <param name="SceneCount">Number of exported scenes.</param>
/// <param name="FactionCount">Number of exported generated factions.</param>
/// <param name="JurisdictionCount">Number of exported generated jurisdictions.</param>
/// <param name="EconomyPolicyCount">Number of exported generated economy policies.</param>
/// <param name="MerchantCount">Number of exported generated merchants.</param>
/// <param name="DialogueCount">Number of exported generated dialogue graphs.</param>
/// <param name="WorldNpcCount">Number of generated NPCs declared in the synthesized world state.</param>
/// <param name="EncounterTableCount">Number of referenced encounter tables copied from source content.</param>
/// <param name="Warnings">Non-fatal generation warnings (for example deterministic fallback usage).</param>
/// <param name="Errors">Blocking export errors.</param>
public sealed record ProceduralWorldExportResult(
    bool Success,
    byte[] ArchiveBytes,
    ContentPackManifest? Manifest,
    string? PackId,
    string? ArchiveHash,
    int SceneCount,
    int FactionCount,
    int JurisdictionCount,
    int EconomyPolicyCount,
    int MerchantCount,
    int DialogueCount,
    int WorldNpcCount,
    int EncounterTableCount,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<PackValidationError> Errors);

/// <summary>
/// Headless pure Engine.Core exporter that materializes a procedural world into a self-contained,
/// editable authored Campaign .3drpgpack archive. Output is byte-for-byte deterministic.
/// </summary>
public static class ProceduralWorldExporter
{
    private const string DefaultPackVersion = "1.0.0";

    /// <summary>Exports a procedural world into deterministic .3drpgpack archive bytes.</summary>
    /// <param name="request">Export request describing the world, content, name, and optional pack metadata.</param>
    /// <returns>Export result including archive bytes, manifest, hash, counts, warnings, and errors.</returns>
    public static ProceduralWorldExportResult Export(ProceduralWorldExportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var warnings = new List<string>();
        var errors = new List<PackValidationError>();
        var worldName = string.IsNullOrWhiteSpace(request.WorldName) ? "Generated World" : request.WorldName.Trim();
        if (request.WorldState is null)
        {
            errors.Add(new PackValidationError("missing_world_state", "Procedural world state is required."));
            return Failure(null, warnings, errors);
        }

        if (request.Content is null)
        {
            errors.Add(new PackValidationError("missing_content", "Composed game content is required."));
            return Failure(null, warnings, errors);
        }

        if (string.IsNullOrWhiteSpace(request.WorldState.ThemeId) ||
            !request.Content.WorldgenThemes.ContainsKey(request.WorldState.ThemeId))
        {
            errors.Add(new PackValidationError(
                "unknown_theme",
                $"Worldgen theme '{request.WorldState.ThemeId}' was not found in composed content."));
            return Failure(request.PackId, warnings, errors);
        }

        var packId = string.IsNullOrWhiteSpace(request.PackId)
            ? BuildDefaultPackId(worldName, request.WorldState.WorldSeed)
            : request.PackId.Trim();
        if (string.IsNullOrWhiteSpace(packId))
        {
            errors.Add(new PackValidationError("invalid_pack_id", "Pack id cannot be empty."));
            return Failure(packId, warnings, errors);
        }

        var packVersion = string.IsNullOrWhiteSpace(request.PackVersion) ? DefaultPackVersion : request.PackVersion.Trim();
        var state = request.WorldState;
        var content = request.Content;
        OverlandMap map;
        WorldCivics worldCivics;
        try
        {
            map = OverlandGenerator.Generate(
                state.WorldSeed,
                content,
                state.ThemeId,
                state.GenerationOptions,
                state.PresetId,
                worldName);
            if (!string.IsNullOrWhiteSpace(state.StartingSiteId) &&
                map.Sites.TryGetValue(state.StartingSiteId, out var chosenStart) &&
                chosenStart.IsSettlement)
            {
                map = map.WithStartingSite(chosenStart.SiteId);
            }

            worldCivics = CivicsGenerator.GenerateWorldCivics(state.WorldSeed, map, content);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            errors.Add(new PackValidationError("world_generation_failed", ex.Message));
            return Failure(packId, warnings, errors);
        }

        var startingSite = map.GetStartingSite();
        if (startingSite is null)
        {
            errors.Add(new PackValidationError("missing_starting_site", "Generated overland map has no starting settlement."));
            return Failure(packId, warnings, errors);
        }

        var scenes = new SortedDictionary<string, SceneDefinition>(StringComparer.Ordinal);
        var factions = new SortedDictionary<string, FactionDefinition>(StringComparer.Ordinal);
        var jurisdictions = new SortedDictionary<string, JurisdictionDefinition>(StringComparer.Ordinal);
        var economyPolicies = new SortedDictionary<string, EconomyPolicyDefinition>(StringComparer.Ordinal);
        var merchants = new SortedDictionary<string, MerchantDefinition>(StringComparer.Ordinal);
        var dialogues = new SortedDictionary<string, DialogueDefinition>(StringComparer.Ordinal);
        var npcs = new SortedDictionary<string, WorldNpcDefinition>(StringComparer.Ordinal);
        var regions = new SortedDictionary<string, WorldRegionDefinition>(StringComparer.Ordinal);

        foreach (var generatedFaction in worldCivics.Factions)
        {
            factions[generatedFaction.Id] = generatedFaction.Definition;
        }

        foreach (var site in map.Sites.Values.OrderBy(s => s.SiteId, StringComparer.Ordinal))
        {
            if (site.IsSettlement)
            {
                var settlementResult = SettlementGenerator.GenerateForSite(map, site, content);
                AddFallbackWarning("Settlement", site.SiteId, settlementResult, warnings);
                var settlement = settlementResult.Value;
                scenes[settlement.Scene.Id] = settlement.Scene;
                try
                {
                    var settlementCivics = CivicsGenerator.GenerateSettlementCivics(worldCivics, site, content, site.IsStartingSite);
                    jurisdictions[settlementCivics.Jurisdiction.Id] = settlementCivics.Jurisdiction;
                    economyPolicies[settlementCivics.EconomyPolicy.Id] = settlementCivics.EconomyPolicy;
                    var populace = PopulaceGenerator.GenerateSettlementPopulace(
                        state.WorldSeed,
                        map,
                        site,
                        settlement,
                        content,
                        worldCivics,
                        settlementCivics);
                    foreach (var npc in populace.Npcs)
                    {
                        npcs[npc.NpcId] = npc.Definition;
                    }

                    foreach (var merchant in populace.Merchants)
                    {
                        merchants[merchant.MerchantId] = merchant.Definition;
                        var regionId = merchant.Definition.RegionId;
                        if (!string.IsNullOrWhiteSpace(regionId) && !regions.ContainsKey(regionId))
                        {
                            regions[regionId] = new WorldRegionDefinition(
                                regionId,
                                site.Name,
                                "stable",
                                new[] { "stable", "contested", "secured", "overrun" },
                                new[] { settlement.Scene.Id });
                        }
                    }

                    foreach (var dialogue in populace.Dialogues)
                    {
                        dialogues[dialogue.DialogueId] = SanitizeDialogueForExport(dialogue.Definition, site.Name);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
                {
                    errors.Add(new PackValidationError(
                        "settlement_materialization_failed",
                        $"Site '{site.SiteId}': {ex.Message}"));
                }
            }
            else
            {
                var generatedResult = DungeonGenerator.GenerateForSite(map, site, content);
                AddFallbackWarning("Adventure site", site.SiteId, generatedResult, warnings);
                scenes[generatedResult.Value.Scene.Id] = generatedResult.Value.Scene;
            }
        }

        if (errors.Count > 0)
        {
            return Failure(packId, warnings, errors);
        }

        var startingSceneId = startingSite.IsSettlement
            ? $"scene-{startingSite.SiteId}"
            : startingSite.SiteId;
        if (!scenes.ContainsKey(startingSceneId))
        {
            errors.Add(new PackValidationError(
                "missing_starting_scene",
                $"Starting scene '{startingSceneId}' was not materialized."));
            return Failure(packId, warnings, errors);
        }

        var encounterTables = CollectReferencedEncounterTables(content, scenes.Values);
        var flags = new SortedDictionary<string, WorldFlagDefinition>(StringComparer.Ordinal);
        var counters = new SortedDictionary<string, WorldCounterDefinition>(StringComparer.Ordinal);
        var variables = new SortedDictionary<string, WorldVariableDefinition>(StringComparer.Ordinal);
        var discoveries = new SortedDictionary<string, WorldDiscoveryDefinition>(StringComparer.Ordinal);
        foreach (var dialogue in dialogues.Values)
        {
            CollectEffectDeclarations(
                dialogue.OnEnterEffects,
                flags,
                counters,
                variables,
                regions,
                discoveries);
            CollectEffectDeclarations(
                dialogue.OnExitEffects,
                flags,
                counters,
                variables,
                regions,
                discoveries);
            foreach (var node in dialogue.Nodes)
            {
                CollectEffectDeclarations(
                    node.OnEnterEffects,
                    flags,
                    counters,
                    variables,
                    regions,
                    discoveries);
                if (node.Choices is null)
                {
                    continue;
                }

                foreach (var choice in node.Choices)
                {
                    CollectEffectDeclarations(
                        choice.Effects,
                        flags,
                        counters,
                        variables,
                        regions,
                        discoveries);
                    if (choice.SkillCheck is not null)
                    {
                        CollectEffectDeclarations(
                            choice.SkillCheck.SuccessEffects,
                            flags,
                            counters,
                            variables,
                            regions,
                            discoveries);
                        CollectEffectDeclarations(
                            choice.SkillCheck.FailureEffects,
                            flags,
                            counters,
                            variables,
                            regions,
                            discoveries);
                    }
                }
            }
        }

        var worldStateId = $"{packId}-world";
        var worldCatalog = new WorldStateCatalogDefinition(
            Id: worldStateId,
            Name: $"{worldName} World State",
            Description: $"Materialized authored world state exported from procedural seed {state.WorldSeed}.",
            Namespace: "generated",
            Flags: flags.Values.ToArray(),
            Counters: counters.Values.ToArray(),
            Variables: variables.Values.ToArray(),
            Factions: worldCivics.Factions
                .OrderBy(f => f.Id, StringComparer.Ordinal)
                .Select(f => new WorldFactionDefinition(
                    f.Definition.Id,
                    f.Definition.Name,
                    f.Definition.ReputationScale?.DefaultValue ?? 0,
                    f.Definition.Description,
                    f.Definition.ReputationScale?.MinValue,
                    f.Definition.ReputationScale?.MaxValue))
                .ToArray(),
            Npcs: npcs.Values.ToArray(),
            Regions: regions.Values.ToArray(),
            Version: 1,
            Discoveries: discoveries.Values.ToArray(),
            Migrations: null);

        var manifest = new ContentPackManifest(
            Id: packId,
            Name: $"{worldName} (Generated World)",
            Description: $"Standalone authored export of generated world '{worldName}' (seed {state.WorldSeed}, theme {state.ThemeId}).",
            Kind: PackKind.Campaign,
            Version: packVersion,
            MinEngineVersion: CoreProtectedContent.CurrentEngineVersion,
            Dependencies: new[] { new PackDependency(CoreProtectedContent.DefaultBasePackId, ">=1.0.0") },
            ContentHash: null,
            Author: "3DRPG Procedural World Exporter",
            Homepage: null,
            UpdateUrl: null,
            Changelog: null,
            Removals: null,
            Campaign: new CampaignMetadata(
                WorldMode: WorldMode.Authored,
                StartingSceneId: startingSceneId,
                InitialWorldStateId: worldStateId,
                WorldgenThemeIds: null,
                WorldgenPresets: null,
                RecommendedLevelRange: new LevelRange(1, 5),
                DefaultRuleVariants: new RuleVariantDefaults(),
                AllowVaultImport: true,
                AllowedImportLevelRange: new LevelRange(1, 20),
                Tags: new[] { "generated-world", "procedural-export", state.ThemeId },
                GeneratedWorldOrigin: new GeneratedWorldOriginDefinition(
                    worldName,
                    state.WorldSeed,
                    state.ThemeId,
                    state.PresetId,
                    state.GeneratorVersion,
                    request.SourceGeneratorPackId)),
            Mod: null);

        var settings = CreateExportJsonSettings();
        var entries = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        AddJsonEntry(entries, "pack.json", manifest, settings);
        foreach (var scene in scenes)
        {
            AddJsonEntry(entries, $"Scenes/{FileNameForId(scene.Key)}.json", scene.Value, settings);
        }

        foreach (var faction in factions)
        {
            AddJsonEntry(entries, $"Factions/{FileNameForId(faction.Key)}.json", faction.Value, settings);
        }

        foreach (var jurisdiction in jurisdictions)
        {
            AddJsonEntry(entries, $"Jurisdictions/{FileNameForId(jurisdiction.Key)}.json", jurisdiction.Value, settings);
        }

        foreach (var economyPolicy in economyPolicies)
        {
            AddJsonEntry(entries, $"EconomyPolicies/{FileNameForId(economyPolicy.Key)}.json", economyPolicy.Value, settings);
        }

        foreach (var merchant in merchants)
        {
            AddJsonEntry(entries, $"Merchants/{FileNameForId(merchant.Key)}.json", merchant.Value, settings);
        }

        foreach (var dialogue in dialogues)
        {
            AddJsonEntry(entries, $"Dialogues/{FileNameForId(dialogue.Key)}.json", dialogue.Value, settings);
        }

        foreach (var encounterTable in encounterTables)
        {
            AddJsonEntry(entries, $"EncounterTables/{FileNameForId(encounterTable.Key)}.json", encounterTable.Value, settings);
        }

        AddJsonEntry(entries, $"WorldStates/{FileNameForId(worldStateId)}.json", worldCatalog, settings);

        var archiveBytes = ContentPackLoader.CreateArchiveBytes(entries);
        var hash = Convert.ToHexString(SHA256.HashData(archiveBytes)).ToLowerInvariant();
        return new ProceduralWorldExportResult(
            Success: true,
            ArchiveBytes: archiveBytes,
            Manifest: manifest,
            PackId: packId,
            ArchiveHash: hash,
            SceneCount: scenes.Count,
            FactionCount: factions.Count,
            JurisdictionCount: jurisdictions.Count,
            EconomyPolicyCount: economyPolicies.Count,
            MerchantCount: merchants.Count,
            DialogueCount: dialogues.Count,
            WorldNpcCount: npcs.Count,
            EncounterTableCount: encounterTables.Count,
            Warnings: warnings,
            Errors: errors);
    }

    /// <summary>Exports a procedural world and writes the deterministic .3drpgpack archive to disk.</summary>
    /// <param name="request">Export request.</param>
    /// <param name="outputPath">Destination .3drpgpack path.</param>
    /// <returns>Export result including archive bytes, manifest, hash, counts, warnings, and errors.</returns>
    public static ProceduralWorldExportResult ExportToFile(ProceduralWorldExportRequest request, string outputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        var result = Export(request);
        if (!result.Success)
        {
            return result;
        }

        var parent = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        File.WriteAllBytes(outputPath, result.ArchiveBytes);
        return result;
    }

    private static ProceduralWorldExportResult Failure(
        string? packId,
        IReadOnlyList<string> warnings,
        IReadOnlyList<PackValidationError> errors)
        => new(
            Success: false,
            ArchiveBytes: Array.Empty<byte>(),
            Manifest: null,
            PackId: packId,
            ArchiveHash: null,
            SceneCount: 0,
            FactionCount: 0,
            JurisdictionCount: 0,
            EconomyPolicyCount: 0,
            MerchantCount: 0,
            DialogueCount: 0,
            WorldNpcCount: 0,
            EncounterTableCount: 0,
            Warnings: warnings,
            Errors: errors);

    private static string BuildDefaultPackId(string worldName, ulong worldSeed)
    {
        var lowered = worldName.Trim().ToLowerInvariant();
        var builder = new StringBuilder(lowered.Length);
        var previousDash = false;
        foreach (var ch in lowered)
        {
            if (char.IsLetterOrDigit(ch) && ch < 128)
            {
                builder.Append(ch);
                previousDash = false;
            }
            else if (!previousDash && builder.Length > 0)
            {
                builder.Append('-');
                previousDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        if (string.IsNullOrEmpty(slug))
        {
            slug = "world";
        }

        if (slug.Length > 28)
        {
            slug = slug[..28].Trim('-');
            if (string.IsNullOrEmpty(slug))
            {
                slug = "world";
            }
        }

        return $"generated-{slug}-{worldSeed.ToString(CultureInfo.InvariantCulture)}";
    }

    private static void AddFallbackWarning<T>(
        string kind,
        string siteId,
        ProceduralGenerationResult<T> result,
        List<string> warnings)
    {
        if (!result.UsedFallback)
        {
            return;
        }

        var detail = result.Issues.Count > 0
            ? string.Join("; ", result.Issues.Select(i => i.Message))
            : "validation fallback";
        warnings.Add($"{kind} '{siteId}' used deterministic fallback generation ({detail}).");
    }

    private static SortedDictionary<string, EncounterTableDefinition> CollectReferencedEncounterTables(
        GameContent content,
        IEnumerable<SceneDefinition> scenes)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var scene in scenes)
        {
            if (!string.IsNullOrWhiteSpace(scene.EncounterTableId))
            {
                ids.Add(scene.EncounterTableId);
            }

            foreach (var trigger in scene.Triggers)
            {
                if (trigger.Effect.StartsWith("roll-encounter:", StringComparison.OrdinalIgnoreCase))
                {
                    var tableId = trigger.Effect["roll-encounter:".Length..];
                    if (!string.IsNullOrWhiteSpace(tableId))
                    {
                        ids.Add(tableId);
                    }
                }
            }
        }

        var result = new SortedDictionary<string, EncounterTableDefinition>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            if (content.EncounterTables.TryGetValue(id, out var table))
            {
                result[id] = table;
            }
        }

        return result;
    }

    private static void CollectEffectDeclarations(
        IReadOnlyList<EffectAction>? effects,
        SortedDictionary<string, WorldFlagDefinition> flags,
        SortedDictionary<string, WorldCounterDefinition> counters,
        SortedDictionary<string, WorldVariableDefinition> variables,
        SortedDictionary<string, WorldRegionDefinition> regions,
        SortedDictionary<string, WorldDiscoveryDefinition> discoveries)
    {
        if (effects is null)
        {
            return;
        }

        foreach (var effect in effects)
        {
            switch (effect.Kind)
            {
                case EffectKind.SetFlag or EffectKind.ToggleFlag:
                    if (!string.IsNullOrWhiteSpace(effect.Key) && !flags.ContainsKey(effect.Key))
                    {
                        flags[effect.Key] = new WorldFlagDefinition(
                            effect.Key,
                            false,
                            "Declared by generated dialogue.",
                            WorldStateVisibility.Party);
                    }

                    break;

                case EffectKind.SetCounter or EffectKind.AddCounter:
                    if (!string.IsNullOrWhiteSpace(effect.Key) && !counters.ContainsKey(effect.Key))
                    {
                        counters[effect.Key] = new WorldCounterDefinition(
                            effect.Key,
                            effect.Kind == EffectKind.SetCounter ? effect.IntValue ?? 0 : 0,
                            "Declared by generated dialogue.",
                            null,
                            null,
                            WorldStateVisibility.Party);
                    }

                    break;

                case EffectKind.SetVariable:
                    if (!string.IsNullOrWhiteSpace(effect.Key) && !variables.ContainsKey(effect.Key))
                    {
                        variables[effect.Key] = new WorldVariableDefinition(
                            effect.Key,
                            effect.StringValue ?? string.Empty,
                            "Declared by generated dialogue.",
                            null,
                            WorldStateVisibility.Party);
                    }

                    break;

                case EffectKind.SetRegionState:
                    if (!string.IsNullOrWhiteSpace(effect.TargetId) && !regions.ContainsKey(effect.TargetId))
                    {
                        var stateValue = string.IsNullOrWhiteSpace(effect.StringValue) ? "stable" : effect.StringValue;
                        regions[effect.TargetId] = new WorldRegionDefinition(
                            effect.TargetId,
                            effect.TargetId,
                            stateValue,
                            new[] { stateValue },
                            null);
                    }

                    break;

                case EffectKind.MarkDiscovery:
                    if (!string.IsNullOrWhiteSpace(effect.TargetId) && !discoveries.ContainsKey(effect.TargetId))
                    {
                        discoveries[effect.TargetId] = new WorldDiscoveryDefinition(effect.TargetId, effect.TargetId);
                    }

                    break;
            }

            CollectEffectDeclarations(effect.ThenEffects, flags, counters, variables, regions, discoveries);
            CollectEffectDeclarations(effect.ElseEffects, flags, counters, variables, regions, discoveries);
        }
    }

    private static DialogueDefinition SanitizeDialogueForExport(DialogueDefinition definition, string settlementName)
    {
        var fallbackSiteName = string.IsNullOrWhiteSpace(settlementName) ? "the frontier" : settlementName;
        return definition with
        {
            Nodes = definition.Nodes.Select(node => node with
            {
                Speaker = SanitizeDialogueText(node.Speaker, fallbackSiteName),
                Text = SanitizeDialogueText(node.Text, fallbackSiteName),
                Choices = node.Choices?.Select(choice => choice with
                {
                    Text = SanitizeDialogueText(choice.Text, fallbackSiteName),
                    DisabledReason = choice.DisabledReason is null
                        ? null
                        : SanitizeDialogueText(choice.DisabledReason, fallbackSiteName),
                }).ToArray(),
            }).ToArray(),
        };
    }

    private static string SanitizeDialogueText(string text, string fallbackSiteName)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{', StringComparison.Ordinal))
        {
            return text;
        }

        return Regex.Replace(text, @"\{([^{}]+)\}", match =>
        {
            var token = match.Groups[1].Value.Trim();
            return token.ToLowerInvariant() switch
            {
                "quest.title" or "quest.name" => "a local contract",
                "quest.offer" => "There is work for capable hands.",
                "quest.summary" => "Ask for the details.",
                "quest.completion" => "Thank you for your help.",
                "quest.target" => "the frontier",
                "quest.templateid" => string.Empty,
                "site.name" => fallbackSiteName,
                "site.id" => string.Empty,
                "target.name" => "the frontier",
                "target.id" => string.Empty,
                "merchant.name" => "local merchants",
                _ => match.Value,
            };
        });
    }

    private static JsonSerializerSettings CreateExportJsonSettings()
    {
        var settings = JsonContentLoader.CreateSettings();
        settings.Formatting = Formatting.Indented;
        settings.ContractResolver = new CamelCasePropertyNamesContractResolver
        {
            NamingStrategy = new CamelCaseNamingStrategy
            {
                ProcessDictionaryKeys = false,
                OverrideSpecifiedNames = true,
            },
        };
        var existingEnumConverter = settings.Converters.OfType<StringEnumConverter>().FirstOrDefault();
        if (existingEnumConverter is not null)
        {
            settings.Converters.Remove(existingEnumConverter);
        }

        settings.Converters.Add(new StringEnumConverter(new CamelCaseNamingStrategy()));
        return settings;
    }

    private static void AddJsonEntry(
        IDictionary<string, byte[]> entries,
        string entryName,
        object value,
        JsonSerializerSettings settings)
    {
        var json = JsonConvert.SerializeObject(value, settings) + "\n";
        entries[entryName] = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);
    }

    private static string FileNameForId(string id)
    {
        var cleaned = Regex.Replace(id, "[^A-Za-z0-9._-]", "_");
        return string.IsNullOrWhiteSpace(cleaned) ? "entry" : cleaned;
    }
}

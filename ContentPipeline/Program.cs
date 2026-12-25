// <copyright file="Program.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Engine.Core.Content;
using Engine.Core.Rules;
using MessagePack;
using NJsonSchema;

namespace ContentPipeline;

/// <summary>
/// Content Pipeline - compiles JSON content to MessagePack for release builds.
/// Runs as MSBuild target during build.
/// </summary>
internal static class Program
{
    private static readonly string[] ContentTypes = new[]
    {
        "Classes",
        "Species",
        "Spells",
        "Items",
        "Monsters",
        "Backgrounds",
        "Feats",
        "Skills",
        "Languages",
        "Conditions",
        "Scenes",
        "LightSources",
        "Traps",
        "EncounterTables",
        "Hazards",
        "WorldStates",
        "Dialogues",
        "Quests",
        "Localizations",
        "Factions",
        "Crimes",
        "Jurisdictions",
        "Merchants",
        "Services",
        "CraftingRecipes",
        "EconomyPolicies",
        "WorldgenThemes",
        "QuestTemplates",
        "LootTables",
        "NpcTemplates",
        "NameTables",
        "NameCultures",
        "FactionArchetypes",
        "JurisdictionArchetypes",
        "EconomyArchetypes",
        "MerchantArchetypes",
        "DialogueArchetypes"
    };

    private static readonly Dictionary<string, string> SchemaFiles = new Dictionary<string, string>
    {
        ["Classes"] = "class.schema.json",
        ["Species"] = "species.schema.json",
        ["Spells"] = "spell.schema.json",
        ["Items"] = "item.schema.json",
        ["Monsters"] = "monster.schema.json",
        ["Backgrounds"] = "background.schema.json",
        ["Feats"] = "feat.schema.json",
        ["Skills"] = "skill.schema.json",
        ["Languages"] = "language.schema.json",
        ["Conditions"] = "condition.schema.json",
        ["Scenes"] = "scene.schema.json",
        ["LightSources"] = "light-source.schema.json",
        ["Traps"] = "trap.schema.json",
        ["EncounterTables"] = "encounter-table.schema.json",
        ["Hazards"] = "hazard.schema.json",
        ["WorldStates"] = "world-state.schema.json",
        ["Dialogues"] = "dialogue.schema.json",
        ["Quests"] = "quest.schema.json",
        ["Localizations"] = "localization.schema.json",
        ["Factions"] = "faction.schema.json",
        ["Crimes"] = "crime.schema.json",
        ["Jurisdictions"] = "jurisdiction.schema.json",
        ["Merchants"] = "merchant.schema.json",
        ["Services"] = "service.schema.json",
        ["CraftingRecipes"] = "crafting-recipe.schema.json",
        ["EconomyPolicies"] = "economy-policy.schema.json",
        ["WorldgenThemes"] = "worldgen-theme.schema.json",
        ["QuestTemplates"] = "quest-template.schema.json",
        ["LootTables"] = "loot-table.schema.json",
        ["NpcTemplates"] = "npc-template.schema.json",
        ["NameTables"] = "name-table.schema.json",
        ["NameCultures"] = "name-culture.schema.json",
        ["FactionArchetypes"] = "faction-archetype.schema.json",
        ["JurisdictionArchetypes"] = "jurisdiction-archetype.schema.json",
        ["EconomyArchetypes"] = "economy-archetype.schema.json",
        ["MerchantArchetypes"] = "merchant-archetype.schema.json",
        ["DialogueArchetypes"] = "dialogue-archetype.schema.json"
    };

    /// <summary>
    /// Main entry point.
    /// </summary>
    /// <param name="args">Command line arguments.</param>
    /// <returns>Exit code (0 = success, 1 = failure).</returns>
    public static async Task<int> Main(string[] args)
    {
        var contentRoot = args.Length > 0
            ? args[0]
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Content"));
        var outputDir = args.Length > 1
            ? args[1]
            : Path.Combine(contentRoot, "Compiled");
        var schemasDir = Path.Combine(contentRoot, "Schemas");
        var devMode = args.Contains("--dev");

        Console.WriteLine("Content Pipeline");
        Console.WriteLine($"  Content Root: {contentRoot}");
        Console.WriteLine($"  Output Dir:   {outputDir}");
        Console.WriteLine($"  Schemas Dir:  {schemasDir}");
        Console.WriteLine($"  Dev Mode:     {devMode}");

        try
        {
            // Load schemas
            var schemas = new Dictionary<string, JsonSchema>();
            foreach (var kvp in SchemaFiles)
            {
                var schemaPath = Path.Combine(schemasDir, kvp.Value);
                if (!File.Exists(schemaPath))
                {
                    Console.Error.WriteLine($"Schema not found: {schemaPath}");
                    return 1;
                }

                schemas[kvp.Key] = await JsonSchema.FromFileAsync(schemaPath);
                Console.WriteLine($"Loaded schema: {kvp.Key}");
            }

            // Multi-pack layout (Content/Base/pack.json, Content/Campaigns/*, Content/Mods/*)
            var baseManifestPath = Path.Combine(contentRoot, "Base", "pack.json");
            if (File.Exists(baseManifestPath))
            {
                return await RunMultiPackPipelineAsync(contentRoot, outputDir, schemasDir, schemas, devMode);
            }

            // Process each content type (legacy flat layout)
            var allContent = new Dictionary<string, JsonElement>();
            var allErrors = new List<string>();

            foreach (var type in ContentTypes)
            {
                var typeDir = Path.Combine(contentRoot, type);
                if (!Directory.Exists(typeDir))
                {
                    Console.WriteLine($"Content directory not found (skipping): {typeDir}");
                    continue;
                }

                var files = Directory.GetFiles(typeDir, "*.json");
                Console.WriteLine($"Processing {files.Length} files in {type}...");

                foreach (var file in files)
                {
                    try
                    {
                        var json = await File.ReadAllTextAsync(file);
                        var schema = schemas[type];
                        var validationErrors = schema.Validate(json);

                        if (validationErrors.Count > 0)
                        {
                            foreach (var err in validationErrors)
                            {
                                allErrors.Add($"{type}/{Path.GetFileName(file)}: {err.Kind} - {err.Property} - {err}");
                            }

                            continue;
                        }

                        // Store for cross-reference validation
                        var parsed = JsonSerializer.Deserialize<JsonElement>(json);
                        allContent[$"{type}/{Path.GetFileNameWithoutExtension(file)}"] = parsed;
                        Console.WriteLine($"  Validated: {Path.GetFileName(file)}");
                    }
                    catch (Exception ex)
                    {
                        allErrors.Add($"{type}/{Path.GetFileName(file)}: {ex.Message}");
                    }
                }
            }

            // Cross-reference validation
            Console.WriteLine("Running cross-reference validation...");
            var crossRefErrors = ValidateCrossReferences(allContent);
            allErrors.AddRange(crossRefErrors);

            if (allErrors.Count == 0)
            {
                Console.WriteLine("Running dialogue, quest graph, world-state, faction/guild, crime/justice, merchant/economy, and procedural content validation...");
                var loader = new JsonContentLoader(contentRoot);
                var loadedContent = await loader.LoadAsync();
                allErrors.AddRange(DialogueQuestContentValidator.Validate(loadedContent));
                allErrors.AddRange(FactionGuildContentValidator.Validate(loadedContent));
                allErrors.AddRange(CrimeJusticeContentValidator.Validate(loadedContent));
                allErrors.AddRange(MerchantEconomyContentValidator.Validate(loadedContent));
                allErrors.AddRange(ProceduralContentValidator.Validate(loadedContent));
            }

            if (allErrors.Count > 0)
            {
                Console.Error.WriteLine("\nVALIDATION ERRORS:");
                foreach (var err in allErrors)
                {
                    Console.Error.WriteLine($"  {err}");
                }

                return 1;
            }

            Console.WriteLine("\nAll validation passed!");

            if (!devMode)
            {
                // Compile to MessagePack
                Console.WriteLine("Compiling to MessagePack...");
                Directory.CreateDirectory(outputDir);

                // Serialize each content type to MessagePack
                foreach (var type in ContentTypes)
                {
                    var typeContent = allContent
                        .Where(kvp => kvp.Key.StartsWith(type + "/"))
                        .ToDictionary(kvp => kvp.Key.Split('/')[1], kvp => (object?)JsonElementToNative(kvp.Value));

                    if (typeContent.Count == 0)
                    {
                        continue;
                    }

                    var outputPath = Path.Combine(outputDir, $"{type.ToLowerInvariant()}.msgpack");
                    var bytes = MessagePackSerializer.Serialize(typeContent);
                    await File.WriteAllBytesAsync(outputPath, bytes);
                    Console.WriteLine($"  Wrote {typeContent.Count} {type} to {outputPath}");
                }

                // Write manifest
                var manifest = new
                {
                    Version = new { Major = 1, Minor = 0, Patch = 0 },
                    GeneratedAt = DateTime.UtcNow,
                    ContentTypes = ContentTypes
                        .Where(t => allContent.Any(k => k.Key.StartsWith(t + "/")))
                        .ToArray(),
                    FileHashes = ContentTypes
                        .Where(t => File.Exists(Path.Combine(outputDir, $"{t.ToLowerInvariant()}.msgpack")))
                        .ToDictionary(t => t, t => ComputeHash(Path.Combine(outputDir, $"{t.ToLowerInvariant()}.msgpack")))
                };

                var manifestPath = Path.Combine(outputDir, "manifest.json");
                await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
                Console.WriteLine($"  Wrote manifest to {manifestPath}");
            }
            else
            {
                Console.WriteLine("Dev mode: skipping MessagePack compilation (hot reload enabled)");
            }

            Console.WriteLine("\nContent pipeline completed successfully!");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fatal error: {ex}");
            return 1;
        }
    }

    private static async Task<int> RunMultiPackPipelineAsync(
        string contentRoot,
        string outputDir,
        string schemasDir,
        Dictionary<string, JsonSchema> schemas,
        bool devMode)
    {
        var packSchemaPath = Path.Combine(schemasDir, "pack.schema.json");
        if (!File.Exists(packSchemaPath))
        {
            Console.Error.WriteLine($"Pack schema not found: {packSchemaPath}");
            return 1;
        }

        var packSchema = await JsonSchema.FromFileAsync(packSchemaPath);
        Console.WriteLine("Loaded schema: PackManifest");

        var discovered = ContentPackLoader.DiscoverBuiltInPacks(contentRoot);
        if (discovered.Count == 0)
        {
            Console.Error.WriteLine($"No built-in packs found under {contentRoot}");
            return 1;
        }

        var allErrors = new List<string>();
        var packJsonMaps = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.Ordinal);

        foreach (var pack in discovered)
        {
            Console.WriteLine($"\nValidating pack '{pack.Id}' ({pack.Kind} v{pack.Version})...");
            var manifestPath = Path.Combine(pack.SourcePath, "pack.json");
            var manifestJson = await File.ReadAllTextAsync(manifestPath);
            var manifestErrors = packSchema.Validate(manifestJson);
            foreach (var err in manifestErrors)
            {
                allErrors.Add($"{pack.Id}/pack.json: {err.Kind} - {err.Property} - {err}");
            }

            var packContent = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (var type in ContentTypes)
            {
                var typeDir = Path.Combine(pack.SourcePath, type);
                if (!Directory.Exists(typeDir))
                {
                    continue;
                }

                var files = Directory.GetFiles(typeDir, "*.json");
                Console.WriteLine($"  [{pack.Id}] {type}: {files.Length} files");
                foreach (var file in files)
                {
                    try
                    {
                        var json = await File.ReadAllTextAsync(file);
                        var validationErrors = schemas[type].Validate(json);
                        if (validationErrors.Count > 0)
                        {
                            foreach (var err in validationErrors)
                            {
                                allErrors.Add($"{pack.Id}/{type}/{Path.GetFileName(file)}: {err.Kind} - {err.Property} - {err}");
                            }

                            continue;
                        }

                        var parsed = JsonSerializer.Deserialize<JsonElement>(json);
                        packContent[$"{type}/{Path.GetFileNameWithoutExtension(file)}"] = parsed;
                    }
                    catch (Exception ex)
                    {
                        allErrors.Add($"{pack.Id}/{type}/{Path.GetFileName(file)}: {ex.Message}");
                    }
                }
            }

            packJsonMaps[pack.Id] = packContent;
        }

        var basePack = discovered.FirstOrDefault(p => p.Kind == PackKind.Base);
        if (basePack is null)
        {
            allErrors.Add("No Base Rules pack found in Content/Base.");
        }
        else if (allErrors.Count == 0)
        {
            // Validate Base alone
            Console.WriteLine($"\nComposing and validating Base Rules '{basePack.Id}'...");
            var baseComposed = ContentPackLoader.Compose(new[] { basePack }, validateDomainRules: true);
            foreach (var err in baseComposed.Errors)
            {
                allErrors.Add($"[{basePack.Id}] {err.Code}: {err.Message}");
            }

            var baseJson = packJsonMaps[basePack.Id];
            foreach (var err in ValidateCrossReferences(baseJson))
            {
                allErrors.Add($"[{basePack.Id}] {err}");
            }

            // Validate each Campaign layered over Base
            foreach (var campaign in discovered.Where(p => p.Kind == PackKind.Campaign))
            {
                Console.WriteLine($"Composing and validating Campaign '{campaign.Id}' over '{basePack.Id}'...");
                var composed = ContentPackLoader.Compose(new[] { basePack, campaign }, validateDomainRules: true);
                foreach (var warn in composed.Warnings)
                {
                    Console.WriteLine($"  Warning: {warn.OverridingPackId} overrides {warn.ContentType}/{warn.RecordId} from {warn.OverriddenPackId}");
                }

                foreach (var err in composed.Errors)
                {
                    allErrors.Add($"[{campaign.Id}] {err.Code}: {err.Message}");
                }

                var mergedJson = new Dictionary<string, JsonElement>(baseJson, StringComparer.Ordinal);
                foreach (var kvp in packJsonMaps[campaign.Id])
                {
                    mergedJson[kvp.Key] = kvp.Value;
                }

                foreach (var err in ValidateCrossReferences(mergedJson))
                {
                    allErrors.Add($"[{campaign.Id}] {err}");
                }
            }
        }

        if (allErrors.Count > 0)
        {
            Console.Error.WriteLine("\nVALIDATION ERRORS:");
            foreach (var err in allErrors)
            {
                Console.Error.WriteLine($"  {err}");
            }

            return 1;
        }

        Console.WriteLine("\nAll multi-pack validation passed!");

        if (!devMode)
        {
            Console.WriteLine("Compiling built-in packs to MessagePack and .3drpgpack archives...");
            Directory.CreateDirectory(outputDir);

            foreach (var pack in discovered)
            {
                var packOutputDir = Path.Combine(outputDir, pack.Id);
                Directory.CreateDirectory(packOutputDir);
                var packContent = packJsonMaps[pack.Id];

                foreach (var type in ContentTypes)
                {
                    var typeContent = packContent
                        .Where(kvp => kvp.Key.StartsWith(type + "/"))
                        .ToDictionary(kvp => kvp.Key.Split('/')[1], kvp => (object?)JsonElementToNative(kvp.Value));

                    if (typeContent.Count == 0)
                    {
                        continue;
                    }

                    var outputPath = Path.Combine(packOutputDir, $"{type.ToLowerInvariant()}.msgpack");
                    var bytes = MessagePackSerializer.Serialize(typeContent);
                    await File.WriteAllBytesAsync(outputPath, bytes);
                }

                var manifest = new
                {
                    PackId = pack.Id,
                    PackVersion = pack.Version,
                    ContentHash = pack.ComputedHash,
                    GeneratedAt = DateTime.UtcNow,
                    ContentTypes = ContentTypes
                        .Where(t => packContent.Any(k => k.Key.StartsWith(t + "/")))
                        .ToArray(),
                    FileHashes = ContentTypes
                        .Where(t => File.Exists(Path.Combine(packOutputDir, $"{t.ToLowerInvariant()}.msgpack")))
                        .ToDictionary(t => t, t => ComputeHash(Path.Combine(packOutputDir, $"{t.ToLowerInvariant()}.msgpack")))
                };

                var manifestPath = Path.Combine(packOutputDir, "manifest.json");
                await File.WriteAllTextAsync(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

                var archivePath = Path.Combine(outputDir, pack.Id + ContentPackLoader.ArchiveExtension);
                ContentPackLoader.CreateArchiveFromDirectory(pack.SourcePath, archivePath, packOutputDir);
                Console.WriteLine($"  Packaged {pack.Id} -> {archivePath}");
            }
        }
        else
        {
            Console.WriteLine("Dev mode: skipping MessagePack compilation (hot reload enabled)");
        }

        Console.WriteLine("\nContent pipeline completed successfully!");
        return 0;
    }

    private static List<string> ValidateCrossReferences(Dictionary<string, JsonElement> allContent)
    {
        var errors = new List<string>();

        // Build lookup dictionaries
        var spellIds = allContent.Keys.Where(k => k.StartsWith("Spells/")).Select(k => k.Split('/')[1]).ToHashSet();
        var classIds = allContent.Keys.Where(k => k.StartsWith("Classes/")).Select(k => k.Split('/')[1]).ToHashSet();
        var itemIds = allContent.Keys.Where(k => k.StartsWith("Items/")).Select(k => k.Split('/')[1]).ToHashSet();
        var monsterIds = allContent.Keys.Where(k => k.StartsWith("Monsters/")).Select(k => k.Split('/')[1]).ToHashSet();
        var speciesIds = allContent.Keys.Where(k => k.StartsWith("Species/")).Select(k => k.Split('/')[1]).ToHashSet();
        var backgroundIds = allContent.Keys.Where(k => k.StartsWith("Backgrounds/")).Select(k => k.Split('/')[1]).ToHashSet();
        var featIds = allContent.Keys.Where(k => k.StartsWith("Feats/")).Select(k => k.Split('/')[1]).ToHashSet();
        var conditionIds = allContent.Keys.Where(k => k.StartsWith("Conditions/")).Select(k => k.Split('/')[1]).ToHashSet();

        var skillIds = allContent.Keys.Where(k => k.StartsWith("Skills/")).Select(k => k.Split('/')[1]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var languageIds = allContent.Keys.Where(k => k.StartsWith("Languages/")).Select(k => k.Split('/')[1]).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Validate language catalog: built-in SRD 5.2.1 Standard and Rare languages are complete and immutable.
        var builtInLanguages = new Dictionary<string, (string Name, string Category)>
        {
            ["common"] = ("Common", "Standard"),
            ["common-sign-language"] = ("Common Sign Language", "Standard"),
            ["draconic"] = ("Draconic", "Standard"),
            ["dwarvish"] = ("Dwarvish", "Standard"),
            ["elvish"] = ("Elvish", "Standard"),
            ["giant"] = ("Giant", "Standard"),
            ["gnomish"] = ("Gnomish", "Standard"),
            ["goblin"] = ("Goblin", "Standard"),
            ["halfling"] = ("Halfling", "Standard"),
            ["orc"] = ("Orc", "Standard"),
            ["abyssal"] = ("Abyssal", "Rare"),
            ["celestial"] = ("Celestial", "Rare"),
            ["deep-speech"] = ("Deep Speech", "Rare"),
            ["druidic"] = ("Druidic", "Rare"),
            ["infernal"] = ("Infernal", "Rare"),
            ["primordial"] = ("Primordial", "Rare"),
            ["sylvan"] = ("Sylvan", "Rare"),
            ["thieves-cant"] = ("Thieves' Cant", "Rare"),
            ["undercommon"] = ("Undercommon", "Rare"),
        };

        foreach (var builtInLangId in builtInLanguages.Keys)
        {
            if (!languageIds.Contains(builtInLangId))
            {
                errors.Add($"Languages: missing built-in language '{builtInLangId}'");
            }
        }

        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Languages/")))
        {
            var id = kvp.Value.TryGetProperty("id", out var idElement) ? idElement.GetString() ?? string.Empty : string.Empty;
            var name = kvp.Value.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? string.Empty : string.Empty;
            var category = kvp.Value.TryGetProperty("category", out var categoryElement) ? categoryElement.GetString() ?? string.Empty : string.Empty;
            var builtIn = kvp.Value.TryGetProperty("builtIn", out var builtInElement) && builtInElement.ValueKind == JsonValueKind.True;
            if (!string.Equals(id, kvp.Key.Split('/')[1], StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{kvp.Key}: language id '{id}' must match filename");
            }

            if (builtInLanguages.TryGetValue(id, out var canonical))
            {
                if (!builtIn)
                {
                    errors.Add($"{kvp.Key}: built-in language '{id}' must be marked builtIn");
                }

                if (!string.Equals(name, canonical.Name, StringComparison.Ordinal))
                {
                    errors.Add($"{kvp.Key}: built-in language '{id}' name must be '{canonical.Name}'");
                }

                if (!string.Equals(category, canonical.Category, StringComparison.Ordinal))
                {
                    errors.Add($"{kvp.Key}: built-in language '{id}' category must be '{canonical.Category}'");
                }
            }
            else if (builtIn)
            {
                errors.Add($"{kvp.Key}: custom language '{id}' cannot claim builtIn status");
            }
        }

        // Validate skill catalog: built-in SRD skills are complete and immutable; custom skills are well-formed and non-colliding.
        var builtInSkillKeys = new Dictionary<string, (string Name, string Ability)>
        {
            ["acrobatics"] = ("Acrobatics", "Dexterity"),
            ["animal-handling"] = ("Animal Handling", "Wisdom"),
            ["arcana"] = ("Arcana", "Intelligence"),
            ["athletics"] = ("Athletics", "Strength"),
            ["deception"] = ("Deception", "Charisma"),
            ["history"] = ("History", "Intelligence"),
            ["insight"] = ("Insight", "Wisdom"),
            ["intimidation"] = ("Intimidation", "Charisma"),
            ["investigation"] = ("Investigation", "Intelligence"),
            ["medicine"] = ("Medicine", "Wisdom"),
            ["nature"] = ("Nature", "Intelligence"),
            ["perception"] = ("Perception", "Wisdom"),
            ["performance"] = ("Performance", "Charisma"),
            ["persuasion"] = ("Persuasion", "Charisma"),
            ["religion"] = ("Religion", "Intelligence"),
            ["sleight-of-hand"] = ("Sleight of Hand", "Dexterity"),
            ["stealth"] = ("Stealth", "Dexterity"),
            ["survival"] = ("Survival", "Wisdom"),
        };

        foreach (var builtInId in builtInSkillKeys.Keys)
        {
            if (!skillIds.Contains(builtInId))
            {
                errors.Add($"Skills: missing built-in skill '{builtInId}'");
            }
        }

        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Skills/")))
        {
            var id = kvp.Value.TryGetProperty("id", out var idElement) ? idElement.GetString() ?? string.Empty : string.Empty;
            var name = kvp.Value.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? string.Empty : string.Empty;
            var ability = kvp.Value.TryGetProperty("defaultAbility", out var abilityElement) ? abilityElement.GetString() ?? string.Empty : string.Empty;
            var builtIn = kvp.Value.TryGetProperty("builtIn", out var builtInElement) && builtInElement.ValueKind == JsonValueKind.True;
            if (!string.Equals(id, kvp.Key.Split('/')[1], StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"{kvp.Key}: skill id '{id}' must match filename");
            }

            if (builtInSkillKeys.TryGetValue(id, out var canonical))
            {
                if (!builtIn)
                {
                    errors.Add($"{kvp.Key}: built-in skill '{id}' must be marked builtIn");
                }

                if (!string.Equals(name, canonical.Name, StringComparison.Ordinal))
                {
                    errors.Add($"{kvp.Key}: built-in skill '{id}' name must be '{canonical.Name}'");
                }

                if (!string.Equals(ability, canonical.Ability, StringComparison.Ordinal))
                {
                    errors.Add($"{kvp.Key}: built-in skill '{id}' default ability must be '{canonical.Ability}'");
                }
            }
            else
            {
                if (builtIn)
                {
                    errors.Add($"{kvp.Key}: custom skill '{id}' cannot claim builtIn status");
                }

                if (!IsValidSkillId(id))
                {
                    errors.Add($"{kvp.Key}: custom skill id '{id}' must be lowercase kebab-case");
                }

                var description = kvp.Value.TryGetProperty("description", out var descElement) ? descElement.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(description))
                {
                    errors.Add($"{kvp.Key}: custom skill requires non-empty name and description");
                }
            }

            if (kvp.Value.TryGetProperty("metadata", out var metadata) && metadata.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in metadata.EnumerateObject())
                {
                    if (string.IsNullOrWhiteSpace(prop.Name))
                    {
                        errors.Add($"{kvp.Key}: metadata keys must be non-empty");
                    }
                }
            }
        }

        // Build tool item/category lookup from structured item mechanics.
        var validToolCategories = new HashSet<string>(StringComparer.Ordinal) { "ArtisansTools", "MusicalInstrument", "GamingSet", "Tools" };
        var toolItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Items/")))
        {
            var itemId = kvp.Value.TryGetProperty("id", out var itemIdElement) ? itemIdElement.GetString() : null;
            var itemType = kvp.Value.TryGetProperty("type", out var itemTypeElement) ? itemTypeElement.GetString() : null;
            var hasMechanics = kvp.Value.TryGetProperty("mechanics", out var itemMechanics) && itemMechanics.ValueKind == JsonValueKind.Object;
            if (itemType == "Tool")
            {
                if (itemId != null)
                {
                    toolItemIds.Add(itemId);
                }

                if (!hasMechanics ||
                    !itemMechanics.TryGetProperty("toolCategory", out var categoryElement) ||
                    !itemMechanics.TryGetProperty("toolProficiencyId", out var proficiencyElement))
                {
                    errors.Add($"{kvp.Key}: Tool item must define mechanics.toolCategory and mechanics.toolProficiencyId");
                }
                else
                {
                    var category = categoryElement.GetString();
                    var proficiencyId = proficiencyElement.GetString();
                    if (category == null || !validToolCategories.Contains(category))
                    {
                        errors.Add($"{kvp.Key}: invalid tool category '{category}'");
                    }

                    if (proficiencyId == null || !IsValidSkillId(proficiencyId) || !string.Equals(proficiencyId, itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"{kvp.Key}: toolProficiencyId '{proficiencyId}' must match item id");
                    }
                }
            }
        }

        static bool IsValidSkillId(string? id)
        {
            if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z')
            {
                return false;
            }

            var previousHyphen = false;
            foreach (var ch in id)
            {
                if (ch == '-')
                {
                    if (previousHyphen)
                    {
                        return false;
                    }

                    previousHyphen = true;
                    continue;
                }

                if (!((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')))
                {
                    return false;
                }

                previousHyphen = false;
            }

            return !previousHyphen;
        }

        void ValidateMechanicsReferences(string context, JsonElement mechanics)
        {
            if (mechanics.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            if (mechanics.TryGetProperty("skillReferences", out var skillRefs) && skillRefs.ValueKind == JsonValueKind.Array)
            {
                foreach (var skillRef in skillRefs.EnumerateArray())
                {
                    var skillId = skillRef.GetString();
                    if (skillId != null && !skillIds.Contains(skillId))
                    {
                        errors.Add($"{context}: mechanics references unknown skill '{skillId}'");
                    }
                }
            }

            if (mechanics.TryGetProperty("toolReferences", out var toolRefs) && toolRefs.ValueKind == JsonValueKind.Array)
            {
                foreach (var toolRef in toolRefs.EnumerateArray())
                {
                    var toolId = toolRef.GetString();
                    if (toolId != null && !toolItemIds.Contains(toolId))
                    {
                        errors.Add($"{context}: mechanics references unknown tool '{toolId}'");
                    }
                }
            }

            if (mechanics.TryGetProperty("grantedLanguages", out var grantedLangs) && grantedLangs.ValueKind == JsonValueKind.Array)
            {
                foreach (var langRef in grantedLangs.EnumerateArray())
                {
                    var langId = langRef.GetString();
                    if (langId == null || !languageIds.Contains(langId))
                    {
                        errors.Add($"{context}: mechanics grantedLanguages references unknown language '{langId}'");
                    }
                }
            }

            if (mechanics.TryGetProperty("choiceSpec", out var choiceSpec) && choiceSpec.ValueKind == JsonValueKind.Object)
            {
                ValidateMechanicsReferences(context, choiceSpec);
            }

            if (mechanics.TryGetProperty("choiceSpecs", out var choiceSpecs) && choiceSpecs.ValueKind == JsonValueKind.Array)
            {
                foreach (var spec in choiceSpecs.EnumerateArray())
                {
                    if (spec.ValueKind == JsonValueKind.Object)
                    {
                        ValidateMechanicsReferences(context, spec);
                    }
                }
            }

            if (mechanics.TryGetProperty("subChoices", out var subChoices) && subChoices.ValueKind == JsonValueKind.Array)
            {
                foreach (var subChoice in subChoices.EnumerateArray())
                {
                    if (subChoice.ValueKind == JsonValueKind.Object)
                    {
                        ValidateMechanicsReferences(context, subChoice);
                    }
                }
            }
        }

        void ValidateToolProficiencyReferences(string context, JsonElement references)
        {
            if (references.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var reference in references.EnumerateArray())
            {
                if (reference.ValueKind != JsonValueKind.Object)
                {
                    errors.Add($"{context}: tool proficiency reference must be an object");
                    continue;
                }

                var hasReference = false;
                if (reference.TryGetProperty("toolId", out var toolIdElement))
                {
                    hasReference = true;
                    var toolId = toolIdElement.GetString();
                    if (toolId == null || !toolItemIds.Contains(toolId))
                    {
                        errors.Add($"{context}: unknown tool proficiency reference '{toolId}'");
                    }
                }

                if (reference.TryGetProperty("category", out var categoryElement))
                {
                    hasReference = true;
                    var category = categoryElement.GetString();
                    if (category == null || !validToolCategories.Contains(category))
                    {
                        errors.Add($"{context}: unknown tool category '{category}'");
                    }
                }

                if (reference.TryGetProperty("anyCategory", out var anyCategoryElement) && anyCategoryElement.ValueKind == JsonValueKind.Array)
                {
                    hasReference = true;
                    foreach (var category in anyCategoryElement.EnumerateArray())
                    {
                        if (!validToolCategories.Contains(category.GetString() ?? string.Empty))
                        {
                            errors.Add($"{context}: unknown tool category '{category.GetString()}'");
                        }
                    }
                }

                if (!hasReference)
                {
                    errors.Add($"{context}: tool proficiency reference requires toolId, category, or anyCategory");
                }

                if ((reference.TryGetProperty("category", out _) || reference.TryGetProperty("anyCategory", out _)) &&
                    (!reference.TryGetProperty("choose", out var chooseElement) || !chooseElement.TryGetInt32(out var choose) || choose < 1))
                {
                    errors.Add($"{context}: tool category choice requires choose >= 1");
                }
            }
        }

        // Validate class spell lists reference valid spells
        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Classes/")))
        {
            var className = kvp.Key.Split('/')[1];
            var json = kvp.Value;
            if (json.TryGetProperty("spellcasting", out var spellcasting))
            {
                // Could validate spell lists here
            }
        }

        // Validate monster actions reference valid spells
        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Monsters/")))
        {
            var json = kvp.Value;
            if (json.TryGetProperty("spellcasting", out var spellcasting))
            {
                // Could validate spell references
            }
        }

        // Validate starting-equipment item references in classes and backgrounds
        foreach (var kvp in allContent.Where(k =>
            k.Key.StartsWith("Classes/") || k.Key.StartsWith("Backgrounds/")))
        {
            if (!kvp.Value.TryGetProperty("startingEquipment", out var options))
            {
                continue;
            }

            foreach (var option in options.EnumerateArray())
            {
                if (!option.TryGetProperty("items", out var items))
                {
                    continue;
                }

                foreach (var item in items.EnumerateArray())
                {
                    if (!item.TryGetProperty("itemId", out var itemIdElement))
                    {
                        continue;
                    }

                    var itemId = itemIdElement.GetString();
                    if (itemId != null && !itemIds.Contains(itemId))
                    {
                        errors.Add(
                            $"{kvp.Key}: startingEquipment references unknown item '{itemId}'");
                    }
                }
            }
        }

        // Validate structured spell mechanics condition references
        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Spells/")))
        {
            if (!kvp.Value.TryGetProperty("mechanics", out var mechanics) ||
                !mechanics.TryGetProperty("effects", out var effects) ||
                effects.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var effect in effects.EnumerateArray())
            {
                if (effect.TryGetProperty("conditionId", out var conditionIdElement))
                {
                    var conditionId = conditionIdElement.GetString();
                    if (conditionId != null && !conditionIds.Contains(conditionId))
                    {
                        errors.Add($"{kvp.Key}: mechanics references unknown condition '{conditionId}'");
                    }
                }
            }
        }

        // Validate monster action mechanics condition references
        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Monsters/")))
        {
            foreach (var listName in new[] { "actions", "reactions", "legendaryActions" })
            {
                if (!kvp.Value.TryGetProperty(listName, out var actions) || actions.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var action in actions.EnumerateArray())
                {
                    if (!action.TryGetProperty("mechanics", out var mechanics) ||
                        !mechanics.TryGetProperty("conditions", out var conditions) ||
                        conditions.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var condition in conditions.EnumerateArray())
                    {
                        var conditionId = condition.GetString();
                        if (conditionId != null && !conditionIds.Contains(conditionId))
                        {
                            errors.Add($"{kvp.Key}/{action.GetProperty("id").GetString()}: mechanics references unknown condition '{conditionId}'");
                        }
                    }
                }
            }
        }

        // Validate exploration content cross-references
        var lightSourceIds = allContent.Keys.Where(k => k.StartsWith("LightSources/")).Select(k => k.Split('/')[1]).ToHashSet();
        var trapIds = allContent.Keys.Where(k => k.StartsWith("Traps/")).Select(k => k.Split('/')[1]).ToHashSet();
        var encounterTableIds = allContent.Keys.Where(k => k.StartsWith("EncounterTables/")).Select(k => k.Split('/')[1]).ToHashSet();

        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("EncounterTables/")))
        {
            if (!kvp.Value.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var entry in entries.EnumerateArray())
            {
                var monsterId = entry.GetProperty("monsterId").GetString();
                if (monsterId != null && !monsterIds.Contains(monsterId))
                {
                    errors.Add($"{kvp.Key}: encounter table references unknown monster '{monsterId}'");
                }
            }
        }

        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Scenes/")))
        {
            if (kvp.Value.TryGetProperty("lights", out var lights) && lights.ValueKind == JsonValueKind.Array)
            {
                foreach (var light in lights.EnumerateArray())
                {
                    var id = light.GetProperty("lightSourceId").GetString();
                    if (id != null && !lightSourceIds.Contains(id))
                    {
                        errors.Add($"{kvp.Key}: scene references unknown light source '{id}'");
                    }
                }
            }

            if (kvp.Value.TryGetProperty("trapIds", out var sceneTraps) && sceneTraps.ValueKind == JsonValueKind.Array)
            {
                foreach (var trap in sceneTraps.EnumerateArray())
                {
                    var id = trap.GetString();
                    if (id != null && !trapIds.Contains(id))
                    {
                        errors.Add($"{kvp.Key}: scene references unknown trap '{id}'");
                    }
                }
            }

            if (kvp.Value.TryGetProperty("trapPlacements", out var trapPlacements) && trapPlacements.ValueKind == JsonValueKind.Array)
            {
                foreach (var placement in trapPlacements.EnumerateArray())
                {
                    var trapId = placement.GetProperty("trapId").GetString();
                    if (trapId != null && !trapIds.Contains(trapId))
                    {
                        errors.Add($"{kvp.Key}: trap placement references unknown trap '{trapId}'");
                    }
                }
            }

            if (kvp.Value.TryGetProperty("encounterTableId", out var tableIdElement))
            {
                var id = tableIdElement.GetString();
                if (id != null && !encounterTableIds.Contains(id))
                {
                    errors.Add($"{kvp.Key}: scene references unknown encounter table '{id}'");
                }
            }
        }

        // Validate skill/tool proficiency references in class and background content.
        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Classes/")))
        {
            if (kvp.Value.TryGetProperty("skillOptions", out var skillOptions) && skillOptions.ValueKind == JsonValueKind.Array)
            {
                foreach (var skill in skillOptions.EnumerateArray())
                {
                    var skillId = skill.GetString();
                    if (skillId == null || !skillIds.Contains(skillId))
                    {
                        errors.Add($"{kvp.Key}: skillOptions references unknown skill '{skillId}'");
                    }
                }
            }

            if (kvp.Value.TryGetProperty("toolProficiencies", out var classTools))
            {
                ValidateToolProficiencyReferences(kvp.Key, classTools);
            }

            if (kvp.Value.TryGetProperty("levelFeatures", out var levelFeatures) && levelFeatures.ValueKind == JsonValueKind.Object)
            {
                foreach (var level in levelFeatures.EnumerateObject())
                {
                    if (level.Value.TryGetProperty("features", out var features) && features.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var feature in features.EnumerateArray())
                        {
                            if (feature.TryGetProperty("mechanics", out var mechanics))
                            {
                                var featureContext = $"{kvp.Key}/{feature.GetProperty("id").GetString()}";
                                ValidateMechanicsReferences(featureContext, mechanics);

                                if (string.Equals(level.Name, "1", StringComparison.Ordinal) &&
                                    mechanics.TryGetProperty("requiresChoice", out var reqChoice) &&
                                    reqChoice.ValueKind == JsonValueKind.True)
                                {
                                    var choiceKind = mechanics.TryGetProperty("choiceKind", out var ck) ? ck.GetString() : null;
                                    if (string.IsNullOrWhiteSpace(choiceKind))
                                    {
                                        errors.Add($"{featureContext}: level-1 requiresChoice feature must specify choiceKind");
                                    }

                                    if (!mechanics.TryGetProperty("choiceCount", out var cc) || !cc.TryGetInt32(out var count) || count < 1)
                                    {
                                        errors.Add($"{featureContext}: level-1 requiresChoice feature must specify choiceCount >= 1");
                                    }

                                    if (string.Equals(choiceKind, "feature-choice", StringComparison.Ordinal) &&
                                        (!mechanics.TryGetProperty("choiceOptions", out var opts) || opts.ValueKind != JsonValueKind.Array || opts.GetArrayLength() == 0))
                                    {
                                        errors.Add($"{featureContext}: level-1 feature-choice must specify non-empty choiceOptions");
                                    }
                                }
                            }
                        }
                    }
                }
            }

            if (kvp.Value.TryGetProperty("subclasses", out var subclasses) && subclasses.ValueKind == JsonValueKind.Array)
            {
                foreach (var subclass in subclasses.EnumerateArray())
                {
                    if (!subclass.TryGetProperty("levelFeatures", out var subclassLevels) || subclassLevels.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    foreach (var level in subclassLevels.EnumerateObject())
                    {
                        if (!level.Value.TryGetProperty("features", out var features) || features.ValueKind != JsonValueKind.Array)
                        {
                            continue;
                        }

                        foreach (var feature in features.EnumerateArray())
                        {
                            if (feature.TryGetProperty("mechanics", out var mechanics))
                            {
                                var featureContext = $"{kvp.Key}/{feature.GetProperty("id").GetString()}";
                                ValidateMechanicsReferences(featureContext, mechanics);

                                if (string.Equals(level.Name, "1", StringComparison.Ordinal) &&
                                    mechanics.TryGetProperty("requiresChoice", out var reqChoice) &&
                                    reqChoice.ValueKind == JsonValueKind.True)
                                {
                                    var choiceKind = mechanics.TryGetProperty("choiceKind", out var ck) ? ck.GetString() : null;
                                    if (string.IsNullOrWhiteSpace(choiceKind))
                                    {
                                        errors.Add($"{featureContext}: level-1 requiresChoice feature must specify choiceKind");
                                    }

                                    if (!mechanics.TryGetProperty("choiceCount", out var cc) || !cc.TryGetInt32(out var count) || count < 1)
                                    {
                                        errors.Add($"{featureContext}: level-1 requiresChoice feature must specify choiceCount >= 1");
                                    }

                                    if (string.Equals(choiceKind, "feature-choice", StringComparison.Ordinal) &&
                                        (!mechanics.TryGetProperty("choiceOptions", out var opts) || opts.ValueKind != JsonValueKind.Array || opts.GetArrayLength() == 0))
                                    {
                                        errors.Add($"{featureContext}: level-1 feature-choice must specify non-empty choiceOptions");
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Backgrounds/")))
        {
            if (kvp.Value.TryGetProperty("languages", out var backgroundLangs) && backgroundLangs.ValueKind == JsonValueKind.Array)
            {
                foreach (var lang in backgroundLangs.EnumerateArray())
                {
                    var langId = lang.GetString();
                    if (langId == null || !languageIds.Contains(langId))
                    {
                        errors.Add($"{kvp.Key}: languages references unknown language '{langId}'");
                    }
                }
            }
            if (kvp.Value.TryGetProperty("skillProficiencies", out var backgroundSkills) && backgroundSkills.ValueKind == JsonValueKind.Array)
            {
                foreach (var skill in backgroundSkills.EnumerateArray())
                {
                    var skillId = skill.GetString();
                    if (skillId == null || !skillIds.Contains(skillId))
                    {
                        errors.Add($"{kvp.Key}: skillProficiencies references unknown skill '{skillId}'");
                    }
                }
            }

            if (kvp.Value.TryGetProperty("toolProficiencies", out var backgroundTools))
            {
                ValidateToolProficiencyReferences(kvp.Key, backgroundTools);
            }

            if (kvp.Value.TryGetProperty("feature", out var backgroundFeature) && backgroundFeature.TryGetProperty("mechanics", out var featureMechanics))
            {
                ValidateMechanicsReferences($"{kvp.Key}/feature", featureMechanics);
            }
        }

        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Feats/")))
        {
            if (!kvp.Value.TryGetProperty("benefits", out var benefits) || benefits.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var benefit in benefits.EnumerateArray())
            {
                if (benefit.TryGetProperty("mechanics", out var mechanics))
                {
                    ValidateMechanicsReferences($"{kvp.Key}/{benefit.GetProperty("id").GetString()}", mechanics);
                }
            }
        }

        foreach (var kvp in allContent.Where(k => k.Key.StartsWith("Species/")))
        {
            if (kvp.Value.TryGetProperty("languages", out var speciesLangs) && speciesLangs.ValueKind == JsonValueKind.Array)
            {
                foreach (var lang in speciesLangs.EnumerateArray())
                {
                    var langId = lang.GetString();
                    if (langId == null || !languageIds.Contains(langId))
                    {
                        errors.Add($"{kvp.Key}: languages references unknown language '{langId}'");
                    }
                }
            }
            if (kvp.Value.TryGetProperty("traits", out var traits) && traits.ValueKind == JsonValueKind.Array)
            {
                ValidateTraitMechanics(kvp.Key, traits);
            }

            if (kvp.Value.TryGetProperty("lineages", out var lineages) && lineages.ValueKind == JsonValueKind.Array)
            {
                foreach (var lineage in lineages.EnumerateArray())
                {
                    if (lineage.TryGetProperty("traits", out var lineageTraits) && lineageTraits.ValueKind == JsonValueKind.Array)
                    {
                        ValidateTraitMechanics($"{kvp.Key}/{lineage.GetProperty("id").GetString()}", lineageTraits);
                    }
                }
            }
        }

        void ValidateTraitMechanics(string context, JsonElement traitArray)
        {
            foreach (var trait in traitArray.EnumerateArray())
            {
                if (!trait.TryGetProperty("mechanics", out var mechanics) || mechanics.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var traitContext = $"{context}/{trait.GetProperty("id").GetString()}";
                ValidateMechanicsReferences(traitContext, mechanics);
                if (mechanics.TryGetProperty("kind", out var kindElement) &&
                    string.Equals(kindElement.GetString(), "skill-proficiency", StringComparison.Ordinal))
                {
                    var hasLegacyChoice = mechanics.TryGetProperty("skillReferences", out _) ||
                        (mechanics.TryGetProperty("choiceCount", out var choiceElement) && choiceElement.TryGetInt32(out var choices) && choices >= 1);
                    var hasStructuredChoice = mechanics.TryGetProperty("choiceSpec", out var choiceSpec) &&
                        choiceSpec.ValueKind == JsonValueKind.Object &&
                        choiceSpec.TryGetProperty("kind", out var specKind) &&
                        string.Equals(specKind.GetString(), "skill", StringComparison.Ordinal) &&
                        ((choiceSpec.TryGetProperty("skillReferences", out var specSkillRefs) && specSkillRefs.ValueKind == JsonValueKind.Array && specSkillRefs.GetArrayLength() > 0) ||
                         (choiceSpec.TryGetProperty("count", out var specCount) && specCount.TryGetInt32(out var specChoices) && specChoices >= 1));
                    if (!hasLegacyChoice && !hasStructuredChoice)
                    {
                        errors.Add($"{traitContext}: skill-proficiency mechanics requires skillReferences, choiceCount >= 1, or a structured skill choiceSpec");
                    }
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// Converts a JsonElement into MessagePack-serializable native values
    /// (MessagePack has no built-in JsonElement formatter).
    /// </summary>
    private static object? JsonElementToNative(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element
                .EnumerateObject()
                .ToDictionary(p => p.Name, p => (object?)JsonElementToNative(p.Value)),
            JsonValueKind.Array => element.EnumerateArray().Select(JsonElementToNative).ToList(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.TryGetInt64(out var longValue) ? longValue : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            JsonValueKind.Undefined => null,
            _ => element.GetRawText()
        };
    }

    private static string ComputeHash(string filePath)
    {
        using var sha = SHA256.Create();
        using var stream = File.OpenRead(filePath);
        var hash = sha.ComputeHash(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
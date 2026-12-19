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
        "Conditions",
        "Scenes",
        "LightSources",
        "Traps",
        "EncounterTables",
        "Hazards"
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
        ["Conditions"] = "condition.schema.json",
        ["Scenes"] = "scene.schema.json",
        ["LightSources"] = "light-source.schema.json",
        ["Traps"] = "trap.schema.json",
        ["EncounterTables"] = "encounter-table.schema.json",
        ["Hazards"] = "hazard.schema.json"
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

            // Process each content type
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
        var monsterIds = allContent.Keys.Where(k => k.StartsWith("Monsters/")).Select(k => k.Split('/')[1]).ToHashSet();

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

            if (kvp.Value.TryGetProperty("encounterTableId", out var tableIdElement))
            {
                var id = tableIdElement.GetString();
                if (id != null && !encounterTableIds.Contains(id))
                {
                    errors.Add($"{kvp.Key}: scene references unknown encounter table '{id}'");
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
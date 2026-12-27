// <copyright file="ContentPackLoader.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Engine.Core.Abstractions;
using Engine.Core.Rules;
using MessagePack;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// Discovers, validates, and composes unified Content Packs (Base Rules -> Campaign -> ordered Mods)
/// from loose JSON directories and .3drpgpack ZIP archives (raw JSON or compiled MessagePack).
/// </summary>
public static class ContentPackLoader
{
    /// <summary>Standard file extension for packaged Content Packs.</summary>
    public const string ArchiveExtension = ".3drpgpack";

    /// <summary>Default maximum allowed .3drpgpack archive size for import (64 MiB).</summary>
    public const long DefaultMaxArchiveBytes = 64L * 1024 * 1024;

    private static readonly DateTimeOffset FixedArchiveTimestamp = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Canonical list of all 37 content-type directories supported in a Content Pack.</summary>
    public static readonly string[] AllContentTypes =
    {
        "Classes", "Species", "Spells", "Items", "Monsters", "Backgrounds", "Feats", "Skills", "Languages", "Conditions",
        "Scenes", "LightSources", "Traps", "EncounterTables", "Hazards",
        "WorldStates", "Dialogues", "Quests", "Localizations", "Factions", "Crimes", "Jurisdictions",
        "Merchants", "Services", "CraftingRecipes", "EconomyPolicies",
        "WorldgenThemes", "QuestTemplates", "LootTables", "NpcTemplates", "NameTables", "NameCultures",
        "FactionArchetypes", "JurisdictionArchetypes", "EconomyArchetypes",
        "MerchantArchetypes", "DialogueArchetypes",
    };

    /// <summary>Validates that a .3drpgpack archive is within size limits, has no path-traversal entries, and contains a valid pack.json.</summary>
    /// <param name="archivePath">Path to the .3drpgpack archive.</param>
    /// <param name="maxBytes">Maximum allowed compressed archive size in bytes.</param>
    /// <returns>List of validation errors (empty when safe).</returns>
    public static IReadOnlyList<PackValidationError> ValidateArchiveSafety(string archivePath, long maxBytes = DefaultMaxArchiveBytes)
    {
        var errors = new List<PackValidationError>();
        if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
        {
            errors.Add(new PackValidationError("archive_not_found", $"Pack archive not found: {archivePath}"));
            return errors;
        }

        var info = new FileInfo(archivePath);
        if (info.Length <= 0)
        {
            errors.Add(new PackValidationError("archive_empty", "Pack archive is empty."));
            return errors;
        }

        if (info.Length > maxBytes)
        {
            errors.Add(new PackValidationError("archive_too_large", $"Pack archive exceeds maximum allowed size of {maxBytes} bytes."));
            return errors;
        }

        try
        {
            using var archive = ZipFile.OpenRead(archivePath);
            var hasManifest = false;
            long totalUncompressed = 0;
            foreach (var entry in archive.Entries)
            {
                var normalized = entry.FullName.Replace('\\', '/');
                if (normalized.StartsWith("/", StringComparison.Ordinal) ||
                    normalized.Contains("../", StringComparison.Ordinal) ||
                    normalized.Equals("..", StringComparison.Ordinal) ||
                    normalized.Contains(":", StringComparison.Ordinal))
                {
                    errors.Add(new PackValidationError("archive_path_traversal", $"Archive contains unsafe path '{entry.FullName}'."));
                    return errors;
                }

                totalUncompressed += entry.Length;
                if (totalUncompressed > maxBytes * 4)
                {
                    errors.Add(new PackValidationError("archive_zip_bomb", "Uncompressed archive contents exceed safety limit."));
                    return errors;
                }

                if (string.Equals(normalized, "pack.json", StringComparison.OrdinalIgnoreCase))
                {
                    hasManifest = true;
                }
            }

            if (!hasManifest)
            {
                errors.Add(new PackValidationError("missing_manifest", "Archive does not contain a root pack.json manifest."));
            }
        }
        catch (InvalidDataException ex)
        {
            errors.Add(new PackValidationError("archive_corrupt", $"Invalid ZIP archive: {ex.Message}"));
        }

        return errors;
    }

    /// <summary>Reads a lightweight PackDescriptor from either a directory or a .3drpgpack archive.</summary>
    /// <param name="sourcePath">Path to pack directory or .3drpgpack archive.</param>
    /// <param name="isBuiltIn">Whether this pack ships with the engine.</param>
    /// <returns>Pack descriptor.</returns>
    public static PackDescriptor ReadDescriptor(string sourcePath, bool isBuiltIn = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        var fullPath = Path.GetFullPath(sourcePath);
        var settings = JsonContentLoader.CreateSettings();

        if (Directory.Exists(fullPath))
        {
            var manifestPath = Path.Combine(fullPath, "pack.json");
            if (!File.Exists(manifestPath))
            {
                throw new FileNotFoundException($"pack.json not found in directory: {fullPath}", manifestPath);
            }

            var manifestJson = File.ReadAllText(manifestPath);
            var manifest = ParseManifest(manifestJson, settings, manifestPath);
            var isCompiled = File.Exists(Path.Combine(fullPath, "Compiled", "manifest.json"));
            var hash = ComputeDirectoryHash(fullPath, manifestJson);
            return new PackDescriptor(manifest, fullPath, PackSourceKind.Directory, hash, isBuiltIn, isCompiled);
        }

        if (File.Exists(fullPath))
        {
            var safetyErrors = ValidateArchiveSafety(fullPath);
            if (safetyErrors.Count > 0)
            {
                throw new InvalidDataException(safetyErrors[0].Message);
            }

            using var archive = ZipFile.OpenRead(fullPath);
            var manifestEntry = archive.Entries.First(e => string.Equals(e.FullName.Replace('\\', '/'), "pack.json", StringComparison.OrdinalIgnoreCase));
            string manifestJson;
            using (var reader = new StreamReader(manifestEntry.Open(), Encoding.UTF8))
            {
                manifestJson = reader.ReadToEnd();
            }

            var manifest = ParseManifest(manifestJson, settings, fullPath);
            var isCompiled = archive.Entries.Any(e =>
                e.FullName.Replace('\\', '/').StartsWith("Compiled/", StringComparison.OrdinalIgnoreCase) &&
                e.FullName.EndsWith(".msgpack", StringComparison.OrdinalIgnoreCase));
            var hash = ComputeArchiveHash(archive, manifestJson);
            return new PackDescriptor(manifest, fullPath, PackSourceKind.Archive, hash, isBuiltIn, isCompiled);
        }

        throw new FileNotFoundException($"Content pack path not found: {fullPath}", fullPath);
    }

    /// <summary>Discovers all loose directories (containing pack.json) and .3drpgpack archives directly inside a folder.</summary>
    /// <param name="directory">Directory to scan.</param>
    /// <param name="isBuiltIn">Whether discovered packs are built-in.</param>
    /// <returns>List of discovered pack descriptors.</returns>
    public static IReadOnlyList<PackDescriptor> DiscoverPacksInDirectory(string directory, bool isBuiltIn = false)
    {
        var results = new List<PackDescriptor>();
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return results;
        }

        foreach (var subDir in Directory.GetDirectories(directory).OrderBy(d => d, StringComparer.Ordinal))
        {
            if (File.Exists(Path.Combine(subDir, "pack.json")))
            {
                results.Add(ReadDescriptor(subDir, isBuiltIn));
            }
        }

        foreach (var archive in Directory.GetFiles(directory, "*" + ArchiveExtension).OrderBy(f => f, StringComparer.Ordinal))
        {
            results.Add(ReadDescriptor(archive, isBuiltIn));
        }

        return results;
    }

    /// <summary>
    /// Discovers built-in packs under a standard Content root (Base/, Campaigns/, Mods/) or a compiled-only deployment
    /// (<c>Content/Compiled/*.3drpgpack</c>, or a directory containing only <c>*.3drpgpack</c> archives).
    /// </summary>
    /// <param name="contentRoot">Path to Content root (or a compiled-only Content/Compiled directory).</param>
    /// <param name="preferCompiledArchives">
    /// When true, a fresh compiled archive under <c>Compiled/&lt;packId&gt;.3drpgpack</c> is preferred over its loose source directory,
    /// and compiled-only archives are discovered when loose source packs are absent.
    /// ContentPipeline passes false so it always validates and compiles the loose source packs.
    /// </param>
    /// <returns>List of built-in pack descriptors.</returns>
    public static IReadOnlyList<PackDescriptor> DiscoverBuiltInPacks(string contentRoot, bool preferCompiledArchives = true)
    {
        var results = new List<PackDescriptor>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(contentRoot) || !Directory.Exists(contentRoot))
        {
            return results;
        }

        void AddUnique(PackDescriptor descriptor)
        {
            if (seenIds.Add(descriptor.Id))
            {
                results.Add(descriptor);
            }
        }

        PackDescriptor Select(PackDescriptor descriptor)
            => preferCompiledArchives ? PreferCompiledArchive(contentRoot, descriptor) : descriptor;

        var baseDir = Path.Combine(contentRoot, "Base");
        if (File.Exists(Path.Combine(baseDir, "pack.json")))
        {
            AddUnique(Select(ReadDescriptor(baseDir, isBuiltIn: true)));
        }
        else
        {
            var baseArchive = Path.Combine(contentRoot, CoreProtectedContent.DefaultBasePackId + ArchiveExtension);
            if (File.Exists(baseArchive))
            {
                AddUnique(ReadDescriptor(baseArchive, isBuiltIn: true));
            }
        }

        foreach (var descriptor in DiscoverPacksInDirectory(Path.Combine(contentRoot, "Campaigns"), isBuiltIn: true))
        {
            AddUnique(Select(descriptor));
        }

        foreach (var descriptor in DiscoverPacksInDirectory(Path.Combine(contentRoot, "Mods"), isBuiltIn: true))
        {
            AddUnique(Select(descriptor));
        }

        if (preferCompiledArchives)
        {
            // Compiled-only deployments ship just .3drpgpack archives (under Content/Compiled/), without loose JSON.
            // Also pick up compiled archives for packs whose loose source directory is absent in mixed layouts.
            var compiledDir = Path.Combine(contentRoot, "Compiled");
            if (Directory.Exists(compiledDir))
            {
                foreach (var archive in Directory.GetFiles(compiledDir, "*" + ArchiveExtension).OrderBy(f => f, StringComparer.Ordinal))
                {
                    AddUnique(ReadDescriptor(archive, isBuiltIn: true));
                }
            }

            // Support passing Content/Compiled itself (or any compiled-only folder) as the content root.
            foreach (var archive in Directory.GetFiles(contentRoot, "*" + ArchiveExtension).OrderBy(f => f, StringComparer.Ordinal))
            {
                AddUnique(ReadDescriptor(archive, isBuiltIn: true));
            }
        }

        return results;
    }

    private static PackDescriptor PreferCompiledArchive(string contentRoot, PackDescriptor looseDescriptor)
    {
        if (looseDescriptor.SourceKind != PackSourceKind.Directory)
        {
            return looseDescriptor;
        }

        var compiledArchive = Path.Combine(contentRoot, "Compiled", looseDescriptor.Id + ArchiveExtension);
        if (!File.Exists(compiledArchive))
        {
            return looseDescriptor;
        }

        if (!IsCompiledArchiveFresh(looseDescriptor.SourcePath, compiledArchive))
        {
            return looseDescriptor;
        }

        try
        {
            var compiledDescriptor = ReadDescriptor(compiledArchive, isBuiltIn: true);
            return string.Equals(compiledDescriptor.Id, looseDescriptor.Id, StringComparison.OrdinalIgnoreCase)
                ? compiledDescriptor
                : looseDescriptor;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return looseDescriptor;
        }
    }

    private static bool IsCompiledArchiveFresh(string sourceDirectory, string compiledArchive)
    {
        var archiveTime = File.GetLastWriteTimeUtc(compiledArchive);
        var sourceTime = Directory.Exists(sourceDirectory)
            ? Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories)
                .Select(File.GetLastWriteTimeUtc)
                .DefaultIfEmpty(DateTime.MinValue)
                .Max()
            : DateTime.MinValue;
        return archiveTime >= sourceTime;
    }

    /// <summary>Creates a .3drpgpack ZIP archive from a loose pack directory, optionally including compiled MessagePack outputs.</summary>
    /// <param name="packDirectory">Source loose pack directory containing pack.json.</param>
    /// <param name="outputArchivePath">Destination .3drpgpack file path.</param>
    /// <param name="compiledDirectory">Optional directory containing compiled .msgpack outputs.</param>
    public static void CreateArchiveFromDirectory(string packDirectory, string outputArchivePath, string? compiledDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputArchivePath);
        if (!File.Exists(Path.Combine(packDirectory, "pack.json")))
        {
            throw new FileNotFoundException($"pack.json not found in {packDirectory}");
        }

        var parent = Path.GetDirectoryName(Path.GetFullPath(outputArchivePath));
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        if (File.Exists(outputArchivePath))
        {
            File.Delete(outputArchivePath);
        }

        using var archive = ZipFile.Open(outputArchivePath, ZipArchiveMode.Create);
        archive.CreateEntryFromFile(Path.Combine(packDirectory, "pack.json"), "pack.json", CompressionLevel.Optimal);

        foreach (var type in AllContentTypes)
        {
            var typeDir = Path.Combine(packDirectory, type);
            if (!Directory.Exists(typeDir))
            {
                continue;
            }

            foreach (var file in Directory.GetFiles(typeDir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                var entryName = $"{type}/{Path.GetFileName(file)}";
                archive.CreateEntryFromFile(file, entryName, CompressionLevel.Optimal);
            }
        }

        if (!string.IsNullOrWhiteSpace(compiledDirectory) && Directory.Exists(compiledDirectory))
        {
            foreach (var file in Directory.GetFiles(compiledDirectory).OrderBy(f => f, StringComparer.Ordinal))
            {
                var entryName = $"Compiled/{Path.GetFileName(file)}";
                archive.CreateEntryFromFile(file, entryName, CompressionLevel.Optimal);
            }
        }
    }

    /// <summary>
    /// Creates a deterministic .3drpgpack ZIP archive in memory from explicit entry name/content pairs.
    /// Entries are written in ordinal filename order with fixed ZIP timestamps so identical inputs yield identical bytes.
    /// </summary>
    /// <param name="entries">Pack archive entries keyed by archive-relative path (pack.json at root).</param>
    /// <returns>Deterministic ZIP archive bytes.</returns>
    public static byte[] CreateArchiveBytes(IReadOnlyDictionary<string, byte[]> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteArchiveEntries(archive, entries);
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Writes a deterministic .3drpgpack ZIP archive to disk from explicit entry name/content pairs.
    /// </summary>
    /// <param name="outputArchivePath">Destination .3drpgpack file path.</param>
    /// <param name="entries">Pack archive entries keyed by archive-relative path (pack.json at root).</param>
    public static void WriteArchive(string outputArchivePath, IReadOnlyDictionary<string, byte[]> entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputArchivePath);
        ArgumentNullException.ThrowIfNull(entries);
        var bytes = CreateArchiveBytes(entries);
        var parent = Path.GetDirectoryName(Path.GetFullPath(outputArchivePath));
        if (!string.IsNullOrEmpty(parent))
        {
            Directory.CreateDirectory(parent);
        }

        File.WriteAllBytes(outputArchivePath, bytes);
    }

    private static void WriteArchiveEntries(ZipArchive archive, IReadOnlyDictionary<string, byte[]> entries)
    {
        foreach (var kvp in entries.OrderBy(e => e.Key, StringComparer.Ordinal))
        {
            var entry = archive.CreateEntry(kvp.Key, CompressionLevel.Optimal);
            entry.LastWriteTime = FixedArchiveTimestamp;
            using var entryStream = entry.Open();
            entryStream.Write(kvp.Value, 0, kvp.Value.Length);
        }
    }

    /// <summary>
    /// Composes an ordered list of Content Packs (Base -> optional Campaign -> ordered Mods) into an immutable GameContent.
    /// Last-loaded pack wins on ID collisions (emitting a non-blocking PackConflictWarning).
    /// </summary>
    /// <param name="orderedPacks">Ordered pack descriptors (Base first, optional Campaign second, then Mods).</param>
    /// <param name="validateDomainRules">Whether to run domain cross-reference validators on the composed content.</param>
    /// <param name="engineVersion">Engine SemVer string used for minEngineVersion checks.</param>
    /// <returns>Composition result containing effective GameContent, warnings, and errors.</returns>
    public static PackCompositionResult Compose(
        IReadOnlyList<PackDescriptor> orderedPacks,
        bool validateDomainRules = true,
        string engineVersion = CoreProtectedContent.CurrentEngineVersion)
    {
        ArgumentNullException.ThrowIfNull(orderedPacks);
        var warnings = new List<PackConflictWarning>();
        var errors = new List<PackValidationError>();

        if (orderedPacks.Count == 0)
        {
            errors.Add(new PackValidationError("empty_load_order", "At least one Base Rules pack is required."));
            return new PackCompositionResult(false, null, orderedPacks, warnings, errors);
        }

        ValidateLoadOrderStructure(orderedPacks, engineVersion, errors);
        if (errors.Count > 0)
        {
            return new PackCompositionResult(false, null, orderedPacks, warnings, errors);
        }

        var settings = JsonContentLoader.CreateSettings();
        var owners = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        var classes = new SortedDictionary<string, ClassDefinition>(StringComparer.Ordinal);
        var species = new SortedDictionary<string, SpeciesDefinition>(StringComparer.Ordinal);
        var spells = new SortedDictionary<string, SpellDefinition>(StringComparer.Ordinal);
        var items = new SortedDictionary<string, ItemDefinition>(StringComparer.Ordinal);
        var monsters = new SortedDictionary<string, MonsterDefinition>(StringComparer.Ordinal);
        var backgrounds = new SortedDictionary<string, BackgroundDefinition>(StringComparer.Ordinal);
        var feats = new SortedDictionary<string, FeatDefinition>(StringComparer.Ordinal);
        var skills = new SortedDictionary<string, SkillDefinition>(StringComparer.Ordinal);
        var languages = new SortedDictionary<string, LanguageDefinition>(StringComparer.Ordinal);
        var conditions = new SortedDictionary<string, ConditionDefinition>(StringComparer.Ordinal);
        var scenes = new SortedDictionary<string, SceneDefinition>(StringComparer.Ordinal);
        var lightSources = new SortedDictionary<string, LightSourceDefinition>(StringComparer.Ordinal);
        var traps = new SortedDictionary<string, TrapDefinition>(StringComparer.Ordinal);
        var encounterTables = new SortedDictionary<string, EncounterTableDefinition>(StringComparer.Ordinal);
        var hazards = new SortedDictionary<string, HazardDefinition>(StringComparer.Ordinal);
        var worldStates = new SortedDictionary<string, WorldStateCatalogDefinition>(StringComparer.Ordinal);
        var dialogues = new SortedDictionary<string, DialogueDefinition>(StringComparer.Ordinal);
        var quests = new SortedDictionary<string, QuestDefinition>(StringComparer.Ordinal);
        var localizations = new SortedDictionary<string, LocalizationTableDefinition>(StringComparer.Ordinal);
        var factions = new SortedDictionary<string, FactionDefinition>(StringComparer.Ordinal);
        var crimes = new SortedDictionary<string, CrimeDefinition>(StringComparer.Ordinal);
        var jurisdictions = new SortedDictionary<string, JurisdictionDefinition>(StringComparer.Ordinal);
        var merchants = new SortedDictionary<string, MerchantDefinition>(StringComparer.Ordinal);
        var services = new SortedDictionary<string, ServiceDefinition>(StringComparer.Ordinal);
        var craftingRecipes = new SortedDictionary<string, CraftingRecipeDefinition>(StringComparer.Ordinal);
        var economyPolicies = new SortedDictionary<string, EconomyPolicyDefinition>(StringComparer.Ordinal);
        var worldgenThemes = new SortedDictionary<string, WorldgenThemeDefinition>(StringComparer.Ordinal);
        var questTemplates = new SortedDictionary<string, QuestTemplateDefinition>(StringComparer.Ordinal);
        var lootTables = new SortedDictionary<string, LootTableDefinition>(StringComparer.Ordinal);
        var npcTemplates = new SortedDictionary<string, NpcTemplateDefinition>(StringComparer.Ordinal);
        var nameTables = new SortedDictionary<string, NameTableDefinition>(StringComparer.Ordinal);
        var nameCultures = new SortedDictionary<string, NameCultureDefinition>(StringComparer.Ordinal);
        var factionArchetypes = new SortedDictionary<string, FactionArchetypeDefinition>(StringComparer.Ordinal);
        var jurisdictionArchetypes = new SortedDictionary<string, JurisdictionArchetypeDefinition>(StringComparer.Ordinal);
        var economyArchetypes = new SortedDictionary<string, EconomyArchetypeDefinition>(StringComparer.Ordinal);
        var merchantArchetypes = new SortedDictionary<string, MerchantArchetypeDefinition>(StringComparer.Ordinal);
        var dialogueArchetypes = new SortedDictionary<string, DialogueArchetypeDefinition>(StringComparer.Ordinal);

        foreach (var pack in orderedPacks)
        {
            var rawLayers = ReadPackJsonRecords(pack);

            ApplyLayer("Classes", pack.Id, rawLayers, classes, owners, warnings, settings, errors);
            ApplyLayer("Species", pack.Id, rawLayers, species, owners, warnings, settings, errors);
            ApplyLayer("Spells", pack.Id, rawLayers, spells, owners, warnings, settings, errors);
            ApplyLayer("Items", pack.Id, rawLayers, items, owners, warnings, settings, errors);
            ApplyLayer("Monsters", pack.Id, rawLayers, monsters, owners, warnings, settings, errors);
            ApplyLayer("Backgrounds", pack.Id, rawLayers, backgrounds, owners, warnings, settings, errors);
            ApplyLayer("Feats", pack.Id, rawLayers, feats, owners, warnings, settings, errors);
            ApplyLayer("Skills", pack.Id, rawLayers, skills, owners, warnings, settings, errors);
            ApplyLayer("Languages", pack.Id, rawLayers, languages, owners, warnings, settings, errors);
            ApplyLayer("Conditions", pack.Id, rawLayers, conditions, owners, warnings, settings, errors);
            ApplyLayer("Scenes", pack.Id, rawLayers, scenes, owners, warnings, settings, errors);
            ApplyLayer("LightSources", pack.Id, rawLayers, lightSources, owners, warnings, settings, errors);
            ApplyLayer("Traps", pack.Id, rawLayers, traps, owners, warnings, settings, errors);
            ApplyLayer("EncounterTables", pack.Id, rawLayers, encounterTables, owners, warnings, settings, errors);
            ApplyLayer("Hazards", pack.Id, rawLayers, hazards, owners, warnings, settings, errors);
            ApplyLayer("WorldStates", pack.Id, rawLayers, worldStates, owners, warnings, settings, errors);
            ApplyLayer("Dialogues", pack.Id, rawLayers, dialogues, owners, warnings, settings, errors);
            ApplyLayer("Quests", pack.Id, rawLayers, quests, owners, warnings, settings, errors);
            ApplyLayer("Localizations", pack.Id, rawLayers, localizations, owners, warnings, settings, errors);
            ApplyLayer("Factions", pack.Id, rawLayers, factions, owners, warnings, settings, errors);
            ApplyLayer("Crimes", pack.Id, rawLayers, crimes, owners, warnings, settings, errors);
            ApplyLayer("Jurisdictions", pack.Id, rawLayers, jurisdictions, owners, warnings, settings, errors);
            ApplyLayer("Merchants", pack.Id, rawLayers, merchants, owners, warnings, settings, errors);
            ApplyLayer("Services", pack.Id, rawLayers, services, owners, warnings, settings, errors);
            ApplyLayer("CraftingRecipes", pack.Id, rawLayers, craftingRecipes, owners, warnings, settings, errors);
            ApplyLayer("EconomyPolicies", pack.Id, rawLayers, economyPolicies, owners, warnings, settings, errors);
            ApplyLayer("WorldgenThemes", pack.Id, rawLayers, worldgenThemes, owners, warnings, settings, errors);
            ApplyLayer("QuestTemplates", pack.Id, rawLayers, questTemplates, owners, warnings, settings, errors);
            ApplyLayer("LootTables", pack.Id, rawLayers, lootTables, owners, warnings, settings, errors);
            ApplyLayer("NpcTemplates", pack.Id, rawLayers, npcTemplates, owners, warnings, settings, errors);
            ApplyLayer("NameTables", pack.Id, rawLayers, nameTables, owners, warnings, settings, errors);
            ApplyLayer("NameCultures", pack.Id, rawLayers, nameCultures, owners, warnings, settings, errors);
            ApplyLayer("FactionArchetypes", pack.Id, rawLayers, factionArchetypes, owners, warnings, settings, errors);
            ApplyLayer("JurisdictionArchetypes", pack.Id, rawLayers, jurisdictionArchetypes, owners, warnings, settings, errors);
            ApplyLayer("EconomyArchetypes", pack.Id, rawLayers, economyArchetypes, owners, warnings, settings, errors);
            ApplyLayer("MerchantArchetypes", pack.Id, rawLayers, merchantArchetypes, owners, warnings, settings, errors);
            ApplyLayer("DialogueArchetypes", pack.Id, rawLayers, dialogueArchetypes, owners, warnings, settings, errors);

            if (pack.Manifest.Removals is not null)
            {
                foreach (var (contentType, ids) in pack.Manifest.Removals)
                {
                    foreach (var id in ids)
                    {
                        if (CoreProtectedContent.IsRemovalProtected(contentType, id))
                        {
                            errors.Add(new PackValidationError(
                                "protected_core_removal",
                                $"Pack '{pack.Id}' cannot remove protected core {contentType} record '{id}'.",
                                pack.Id));
                            continue;
                        }

                        var removed = RemoveByType(
                            contentType,
                            id,
                            classes,
                            species,
                            spells,
                            items,
                            monsters,
                            backgrounds,
                            feats,
                            skills,
                            languages,
                            conditions,
                            scenes,
                            lightSources,
                            traps,
                            encounterTables,
                            hazards,
                            worldStates,
                            dialogues,
                            quests,
                            localizations,
                            factions,
                            crimes,
                            jurisdictions,
                            merchants,
                            services,
                            craftingRecipes,
                            economyPolicies,
                            worldgenThemes,
                            questTemplates,
                            lootTables,
                            npcTemplates,
                            nameTables,
                            nameCultures,
                            factionArchetypes,
                            jurisdictionArchetypes,
                            economyArchetypes,
                            merchantArchetypes,
                            dialogueArchetypes);

                        if (removed && owners.TryGetValue(contentType, out var typeOwners) && typeOwners.TryGetValue(id, out var prevOwner))
                        {
                            warnings.Add(new PackConflictWarning(contentType, id, prevOwner, pack.Id, IsRemoval: true));
                            typeOwners.Remove(id);
                        }
                    }
                }
            }
        }

        if (errors.Count > 0)
        {
            return new PackCompositionResult(false, null, orderedPacks, warnings, errors);
        }

        var fingerprint = ComputeLoadOrderFingerprint(orderedPacks);
        var content = new GameContent
        {
            Classes = classes,
            Species = species,
            Spells = spells,
            Items = items,
            Monsters = monsters,
            Backgrounds = backgrounds,
            Feats = feats,
            Skills = skills,
            Languages = languages,
            Conditions = conditions,
            Scenes = scenes,
            LightSources = lightSources,
            Traps = traps,
            EncounterTables = encounterTables,
            Hazards = hazards,
            WorldStates = worldStates,
            Dialogues = dialogues,
            Quests = quests,
            Localizations = localizations,
            Factions = factions,
            Crimes = crimes,
            Jurisdictions = jurisdictions,
            Merchants = merchants,
            Services = services,
            CraftingRecipes = craftingRecipes,
            EconomyPolicies = economyPolicies,
            WorldgenThemes = worldgenThemes,
            QuestTemplates = questTemplates,
            LootTables = lootTables,
            NpcTemplates = npcTemplates,
            NameTables = nameTables,
            NameCultures = nameCultures,
            FactionArchetypes = factionArchetypes,
            JurisdictionArchetypes = jurisdictionArchetypes,
            EconomyArchetypes = economyArchetypes,
            MerchantArchetypes = merchantArchetypes,
            DialogueArchetypes = dialogueArchetypes,
            Version = new ContentVersion(1, 0, 0, fingerprint),
            LoadedAt = DateTime.UtcNow,
        };

        // Validate campaign manifest references against composed content
        var campaignPack = orderedPacks.FirstOrDefault(p => p.Kind == PackKind.Campaign);
        if (campaignPack?.Manifest.Campaign is { } campaign)
        {
            if ((campaign.WorldMode == WorldMode.Authored || campaign.WorldMode == WorldMode.Hybrid) &&
                !string.IsNullOrWhiteSpace(campaign.StartingSceneId) &&
                !content.Scenes.ContainsKey(campaign.StartingSceneId))
            {
                errors.Add(new PackValidationError(
                    "missing_starting_scene",
                    $"Campaign '{campaignPack.Id}' startingSceneId '{campaign.StartingSceneId}' was not found in composed scenes.",
                    campaignPack.Id));
            }

            if (!string.IsNullOrWhiteSpace(campaign.InitialWorldStateId) &&
                !content.WorldStates.ContainsKey(campaign.InitialWorldStateId))
            {
                errors.Add(new PackValidationError(
                    "missing_world_state",
                    $"Campaign '{campaignPack.Id}' initialWorldStateId '{campaign.InitialWorldStateId}' was not found in composed world states.",
                    campaignPack.Id));
            }

            if (campaign.StartingQuestIds is { Count: > 0 })
            {
                foreach (var questId in campaign.StartingQuestIds)
                {
                    if (!content.Quests.ContainsKey(questId))
                    {
                        errors.Add(new PackValidationError(
                            "missing_starting_quest",
                            $"Campaign '{campaignPack.Id}' startingQuestId '{questId}' was not found in composed quests.",
                            campaignPack.Id));
                    }
                }
            }

            if (campaign.WorldgenThemeIds is not null)
            {
                foreach (var themeId in campaign.WorldgenThemeIds)
                {
                    if (!content.WorldgenThemes.ContainsKey(themeId))
                    {
                        errors.Add(new PackValidationError(
                            "missing_worldgen_theme",
                            $"Campaign '{campaignPack.Id}' worldgenThemeId '{themeId}' was not found in composed themes.",
                            campaignPack.Id));
                    }
                }
            }
        }

        if (validateDomainRules && errors.Count == 0)
        {
            foreach (var err in DialogueQuestContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }

            foreach (var err in FactionGuildContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }

            foreach (var err in CrimeJusticeContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }

            foreach (var err in MerchantEconomyContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }

            foreach (var err in ProceduralContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }

            foreach (var err in SceneContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }

            foreach (var err in CharacterEffectContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }

            foreach (var err in StartingKitContentValidator.Validate(content))
            {
                errors.Add(new PackValidationError("domain_validation", err));
            }
        }

        return errors.Count == 0
            ? new PackCompositionResult(true, content, orderedPacks, warnings, errors, fingerprint)
            : new PackCompositionResult(false, null, orderedPacks, warnings, errors, fingerprint);
    }

    /// <summary>
    /// Checks whether a Mod pack is compatible with a given Campaign or Generator Pack,
    /// evaluating explicit <c>compatibleWorldModes</c>, <c>targetCampaignIds</c>, and direct/transitive campaign dependencies.
    /// </summary>
    /// <param name="mod">Mod pack descriptor to evaluate.</param>
    /// <param name="campaign">Optional target campaign or generator pack descriptor.</param>
    /// <param name="knownPacks">Optional lookup of known packs used to inspect transitive dependencies.</param>
    /// <returns>Compatibility result indicating whether the mod can load with the campaign.</returns>
    public static ModCompatibilityResult CheckModCompatibility(
        PackDescriptor mod,
        PackDescriptor? campaign,
        IReadOnlyDictionary<string, PackDescriptor>? knownPacks = null)
    {
        ArgumentNullException.ThrowIfNull(mod);
        if (mod.Kind != PackKind.Mod)
        {
            return new ModCompatibilityResult(false, "not_a_mod", $"Pack '{mod.Id}' is kind '{mod.Kind}', not a Mod.");
        }

        var visited = new HashSet<string>(StringComparer.Ordinal);
        return CheckModCompatibilityCore(mod, mod.Id, campaign, knownPacks, visited);
    }

    /// <summary>Computes a deterministic SHA-256 fingerprint for an ordered list of packs.</summary>
    /// <param name="orderedPacks">Ordered pack descriptors.</param>
    /// <returns>Lowercase hex SHA-256 fingerprint.</returns>
    public static string ComputeLoadOrderFingerprint(IReadOnlyList<PackDescriptor> orderedPacks)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var pack in orderedPacks)
        {
            hash.AppendData(Encoding.UTF8.GetBytes($"{pack.Id}@{pack.Version}:{pack.ComputedHash}\n"));
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static ContentPackManifest ParseManifest(string json, JsonSerializerSettings settings, string source)
    {
        var manifest = JsonConvert.DeserializeObject<ContentPackManifest>(json, settings)
            ?? throw new InvalidDataException($"Could not deserialize pack.json from {source}");
        if (string.IsNullOrWhiteSpace(manifest.Id))
        {
            throw new InvalidDataException($"pack.json in {source} is missing required 'id'.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            throw new InvalidDataException($"pack.json in {source} is missing required 'name'.");
        }

        if (!SemVer.TryParse(manifest.Version, out _))
        {
            throw new InvalidDataException($"pack.json in {source} has invalid SemVer 'version': '{manifest.Version}'.");
        }

        if (manifest.Kind == PackKind.Campaign && manifest.Campaign is null)
        {
            throw new InvalidDataException($"Campaign pack '{manifest.Id}' in {source} is missing required 'campaign' metadata.");
        }

        if (manifest.Kind != PackKind.Mod && manifest.Mod is not null)
        {
            throw new InvalidDataException($"Pack '{manifest.Id}' of kind '{manifest.Kind}' in {source} cannot declare 'mod' metadata.");
        }

        return manifest;
    }

    private static ModCompatibilityResult CheckModCompatibilityCore(
        PackDescriptor current,
        string rootModId,
        PackDescriptor? campaign,
        IReadOnlyDictionary<string, PackDescriptor>? knownPacks,
        HashSet<string> visited)
    {
        if (!visited.Add(current.Id))
        {
            return ModCompatibilityResult.Compatible;
        }

        var modMeta = current.Manifest.Mod;
        if (campaign is null)
        {
            if (modMeta?.TargetCampaignIds is { Count: > 0 } targets)
            {
                return new ModCompatibilityResult(
                    false,
                    "incompatible_mod_campaign",
                    $"Mod '{rootModId}' targets campaign(s) [{string.Join(", ", targets)}] and requires a matching campaign.");
            }
        }
        else
        {
            var worldMode = campaign.Manifest.Campaign?.WorldMode ?? WorldMode.Authored;
            if (modMeta?.CompatibleWorldModes is { Count: > 0 } modes && !modes.Contains(worldMode))
            {
                return new ModCompatibilityResult(
                    false,
                    "incompatible_mod_world_mode",
                    $"Mod '{rootModId}' is not compatible with world mode '{worldMode}' (campaign '{campaign.Id}').");
            }

            if (modMeta?.TargetCampaignIds is { Count: > 0 } targets &&
                !targets.Contains(campaign.Id, StringComparer.Ordinal))
            {
                return new ModCompatibilityResult(
                    false,
                    "incompatible_mod_campaign",
                    $"Mod '{rootModId}' targets campaign(s) [{string.Join(", ", targets)}] and cannot be loaded with '{campaign.Id}'.");
            }
        }

        if (knownPacks is not null && current.Manifest.Dependencies is { Count: > 0 } deps)
        {
            foreach (var dep in deps)
            {
                if (!knownPacks.TryGetValue(dep.Id, out var depPack))
                {
                    continue;
                }

                if (depPack.Kind == PackKind.Campaign)
                {
                    if (campaign is null || !string.Equals(depPack.Id, campaign.Id, StringComparison.Ordinal))
                    {
                        return new ModCompatibilityResult(
                            false,
                            "incompatible_mod_campaign",
                            $"Mod '{rootModId}' depends on campaign '{depPack.Id}' and cannot be loaded with '{campaign?.Id ?? "none"}'.");
                    }
                }
                else if (depPack.Kind == PackKind.Mod)
                {
                    var nested = CheckModCompatibilityCore(depPack, rootModId, campaign, knownPacks, visited);
                    if (!nested.IsCompatible)
                    {
                        return nested;
                    }
                }
            }
        }

        return ModCompatibilityResult.Compatible;
    }

    private static void ValidateLoadOrderStructure(
        IReadOnlyList<PackDescriptor> orderedPacks,
        string engineVersion,
        List<PackValidationError> errors)
    {
        if (orderedPacks[0].Kind != PackKind.Base)
        {
            errors.Add(new PackValidationError("missing_base_pack", $"First pack in load order must be kind 'base', found '{orderedPacks[0].Kind}'.", orderedPacks[0].Id));
        }

        var hasEngineVer = SemVer.TryParse(engineVersion, out var parsedEngine);
        var loaded = new Dictionary<string, SemVer>(StringComparer.Ordinal);
        var loadedPacks = new Dictionary<string, PackDescriptor>(StringComparer.Ordinal);
        var campaignSeen = false;
        PackDescriptor? activeCampaign = null;

        for (var i = 0; i < orderedPacks.Count; i++)
        {
            var pack = orderedPacks[i];
            if (loaded.ContainsKey(pack.Id))
            {
                errors.Add(new PackValidationError("duplicate_pack", $"Pack '{pack.Id}' appears more than once in load order.", pack.Id));
                continue;
            }

            if (i > 0 && pack.Kind == PackKind.Base)
            {
                errors.Add(new PackValidationError("multiple_base_packs", $"Only one Base Rules pack is allowed (extra: '{pack.Id}').", pack.Id));
            }

            if (pack.Kind == PackKind.Campaign)
            {
                if (campaignSeen)
                {
                    errors.Add(new PackValidationError("multiple_campaigns", $"Only one Campaign pack may be active per session (extra: '{pack.Id}').", pack.Id));
                }

                if (i != 1)
                {
                    errors.Add(new PackValidationError("campaign_order", $"Campaign pack '{pack.Id}' must immediately follow Base Rules.", pack.Id));
                }

                campaignSeen = true;
                activeCampaign = pack;
            }

            if (pack.Kind != PackKind.Mod && pack.Manifest.Mod is not null)
            {
                errors.Add(new PackValidationError(
                    "invalid_mod_metadata",
                    $"Pack '{pack.Id}' of kind '{pack.Kind}' cannot declare 'mod' metadata.",
                    pack.Id));
            }

            if (pack.Kind == PackKind.Mod)
            {
                var compat = CheckModCompatibility(pack, activeCampaign, loadedPacks);
                if (!compat.IsCompatible)
                {
                    errors.Add(new PackValidationError(
                        compat.ErrorCode ?? "incompatible_mod",
                        compat.Reason ?? $"Mod '{pack.Id}' is incompatible with active campaign '{activeCampaign?.Id ?? "none"}'.",
                        pack.Id));
                }
            }

            if (hasEngineVer && !string.IsNullOrWhiteSpace(pack.Manifest.MinEngineVersion))
            {
                if (!SemVer.TryParse(pack.Manifest.MinEngineVersion, out var minVer) || parsedEngine.CompareTo(minVer) < 0)
                {
                    errors.Add(new PackValidationError(
                        "engine_version_mismatch",
                        $"Pack '{pack.Id}' requires engine version >= {pack.Manifest.MinEngineVersion}, current is {engineVersion}.",
                        pack.Id));
                }
            }

            if (pack.Manifest.Dependencies is not null)
            {
                foreach (var dep in pack.Manifest.Dependencies)
                {
                    if (!loaded.TryGetValue(dep.Id, out var depVer))
                    {
                        errors.Add(new PackValidationError(
                            "missing_dependency",
                            $"Pack '{pack.Id}' depends on '{dep.Id}' ({dep.VersionRange ?? "*"}), which is not loaded before it.",
                            pack.Id));
                    }
                    else if (!depVer.Satisfies(dep.VersionRange))
                    {
                        errors.Add(new PackValidationError(
                            "dependency_version_mismatch",
                            $"Pack '{pack.Id}' requires '{dep.Id}' {dep.VersionRange}, but version {depVer} is loaded.",
                            pack.Id));
                    }
                }
            }

            if (SemVer.TryParse(pack.Version, out var parsedPackVer))
            {
                loaded[pack.Id] = parsedPackVer;
            }

            loadedPacks[pack.Id] = pack;
        }
    }

    private static Dictionary<string, Dictionary<string, string>> ReadPackJsonRecords(PackDescriptor pack)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        if (pack.SourceKind == PackSourceKind.Directory)
        {
            foreach (var type in AllContentTypes)
            {
                var dir = Path.Combine(pack.SourcePath, type);
                if (!Directory.Exists(dir))
                {
                    continue;
                }

                var records = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var file in Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal))
                {
                    var key = Path.GetFileNameWithoutExtension(file);
                    records[key] = File.ReadAllText(file);
                }

                if (records.Count > 0)
                {
                    result[type] = records;
                }
            }

            return result;
        }

        using var archive = ZipFile.OpenRead(pack.SourcePath);
        if (pack.IsCompiled)
        {
            foreach (var type in AllContentTypes)
            {
                var msgpackName = $"Compiled/{type.ToLowerInvariant()}.msgpack";
                var entry = archive.Entries.FirstOrDefault(e =>
                    string.Equals(e.FullName.Replace('\\', '/'), msgpackName, StringComparison.OrdinalIgnoreCase));
                if (entry is null)
                {
                    continue;
                }

                using var stream = entry.Open();
                using var ms = new MemoryStream();
                stream.CopyTo(ms);

                // Convert MessagePack directly to JSON so integer wire types stay integers
                // (deserializing to object yields doubles like 11.0, which fail int deserialization).
                var map = JObject.Parse(MessagePackSerializer.ConvertToJson(ms.ToArray()));
                var records = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var property in map.Properties())
                {
                    records[property.Name] = property.Value.ToString(Formatting.None);
                }

                if (records.Count > 0)
                {
                    result[type] = records;
                }
            }

            if (result.Count > 0)
            {
                return result;
            }
        }

        foreach (var entry in archive.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal))
        {
            var normalized = entry.FullName.Replace('\\', '/');
            if (!normalized.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(normalized, "pack.json", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("Compiled/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var slash = normalized.IndexOf('/');
            if (slash <= 0)
            {
                continue;
            }

            var type = normalized[..slash];
            var fileName = normalized[(slash + 1)..];
            if (fileName.Contains('/'))
            {
                continue;
            }

            if (!result.TryGetValue(type, out var records))
            {
                records = new Dictionary<string, string>(StringComparer.Ordinal);
                result[type] = records;
            }

            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            records[Path.GetFileNameWithoutExtension(fileName)] = reader.ReadToEnd();
        }

        return result;
    }

    private static void ApplyLayer<T>(
        string contentType,
        string packId,
        Dictionary<string, Dictionary<string, string>> rawLayers,
        SortedDictionary<string, T> target,
        Dictionary<string, Dictionary<string, string>> owners,
        List<PackConflictWarning> warnings,
        JsonSerializerSettings settings,
        List<PackValidationError> errors)
        where T : ContentDefinition
    {
        if (!rawLayers.TryGetValue(contentType, out var records))
        {
            return;
        }

        if (!owners.TryGetValue(contentType, out var typeOwners))
        {
            typeOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            owners[contentType] = typeOwners;
        }

        foreach (var (fileKey, json) in records.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
        {
            try
            {
                var definition = JsonConvert.DeserializeObject<T>(json, settings);
                if (definition is null)
                {
                    errors.Add(new PackValidationError("deserialization_error", $"Could not deserialize {contentType}/{fileKey} in pack '{packId}'.", packId));
                    continue;
                }

                var id = string.IsNullOrWhiteSpace(definition.Id) ? fileKey : definition.Id;
                if (typeOwners.TryGetValue(id, out var previousOwner) && !string.Equals(previousOwner, packId, StringComparison.Ordinal))
                {
                    warnings.Add(new PackConflictWarning(contentType, id, previousOwner, packId, IsRemoval: false));
                }

                target[id] = definition;
                typeOwners[id] = packId;
            }
            catch (Exception ex)
            {
                errors.Add(new PackValidationError("deserialization_error", $"{contentType}/{fileKey} in pack '{packId}': {ex.Message}", packId));
            }
        }
    }

    private static bool RemoveByType(
        string contentType,
        string id,
        SortedDictionary<string, ClassDefinition> classes,
        SortedDictionary<string, SpeciesDefinition> species,
        SortedDictionary<string, SpellDefinition> spells,
        SortedDictionary<string, ItemDefinition> items,
        SortedDictionary<string, MonsterDefinition> monsters,
        SortedDictionary<string, BackgroundDefinition> backgrounds,
        SortedDictionary<string, FeatDefinition> feats,
        SortedDictionary<string, SkillDefinition> skills,
        SortedDictionary<string, LanguageDefinition> languages,
        SortedDictionary<string, ConditionDefinition> conditions,
        SortedDictionary<string, SceneDefinition> scenes,
        SortedDictionary<string, LightSourceDefinition> lightSources,
        SortedDictionary<string, TrapDefinition> traps,
        SortedDictionary<string, EncounterTableDefinition> encounterTables,
        SortedDictionary<string, HazardDefinition> hazards,
        SortedDictionary<string, WorldStateCatalogDefinition> worldStates,
        SortedDictionary<string, DialogueDefinition> dialogues,
        SortedDictionary<string, QuestDefinition> quests,
        SortedDictionary<string, LocalizationTableDefinition> localizations,
        SortedDictionary<string, FactionDefinition> factions,
        SortedDictionary<string, CrimeDefinition> crimes,
        SortedDictionary<string, JurisdictionDefinition> jurisdictions,
        SortedDictionary<string, MerchantDefinition> merchants,
        SortedDictionary<string, ServiceDefinition> services,
        SortedDictionary<string, CraftingRecipeDefinition> craftingRecipes,
        SortedDictionary<string, EconomyPolicyDefinition> economyPolicies,
        SortedDictionary<string, WorldgenThemeDefinition> worldgenThemes,
        SortedDictionary<string, QuestTemplateDefinition> questTemplates,
        SortedDictionary<string, LootTableDefinition> lootTables,
        SortedDictionary<string, NpcTemplateDefinition> npcTemplates,
        SortedDictionary<string, NameTableDefinition> nameTables,
        SortedDictionary<string, NameCultureDefinition> nameCultures,
        SortedDictionary<string, FactionArchetypeDefinition> factionArchetypes,
        SortedDictionary<string, JurisdictionArchetypeDefinition> jurisdictionArchetypes,
        SortedDictionary<string, EconomyArchetypeDefinition> economyArchetypes,
        SortedDictionary<string, MerchantArchetypeDefinition> merchantArchetypes,
        SortedDictionary<string, DialogueArchetypeDefinition> dialogueArchetypes)
        => contentType.ToLowerInvariant() switch
        {
            "classes" => classes.Remove(id),
            "species" => species.Remove(id),
            "spells" => spells.Remove(id),
            "items" => items.Remove(id),
            "monsters" => monsters.Remove(id),
            "backgrounds" => backgrounds.Remove(id),
            "feats" => feats.Remove(id),
            "skills" => skills.Remove(id),
            "languages" => languages.Remove(id),
            "conditions" => conditions.Remove(id),
            "scenes" => scenes.Remove(id),
            "lightsources" => lightSources.Remove(id),
            "traps" => traps.Remove(id),
            "encountertables" => encounterTables.Remove(id),
            "hazards" => hazards.Remove(id),
            "worldstates" => worldStates.Remove(id),
            "dialogues" => dialogues.Remove(id),
            "quests" => quests.Remove(id),
            "localizations" => localizations.Remove(id),
            "factions" => factions.Remove(id),
            "crimes" => crimes.Remove(id),
            "jurisdictions" => jurisdictions.Remove(id),
            "merchants" => merchants.Remove(id),
            "services" => services.Remove(id),
            "craftingrecipes" => craftingRecipes.Remove(id),
            "economypolicies" => economyPolicies.Remove(id),
            "worldgenthemes" => worldgenThemes.Remove(id),
            "questtemplates" => questTemplates.Remove(id),
            "loottables" => lootTables.Remove(id),
            "npctemplates" => npcTemplates.Remove(id),
            "nametables" => nameTables.Remove(id),
            "namecultures" => nameCultures.Remove(id),
            "factionarchetypes" => factionArchetypes.Remove(id),
            "jurisdictionarchetypes" => jurisdictionArchetypes.Remove(id),
            "economyarchetypes" => economyArchetypes.Remove(id),
            "merchantarchetypes" => merchantArchetypes.Remove(id),
            "dialoguearchetypes" => dialogueArchetypes.Remove(id),
            _ => false,
        };

    private static string NormalizeManifestForHash(string manifestJson)
    {
        var obj = JObject.Parse(manifestJson);
        obj.Remove("contentHash");
        return obj.ToString(Formatting.None);
    }

    private static string ComputeDirectoryHash(string packDir, string manifestJson)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes("pack.json"));
        hash.AppendData(Encoding.UTF8.GetBytes(NormalizeManifestForHash(manifestJson)));

        foreach (var file in AllContentTypes
            .Select(f => Path.Combine(packDir, f))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.GetFiles(d, "*.json"))
            .OrderBy(f => f, StringComparer.Ordinal))
        {
            var relative = Path.GetRelativePath(packDir, file).Replace('\\', '/');
            hash.AppendData(Encoding.UTF8.GetBytes(relative));
            hash.AppendData(File.ReadAllBytes(file));
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static string ComputeArchiveHash(ZipArchive archive, string manifestJson)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes("pack.json"));
        hash.AppendData(Encoding.UTF8.GetBytes(NormalizeManifestForHash(manifestJson)));

        foreach (var entry in archive.Entries
            .Where(e => !string.Equals(e.FullName.Replace('\\', '/'), "pack.json", StringComparison.OrdinalIgnoreCase) &&
                        !e.FullName.EndsWith("/", StringComparison.Ordinal))
            .OrderBy(e => e.FullName.Replace('\\', '/'), StringComparer.Ordinal))
        {
            var normalized = entry.FullName.Replace('\\', '/');
            hash.AppendData(Encoding.UTF8.GetBytes(normalized));
            using var stream = entry.Open();
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            hash.AppendData(ms.ToArray());
        }

        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
}

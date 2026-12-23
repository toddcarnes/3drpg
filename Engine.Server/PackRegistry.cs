// <copyright file="PackRegistry.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Collections.Concurrent;
using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>Result of importing a .3drpgpack archive into the Pack Registry.</summary>
/// <param name="Success">Whether import succeeded.</param>
/// <param name="Pack">Imported pack descriptor when successful.</param>
/// <param name="Code">Structured error code when failed.</param>
/// <param name="Message">Human-readable status or error message.</param>
/// <param name="Warnings">Non-blocking warnings.</param>
public sealed record PackImportResult(
    bool Success,
    PackDescriptor? Pack = null,
    string? Code = null,
    string Message = "",
    IReadOnlyList<string>? Warnings = null);

/// <summary>Result of uninstalling a user Content Pack.</summary>
/// <param name="Success">Whether uninstall succeeded.</param>
/// <param name="PackId">Target pack id.</param>
/// <param name="ReferencingSaveIds">Save ids referencing this pack.</param>
/// <param name="Code">Structured status or error code.</param>
/// <param name="Message">Human-readable status or error message.</param>
public sealed record PackUninstallResult(
    bool Success,
    string PackId,
    IReadOnlyList<string> ReferencingSaveIds,
    string? Code = null,
    string Message = "");

/// <summary>
/// Server-side Content Pack Registry scanning built-in and user packs by lightweight manifest/hash
/// and caching immutable per-session composed GameContent by load-order fingerprint.
/// </summary>
public sealed class PackRegistry
{
    private readonly string? builtInContentRoot;
    private readonly string? userPacksRoot;
    private readonly object sync = new();
    private readonly Dictionary<string, PackDescriptor> packs = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, PackCompositionResult> compositionCache = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="PackRegistry"/> class.
    /// </summary>
    /// <param name="builtInContentRoot">Optional path to built-in Content directory (Base/, Campaigns/, Mods/).</param>
    /// <param name="userPacksRoot">Optional path to user-installed packs directory (campaigns/, mods/).</param>
    public PackRegistry(string? builtInContentRoot, string? userPacksRoot = null)
    {
        this.builtInContentRoot = string.IsNullOrWhiteSpace(builtInContentRoot) ? null : Path.GetFullPath(builtInContentRoot);
        this.userPacksRoot = string.IsNullOrWhiteSpace(userPacksRoot) ? null : Path.GetFullPath(userPacksRoot);
        this.Refresh();
    }

    /// <summary>Gets all discovered packs ordered by kind then id.</summary>
    public IReadOnlyList<PackDescriptor> Packs
    {
        get
        {
            lock (this.sync)
            {
                return this.packs.Values
                    .OrderBy(p => p.Kind)
                    .ThenBy(p => p.Id, StringComparer.Ordinal)
                    .ToArray();
            }
        }
    }

    /// <summary>Gets discovered packs filtered by kind.</summary>
    /// <param name="kind">Pack kind.</param>
    /// <returns>Matching packs.</returns>
    public IReadOnlyList<PackDescriptor> GetByKind(PackKind kind)
    {
        lock (this.sync)
        {
            return this.packs.Values
                .Where(p => p.Kind == kind)
                .OrderBy(p => p.Id, StringComparer.Ordinal)
                .ToArray();
        }
    }

    /// <summary>Looks up a pack descriptor by id.</summary>
    /// <param name="packId">Pack identifier.</param>
    /// <returns>Descriptor or null.</returns>
    public PackDescriptor? GetPack(string packId)
    {
        if (string.IsNullOrWhiteSpace(packId))
        {
            return null;
        }

        lock (this.sync)
        {
            return this.packs.TryGetValue(packId, out var descriptor) ? descriptor : null;
        }
    }

    /// <summary>Checks whether a registered Mod pack is compatible with a given Campaign or Generator Pack.</summary>
    /// <param name="modId">Mod pack identifier.</param>
    /// <param name="campaignId">Optional target campaign or generator pack identifier.</param>
    /// <returns>Compatibility result.</returns>
    public ModCompatibilityResult CheckModCompatibility(string modId, string? campaignId)
    {
        if (string.IsNullOrWhiteSpace(modId))
        {
            return new ModCompatibilityResult(false, "missing_mod", "Mod pack id is required.");
        }

        lock (this.sync)
        {
            if (!this.packs.TryGetValue(modId, out var mod))
            {
                return new ModCompatibilityResult(false, "missing_mod", $"Mod pack '{modId}' is not installed.");
            }

            PackDescriptor? campaign = null;
            if (!string.IsNullOrWhiteSpace(campaignId))
            {
                if (!this.packs.TryGetValue(campaignId, out campaign))
                {
                    return new ModCompatibilityResult(false, "missing_campaign", $"Campaign pack '{campaignId}' is not installed.");
                }

                if (campaign.Kind != PackKind.Campaign)
                {
                    return new ModCompatibilityResult(false, "invalid_campaign_kind", $"Pack '{campaignId}' is kind '{campaign.Kind}', not 'campaign'.");
                }
            }

            return ContentPackLoader.CheckModCompatibility(mod, campaign, this.packs);
        }
    }

    /// <summary>Gets all registered Mod packs compatible with the specified Campaign or Generator Pack.</summary>
    /// <param name="campaignId">Optional target campaign or generator pack identifier.</param>
    /// <returns>Ordered list of compatible mod descriptors.</returns>
    public IReadOnlyList<PackDescriptor> GetCompatibleMods(string? campaignId)
    {
        lock (this.sync)
        {
            PackDescriptor? campaign = null;
            if (!string.IsNullOrWhiteSpace(campaignId))
            {
                if (!this.packs.TryGetValue(campaignId, out campaign) || campaign.Kind != PackKind.Campaign)
                {
                    return Array.Empty<PackDescriptor>();
                }
            }

            return this.packs.Values
                .Where(p => p.Kind == PackKind.Mod && ContentPackLoader.CheckModCompatibility(p, campaign, this.packs).IsCompatible)
                .OrderBy(p => p.Id, StringComparer.Ordinal)
                .ToArray();
        }
    }

    /// <summary>Rescans built-in and user pack directories and clears the composition cache.</summary>
    public void Refresh()
    {
        lock (this.sync)
        {
            this.packs.Clear();
            this.compositionCache.Clear();

            if (!string.IsNullOrWhiteSpace(this.builtInContentRoot))
            {
                foreach (var pack in ContentPackLoader.DiscoverBuiltInPacks(this.builtInContentRoot))
                {
                    this.packs[pack.Id] = pack;
                }
            }

            if (!string.IsNullOrWhiteSpace(this.userPacksRoot) && Directory.Exists(this.userPacksRoot))
            {
                var scanDirs = new[]
                {
                    this.userPacksRoot,
                    Path.Combine(this.userPacksRoot, "campaigns"),
                    Path.Combine(this.userPacksRoot, "mods"),
                };
                foreach (var dir in scanDirs)
                {
                    foreach (var pack in ContentPackLoader.DiscoverPacksInDirectory(dir, isBuiltIn: false))
                    {
                        // Never allow a user pack to replace the built-in Base Rules pack.
                        if (pack.Kind == PackKind.Base && this.packs.TryGetValue(pack.Id, out var existing) && existing.IsBuiltIn)
                        {
                            continue;
                        }

                        this.packs[pack.Id] = pack;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Resolves Base Rules + optional Campaign + ordered Mods and returns cached immutable composed GameContent.
    /// </summary>
    /// <param name="campaignId">Optional campaign pack id.</param>
    /// <param name="modPackIds">Optional ordered mod pack ids.</param>
    /// <param name="validateDomainRules">Whether to run full domain validators.</param>
    /// <returns>Composition result.</returns>
    public PackCompositionResult ResolveAndCompose(
        string? campaignId,
        IReadOnlyList<string>? modPackIds = null,
        bool validateDomainRules = true)
    {
        var ordered = new List<PackDescriptor>();
        var errors = new List<PackValidationError>();

        lock (this.sync)
        {
            var basePack = this.packs.Values.FirstOrDefault(p => p.Kind == PackKind.Base);
            if (basePack is null)
            {
                errors.Add(new PackValidationError("missing_base_pack", "No Base Rules pack is registered on this server."));
                return new PackCompositionResult(false, null, ordered, Array.Empty<PackConflictWarning>(), errors);
            }

            ordered.Add(basePack);

            if (!string.IsNullOrWhiteSpace(campaignId))
            {
                if (!this.packs.TryGetValue(campaignId, out var campaign))
                {
                    errors.Add(new PackValidationError("missing_campaign", $"Campaign pack '{campaignId}' is not installed.", campaignId));
                }
                else if (campaign.Kind != PackKind.Campaign)
                {
                    errors.Add(new PackValidationError("invalid_campaign_kind", $"Pack '{campaignId}' is kind '{campaign.Kind}', not 'campaign'.", campaignId));
                }
                else
                {
                    ordered.Add(campaign);
                }
            }

            if (modPackIds is not null)
            {
                foreach (var modId in modPackIds.Where(id => !string.IsNullOrWhiteSpace(id)))
                {
                    if (!this.packs.TryGetValue(modId, out var mod))
                    {
                        errors.Add(new PackValidationError("missing_mod", $"Mod pack '{modId}' is not installed.", modId));
                    }
                    else if (mod.Kind != PackKind.Mod)
                    {
                        errors.Add(new PackValidationError("invalid_mod_kind", $"Pack '{modId}' is kind '{mod.Kind}', not 'mod'.", modId));
                    }
                    else
                    {
                        ordered.Add(mod);
                    }
                }
            }
        }

        if (errors.Count > 0)
        {
            return new PackCompositionResult(false, null, ordered, Array.Empty<PackConflictWarning>(), errors);
        }

        var fingerprint = ContentPackLoader.ComputeLoadOrderFingerprint(ordered);
        var cacheKey = $"{fingerprint}:{(validateDomainRules ? "1" : "0")}";
        if (this.compositionCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        var result = ContentPackLoader.Compose(ordered, validateDomainRules);
        if (result.Success)
        {
            this.compositionCache[cacheKey] = result;
        }

        return result;
    }

    /// <summary>
    /// Validates and installs a .3drpgpack ZIP archive into the user packs directory, then refreshes the registry.
    /// </summary>
    /// <param name="fileName">Source file name (must end in .3drpgpack).</param>
    /// <param name="archiveBytes">Raw ZIP bytes.</param>
    /// <returns>Import result.</returns>
    public PackImportResult ImportArchive(string fileName, byte[] archiveBytes)
    {
        if (string.IsNullOrWhiteSpace(this.userPacksRoot))
        {
            return new PackImportResult(false, Code: "packs_dir_unconfigured", Message: "User packs directory is not configured.");
        }

        if (string.IsNullOrWhiteSpace(fileName) || !fileName.EndsWith(ContentPackLoader.ArchiveExtension, StringComparison.OrdinalIgnoreCase))
        {
            return new PackImportResult(false, Code: "invalid_extension", Message: $"Imported file must end with '{ContentPackLoader.ArchiveExtension}'.");
        }

        if (archiveBytes is null || archiveBytes.Length == 0)
        {
            return new PackImportResult(false, Code: "archive_empty", Message: "Archive payload is empty.");
        }

        if (archiveBytes.Length > ContentPackLoader.DefaultMaxArchiveBytes)
        {
            return new PackImportResult(false, Code: "archive_too_large", Message: $"Archive exceeds maximum size of {ContentPackLoader.DefaultMaxArchiveBytes} bytes.");
        }

        var tempFile = Path.Combine(Path.GetTempPath(), $"3drpg-import-{Guid.NewGuid():N}{ContentPackLoader.ArchiveExtension}");
        try
        {
            File.WriteAllBytes(tempFile, archiveBytes);
            var safetyErrors = ContentPackLoader.ValidateArchiveSafety(tempFile);
            if (safetyErrors.Count > 0)
            {
                return new PackImportResult(false, Code: safetyErrors[0].Code, Message: safetyErrors[0].Message);
            }

            PackDescriptor descriptor;
            try
            {
                descriptor = ContentPackLoader.ReadDescriptor(tempFile, isBuiltIn: false);
            }
            catch (Exception ex)
            {
                return new PackImportResult(false, Code: "invalid_manifest", Message: ex.Message);
            }

            if (descriptor.Kind == PackKind.Base)
            {
                return new PackImportResult(false, Code: "cannot_import_base", Message: "Base Rules packs cannot be imported or overwritten.");
            }

            // Validate composition against Base Rules (if Base is present) to catch deserialization or core-removal errors early.
            var warnings = new List<string>();
            var basePack = this.GetByKind(PackKind.Base).FirstOrDefault();
            if (basePack is not null)
            {
                var checkStack = new List<PackDescriptor> { basePack, descriptor };
                var composed = ContentPackLoader.Compose(checkStack, validateDomainRules: false);
                if (!composed.Success)
                {
                    var nonDepErrors = composed.Errors
                        .Where(e => e.Code != "missing_dependency" && e.Code != "incompatible_mod_campaign")
                        .ToArray();
                    if (nonDepErrors.Length > 0)
                    {
                        return new PackImportResult(false, Code: nonDepErrors[0].Code, Message: string.Join("; ", nonDepErrors.Select(e => e.Message)));
                    }

                    // Missing dependency or campaign-targeted mod is allowed on import, surfaced as a warning.
                    foreach (var depErr in composed.Errors.Where(e => e.Code == "missing_dependency" || e.Code == "incompatible_mod_campaign"))
                    {
                        warnings.Add(depErr.Message);
                    }
                }

                foreach (var w in composed.Warnings)
                {
                    warnings.Add($"{w.OverridingPackId} overrides {w.ContentType}/{w.RecordId} from {w.OverriddenPackId}.");
                }
            }

            var targetSubDir = descriptor.Kind == PackKind.Campaign
                ? Path.Combine(this.userPacksRoot, "campaigns")
                : Path.Combine(this.userPacksRoot, "mods");
            Directory.CreateDirectory(targetSubDir);
            var targetPath = Path.Combine(targetSubDir, descriptor.Id + ContentPackLoader.ArchiveExtension);
            File.Copy(tempFile, targetPath, overwrite: true);

            this.Refresh();
            var installed = this.GetPack(descriptor.Id);
            return new PackImportResult(true, installed, Message: $"Imported {descriptor.Kind} '{descriptor.Manifest.Name}' v{descriptor.Version}.", Warnings: warnings);
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                try
                {
                    File.Delete(tempFile);
                }
                catch (IOException)
                {
                }
            }
        }
    }

    /// <summary>
    /// Uninstalls a user-installed Content Pack, checking whether any existing saves reference it.
    /// </summary>
    /// <param name="packId">Pack identifier.</param>
    /// <param name="findReferencingSaves">Callback returning save IDs that reference this pack.</param>
    /// <param name="force">Whether to delete even when existing saves reference it.</param>
    /// <returns>Uninstall result.</returns>
    public PackUninstallResult UninstallPack(
        string packId,
        Func<string, IReadOnlyList<string>> findReferencingSaves,
        bool force = false)
    {
        var pack = this.GetPack(packId);
        if (pack is null)
        {
            return new PackUninstallResult(false, packId, Array.Empty<string>(), "pack_not_found", $"Pack '{packId}' is not installed.");
        }

        if (pack.IsBuiltIn)
        {
            return new PackUninstallResult(false, packId, Array.Empty<string>(), "cannot_uninstall_builtin", $"Built-in pack '{packId}' cannot be uninstalled.");
        }

        var referencingSaves = findReferencingSaves(packId);
        if (referencingSaves.Count > 0 && !force)
        {
            return new PackUninstallResult(
                false,
                packId,
                referencingSaves,
                "pack_referenced_by_saves",
                $"Pack '{packId}' is referenced by {referencingSaves.Count} save(s). Confirm force uninstall to remove it.");
        }

        if (pack.SourceKind == PackSourceKind.Archive && File.Exists(pack.SourcePath))
        {
            File.Delete(pack.SourcePath);
        }
        else if (pack.SourceKind == PackSourceKind.Directory && Directory.Exists(pack.SourcePath))
        {
            Directory.Delete(pack.SourcePath, recursive: true);
        }

        this.Refresh();
        return new PackUninstallResult(true, packId, referencingSaves, Message: $"Uninstalled pack '{packId}'.");
    }
}

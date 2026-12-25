// <copyright file="ContentPackModels.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

using System.Globalization;
using System.Text.RegularExpressions;
using Engine.Core.Abstractions;

/// <summary>Category of a unified Content Pack.</summary>
public enum PackKind
{
    /// <summary>Core SRD 5.2.1 foundation loaded first.</summary>
    Base,

    /// <summary>Playable campaign layered on top of Base Rules.</summary>
    Campaign,

    /// <summary>Additive or override module layered on top of a Campaign.</summary>
    Mod,
}

/// <summary>World generation / authoring mode for a Campaign pack.</summary>
public enum WorldMode
{
    /// <summary>Hand-authored scenes and world state only.</summary>
    Authored,

    /// <summary>On-the-fly procedurally generated world.</summary>
    Procedural,

    /// <summary>Hand-authored core scenes combined with procedural regions.</summary>
    Hybrid,
}

/// <summary>Storage backing for a discovered Content Pack.</summary>
public enum PackSourceKind
{
    /// <summary>Loose directory on disk containing pack.json.</summary>
    Directory,

    /// <summary>.3drpgpack ZIP archive containing pack.json at root.</summary>
    Archive,
}

/// <summary>Dependency entry in a Content Pack manifest.</summary>
/// <param name="Id">Required pack identifier.</param>
/// <param name="VersionRange">Optional SemVer range (e.g. ">=1.0.0", "^1.0.0", "~1.2.0").</param>
public sealed record PackDependency(string Id, string? VersionRange = null);

/// <summary>Inclusive character level range.</summary>
/// <param name="Min">Minimum level (1-20).</param>
/// <param name="Max">Maximum level (1-20).</param>
public sealed record LevelRange(int Min, int Max);

/// <summary>Campaign default rule variant toggles.</summary>
/// <param name="MulticlassingEnabled">Whether multiclassing is enabled by default.</param>
/// <param name="MilestoneLeveling">Whether milestone leveling is enabled by default.</param>
/// <param name="EncumbranceVariant">Whether variant encumbrance is enabled by default.</param>
/// <param name="WeightlessCoins">Whether coins are weightless by default.</param>
public sealed record RuleVariantDefaults(
    bool MulticlassingEnabled = false,
    bool MilestoneLeveling = false,
    bool EncumbranceVariant = false,
    bool WeightlessCoins = false);

/// <summary>Named worldgen preset offered by a procedural or hybrid campaign.</summary>
/// <param name="Id">Preset identifier.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Short description.</param>
/// <param name="ThemeId">WorldgenThemeDefinition id.</param>
/// <param name="Seed">Optional fixed seed; null means random seed on creation.</param>
public sealed record WorldgenPresetDefinition(
    string Id,
    string Name,
    string Description,
    string ThemeId,
    ulong? Seed = null);

/// <summary>Informational provenance metadata recorded on authored exports of generated worlds.</summary>
/// <param name="WorldName">Player-facing exported world name.</param>
/// <param name="WorldSeed">Master procedural world seed that generated the world.</param>
/// <param name="ThemeId">Source worldgen theme id.</param>
/// <param name="PresetId">Optional source worldgen preset id.</param>
/// <param name="GeneratorVersion">Semantic version of the procedural generator that produced the world.</param>
/// <param name="SourceGeneratorPackId">Optional source Generator Pack id.</param>
public sealed record GeneratedWorldOriginDefinition(
    string WorldName,
    ulong WorldSeed,
    string ThemeId,
    string? PresetId = null,
    string? GeneratorVersion = null,
    string? SourceGeneratorPackId = null);

/// <summary>Campaign-specific metadata inside pack.json (required when Kind == Campaign).</summary>
public sealed record CampaignMetadata(
    WorldMode WorldMode,
    string? StartingSceneId = null,
    string? InitialWorldStateId = null,
    IReadOnlyList<string>? WorldgenThemeIds = null,
    IReadOnlyList<WorldgenPresetDefinition>? WorldgenPresets = null,
    LevelRange? RecommendedLevelRange = null,
    RuleVariantDefaults? DefaultRuleVariants = null,
    bool AllowVaultImport = true,
    LevelRange? AllowedImportLevelRange = null,
    IReadOnlyList<string>? Tags = null,
    GeneratedWorldOriginDefinition? GeneratedWorldOrigin = null,
    IReadOnlyList<string>? StartingQuestIds = null);

/// <summary>Mod-specific compatibility metadata inside pack.json (optional, allowed only when Kind == Mod).</summary>
/// <param name="CompatibleWorldModes">Optional list of world modes this mod supports. When null or empty, compatible with all world modes unless restricted by target campaigns or campaign dependencies.</param>
/// <param name="TargetCampaignIds">Optional list of campaign or generator pack IDs this mod targets. When non-empty, this mod is campaign-specific and may only load with one of the listed packs.</param>
public sealed record ModMetadata(
    IReadOnlyList<WorldMode>? CompatibleWorldModes = null,
    IReadOnlyList<string>? TargetCampaignIds = null);

/// <summary>Result of checking whether a Mod pack is compatible with a given Campaign or Generator Pack.</summary>
/// <param name="IsCompatible">True when the mod may be loaded with the campaign.</param>
/// <param name="ErrorCode">Optional machine-readable incompatibility code.</param>
/// <param name="Reason">Optional human-readable explanation when incompatible.</param>
public sealed record ModCompatibilityResult(
    bool IsCompatible,
    string? ErrorCode = null,
    string? Reason = null)
{
    /// <summary>Singleton compatible result.</summary>
    public static readonly ModCompatibilityResult Compatible = new(true);
}

/// <summary>Manifest (pack.json) describing a Base Rules, Campaign, or Mod Content Pack.</summary>
public sealed record ContentPackManifest(
    string Id,
    string Name,
    string Description,
    PackKind Kind,
    string Version,
    string? MinEngineVersion = null,
    IReadOnlyList<PackDependency>? Dependencies = null,
    string? ContentHash = null,
    string? Author = null,
    string? Homepage = null,
    string? UpdateUrl = null,
    string? Changelog = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Removals = null,
    CampaignMetadata? Campaign = null,
    ModMetadata? Mod = null);

/// <summary>Lightweight discovered pack metadata registered without loading all content records.</summary>
public sealed record PackDescriptor(
    ContentPackManifest Manifest,
    string SourcePath,
    PackSourceKind SourceKind,
    string ComputedHash,
    bool IsBuiltIn,
    bool IsCompiled = false)
{
    /// <summary>Gets the pack identifier.</summary>
    public string Id => this.Manifest.Id;

    /// <summary>Gets the pack kind.</summary>
    public PackKind Kind => this.Manifest.Kind;

    /// <summary>Gets the pack SemVer string.</summary>
    public string Version => this.Manifest.Version;
}

/// <summary>Ordered 3-tier load order: Base Rules -> Selected Campaign -> ordered Mods.</summary>
public sealed record ContentLoadOrder(
    string BasePackId,
    string? CampaignPackId,
    IReadOnlyList<string> ModPackIds);

/// <summary>Non-blocking warning emitted when a later pack overrides or removes an earlier pack's record.</summary>
public sealed record PackConflictWarning(
    string ContentType,
    string RecordId,
    string OverriddenPackId,
    string OverridingPackId,
    bool IsRemoval = false);

/// <summary>Blocking validation error discovered while resolving or composing a pack stack.</summary>
public sealed record PackValidationError(
    string Code,
    string Message,
    string? PackId = null);

/// <summary>Result of composing a pack load order into immutable effective GameContent.</summary>
public sealed record PackCompositionResult(
    bool Success,
    GameContent? Content,
    IReadOnlyList<PackDescriptor> AppliedPacks,
    IReadOnlyList<PackConflictWarning> Warnings,
    IReadOnlyList<PackValidationError> Errors,
    string? LoadOrderFingerprint = null);

/// <summary>Core SRD primitive IDs that engine rules reference directly and packs cannot remove/tombstone.</summary>
public static class CoreProtectedContent
{
    /// <summary>Current engine SemVer string used for minEngineVersion checks.</summary>
    public const string CurrentEngineVersion = "1.0.0";

    /// <summary>Default built-in Base Rules pack id.</summary>
    public const string DefaultBasePackId = "base-srd";

    /// <summary>Default built-in authored tutorial campaign id.</summary>
    public const string TutorialCampaignId = "watchtower-frontier";

    /// <summary>Default built-in procedural roguelike campaign id.</summary>
    public const string DefaultProceduralCampaignId = "endless-frontier";

    /// <summary>Default main-game campaign id (procedural Endless Frontier).</summary>
    public const string DefaultCampaignId = DefaultProceduralCampaignId;

    /// <summary>The 18 built-in SRD skill IDs protected from removal.</summary>
    public static readonly IReadOnlySet<string> ProtectedSkillIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "acrobatics",
        "animal-handling",
        "arcana",
        "athletics",
        "deception",
        "history",
        "insight",
        "intimidation",
        "investigation",
        "medicine",
        "nature",
        "perception",
        "performance",
        "persuasion",
        "religion",
        "sleight-of-hand",
        "stealth",
        "survival",
    };

    /// <summary>The 15 built-in SRD condition IDs protected from removal.</summary>
    public static readonly IReadOnlySet<string> ProtectedConditionIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "blinded",
        "charmed",
        "deafened",
        "exhaustion",
        "frightened",
        "grappled",
        "incapacitated",
        "invisible",
        "paralyzed",
        "petrified",
        "poisoned",
        "prone",
        "restrained",
        "stunned",
        "unconscious",
    };

    /// <summary>Checks whether removing the given record ID in the given content type is prohibited.</summary>
    /// <param name="contentType">Content type directory name (e.g., Skills, Conditions).</param>
    /// <param name="recordId">Record identifier.</param>
    /// <returns>True when the record is protected from removal.</returns>
    public static bool IsRemovalProtected(string contentType, string recordId)
    {
        if (string.Equals(contentType, "Skills", StringComparison.OrdinalIgnoreCase))
        {
            return ProtectedSkillIds.Contains(recordId);
        }

        if (string.Equals(contentType, "Conditions", StringComparison.OrdinalIgnoreCase))
        {
            return ProtectedConditionIds.Contains(recordId);
        }

        return false;
    }
}

/// <summary>Lightweight SemVer 2.0 parser and range evaluator for pack version and dependency checks.</summary>
public readonly record struct SemVer(int Major, int Minor, int Patch, string? PreRelease = null) : IComparable<SemVer>
{
    private static readonly Regex Pattern = new(
        @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$",
        RegexOptions.Compiled);

    /// <summary>Tries to parse a SemVer string.</summary>
    /// <param name="raw">Raw SemVer string.</param>
    /// <param name="version">Parsed semantic version.</param>
    /// <returns>True if parsing succeeded.</returns>
    public static bool TryParse(string? raw, out SemVer version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var match = Pattern.Match(raw.Trim());
        if (!match.Success)
        {
            return false;
        }

        var major = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var minor = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
        var patch = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
        var pre = match.Groups[4].Success ? match.Groups[4].Value : null;
        version = new SemVer(major, minor, patch, pre);
        return true;
    }

    /// <summary>Checks whether this version satisfies a SemVer range expression.</summary>
    /// <param name="range">Optional SemVer range (e.g. >=1.0.0, ^1.0.0, ~1.2.0).</param>
    /// <returns>True if the version satisfies the range.</returns>
    public bool Satisfies(string? range)
    {
        if (string.IsNullOrWhiteSpace(range) || range.Trim() == "*")
        {
            return true;
        }

        var clauses = range.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var clause in clauses)
        {
            if (!this.SatisfiesClause(clause))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public int CompareTo(SemVer other)
    {
        var cmp = this.Major.CompareTo(other.Major);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = this.Minor.CompareTo(other.Minor);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = this.Patch.CompareTo(other.Patch);
        if (cmp != 0)
        {
            return cmp;
        }

        if (this.PreRelease is null && other.PreRelease is null)
        {
            return 0;
        }

        if (this.PreRelease is null)
        {
            return 1;
        }

        if (other.PreRelease is null)
        {
            return -1;
        }

        return string.Compare(this.PreRelease, other.PreRelease, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public override string ToString()
        => this.PreRelease is null
            ? $"{this.Major}.{this.Minor}.{this.Patch}"
            : $"{this.Major}.{this.Minor}.{this.Patch}-{this.PreRelease}";

    private bool SatisfiesClause(string clause)
    {
        if (clause.StartsWith(">=", StringComparison.Ordinal))
        {
            return TryParse(clause[2..], out var target) && this.CompareTo(target) >= 0;
        }

        if (clause.StartsWith("<=", StringComparison.Ordinal))
        {
            return TryParse(clause[2..], out var target) && this.CompareTo(target) <= 0;
        }

        if (clause.StartsWith(">", StringComparison.Ordinal))
        {
            return TryParse(clause[1..], out var target) && this.CompareTo(target) > 0;
        }

        if (clause.StartsWith("<", StringComparison.Ordinal))
        {
            return TryParse(clause[1..], out var target) && this.CompareTo(target) < 0;
        }

        if (clause.StartsWith("^", StringComparison.Ordinal))
        {
            if (!TryParse(clause[1..], out var target))
            {
                return false;
            }

            var upper = target.Major > 0
                ? new SemVer(target.Major + 1, 0, 0)
                : target.Minor > 0
                    ? new SemVer(0, target.Minor + 1, 0)
                    : new SemVer(0, 0, target.Patch + 1);
            return this.CompareTo(target) >= 0 && this.CompareTo(upper) < 0;
        }

        if (clause.StartsWith("~", StringComparison.Ordinal))
        {
            if (!TryParse(clause[1..], out var target))
            {
                return false;
            }

            var upper = new SemVer(target.Major, target.Minor + 1, 0);
            return this.CompareTo(target) >= 0 && this.CompareTo(upper) < 0;
        }

        if (clause.StartsWith("=", StringComparison.Ordinal))
        {
            return TryParse(clause[1..], out var target) && this.CompareTo(target) == 0;
        }

        return TryParse(clause, out var exact) && this.CompareTo(exact) == 0;
    }
}

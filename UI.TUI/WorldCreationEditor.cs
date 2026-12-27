// <copyright file="WorldCreationEditor.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Protocol-aligned world size entry with display and default metadata.</summary>
/// <param name="Value">Protocol <see cref="WorldCreationSettingsMessage.WorldSize"/> value.</param>
/// <param name="Label">Display label.</param>
/// <param name="TilesPerSide">Map tiles per side.</param>
/// <param name="DefaultFactionCount">Default generated faction count for this size.</param>
/// <param name="RealWorldComparison">Rough real-world area comparison.</param>
internal sealed record WorldSizeOption(
    int Value,
    string Label,
    int TilesPerSide,
    int DefaultFactionCount,
    string RealWorldComparison)
{
    /// <summary>Gets the effective miles per tile for this size.</summary>
    public double TileMiles => ProceduralWorldSizes.GetTileMiles(this.Value);

    /// <summary>Gets the side length in miles at the effective tile scale.</summary>
    public int SideMiles => (int)Math.Round(this.TilesPerSide * this.TileMiles, MidpointRounding.AwayFromZero);

    /// <summary>Gets the approximate total area in square miles.</summary>
    public int AreaSquareMiles => this.SideMiles * this.SideMiles;

    /// <summary>Gets the tile and real-world scale summary.</summary>
    /// <returns>Scale summary without the size label.</returns>
    public string DescribeScale()
        => $"{this.TilesPerSide}x{this.TilesPerSide} tiles, ~{this.SideMiles}x{this.SideMiles} mi, ~{this.AreaSquareMiles.ToString("N0", CultureInfo.InvariantCulture)} sq mi, roughly {this.RealWorldComparison}";

    /// <summary>Gets a descriptive label for menus.</summary>
    /// <returns>Display label with tile dimensions, scale comparison, and default faction count.</returns>
    public string Describe()
        => $"{this.Label} ({this.DescribeScale()}; default {this.DefaultFactionCount} factions)";
}

/// <summary>World size metadata matching server-side <c>WorldGenerationOptions</c> defaults.</summary>
internal static class ProceduralWorldSizes
{
    /// <summary>Default world size protocol value (Medium).</summary>
    public const int DefaultValue = 1;

    /// <summary>Default overland miles per tile (matches <c>OverlandMap.DefaultTileMiles</c>).</summary>
    public const double DefaultTileMiles = 6.0;

    /// <summary>Gets effective miles per tile for a protocol world size value.</summary>
    /// <param name="value">Protocol world size value.</param>
    /// <returns>Miles represented by one tile.</returns>
    public static double GetTileMiles(int value) => value switch
    {
        0 => 6.0,
        1 => 6.0,
        2 => 5.0,
        3 => 4.0,
        4 => 3.0,
        _ => 6.0,
    };

    /// <summary>All supported world sizes ordered from smallest to largest.</summary>
    public static readonly WorldSizeOption[] All =
    {
        new(0, "Small", 16, 3, "New Hampshire"),
        new(1, "Medium", 32, 4, "Indiana"),
        new(2, "Large", 64, 6, "Colorado"),
        new(3, "ExtraLarge", 128, 8, "Texas"),
        new(4, "Giant", 256, 10, "Alaska"),
    };

    /// <summary>Gets size metadata, falling back to Medium for unknown values.</summary>
    /// <param name="value">Protocol world size value.</param>
    /// <returns>Size option metadata.</returns>
    public static WorldSizeOption Get(int value)
        => All.FirstOrDefault(size => size.Value == value) ?? All[DefaultValue];

    /// <summary>Returns world sizes in ascending size order regardless of the current selection.</summary>
    /// <param name="current">Current protocol world size value (accepted for call-site compatibility).</param>
    /// <returns>World size options ordered smallest to largest.</returns>
    public static WorldSizeOption[] OrderedWithCurrent(int current)
    {
        _ = current;
        return All.ToArray();
    }
}

/// <summary>Editable world-generation option fields.</summary>
internal enum WorldOptionField
{
    /// <summary>Ocean coverage target.</summary>
    WaterCoverage,

    /// <summary>Global temperature shift.</summary>
    TemperatureBias,

    /// <summary>Global moisture shift.</summary>
    MoistureBias,

    /// <summary>Terrain relief.</summary>
    Ruggedness,

    /// <summary>River network abundance.</summary>
    RiverDensity,

    /// <summary>Settlement abundance.</summary>
    SettlementDensity,

    /// <summary>Adventure site abundance.</summary>
    SiteDensity,

    /// <summary>Road interconnectivity.</summary>
    RoadDensity,

    /// <summary>Hostile encounter abundance.</summary>
    MonsterAbundance,

    /// <summary>Wildlife abundance.</summary>
    WildlifeAbundance,

    /// <summary>Environmental hazard severity.</summary>
    HazardIntensity,

    /// <summary>Maximum regional danger tier.</summary>
    MaxDangerTier,

    /// <summary>Whether biomes blend across loaded themes.</summary>
    MultiClimateWorld,

    /// <summary>Optional faction count override.</summary>
    FactionCount,
}

/// <summary>Value category for a world-generation option.</summary>
internal enum WorldOptionKind
{
    /// <summary>Fraction in a bounded range.</summary>
    Fraction,

    /// <summary>Signed fraction in a bounded range.</summary>
    SignedFraction,

    /// <summary>Whole-number range.</summary>
    IntegerRange,

    /// <summary>Boolean toggle.</summary>
    Boolean,

    /// <summary>Optional whole-number override with blank meaning size default.</summary>
    OptionalFactionCount,
}

/// <summary>Descriptor for one generation option field.</summary>
/// <param name="Field">Option field.</param>
/// <param name="Label">Display label.</param>
/// <param name="Kind">Value kind.</param>
/// <param name="Min">Minimum allowed numeric value.</param>
/// <param name="Max">Maximum allowed numeric value.</param>
internal sealed record WorldOptionDescriptor(
    WorldOptionField Field,
    string Label,
    WorldOptionKind Kind,
    double Min,
    double Max)
{
    /// <summary>Gets a human-readable valid range for prompts and tables.</summary>
    public string RangeLabel => this.Kind switch
    {
        WorldOptionKind.Fraction => $"{this.Min.ToString("0.00", CultureInfo.InvariantCulture)}-{this.Max.ToString("0.00", CultureInfo.InvariantCulture)}",
        WorldOptionKind.SignedFraction => $"{this.Min.ToString("0.00", CultureInfo.InvariantCulture)} to {this.Max.ToString("0.00", CultureInfo.InvariantCulture)}",
        WorldOptionKind.IntegerRange => $"{(int)this.Min}-{(int)this.Max}",
        WorldOptionKind.Boolean => "On/Off",
        WorldOptionKind.OptionalFactionCount => $"{(int)this.Min}-{(int)this.Max} or blank (size default)",
        _ => string.Empty,
    };
}

/// <summary>Catalog of editable generation option descriptors.</summary>
internal static class WorldOptionCatalog
{
    /// <summary>All generation option fields in editor display order.</summary>
    public static readonly WorldOptionDescriptor[] Fields =
    {
        new(WorldOptionField.WaterCoverage, "Water Coverage", WorldOptionKind.Fraction, 0.0, 0.70),
        new(WorldOptionField.TemperatureBias, "Temperature Bias", WorldOptionKind.SignedFraction, -1.0, 1.0),
        new(WorldOptionField.MoistureBias, "Moisture Bias", WorldOptionKind.SignedFraction, -1.0, 1.0),
        new(WorldOptionField.Ruggedness, "Ruggedness", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.RiverDensity, "River Density", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.SettlementDensity, "Settlement Density", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.SiteDensity, "Site Density", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.RoadDensity, "Road Density", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.MonsterAbundance, "Monster Abundance", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.WildlifeAbundance, "Wildlife Abundance", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.HazardIntensity, "Hazard Intensity", WorldOptionKind.Fraction, 0.0, 1.0),
        new(WorldOptionField.MaxDangerTier, "Max Danger Tier", WorldOptionKind.IntegerRange, 1, 20),
        new(WorldOptionField.MultiClimateWorld, "Multi-Climate World", WorldOptionKind.Boolean, 0, 0),
        new(WorldOptionField.FactionCount, "Faction Count", WorldOptionKind.OptionalFactionCount, 2, 12),
    };

    /// <summary>Gets the descriptor for a field.</summary>
    /// <param name="field">Option field.</param>
    /// <returns>Field descriptor.</returns>
    public static WorldOptionDescriptor Get(WorldOptionField field)
        => Fields.First(descriptor => descriptor.Field == field);
}

/// <summary>Editable generation option values with defaults, validation, and message conversion.</summary>
internal sealed class WorldOptionsDraft
{
    /// <summary>Default water coverage.</summary>
    public const double DefaultWaterCoverage = 0.20;

    /// <summary>Default temperature bias.</summary>
    public const double DefaultTemperatureBias = 0.0;

    /// <summary>Default moisture bias.</summary>
    public const double DefaultMoistureBias = 0.0;

    /// <summary>Default ruggedness.</summary>
    public const double DefaultRuggedness = 0.45;

    /// <summary>Default river density.</summary>
    public const double DefaultRiverDensity = 0.40;

    /// <summary>Default settlement density.</summary>
    public const double DefaultSettlementDensity = 0.50;

    /// <summary>Default site density.</summary>
    public const double DefaultSiteDensity = 0.50;

    /// <summary>Default road density.</summary>
    public const double DefaultRoadDensity = 0.60;

    /// <summary>Default monster abundance.</summary>
    public const double DefaultMonsterAbundance = 0.50;

    /// <summary>Default wildlife abundance.</summary>
    public const double DefaultWildlifeAbundance = 0.50;

    /// <summary>Default hazard intensity.</summary>
    public const double DefaultHazardIntensity = 0.50;

    /// <summary>Default maximum danger tier.</summary>
    public const int DefaultMaxDangerTier = 5;

    /// <summary>Default multi-climate world setting.</summary>
    public const bool DefaultMultiClimateWorld = true;

    /// <summary>Gets or sets water coverage.</summary>
    public double WaterCoverage { get; set; } = DefaultWaterCoverage;

    /// <summary>Gets or sets temperature bias.</summary>
    public double TemperatureBias { get; set; } = DefaultTemperatureBias;

    /// <summary>Gets or sets moisture bias.</summary>
    public double MoistureBias { get; set; } = DefaultMoistureBias;

    /// <summary>Gets or sets ruggedness.</summary>
    public double Ruggedness { get; set; } = DefaultRuggedness;

    /// <summary>Gets or sets river density.</summary>
    public double RiverDensity { get; set; } = DefaultRiverDensity;

    /// <summary>Gets or sets settlement density.</summary>
    public double SettlementDensity { get; set; } = DefaultSettlementDensity;

    /// <summary>Gets or sets site density.</summary>
    public double SiteDensity { get; set; } = DefaultSiteDensity;

    /// <summary>Gets or sets road density.</summary>
    public double RoadDensity { get; set; } = DefaultRoadDensity;

    /// <summary>Gets or sets monster abundance.</summary>
    public double MonsterAbundance { get; set; } = DefaultMonsterAbundance;

    /// <summary>Gets or sets wildlife abundance.</summary>
    public double WildlifeAbundance { get; set; } = DefaultWildlifeAbundance;

    /// <summary>Gets or sets hazard intensity.</summary>
    public double HazardIntensity { get; set; } = DefaultHazardIntensity;

    /// <summary>Gets or sets maximum danger tier.</summary>
    public int MaxDangerTier { get; set; } = DefaultMaxDangerTier;

    /// <summary>Gets or sets a value indicating whether multi-climate blending is enabled.</summary>
    public bool MultiClimateWorld { get; set; } = DefaultMultiClimateWorld;

    /// <summary>Gets or sets the optional faction count override; null uses the world-size default.</summary>
    public int? FactionCount { get; set; }

    /// <summary>Gets a value indicating whether every option matches defaults.</summary>
    public bool AllDefaults =>
        this.WaterCoverage == DefaultWaterCoverage &&
        this.TemperatureBias == DefaultTemperatureBias &&
        this.MoistureBias == DefaultMoistureBias &&
        this.Ruggedness == DefaultRuggedness &&
        this.RiverDensity == DefaultRiverDensity &&
        this.SettlementDensity == DefaultSettlementDensity &&
        this.SiteDensity == DefaultSiteDensity &&
        this.RoadDensity == DefaultRoadDensity &&
        this.MonsterAbundance == DefaultMonsterAbundance &&
        this.WildlifeAbundance == DefaultWildlifeAbundance &&
        this.HazardIntensity == DefaultHazardIntensity &&
        this.MaxDangerTier == DefaultMaxDangerTier &&
        this.MultiClimateWorld == DefaultMultiClimateWorld &&
        this.FactionCount is null;

    /// <summary>Creates a normalized draft from a protocol options message.</summary>
    /// <param name="message">Optional options message.</param>
    /// <returns>Editable options draft.</returns>
    public static WorldOptionsDraft FromMessage(WorldGenerationOptionsMessage? message)
    {
        if (message is null)
        {
            return new WorldOptionsDraft();
        }

        return new WorldOptionsDraft
        {
            WaterCoverage = message.WaterCoverage ?? DefaultWaterCoverage,
            TemperatureBias = message.TemperatureBias ?? DefaultTemperatureBias,
            MoistureBias = message.MoistureBias ?? DefaultMoistureBias,
            Ruggedness = message.Ruggedness ?? DefaultRuggedness,
            RiverDensity = message.RiverDensity ?? DefaultRiverDensity,
            SettlementDensity = message.SettlementDensity ?? DefaultSettlementDensity,
            SiteDensity = message.SiteDensity ?? DefaultSiteDensity,
            RoadDensity = message.RoadDensity ?? DefaultRoadDensity,
            MonsterAbundance = message.MonsterAbundance ?? DefaultMonsterAbundance,
            WildlifeAbundance = message.WildlifeAbundance ?? DefaultWildlifeAbundance,
            HazardIntensity = message.HazardIntensity ?? DefaultHazardIntensity,
            MaxDangerTier = message.MaxDangerTier ?? DefaultMaxDangerTier,
            MultiClimateWorld = message.MultiClimateWorld ?? DefaultMultiClimateWorld,
            FactionCount = message.FactionCount,
        };
    }

    /// <summary>Resets every option to its default value, including clearing any faction override.</summary>
    public void ResetToDefaults()
    {
        this.WaterCoverage = DefaultWaterCoverage;
        this.TemperatureBias = DefaultTemperatureBias;
        this.MoistureBias = DefaultMoistureBias;
        this.Ruggedness = DefaultRuggedness;
        this.RiverDensity = DefaultRiverDensity;
        this.SettlementDensity = DefaultSettlementDensity;
        this.SiteDensity = DefaultSiteDensity;
        this.RoadDensity = DefaultRoadDensity;
        this.MonsterAbundance = DefaultMonsterAbundance;
        this.WildlifeAbundance = DefaultWildlifeAbundance;
        this.HazardIntensity = DefaultHazardIntensity;
        this.MaxDangerTier = DefaultMaxDangerTier;
        this.MultiClimateWorld = DefaultMultiClimateWorld;
        this.FactionCount = null;
    }

    /// <summary>Gets a full protocol options message, regardless of whether values are defaults.</summary>
    /// <returns>Protocol options message.</returns>
    public WorldGenerationOptionsMessage ToFullMessage()
        => new()
        {
            WaterCoverage = this.WaterCoverage,
            TemperatureBias = this.TemperatureBias,
            MoistureBias = this.MoistureBias,
            Ruggedness = this.Ruggedness,
            RiverDensity = this.RiverDensity,
            SettlementDensity = this.SettlementDensity,
            SiteDensity = this.SiteDensity,
            RoadDensity = this.RoadDensity,
            MonsterAbundance = this.MonsterAbundance,
            WildlifeAbundance = this.WildlifeAbundance,
            HazardIntensity = this.HazardIntensity,
            MaxDangerTier = this.MaxDangerTier,
            MultiClimateWorld = this.MultiClimateWorld,
            FactionCount = this.FactionCount,
        };

    /// <summary>Gets a protocol options message, or null when every option matches defaults.</summary>
    /// <returns>Protocol options message or null.</returns>
    public WorldGenerationOptionsMessage? ToMessage()
        => this.AllDefaults ? null : this.ToFullMessage();

    /// <summary>Compares two drafts by effective values.</summary>
    /// <param name="other">Other draft.</param>
    /// <returns>True when all option values match.</returns>
    public bool EffectiveEquals(WorldOptionsDraft other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return this.WaterCoverage == other.WaterCoverage &&
               this.TemperatureBias == other.TemperatureBias &&
               this.MoistureBias == other.MoistureBias &&
               this.Ruggedness == other.Ruggedness &&
               this.RiverDensity == other.RiverDensity &&
               this.SettlementDensity == other.SettlementDensity &&
               this.SiteDensity == other.SiteDensity &&
               this.RoadDensity == other.RoadDensity &&
               this.MonsterAbundance == other.MonsterAbundance &&
               this.WildlifeAbundance == other.WildlifeAbundance &&
               this.HazardIntensity == other.HazardIntensity &&
               this.MaxDangerTier == other.MaxDangerTier &&
               this.MultiClimateWorld == other.MultiClimateWorld &&
               this.FactionCount == other.FactionCount;
    }

    /// <summary>Attempts to parse and apply a raw value to an option field.</summary>
    /// <param name="field">Target option field.</param>
    /// <param name="raw">Raw input text.</param>
    /// <param name="error">Validation error when invalid.</param>
    /// <returns>True when applied.</returns>
    public bool TryApplyRaw(WorldOptionField field, string raw, out string? error)
    {
        error = null;
        var descriptor = WorldOptionCatalog.Get(field);
        var trimmed = (raw ?? string.Empty).Trim();
        switch (descriptor.Kind)
        {
            case WorldOptionKind.Fraction:
            case WorldOptionKind.SignedFraction:
                if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue) ||
                    double.IsNaN(doubleValue) ||
                    double.IsInfinity(doubleValue) ||
                    doubleValue < descriptor.Min ||
                    doubleValue > descriptor.Max)
                {
                    error = $"{descriptor.Label} must be a number between {descriptor.RangeLabel}.";
                    return false;
                }

                this.SetDoubleValue(field, doubleValue);
                return true;
            case WorldOptionKind.IntegerRange:
                if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue) ||
                    intValue < descriptor.Min ||
                    intValue > descriptor.Max)
                {
                    error = $"{descriptor.Label} must be a whole number between {descriptor.RangeLabel}.";
                    return false;
                }

                this.MaxDangerTier = intValue;
                return true;
            case WorldOptionKind.Boolean:
                if (trimmed.Equals("on", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
                    trimmed == "1")
                {
                    this.MultiClimateWorld = true;
                    return true;
                }

                if (trimmed.Equals("off", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("no", StringComparison.OrdinalIgnoreCase) ||
                    trimmed == "0")
                {
                    this.MultiClimateWorld = false;
                    return true;
                }

                error = $"{descriptor.Label} must be On or Off.";
                return false;
            case WorldOptionKind.OptionalFactionCount:
                if (string.IsNullOrWhiteSpace(trimmed) ||
                    trimmed.Equals("default", StringComparison.OrdinalIgnoreCase))
                {
                    this.FactionCount = null;
                    return true;
                }

                if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var factionValue) ||
                    factionValue < descriptor.Min ||
                    factionValue > descriptor.Max)
                {
                    error = $"{descriptor.Label} must be a whole number between {(int)descriptor.Min}-{(int)descriptor.Max}, or blank for the world-size default.";
                    return false;
                }

                this.FactionCount = factionValue;
                return true;
            default:
                error = $"Unsupported option field '{field}'.";
                return false;
        }
    }

    /// <summary>Gets the display value for an option field.</summary>
    /// <param name="field">Option field.</param>
    /// <param name="worldSize">Selected world size value.</param>
    /// <returns>Formatted current value.</returns>
    public string FormatValue(WorldOptionField field, int worldSize)
    {
        var descriptor = WorldOptionCatalog.Get(field);
        return descriptor.Kind switch
        {
            WorldOptionKind.Fraction or WorldOptionKind.SignedFraction =>
                this.GetDoubleValue(field).ToString("0.00", CultureInfo.InvariantCulture),
            WorldOptionKind.IntegerRange => this.MaxDangerTier.ToString(CultureInfo.InvariantCulture),
            WorldOptionKind.Boolean => this.MultiClimateWorld ? "On" : "Off",
            WorldOptionKind.OptionalFactionCount => this.FactionCount is { } count
                ? $"{count.ToString(CultureInfo.InvariantCulture)}"
                : $"Default ({ProceduralWorldSizes.Get(worldSize).DefaultFactionCount.ToString(CultureInfo.InvariantCulture)})",
            _ => string.Empty,
        };
    }

    /// <summary>Gets the default display value for an option field.</summary>
    /// <param name="field">Option field.</param>
    /// <param name="worldSize">Selected world size value.</param>
    /// <returns>Formatted default value.</returns>
    public static string FormatDefaultValue(WorldOptionField field, int worldSize)
    {
        var descriptor = WorldOptionCatalog.Get(field);
        return descriptor.Kind switch
        {
            WorldOptionKind.Fraction or WorldOptionKind.SignedFraction => field switch
            {
                WorldOptionField.WaterCoverage => DefaultWaterCoverage.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.TemperatureBias => DefaultTemperatureBias.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.MoistureBias => DefaultMoistureBias.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.Ruggedness => DefaultRuggedness.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.RiverDensity => DefaultRiverDensity.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.SettlementDensity => DefaultSettlementDensity.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.SiteDensity => DefaultSiteDensity.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.RoadDensity => DefaultRoadDensity.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.MonsterAbundance => DefaultMonsterAbundance.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.WildlifeAbundance => DefaultWildlifeAbundance.ToString("0.00", CultureInfo.InvariantCulture),
                WorldOptionField.HazardIntensity => DefaultHazardIntensity.ToString("0.00", CultureInfo.InvariantCulture),
                _ => string.Empty,
            },
            WorldOptionKind.IntegerRange => DefaultMaxDangerTier.ToString(CultureInfo.InvariantCulture),
            WorldOptionKind.Boolean => DefaultMultiClimateWorld ? "On" : "Off",
            WorldOptionKind.OptionalFactionCount =>
                $"Default ({ProceduralWorldSizes.Get(worldSize).DefaultFactionCount.ToString(CultureInfo.InvariantCulture)} for {ProceduralWorldSizes.Get(worldSize).Label})",
            _ => string.Empty,
        };
    }

    /// <summary>Gets the overridden fields relative to defaults in catalog order.</summary>
    /// <returns>Overridden option fields.</returns>
    public IReadOnlyList<WorldOptionField> GetOverriddenFields()
        => WorldOptionCatalog.Fields
            .Where(descriptor => this.IsOverridden(descriptor.Field))
            .Select(descriptor => descriptor.Field)
            .ToArray();

    /// <summary>Compares this option field against its default value.</summary>
    /// <param name="field">Option field.</param>
    /// <returns>True when the field differs from default.</returns>
    public bool IsOverridden(WorldOptionField field)
    {
        var descriptor = WorldOptionCatalog.Get(field);
        return descriptor.Kind switch
        {
            WorldOptionKind.Fraction or WorldOptionKind.SignedFraction => this.GetDoubleValue(field) != GetDefaultDouble(field),
            WorldOptionKind.IntegerRange => this.MaxDangerTier != DefaultMaxDangerTier,
            WorldOptionKind.Boolean => this.MultiClimateWorld != DefaultMultiClimateWorld,
            WorldOptionKind.OptionalFactionCount => this.FactionCount is not null,
            _ => false,
        };
    }

    /// <summary>Gets a concise summary of overridden options.</summary>
    /// <param name="worldSize">Selected world size value.</param>
    /// <returns>Summary text, or "Defaults" when nothing is overridden.</returns>
    public string DescribeOverrides(int worldSize)
    {
        var overridden = this.GetOverriddenFields();
        if (overridden.Count == 0)
        {
            return "Defaults";
        }

        return string.Join(
            ", ",
            overridden.Select(field =>
            {
                var descriptor = WorldOptionCatalog.Get(field);
                return $"{descriptor.Label}={this.FormatValue(field, worldSize)}";
            }));
    }

    private static double GetDefaultDouble(WorldOptionField field)
        => field switch
        {
            WorldOptionField.WaterCoverage => DefaultWaterCoverage,
            WorldOptionField.TemperatureBias => DefaultTemperatureBias,
            WorldOptionField.MoistureBias => DefaultMoistureBias,
            WorldOptionField.Ruggedness => DefaultRuggedness,
            WorldOptionField.RiverDensity => DefaultRiverDensity,
            WorldOptionField.SettlementDensity => DefaultSettlementDensity,
            WorldOptionField.SiteDensity => DefaultSiteDensity,
            WorldOptionField.RoadDensity => DefaultRoadDensity,
            WorldOptionField.MonsterAbundance => DefaultMonsterAbundance,
            WorldOptionField.WildlifeAbundance => DefaultWildlifeAbundance,
            WorldOptionField.HazardIntensity => DefaultHazardIntensity,
            _ => 0.0,
        };

    private double GetDoubleValue(WorldOptionField field)
        => field switch
        {
            WorldOptionField.WaterCoverage => this.WaterCoverage,
            WorldOptionField.TemperatureBias => this.TemperatureBias,
            WorldOptionField.MoistureBias => this.MoistureBias,
            WorldOptionField.Ruggedness => this.Ruggedness,
            WorldOptionField.RiverDensity => this.RiverDensity,
            WorldOptionField.SettlementDensity => this.SettlementDensity,
            WorldOptionField.SiteDensity => this.SiteDensity,
            WorldOptionField.RoadDensity => this.RoadDensity,
            WorldOptionField.MonsterAbundance => this.MonsterAbundance,
            WorldOptionField.WildlifeAbundance => this.WildlifeAbundance,
            WorldOptionField.HazardIntensity => this.HazardIntensity,
            _ => 0.0,
        };

    private void SetDoubleValue(WorldOptionField field, double value)
    {
        switch (field)
        {
            case WorldOptionField.WaterCoverage:
                this.WaterCoverage = value;
                break;
            case WorldOptionField.TemperatureBias:
                this.TemperatureBias = value;
                break;
            case WorldOptionField.MoistureBias:
                this.MoistureBias = value;
                break;
            case WorldOptionField.Ruggedness:
                this.Ruggedness = value;
                break;
            case WorldOptionField.RiverDensity:
                this.RiverDensity = value;
                break;
            case WorldOptionField.SettlementDensity:
                this.SettlementDensity = value;
                break;
            case WorldOptionField.SiteDensity:
                this.SiteDensity = value;
                break;
            case WorldOptionField.RoadDensity:
                this.RoadDensity = value;
                break;
            case WorldOptionField.MonsterAbundance:
                this.MonsterAbundance = value;
                break;
            case WorldOptionField.WildlifeAbundance:
                this.WildlifeAbundance = value;
                break;
            case WorldOptionField.HazardIntensity:
                this.HazardIntensity = value;
                break;
        }
    }
}

/// <summary>Validation and lookup helpers for procedural world creation.</summary>
internal static class WorldCreationValidation
{
    /// <summary>Normalizes and validates a world name.</summary>
    /// <param name="raw">Raw name.</param>
    /// <param name="worldName">Normalized name or null when blank.</param>
    /// <param name="error">Validation error when invalid.</param>
    /// <returns>True when valid.</returns>
    public static bool TryNormalizeWorldName(string? raw, out string? worldName, out string? error)
    {
        worldName = null;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length > 80)
        {
            error = "World name must be at most 80 characters.";
            return false;
        }

        worldName = trimmed;
        return true;
    }

    /// <summary>Parses a seed value; blank means server-rolled random.</summary>
    /// <param name="raw">Raw seed text.</param>
    /// <param name="seed">Parsed seed or null for random.</param>
    /// <param name="error">Validation error when invalid.</param>
    /// <returns>True when valid.</returns>
    public static bool TryParseSeed(string? raw, out ulong? seed, out string? error)
    {
        seed = null;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return true;
        }

        if (ulong.TryParse(raw.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed))
        {
            seed = parsed;
            return true;
        }

        error = "Seed must be a non-negative 64-bit integer, or blank for random.";
        return false;
    }

    /// <summary>Determines whether a pack is a procedural generator pack.</summary>
    /// <param name="pack">Pack summary or null.</param>
    /// <returns>True for procedural generator packs.</returns>
    public static bool IsProceduralPack(ContentPackSummaryMessage? pack)
        => string.Equals(pack?.WorldMode, "procedural", StringComparison.OrdinalIgnoreCase);

    /// <summary>Finds a pack by campaign/generator pack id.</summary>
    /// <param name="packs">Installed pack summaries.</param>
    /// <param name="campaignId">Campaign/generator pack id.</param>
    /// <returns>Matching pack or null.</returns>
    public static ContentPackSummaryMessage? FindPack(
        IReadOnlyList<ContentPackSummaryMessage>? packs,
        string? campaignId)
        => string.IsNullOrWhiteSpace(campaignId) || packs is null
            ? null
            : packs.FirstOrDefault(pack => string.Equals(pack.Id, campaignId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Finds a worldgen preset on a pack.</summary>
    /// <param name="pack">Pack summary.</param>
    /// <param name="presetId">Preset id.</param>
    /// <returns>Matching preset or null.</returns>
    public static WorldgenPresetMessage? FindPreset(ContentPackSummaryMessage? pack, string? presetId)
        => string.IsNullOrWhiteSpace(presetId) || pack?.WorldgenPresets is null
            ? null
            : pack.WorldgenPresets.FirstOrDefault(preset => string.Equals(preset.Id, presetId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Formats a preset menu choice.</summary>
    /// <param name="preset">Preset summary.</param>
    /// <returns>Menu label.</returns>
    public static string FormatPresetChoice(WorldgenPresetMessage preset)
    {
        var seedLabel = preset.Seed.HasValue
            ? preset.Seed.Value.ToString(CultureInfo.InvariantCulture)
            : "random";
        var description = string.IsNullOrWhiteSpace(preset.Description) ? string.Empty : $" — {preset.Description}";
        return $"{preset.Name} ({preset.Id}) | Theme: {preset.ThemeId} | Seed: {seedLabel}{description}";
    }
}

/// <summary>Editable draft of procedural world-creation settings.</summary>
internal sealed class WorldSetupDraft
{
    /// <summary>Label for selecting no preset.</summary>
    public const string CustomPresetLabel = "Custom (no preset)";

    /// <summary>Gets or sets generator/campaign pack id.</summary>
    public string CampaignId { get; set; } = string.Empty;

    /// <summary>Gets or sets ordered mod pack ids.</summary>
    public string[]? ModPackIds { get; set; }

    /// <summary>Gets or sets optional world name.</summary>
    public string? WorldName { get; set; }

    /// <summary>Gets or sets optional worldgen theme id.</summary>
    public string? WorldgenThemeId { get; set; }

    /// <summary>Gets or sets optional explicit seed; null means server-rolled random.</summary>
    public ulong? WorldSeed { get; set; }

    /// <summary>Gets or sets optional worldgen preset id; null means custom.</summary>
    public string? WorldgenPresetId { get; set; }

    /// <summary>Gets or sets protocol world size value.</summary>
    public int WorldSize { get; set; } = ProceduralWorldSizes.DefaultValue;

    /// <summary>Gets or sets generation option values.</summary>
    public WorldOptionsDraft Options { get; set; } = new();

    /// <summary>Gets or sets the chosen generated starting-site id, when selected.</summary>
    public string? StartingSiteId { get; set; }

    /// <summary>Creates a draft from protocol world-creation settings.</summary>
    /// <param name="message">Settings message or null.</param>
    /// <returns>Editable draft.</returns>
    public static WorldSetupDraft FromWorldCreation(WorldCreationSettingsMessage? message)
        => new()
        {
            CampaignId = message?.CampaignId ?? string.Empty,
            ModPackIds = message?.ModPackIds is { Length: > 0 } mods
                ? new ModLoadOrderDraft(mods).ToArray()
                : null,
            WorldName = string.IsNullOrWhiteSpace(message?.WorldName) ? null : message!.WorldName!.Trim(),
            WorldgenThemeId = string.IsNullOrWhiteSpace(message?.WorldgenThemeId) ? null : message!.WorldgenThemeId,
            WorldSeed = message?.WorldSeed,
            WorldgenPresetId = string.IsNullOrWhiteSpace(message?.WorldgenPresetId) ? null : message!.WorldgenPresetId,
            WorldSize = message?.WorldSize ?? ProceduralWorldSizes.DefaultValue,
            Options = WorldOptionsDraft.FromMessage(message?.Options),
            StartingSiteId = string.IsNullOrWhiteSpace(message?.StartingSiteId) ? null : message!.StartingSiteId,
        };

    /// <summary>Applies preset prefill values; leaves options editable and customizes only preset/theme/seed.</summary>
    /// <param name="preset">Selected preset, or null for Custom.</param>
    /// <param name="fallbackThemeId">Pack primary theme used when no preset theme is available.</param>
    public void ApplyPreset(WorldgenPresetMessage? preset, string? fallbackThemeId)
    {
        if (preset is null)
        {
            this.WorldgenPresetId = null;
            this.WorldSeed = null;
            if (!string.IsNullOrWhiteSpace(fallbackThemeId))
            {
                this.WorldgenThemeId = fallbackThemeId;
            }

            return;
        }

        this.WorldgenPresetId = preset.Id;
        if (!string.IsNullOrWhiteSpace(preset.ThemeId))
        {
            this.WorldgenThemeId = preset.ThemeId;
        }
        else if (!string.IsNullOrWhiteSpace(fallbackThemeId))
        {
            this.WorldgenThemeId = fallbackThemeId;
        }

        this.WorldSeed = preset.Seed;
    }

    /// <summary>Builds protocol world-creation settings with `Options = null` when all defaults.</summary>
    /// <returns>Protocol world-creation settings message.</returns>
    public WorldCreationSettingsMessage ToWorldCreationMessage()
        => new()
        {
            CampaignId = string.IsNullOrWhiteSpace(this.CampaignId) ? null : this.CampaignId,
            ModPackIds = this.ModPackIds is { Length: > 0 } mods
                ? new ModLoadOrderDraft(mods).ToArray()
                : null,
            WorldName = string.IsNullOrWhiteSpace(this.WorldName) ? null : this.WorldName.Trim(),
            WorldgenThemeId = string.IsNullOrWhiteSpace(this.WorldgenThemeId) ? null : this.WorldgenThemeId,
            WorldSeed = this.WorldSeed,
            WorldgenPresetId = string.IsNullOrWhiteSpace(this.WorldgenPresetId) ? null : this.WorldgenPresetId,
            WorldSize = this.WorldSize,
            Options = this.Options.ToMessage(),
            StartingSiteId = string.IsNullOrWhiteSpace(this.StartingSiteId) ? null : this.StartingSiteId,
        };

    /// <summary>Compares two drafts by effective setup values.</summary>
    /// <param name="other">Other draft.</param>
    /// <returns>True when effective settings match.</returns>
    public bool HasSameSetup(WorldSetupDraft other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var mods = this.ModPackIds ?? Array.Empty<string>();
        var otherMods = other.ModPackIds ?? Array.Empty<string>();
        return string.Equals(this.CampaignId ?? string.Empty, other.CampaignId ?? string.Empty, StringComparison.Ordinal) &&
               mods.SequenceEqual(otherMods, StringComparer.Ordinal) &&
               string.Equals(
                   string.IsNullOrWhiteSpace(this.WorldName) ? null : this.WorldName.Trim(),
                   string.IsNullOrWhiteSpace(other.WorldName) ? null : other.WorldName.Trim(),
                   StringComparison.Ordinal) &&
               string.Equals(this.WorldgenThemeId, other.WorldgenThemeId, StringComparison.Ordinal) &&
               this.WorldSeed == other.WorldSeed &&
               string.Equals(this.WorldgenPresetId, other.WorldgenPresetId, StringComparison.Ordinal) &&
               this.WorldSize == other.WorldSize &&
               string.Equals(this.StartingSiteId, other.StartingSiteId, StringComparison.OrdinalIgnoreCase) &&
               this.Options.EffectiveEquals(other.Options);
    }
}

/// <summary>Ordered mod selection draft supporting add, remove, and reordering.</summary>
internal sealed class ModLoadOrderDraft
{
    private readonly List<string> modIds;

    /// <summary>Initializes a new instance of the <see cref="ModLoadOrderDraft"/> class.</summary>
    /// <param name="initialModIds">Initial ordered mod ids.</param>
    public ModLoadOrderDraft(IEnumerable<string>? initialModIds = null)
    {
        this.modIds = new List<string>();
        if (initialModIds is not null)
        {
            foreach (var id in initialModIds)
            {
                if (!string.IsNullOrWhiteSpace(id) && !this.Contains(id))
                {
                    this.modIds.Add(id.Trim());
                }
            }
        }
    }

    /// <summary>Gets the ordered mod ids.</summary>
    public IReadOnlyList<string> ModIds => this.modIds;

    /// <summary>Gets the mod count.</summary>
    public int Count => this.modIds.Count;

    /// <summary>Checks whether a mod id is already selected.</summary>
    /// <param name="modId">Mod id.</param>
    /// <returns>True when present.</returns>
    public bool Contains(string modId)
        => this.modIds.Contains(modId, StringComparer.Ordinal);

    /// <summary>Appends a mod id to the load order.</summary>
    /// <param name="modId">Mod id.</param>
    /// <returns>True when added.</returns>
    public bool Add(string modId)
    {
        if (string.IsNullOrWhiteSpace(modId))
        {
            return false;
        }

        var trimmed = modId.Trim();
        if (this.Contains(trimmed))
        {
            return false;
        }

        this.modIds.Add(trimmed);
        return true;
    }

    /// <summary>Removes a mod id from the load order.</summary>
    /// <param name="index">Zero-based index.</param>
    /// <returns>True when removed.</returns>
    public bool RemoveAt(int index)
    {
        if (index < 0 || index >= this.modIds.Count)
        {
            return false;
        }

        this.modIds.RemoveAt(index);
        return true;
    }

    /// <summary>Moves a mod earlier in the load order.</summary>
    /// <param name="index">Zero-based index.</param>
    /// <returns>True when moved.</returns>
    public bool MoveUp(int index)
    {
        if (index <= 0 || index >= this.modIds.Count)
        {
            return false;
        }

        (this.modIds[index - 1], this.modIds[index]) = (this.modIds[index], this.modIds[index - 1]);
        return true;
    }

    /// <summary>Moves a mod later in the load order.</summary>
    /// <param name="index">Zero-based index.</param>
    /// <returns>True when moved.</returns>
    public bool MoveDown(int index)
    {
        if (index < 0 || index >= this.modIds.Count - 1)
        {
            return false;
        }

        (this.modIds[index], this.modIds[index + 1]) = (this.modIds[index + 1], this.modIds[index]);
        return true;
    }

    /// <summary>Gets the ordered mod ids as an array.</summary>
    /// <returns>Ordered mod ids.</returns>
    public string[] ToArray() => this.modIds.ToArray();

    /// <summary>Gets a display summary of the ordered mod list.</summary>
    /// <returns>Formatted load order.</returns>
    public string Describe() => this.modIds.Count == 0 ? "None" : string.Join(" -> ", this.modIds);
}

/// <summary>One display line in the lobby world-setup summary.</summary>
/// <param name="Label">Field label.</param>
/// <param name="Value">Display value.</param>
internal sealed record WorldSetupSummaryLine(string Label, string Value);

/// <summary>Builds lobby world-setup summary lines without leaking procedural fields into authored modes.</summary>
internal static class WorldSetupSummary
{
    /// <summary>Describes the effective world setup for a lobby.</summary>
    /// <param name="world">World creation settings.</param>
    /// <param name="pack">Selected pack summary, when known.</param>
    /// <returns>Ordered summary lines.</returns>
    public static IReadOnlyList<WorldSetupSummaryLine> Describe(
        WorldCreationSettingsMessage? world,
        ContentPackSummaryMessage? pack)
    {
        var creation = world ?? new WorldCreationSettingsMessage();
        var lines = new List<WorldSetupSummaryLine>
        {
            new("Pack", FormatPack(creation.CampaignId, pack)),
        };

        if (!WorldCreationValidation.IsProceduralPack(pack))
        {
            lines.Add(new("Mods", new ModLoadOrderDraft(creation.ModPackIds).Describe()));
            return lines;
        }

        var size = ProceduralWorldSizes.Get(creation.WorldSize);
        var preset = WorldCreationValidation.FindPreset(pack, creation.WorldgenPresetId);
        var theme = creation.WorldgenThemeId
            ?? preset?.ThemeId
            ?? pack?.WorldgenThemeIds.FirstOrDefault()
            ?? "(pack default)";
        var presetLabel = preset is not null
            ? $"{preset.Name} ({preset.Id})"
            : string.IsNullOrWhiteSpace(creation.WorldgenPresetId)
                ? WorldSetupDraft.CustomPresetLabel
                : creation.WorldgenPresetId!;
        var options = WorldOptionsDraft.FromMessage(creation.Options);
        var factionLabel = options.FactionCount is { } factionCount
            ? $"{factionCount.ToString(CultureInfo.InvariantCulture)} (override)"
            : $"Default ({size.DefaultFactionCount.ToString(CultureInfo.InvariantCulture)} for {size.Label})";

        lines.Add(new("World Name", string.IsNullOrWhiteSpace(creation.WorldName) ? "(auto-generated)" : creation.WorldName!));
        lines.Add(new("Preset", presetLabel));
        lines.Add(new("Theme", theme));
        lines.Add(new(
            "Seed",
            creation.WorldSeed.HasValue
                ? creation.WorldSeed.Value.ToString(CultureInfo.InvariantCulture)
                : "Random (rolled at start)"));
        lines.Add(new("World Size", $"{size.Label} ({size.DescribeScale()})"));
        lines.Add(new("Starting Location", string.IsNullOrWhiteSpace(creation.StartingSiteId) ? "Chosen at start" : creation.StartingSiteId!));
        lines.Add(new("Factions", factionLabel));
        lines.Add(new("Multi-Climate", options.MultiClimateWorld ? "On" : "Off"));
        lines.Add(new("Generation Options", options.DescribeOverrides(creation.WorldSize)));
        lines.Add(new("Mods", new ModLoadOrderDraft(creation.ModPackIds).Describe()));
        return lines;
    }

    private static string FormatPack(string? campaignId, ContentPackSummaryMessage? pack)
    {
        if (pack is not null)
        {
            return $"{pack.Name} ({pack.Id} v{pack.Version})";
        }

        return string.IsNullOrWhiteSpace(campaignId) ? "(unspecified)" : campaignId;
    }
}

/// <summary>Helpers for building lobby settings update requests from world-setup drafts.</summary>
internal static class LobbySettingsBuilder
{
    /// <summary>Applies a world-setup draft to existing lobby settings, preserving non-world properties.</summary>
    /// <param name="existing">Existing lobby settings.</param>
    /// <param name="draft">Edited world setup.</param>
    /// <returns>New lobby settings message.</returns>
    public static LobbySettingsMessage ApplyWorldSetup(LobbySettingsMessage existing, WorldSetupDraft draft)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(draft);
        return WithWorldCreation(existing, draft.ToWorldCreationMessage());
    }

    /// <summary>Replaces world creation settings while preserving other lobby properties.</summary>
    /// <param name="existing">Existing lobby settings.</param>
    /// <param name="worldCreation">New world creation settings.</param>
    /// <returns>New lobby settings message.</returns>
    public static LobbySettingsMessage WithWorldCreation(
        LobbySettingsMessage existing,
        WorldCreationSettingsMessage worldCreation)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(worldCreation);
        return new LobbySettingsMessage
        {
            Name = existing.Name,
            Visibility = existing.Visibility,
            MaxPlayers = existing.MaxPlayers,
            MaxSpectators = existing.MaxSpectators,
            Password = existing.Password,
            SceneId = existing.SceneId,
            MulticlassingEnabled = existing.MulticlassingEnabled,
            MilestoneLeveling = existing.MilestoneLeveling,
            EncumbranceVariant = existing.EncumbranceVariant,
            WeightlessCoins = existing.WeightlessCoins,
            ResumeSaveId = existing.ResumeSaveId,
            WorldCreation = worldCreation,
        };
    }

    /// <summary>Builds an update-lobby-settings request.</summary>
    /// <param name="playerId">Host player id.</param>
    /// <param name="lobbyId">Lobby id.</param>
    /// <param name="settings">New settings.</param>
    /// <returns>Update request.</returns>
    public static UpdateLobbySettingsRequest CreateUpdateRequest(
        Guid playerId,
        Guid lobbyId,
        LobbySettingsMessage settings)
        => new()
        {
            PlayerId = playerId,
            LobbyId = lobbyId,
            Settings = settings,
        };
}

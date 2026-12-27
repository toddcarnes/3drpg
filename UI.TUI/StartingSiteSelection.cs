// <copyright file="StartingSiteSelection.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Formatting and cloning helpers for the procedural starting-location picker.</summary>
internal static class StartingSitePresentation
{
    /// <summary>Formats one candidate as a picker row.</summary>
    /// <param name="index">1-based display index.</param>
    /// <param name="candidate">Candidate option.</param>
    /// <returns>Display label.</returns>
    internal static string FormatChoice(int index, StartingSiteOptionMessage candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var tag = candidate.IsEligible ? "Recommended" : "Less ideal";
        var reasons = candidate.Reasons is { Length: > 0 }
            ? string.Join("; ", candidate.Reasons)
            : "no additional details";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{index}. {candidate.Name} [{tag} | {candidate.DifficultyTier}] {candidate.SiteKind} tier {candidate.SettlementTier}, danger {candidate.DangerTier}, ({candidate.X},{candidate.Y}) - {reasons}");
    }

    /// <summary>Creates a detached copy of world-creation settings for preview requests and updates.</summary>
    /// <param name="source">Settings to copy.</param>
    /// <returns>Deep-copied settings message.</returns>
    internal static WorldCreationSettingsMessage Clone(WorldCreationSettingsMessage source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new WorldCreationSettingsMessage
        {
            CampaignId = source.CampaignId,
            ModPackIds = source.ModPackIds?.ToArray(),
            WorldName = source.WorldName,
            WorldgenThemeId = source.WorldgenThemeId,
            WorldSeed = source.WorldSeed,
            WorldgenPresetId = source.WorldgenPresetId,
            WorldSize = source.WorldSize,
            Options = source.Options is null
                ? null
                : new WorldGenerationOptionsMessage
                {
                    WaterCoverage = source.Options.WaterCoverage,
                    TemperatureBias = source.Options.TemperatureBias,
                    MoistureBias = source.Options.MoistureBias,
                    Ruggedness = source.Options.Ruggedness,
                    RiverDensity = source.Options.RiverDensity,
                    SettlementDensity = source.Options.SettlementDensity,
                    SiteDensity = source.Options.SiteDensity,
                    RoadDensity = source.Options.RoadDensity,
                    MonsterAbundance = source.Options.MonsterAbundance,
                    WildlifeAbundance = source.Options.WildlifeAbundance,
                    HazardIntensity = source.Options.HazardIntensity,
                    MaxDangerTier = source.Options.MaxDangerTier,
                    MultiClimateWorld = source.Options.MultiClimateWorld,
                    FactionCount = source.Options.FactionCount,
                },
            StartingSiteId = source.StartingSiteId,
        };
    }
}

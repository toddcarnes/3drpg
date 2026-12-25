// <copyright file="SoloEntry.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Default and display helpers for the streamlined solo-entry world setup.</summary>
internal static class SoloEntryDefaults
{
    /// <summary>Returns whether a campaign pack carries the tutorial tag.</summary>
    /// <param name="pack">Campaign pack summary.</param>
    /// <returns>True when explicitly marked as a tutorial.</returns>
    public static bool IsTutorial(ContentPackSummaryMessage pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        return pack.Tags.Any(tag => string.Equals(tag, "tutorial", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Selects the first non-tutorial campaign, falling back to any installed campaign.</summary>
    /// <param name="campaigns">Installed campaign packs.</param>
    /// <returns>Preferred campaign or null when none exist.</returns>
    public static ContentPackSummaryMessage? PickDefaultCampaign(IEnumerable<ContentPackSummaryMessage> campaigns)
    {
        var packs = campaigns.ToArray();
        return packs.FirstOrDefault(pack => !IsTutorial(pack)) ?? packs.FirstOrDefault();
    }

    /// <summary>Builds default world settings for the selected campaign.</summary>
    /// <param name="campaign">Selected campaign.</param>
    /// <returns>World setup draft with defaults.</returns>
    public static WorldSetupDraft CreateDefaultDraft(ContentPackSummaryMessage campaign)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        var draft = new WorldSetupDraft
        {
            CampaignId = campaign.Id,
            WorldgenThemeId = campaign.WorldgenThemeIds.FirstOrDefault(),
            WorldSize = ProceduralWorldSizes.DefaultValue,
        };
        if (WorldCreationValidation.IsProceduralPack(campaign))
        {
            var preset = campaign.WorldgenPresets?.FirstOrDefault();
            draft.ApplyPreset(preset, campaign.WorldgenThemeIds.FirstOrDefault());
            draft.WorldSeed = null;
        }

        return draft;
    }

    /// <summary>Formats a campaign menu label, clearly marking tutorials.</summary>
    /// <param name="campaign">Campaign pack.</param>
    /// <returns>Display label.</returns>
    public static string FormatCampaignLabel(ContentPackSummaryMessage campaign)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        var modeTag = string.Equals(campaign.WorldMode, "procedural", StringComparison.OrdinalIgnoreCase)
            ? "Generator Pack - Procedural World"
            : campaign.WorldMode ?? "authored";
        var level = campaign.RecommendedLevelMin.HasValue && campaign.RecommendedLevelMax.HasValue
            ? $" | Lv {campaign.RecommendedLevelMin}-{campaign.RecommendedLevelMax}"
            : string.Empty;
        var tutorial = IsTutorial(campaign) && !campaign.Name.Contains("tutorial", StringComparison.OrdinalIgnoreCase)
            ? " [Tutorial]"
            : string.Empty;
        return $"{campaign.Name}{tutorial} (v{campaign.Version} | {modeTag}{level}) — {campaign.Description}";
    }
}

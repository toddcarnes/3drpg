// <copyright file="QuestGuidanceExperience.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;
using Spectre.Console;

/// <summary>Availability of direct travel from quest guidance.</summary>
/// <param name="Allowed">True when the travel action is enabled.</param>
/// <param name="Reason">Disabled reason when <paramref name="Allowed"/> is false.</param>
internal readonly record struct QuestTravelAvailability(bool Allowed, string Reason);

/// <summary>Pure formatting and guard helpers for tracked quest HUD, journal, and travel previews.</summary>
internal static class QuestGuidanceExperience
{
    /// <summary>Gets direct-travel availability and the player-facing disabled reason.</summary>
    /// <param name="snapshot">Current game snapshot.</param>
    /// <param name="location">Resolved quest location.</param>
    /// <returns>Availability result.</returns>
    public static QuestTravelAvailability GetTravelAvailability(GameSnapshotResponse snapshot, QuestLocationMessage? location)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (location is null)
        {
            return new QuestTravelAvailability(false, "No target location.");
        }

        if (snapshot.InCombat)
        {
            return new QuestTravelAvailability(false, "Cannot travel while in combat.");
        }

        if (string.Equals(location.Kind, "Region", StringComparison.OrdinalIgnoreCase))
        {
            return new QuestTravelAvailability(false, $"Hunt area: {location.Name} — explore wild tiles and hostile sites; targets appear in overland travel encounters and site encounters.");
        }

        if (location.IsHere)
        {
            var place = string.IsNullOrWhiteSpace(location.Name) ? "your current location" : location.Name;
            return new QuestTravelAvailability(false, $"Target is here in {place} - use scene exits or talk to the target.");
        }

        if (string.IsNullOrWhiteSpace(location.SiteId) || !string.Equals(location.Kind, "OverlandSite", StringComparison.OrdinalIgnoreCase))
        {
            return new QuestTravelAvailability(false, "Scene target - use scene exits.");
        }

        if (!location.IsKnown)
        {
            return new QuestTravelAvailability(false, "Target site is undiscovered.");
        }

        if (snapshot.ViewMode != GameViewMode.Overland)
        {
            return new QuestTravelAvailability(false, "Return to the overland map to travel.");
        }

        return new QuestTravelAvailability(true, string.Empty);
    }

    /// <summary>Gets the ETA seconds for the requested pace from location metadata.</summary>
    /// <param name="location">Resolved quest location.</param>
    /// <param name="pace">Active travel pace.</param>
    /// <returns>ETA seconds, when available.</returns>
    public static long? GetEtaSeconds(QuestLocationMessage location, OverlandTravelPace pace)
    {
        if (location is null)
        {
            return null;
        }

        return pace switch
        {
            OverlandTravelPace.Fast => location.EtaFastSeconds,
            OverlandTravelPace.Slow => location.EtaSlowSeconds,
            _ => location.EtaNormalSeconds,
        };
    }

    /// <summary>Formats a duration in seconds as a compact travel time.</summary>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>Formatted duration (e.g. 1h30m).</returns>
    public static string FormatDuration(long seconds)
    {
        if (seconds <= 0)
        {
            return "0m";
        }

        var totalMinutes = (long)Math.Ceiling(seconds / 60.0);
        var hours = totalMinutes / 60;
        var minutes = totalMinutes % 60;
        if (hours <= 0)
        {
            return $"{minutes}m";
        }

        return minutes == 0 ? $"{hours}h" : $"{hours}h{minutes}m";
    }

    /// <summary>Formats a compact location summary for HUD lines.</summary>
    /// <param name="location">Resolved quest location.</param>
    /// <param name="pace">Active travel pace.</param>
    /// <returns>Plain location summary.</returns>
    public static string FormatLocationBrief(QuestLocationMessage location, OverlandTravelPace pace)
    {
        if (string.Equals(location.Kind, "Region", StringComparison.OrdinalIgnoreCase))
        {
            return $"{location.Name} (hunt area)";
        }

        if (location.IsHere)
        {
            return $"{location.Name} (here)";
        }

        if (string.Equals(location.Kind, "OverlandSite", StringComparison.OrdinalIgnoreCase))
        {
            if (!location.IsKnown)
            {
                return $"{location.Name} (undiscovered)";
            }

            var parts = new List<string> { location.Name };
            if (location.DistanceMiles.HasValue)
            {
                parts.Add($"{location.DistanceMiles.Value:0.0} mi");
            }

            var eta = GetEtaSeconds(location, pace);
            if (eta.HasValue)
            {
                parts.Add(FormatDuration(eta.Value));
            }

            if (!string.IsNullOrWhiteSpace(location.BearingLabel))
            {
                parts.Add(location.BearingLabel);
            }

            return string.Join(", ", parts);
        }

        return $"{location.Name} (scene)";
    }

    /// <summary>Formats detailed location metadata for the journal.</summary>
    /// <param name="location">Resolved quest location.</param>
    /// <param name="pace">Active travel pace.</param>
    /// <returns>Plain detail line.</returns>
    public static string FormatLocationDetail(QuestLocationMessage location, OverlandTravelPace pace)
    {
        if (location is null)
        {
            return "No target location.";
        }

        var parts = new List<string> { location.Name };
        parts.Add(string.Equals(location.Kind, "OverlandSite", StringComparison.OrdinalIgnoreCase)
            ? "overland site"
            : string.Equals(location.Kind, "Region", StringComparison.OrdinalIgnoreCase)
                ? "hunt area - explore wild tiles and hostile sites"
                : "scene");
        if (location.IsHere)
        {
            parts.Add("here");
        }
        else if (string.Equals(location.Kind, "OverlandSite", StringComparison.OrdinalIgnoreCase) && location.IsKnown)
        {
            if (location.DistanceMiles.HasValue)
            {
                parts.Add($"{location.DistanceMiles.Value:0.0} mi");
            }

            var eta = GetEtaSeconds(location, pace);
            if (eta.HasValue)
            {
                parts.Add(FormatDuration(eta.Value));
            }

            if (!string.IsNullOrWhiteSpace(location.BearingLabel))
            {
                parts.Add(location.BearingLabel);
            }
        }
        else if (!location.IsKnown)
        {
            parts.Add("undiscovered");
        }

        if (location.IsVisited)
        {
            parts.Add("Visited");
        }

        if (location.IsCleared)
        {
            parts.Add("Cleared");
        }

        return string.Join(" - ", parts);
    }

    /// <summary>Formats a raw quest status into player-facing text.</summary>
    /// <param name="status">Raw status string.</param>
    /// <returns>Friendly status label.</returns>
    public static string FormatQuestStatus(string? status) => status switch
    {
        null or "" => "Unknown",
        "Active" => "Active",
        "ReadyToTurnIn" => "Ready to Turn In",
        "Completed" => "Completed",
        "Failed" => "Failed",
        "Expired" => "Expired",
        "Reassigned" => "Expired (returned to job pool)",
        "Abandoned" => "Abandoned",
        _ => status,
    };

    /// <summary>Formats a remaining duration in compact hours/minutes text.</summary>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>Friendly remaining-time text.</returns>
    public static string FormatRemainingDuration(long seconds)
    {
        var clamped = Math.Max(0, seconds);
        var hours = clamped / 3600;
        var minutes = (clamped % 3600) / 60;
        return hours > 0 ? $"{hours}h {minutes}m" : minutes > 0 ? $"{minutes}m" : "<1m";
    }

    /// <summary>Builds time-limit and re-offer cooldown status lines for a journal entry.</summary>
    /// <param name="quest">Journal entry.</param>
    /// <returns>Plain-text time status lines.</returns>
    public static IReadOnlyList<string> BuildQuestTimeLines(QuestJournalEntryMessage quest)
    {
        ArgumentNullException.ThrowIfNull(quest);
        var lines = new List<string>();
        var isTerminal = IsTerminalStatus(quest.Status);
        if (!isTerminal && quest.RemainingSeconds is { } remaining)
        {
            lines.Add($"Time Limit: expires in {FormatRemainingDuration(remaining)} (quests with time limits end when the game clock runs out).");
        }

        if (isTerminal && quest.CooldownRemainingSeconds is { } cooldown)
        {
            lines.Add(cooldown > 0
                ? $"Replacement: the job giver may offer a new instance after the cooldown ({FormatRemainingDuration(cooldown)} remaining)."
                : "Replacement: cooldown complete - the job giver may offer a new instance again.");
        }

        return lines;
    }

    /// <summary>Returns whether a quest status is terminal and can be dismissed from the journal.</summary>
    /// <param name="status">Raw status string.</param>
    /// <returns>True for terminal statuses.</returns>
    public static bool IsTerminalStatus(string? status)
        => status is not null &&
           (string.Equals(status, "Completed", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Failed", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Expired", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Reassigned", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Abandoned", StringComparison.OrdinalIgnoreCase));

    /// <summary>Builds a short explanation for terminal quest statuses.</summary>
    /// <param name="status">Raw status string.</param>
    /// <param name="isRadiant">Whether the entry is a procedural radiant quest.</param>
    /// <returns>Explanation text, or empty for active quests.</returns>
    public static string DescribeQuestStatus(string? status, bool isRadiant)
    {
        if (!IsTerminalStatus(status))
        {
            return string.Empty;
        }

        return status switch
        {
            "Completed" => "This quest is finished and its rewards were granted.",
            "Failed" => "This quest failed and can no longer be completed.",
            "Expired" => isRadiant
                ? "This quest's time limit ran out. This instance can no longer be completed; a repeatable job may be posted again later after its cooldown."
                : "This quest expired and can no longer be completed.",
            "Reassigned" => "This quest's time limit ran out; the bounty lapsed and was returned to the job pool. This instance can no longer be completed, but a fresh posting may be offered later after its cooldown.",
            "Abandoned" => "This quest was abandoned. Acceptance-time reputation rewards were revoked and it can no longer be completed.",
            _ => string.Empty,
        };
    }

    /// <summary>Builds the compact tracked-quest HUD line as plain text.</summary>
    /// <param name="snapshot">Current game snapshot.</param>
    /// <param name="pace">Active travel pace.</param>
    /// <param name="narrow">Whether to use the narrow-layout shortened form.</param>
    /// <returns>Plain HUD line.</returns>
    public static string BuildHudLine(GameSnapshotResponse snapshot, OverlandTravelPace pace, bool narrow = false)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var tracked = snapshot.TrackedQuest;
        if (tracked is null)
        {
            return narrow ? "No tracked quest" : "No tracked quest - [J] Journal";
        }

        var locationText = tracked.Location is null ? "no target location" : FormatLocationBrief(tracked.Location, pace);
        if (narrow)
        {
            return $"Tracked: {tracked.Name} - {locationText}";
        }

        var parts = new List<string>
        {
            $"Tracked: {tracked.Name}",
            tracked.StageName,
        };
        if (!string.IsNullOrWhiteSpace(tracked.ObjectiveText))
        {
            parts.Add(tracked.ObjectiveText);
        }

        parts.Add(locationText);
        var line = string.Join(" - ", parts);
        if (snapshot.ViewMode != GameViewMode.Overland &&
            tracked.Location is not null &&
            string.Equals(tracked.Location.Kind, "OverlandSite", StringComparison.OrdinalIgnoreCase) &&
            !tracked.Location.IsHere)
        {
            line += " (return to overland)";
        }

        return line;
    }

    /// <summary>Builds the tracked-quest HUD line as Spectre markup.</summary>
    /// <param name="snapshot">Current game snapshot.</param>
    /// <param name="pace">Active travel pace.</param>
    /// <param name="narrow">Whether to use the narrow-layout shortened form.</param>
    /// <returns>Spectre markup line.</returns>
    public static string BuildHudMarkup(GameSnapshotResponse snapshot, OverlandTravelPace pace, bool narrow = false)
    {
        var plain = BuildHudLine(snapshot, pace, narrow);
        if (snapshot.TrackedQuest is null)
        {
            return $"[grey]{Markup.Escape(plain)}[/]";
        }

        return $"[bold yellow]{Markup.Escape(plain)}[/]";
    }

    /// <summary>Builds plain-text preview/confirmation lines for the travel chooser.</summary>
    /// <param name="preview">Travel preview response.</param>
    /// <returns>Plain lines.</returns>
    public static IReadOnlyList<string> BuildTravelPreviewLines(OverlandTravelPreviewResponse preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        var lines = new List<string>();
        if (!preview.Success)
        {
            lines.Add(preview.Message);
            return lines;
        }

        var paceLabel = FormatPace(preview.SelectedPace);
        lines.Add($"Destination: {preview.TargetLabel}  |  Selected pace: {paceLabel}");
        lines.Add($"Route: {preview.RouteSummary}");
        foreach (var option in preview.Paces)
        {
            var marker = option.Pace == preview.SelectedPace ? ">" : " ";
            var encounterPercent = Math.Round(option.EncounterRiskChance * 100);
            var hazardPercent = Math.Round(option.HazardRiskChance * 100);
            lines.Add(
                $"{marker} {FormatPace(option.Pace)}: {FormatDuration(option.ElapsedSeconds)}  |  " +
                $"Encounter: {option.EncounterRiskLabel} (~{encounterPercent:0}%)  |  " +
                $"Hazard: {option.HazardRiskLabel} (~{hazardPercent:0}%)  |  " +
                $"Difficulty: {option.DifficultyLabel}  |  {option.EffectsSummary}");
        }

        var selected = preview.Paces.FirstOrDefault(option => option.Pace == preview.SelectedPace);
        if (selected is not null)
        {
            lines.Add($"Arrival: clock +{FormatDuration(selected.ElapsedSeconds)}");
        }

        lines.Add($"Interruption cap: at most {preview.MaxEncounterInterruptions} encounter interruption per leg.");
        return lines;
    }

    /// <summary>Formats a protocol travel pace label.</summary>
    /// <param name="pace">Travel pace.</param>
    /// <returns>Display label.</returns>
    public static string FormatPace(OverlandTravelPace pace) => pace switch
    {
        OverlandTravelPace.Fast => "Fast",
        OverlandTravelPace.Slow => "Slow",
        _ => "Normal",
    };

    /// <summary>Builds compact site badges for overlays and lists.</summary>
    /// <param name="entry">Site entry.</param>
    /// <returns>Badge text (possibly empty).</returns>
    public static string FormatSiteBadges(OverlandSiteEntry entry)
    {
        var badges = new List<string>();
        if (entry.HasActiveQuest)
        {
            badges.Add("[Quest]");
        }

        if (entry.IsTrackedQuestTarget)
        {
            badges.Add("[Tracked]");
        }

        if (entry.IsVisited)
        {
            badges.Add("[Visited]");
        }

        if (entry.IsCleared)
        {
            badges.Add("[Cleared]");
        }

        return string.Join(" ", badges);
    }
}

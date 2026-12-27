namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Slot list filter options for the save browser and save chooser.</summary>
internal enum SaveSlotFilter
{
    All,
    Manual,
    Autosave,
    NeedsAttention,
}

/// <summary>Pure save/load formatting, filtering, and request helpers shared by the TUI flows and tests.</summary>
internal static class TuiSaveSlots
{
    public const string DefaultCampaignId = "endless-frontier";

    public static IReadOnlyList<SaveSlotFilter> Filters { get; } = new[]
    {
        SaveSlotFilter.All,
        SaveSlotFilter.Manual,
        SaveSlotFilter.Autosave,
        SaveSlotFilter.NeedsAttention,
    };

    public static string FormatFilterName(SaveSlotFilter filter) => filter switch
    {
        SaveSlotFilter.Manual => "Manual",
        SaveSlotFilter.Autosave => "Autosave",
        SaveSlotFilter.NeedsAttention => "Needs attention",
        _ => "All",
    };

    public static SaveSlotMessage[] FilterAndSort(IEnumerable<SaveSlotMessage> slots, SaveSlotFilter filter)
    {
        ArgumentNullException.ThrowIfNull(slots);
        var filtered = filter switch
        {
            SaveSlotFilter.Manual => slots.Where(slot => !slot.LastSaveWasAutosave),
            SaveSlotFilter.Autosave => slots.Where(slot => slot.LastSaveWasAutosave),
            SaveSlotFilter.NeedsAttention => slots.Where(slot => slot.Corrupt || slot.Recovered || slot.NeedsMigration),
            _ => slots,
        };
        return filtered
            .OrderByDescending(slot => slot.UpdatedAtTicks)
            .ThenBy(slot => slot.SaveId, StringComparer.Ordinal)
            .ToArray();
    }

    public static SaveSlotMessage? PickContinueSlot(IEnumerable<SaveSlotMessage> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        return slots
            .Where(slot => !slot.Corrupt)
            .OrderByDescending(slot => slot.UpdatedAtTicks)
            .ThenBy(slot => slot.SaveId, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    public static string FormatPlaytime(long elapsedSeconds)
    {
        var totalMinutes = Math.Max(0, elapsedSeconds) / 60;
        var days = totalMinutes / (24 * 60);
        var hours = (totalMinutes / 60) % 24;
        var minutes = totalMinutes % 60;
        if (days > 0)
        {
            return $"{days}d {hours}h";
        }

        if (hours > 0)
        {
            return $"{hours}h {minutes:00}m";
        }

        return $"{minutes}m";
    }

    public static string BuildSlotLabel(SaveSlotMessage slot, bool isCurrent = false)
    {
        ArgumentNullException.ThrowIfNull(slot);
        var badges = new List<string>();
        if (isCurrent)
        {
            badges.Add("Current");
        }
        else if (slot.InUse)
        {
            badges.Add("In use");
        }

        badges.Add(slot.LastSaveWasAutosave ? "Autosave" : "Manual");
        if (slot.Corrupt)
        {
            badges.Add("Corrupt");
        }

        if (slot.Recovered)
        {
            badges.Add("Recovered");
        }

        if (slot.NeedsMigration)
        {
            badges.Add("Needs migration");
        }

        if (!string.IsNullOrWhiteSpace(slot.Tag))
        {
            badges.Add($"Tag: {slot.Tag.Trim()}");
        }

        var updated = slot.UpdatedAtTicks > 0
            ? new DateTime(slot.UpdatedAtTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            : "unknown";
        var parts = new List<string>
        {
            $"{slot.DisplayName} [{string.Join(", ", badges)}]",
            $"Updated {updated}",
            $"Playtime {FormatPlaytime(slot.ElapsedSeconds)}",
            $"Scene {(!string.IsNullOrWhiteSpace(slot.SceneId) ? slot.SceneId : "unknown")}",
            $"Party {(string.IsNullOrWhiteSpace(slot.PartySummary) ? "unknown" : slot.PartySummary)}",
        };

        var worldParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(slot.WorldName))
        {
            worldParts.Add($"World: {slot.WorldName}");
        }

        worldParts.Add($"Campaign: {(string.IsNullOrWhiteSpace(slot.CampaignId) ? "legacy" : slot.CampaignId)}");
        worldParts.Add($"Seed: {(slot.WorldSeed.HasValue ? slot.WorldSeed.Value.ToString(CultureInfo.InvariantCulture) : "none")}");
        worldParts.Add(slot.ModPackIds is { Length: > 0 }
            ? $"Mods: {string.Join(", ", slot.ModPackIds)}"
            : "Mods: none");
        parts.Add(string.Join(", ", worldParts));
        return string.Join(" | ", parts);
    }

    public static string BuildOverwriteConfirmation(SaveSlotMessage slot, bool becomesActive = true)
    {
        ArgumentNullException.ThrowIfNull(slot);
        var suffix = becomesActive
            ? " This slot will become the active slot for future saves and autosaves."
            : string.Empty;
        return $"Overwrite save '{slot.DisplayName}'?{suffix}";
    }

    public static string BuildDuplicateDisplayName(string? sourceDisplayName)
    {
        var trimmed = string.IsNullOrWhiteSpace(sourceDisplayName) ? "Save" : sourceDisplayName.Trim();
        const string prefix = "Copy of ";
        var maxSourceLength = 80 - prefix.Length;
        if (trimmed.Length > maxSourceLength)
        {
            trimmed = trimmed[..maxSourceLength];
        }

        return prefix + trimmed;
    }

    public static string BuildGenerationLabel(SaveSlotMessage slot, SaveGenerationMessage generation)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(generation);
        var created = generation.CreatedAtTicks > 0
            ? new DateTime(generation.CreatedAtTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : "unknown";
        var scene = string.IsNullOrWhiteSpace(generation.SceneId) ? "unknown" : generation.SceneId;
        var kind = generation.IsAutosave ? "Autosave" : "Manual checkpoint";
        return $"  ↳ {kind} #{generation.Index + 1} - {created} | Playtime {FormatPlaytime(generation.ElapsedSeconds)} | Scene {scene}";
    }

    public static LoadGameRequest BuildLoadRequest(
        Guid playerId,
        string saveId,
        bool resumeAsLobby = false,
        string[]? overrideModPackIds = null,
        bool confirmModChanges = false,
        int generationIndex = 0)
        => new()
        {
            PlayerId = playerId,
            SaveId = saveId,
            ResumeAsLobby = resumeAsLobby,
            OverrideModPackIds = overrideModPackIds,
            ConfirmModChanges = confirmModChanges,
            GenerationIndex = generationIndex,
        };

    public static bool IsModChangeConfirmationRequired(object? response)
        => response is SaveFailedEvent { Code: "mod_changes_confirmation_required" };

    public static string BuildModChangeConfirmationMessage(SaveSlotMessage slot, IReadOnlyList<string> targetMods)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(targetMods);
        var savedMods = slot.ModPackIds ?? Array.Empty<string>();
        return string.Join(
            Environment.NewLine,
            $"Loading '{slot.DisplayName}' will change its mod stack.",
            $"Saved mods: {(savedMods.Length == 0 ? "none" : string.Join(", ", savedMods))}",
            $"New mods: {(targetMods.Count == 0 ? "none" : string.Join(", ", targetMods))}",
            "Confirming creates an automatic pre-change backup and validates compatibility before loading.");
    }

    public static string[] FormatLoadWarnings(GameRestoredEvent restored)
    {
        ArgumentNullException.ThrowIfNull(restored);
        var lines = new List<string>();
        if (restored.Recovered)
        {
            lines.Add("Loaded from the previous backup generation because the latest snapshot could not be read.");
        }

        if (restored.Warnings is not null)
        {
            foreach (var warning in restored.Warnings)
            {
                if (!string.IsNullOrWhiteSpace(warning))
                {
                    lines.Add(warning.Trim());
                }
            }
        }

        return lines.ToArray();
    }
}

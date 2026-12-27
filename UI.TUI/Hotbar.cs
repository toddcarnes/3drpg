// <copyright file="Hotbar.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using Engine.Protocol;

/// <summary>Kind of action bound to a hotbar slot.</summary>
internal enum HotbarActionKind
{
    /// <summary>Usable inventory item content id.</summary>
    Item,

    /// <summary>Castable spell content id.</summary>
    Spell,
}

/// <summary>Runtime availability state of one hotbar slot.</summary>
internal enum HotbarSlotState
{
    /// <summary>No action is assigned to the slot.</summary>
    Empty,

    /// <summary>The assigned action can be used in the current mode.</summary>
    Available,

    /// <summary>The assigned action cannot be used right now.</summary>
    Unavailable,
}

/// <summary>One persisted hotbar slot assignment.</summary>
internal sealed record HotbarSlotAssignment
{
    /// <summary>Gets the action kind.</summary>
    public HotbarActionKind Kind { get; init; }

    /// <summary>Gets the item or spell content id.</summary>
    public string ContentId { get; init; } = string.Empty;

    /// <summary>Gets the cached display name.</summary>
    public string DisplayName { get; init; } = string.Empty;
}

/// <summary>Result of evaluating one hotbar slot against current character state.</summary>
/// <param name="SlotIndex">Zero-based digit slot index (0-9).</param>
/// <param name="Assignment">Assigned action, when present.</param>
/// <param name="State">Availability state.</param>
/// <param name="DisplayName">Display name for the assigned action.</param>
/// <param name="Summary">Short status summary such as quantity, charges, or spell level.</param>
/// <param name="Reason">Unavailable reason without the slot prefix, when unavailable.</param>
/// <param name="StatusMessage">Complete player-facing status message for empty/unavailable slots.</param>
internal sealed record HotbarSlotEvaluation(
    int SlotIndex,
    HotbarSlotAssignment? Assignment,
    HotbarSlotState State,
    string DisplayName,
    string Summary,
    string? Reason,
    string? StatusMessage);

/// <summary>One rendered hotbar slot label.</summary>
/// <param name="SlotIndex">Zero-based digit slot index (0-9).</param>
/// <param name="Label">Plain display label.</param>
/// <param name="State">Availability state.</param>
internal sealed record HotbarSlotView(int SlotIndex, string Label, HotbarSlotState State);

/// <summary>
/// Pure hotbar assignment, availability, and presentation helpers shared by the TUI client and tests.
/// </summary>
internal static class HotbarRules
{
    /// <summary>Number of hotbar slots bound to digits 0-9.</summary>
    public const int SlotCount = 10;

    /// <summary>Returns whether a key event is an unmodified digit 0-9 and resolves its slot index.</summary>
    /// <param name="key">Pressed key.</param>
    /// <param name="slotIndex">Zero-based slot index when matched.</param>
    /// <returns>True when the key triggers a hotbar slot.</returns>
    public static bool TryGetDigitSlot(ConsoleKeyInfo key, out int slotIndex)
    {
        slotIndex = -1;
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0)
        {
            return false;
        }

        if (key.Key is >= ConsoleKey.NumPad0 and <= ConsoleKey.NumPad9)
        {
            return false;
        }

        if (key.KeyChar is >= '0' and <= '9')
        {
            slotIndex = key.KeyChar - '0';
            return true;
        }

        return false;
    }

    /// <summary>Formats the player-facing label for an action kind.</summary>
    /// <param name="kind">Action kind.</param>
    /// <returns>Display label.</returns>
    public static string FormatKind(HotbarActionKind kind)
        => kind == HotbarActionKind.Item ? "Item" : "Spell";

    /// <summary>Returns a new array of empty hotbar slots.</summary>
    /// <returns>Ten empty slots.</returns>
    public static HotbarSlotAssignment?[] EmptySlots()
        => new HotbarSlotAssignment?[SlotCount];

    /// <summary>Normalizes raw slot data into a fixed ten-slot array with valid, deduplicated assignments.</summary>
    /// <param name="raw">Raw slots, possibly null, short, long, or containing invalid entries.</param>
    /// <returns>Normalized slots.</returns>
    public static HotbarSlotAssignment?[] NormalizeSlots(IReadOnlyList<HotbarSlotAssignment?>? raw)
    {
        var result = EmptySlots();
        if (raw is null)
        {
            return result;
        }

        var limit = Math.Min(SlotCount, raw.Count);
        for (var i = 0; i < limit; i++)
        {
            var candidate = NormalizeAssignment(raw[i]);
            if (candidate is null)
            {
                continue;
            }

            if (FindExistingSlot(result, candidate) >= 0)
            {
                continue;
            }

            result[i] = candidate;
        }

        return result;
    }

    /// <summary>Normalizes a persisted hotbar map, dropping malformed character keys and empty entries.</summary>
    /// <param name="raw">Raw persisted map.</param>
    /// <returns>Normalized map keyed by canonical character id.</returns>
    public static Dictionary<string, HotbarSlotAssignment?[]> NormalizeHotbars(
        IDictionary<string, HotbarSlotAssignment?[]>? raw)
    {
        var result = new Dictionary<string, HotbarSlotAssignment?[]>(StringComparer.OrdinalIgnoreCase);
        if (raw is null)
        {
            return result;
        }

        foreach (var pair in raw)
        {
            if (!Guid.TryParse(pair.Key, out var characterId))
            {
                continue;
            }

            var normalized = NormalizeSlots(pair.Value);
            if (IsEmpty(normalized))
            {
                continue;
            }

            result[characterId.ToString("D")] = normalized;
        }

        return result;
    }

    /// <summary>Gets normalized hotbar slots for a character from client settings.</summary>
    /// <param name="settings">Client settings.</param>
    /// <param name="characterId">Character id.</param>
    /// <returns>Ten normalized slots.</returns>
    public static HotbarSlotAssignment?[] GetSlots(ClientSettings settings, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Hotbars is null)
        {
            return EmptySlots();
        }

        foreach (var pair in settings.Hotbars)
        {
            if (Guid.TryParse(pair.Key, out var parsed) && parsed == characterId)
            {
                return NormalizeSlots(pair.Value);
            }
        }

        return EmptySlots();
    }

    /// <summary>Stores normalized hotbar slots for a character in client settings.</summary>
    /// <param name="settings">Client settings.</param>
    /// <param name="characterId">Character id.</param>
    /// <param name="slots">Slots to store.</param>
    public static void SetSlots(ClientSettings settings, Guid characterId, IReadOnlyList<HotbarSlotAssignment?> slots)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Hotbars ??= new Dictionary<string, HotbarSlotAssignment?[]>(StringComparer.OrdinalIgnoreCase);
        var normalized = NormalizeSlots(slots);
        var canonicalKey = characterId.ToString("D");
        foreach (var existingKey in settings.Hotbars.Keys
                     .Where(key => Guid.TryParse(key, out var parsed) && parsed == characterId)
                     .ToArray())
        {
            settings.Hotbars.Remove(existingKey);
        }

        if (!IsEmpty(normalized))
        {
            settings.Hotbars[canonicalKey] = normalized;
        }
    }

    /// <summary>Returns whether any character has at least one hotbar assignment.</summary>
    /// <param name="settings">Client settings.</param>
    /// <returns>True when any assignment exists.</returns>
    public static bool HasAnyAssignments(ClientSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Hotbars is null || settings.Hotbars.Count == 0)
        {
            return false;
        }

        return settings.Hotbars.Values.Any(slots =>
        {
            var normalized = NormalizeSlots(slots);
            return normalized.Any(slot => slot is not null);
        });
    }

    /// <summary>Returns whether two assignments refer to the same item or spell content id.</summary>
    /// <param name="left">First assignment.</param>
    /// <param name="right">Second assignment.</param>
    /// <returns>True when both bind the same action.</returns>
    public static bool SameAction(HotbarSlotAssignment left, HotbarSlotAssignment right)
        => left.Kind == right.Kind &&
           string.Equals(left.ContentId, right.ContentId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Finds the slot already holding the same action.</summary>
    /// <param name="slots">Normalized slots.</param>
    /// <param name="assignment">Assignment to find.</param>
    /// <returns>Zero-based slot index, or -1 when not present.</returns>
    public static int FindExistingSlot(IReadOnlyList<HotbarSlotAssignment?>? slots, HotbarSlotAssignment assignment)
    {
        if (slots is null)
        {
            return -1;
        }

        var limit = Math.Min(SlotCount, slots.Count);
        for (var i = 0; i < limit; i++)
        {
            if (slots[i] is { } existing && SameAction(existing, assignment))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Assigns an action to a slot, moving it from any previous slot so each action appears once.
    /// </summary>
    /// <param name="slots">Current slots.</param>
    /// <param name="slotIndex">Target slot index (0-9).</param>
    /// <param name="assignment">Assignment to store.</param>
    /// <returns>Updated slots.</returns>
    public static HotbarSlotAssignment?[] Assign(
        IReadOnlyList<HotbarSlotAssignment?>? slots,
        int slotIndex,
        HotbarSlotAssignment assignment)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex));
        }

        var normalized = NormalizeSlots(slots);
        var candidate = NormalizeAssignment(assignment)
            ?? throw new ArgumentException("A hotbar assignment requires a content id.", nameof(assignment));
        for (var i = 0; i < SlotCount; i++)
        {
            if (normalized[i] is { } existing && SameAction(existing, candidate))
            {
                normalized[i] = null;
            }
        }

        normalized[slotIndex] = candidate;
        return normalized;
    }

    /// <summary>Clears one slot.</summary>
    /// <param name="slots">Current slots.</param>
    /// <param name="slotIndex">Slot index (0-9).</param>
    /// <returns>Updated slots.</returns>
    public static HotbarSlotAssignment?[] Clear(IReadOnlyList<HotbarSlotAssignment?>? slots, int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= SlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex));
        }

        var normalized = NormalizeSlots(slots);
        normalized[slotIndex] = null;
        return normalized;
    }

    /// <summary>Clears every slot.</summary>
    /// <returns>Ten empty slots.</returns>
    public static HotbarSlotAssignment?[] ClearAll() => EmptySlots();

    /// <summary>Returns whether every slot is empty.</summary>
    /// <param name="slots">Slots to inspect.</param>
    /// <returns>True when no assignment is present.</returns>
    public static bool IsEmpty(IReadOnlyList<HotbarSlotAssignment?>? slots)
        => slots is null || slots.All(slot => slot is null);

    /// <summary>Evaluates whether a hotbar slot can be used against the current character detail.</summary>
    /// <param name="slots">Current slots.</param>
    /// <param name="slotIndex">Slot index (0-9).</param>
    /// <param name="detail">Fresh character detail from the server.</param>
    /// <param name="inCombat">Whether the session is currently in combat.</param>
    /// <returns>Slot evaluation including any player-facing status message.</returns>
    public static HotbarSlotEvaluation EvaluateSlot(
        IReadOnlyList<HotbarSlotAssignment?>? slots,
        int slotIndex,
        GameCharacterDetailResponse detail,
        bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(detail);
        var normalized = NormalizeSlots(slots);
        var assignment = slotIndex >= 0 && slotIndex < SlotCount ? normalized[slotIndex] : null;
        if (assignment is null)
        {
            return new HotbarSlotEvaluation(
                slotIndex,
                null,
                HotbarSlotState.Empty,
                string.Empty,
                string.Empty,
                null,
                $"Hotbar slot {slotIndex.ToString(CultureInfo.InvariantCulture)} is unassigned.");
        }

        return assignment.Kind == HotbarActionKind.Item
            ? EvaluateItemSlot(slotIndex, assignment, detail, inCombat)
            : EvaluateSpellSlot(slotIndex, assignment, detail, inCombat);
    }

    /// <summary>Builds labels for all ten slots for the dashboard strip or footer.</summary>
    /// <param name="slots">Current slots.</param>
    /// <param name="detail">Fresh character detail, or null when unavailable.</param>
    /// <param name="inCombat">Whether the session is currently in combat.</param>
    /// <returns>Ten slot views in digit order.</returns>
    public static IReadOnlyList<HotbarSlotView> BuildSlotViews(
        IReadOnlyList<HotbarSlotAssignment?>? slots,
        GameCharacterDetailResponse? detail,
        bool inCombat)
    {
        var normalized = NormalizeSlots(slots);
        var views = new List<HotbarSlotView>(SlotCount);
        for (var i = 0; i < SlotCount; i++)
        {
            var assignment = normalized[i];
            if (assignment is null)
            {
                views.Add(new HotbarSlotView(i, $"{i}:—", HotbarSlotState.Empty));
                continue;
            }

            if (detail is null)
            {
                views.Add(new HotbarSlotView(i, $"{i}:{assignment.DisplayName}", HotbarSlotState.Available));
                continue;
            }

            var evaluation = EvaluateSlot(normalized, i, detail, inCombat);
            var label = evaluation.State switch
            {
                HotbarSlotState.Empty => $"{i}:—",
                HotbarSlotState.Unavailable => $"{i}:{evaluation.DisplayName}!",
                _ => string.IsNullOrWhiteSpace(evaluation.Summary)
                    ? $"{i}:{evaluation.DisplayName}"
                    : $"{i}:{evaluation.DisplayName} ({evaluation.Summary})",
            };
            views.Add(new HotbarSlotView(i, label, evaluation.State));
        }

        return views;
    }

    /// <summary>Wraps slot views into lines that fit within a width budget.</summary>
    /// <param name="views">Slot views.</param>
    /// <param name="maxWidth">Maximum line width.</param>
    /// <returns>Wrapped lines of slot views.</returns>
    public static IReadOnlyList<IReadOnlyList<HotbarSlotView>> WrapSlotViews(
        IReadOnlyList<HotbarSlotView> views,
        int maxWidth)
    {
        var lines = new List<IReadOnlyList<HotbarSlotView>>();
        var current = new List<HotbarSlotView>();
        var width = 0;
        var effectiveMax = Math.Max(1, maxWidth);
        foreach (var view in views)
        {
            var separator = current.Count == 0 ? 0 : 2;
            if (current.Count > 0 && width + separator + view.Label.Length > effectiveMax)
            {
                lines.Add(current);
                current = new List<HotbarSlotView>();
                width = 0;
                separator = 0;
            }

            current.Add(view);
            width += separator + view.Label.Length;
        }

        if (current.Count > 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    /// <summary>Builds a condensed single-line hotbar summary for narrow layouts.</summary>
    /// <param name="slots">Current slots.</param>
    /// <param name="detail">Fresh character detail, or null when unavailable.</param>
    /// <param name="inCombat">Whether the session is currently in combat.</param>
    /// <param name="maxWidth">Maximum line width.</param>
    /// <returns>Plain-text footer line.</returns>
    public static string BuildFooterLine(
        IReadOnlyList<HotbarSlotAssignment?>? slots,
        GameCharacterDetailResponse? detail,
        bool inCombat,
        int maxWidth)
    {
        var views = BuildSlotViews(slots, detail, inCombat);
        var line = "Hotbar " + string.Join(' ', views.Select(view => view.Label));
        if (maxWidth > 3 && line.Length > maxWidth)
        {
            var cut = maxWidth - 3;
            line = line[..cut] + "...";
        }

        return line;
    }

    private static HotbarSlotAssignment? NormalizeAssignment(HotbarSlotAssignment? assignment)
    {
        if (assignment is null || !Enum.IsDefined(assignment.Kind))
        {
            return null;
        }

        var contentId = string.IsNullOrWhiteSpace(assignment.ContentId) ? string.Empty : assignment.ContentId.Trim();
        if (contentId.Length == 0)
        {
            return null;
        }

        var displayName = string.IsNullOrWhiteSpace(assignment.DisplayName)
            ? contentId
            : assignment.DisplayName.Trim();
        return new HotbarSlotAssignment
        {
            Kind = assignment.Kind,
            ContentId = contentId,
            DisplayName = displayName,
        };
    }

    private static HotbarSlotEvaluation EvaluateItemSlot(
        int slotIndex,
        HotbarSlotAssignment assignment,
        GameCharacterDetailResponse detail,
        bool inCombat)
    {
        var inventory = detail.Inventory ?? Array.Empty<GameInventoryEntryMessage>();
        var matching = inventory
            .Where(entry => string.Equals(entry.ItemId, assignment.ContentId, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var withStock = matching.Where(entry => entry.Quantity > 0).ToArray();
        var displayName = ResolveDisplayName(
            withStock.Select(entry => entry.Name)
                .Concat(matching.Select(entry => entry.Name))
                .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)),
            assignment);
        var usable = withStock.FirstOrDefault(entry => entry.IsUsable);
        if (usable is null)
        {
            var reason = withStock.Length == 0 ? "none in inventory." : "not usable.";
            return Unavailable(slotIndex, assignment, displayName, reason);
        }

        if (usable.TargetsEnemy && !inCombat)
        {
            return Unavailable(slotIndex, assignment, displayName, "offensive items can only be used in combat.");
        }

        var totalQuantity = withStock.Sum(entry => entry.Quantity);
        var summary = usable.Charges > 0
            ? $"{usable.Charges.ToString(CultureInfo.InvariantCulture)} chg"
            : $"x{totalQuantity.ToString(CultureInfo.InvariantCulture)}";
        return new HotbarSlotEvaluation(
            slotIndex,
            assignment,
            HotbarSlotState.Available,
            displayName,
            summary,
            null,
            null);
    }

    private static HotbarSlotEvaluation EvaluateSpellSlot(
        int slotIndex,
        HotbarSlotAssignment assignment,
        GameCharacterDetailResponse detail,
        bool inCombat)
    {
        var castable = (detail.CastableSpells ?? Array.Empty<GameSpellOptionMessage>())
            .FirstOrDefault(spell => string.Equals(spell.SpellId, assignment.ContentId, StringComparison.OrdinalIgnoreCase));
        var known = (detail.KnownSpells ?? Array.Empty<GameSpellOptionMessage>())
            .FirstOrDefault(spell => string.Equals(spell.SpellId, assignment.ContentId, StringComparison.OrdinalIgnoreCase));
        var displayName = ResolveDisplayName(
            new[] { castable?.Name, known?.Name }.FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)),
            assignment);
        if (castable is null)
        {
            if (known is not null)
            {
                if (known.Unsupported)
                {
                    return Unavailable(slotIndex, assignment, displayName, FormatUnsupportedReason(known.UnsupportedReason));
                }

                if (known.Level > 0 && !known.IsPrepared)
                {
                    return Unavailable(slotIndex, assignment, displayName, "not prepared.");
                }

                return Unavailable(slotIndex, assignment, displayName, "not currently castable.");
            }

            return Unavailable(slotIndex, assignment, displayName, "no longer available.");
        }

        if (castable.Unsupported)
        {
            return Unavailable(slotIndex, assignment, displayName, FormatUnsupportedReason(castable.UnsupportedReason));
        }

        if (!inCombat && !castable.TargetsSelfOrAlly)
        {
            return Unavailable(slotIndex, assignment, displayName, "not usable outside combat.");
        }

        var summary = castable.Level == 0
            ? "Cantrip"
            : $"L{castable.Level.ToString(CultureInfo.InvariantCulture)}";
        return new HotbarSlotEvaluation(
            slotIndex,
            assignment,
            HotbarSlotState.Available,
            displayName,
            summary,
            null,
            null);
    }

    private static HotbarSlotEvaluation Unavailable(
        int slotIndex,
        HotbarSlotAssignment assignment,
        string displayName,
        string reason)
    {
        var normalizedReason = reason.EndsWith('.') ? reason : reason + ".";
        var message =
            $"Hotbar {slotIndex.ToString(CultureInfo.InvariantCulture)} ({displayName}): {normalizedReason}";
        return new HotbarSlotEvaluation(
            slotIndex,
            assignment,
            HotbarSlotState.Unavailable,
            displayName,
            string.Empty,
            normalizedReason,
            message);
    }

    private static string FormatUnsupportedReason(string? reason)
        => $"unsupported — {(string.IsNullOrWhiteSpace(reason) ? "not implemented in this engine" : reason.Trim())}";

    private static string ResolveDisplayName(string? candidate, HotbarSlotAssignment assignment)
    {
        if (!string.IsNullOrWhiteSpace(candidate))
        {
            return candidate.Trim();
        }

        if (!string.IsNullOrWhiteSpace(assignment.DisplayName))
        {
            return assignment.DisplayName.Trim();
        }

        return assignment.ContentId;
    }
}

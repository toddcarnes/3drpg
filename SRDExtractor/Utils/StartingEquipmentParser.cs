// <copyright file="StartingEquipmentParser.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace SRDExtractor.Utils;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SRDExtractor.Models;

/// <summary>
/// Parses SRD starting-equipment prose ("Choose A or B: (A) ... 15 GP; or
/// (B) 75 GP") into structured selectable options with resolved item ids and
/// copper-piece currency amounts.
/// </summary>
public static class StartingEquipmentParser
{
    private static readonly Regex OptionLabelRegex = new(
        @"\((?<label>[A-C])\)\s*",
        RegexOptions.Compiled);

    private static readonly Regex CurrencyRegex = new(
        @"^(?<amount>\d+)\s*(?<unit>PP|GP|SP|CP)\.?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex QuantityRegex = new(
        @"^(?<qty>\d+)\s+(?<name>.+)$",
        RegexOptions.Compiled);

    private static readonly Regex ItemNoteRegex = new(
        @"^(?<name>.+?)\s*\((?<note>[^)]*)\)\s*$",
        RegexOptions.Compiled);

    private static readonly Regex PunctuationOnlyRegex = new(
        @"^[\s,.;:'\u2019\-–—()]*$",
        RegexOptions.Compiled);

    // Irregular display names whose slug does not match the extracted item id
    private static readonly Dictionary<string, string> ItemAliases = new(StringComparer.Ordinal)
    {
        ["handaxes"] = "handaxe",
        ["daggers"] = "dagger",
        ["javelins"] = "javelin",
        ["arrows"] = "arrows",
        ["pouches"] = "pouch",
        ["short sword"] = "shortsword",
        ["travelers clothes"] = "clothes-travelers",
        ["holy symbol"] = "holy-symbol",
        ["spellbook"] = "spellbook",
        ["artisans tools"] = "artisans-tools",
        ["musical instrument"] = "musical-instrument",
        ["gaming set"] = "gaming-set",
    };

    /// <summary>
    /// Parses one equipment block into selectable options. Returns an empty list
    /// when the text is blank or contains no recognizable "(A)"/"(B)" options.
    /// </summary>
    /// <param name="equipmentText">Equipment prose (may contain newlines).</param>
    /// <returns>Structured equipment options.</returns>
    public static List<ExtractedEquipmentOption> Parse(string? equipmentText)
    {
        var options = new List<ExtractedEquipmentOption>();
        if (string.IsNullOrWhiteSpace(equipmentText))
        {
            return options;
        }

        var normalized = PunctuationOnlyRegex.Replace(equipmentText, string.Empty);
        var lines = normalized.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !PunctuationOnlyRegex.IsMatch(l))
            .ToList();
        var text = PdfUtils.JoinLines(lines);

        foreach (var rawChunk in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var chunk = Regex.Replace(rawChunk, @"^(?:or|and)\s+", string.Empty, RegexOptions.IgnoreCase).Trim();
            var labelMatch = OptionLabelRegex.Match(chunk);
            if (!labelMatch.Success)
            {
                continue;
            }

            var label = labelMatch.Groups["label"].Value;
            var content = chunk[(labelMatch.Index + labelMatch.Length)..].Trim();
            var items = new List<ExtractedEquipmentItem>();
            var currencyCp = 0;

            foreach (var rawPart in content.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var entry = Regex.Replace(rawPart, @"^(?:and|or)\s+", string.Empty, RegexOptions.IgnoreCase).Trim();
                entry = entry.TrimEnd('.');
                if (entry.Length == 0 || !entry.Any(char.IsLetterOrDigit))
                {
                    continue;
                }

                var currencyMatch = CurrencyRegex.Match(entry);
                if (currencyMatch.Success)
                {
                    currencyCp += ToCopper(
                        int.Parse(currencyMatch.Groups["amount"].Value),
                        currencyMatch.Groups["unit"].Value);
                    continue;
                }

                items.Add(ParseItem(entry));
            }

            options.Add(new ExtractedEquipmentOption(
                Id: label.ToLowerInvariant(),
                Label: label,
                Items: items,
                CurrencyCp: currencyCp));
        }

        return options;
    }

    private static int ToCopper(int amount, string unit)
    {
        return unit.ToUpperInvariant() switch
        {
            "PP" => amount * 1000,
            "GP" => amount * 100,
            "SP" => amount * 10,
            _ => amount
        };
    }

    private static ExtractedEquipmentItem ParseItem(string entry)
    {
        var quantity = 1;
        var quantityMatch = QuantityRegex.Match(entry);
        if (quantityMatch.Success && int.TryParse(quantityMatch.Groups["qty"].Value, out var qty))
        {
            quantity = qty;
            entry = quantityMatch.Groups["name"].Value.Trim();
        }

        string? note = null;
        var noteMatch = ItemNoteRegex.Match(entry);
        if (noteMatch.Success)
        {
            entry = noteMatch.Groups["name"].Value.Trim();
            note = noteMatch.Groups["note"].Value.Trim();
        }

        var key = NormalizeKey(entry);
        string? itemId = null;

        if (key == "arcane focus")
        {
            itemId = NormalizeKey(note ?? string.Empty) switch
            {
                "crystal" => "crystal",
                "orb" => "orb",
                "quarterstaff" or "staff" => "staff-also-a-quarterstaff",
                "rod" => "rod",
                "wand" => "wand",
                _ => "staff-also-a-quarterstaff"
            };
            note = null;
        }
        else if (key == "druidic focus")
        {
            itemId = NormalizeKey(note ?? string.Empty) switch
            {
                "quarterstaff" or "wooden staff" => "wooden-staff-also-a-quarterstaff",
                "sprig of mistletoe" => "sprig-of-mistletoe",
                "yew wand" => "yew-wand",
                _ => "wooden-staff-also-a-quarterstaff"
            };
            note = null;
        }
        else if (key == "musical instrument of your choice" || key == "musical instrument of choice")
        {
            itemId = "musical-instrument";
            note = "of your choice";
        }
        else if (key == "artisans tools or musical instrument chosen for the tool proficiency above")
        {
            itemId = "artisans-tools";
            note = "or Musical Instrument, chosen for the tool proficiency above";
        }
        else if (key == "parchment" && note != null)
        {
            var sheetsMatch = Regex.Match(note, @"^(?<count>\d+)\s+sheets?$", RegexOptions.IgnoreCase);
            if (sheetsMatch.Success)
            {
                quantity *= int.Parse(sheetsMatch.Groups["count"].Value);
                note = null;
            }

            itemId = "parchment";
        }
        else if (ItemAliases.TryGetValue(key, out var alias))
        {
            itemId = alias;
        }
        else
        {
            itemId = key.Replace(' ', '-');
        }

        return new ExtractedEquipmentItem(
            ItemId: itemId,
            Quantity: quantity,
            Note: string.IsNullOrWhiteSpace(note) ? null : note);
    }

    private static string NormalizeKey(string text)
    {
        var normalized = text
            .Trim()
            .ToLowerInvariant()
            .Replace('\u2019', '\'')
            .Replace('\u2018', '\'')
            .Replace("'", string.Empty)
            .Replace("\"", string.Empty);

        return Regex.Replace(normalized, @"\s+", " ");
    }
}

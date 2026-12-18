// <copyright file="ItemExtractor.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace SRDExtractor.Extractors;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using SRDExtractor.Models;
using SRDExtractor.Utils;

/// <summary>
/// Extracts equipment items from the SRD PDF (pages 89-105).
/// Weapons and armor tables are full-width (columns cross the page center),
/// while the gear table and tool/gear entries are laid out in two columns.
/// </summary>
public class ItemExtractor : BaseExtractor
{
    private const int WeaponTablePage = 91;
    private const int ArmorTablePage = 92;
    private const int ToolSectionStartPage = 93;
    private const int ToolSectionEndPage = 94;
    private const int GearTablePage = 95;
    private const int GearDetailStartPage = 96;
    private const int GearDetailEndPage = 99;

    private static readonly Regex WeaponRowRegex = new(
        @"^(?<name>.+?)\s+(?<dice>\d+d\d+|\d+)\s+(?<type>Bludgeoning|Piercing|Slashing)\b(?<rest>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex ArmorRowRegex = new(
        @"^(?<name>[A-Za-z][A-Za-z' \-]{2,40}?)\s+(?<ac>\+?\d+)\s+(?<rest>.+)$",
        RegexOptions.Compiled);

    private static readonly Regex WeightRegex = new(@"(?<w>\d+(?:/\d+)?)\s*lb\.?", RegexOptions.Compiled);

    private static readonly Regex CostRegex = new(@"(?<c>\d[\d,]*)\s*(?<unit>CP|SP|GP|PP)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RangeRegex = new(@"Range\s+(?<r>\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Known weapon properties and mastery properties, with optional parenthetical notes
    private static readonly Regex PropertyRegex = new(
        @"(?<prop>Finesse|Light|Loading|Reach|Heavy|Thrown|Versatile|Ammunition|Two-Handed|Slow|Nick|Push|Vex|Sap|Topple|Graze|Cleave)(?:\s*\((?<note>[^)]*)\))?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex StrengthRegex = new(@"Str\s+(?<s>\d+)", RegexOptions.Compiled);

    private static readonly Regex CostedEntryRegex = new(
        @"^(?<name>[A-Z][A-Za-z'\u2019\- ]{2,45}?)\s*\((?<cost>\d[\d,]*)\s*(?<unit>CP|SP|GP|PP)\)$",
        RegexOptions.Compiled);

    private static readonly Regex GearRowRegex = new(
        @"^(?<name>[A-Za-z][A-Za-z',\u2019\- ]{2,45}?)\s+(?:(?<weight>\d+(?:/\d+)?\s*lb\.?|—)\s+)?(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))$",
        RegexOptions.Compiled);

    /// <summary>
    /// Initializes a new instance of the <see cref="ItemExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document.</param>
    public ItemExtractor(PdfDocument document)
        : base(document)
    {
    }

    /// <summary>
    /// Extracts all equipment items from the SRD PDF.
    /// </summary>
    /// <returns>List of extracted items.</returns>
    public List<ExtractedItem> ExtractAll()
    {
        var items = new Dictionary<string, ExtractedItem>(StringComparer.Ordinal);

        foreach (var item in this.ExtractWeaponTable())
        {
            items[item.Id] = item;
        }

        foreach (var item in this.ExtractArmorTable())
        {
            items[item.Id] = item;
        }

        foreach (var item in this.ExtractToolEntries())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractGearTable())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractGearDetails())
        {
            MergeItem(items, item);
        }

        var list = items.Values.OrderBy(i => i.Name, StringComparer.Ordinal).ToList();

        // Fill synthesized descriptions for entries without detail text
        foreach (var item in list)
        {
            if (string.IsNullOrWhiteSpace(item.Description))
            {
                var fallback = item.Type switch
                {
                    "Tool" => $"Tool: {item.Name}.",
                    "Gear" => $"Adventuring gear: {item.Name}.",
                    _ => $"{item.Type}: {item.Name}."
                };
                items[item.Id] = item with { Description = fallback };
            }
        }

        list = items.Values.OrderBy(i => i.Name, StringComparer.Ordinal).ToList();
        Console.WriteLine($"Extracted {list.Count} items");
        return list;
    }

    private static void MergeItem(Dictionary<string, ExtractedItem> items, ExtractedItem item)
    {
        if (items.TryGetValue(item.Id, out var existing))
        {
            // Keep table data (weight/cost) but adopt a description from detail entries
            if (string.IsNullOrWhiteSpace(existing.Description) && !string.IsNullOrWhiteSpace(item.Description))
            {
                items[item.Id] = existing with { Description = item.Description };
            }
        }
        else
        {
            items[item.Id] = item;
        }
    }

    private List<ExtractedItem> ExtractWeaponTable()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetFullWidthLines(this.Document.GetPage(WeaponTablePage));

        string category = "Weapon";
        PendingWeapon? pending = null;

        foreach (var line in lines)
        {
            var text = line.Text.Trim();
            var match = WeaponRowRegex.Match(text);

            if (match.Success)
            {
                FlushWeapon(items, pending, category);

                var rest = match.Groups["rest"].Value;
                pending = new PendingWeapon
                {
                    Name = match.Groups["name"].Value.Trim(),
                    Dice = match.Groups["dice"].Value,
                    DamageType = match.Groups["type"].Value,
                    Rest = rest
                };
                continue;
            }

            if (text.EndsWith("Weapons", StringComparison.Ordinal) && !text.Contains("lb", StringComparison.Ordinal))
            {
                FlushWeapon(items, pending, category);
                category = text;
                continue;
            }

            // Wrapped property continuation (e.g., "Two-Handed")
            if (pending != null && text.Length > 0 && text.Length < 40 && !text.Contains("lb", StringComparison.Ordinal))
            {
                pending.Properties.Add(text);
            }
        }

        FlushWeapon(items, pending, category);
        return items;
    }

    private sealed class PendingWeapon
    {
        public string Name { get; set; } = string.Empty;

        public string Dice { get; set; } = string.Empty;

        public string DamageType { get; set; } = string.Empty;

        public string Rest { get; set; } = string.Empty;

        public List<string> Properties { get; } = new();
    }

    private static void FlushWeapon(List<ExtractedItem> items, PendingWeapon? pending, string category)
    {
        if (pending == null)
        {
            return;
        }

        var rest = pending.Rest;

        // Properties = text between damage type and weight column, tokenized
        // by the known property/mastery vocabulary (space- or comma-separated)
        var weightMatch = WeightRegex.Match(rest);
        var propsText = weightMatch.Success ? rest[..weightMatch.Index] : rest;

        var properties = new List<string>();
        foreach (Match propMatch in PropertyRegex.Matches(propsText))
        {
            var note = propMatch.Groups["note"].Success ? propMatch.Groups["note"].Value : null;
            var propName = char.ToUpper(propMatch.Groups["prop"].Value[0]) + propMatch.Groups["prop"].Value[1..].ToLowerInvariant();
            properties.Add(note != null ? $"{propName} ({note})" : propName);
        }
        properties.AddRange(pending.Properties.Select(p => char.ToUpper(p[0]) + p[1..]));

        ExtractedRange? range = null;
        var rangeMatch = RangeRegex.Match(propsText);
        if (rangeMatch.Success)
        {
            range = new ExtractedRange("Feet", int.Parse(rangeMatch.Groups["r"].Value));
        }

        var weight = weightMatch.Success ? ParseWeight(weightMatch.Groups["w"].Value) : 0;
        var value = ExtractCost(rest);

        items.Add(new ExtractedItem(
            Id: NormalizeId(pending.Name),
            Name: pending.Name,
            Description: $"{category}: {pending.Dice} {pending.DamageType} damage.",
            PageNumber: WeaponTablePage,
            Type: "Weapon",
            Weight: weight,
            Value: value,
            Rarity: "Common",
            RequiresAttunement: false,
            Properties: new ExtractedItemProperties(
                Damage: pending.Dice,
                DamageType: pending.DamageType.ToLowerInvariant(),
                WeaponProperties: properties.Count > 0 ? properties : null,
                Range: range,
                ArmorClass: null,
                ArmorType: null,
                StrengthRequirement: null,
                StealthDisadvantage: null,
                Spell: null,
                Charges: null,
                ConsumedOnUse: false)));
    }

    private List<ExtractedItem> ExtractArmorTable()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetFullWidthLines(this.Document.GetPage(ArmorTablePage));

        string category = "Armor";

        foreach (var line in lines)
        {
            var text = line.Text.Trim();

            if (text.StartsWith("Light Armor (", StringComparison.Ordinal))
            {
                category = "Light Armor";
                continue;
            }

            if (text.StartsWith("Medium Armor (", StringComparison.Ordinal))
            {
                category = "Medium Armor";
                continue;
            }

            if (text.StartsWith("Heavy Armor (", StringComparison.Ordinal))
            {
                category = "Heavy Armor";
                continue;
            }

            if (text.StartsWith("Shield (", StringComparison.Ordinal))
            {
                category = "Shield";
                continue;
            }

            var match = ArmorRowRegex.Match(text);
            if (!match.Success)
            {
                continue;
            }

            var rest = match.Groups["rest"].Value;

            // Real armor rows end with weight + cost; prose rows do not
            if (!rest.Contains("lb.", StringComparison.Ordinal) || !CostRegex.IsMatch(rest))
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            var acText = match.Groups["ac"].Value;
            var ac = int.Parse(acText.TrimStart('+'));

            var weightMatch = WeightRegex.Match(rest);
            var weight = weightMatch.Success ? ParseWeight(weightMatch.Groups["w"].Value) : 0;
            var value = ExtractCost(rest);

            var strMatch = StrengthRegex.Match(rest);
            var stealthDisadvantage = rest.Contains("Disadvantage", StringComparison.OrdinalIgnoreCase);

            var armorType = category switch
            {
                "Light Armor" => "Light",
                "Medium Armor" => "Medium",
                "Heavy Armor" => "Heavy",
                "Shield" => "Shield",
                _ => "Light"
            };

            var description = category == "Shield"
                ? $"Shield: +{acText.TrimStart('+')} AC bonus when wielded."
                : $"{category}: base Armor Class {acText}.";

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: description,
                PageNumber: ArmorTablePage,
                Type: "Armor",
                Weight: weight,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: new ExtractedItemProperties(
                    Damage: null,
                    DamageType: null,
                    WeaponProperties: null,
                    Range: null,
                    ArmorClass: ac,
                    ArmorType: armorType,
                    StrengthRequirement: strMatch.Success ? int.Parse(strMatch.Groups["s"].Value) : null,
                    StealthDisadvantage: stealthDisadvantage,
                    Spell: null,
                    Charges: null,
                    ConsumedOnUse: false)));
        }

        return items;
    }

    private List<ExtractedItem> ExtractToolEntries()
    {
        var items = new List<ExtractedItem>();

        for (int p = ToolSectionStartPage; p <= ToolSectionEndPage; p++)
        {
            var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p));
            foreach (var line in lines)
            {
                // Tool entries are rendered as header lines; the "(N unit)" suffix
                // requirement keeps page furniture out
                var match = CostedEntryRegex.Match(line.Text.Trim());
                if (!match.Success)
                {
                    continue;
                }

                var name = match.Groups["name"].Value.Trim();
                var value = ParseCostValue(match.Groups["cost"].Value, match.Groups["unit"].Value);

                items.Add(new ExtractedItem(
                    Id: NormalizeId(name),
                    Name: name,
                    Description: string.Empty,
                    PageNumber: p,
                    Type: "Tool",
                    Weight: 0,
                    Value: value,
                    Rarity: "Common",
                    RequiresAttunement: false,
                    Properties: null));
            }
        }

        return items;
    }

    private List<ExtractedItem> ExtractGearTable()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(GearTablePage));

        foreach (var line in lines)
        {
            if (line.IsHeaderLine)
            {
                continue;
            }

            var match = GearRowRegex.Match(line.Text.Trim());
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            if (name.Contains("Varies", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var weight = match.Groups["weight"].Success ? ParseWeight(Regex.Match(match.Groups["weight"].Value, @"[\d/]+").Value) : 0;
            var costMatch = CostRegex.Match(match.Groups["cost"].Value);
            var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: string.Empty,
                PageNumber: GearTablePage,
                Type: "Gear",
                Weight: weight,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null));
        }

        return items;
    }

    private List<ExtractedItem> ExtractGearDetails()
    {
        var items = new List<ExtractedItem>();

        for (int p = GearDetailStartPage; p <= GearDetailEndPage; p++)
        {
            var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p));

            for (int i = 0; i < lines.Count; i++)
            {
                // Detail entries are rendered as header lines; the "(N unit)" suffix
                // requirement keeps page furniture out
                var match = CostedEntryRegex.Match(lines[i].Text.Trim());
                if (!match.Success)
                {
                    continue;
                }

                var name = match.Groups["name"].Value.Trim();
                var value = ParseCostValue(match.Groups["cost"].Value, match.Groups["unit"].Value);

                // Collect up to 3 wrapped description lines
                var descLines = new List<string>();
                for (int j = i + 1; j < lines.Count && descLines.Count < 3; j++)
                {
                    if (lines[j].IsHeaderLine || CostedEntryRegex.IsMatch(lines[j].Text.Trim()))
                    {
                        break;
                    }

                    descLines.Add(lines[j].Text);
                }

                items.Add(new ExtractedItem(
                    Id: NormalizeId(name),
                    Name: name,
                    Description: PdfUtils.JoinLines(descLines),
                    PageNumber: p,
                    Type: "Gear",
                    Weight: 0,
                    Value: value,
                    Rarity: "Common",
                    RequiresAttunement: false,
                    Properties: null));
            }
        }

        return items;
    }

    private static int ParseWeight(string weightText)
    {
        // Fractions like "1/4" round down to whole pounds (0)
        if (weightText.Contains('/', StringComparison.Ordinal))
        {
            return 0;
        }

        return int.TryParse(weightText, out var w) ? w : 0;
    }

    private static int ExtractCost(string text)
    {
        var matches = CostRegex.Matches(text);
        if (matches.Count == 0)
        {
            return 0;
        }

        var last = matches[matches.Count - 1];
        return ParseCostValue(last.Groups["c"].Value, last.Groups["unit"].Value);
    }

    private static int ParseCostValue(string amount, string unit)
    {
        var value = int.Parse(amount.Replace(",", string.Empty));
        return unit.ToUpperInvariant() switch
        {
            "CP" => value,
            "SP" => value * 10,
            "GP" => value * 100,
            "PP" => value * 1000,
            _ => value
        };
    }
}
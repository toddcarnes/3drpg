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
    private const int AmmunitionPage = 96;
    private const int MagicItemsStartPage = 209;
    private const int MagicItemsEndPage = 253;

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
    /// Extracts all equipment and magic items from the SRD PDF.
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

        foreach (var item in this.ExtractAmmunition())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractMagicItems())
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
                    "AdventuringGear" => $"Adventuring gear: {item.Name}.",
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
        string? versatileDamage = null;
        string? ammunitionType = null;
        foreach (Match propMatch in PropertyRegex.Matches(propsText))
        {
            // The schema enum holds clean property names; the parenthetical notes
            // carry data that becomes structured fields instead: "Versatile (1d10)"
            // → versatileDamage, "Ammunition (Range 80/320; Bolt)" → range plus
            // ammunitionType, "Thrown (Range 20/60)" → normal/long range
            var prop = NormalizeWeaponProperty(propMatch.Groups["prop"].Value);
            properties.Add(prop);

            var note = propMatch.Groups["note"].Success ? propMatch.Groups["note"].Value : string.Empty;
            if (prop == "Versatile" && Regex.IsMatch(note, @"^\d+d\d+$"))
            {
                versatileDamage = note;
            }

            if (prop == "Ammunition")
            {
                var ammoMatch = Regex.Match(note, @";\s*(?<t>[A-Za-z]+)");
                if (ammoMatch.Success)
                {
                    ammunitionType = ammoMatch.Groups["t"].Value;
                }
            }
        }
        properties.AddRange(pending.Properties.Select(NormalizeWeaponProperty));
        properties = properties.Distinct(StringComparer.Ordinal).ToList();

        ExtractedRange? range = null;
        var rangeMatch = Regex.Match(propsText, @"Range\s+(?<n>\d+)\s*/\s*(?<l>\d+)");
        if (!rangeMatch.Success)
        {
            rangeMatch = RangeRegex.Match(propsText);
        }

        if (rangeMatch.Success)
        {
            var normalText = rangeMatch.Groups["n"].Success
                ? rangeMatch.Groups["n"].Value
                : rangeMatch.Groups["r"].Value;
            range = rangeMatch.Groups["l"].Success
                ? new ExtractedRange("Feet", int.Parse(normalText), int.Parse(rangeMatch.Groups["l"].Value))
                : new ExtractedRange("Feet", int.Parse(normalText));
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
                DamageType: pending.DamageType,
                WeaponProperties: properties.Count > 0 ? properties : null,
                Range: range,
                VersatileDamage: versatileDamage,
                AmmunitionType: ammunitionType,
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
            var isBonusAc = acText.StartsWith("+", StringComparison.Ordinal);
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

            var description = isBonusAc
                ? $"Shield: +{acText.TrimStart('+')} AC bonus when wielded."
                : $"{category}: base Armor Class {acText}.";

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: description,
                PageNumber: ArmorTablePage,
                Type: category == "Shield" ? "Shield" : "Armor",
                Weight: weight,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: new ExtractedItemProperties(
                    Damage: null,
                    DamageType: null,
                    WeaponProperties: null,
                    Range: null,
                    VersatileDamage: null,
                    AmmunitionType: null,
                    // Shields grant a bonus, not a base AC; the schema's armorClass
                    // range (10-20) applies to base armor only
                    ArmorClass: isBonusAc ? null : ac,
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
                Type: "AdventuringGear",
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
                    Type: "AdventuringGear",
                    Weight: 0,
                    Value: value,
                    Rarity: "Common",
                    RequiresAttunement: false,
                    Properties: null));
            }
        }

        return items;
    }

    private static string NormalizeWeaponProperty(string property)
    {
        // Schema uses unhyphenated camel case: "Two-Handed" → "TwoHanded"
        return property.Replace("-", string.Empty);
    }

    private List<ExtractedItem> ExtractAmmunition()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(AmmunitionPage));

        // Rows like "Arrows 20 Quiver 1 lb. 1 GP" or "Bullets, Firearm 10 Pouch 2 lb. 3 GP"
        var ammoRegex = new Regex(
            @"^(?<name>[A-Z][A-Za-z, ]{2,25}?)\s+(?<amount>\d+)\s+(?<storage>\w+)\s+(?<weight>\d+)[½¼¾]?\s*lb\.?\s+(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))$",
            RegexOptions.Compiled);

        foreach (var line in lines)
        {
            var match = ammoRegex.Match(line.Text.Trim());
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            var costMatch = CostRegex.Match(match.Groups["cost"].Value);
            var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;
            var weight = int.Parse(match.Groups["weight"].Value);

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: $"Ammunition: {name}. Sold in packs of {match.Groups["amount"].Value}; stored in a {match.Groups["storage"].Value.ToLowerInvariant()}.",
                PageNumber: AmmunitionPage,
                Type: "Ammunition",
                Weight: weight,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null));
        }

        return items;
    }

    // Magic item "Type, Rarity" line: "Wondrous Item, Rare (Requires Attunement)",
    // "Armor (Any Medium or Heavy, Except Hide Armor), Uncommon",
    // "Weapon (Any Ammunition), Uncommon (+1), Rare (+2), or Very Rare (+3)"
    private static readonly Regex MagicItemTypeRegex = new(
        @"^(?<type>Armor|Weapon|Ammunition|Potion|Ring|Rod|Staff|Wand|Scroll|Wondrous Item)\s*(?:\((?<cat>[^)]*)\))?\s*,\s*(?<rarity>Common|Uncommon|Rare|Very Rare|Legendary|Varies)\b(?<rest>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex RarityRegex = new(
        @"Common|Uncommon|Rare|Very Rare|Legendary",
        RegexOptions.IgnoreCase);

    private List<ExtractedItem> ExtractMagicItems()
    {
        // Magic item entries span pages; combine lines across the whole section
        var allLines = new List<PdfLine>();
        for (int p = MagicItemsStartPage; p <= MagicItemsEndPage && p <= this.Document.NumberOfPages; p++)
        {
            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        // Find item starts: a name line immediately followed by a "Type, Rarity" line
        var starts = new List<int>();
        for (int i = 0; i < allLines.Count - 1; i++)
        {
            if (MagicItemTypeRegex.IsMatch(allLines[i + 1].Text.Trim()) && IsValidMagicItemName(allLines[i].Text.Trim()))
            {
                starts.Add(i);
            }
        }

        var items = new List<ExtractedItem>();

        for (int s = 0; s < starts.Count; s++)
        {
            int start = starts[s];
            int end = (s + 1 < starts.Count) ? starts[s + 1] : allLines.Count;

            var item = this.ParseMagicItem(allLines, start, end);
            if (item != null)
            {
                items.Add(item);
            }
        }

        Console.WriteLine($"Extracted {items.Count} magic items");
        return items;
    }

    private static bool IsValidMagicItemName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length is < 3 or > 60)
        {
            return false;
        }

        // Reject sentences and body text
        if (name.EndsWith(".", StringComparison.Ordinal) || name.Contains(". ", StringComparison.Ordinal))
        {
            return false;
        }

        // Names start with a capital, a digit, or "+" (e.g., "+1 Weapon")
        return char.IsUpper(name[0]) || char.IsDigit(name[0]) || name[0] == '+';
    }

    private ExtractedItem? ParseMagicItem(List<PdfLine> lines, int start, int end)
    {
        var name = lines[start].Text.Trim();
        var typeLine = lines[start + 1].Text.Trim();
        var typeMatch = MagicItemTypeRegex.Match(typeLine);

        if (!typeMatch.Success)
        {
            return null;
        }

        var itemType = typeMatch.Groups["type"].Value switch
        {
            "Wondrous Item" => "WondrousItem",
            var t => t
        };

        // "Varies" is not a schema rarity; use the first rarity mentioned on the line
        var rarityText = typeMatch.Groups["rarity"].Value;
        if (rarityText == "Varies")
        {
            var firstRarity = RarityRegex.Match(typeLine);
            rarityText = firstRarity.Success ? firstRarity.Value : "Common";
        }

        var rarity = rarityText.Replace(" ", string.Empty);

        // Description: lines after the type line, capped to keep table junk bounded
        var descLines = lines.Skip(start + 2).Take(end - start - 2).Select(l => l.Text).Take(40).ToList();
        var description = PdfUtils.JoinLines(descLines);

        // Attunement may be noted on the type line or early in the description
        var attunementScope = typeLine + " " + string.Join(" ", descLines.Take(3));
        var requiresAttunement = attunementScope.Contains("requires attunement", StringComparison.OrdinalIgnoreCase);

        return new ExtractedItem(
            Id: NormalizeId(name),
            Name: name,
            Description: description,
            PageNumber: lines[start].PageNumber,
            Type: itemType,
            Weight: 0,
            Value: 0,
            Rarity: rarity,
            RequiresAttunement: requiresAttunement,
            Properties: null);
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
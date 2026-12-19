// <copyright file="ItemExtractor.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace SRDExtractor.Extractors;

using System;
using System.Collections.Generic;
using System.Globalization;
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
    private const int GearDetailStartPage = 94;   // first details sit on p94, after the "Adventuring Gear" header
    private const int GearDetailEndPage = 100;    // details run through p100 (p95 is the price table)
    private const int AmmunitionPage = 96;
    private const int MagicItemsStartPage = 209;
    private const int MagicItemsEndPage = 253;

    // Equipment reference tables outside the core gear sections
    private const int TrinketsPage1 = 26;         // trinkets 01-34 (single column)
    private const int TrinketsPage2 = 27;         // trinkets 35-72 + 73-00 (two columns)
    private const int CoinPage = 89;              // Coin Values table
    private const int FociStartPage = 96;         // Arcane/Druidic Focuses + Holy Symbols subtables
    private const int FociEndPage = 97;
    private const int MountsPage = 100;           // Mounts and Other Animals; Tack/Harness/Drawn Vehicles
    private const int LargeVehiclesPage = 101;    // Airborne and Waterborne Vehicles
    private const int LifestylePage = 101;        // Lifestyle expense tiers
    private const int FoodStartPage = 101;        // Food, Drink, and Lodging (spans onto p102)
    private const int FoodEndPage = 102;
    private const int ServicesPage = 102;         // Hirelings + Spellcasting Services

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

    // Gear price rows: "Abacus 1 GP", "Entertainer's Pack 58½ lb. 40 GP",
    // "Waterskin 5 lb. (full) 2 SP", "Spell Scroll (Cantrip) — 30 GP" (empty
    // weight cells render as an em dash)
    private static readonly Regex GearRowRegex = new(
        @"^(?<name>[A-Za-z][A-Za-z',\u2019\- ]{2,45}?(?:\s*\([^)]*\))?)\s+(?:(?<weight>\d+[½¼¾]?(?:/\d+)?\s*lb\.?|[-–—])\s*(?:\([^)]*\))?\s*)?(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))$",
        RegexOptions.Compiled);

    // "(Varies)"-costed entries (Gaming Set, Musical Instrument): real tools whose
    // price varies by variant, listed in their "Variants:" detail lines
    private static readonly Regex VariesCostedEntryRegex = new(
        @"^(?<name>[A-Z][A-Za-z'\u2019\- ]{2,45}?)\s*\(Varies\)$",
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

        // Equipment reference entities (mounts, vehicles, services, lifestyle,
        // food/drink/lodging, focus forms, tool variants, coins, trinkets)
        foreach (var item in this.ExtractMounts())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractDrawnVehiclesAndSaddles())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractLargeVehicles())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractServices())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractLifestyleTiers())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractFoodDrinkLodging())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractFoci())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractToolVariants())
        {
            MergeItem(items, item);
        }

        foreach (var item in ExtractReferenceCategoryItems())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractCoins())
        {
            MergeItem(items, item);
        }

        foreach (var item in this.ExtractTrinkets())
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

        // One continuous stream across the tool pages; collection stops at the
        // "Adventuring Gear" header (p94) where the gear-detail section begins —
        // its first entries (Acid, Alchemist's Fire) would otherwise be misfiled
        // as tools.
        var allLines = new List<PdfLine>();
        for (int p = ToolSectionStartPage; p <= ToolSectionEndPage && p <= this.Document.NumberOfPages; p++)
        {
            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        for (int i = 0; i < allLines.Count; i++)
        {
            var line = allLines[i];
            var text = line.Text.Trim();

            if (line.IsHeaderLine && text.Equals("Adventuring Gear", StringComparison.Ordinal))
            {
                break;
            }

            // Tool entries are rendered as header lines; the "(N unit)" suffix
            // requirement keeps page furniture out
            var match = CostedEntryRegex.Match(text);
            var isVaries = !match.Success && VariesCostedEntryRegex.IsMatch(text);
            if (!match.Success && !isVaries)
            {
                continue;
            }

            var name = (match.Success ? match.Groups["name"].Value : VariesCostedEntryRegex.Match(text).Groups["name"].Value).Trim();
            var value = match.Success
                ? ParseCostValue(match.Groups["cost"].Value, match.Groups["unit"].Value)
                : 0;

            // Collect the Ability/Utilize/Craft/Variants detail lines up to the
            // next entry, and pick up the item's weight
            var descLines = new List<string>();
            var weight = 0;
            for (int j = i + 1; j < allLines.Count; j++)
            {
                var nextText = allLines[j].Text.Trim();
                if (allLines[j].IsHeaderLine
                    || CostedEntryRegex.IsMatch(nextText)
                    || VariesCostedEntryRegex.IsMatch(nextText))
                {
                    break;
                }

                if (nextText.Length == 0)
                {
                    continue;
                }

                var weightMatch = Regex.Match(nextText, @"Weight:\s*(?<w>\d+(?:/\d+)?)\s*lb\.?");
                if (weightMatch.Success)
                {
                    weight = ParseWeight(weightMatch.Groups["w"].Value);
                }

                descLines.Add(nextText);
            }

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: PdfUtils.JoinLines(descLines),
                PageNumber: line.PageNumber,
                Type: "Tool",
                Weight: weight,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null));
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

        // Detail entries span pp94-100 (p94 counts only after the "Adventuring
        // Gear" header; p95 is the price table). One continuous stream keeps
        // entries whole across page and column breaks; descriptions run until
        // the next entry or section header.
        var allLines = new List<PdfLine>();
        for (int p = GearDetailStartPage; p <= GearDetailEndPage && p <= this.Document.NumberOfPages; p++)
        {
            if (p == GearTablePage)
            {
                continue;
            }

            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        var inGearSection = false;

        for (int i = 0; i < allLines.Count; i++)
        {
            var line = allLines[i];

            if (line.IsHeaderLine && line.Text.Trim().Equals("Adventuring Gear", StringComparison.Ordinal))
            {
                inGearSection = true;
                continue;
            }

            if (!inGearSection)
            {
                continue;
            }

            // Detail entries are rendered as header lines; the "(N unit)" suffix
            // requirement keeps page furniture out
            var match = CostedEntryRegex.Match(line.Text.Trim());
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            var value = ParseCostValue(match.Groups["cost"].Value, match.Groups["unit"].Value);

            // Collect wrapped description lines until the next entry or header
            var descLines = new List<string>();
            for (int j = i + 1; j < allLines.Count; j++)
            {
                if (allLines[j].IsHeaderLine || CostedEntryRegex.IsMatch(allLines[j].Text.Trim()))
                {
                    break;
                }

                descLines.Add(allLines[j].Text);
            }

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: PdfUtils.JoinLines(descLines),
                PageNumber: line.PageNumber,
                Type: "AdventuringGear",
                Weight: 0,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null));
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

    // Equipment reference tables (mounts, vehicles, services, lifestyle, food,
    // trinkets, foci, coins) — extracted from pp26-27 and pp89-102

    /// <summary>
    /// Mounts and Other Animals table (p100): "Camel 450 lb. 50 GP".
    /// </summary>
    private List<ExtractedItem> ExtractMounts()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(MountsPage));
        var rowRegex = new Regex(
            @"^(?<name>[A-Z][A-Za-z',\u2019\- ]{2,30}?)\s+(?<capacity>[\d,]+ lb\.)\s+(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))$",
            RegexOptions.Compiled);

        var inTable = false;
        foreach (var line in lines)
        {
            var text = line.Text.Trim();
            if (line.IsHeaderLine)
            {
                if (text.StartsWith("Mounts and Other Animals", StringComparison.Ordinal))
                {
                    inTable = true;
                }
                else if (inTable && !text.StartsWith("Item ", StringComparison.Ordinal))
                {
                    inTable = false;
                }

                continue;
            }

            if (!inTable)
            {
                continue;
            }

            var match = rowRegex.Match(text);
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            var capacity = match.Groups["capacity"].Value;
            var costMatch = CostRegex.Match(match.Groups["cost"].Value);
            var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: $"Carrying capacity: {capacity}.",
                PageNumber: MountsPage,
                Type: "Mount",
                Weight: 0,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: new ExtractedItemProperties(null, null, null, null, null, null, null, null, null, null, null, null, null, new Dictionary<string, object> { ["carryingCapacity"] = capacity })));
        }

        return items;
    }

    /// <summary>
    /// Tack, Harness, and Drawn Vehicles table (p100): drawn vehicles by weight
    /// and cost, the "Saddle" group (Exotic/Military/Riding), and the Feed and
    /// Stabling services.
    /// </summary>
    private List<ExtractedItem> ExtractDrawnVehiclesAndSaddles()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(MountsPage));
        var rowRegex = new Regex(
            @"^(?<name>[A-Z][A-Za-z',\u2019\- ]{2,30}?)\s+(?<weight>[\d,]+ lb\.|—)\s+(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))$",
            RegexOptions.Compiled);
        var saddleTypes = new HashSet<string>(StringComparer.Ordinal) { "Exotic", "Military", "Riding" };

        var inTable = false;
        foreach (var line in lines)
        {
            var text = line.Text.Trim();
            if (line.IsHeaderLine)
            {
                if (text.StartsWith("Tack, Harness", StringComparison.Ordinal))
                {
                    inTable = true;
                }
                else if (inTable && !text.StartsWith("Item ", StringComparison.Ordinal))
                {
                    inTable = false;
                }

                continue;
            }

            if (!inTable)
            {
                continue;
            }

            var match = rowRegex.Match(text);
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value.Trim();
            var weightText = match.Groups["weight"].Value;
            var weight = weightText.StartsWith("—", StringComparison.Ordinal) ? 0 : ParseWeight(Regex.Match(weightText, @"[\d,]+").Value.Replace(",", string.Empty));
            var costMatch = CostRegex.Match(match.Groups["cost"].Value);
            var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;

            string type;
            if (saddleTypes.Contains(name))
            {
                type = "Saddle";
                name += " Saddle";
            }
            else if (name.StartsWith("Feed", StringComparison.Ordinal) || name.StartsWith("Stabling", StringComparison.Ordinal))
            {
                type = "Service";
            }
            else
            {
                type = "Vehicle";
            }

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: string.Empty,
                PageNumber: MountsPage,
                Type: type,
                Weight: weight,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null));
        }

        return items;
    }

    /// <summary>
    /// Airborne and Waterborne Vehicles (p101): the table splits across prose —
    /// name/speed/crew/passengers/cargo rows and AC/HP/threshold/cost rows —
    /// zipped by order.
    /// </summary>
    private List<ExtractedItem> ExtractLargeVehicles()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(LargeVehiclesPage));
        var shipRegex = new Regex(
            @"^(?<name>Airship|Galley|Keelboat|Longship|Rowboat|Sailing Ship|Warship)\s+(?<speed>[\d½¼]+ mph)\s+(?<crew>\d+)\s+(?<passengers>\d+|—)\s+(?<cargo>[\d/½]+|—)$",
            RegexOptions.Compiled);
        var statsRegex = new Regex(
            @"^(?<ac>\d+)\s+(?<hp>\d+)\s+(?<threshold>\d+|—)\s+(?<cost>[\d,]+ GP)$",
            RegexOptions.Compiled);

        var ships = new List<Match>();
        var stats = new List<Match>();

        foreach (var line in lines)
        {
            var text = line.Text.Trim();
            var shipMatch = shipRegex.Match(text);
            if (shipMatch.Success)
            {
                ships.Add(shipMatch);
                continue;
            }

            var statsMatch = statsRegex.Match(text);
            if (statsMatch.Success && ships.Count > 0)
            {
                stats.Add(statsMatch);
            }
        }

        int count = Math.Min(ships.Count, stats.Count);
        for (int i = 0; i < count; i++)
        {
            var ship = ships[i];
            var stat = stats[i];
            var name = ship.Groups["name"].Value;
            var costMatch = CostRegex.Match(stat.Groups["cost"].Value);
            var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;

            var threshold = stat.Groups["threshold"].Value;
            var vehicleStats = new Dictionary<string, object>
            {
                ["speed"] = ship.Groups["speed"].Value,
                ["crew"] = int.Parse(ship.Groups["crew"].Value, CultureInfo.InvariantCulture),
                ["cargoTons"] = ship.Groups["cargo"].Value,
                ["ac"] = int.Parse(stat.Groups["ac"].Value, CultureInfo.InvariantCulture),
                ["hp"] = int.Parse(stat.Groups["hp"].Value, CultureInfo.InvariantCulture),
            };
            if (ship.Groups["passengers"].Value != "—")
            {
                vehicleStats["passengers"] = int.Parse(ship.Groups["passengers"].Value, CultureInfo.InvariantCulture);
            }

            if (threshold != "—")
            {
                vehicleStats["damageThreshold"] = int.Parse(threshold, CultureInfo.InvariantCulture);
            }

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: $"Speed {ship.Groups["speed"].Value}, crew {ship.Groups["crew"].Value}.",
                PageNumber: LargeVehiclesPage,
                Type: "Vehicle",
                Weight: 0,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: new ExtractedItemProperties(null, null, null, null, null, null, null, null, null, null, null, null, null, vehicleStats)));
        }

        return items;
    }

    /// <summary>
    /// Hirelings and Spellcasting Services tables (p102).
    /// </summary>
    private List<ExtractedItem> ExtractServices()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(ServicesPage));
        var hirelingRegex = new Regex(
            @"^(?<name>Skilled hireling|Untrained hireling|Messenger)\s+(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))\s+(?<rate>per day|per mile)$",
            RegexOptions.Compiled);
        var spellRegex = new Regex(
            @"^(?<level>\d+(?:[–-]\d+)?|Cantrip)\s+(?<availability>[A-Za-z,.\s]+?)\s+(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))$",
            RegexOptions.Compiled);

        foreach (var line in lines)
        {
            var text = line.Text.Trim();

            var hirelingMatch = hirelingRegex.Match(text);
            if (hirelingMatch.Success)
            {
                var name = hirelingMatch.Groups["name"].Value;
                var costMatch = CostRegex.Match(hirelingMatch.Groups["cost"].Value);
                var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;

                items.Add(new ExtractedItem(
                    Id: NormalizeId(name),
                    Name: name,
                    Description: $"Pay: {hirelingMatch.Groups["cost"].Value} ({hirelingMatch.Groups["rate"].Value}).",
                    PageNumber: ServicesPage,
                    Type: "Service",
                    Weight: 0,
                    Value: value,
                    Rarity: "Common",
                    RequiresAttunement: false,
                    Properties: null));
                continue;
            }

            var spellMatch = spellRegex.Match(text);
            if (spellMatch.Success)
            {
                var level = spellMatch.Groups["level"].Value;
                var availability = spellMatch.Groups["availability"].Value.Trim();
                var name = level.Equals("Cantrip", StringComparison.Ordinal)
                    ? "Spellcasting, Cantrip"
                    : $"Spellcasting, Level {level}";
                var costMatch = CostRegex.Match(spellMatch.Groups["cost"].Value);
                var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;

                items.Add(new ExtractedItem(
                    Id: NormalizeId(name),
                    Name: name,
                    Description: $"Availability: {availability}.",
                    PageNumber: ServicesPage,
                    Type: "Service",
                    Weight: 0,
                    Value: value,
                    Rarity: "Common",
                    RequiresAttunement: false,
                    Properties: null));
            }
        }

        return items;
    }

    /// <summary>
    /// Lifestyle expense tiers (p101): header lines "Wretched (Free)",
    /// "Squalid (1 SP per Day)" with descriptive prose beneath.
    /// </summary>
    private List<ExtractedItem> ExtractLifestyleTiers()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(LifestylePage));
        var tierNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Wretched", "Squalid", "Poor", "Modest", "Comfortable", "Wealthy", "Aristocratic"
        };
        var tierRegex = new Regex(@"^(?<name>\w+) \((?<cost>[^)]+)\)$");

        ExtractedItem? current = null;
        var body = new List<string>();

        void Flush()
        {
            if (current != null)
            {
                items.Add(current with { Description = PdfUtils.JoinLines(body) });
                current = null;
                body = new List<string>();
            }
        }

        foreach (var line in lines)
        {
            var text = line.Text.Trim();

            if (line.IsHeaderLine)
            {
                var match = tierRegex.Match(text);
                if (match.Success && tierNames.Contains(match.Groups["name"].Value))
                {
                    Flush();
                    var name = match.Groups["name"].Value;

                    current = new ExtractedItem(
                        Id: NormalizeId(name),
                        Name: name,
                        Description: string.Empty,
                        PageNumber: LifestylePage,
                        Type: "Lifestyle",
                        Weight: 0,
                        Value: ParseLifestyleCost(match.Groups["cost"].Value),
                        Rarity: "Common",
                        RequiresAttunement: false,
                        Properties: null);
                }
                else
                {
                    Flush();
                }

                continue;
            }

            if (current != null && text.Length > 0)
            {
                body.Add(text);
            }
        }

        Flush();
        return items;
    }

    private static int ParseLifestyleCost(string costText)
    {
        if (costText.Contains("Free", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var match = Regex.Match(costText, @"(?<amount>\d+)\s*(?<unit>CP|SP|GP|PP)");
        return match.Success ? ParseCostValue(match.Groups["amount"].Value, match.Groups["unit"].Value) : 0;
    }

    /// <summary>
    /// Food, Drink, and Lodging (pp101-102): a newspaper-style flow of two
    /// Item/Cost column pairs per page. Reading-order lines merge the pairs;
    /// splitting each line on its cost tokens recovers (segment0, segment1)
    /// pairs, and the flow order is pair0 then pair1 of each page. Subheaders
    /// ("Inn Stay per Day", "Meal", "Wine (bottle)") set the context for the
    /// tier rows that follow them in the flow.
    /// </summary>
    private List<ExtractedItem> ExtractFoodDrinkLodging()
    {
        var items = new List<ExtractedItem>();
        var pairRegex = new Regex(
            @"^(?<item1>.+?)\s+(?<cost1>\d[\d,]*\s*(?:CP|SP|GP|PP))(?:\s+(?<item2>.+?)(?:\s+(?<cost2>\d[\d,]*\s*(?:CP|SP|GP|PP)))?)?$");
        var subHeaders = new HashSet<string>(StringComparer.Ordinal) { "Inn Stay per Day", "Meal", "Wine (bottle)" };

        var entries = new List<(string Item, int Cost, int Page)>();

        foreach (var p in new[] { FoodStartPage, FoodEndPage })
        {
            if (p > this.Document.NumberOfPages)
            {
                continue;
            }

            var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p));
            var seg0 = new List<(string Item, int Cost)>();
            var seg1 = new List<(string Item, int Cost)>();
            var inTable = false;

            foreach (var line in lines)
            {
                var text = line.Text.Trim();

                if (line.IsHeaderLine)
                {
                    inTable = text.Equals("Item Cost Item Cost", StringComparison.Ordinal);
                    continue;
                }

                if (!inTable || text.Length == 0)
                {
                    continue;
                }

                var match = pairRegex.Match(text);
                if (match.Success)
                {
                    seg0.Add((match.Groups["item1"].Value.Trim(), ParseCostGroup(match.Groups["cost1"])));
                    if (match.Groups["item2"].Success)
                    {
                        var cost2 = match.Groups["cost2"].Success ? ParseCostGroup(match.Groups["cost2"]) : 0;
                        seg1.Add((match.Groups["item2"].Value.Trim(), cost2));
                    }

                    continue;
                }

                // Subheader row without costs ("Inn Stay per Day Meal")
                foreach (var sub in subHeaders)
                {
                    if (text.StartsWith(sub, StringComparison.Ordinal))
                    {
                        seg0.Add((sub, 0));
                        var remainder = text[sub.Length..].Trim();
                        if (remainder.Length > 0 && subHeaders.Contains(remainder))
                        {
                            seg1.Add((remainder, 0));
                        }

                        break;
                    }
                }
            }

            // Flow order: pair 0 (page top) then pair 1, per page
            foreach (var (item, cost) in seg0)
            {
                entries.Add((item, cost, p));
            }

            foreach (var (item, cost) in seg1)
            {
                entries.Add((item, cost, p));
            }
        }

        string context = string.Empty;
        foreach (var (item, cost, page) in entries)
        {
            if (subHeaders.Contains(item))
            {
                context = item;
                continue;
            }

            string name;
            string type;
            if (context.StartsWith("Inn Stay", StringComparison.Ordinal))
            {
                name = $"Inn Stay per Day, {item}";
                type = "Lodging";
            }
            else if (context.StartsWith("Meal", StringComparison.Ordinal))
            {
                name = $"Meal, {item}";
                type = "Food";
            }
            else if (context.StartsWith("Wine", StringComparison.Ordinal))
            {
                name = $"Wine (bottle), {item}";
                type = "Food";
            }
            else
            {
                name = item;
                type = "Food";
            }

            items.Add(new ExtractedItem(
                Id: NormalizeId(name),
                Name: name,
                Description: string.Empty,
                PageNumber: page,
                Type: type,
                Weight: 0,
                Value: cost,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null));
        }

        return items;
    }

    private static int ParseCostGroup(Capture group)
    {
        var match = CostRegex.Match(group.Value);
        return match.Success ? ParseCostValue(match.Groups["c"].Value, match.Groups["unit"].Value) : 0;
    }

    /// <summary>
    /// Focus form subtables (pp96-97): "Arcane Focuses" (Crystal, Orb, Rod,
    /// Staff, Wand), "Druidic Focuses" (Sprig of mistletoe, Wooden staff, Yew
    /// wand), and "Holy Symbols" (Amulet, Emblem, Reliquary). Rows carry a
    /// parenthetical use note and may have an em-dash weight.
    /// </summary>
    private List<ExtractedItem> ExtractFoci()
    {
        var items = new List<ExtractedItem>();
        var rowRegex = new Regex(
            @"^(?<name>[A-Z][A-Za-z',\u2019\- ]{2,40}?(?:\s*\([^)]*\))?)\s+(?<weight>[\d,]+ lb\.|—)\s+(?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))$",
            RegexOptions.Compiled);
        var subTables = new HashSet<string>(StringComparer.Ordinal) { "Arcane Focuses", "Druidic Focuses", "Holy Symbols" };

        foreach (var p in new[] { FociStartPage, FociEndPage })
        {
            if (p > this.Document.NumberOfPages)
            {
                continue;
            }

            var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p));
            var inTable = false;

            foreach (var line in lines)
            {
                var text = line.Text.Trim();

                if (line.IsHeaderLine)
                {
                    if (subTables.Contains(text))
                    {
                        inTable = true;
                    }
                    else if (inTable
                        && !text.StartsWith("Focus ", StringComparison.Ordinal)
                        && !text.StartsWith("Symbol ", StringComparison.Ordinal))
                    {
                        // Column headers ("Focus Weight Cost") keep the table open;
                        // any other section header closes it
                        inTable = false;
                    }

                    continue;
                }

                if (!inTable)
                {
                    continue;
                }

                var match = rowRegex.Match(text);
                if (!match.Success)
                {
                    continue;
                }

                var name = match.Groups["name"].Value.Trim();
                var weightText = match.Groups["weight"].Value;
                var weight = weightText.StartsWith("—", StringComparison.Ordinal)
                    ? 0
                    : ParseWeight(Regex.Match(weightText, @"[\d,]+").Value.Replace(",", string.Empty));
                var costMatch = CostRegex.Match(match.Groups["cost"].Value);
                var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;

                items.Add(new ExtractedItem(
                    Id: NormalizeId(name),
                    Name: name,
                    Description: string.Empty,
                    PageNumber: p,
                    Type: "Focus",
                    Weight: weight,
                    Value: value,
                    Rarity: "Common",
                    RequiresAttunement: false,
                    Properties: null));
            }
        }

        return items;
    }

    /// <summary>
    /// Tool variant lists (p94): "Variants: Bagpipes (30 GP, 6 lb.), drum
    /// (6 GP, 3 lb.), ..." — one entry per variant under the parent tool.
    /// </summary>
    private List<ExtractedItem> ExtractToolVariants()
    {
        var items = new List<ExtractedItem>();
        var variantRegex = new Regex(
            @"^(?<name>[^()]+?)\s*\((?<cost>\d[\d,]*\s*(?:CP|SP|GP|PP))(?:,\s*(?<weight>\d+)\s*lb\.)?\)$");

        foreach (var p in new[] { ToolSectionStartPage, ToolSectionEndPage })
        {
            if (p > this.Document.NumberOfPages)
            {
                continue;
            }

            var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p));

            for (int i = 0; i < lines.Count; i++)
            {
                var text = lines[i].Text.Trim();
                if (!text.StartsWith("Variants:", StringComparison.Ordinal))
                {
                    continue;
                }

                // Variants wrap over lines (sometimes with hyphenation); join
                // the block before splitting on "), "
                var body = new List<string> { text["Variants:".Length..].Trim() };
                for (int j = i + 1; j < lines.Count; j++)
                {
                    var nextText = lines[j].Text.Trim();
                    if (lines[j].IsHeaderLine
                        || nextText.Length == 0
                        || CostedEntryRegex.IsMatch(nextText)
                        || VariesCostedEntryRegex.IsMatch(nextText))
                    {
                        break;
                    }

                    body.Add(nextText);
                }

                var list = PdfUtils.JoinLines(body);
                foreach (var rawPart in list.Split(new[] { "), " }, StringSplitOptions.None))
                {
                    var part = rawPart.Trim();
                    if (!part.EndsWith(")", StringComparison.Ordinal))
                    {
                        part += ")";
                    }

                    var match = variantRegex.Match(part);
                    if (!match.Success)
                    {
                        continue;
                    }

                    var rawName = match.Groups["name"].Value.Trim();
                    var name = char.ToUpperInvariant(rawName[0]) + rawName[1..];
                    var costMatch = CostRegex.Match(match.Groups["cost"].Value);
                    var value = costMatch.Success ? ParseCostValue(costMatch.Groups["c"].Value, costMatch.Groups["unit"].Value) : 0;
                    var weight = match.Groups["weight"].Success ? int.Parse(match.Groups["weight"].Value, CultureInfo.InvariantCulture) : 0;

                    items.Add(new ExtractedItem(
                        Id: NormalizeId(name),
                        Name: name,
                        Description: string.Empty,
                        PageNumber: p,
                        Type: "Tool",
                        Weight: weight,
                        Value: value,
                        Rarity: "Common",
                        RequiresAttunement: false,
                        Properties: null));
                }
            }
        }

        return items;
    }

    /// <summary>
    /// Category reference entries referenced by starting equipment whose
    /// tables list varying costs/weights: Holy Symbol (p97), Artisan's Tools
    /// (p93), and Spellbook (p78).
    /// </summary>
    private static List<ExtractedItem> ExtractReferenceCategoryItems()
    {
        return new List<ExtractedItem>
        {
            new ExtractedItem(
                Id: "holy-symbol",
                Name: "Holy Symbol",
                Description: "A Holy Symbol takes one of the forms in the Holy Symbols table (Amulet, Emblem, or Reliquary) and is bejeweled or painted to channel divine magic. A Cleric or Paladin can use a Holy Symbol as a Spellcasting Focus. The table indicates whether a Holy Symbol needs to be held, worn, or borne on fabric (such as a tabard or banner) or a Shield.",
                PageNumber: 97,
                Type: "Focus",
                Weight: 0,
                Value: 0,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null),
            new ExtractedItem(
                Id: "artisans-tools",
                Name: "Artisan's Tools",
                Description: "Artisan's Tools are each focused on crafting items and pursuing a trade. Each of these tools requires a separate proficiency. The category includes Alchemist's Supplies, Brewer's Supplies, Calligrapher's Supplies, Carpenter's Tools, Cartographer's Tools, Cobbler's Tools, Cook's Utensils, Glassblower's Tools, Jeweler's Tools, Leatherworker's Tools, Mason's Tools, Painter's Supplies, Potter's Tools, Smith's Tools, Tinker's Tools, Weaver's Tools, and Woodcarver's Tools.",
                PageNumber: 93,
                Type: "Tool",
                Weight: 0,
                Value: 0,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null),
            new ExtractedItem(
                Id: "spellbook",
                Name: "Spellbook",
                Description: "A Spellbook is a Tiny object that weighs 3 pounds and contains 100 pages. A Wizard uses it to record spells; it can be read only by its owner or someone casting Identify. A Wizard can use a Spellbook as a Spellcasting Focus.",
                PageNumber: 78,
                Type: "AdventuringGear",
                Weight: 3,
                Value: 0,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null)
        };
    }

    /// <summary>
    /// Coin Values table (p89): denominations with their Gold-Piece-relative
    /// ratios; values normalize to copper pieces (GP = 100).
    /// </summary>
    private List<ExtractedItem> ExtractCoins()
    {
        var items = new List<ExtractedItem>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(CoinPage));
        var coinRegex = new Regex(
            @"^(?<name>Copper|Silver|Electrum|Gold|Platinum) Piece \((?<abbr>CP|SP|EP|GP|PP)\) (?<ratio>[\d/]+)$");

        foreach (var line in lines)
        {
            var match = coinRegex.Match(line.Text.Trim());
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups["name"].Value;
            var ratio = match.Groups["ratio"].Value;
            var parts = ratio.Split('/');
            double gpRatio = parts.Length == 2
                ? double.Parse(parts[0], CultureInfo.InvariantCulture) / double.Parse(parts[1], CultureInfo.InvariantCulture)
                : double.Parse(ratio, CultureInfo.InvariantCulture);
            var value = (int)Math.Round(gpRatio * 100);

            items.Add(new ExtractedItem(
                Id: NormalizeId($"{name}"),
                Name: $"{name} ({match.Groups["abbr"].Value})",
                Description: $"Worth {ratio} of a Gold Piece.",
                PageNumber: CoinPage,
                Type: "Currency",
                Weight: 0,
                Value: value,
                Rarity: "Common",
                RequiresAttunement: false,
                Properties: null));
        }

        return items;
    }

    /// <summary>
    /// Trinkets d100 table (pp26-27): p26 carries 01-34 in one column below the
    /// "1d100 Trinket" header; p27 carries 35-72 (left) and 73-00 (right) in
    /// two columns. Wrapped descriptions continue on following unnumbered rows.
    /// </summary>
    private List<ExtractedItem> ExtractTrinkets()
    {
        var items = new List<ExtractedItem>();

        // p26: line-based below the column header
        var p26Lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(TrinketsPage1));
        var started = false;
        ExtractedItem? current26 = null;
        var body26 = new List<string>();
        var trinketRegex = new Regex(@"^(?<num>\d{2})\s+(?<text>.+)$");

        void Flush26()
        {
            if (current26 != null)
            {
                items.Add(current26 with { Description = PdfUtils.JoinLines(body26) });
                current26 = null;
                body26 = new List<string>();
            }
        }

        foreach (var line in p26Lines)
        {
            var text = line.Text.Trim();

            if (!started)
            {
                if (line.IsHeaderLine && text.Contains("1d100", StringComparison.Ordinal))
                {
                    started = true;
                }

                continue;
            }

            if (line.IsHeaderLine)
            {
                break;
            }

            var match = trinketRegex.Match(text);
            if (match.Success)
            {
                Flush26();
                var num = match.Groups["num"].Value;
                current26 = new ExtractedItem(
                    Id: $"trinket-{num}",
                    Name: $"Trinket {num}",
                    Description: string.Empty,
                    PageNumber: TrinketsPage1,
                    Type: "Trinket",
                    Weight: 0,
                    Value: 0,
                    Rarity: "Common",
                    RequiresAttunement: false,
                    Properties: null);
                body26.Add(match.Groups["text"].Value);
                continue;
            }

            if (current26 != null && text.Length > 0)
            {
                body26.Add(text);
            }
        }

        Flush26();

        // p27: two columns split at page center
        var words = PdfUtils.GetWordInfos(this.Document.GetPage(TrinketsPage2))
            .Where(w => w.Top > 60)
            .ToList();
        var centerX = this.Document.GetPage(TrinketsPage2).Width / 2.0;

        foreach (var side in new[] { true, false })
        {
            var sideWords = words.Where(w => side == (w.CenterX < centerX)).ToList();
            var rows = PdfUtils.ClusterWordRows(sideWords);
            ExtractedItem? current = null;
            var body = new List<string>();

            void FlushSide()
            {
                if (current != null)
                {
                    items.Add(current with { Description = PdfUtils.JoinLines(body) });
                    current = null;
                    body = new List<string>();
                }
            }

            foreach (var row in rows)
            {
                var sorted = row.OrderBy(w => w.CenterX).ToList();
                var text = string.Join(" ", sorted.Select(w => w.Text));
                var match = trinketRegex.Match(text);
                if (match.Success)
                {
                    FlushSide();
                    var num = match.Groups["num"].Value;
                    current = new ExtractedItem(
                        Id: $"trinket-{num}",
                        Name: $"Trinket {num}",
                        Description: string.Empty,
                        PageNumber: TrinketsPage2,
                        Type: "Trinket",
                        Weight: 0,
                        Value: 0,
                        Rarity: "Common",
                        RequiresAttunement: false,
                        Properties: null);
                    body.Add(match.Groups["text"].Value);
                }
                else if (current != null && text.Length > 0)
                {
                    body.Add(text);
                }
            }

            FlushSide();
        }

        Console.WriteLine($"Extracted {items.Count} trinkets");
        return items;
    }

    // Magic item "Type, Rarity" line: "Wondrous Item, Rare (Requires Attunement)",
    // "Armor (Any Medium or Heavy, Except Hide Armor), Uncommon",
    // "Weapon (Any Ammunition), Uncommon (+1), Rare (+2), or Very Rare (+3)",
    // "Wondrous Item, Rarity Varies", "Wondrous Item, Artifact". The line may wrap
    // across up to three PDF lines (rarity on the next line, or a parenthetical
    // wrapping mid-list); ExtractMagicItems assembles it before matching.
    private static readonly Regex MagicItemTypeRegex = new(
        @"^(?<type>Armor|Weapon|Ammunition|Potion|Ring|Rod|Staff|Wand|Scroll|Wondrous Item)\s*(?:\((?<cat>[^)]*)\))?\s*,\s*(?:Rarity\s*:?\s*)?(?<rarity>Common|Uncommon|Rare|Very Rare|Legendary|Varies|Artifact)\b(?<rest>.*)$",
        RegexOptions.Compiled);

    private List<ExtractedItem> ExtractMagicItems()
    {
        // Magic item entries span pages; combine lines across the whole section
        var allLines = new List<PdfLine>();
        for (int p = MagicItemsStartPage; p <= MagicItemsEndPage && p <= this.Document.NumberOfPages; p++)
        {
            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        // Find item starts: a name line (possibly two header lines) immediately
        // followed by a "Type, Rarity" line, which may wrap across up to three
        // lines (rarity on the next line, or a parenthetical wrapping mid-list)
        var starts = new List<MagicItemStart>();
        for (int t = 1; t < allLines.Count; t++)
        {
            var typeText = allLines[t].Text.Trim();
            var bodyStart = t + 1;

            if (!MagicItemTypeRegex.IsMatch(typeText))
            {
                var matched = false;
                for (int k = t + 1; k < allLines.Count && k <= t + 2; k++)
                {
                    typeText += " " + allLines[k].Text.Trim();
                    bodyStart = k + 1;
                    if (MagicItemTypeRegex.IsMatch(typeText))
                    {
                        matched = true;
                        break;
                    }
                }

                if (!matched)
                {
                    continue;
                }
            }

            var nameLineIndex = t - 1;
            var name = allLines[nameLineIndex].Text.Trim();

            // Two-line names: the first half is also a header line and the second
            // half starts lowercase ("Amulet of Proof against Detection" +
            // "and Location")
            if (!IsValidMagicItemName(name) && nameLineIndex >= 1 && allLines[nameLineIndex - 1].IsHeaderLine)
            {
                var combined = allLines[nameLineIndex - 1].Text.Trim() + " " + name;
                if (IsValidMagicItemName(combined))
                {
                    name = combined;
                    nameLineIndex--;
                }
            }

            if (!IsValidMagicItemName(name))
            {
                continue;
            }

            starts.Add(new MagicItemStart(name, nameLineIndex, typeText, bodyStart));
        }

        var items = new List<ExtractedItem>();

        for (int s = 0; s < starts.Count; s++)
        {
            int end = (s + 1 < starts.Count) ? starts[s + 1].NameLineIndex : allLines.Count;
            var item = this.ParseMagicItem(allLines, starts[s], end);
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

    private ExtractedItem? ParseMagicItem(List<PdfLine> lines, MagicItemStart start, int end)
    {
        var typeMatch = MagicItemTypeRegex.Match(start.TypeText);
        if (!typeMatch.Success)
        {
            return null;
        }

        var itemType = typeMatch.Groups["type"].Value switch
        {
            "Wondrous Item" => "WondrousItem",
            var t => t
        };

        var rarity = typeMatch.Groups["rarity"].Value.Replace(" ", string.Empty);

        // Description: every line after the type line, up to the next entry
        var descLines = lines.Skip(start.BodyStart).Take(Math.Max(0, end - start.BodyStart)).Select(l => l.Text).ToList();
        var description = PdfUtils.JoinLines(descLines);

        // Attunement may be noted on the type line or early in the description
        var attunementScope = start.TypeText + " " + string.Join(" ", descLines.Take(3));
        var requiresAttunement = attunementScope.Contains("requires attunement", StringComparison.OrdinalIgnoreCase);

        return new ExtractedItem(
            Id: NormalizeId(start.Name),
            Name: start.Name,
            Description: description,
            PageNumber: lines[start.NameLineIndex].PageNumber,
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

/// <summary>
/// A located magic item entry: its (possibly two-line) name, the assembled
/// "Type, Rarity" line, and the index where its description begins.
/// </summary>
/// <param name="Name">Item name.</param>
/// <param name="NameLineIndex">Line index of the name.</param>
/// <param name="TypeText">Assembled "Type, Rarity" line text.</param>
/// <param name="BodyStart">Line index where the description begins.</param>
internal sealed record MagicItemStart(string Name, int NameLineIndex, string TypeText, int BodyStart);
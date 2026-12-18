// <copyright file="RaceExtractor.cs" company="toddcarnes">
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
/// Extracts species definitions from the SRD PDF (pages 83-87).
/// SRD 5.2.1 uses "species" instead of "races". Each species section starts with
/// a bold name line followed by "Creature Type: Humanoid", then Size/Speed lines
/// and trait entries ("Darkvision. You have..."). In 5.2.1 species grant no
/// ability score increases; those come from backgrounds and feats.
/// </summary>
public class RaceExtractor : BaseExtractor
{
    private const int SpeciesSectionStartPage = 83;
    private const int SpeciesSectionEndPage = 87;

    private static readonly string[] CoreSpecies =
    {
        "Dragonborn", "Dwarf", "Elf", "Gnome", "Goliath", "Halfling", "Human", "Orc", "Tiefling"
    };

    // Trait/feature entries: title-case words, optional parenthetical, then a period
    private static readonly Regex TraitEntryRegex = new(
        @"^(?<name>(?:[A-Z][A-Za-z'\u2019\-]*)(?:\s+[A-Z][A-Za-z'\u2019\-]*)*)\s*(?:\([^)]*\))?\.\s*(?<desc>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex SizeRegex = new(
        @"Size:\s*(Tiny|Small|Medium|Large|Huge|Gargantuan)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SpeedRegex = new(
        @"Speed:\s*(\d+)\s*feet",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Initializes a new instance of the <see cref="RaceExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document.</param>
    public RaceExtractor(PdfDocument document)
        : base(document)
    {
    }

    /// <summary>
    /// Extracts all core species from the SRD PDF.
    /// </summary>
    /// <returns>List of extracted species.</returns>
    public List<ExtractedRace> ExtractAll()
    {
        // Build a combined line list across the species pages (reading order per page)
        var allLines = new List<PdfLine>();
        for (int p = SpeciesSectionStartPage; p <= SpeciesSectionEndPage && p <= this.Document.NumberOfPages; p++)
        {
            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        var races = new List<ExtractedRace>();

        foreach (var speciesName in CoreSpecies)
        {
            var extracted = this.ExtractSpecies(speciesName, allLines);
            if (extracted != null)
            {
                races.Add(extracted);
                Console.WriteLine($"  Extracted: {speciesName}");
            }
            else
            {
                Console.WriteLine($"  Species not found: {speciesName}");
            }
        }

        return races;
    }

    private static string NormalizeName(string text)
    {
        return Regex.Replace(text.ToLowerInvariant(), @"[^a-z0-9]", string.Empty);
    }

    private ExtractedRace? ExtractSpecies(string speciesName, List<PdfLine> allLines)
    {
        var target = NormalizeName(speciesName);

        // Find the species section start: a header line matching the name whose
        // following line starts with "Creature Type" (rejects running-header duplicates)
        int? startIdx = null;
        for (int i = 0; i < allLines.Count - 1; i++)
        {
            if (!allLines[i].IsHeaderLine)
            {
                continue;
            }

            if (!NormalizeName(allLines[i].Text).Equals(target, StringComparison.Ordinal))
            {
                continue;
            }

            if (allLines[i + 1].Text.StartsWith("Creature Type", StringComparison.OrdinalIgnoreCase))
            {
                startIdx = i;
                break;
            }
        }

        if (startIdx == null)
        {
            return null;
        }

        // Section ends at the next species or Feats header
        var otherTargets = CoreSpecies
            .Where(s => !s.Equals(speciesName, StringComparison.Ordinal))
            .Select(NormalizeName)
            .Append(NormalizeName("Feats"))
            .ToHashSet();

        int endIdx = allLines.Count;
        for (int i = startIdx.Value + 1; i < allLines.Count; i++)
        {
            if (allLines[i].IsHeaderLine && otherTargets.Contains(NormalizeName(allLines[i].Text)))
            {
                endIdx = i;
                break;
            }
        }

        var section = allLines.GetRange(startIdx.Value, endIdx - startIdx.Value);
        var sectionText = string.Join("\n", section.Select(l => l.Text));

        var sizeMatch = SizeRegex.Match(sectionText);
        var speedMatch = SpeedRegex.Match(sectionText);

        var description = ExtractSpeciesDescription(section);
        var traits = ExtractSpeciesTraits(section, speciesName);
        var subraces = ExtractSubraces(speciesName, section, allLines);

        return new ExtractedRace(
            Id: NormalizeId(speciesName),
            Name: speciesName,
            Description: description,
            PageNumber: section[0].PageNumber,
            AbilityScoreIncreases: new Dictionary<string, int>(),
            Speed: speedMatch.Success ? int.Parse(speedMatch.Groups[1].Value) : 30,
            Size: sizeMatch.Success ? sizeMatch.Groups[1].Value : "Medium",
            Languages: new List<string>(),
            Traits: traits,
            Subraces: subraces);
    }

    private static string ExtractSpeciesDescription(List<PdfLine> section)
    {
        // The intro line: "As a Dragonborn, you have these special traits."
        var intro = section
            .Where(l => l.Text.StartsWith("As a ", StringComparison.Ordinal) || l.Text.StartsWith("As an ", StringComparison.Ordinal))
            .Select(l => l.Text)
            .ToList();

        if (intro.Count == 0)
        {
            return string.Empty;
        }

        return PdfUtils.JoinLines(intro);
    }

    private static List<ExtractedTrait> ExtractSpeciesTraits(List<PdfLine> section, string speciesName)
    {
        var traits = new List<ExtractedTrait>();
        ExtractedTrait? current = null;
        var lastTop = 0.0;
        var lastPage = 0;

        // Lineage options (e.g., "Forest Gnome." in the Gnome lineage prose) are
        // extracted as subraces, so skip them here to avoid duplication
        var lineageNames = SpeciesLineageNames.TryGetValue(speciesName, out var names)
            ? names
            : Array.Empty<string>();

        foreach (var line in section)
        {
            var text = line.Text.Trim();

            var match = TraitEntryRegex.Match(text);
            if (match.Success)
            {
                if (current != null)
                {
                    traits.Add(current);
                }

                var traitName = match.Groups["name"].Value.Trim();
                if (lineageNames.Any(n => n.Equals(traitName, StringComparison.Ordinal)))
                {
                    current = null;
                    continue;
                }

                current = new ExtractedTrait(
                    Id: NormalizeId(traitName),
                    Name: traitName,
                    Description: match.Groups["desc"].Value.Trim(),
                    Type: "Passive");
                lastTop = line.Top;
                lastPage = line.PageNumber;
                continue;
            }

            // Wrapped continuation lines: lowercase-start or comma-containing prose
            // lines that are visually adjacent (same page, directly below). The
            // adjacency guard prevents the next column's text from bleeding in;
            // uppercase table rows (no comma) are still excluded.
            if (current != null && text.Length > 0
                && (!char.IsUpper(text[0]) || text.Contains(',', StringComparison.Ordinal))
                && line.PageNumber == lastPage && lastTop - line.Top is > 0 and <= 16)
            {
                current = current with
                {
                    Description = PdfUtils.JoinLines(new[] { current.Description, text })
                };

                lastTop = line.Top;
            }
        }

        if (current != null)
        {
            traits.Add(current);
        }

        return traits;
    }

    // Lineage/subrace names per species in SRD 5.2.1. Species like Dwarf,
    // Halfling, Human, and Orc have no subraces in the 2024 revision.
    private static readonly Dictionary<string, string[]> SpeciesLineageNames = new(StringComparer.Ordinal)
    {
        ["Elf"] = new[] { "Drow", "High Elf", "Wood Elf" },
        ["Tiefling"] = new[] { "Abyssal", "Chthonic", "Infernal" },
        ["Gnome"] = new[] { "Forest Gnome", "Rock Gnome" }
    };

    private static readonly string[] DragonNames =
    {
        "Black", "Blue", "Brass", "Bronze", "Copper", "Gold", "Green", "Red", "Silver", "White"
    };

    private static readonly string[] DamageTypeNames =
    {
        "Acid", "Cold", "Fire", "Lightning", "Poison"
    };

    // Goliath giant ancestry entries: "Cloud's Jaunt (Cloud Giant). As a Bonus Action..."
    private static readonly Regex GiantAncestryRegex = new(
        @"^(?<benefit>[A-Za-z'\u2019\s]+?)\s*\((?<giant>[A-Z][a-z]+ Giant)\)\.\s*(?<desc>.*)$",
        RegexOptions.Compiled);

    private List<ExtractedSubrace> ExtractSubraces(string speciesName, List<PdfLine> section, List<PdfLine> allLines)
    {
        var subraces = new List<ExtractedSubrace>();

        switch (speciesName)
        {
            case "Dragonborn":
                subraces.AddRange(ExtractDraconicAncestries(section));
                break;
            case "Elf":
            case "Tiefling":
            case "Gnome":
                // Lineage tables can sit in an adjacent column outside the section's
                // line range (reading order is column-major), so scan all species pages
                subraces.AddRange(ExtractKnownLineages(speciesName, allLines));
                break;
            case "Goliath":
                subraces.AddRange(ExtractGiantAncestries(section));
                break;
        }

        return subraces;
    }

    /// <summary>
    /// Dragonborn: the Draconic Ancestors table lists dragon/damage-type pairs
    /// two per row ("Black Acid Gold Fire").
    /// </summary>
    private static List<ExtractedSubrace> ExtractDraconicAncestries(List<PdfLine> section)
    {
        var subraces = new List<ExtractedSubrace>();

        foreach (var line in section)
        {
            var tokens = line.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < tokens.Length; i++)
            {
                if (DragonNames.Contains(tokens[i], StringComparer.Ordinal)
                    && DamageTypeNames.Contains(tokens[i + 1], StringComparer.Ordinal))
                {
                    var dragon = tokens[i];
                    var damageType = tokens[i + 1];
                    subraces.Add(new ExtractedSubrace(
                        Id: $"dragonborn-{NormalizeName(dragon)}",
                        Name: dragon,
                        Description: $"Draconic ancestry of {dragon} dragons: {damageType} damage resistance and breath weapon.",
                        AbilityScoreIncreases: new Dictionary<string, int>(),
                        Traits: new List<ExtractedTrait>
                        {
                            new(
                                Id: $"draconic-ancestry-{NormalizeName(dragon)}",
                                Name: "Draconic Ancestry",
                                Description: $"{damageType} damage. Breath weapon deals {damageType} damage.",
                                Type: "Passive")
                        }));
                    i++; // skip the damage type token
                }
            }
        }

        return subraces;
    }

    /// <summary>
    /// Elf/Tiefling/Gnome: lineage tables and prose entries keyed by known names.
    /// Table rows look like "Drow The range of your Darkvision increases to 120 feet. Faerie Fire Darkness";
    /// prose entries look like "Forest Gnome. You know the Minor Illusion cantrip...".
    /// </summary>
    private static List<ExtractedSubrace> ExtractKnownLineages(string speciesName, List<PdfLine> section)
    {
        var subraces = new List<ExtractedSubrace>();
        if (!SpeciesLineageNames.TryGetValue(speciesName, out var lineageNames))
        {
            return subraces;
        }

        // Match longest names first so "High Elf" wins over "High"
        var ordered = lineageNames.OrderByDescending(n => n.Length).ToList();
        var found = new HashSet<string>(StringComparer.Ordinal);
        ExtractedSubrace? current = null;
        var lastTop = 0.0;
        var lastPage = 0;

        void Flush()
        {
            if (current != null)
            {
                subraces.Add(current);
                current = null;
            }
        }

        foreach (var line in section)
        {
            var text = line.Text.Trim();

            foreach (var lineageName in ordered)
            {
                if (found.Contains(lineageName) || !text.StartsWith(lineageName, StringComparison.Ordinal))
                {
                    continue;
                }

                var remainder = text[lineageName.Length..].TrimStart('.', ' ', '\t');

                // Skip references inside trait prose (e.g., "choose a lineage from the Elven Lineages table")
                if (string.IsNullOrWhiteSpace(remainder) || !char.IsUpper(remainder[0]))
                {
                    continue;
                }

                Flush();
                found.Add(lineageName);
                current = new ExtractedSubrace(
                    Id: $"{NormalizeName(speciesName)}-{NormalizeName(lineageName)}",
                    Name: lineageName,
                    Description: PdfUtils.NormalizeText(remainder),
                    AbilityScoreIncreases: new Dictionary<string, int>(),
                    Traits: new List<ExtractedTrait>());
                lastTop = line.Top;
                lastPage = line.PageNumber;
                break;
            }

            // Wrapped continuation lines: only when visually adjacent (same page,
            // directly below) so the next column's text cannot bleed in
            if (current != null && text.Length > 0
                && (!char.IsUpper(text[0]) || text.Contains(',', StringComparison.Ordinal))
                && line.PageNumber == lastPage && lastTop - line.Top is > 0 and <= 16)
            {
                current = current with
                {
                    Description = PdfUtils.JoinLines(new[] { current.Description, text })
                };

                lastTop = line.Top;
            }
            else if (current != null && text.StartsWith("Level ", StringComparison.Ordinal))
            {
                // Table column headers ("Level 3 Level 5") end the entry
                Flush();
            }
        }

        Flush();
        return subraces;
    }

    /// <summary>
    /// Goliath: giant ancestry benefits are prose entries naming the giant in parentheses.
    /// </summary>
    private static List<ExtractedSubrace> ExtractGiantAncestries(List<PdfLine> section)
    {
        var subraces = new List<ExtractedSubrace>();

        foreach (var line in section)
        {
            var match = GiantAncestryRegex.Match(line.Text.Trim());
            if (!match.Success)
            {
                continue;
            }

            var giant = match.Groups["giant"].Value;
            var benefit = match.Groups["benefit"].Value.Trim();
            var desc = match.Groups["desc"].Value.Trim();

            subraces.Add(new ExtractedSubrace(
                Id: $"goliath-{NormalizeName(giant)}",
                Name: giant,
                Description: $"{benefit}. {desc}".Trim(),
                AbilityScoreIncreases: new Dictionary<string, int>(),
                Traits: new List<ExtractedTrait>()));
        }

        return subraces;
    }
}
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
        var traits = ExtractSpeciesTraits(section);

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
            Subraces: new List<ExtractedSubrace>());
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

    private static List<ExtractedTrait> ExtractSpeciesTraits(List<PdfLine> section)
    {
        var traits = new List<ExtractedTrait>();
        ExtractedTrait? current = null;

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
                current = new ExtractedTrait(
                    Id: NormalizeId(traitName),
                    Name: traitName,
                    Description: match.Groups["desc"].Value.Trim(),
                    Type: "Passive");
                continue;
            }

            // Wrapped continuation lines start lowercase; table rows and headers
            // start uppercase and are skipped to avoid contamination
            if (current != null && text.Length > 0 && char.IsLower(text[0]))
            {
                current = current with
                {
                    Description = PdfUtils.JoinLines(new[] { current.Description, text })
                };
            }
        }

        if (current != null)
        {
            traits.Add(current);
        }

        return traits;
    }
}
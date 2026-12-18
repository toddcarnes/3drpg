// <copyright file="RaceExtractor.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace SRDExtractor.Extractors;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
        var subraces = ExtractSubraces(speciesName, section);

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
                // A run-in-pattern line while the current description ends
                // mid-sentence continues it — even when it carries description
                // text ("...made of the same energy as your" + "Breath Weapon.
                // Once you use this trait, ..." finishes Draconic Flight)
                var dy = current != null ? lastTop - line.Top : 0;
                if (current != null && EndsMidSentence(current.Description)
                    && line.PageNumber == lastPage && (dy is > 0 and <= 16 or < -16))
                {
                    current = current with
                    {
                        Description = PdfUtils.JoinLines(new[] { current.Description, text })
                    };

                    lastTop = line.Top;
                    continue;
                }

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

            // Section/table header lines end the current trait (so table rows like
            // "Black Acid Gold Fire" can never bleed into a trait description)
            if (line.IsHeaderLine)
            {
                current = null;
                continue;
            }

            // Wrapped continuation lines: any visually adjacent line joins, unless
            // it started a new trait above. Uppercase starts are valid continuations
            // ("Poison damage. You also have Advantage...") — the old uppercase ban
            // truncated traits at wrapped lines.
            if (current != null && text.Length > 0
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

    private List<ExtractedSubrace> ExtractSubraces(string speciesName, List<PdfLine> section)
    {
        switch (speciesName)
        {
            case "Dragonborn":
                return this.ExtractDraconicAncestorsTable();
            case "Elf":
            case "Tiefling":
                // "Elven Lineages" / "Fiendish Legacies" tables: word-level parse
                // (wrapped cells + Level 3/5 spell columns survive column splits)
                return this.ExtractLevelLineageTable(speciesName);
            case "Gnome":
            case "Goliath":
                // Prose lineage entries ("Forest Gnome. ...", "Cloud's Jaunt (Cloud Giant). ...")
                return ExtractProseLineages(speciesName, section);
            default:
                return new List<ExtractedSubrace>();
        }
    }

    /// <summary>
    /// Dragonborn: the Draconic Ancestors table lists dragon/damage-type pairs
    /// two per row ("Black Acid Gold Fire") in the left column of the page.
    /// </summary>
    private List<ExtractedSubrace> ExtractDraconicAncestorsTable()
    {
        var subraces = new List<ExtractedSubrace>();

        for (int p = SpeciesSectionStartPage; p <= SpeciesSectionEndPage && p <= this.Document.NumberOfPages; p++)
        {
            var words = PdfUtils.GetWordInfos(this.Document.GetPage(p))
                .Where(w => w.Top > 60)
                .ToList();
            var rows = PdfUtils.ClusterWordRows(words);

            // Header row: "Dragon Damage Type Dragon Damage Type"
            int headerIdx = -1;
            var colX = new double[4];
            for (int r = 0; r < rows.Count; r++)
            {
                var sorted = rows[r].OrderBy(w => w.CenterX).ToList();
                var dragons = sorted.Where(w => w.IsHeaderFont && w.Text.Equals("Dragon", StringComparison.Ordinal)).ToList();
                var damages = sorted.Where(w => w.IsHeaderFont && w.Text.StartsWith("Damage", StringComparison.Ordinal)).ToList();
                if (dragons.Count >= 2 && damages.Count >= 2)
                {
                    headerIdx = r;
                    colX[0] = dragons[0].CenterX;
                    colX[1] = damages[0].CenterX;
                    colX[2] = dragons[1].CenterX;
                    colX[3] = damages[1].CenterX;
                    break;
                }
            }

            if (headerIdx < 0)
            {
                continue;
            }

            for (int r = headerIdx + 1; r < rows.Count; r++)
            {
                if (rows[r].Any(w => w.IsHeaderFont))
                {
                    break; // a section header ends the table
                }

                if (subraces.Count >= DragonNames.Length)
                {
                    break; // all ten ancestries collected
                }

                // The table occupies the left columns only; same-row prose from the
                // adjacent column (x >= 313) is filtered out by the X bound
                var tableRow = rows[r].Where(w => w.CenterX < colX[3] + 50).ToList();
                if (tableRow.Count == 0)
                {
                    continue;
                }

                var dragon1 = NearestWord(tableRow, colX[0]);
                var damage1 = NearestWord(tableRow, colX[1]);
                var dragon2 = NearestWord(tableRow, colX[2]);
                var damage2 = NearestWord(tableRow, colX[3]);

                if (dragon1 != null && damage1 != null
                    && DragonNames.Contains(dragon1.Text, StringComparer.Ordinal)
                    && DamageTypeNames.Contains(damage1.Text, StringComparer.Ordinal))
                {
                    AddAncestry(subraces, dragon1.Text, damage1.Text);
                }

                if (dragon2 != null && damage2 != null
                    && DragonNames.Contains(dragon2.Text, StringComparer.Ordinal)
                    && DamageTypeNames.Contains(damage2.Text, StringComparer.Ordinal))
                {
                    AddAncestry(subraces, dragon2.Text, damage2.Text);
                }
            }
        }

        return subraces;
    }

    private static void AddAncestry(List<ExtractedSubrace> subraces, string dragon, string damage)
    {
        if (subraces.Any(s => s.Name.Equals(dragon, StringComparison.Ordinal)))
        {
            return;
        }

        subraces.Add(new ExtractedSubrace(
            Id: $"dragonborn-{NormalizeName(dragon)}",
            Name: dragon,
            Description:
                $"Draconic ancestry of {dragon} dragons. You have Resistance to {damage} damage, " +
                $"and your Breath Weapon deals {damage} damage.",
            AbilityScoreIncreases: new Dictionary<string, int>(),
            Traits: new List<ExtractedTrait>
            {
                new(
                    Id: $"draconic-ancestry-{NormalizeName(dragon)}",
                    Name: "Draconic Ancestry",
                    Description: $"{damage} damage resistance and breath weapon.",
                    Type: "Passive")
            }));
    }

    private static PdfWordInfo? NearestWord(List<PdfWordInfo> row, double x)
    {
        PdfWordInfo? best = null;
        var bestDistance = double.MaxValue;
        foreach (var word in row)
        {
            var distance = Math.Abs(word.CenterX - x);
            if (distance <= 15 && distance < bestDistance)
            {
                best = word;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>
    /// Elf/Tiefling: word-level parse of the "Elven Lineages" / "Fiendish Legacies"
    /// tables. The column header row gives the name column and the Level 1/3/5
    /// columns; each entry spans its name row plus wrapped continuation rows down
    /// to the next name row (or the first non-table row for the last entry). Cell
    /// text is assembled from words ordered top-to-bottom, left-to-right, with
    /// hyphenation repaired. The table zone ends where GillSans table words stop
    /// (prose uses Cambria; footers sit below y=60).
    /// </summary>
    private List<ExtractedSubrace> ExtractLevelLineageTable(string speciesName)
    {
        var subraces = new List<ExtractedSubrace>();
        var nameWord = speciesName == "Elf" ? "Lineage" : "Legacy";

        for (int p = SpeciesSectionStartPage; p <= SpeciesSectionEndPage && p <= this.Document.NumberOfPages; p++)
        {
            var words = PdfUtils.GetWordInfos(this.Document.GetPage(p))
                .Where(w => w.Top > 60)
                .ToList();
            var rows = PdfUtils.ClusterWordRows(words);

            // Find the column header row: name-column word + at least two "Level N" pairs
            int headerIdx = -1;
            var levelCols = new List<(int Level, double X)>();
            for (int r = 0; r < rows.Count; r++)
            {
                var sorted = rows[r].OrderBy(w => w.CenterX).ToList();
                var hasNameCol = sorted.Any(w => w.IsHeaderFont && w.Text.StartsWith(nameWord, StringComparison.Ordinal));
                if (!hasNameCol)
                {
                    continue;
                }

                var levels = new List<(int Level, double X)>();
                for (int i = 0; i < sorted.Count - 1; i++)
                {
                    if (sorted[i].IsHeaderFont && sorted[i].Text.Equals("Level", StringComparison.Ordinal)
                        && sorted[i + 1].IsHeaderFont && int.TryParse(sorted[i + 1].Text, out var lvl))
                    {
                        levels.Add((lvl, sorted[i].CenterX));
                    }
                }

                if (levels.Count >= 2)
                {
                    headerIdx = r;
                    levelCols = levels.OrderBy(c => c.X).ToList();
                    break;
                }
            }

            if (headerIdx < 0)
            {
                continue;
            }

            // Column zones: name (x < first boundary), then one zone per level column
            // (boundary = 12pt left of each Level header word; last zone runs to page edge)
            var bounds = levelCols.Select(c => c.X - 12).ToArray();

            // Table zone: the contiguous chain of table rows below the column header
            // (GillSans content words, rows within 20pt of each other). Prose below
            // the table uses Cambria and/or sits farther away, ending the chain.
            var tableRows = new List<int> { headerIdx };
            for (int r = headerIdx + 1; r < rows.Count; r++)
            {
                var prevTop = rows[r - 1].Max(w => w.Top);
                var rowTop = rows[r].Max(w => w.Top);
                if (!IsTableRow(rows[r]) || prevTop - rowTop > 20)
                {
                    break;
                }

                tableRows.Add(r);
            }

            // Name rows: table rows with a non-header word in the name zone
            var nameRows = tableRows
                .Skip(1)
                .Where(r => rows[r].Any(w => w.CenterX < bounds[0] && !w.IsHeaderFont))
                .ToList();

            if (nameRows.Count == 0)
            {
                continue;
            }

            for (int k = 0; k < nameRows.Count; k++)
            {
                int startR = nameRows[k];
                int endR = k + 1 < nameRows.Count
                    ? nameRows[k + 1] - 1
                    : tableRows[tableRows.Count - 1];

                var name = JoinCell(rows, startR, endR, w => w.CenterX < bounds[0] && !w.IsHeaderFont);
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var description = new StringBuilder(JoinCell(rows, startR, endR, w => w.CenterX >= bounds[0] && w.CenterX < bounds[1]));
                for (int c = 1; c < levelCols.Count; c++)
                {
                    var cell = JoinCell(rows, startR, endR, w => w.CenterX >= bounds[c] && (c == levelCols.Count - 1 || w.CenterX < bounds[c + 1]));
                    if (!string.IsNullOrWhiteSpace(cell))
                    {
                        description.Append($" At level {levelCols[c].Level}, you learn {cell}.");
                    }
                }

                subraces.Add(new ExtractedSubrace(
                    Id: $"{NormalizeName(speciesName)}-{NormalizeName(name)}",
                    Name: name,
                    Description: PdfUtils.NormalizeText(description.ToString()),
                    AbilityScoreIncreases: new Dictionary<string, int>(),
                    Traits: new List<ExtractedTrait>()));
            }
        }

        return subraces;
    }

    /// <summary>
    /// True when a row belongs to the lineage table (has GillSans content words;
    /// prose uses Cambria and section headers use the GillSans-SemiBold header font).
    /// </summary>
    private static bool IsTableRow(List<PdfWordInfo> row)
    {
        return row.Any(w => w.IsGillSans && !w.IsHeaderFont);
    }

    /// <summary>
    /// Assembles the cell text for one entry band: words matching the zone predicate,
    /// clustered into rows top-to-bottom and joined with hyphenation repair.
    /// </summary>
    private static string JoinCell(List<List<PdfWordInfo>> rows, int startR, int endR, Func<PdfWordInfo, bool> zone)
    {
        var cellWords = new List<PdfWordInfo>();
        for (int r = startR; r <= endR && r < rows.Count; r++)
        {
            cellWords.AddRange(rows[r].Where(zone));
        }

        if (cellWords.Count == 0)
        {
            return string.Empty;
        }

        var rowTexts = PdfUtils.ClusterWordRows(cellWords)
            .Select(row => string.Join(" ", row.OrderBy(w => w.CenterX).Select(w => w.Text)));

        return PdfUtils.JoinLines(rowTexts);
    }

    /// <summary>
    /// Locates the lineage table zones ("Elven Lineages" / "Fiendish Legacies") on the
    /// species pages: each zone is the Y band of the table (lowest row to column
    /// header). Prose extractors skip lines inside these zones so table fragments
    /// (which reading order places before the column's own prose) cannot bleed into
    /// entries.
    /// </summary>
    private List<(int Page, double MinTop, double MaxTop)> FindLineageTableZones()
    {
        var zones = new List<(int, double, double)>();

        foreach (var nameWord in new[] { "Lineage", "Legacy" })
        {
            for (int p = SpeciesSectionStartPage; p <= SpeciesSectionEndPage && p <= this.Document.NumberOfPages; p++)
            {
                var words = PdfUtils.GetWordInfos(this.Document.GetPage(p))
                    .Where(w => w.Top > 60)
                    .ToList();
                var rows = PdfUtils.ClusterWordRows(words);

                int headerIdx = -1;
                double headerTop = 0;
                for (int r = 0; r < rows.Count; r++)
                {
                    var sorted = rows[r].OrderBy(w => w.CenterX).ToList();
                    if (!sorted.Any(w => w.IsHeaderFont && w.Text.StartsWith(nameWord, StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    var levelCount = 0;
                    for (int i = 0; i < sorted.Count - 1; i++)
                    {
                        if (sorted[i].IsHeaderFont && sorted[i].Text.Equals("Level", StringComparison.Ordinal)
                            && sorted[i + 1].IsHeaderFont && int.TryParse(sorted[i + 1].Text, out _))
                        {
                            levelCount++;
                        }
                    }

                    if (levelCount >= 2)
                    {
                        headerIdx = r;
                        headerTop = rows[r].Max(w => w.Top);
                        break;
                    }
                }

                if (headerIdx < 0)
                {
                    continue;
                }

                // Walk the contiguous table chain to find its lowest row
                double lastTop = headerTop;
                for (int r = headerIdx + 1; r < rows.Count; r++)
                {
                    var prevTop = rows[r - 1].Max(w => w.Top);
                    var rowTop = rows[r].Max(w => w.Top);
                    if (!IsTableRow(rows[r]) || prevTop - rowTop > 20)
                    {
                        break;
                    }

                    lastTop = rowTop;
                }

                zones.Add((p, lastTop - 6, headerTop + 6));
            }
        }

        return zones;
    }

    /// <summary>
    /// Gnome/Goliath: prose lineage entries. An entry starts at a line beginning with
    /// a known lineage name ("Forest Gnome.") or a "(X Giant)" marker, and continues
    /// through visually adjacent lines (same page, ≤16pt below) until the next entry,
    /// a run-in trait header ("Large Form. ..."), or a section header. Unlike the old
    /// line filter, uppercase-starting continuations ("You also always have ...") are
    /// joined — only entry/trait/section boundaries stop an entry. Entries may cross
    /// the column break (the line Y jumps upward into the next column): lines inside
    /// lineage-table zones are skipped first so table fragments cannot bleed in.
    /// </summary>
    private List<ExtractedSubrace> ExtractProseLineages(string speciesName, List<PdfLine> section)
    {
        var subraces = new List<ExtractedSubrace>();
        var lineageNames = SpeciesLineageNames.TryGetValue(speciesName, out var names)
            ? names
            : Array.Empty<string>();

        var zones = this.FindLineageTableZones();
        var lines = section
            .Where(l => !zones.Any(z => z.Page == l.PageNumber && l.Top >= z.MinTop && l.Top <= z.MaxTop))
            .ToList();

        // Match longest names first so "High Elf" wins over "High"
        var ordered = lineageNames.OrderByDescending(n => n.Length).ToList();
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

        foreach (var line in lines)
        {
            var text = line.Text.Trim();

            // Entry start: known lineage name, or a giant ancestry marker
            string? entryName = null;
            string remainder = text;

            foreach (var lineageName in ordered)
            {
                if ((text.StartsWith(lineageName + ".", StringComparison.Ordinal)
                        || text.StartsWith(lineageName + " ", StringComparison.Ordinal))
                    && text.Length > lineageName.Length)
                {
                    entryName = lineageName;
                    remainder = text[lineageName.Length..].TrimStart('.', ' ', '\t');
                    break;
                }
            }

            if (entryName == null && speciesName == "Goliath")
            {
                var giantMatch = GiantAncestryRegex.Match(text);
                if (giantMatch.Success)
                {
                    entryName = giantMatch.Groups["giant"].Value;
                    remainder = text;
                }
            }

            if (entryName != null)
            {
                Flush();
                current = new ExtractedSubrace(
                    Id: $"{NormalizeName(speciesName)}-{NormalizeName(entryName)}",
                    Name: entryName,
                    Description: PdfUtils.NormalizeText(remainder),
                    AbilityScoreIncreases: new Dictionary<string, int>(),
                    Traits: new List<ExtractedTrait>());
                lastTop = line.Top;
                lastPage = line.PageNumber;
                continue;
            }

            // Wrapped continuation: same page, either directly below (descending) or
            // jumped up into the next column (ascending), and not a boundary line.
            // A bare "Name." fragment finishing the current entry mid-sentence
            // ("...equal to your Proficiency" + "Bonus.") still joins.
            var dy = lastTop - line.Top;
            if (current != null && text.Length > 0
                && line.PageNumber == lastPage
                && (dy is > 0 and <= 16 or < -16)
                && !line.IsHeaderLine
                && (!TraitEntryRegex.IsMatch(text) || IsRunInFragment(text, current.Description)))
            {
                current = current with
                {
                    Description = PdfUtils.JoinLines(new[] { current.Description, text })
                };

                lastTop = line.Top;
            }
        }

        Flush();
        return subraces;
    }

    /// <summary>
    /// True when a line matches the run-in entry pattern but continues the
    /// previous entry's sentence (its description ends mid-sentence), so it
    /// belongs to the current entry rather than starting a new one.
    /// </summary>
    private static bool IsRunInFragment(string text, string? currentDescription)
    {
        return TraitEntryRegex.IsMatch(text) && EndsMidSentence(currentDescription);
    }

    /// <summary>
    /// True when text ends mid-sentence (letter, digit, or hyphen instead of
    /// terminal punctuation), meaning a following entry-like line continues it.
    /// </summary>
    private static bool EndsMidSentence(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var last = text[text.Length - 1];
        return char.IsLetterOrDigit(last) || last == '-';
    }
}
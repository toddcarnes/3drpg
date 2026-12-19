// <copyright file="SpeciesExtractor.cs" company="toddcarnes">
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
public class SpeciesExtractor : BaseExtractor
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
    /// Initializes a new instance of the <see cref="SpeciesExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document.</param>
    public SpeciesExtractor(PdfDocument document)
        : base(document)
    {
    }

    /// <summary>
    /// Extracts all core species from the SRD PDF.
    /// </summary>
    /// <returns>List of extracted species.</returns>
    public List<ExtractedSpecies> ExtractAll()
    {
        // Build a combined line list across the species pages (reading order per page)
        var allLines = new List<PdfLine>();
        for (int p = SpeciesSectionStartPage; p <= SpeciesSectionEndPage && p <= this.Document.NumberOfPages; p++)
        {
            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        var species = new List<ExtractedSpecies>();

        foreach (var speciesName in CoreSpecies)
        {
            var extracted = this.ExtractSpecies(speciesName, allLines);
            if (extracted != null)
            {
                species.Add(extracted);
                Console.WriteLine($"  Extracted: {speciesName}");
            }
            else
            {
                Console.WriteLine($"  Species not found: {speciesName}");
            }
        }

        return species;
    }

    private static string NormalizeName(string text)
    {
        return Regex.Replace(text.ToLowerInvariant(), @"[^a-z0-9]", string.Empty);
    }

    private ExtractedSpecies? ExtractSpecies(string speciesName, List<PdfLine> allLines)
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
        var traits = this.ExtractSpeciesTraits(section, speciesName);
        var lineages = this.ExtractLineages(speciesName, section);

        return new ExtractedSpecies(
            Id: NormalizeId(speciesName),
            Name: speciesName,
            Description: description,
            PageNumber: section[0].PageNumber,
            AbilityScoreIncreases: new Dictionary<string, int>(),
            Speed: speedMatch.Success ? int.Parse(speedMatch.Groups[1].Value) : 30,
            Size: sizeMatch.Success ? sizeMatch.Groups[1].Value : "Medium",
            Languages: new List<string>(),
            Traits: traits,
            Lineages: lineages);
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

    private List<ExtractedTrait> ExtractSpeciesTraits(List<PdfLine> section, string speciesName)
    {
        var traits = new List<ExtractedTrait>();
        var lineageNames = SpeciesLineageNames.TryGetValue(speciesName, out var names)
            ? names
            : Array.Empty<string>();

        ExtractedTrait? current = null;
        var skippingLineageOption = false;

        void Flush()
        {
            if (current != null)
            {
                traits.Add(current);
                current = null;
            }
        }

        foreach (var line in section)
        {
            var text = line.Text.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            // Table rows are extracted separately (as lineages); never let them
            // bleed into a species trait description. Table lines use the GillSans
            // font while prose uses Cambria.
            if (line.IsTableLine)
            {
                continue;
            }

            // Nested headers inside a species section ("Elven Lineages",
            // "Level 3 Level 5", "Fiendish Legacies") are table furniture, not
            // species boundaries: skip them without ending the current trait.
            if (line.IsHeaderLine)
            {
                continue;
            }

            // Trait entries are bold-italic run-in headings. Requiring the line to
            // start with a bold word prevents wrapped sentences that happen to
            // begin with a capitalized word and a period (for example "Bonus." or
            // "Breath Weapon.") from starting a spurious trait.
            var match = line.StartsWithBold ? TraitEntryRegex.Match(text) : Match.Empty;
            if (match.Success)
            {
                var traitName = match.Groups["name"].Value.Trim();

                // Lineage options (Gnome Forest/Rock, Goliath giant benefits) are
                // extracted as lineage traits, not species traits.
                if (IsLineageOptionStart(speciesName, text, traitName, lineageNames))
                {
                    Flush();
                    skippingLineageOption = true;
                    continue;
                }

                Flush();
                skippingLineageOption = false;
                current = new ExtractedTrait(
                    Id: NormalizeId(traitName),
                    Name: traitName,
                    Description: match.Groups["desc"].Value.Trim(),
                    Type: "Passive");
                continue;
            }

            if (skippingLineageOption)
            {
                continue;
            }

            if (current != null)
            {
                current = current with
                {
                    Description = PdfUtils.JoinLines(new[] { current.Description, text })
                };
            }
        }

        Flush();
        return traits;
    }

    private static bool IsLineageOptionStart(
        string speciesName,
        string text,
        string traitName,
        string[] lineageNames)
    {
        if (lineageNames.Any(n =>
            traitName.Equals(n, StringComparison.Ordinal)
            || traitName.StartsWith(n + " ", StringComparison.Ordinal)))
        {
            return true;
        }

        return speciesName.Equals("Goliath", StringComparison.Ordinal)
            && GiantAncestryRegex.IsMatch(text);
    }

    // Lineage names per species in SRD 5.2.1. Species like Dwarf,
    // Halfling, Human, and Orc have no lineages in the 2024 revision.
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

    private List<ExtractedLineage> ExtractLineages(string speciesName, List<PdfLine> section)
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
                return new List<ExtractedLineage>();
        }
    }

    /// <summary>
    /// Dragonborn: the Draconic Ancestors table lists dragon/damage-type pairs
    /// two per row ("Black Acid Gold Fire") in the left column of the page.
    /// </summary>
    private List<ExtractedLineage> ExtractDraconicAncestorsTable()
    {
        var lineages = new List<ExtractedLineage>();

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

                if (lineages.Count >= DragonNames.Length)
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
                    AddAncestry(lineages, dragon1.Text, damage1.Text);
                }

                if (dragon2 != null && damage2 != null
                    && DragonNames.Contains(dragon2.Text, StringComparer.Ordinal)
                    && DamageTypeNames.Contains(damage2.Text, StringComparer.Ordinal))
                {
                    AddAncestry(lineages, dragon2.Text, damage2.Text);
                }
            }
        }

        return lineages;
    }

    private static void AddAncestry(List<ExtractedLineage> lineages, string dragon, string damage)
    {
        if (lineages.Any(s => s.Name.Equals(dragon, StringComparison.Ordinal)))
        {
            return;
        }

        lineages.Add(new ExtractedLineage(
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
    private List<ExtractedLineage> ExtractLevelLineageTable(string speciesName)
    {
        var lineages = new List<ExtractedLineage>();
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

                var lineageId = $"{NormalizeName(speciesName)}-{NormalizeName(name)}";
                var lineageDescription = PdfUtils.NormalizeText(description.ToString());
                lineages.Add(new ExtractedLineage(
                    Id: lineageId,
                    Name: name,
                    Description: lineageDescription,
                    AbilityScoreIncreases: new Dictionary<string, int>(),
                    Traits: BuildSpellLineageTraits(lineageId, lineageDescription)));
            }
        }

        return lineages;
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
    private List<ExtractedLineage> ExtractProseLineages(string speciesName, List<PdfLine> section)
    {
        var lineages = new List<ExtractedLineage>();
        var lineageNames = SpeciesLineageNames.TryGetValue(speciesName, out var names)
            ? names
            : Array.Empty<string>();

        var zones = this.FindLineageTableZones();
        var lines = section
            .Where(l => !zones.Any(z => z.Page == l.PageNumber && l.Top >= z.MinTop && l.Top <= z.MaxTop))
            .ToList();

        // Match longest names first so "High Elf" wins over "High"
        var ordered = lineageNames.OrderByDescending(n => n.Length).ToList();
        ExtractedLineage? current = null;
        var lastTop = 0.0;
        var lastPage = 0;

        void Flush()
        {
            if (current != null)
            {
                lineages.Add(current with
                {
                    Traits = speciesName == "Goliath"
                        ? BuildGiantAncestryTraits(current.Id, current.Description)
                        : BuildSpellLineageTraits(current.Id, current.Description)
                });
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
                current = new ExtractedLineage(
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
        return lineages;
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

    /// <summary>
    /// Builds structured traits for spell-granting lineages (Elf, Gnome, Tiefling)
    /// from their extracted mechanics prose: passive boosts/resistances, cantrips,
    /// level 3/5 spells, and the Rock Gnome clockwork device.
    /// </summary>
    private static List<ExtractedTrait> BuildSpellLineageTraits(string lineageId, string description)
    {
        var traits = new List<ExtractedTrait>();

        foreach (var sentence in SplitSentences(description))
        {
            if (Regex.IsMatch(sentence, @"^The range of your Darkvision increases to \d+ feet\.$"))
            {
                AddLineageTrait(traits, lineageId, "Darkvision", sentence, "Passive");
                continue;
            }

            if (Regex.IsMatch(sentence, @"^Your Speed increases to \d+ feet\.$"))
            {
                AddLineageTrait(traits, lineageId, "Speed", sentence, "Passive");
                continue;
            }

            var resistMatch = Regex.Match(sentence, @"^You have Resistance to (?<damage>[A-Z][a-z]+) damage\.$");
            if (resistMatch.Success)
            {
                AddLineageTrait(
                    traits,
                    lineageId,
                    $"{resistMatch.Groups["damage"].Value} Resistance",
                    sentence,
                    "Passive");
                continue;
            }

            var preparedMatch = Regex.Match(sentence, @"have the (?<spell>.+?) spell prepared", RegexOptions.IgnoreCase);
            if (preparedMatch.Success)
            {
                AddLineageTrait(traits, lineageId, preparedMatch.Groups["spell"].Value.Trim(), sentence, "SpellLike");
                continue;
            }

            var cantripsMatch = Regex.Match(sentence, @"^You (?:also )?know the (?<names>.+?) cantrips\.$");
            if (cantripsMatch.Success)
            {
                foreach (var cantripName in cantripsMatch.Groups["names"].Value.Split(
                    " and ",
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    AddLineageTrait(
                        traits,
                        lineageId,
                        cantripName,
                        $"You know the {cantripName} cantrip.",
                        "SpellLike");
                }

                continue;
            }

            var cantripMatch = Regex.Match(sentence, @"^You (?:also )?know the (?<name>.+?) cantrip\.$");
            if (cantripMatch.Success)
            {
                AddLineageTrait(traits, lineageId, cantripMatch.Groups["name"].Value.Trim(), sentence, "SpellLike");
                continue;
            }

            var levelSpellMatch = Regex.Match(sentence, @"^At level \d+, you learn (?<name>.+?)\.$");
            if (levelSpellMatch.Success)
            {
                AddLineageTrait(traits, lineageId, levelSpellMatch.Groups["name"].Value.Trim(), sentence, "SpellLike");
                continue;
            }

            if (sentence.StartsWith("In addition, you can spend 10 minutes casting Prestidigitation", StringComparison.Ordinal))
            {
                AddLineageTrait(traits, lineageId, "Clockwork Device", sentence, "Active");
                continue;
            }

            // Remaining sentences extend the trait they describe (e.g. High Elf
            // cantrip replacement, Speak with Animals casting rules, clockwork device)
            if (traits.Count > 0)
            {
                var last = traits[traits.Count - 1];
                traits[traits.Count - 1] = last with
                {
                    Description = PdfUtils.JoinLines(new[] { last.Description, sentence })
                };
            }
        }

        return traits;
    }

    /// <summary>
    /// Builds the single structured trait for a Goliath giant-ancestry benefit
    /// ("Cloud's Jaunt (Cloud Giant). As a Bonus Action, ...").
    /// </summary>
    private static List<ExtractedTrait> BuildGiantAncestryTraits(string lineageId, string description)
    {
        var traits = new List<ExtractedTrait>();
        var match = Regex.Match(
            description,
            @"^(?<benefit>.+?)\s*\((?<giant>[^)]+)\)\.\s*(?<desc>.+)$");
        if (match.Success)
        {
            AddLineageTrait(
                traits,
                lineageId,
                match.Groups["benefit"].Value.Trim(),
                match.Groups["desc"].Value.Trim(),
                "Active");
        }

        return traits;
    }

    private static void AddLineageTrait(
        List<ExtractedTrait> traits,
        string lineageId,
        string name,
        string description,
        string type)
    {
        traits.Add(new ExtractedTrait(
            Id: $"{lineageId}-{NormalizeId(name)}",
            Name: name,
            Description: description,
            Type: type));
    }

    private static List<string> SplitSentences(string text)
    {
        return Regex.Split(PdfUtils.NormalizeText(text), @"(?<=[.!?])\s+(?=[A-Z\u201c""])")
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }
}
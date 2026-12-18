// <copyright file="SpellExtractor.cs" company="toddcarnes">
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
/// Extracts spell definitions from the SRD PDF (pages 107-252).
/// Uses line-based parsing: a spell consists of a GillSans bold name line,
/// followed by a "Level N School (Classes)" or "School Cantrip (Classes)" line,
/// followed by body lines with labeled fields.
/// </summary>
public class SpellExtractor : BaseExtractor
{
    private const string Schools = "Abjuration|Conjuration|Divination|Enchantment|Evocation|Illusion|Necromancy|Transmutation";

    // The class list may wrap to the next line for long lists ("Level 4 Abjuration
    // (Cleric, Paladin, Sorcerer, Warlock," + "Wizard)"), so the closing parenthesis
    // is optional here; ParseSpell reassembles the wrapped list
    private static readonly Regex LeveledHeaderRegex = new(
        $@"^Level\s+(?<level>\d+)\s+(?<school>{Schools})(?:\s*\((?<classes>[^)]*)\)?)?$",
        RegexOptions.Compiled);

    private static readonly Regex CantripHeaderRegex = new(
        $@"^(?<school>{Schools})\s+Cantrip(?:\s*\((?<classes>[^)]*)\)?)?$",
        RegexOptions.Compiled);

    private static readonly Regex CastingTimeRegex = new(@"^Casting Time:\s*(.+)$", RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex RangeRegex = new(@"^Range:\s*(.+)$", RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex ComponentsRegex = new(@"^Components:\s*(.+)$", RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex DurationRegex = new(@"^Duration:\s*(.+)$", RegexOptions.Multiline | RegexOptions.Compiled);

    private static readonly Regex HigherLevelsRegex = new(@"(?:At Higher Levels|Using a Higher-Level Spell Slot)\.?\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Initializes a new instance of the <see cref="SpellExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document.</param>
    public SpellExtractor(PdfDocument document)
        : base(document)
    {
    }

    /// <summary>
    /// Extracts all spells from the spell section (pages 107-252). The lines of all
    /// pages form one continuous stream so entries that cross page boundaries keep
    /// their continuation lines (per-page parsing truncated them at the page end and
    /// orphaned the next page's leading lines).
    /// </summary>
    /// <returns>List of extracted spells.</returns>
    public List<ExtractedSpell> ExtractAll()
    {
        var spells = new List<ExtractedSpell>();

        var allLines = new List<PdfLine>();
        for (int p = 107; p <= 252 && p <= this.Document.NumberOfPages; p++)
        {
            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        var spellStarts = FindSpellStarts(allLines);

        for (int i = 0; i < spellStarts.Count; i++)
        {
            int start = spellStarts[i];
            int end = (i + 1 < spellStarts.Count) ? spellStarts[i + 1] : allLines.Count;
            var spell = this.ParseSpell(allLines, start, end, allLines[start].PageNumber);
            if (spell != null)
            {
                spells.Add(spell);
            }
        }

        Console.WriteLine($"Extracted {spells.Count} spells");
        return spells;
    }

    /// <summary>
    /// Extracts spells from a single page.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <returns>List of extracted spells from the page.</returns>
    public List<ExtractedSpell> ExtractSpellsFromPage(int pageNumber)
    {
        var spells = new List<ExtractedSpell>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(pageNumber));

        var spellStarts = FindSpellStarts(lines);

        for (int i = 0; i < spellStarts.Count; i++)
        {
            int start = spellStarts[i];
            int end = (i + 1 < spellStarts.Count) ? spellStarts[i + 1] : lines.Count;
            var spell = this.ParseSpell(lines, start, end, pageNumber);
            if (spell != null)
            {
                spells.Add(spell);
            }
        }

        return spells;
    }

    private static List<int> FindSpellStarts(List<PdfLine> lines)
    {
        var starts = new List<int>();

        for (int i = 0; i < lines.Count - 1; i++)
        {
            if (!lines[i].IsHeaderLine)
            {
                continue;
            }

            var next = lines[i + 1].Text;
            if (LeveledHeaderRegex.IsMatch(next) || CantripHeaderRegex.IsMatch(next))
            {
                starts.Add(i);
            }
        }

        return starts;
    }

    private ExtractedSpell? ParseSpell(List<PdfLine> lines, int start, int end, int pageNumber)
    {
        var name = lines[start].Text.Trim();
        if (!IsValidSpellName(name))
        {
            // Try the fragment correction map for garbled small-caps names
            var prevText = start > 0 ? lines[start - 1].Text.Trim() : string.Empty;
            if (FragmentCorrections.TryGetValue(prevText + "|" + name, out var corrected) && IsValidSpellName(corrected))
            {
                name = corrected;
            }
            else
            {
                var headerPreview = start + 1 < lines.Count ? lines[start + 1].Text : string.Empty;
                if (LeveledHeaderRegex.IsMatch(headerPreview) || CantripHeaderRegex.IsMatch(headerPreview))
                {
                    Console.WriteLine($"  [skipped] candidate name '{name}' on page {pageNumber}");
                }

                return null;
            }
        }

        var headerLine = lines[start + 1].Text;
        var leveledMatch = LeveledHeaderRegex.Match(headerLine);
        var cantripMatch = CantripHeaderRegex.Match(headerLine);

        int level;
        string school;
        string classesText;

        if (leveledMatch.Success)
        {
            level = int.Parse(leveledMatch.Groups["level"].Value);
            school = leveledMatch.Groups["school"].Value;
            classesText = leveledMatch.Groups["classes"].Value;
        }
        else if (cantripMatch.Success)
        {
            level = 0;
            school = cantripMatch.Groups["school"].Value;
            classesText = cantripMatch.Groups["classes"].Value;
        }
        else
        {
            return null;
        }

        // Reassemble a class list that wrapped to the following line(s):
        // "Level 4 Abjuration (Cleric, Paladin, Sorcerer, Warlock," + "Wizard)".
        // Wrapping is detected on the header line itself (an open parenthesis with
        // no closing one) — the captured classes group never contains ")".
        int bodyOffset = 2;
        if (headerLine.Contains('(') && !headerLine.Contains(')'))
        {
            while (!classesText.Contains(')') && start + bodyOffset < end && bodyOffset < 4)
            {
                classesText += " " + lines[start + bodyOffset].Text.Trim();
                bodyOffset++;
            }
        }

        var bodyLines = lines.Skip(start + bodyOffset).Take(end - start - bodyOffset).Select(l => l.Text).ToList();
        var body = string.Join("\n", bodyLines);

        // Split off "At Higher Levels" / "Using a Higher-Level Spell Slot" section
        var splitParts = HigherLevelsRegex.Split(body, 2);
        var descriptionText = splitParts[0].Trim();
        var higherLevels = splitParts.Length > 1 ? PdfUtils.NormalizeText(splitParts[1]) : null;

        var castingTime = this.ExtractCastingTime(body);
        var range = this.ExtractRange(body);
        var components = this.ExtractComponents(body);
        var duration = this.ExtractDuration(body);
        var concentration = duration.Concentration || body.Contains("Concentration", StringComparison.OrdinalIgnoreCase);
        var ritual = body.Contains("Ritual", StringComparison.OrdinalIgnoreCase);
        var classes = ExtractClasses(classesText);
        var description = CleanDescription(descriptionText);
        var effect = this.ExtractEffect(body);

        return new ExtractedSpell(
            Id: NormalizeId(name),
            Name: name,
            Description: description,
            PageNumber: pageNumber,
            Level: level,
            School: school,
            CastingTime: castingTime,
            Range: range,
            Components: components,
            Duration: duration,
            Concentration: concentration,
            Ritual: ritual,
            Classes: classes,
            Effect: effect,
            HigherLevels: higherLevels);
    }

    /// <summary>
    /// Validates that a line looks like a real spell name, rejecting small-caps
    /// extraction artifacts and page furniture. Allows slashes for paired names
    /// ("Blindness/Deafness"), unicode apostrophes ("Hunter's Mark"), and
    /// lowercase prepositions/conjunctions between capitalized words.
    /// </summary>
    private static bool IsValidSpellName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60)
        {
            return false;
        }

        var smallWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "of", "a", "an", "the", "and", "in", "to", "or", "with", "without",
            "into", "from", "via", "at", "by", "on", "as"
        };

        // Paired names like "Antipathy/Sympathy" validate as separate parts
        foreach (var part in name.Split('/'))
        {
            var words = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < words.Length; i++)
            {
                var word = words[i];

                if (i > 0 && smallWords.Contains(word))
                {
                    continue;
                }

                if (!Regex.IsMatch(word, @"^[A-Z][A-Za-z'\u2019\-]*$"))
                {
                    return false;
                }
            }
        }

        return true;
    }

    // Repairs for names garbled by the small-caps (SC) font's broken text layer,
    // keyed by "previousLineText|fragmentedName". Characters are correct but
    // casing/word-splitting is scrambled, so reconstruction requires this map.
    private static readonly Dictionary<string, string> FragmentCorrections = new(StringComparer.Ordinal)
    {
        ["Ac Sp lASh|i d"] = "Acid Splash"
    };

    private static string CleanDescription(string text)
    {
        // Remove the labeled field lines; keep the rest, repairing line-end hyphenation
        var lines = text.Split('\n')
            .Where(l => !Regex.IsMatch(l, @"^(Casting Time|Range|Components|Duration):"))
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l));
        return PdfUtils.JoinLines(lines);
    }

    private ExtractedCastingTime ExtractCastingTime(string body)
    {
        var match = CastingTimeRegex.Match(body);
        if (!match.Success)
        {
            return new ExtractedCastingTime("Action", 1);
        }

        var timeText = match.Groups[1].Value.Trim().ToLowerInvariant();
        if (timeText.Contains("bonus action"))
        {
            return new ExtractedCastingTime("BonusAction", 1);
        }

        if (timeText.Contains("reaction"))
        {
            return new ExtractedCastingTime("Reaction", 1);
        }

        if (timeText.Contains("minute"))
        {
            return new ExtractedCastingTime("Minute", ExtractNumber(timeText) ?? 1);
        }

        if (timeText.Contains("hour"))
        {
            return new ExtractedCastingTime("Hour", ExtractNumber(timeText) ?? 1);
        }

        if (timeText.Contains("action"))
        {
            return new ExtractedCastingTime("Action", ExtractNumber(timeText) ?? 1);
        }

        return new ExtractedCastingTime("Special", 1);
    }

    private ExtractedRange ExtractRange(string body)
    {
        var match = RangeRegex.Match(body);
        if (!match.Success)
        {
            return new ExtractedRange("Feet", 60);
        }

        var rangeText = match.Groups[1].Value.Trim().ToLowerInvariant();
        if (rangeText.Contains("self"))
        {
            return new ExtractedRange("Self", 0);
        }

        if (rangeText.Contains("touch"))
        {
            return new ExtractedRange("Touch", 0);
        }

        if (rangeText.Contains("mile"))
        {
            return new ExtractedRange("Miles", ExtractNumber(rangeText) ?? 1);
        }

        if (rangeText.Contains("sight"))
        {
            return new ExtractedRange("Sight", 0);
        }

        if (rangeText.Contains("unlimited"))
        {
            return new ExtractedRange("Unlimited", 0);
        }

        var feet = ExtractNumber(rangeText) ?? 60;
        return new ExtractedRange("Feet", feet);
    }

    private ExtractedComponents ExtractComponents(string body)
    {
        var match = ComponentsRegex.Match(body);
        if (!match.Success)
        {
            return new ExtractedComponents(true, true, false, null);
        }

        var compText = match.Groups[1].Value.ToUpperInvariant();
        var verbal = compText.Contains("V");
        var somatic = compText.Contains("S");
        var material = compText.Contains("M");

        string? materialDesc = null;
        if (material)
        {
            var parenMatch = Regex.Match(compText, @"\(([^)]*)\)");
            if (parenMatch.Success)
            {
                materialDesc = parenMatch.Groups[1].Value.Trim().ToLowerInvariant();
            }
        }

        return new ExtractedComponents(verbal, somatic, material, materialDesc);
    }

    private ExtractedDuration ExtractDuration(string body)
    {
        var match = DurationRegex.Match(body);
        if (!match.Success)
        {
            return new ExtractedDuration("Instantaneous", 0, false);
        }

        var durText = match.Groups[1].Value.Trim().ToLowerInvariant();
        var concentration = durText.Contains("concentration", StringComparison.OrdinalIgnoreCase);

        if (durText.Contains("instantaneous"))
        {
            return new ExtractedDuration("Instantaneous", 0, concentration);
        }

        if (durText.Contains("round"))
        {
            return new ExtractedDuration("Round", ExtractNumber(durText) ?? 1, concentration);
        }

        if (durText.Contains("minute"))
        {
            return new ExtractedDuration("Minute", ExtractNumber(durText) ?? 1, concentration);
        }

        if (durText.Contains("hour"))
        {
            return new ExtractedDuration("Hour", ExtractNumber(durText) ?? 1, concentration);
        }

        if (durText.Contains("day"))
        {
            return new ExtractedDuration("Day", ExtractNumber(durText) ?? 1, concentration);
        }

        return new ExtractedDuration("Special", 0, concentration);
    }

    private static List<string> ExtractClasses(string classesText)
    {
        if (string.IsNullOrWhiteSpace(classesText))
        {
            return new List<string>();
        }

        var knownClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Bard", "Cleric", "Druid", "Paladin", "Ranger", "Sorcerer", "Warlock", "Wizard"
        };

        return classesText
            .Split(new[] { ',', '/' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(c => c.Trim().Trim('(', ')', ' ', '\t'))
            .Where(c => knownClasses.Contains(c))
            .ToList();
    }

    private ExtractedSpellEffect ExtractEffect(string body)
    {
        var damageMatch = Regex.Match(
            body,
            @"(\d+d\d+(?:\+\d+)?)\s+(acid|bludgeoning|cold|fire|force|lightning|necrotic|piercing|poison|psychic|radiant|slashing|thunder)",
            RegexOptions.IgnoreCase);
        if (damageMatch.Success)
        {
            return new ExtractedSpellEffect("Damage", new Dictionary<string, object>
            {
                ["Dice"] = damageMatch.Groups[1].Value,
                ["Type"] = damageMatch.Groups[2].Value.ToLowerInvariant()
            });
        }

        var healMatch = Regex.Match(body, @"regain\s+(\d+d\d+(?:\+\d+)?)\s+hit points", RegexOptions.IgnoreCase);
        if (healMatch.Success)
        {
            return new ExtractedSpellEffect("Healing", new Dictionary<string, object>
            {
                ["Dice"] = healMatch.Groups[1].Value
            });
        }

        var conditions = new[]
        {
            "blinded", "charmed", "deafened", "frightened", "grappled", "incapacitated",
            "invisible", "paralyzed", "petrified", "poisoned", "prone", "restrained",
            "stunned", "unconscious"
        };

        foreach (var cond in conditions)
        {
            if (body.Contains(cond, StringComparison.OrdinalIgnoreCase))
            {
                return new ExtractedSpellEffect("Condition", new Dictionary<string, object>
                {
                    ["Condition"] = cond
                });
            }
        }

        return new ExtractedSpellEffect("Utility", new Dictionary<string, object>());
    }

    private static int? ExtractNumber(string text)
    {
        var match = Regex.Match(text, @"(\d+)");
        return match.Success ? int.Parse(match.Groups[1].Value) : null;
    }
}
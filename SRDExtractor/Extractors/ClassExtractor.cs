// <copyright file="ClassExtractor.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace SRDExtractor.Extractors;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using SRDExtractor.Models;
using SRDExtractor.Utils;

/// <summary>
/// Extracts class definitions from the SRD PDF.
/// </summary>
public class ClassExtractor : BaseExtractor
{
    private static readonly string[] CoreClasses =
    {
        "Barbarian", "Bard", "Cleric", "Druid", "Fighter",
        "Monk", "Paladin", "Ranger", "Rogue", "Sorcerer",
        "Warlock", "Wizard"
    };

    private static readonly Dictionary<string, (int StartPage, int EndPage)> ClassPageRanges = new()
    {
        ["Barbarian"] = (28, 30),
        ["Bard"] = (30, 35),
        ["Cleric"] = (36, 40),
        ["Druid"] = (40, 45),
        ["Fighter"] = (46, 50),
        ["Monk"] = (50, 52),
        ["Paladin"] = (53, 55),
        ["Ranger"] = (55, 60),
        ["Rogue"] = (61, 65),
        ["Sorcerer"] = (65, 67),
        ["Warlock"] = (68, 70),
        ["Wizard"] = (70, 76)
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="ClassExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document.</param>
    public ClassExtractor(PdfDocument document)
        : base(document)
    {
    }

    /// <summary>
    /// Extracts all 12 classes.
    /// </summary>
    /// <returns>List of extracted classes.</returns>
    public List<ExtractedClass> ExtractAll()
    {
        var classes = new List<ExtractedClass>();

        foreach (var className in CoreClasses)
        {
            if (ClassPageRanges.TryGetValue(className, out var range))
            {
                Console.WriteLine($"Extracting {className} (pages {range.StartPage}-{range.EndPage})...");
                var extracted = this.ExtractClass(className, range.StartPage, range.EndPage);
                if (extracted != null)
                {
                    classes.Add(extracted);
                }
            }
        }

        return classes;
    }

    /// <summary>
    /// Extracts a single class from its page range.
    /// </summary>
    /// <param name="className">Class name.</param>
    /// <param name="startPage">Start page.</param>
    /// <param name="endPage">End page.</param>
    /// <returns>Extracted class or null.</returns>
    public ExtractedClass? ExtractClass(string className, int startPage, int endPage)
    {
        var id = NormalizeId(className);

        // Extract hit die from class description
        var hitDie = this.ExtractHitDie(className, startPage);

        // Extract primary ability
        var primaryAbility = this.ExtractPrimaryAbility(className, startPage);

        // Extract saving throw proficiencies
        var savingThrows = this.ExtractSavingThrows(className, startPage);

        // Extract skill options and choices
        var (skillOptions, skillChoices) = this.ExtractSkills(className, startPage);

        // Extract level features table (the big table)
        var levelFeatures = this.ExtractLevelFeatures(startPage, endPage);

        // Extract subclasses
        var subclasses = this.ExtractSubclasses(className);

        // Synthesize a clean description from the structured fields (the raw page
        // text interleaves columns and tables, so it is not usable as prose)
        var description =
            $"The {className} class. Primary Ability: {primaryAbility}. " +
            $"Hit Point Die: d{hitDie} per {className} level. " +
            $"Saving Throw Proficiencies: {string.Join(" and ", savingThrows)}. " +
            $"Skill Proficiencies: choose {skillChoices}.";

        return new ExtractedClass(
            Id: id,
            Name: className,
            Description: description,
            PageNumber: startPage,
            HitDie: hitDie,
            PrimaryAbility: primaryAbility,
            SavingThrowProficiencies: savingThrows,
            SkillOptions: skillOptions,
            SkillChoices: skillChoices,
            LevelFeatures: levelFeatures,
            Spellcasting: null, // Will be filled from ExtractedSpellcasting
            Subclasses: subclasses
        );
    }

    private int ExtractHitDie(string className, int startPage)
    {
        // Hit die is typically mentioned early in class description
        var page = this.Document.GetPage(startPage);
        var text = page.Text;
        var match = Regex.Match(text, @"Hit Die:\s*d(\d+)", RegexOptions.IgnoreCase);
        if (match.Success && int.TryParse(match.Groups[1].Value, out var die))
        {
            return die;
        }

        // Defaults based on class
        return className switch
        {
            "Barbarian" => 12,
            "Fighter" or "Paladin" or "Ranger" => 10,
            "Bard" or "Cleric" or "Druid" or "Monk" or "Rogue" or "Warlock" => 8,
            "Sorcerer" or "Wizard" => 6,
            _ => 8
        };
    }

    private string ExtractPrimaryAbility(string className, int startPage)
    {
        var page = this.Document.GetPage(startPage);
        var text = page.Text;
        var match = Regex.Match(text, @"Primary Ability:\s*(\w+)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return match.Groups[1].Value;
        }

        return className switch
        {
            "Barbarian" or "Fighter" or "Paladin" => "Strength",
            "Monk" or "Ranger" or "Rogue" => "Dexterity",
            "Cleric" or "Druid" => "Wisdom",
            "Bard" or "Sorcerer" or "Warlock" => "Charisma",
            "Wizard" => "Intelligence",
            _ => "Strength"
        };
    }

    private List<string> ExtractSavingThrows(string className, int startPage)
    {
        var page = this.Document.GetPage(startPage);
        var text = page.Text;
        var match = Regex.Match(text, @"Saving Throws:\s*([^.]+)", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            var saves = match.Groups[1].Value.Split(new[] { ",", " and " }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();
            if (saves.Count == 2)
            {
                return saves;
            }
        }

        return className switch
        {
            "Barbarian" => new List<string> { "Strength", "Constitution" },
            "Bard" => new List<string> { "Dexterity", "Charisma" },
            "Cleric" => new List<string> { "Wisdom", "Charisma" },
            "Druid" => new List<string> { "Intelligence", "Wisdom" },
            "Fighter" => new List<string> { "Strength", "Constitution" },
            "Monk" => new List<string> { "Strength", "Dexterity" },
            "Paladin" => new List<string> { "Wisdom", "Charisma" },
            "Ranger" => new List<string> { "Strength", "Dexterity" },
            "Rogue" => new List<string> { "Dexterity", "Intelligence" },
            "Sorcerer" => new List<string> { "Constitution", "Charisma" },
            "Warlock" => new List<string> { "Wisdom", "Charisma" },
            "Wizard" => new List<string> { "Intelligence", "Wisdom" },
            _ => new List<string> { "Strength", "Constitution" }
        };
    }

    private (List<string> Options, int Choices) ExtractSkills(string className, int startPage)
    {
        var page = this.Document.GetPage(startPage);
        var text = page.Text;

        // Try to find skill section
        var skillMatch = Regex.Match(text, @"Skills:\s*Choose\s+(\d+)\s+from\s+([^.]+)", RegexOptions.IgnoreCase);
        if (skillMatch.Success)
        {
            var choices = int.TryParse(skillMatch.Groups[1].Value, out var c) ? c : 2;
            var skills = skillMatch.Groups[2].Value.Split(new[] { ",", " and " }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .ToList();
            return (skills, choices);
        }

        // Defaults
        return className switch
        {
            "Bard" => (new List<string> { "Acrobatics", "Animal Handling", "Arcana", "Athletics", "Deception", "History", "Insight", "Intimidation", "Investigation", "Medicine", "Nature", "Perception", "Performance", "Persuasion", "Religion", "Sleight of Hand", "Stealth" }, 3),
            "Cleric" => (new List<string> { "History", "Insight", "Medicine", "Persuasion", "Religion" }, 2),
            "Druid" => (new List<string> { "Arcana", "Animal Handling", "Insight", "Medicine", "Nature", "Perception", "Religion", "Survival" }, 2),
            "Fighter" => (new List<string> { "Acrobatics", "Animal Handling", "Athletics", "History", "Insight", "Intimidation", "Perception", "Survival" }, 2),
            "Monk" => (new List<string> { "Acrobatics", "Athletics", "History", "Insight", "Religion", "Stealth" }, 2),
            "Paladin" => (new List<string> { "Athletics", "Insight", "Intimidation", "Medicine", "Persuasion", "Religion" }, 2),
            "Ranger" => (new List<string> { "Animal Handling", "Athletics", "Insight", "Investigation", "Nature", "Perception", "Stealth", "Survival" }, 3),
            "Rogue" => (new List<string> { "Acrobatics", "Athletics", "Deception", "Insight", "Intimidation", "Investigation", "Perception", "Performance", "Persuasion", "Sleight of Hand", "Stealth" }, 4),
            "Sorcerer" => (new List<string> { "Arcana", "Deception", "Insight", "Intimidation", "Persuasion", "Religion" }, 2),
            "Warlock" => (new List<string> { "Arcana", "Deception", "History", "Intimidation", "Investigation", "Nature", "Religion" }, 2),
            "Wizard" => (new List<string> { "Arcana", "History", "Insight", "Investigation", "Medicine", "Religion" }, 2),
            _ => (new List<string> { "Athletics", "Perception" }, 2)
        };
    }

    private static readonly Regex LevelFeatureRowRegex = new(
        @"^(?<level>\d+)\s+\+(?<prof>\d+)\s+(?<rest>.+)$",
        RegexOptions.Compiled);

    private Dictionary<int, ExtractedClassLevel> ExtractLevelFeatures(int startPage, int endPage)
    {
        var levelFeatures = new Dictionary<int, ExtractedClassLevel>();

        // The class features table is full-width: "1 +2 Rage, Unarmored Defense, Weapon Mastery 2 +2 2"
        // where the trailing numeric tokens are the Rages/Damage/Mastery (or spell slot) columns.
        for (int p = startPage; p <= endPage; p++)
        {
            var lines = PdfUtils.GetFullWidthLines(this.Document.GetPage(p));
            foreach (var line in lines)
            {
                var match = LevelFeatureRowRegex.Match(line.Text.Trim());
                if (!match.Success)
                {
                    continue;
                }

                var level = int.Parse(match.Groups["level"].Value);
                if (level < 1 || level > 20 || levelFeatures.ContainsKey(level))
                {
                    continue;
                }

                var prof = int.Parse(match.Groups["prof"].Value);
                var featuresText = StripTrailingNumbers(match.Groups["rest"].Value);
                if (string.IsNullOrWhiteSpace(featuresText))
                {
                    continue;
                }

                var features = this.ParseFeatureText(featuresText, level);
                levelFeatures[level] = new ExtractedClassLevel(level, prof, features, null);
            }
        }

        // Attach spell slots via X-position column mapping (casters only)
        var spellSlots = this.ExtractSpellSlots(startPage, endPage);
        if (spellSlots != null)
        {
            foreach (var kvp in spellSlots)
            {
                if (levelFeatures.TryGetValue(kvp.Key, out var levelFeature))
                {
                    levelFeatures[kvp.Key] = levelFeature with { SpellSlots = kvp.Value };
                }
            }
        }

        // Ensure all 20 levels present
        for (int level = 1; level <= 20; level++)
        {
            if (!levelFeatures.ContainsKey(level))
            {
                levelFeatures[level] = new ExtractedClassLevel(level, ProficiencyBonus(level), new List<ExtractedFeature>(), null);
            }
        }

        return levelFeatures;
    }

    /// <summary>
    /// Extracts spell slots per character level from caster class feature tables.
    /// Finds the "1 2 3 4 5 6 7 8 9" slot-column subheader, records each column's
    /// X position, then maps value words in data rows to the nearest slot column.
    /// Returns null for non-caster classes (no slot columns found).
    /// </summary>
    private Dictionary<int, Dictionary<int, int>>? ExtractSpellSlots(int startPage, int endPage)
    {
        Dictionary<int, Dictionary<int, int>>? slotsByLevel = null;

        for (int p = startPage; p <= endPage; p++)
        {
            var words = PdfUtils.GetWordInfos(this.Document.GetPage(p));
            var rows = ClusterWordRows(words);

            var slotColumns = FindSlotColumnPositions(rows);
            if (slotColumns == null)
            {
                continue;
            }

            slotsByLevel ??= new Dictionary<int, Dictionary<int, int>>();

            foreach (var row in rows)
            {
                var sorted = row.OrderBy(w => w.CenterX).ToList();
                if (sorted.Count < 2)
                {
                    continue;
                }

                // Data rows start with the level number and proficiency bonus
                if (!Regex.IsMatch(sorted[0].Text, @"^\d+$") || !Regex.IsMatch(sorted[1].Text, @"^\+\d+$"))
                {
                    continue;
                }

                var level = int.Parse(sorted[0].Text);
                if (level < 1 || level > 20 || slotsByLevel.ContainsKey(level))
                {
                    continue;
                }

                var slots = new Dictionary<int, int>();
                foreach (var word in sorted)
                {
                    for (int s = 0; s < slotColumns.Length; s++)
                    {
                        if (Math.Abs(word.CenterX - slotColumns[s]) <= 7)
                        {
                            if (word.Text == "—" || word.Text == "-")
                            {
                                slots[s + 1] = 0;
                            }
                            else if (int.TryParse(word.Text, out var value) && value >= 0)
                            {
                                slots[s + 1] = value;
                            }

                            break;
                        }
                    }
                }

                if (slots.Count > 0)
                {
                    slotsByLevel[level] = slots;
                }
            }
        }

        return slotsByLevel;
    }

    private static List<List<PdfWordInfo>> ClusterWordRows(List<PdfWordInfo> words)
    {
        var rows = new List<List<PdfWordInfo>>();

        foreach (var word in words.OrderByDescending(w => w.Top).ThenBy(w => w.CenterX))
        {
            var row = rows.LastOrDefault(r => Math.Abs(r[0].Top - word.Top) < 5);
            if (row == null)
            {
                row = new List<PdfWordInfo>();
                rows.Add(row);
            }

            row.Add(word);
        }

        return rows;
    }

    /// <summary>
    /// Finds the X positions of the nine spell-slot columns by locating a row
    /// whose words include the consecutive sequence "1" "2" ... "9".
    /// </summary>
    private static double[]? FindSlotColumnPositions(List<List<PdfWordInfo>> rows)
    {
        foreach (var row in rows)
        {
            var sorted = row.OrderBy(w => w.CenterX).ToList();
            for (int i = 0; i + 8 < sorted.Count; i++)
            {
                bool consecutive = true;
                for (int s = 0; s < 9; s++)
                {
                    if (sorted[i + s].Text != (s + 1).ToString(CultureInfo.InvariantCulture))
                    {
                        consecutive = false;
                        break;
                    }

                    if (s > 0 && (sorted[i + s].CenterX - sorted[i + s - 1].CenterX) is < 4 or > 30)
                    {
                        consecutive = false;
                        break;
                    }
                }

                if (consecutive)
                {
                    return Enumerable.Range(0, 9).Select(s => sorted[i + s].CenterX).ToArray();
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Strips trailing numeric column values (Rages, Damage bonus, Mastery, spell slots)
    /// from a features-table row.
    /// </summary>
    private static string StripTrailingNumbers(string text)
    {
        var tokens = text.Split(' ').ToList();
        while (tokens.Count > 0 && Regex.IsMatch(tokens[tokens.Count - 1], @"^[+-]?\d+$"))
        {
            tokens.RemoveAt(tokens.Count - 1);
        }

        return string.Join(" ", tokens);
    }

    private List<ExtractedFeature> ParseFeatureText(string featureText, int level)
    {
        var features = new List<ExtractedFeature>();
        var parts = featureText.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            // Try to extract feature name (before colon or dash)
            var name = trimmed;
            var desc = trimmed;
            var colonIdx = trimmed.IndexOf(':');
            if (colonIdx > 0)
            {
                name = trimmed[..colonIdx].Trim();
                desc = trimmed[(colonIdx + 1)..].Trim();
            }

            features.Add(new ExtractedFeature(
                Id: NormalizeId($"{name}-{level}"),
                Name: name,
                Description: desc,
                Type: this.DetermineFeatureType(name)
            ));
        }

        return features;
    }

    private string DetermineFeatureType(string featureName)
    {
        var lower = featureName.ToLowerInvariant();
        if (lower.Contains("spellcasting"))
        {
            return "Spellcasting";
        }

        if (lower.Contains("reaction") || lower.Contains("opportunity"))
        {
            return "Reaction";
        }

        if (lower.Contains("resource") || lower.Contains("uses") || lower.Contains("dice"))
        {
            return "Resource";
        }

        if (lower.Contains("action") || lower.Contains("attack") || lower.Contains("cast"))
        {
            return "Active";
        }

        return "Passive";
    }

    private List<ExtractedSubclass> ExtractSubclasses(string className)
    {
        // Subclasses are in pages 77-85
        var subclasses = new List<ExtractedSubclass>();
        var subclassNames = this.GetSubclassNames(className);

        foreach (var subName in subclassNames)
        {
            subclasses.Add(new ExtractedSubclass(
                Id: NormalizeId(subName),
                Name: subName,
                Description: $"Subclass for {className}",
                AvailableAtLevel: className is "Cleric" or "Sorcerer" or "Warlock" ? 1 : 3,
                LevelFeatures: new Dictionary<int, ExtractedClassLevel>()
            ));
        }

        return subclasses;
    }

    private List<string> GetSubclassNames(string className) => className switch
    {
        "Barbarian" => new List<string> { "Path of the Berserker", "Path of the Totem Warrior" },
        "Bard" => new List<string> { "College of Lore", "College of Valor" },
        "Cleric" => new List<string> { "Knowledge Domain", "Life Domain", "Light Domain", "Nature Domain", "Tempest Domain", "Trickery Domain", "War Domain" },
        "Druid" => new List<string> { "Circle of the Land", "Circle of the Moon" },
        "Fighter" => new List<string> { "Champion", "Battle Master", "Eldritch Knight" },
        "Monk" => new List<string> { "Way of the Open Hand", "Way of Shadow", "Way of the Four Elements" },
        "Paladin" => new List<string> { "Oath of Devotion", "Oath of the Ancients", "Oath of Vengeance" },
        "Ranger" => new List<string> { "Hunter", "Beast Master" },
        "Rogue" => new List<string> { "Thief", "Assassin", "Arcane Trickster" },
        "Sorcerer" => new List<string> { "Draconic Bloodline", "Wild Magic" },
        "Warlock" => new List<string> { "The Archfey", "The Fiend", "The Great Old One" },
        "Wizard" => new List<string> { "School of Abjuration", "School of Conjuration", "School of Divination", "School of Enchantment", "School of Evocation", "School of Illusion", "School of Necromancy", "School of Transmutation" },
        _ => new List<string>()
    };

    private static int ProficiencyBonus(int level) => level switch
    {
        >= 17 => 6,
        >= 13 => 5,
        >= 9 => 4,
        >= 5 => 3,
        _ => 2
    };
}
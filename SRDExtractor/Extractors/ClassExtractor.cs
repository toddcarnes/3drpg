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

    // Section start pages verified against the PDF ("Core {Class} Traits" headers).
    // Shared transition pages (49, 57, 61, 64, 70) belong to both adjacent classes but
    // contain no level-feature tables, so caster-table scans never bleed across classes.
    private static readonly Dictionary<string, (int StartPage, int EndPage)> ClassPageRanges = new()
    {
        ["Barbarian"] = (28, 30),
        ["Bard"] = (31, 35),
        ["Cleric"] = (36, 40),
        ["Druid"] = (41, 46),
        ["Fighter"] = (47, 49),
        ["Monk"] = (49, 52),
        ["Paladin"] = (53, 57),
        ["Ranger"] = (57, 61),
        ["Rogue"] = (61, 64),
        ["Sorcerer"] = (64, 70),
        ["Warlock"] = (70, 76),
        ["Wizard"] = (77, 82)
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

        // Extract proficiency and starting-equipment fields from the Core Traits block
        var proficiencyFields = this.ExtractProficiencyFields(startPage);
        var (skillOptions, skillChoices) = ParseSkills(
            proficiencyFields.GetValueOrDefault("Skill Proficiencies") ?? string.Empty);
        var weaponProficiencies = ParseWeaponProficiencies(
            proficiencyFields.GetValueOrDefault("Weapon Proficiencies") ?? string.Empty);
        var toolProficiencies = ParseToolProficiencies(
            proficiencyFields.GetValueOrDefault("Tool Proficiencies") ?? string.Empty);
        var armorTraining = ParseArmorTraining(
            proficiencyFields.GetValueOrDefault("Armor Training") ?? string.Empty);
        var startingEquipment = StartingEquipmentParser.Parse(
            proficiencyFields.GetValueOrDefault("Starting Equipment"));

        // Extract caster table data (spell slots, cantrips, prepared spells) — casters only
        var casterData = this.ExtractCasterTableData(startPage, endPage);

        // Extract level features table (the big table)
        var levelFeatures = this.ExtractLevelFeatures(startPage, endPage, casterData);

        // Extract subclasses ("{Class} Subclass: {Name}" sections with Level N features)
        var subclasses = this.ExtractSubclasses(className, startPage, endPage);

        // Synthesize a clean description from the structured fields (the raw page
        // text interleaves columns and tables, so it is not usable as prose)
        var description =
            $"The {className} class. Primary Ability: {primaryAbility}. " +
            $"Hit Point Die: d{hitDie} per {className} level. " +
            $"Saving Throw Proficiencies: {string.Join(" and ", savingThrows)}. " +
            $"Skill Proficiencies: choose {skillChoices}.";

        ExtractedSpellcasting? spellcasting = null;
        if (casterData != null)
        {
            spellcasting = new ExtractedSpellcasting(
                SpellcastingAbility: this.ExtractSpellcastingAbility(className, startPage, endPage, primaryAbility),
                PreparesSpells: casterData.PreparesSpells,
                CantripsKnownAtLevel1: casterData.Cantrips.GetValueOrDefault(1),
                CantripsKnownByLevel: casterData.Cantrips,
                SpellsKnownByLevel: casterData.Spells,
                InvocationsKnownByLevel: casterData.Invocations,
                SpellSlotsByLevel: casterData.SpellSlots);
        }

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
            WeaponProficiencies: weaponProficiencies,
            ToolProficiencies: toolProficiencies,
            ArmorTraining: armorTraining,
            StartingEquipment: startingEquipment,
            LevelFeatures: levelFeatures,
            Spellcasting: spellcasting,
            Subclasses: subclasses
        );
    }

    private static readonly HashSet<string> KnownAbilities = new(StringComparer.Ordinal)
    {
        "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"
    };

    private static readonly Dictionary<string, string> SpellcastingAbilityByClass = new(StringComparer.Ordinal)
    {
        ["Bard"] = "Charisma",
        ["Cleric"] = "Wisdom",
        ["Druid"] = "Wisdom",
        ["Paladin"] = "Charisma",
        ["Ranger"] = "Wisdom",
        ["Sorcerer"] = "Charisma",
        ["Warlock"] = "Charisma",
        ["Wizard"] = "Intelligence"
    };

    /// <summary>
    /// Finds "{Ability} is your spellcasting ability" in the class's opening pages;
    /// falls back to the per-class map, then to the primary ability.
    /// </summary>
    private string ExtractSpellcastingAbility(string className, int startPage, int endPage, string fallback)
    {
        int lastPage = Math.Min(startPage + 2, endPage);
        for (int p = startPage; p <= lastPage && p <= this.Document.NumberOfPages; p++)
        {
            var match = Regex.Match(
                this.Document.GetPage(p).Text,
                @"(\w+) is your spellcasting ability",
                RegexOptions.IgnoreCase);
            if (match.Success && KnownAbilities.Contains(match.Groups[1].Value))
            {
                return match.Groups[1].Value;
            }
        }

        return SpellcastingAbilityByClass.TryGetValue(className, out var mapped) ? mapped : fallback;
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

    private static readonly string[] AllSkills =
    {
        "Acrobatics", "Animal Handling", "Arcana", "Athletics", "Deception",
        "History", "Insight", "Intimidation", "Investigation", "Medicine",
        "Nature", "Perception", "Performance", "Persuasion", "Religion",
        "Sleight of Hand", "Stealth", "Survival"
    };

    private static readonly string[] ProficiencyFieldLabels =
    {
        "Skill Proficiencies", "Weapon Proficiencies", "Tool Proficiencies",
        "Armor Training", "Starting Equipment"
    };

    /// <summary>
    /// Reads the run-in proficiency/equipment fields from a class's "Core {Class}
    /// Traits" block on its opening page, joining wrapped continuation lines
    /// (with hyphenation repair) until the next field or header.
    /// </summary>
    private Dictionary<string, string> ExtractProficiencyFields(int startPage)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(startPage));
        string? current = null;
        var parts = new List<string>();

        void Flush()
        {
            if (current != null)
            {
                fields[current] = PdfUtils.JoinLines(parts);
                current = null;
                parts = new List<string>();
            }
        }

        foreach (var line in lines)
        {
            var text = line.Text.Trim();
            if (text.Length == 0 || !text.Any(char.IsLetterOrDigit))
            {
                // Skip stray punctuation artifacts (e.g. Fighter's ", ," glyph row)
                continue;
            }

            var label = ProficiencyFieldLabels.FirstOrDefault(
                l => text.StartsWith(l, StringComparison.Ordinal));
            if (label != null)
            {
                Flush();
                current = label;
                var rest = text[label.Length..].TrimStart(':', ' ');
                if (rest.Length > 0)
                {
                    parts.Add(rest);
                }

                continue;
            }

            if (current != null)
            {
                if (line.IsHeaderLine)
                {
                    Flush();
                    continue;
                }

                parts.Add(text);
            }
        }

        Flush();
        return fields;
    }

    private static (List<string> Options, int Choices) ParseSkills(string skillText)
    {
        var text = Regex.Replace(skillText, @"\s*\(see[^)]*\)\s*", " ").Trim();
        var anyMatch = Regex.Match(text, @"^Choose\s+any\s+(?<count>\d+)", RegexOptions.IgnoreCase);
        if (anyMatch.Success)
        {
            return (AllSkills.ToList(), int.Parse(anyMatch.Groups["count"].Value));
        }

        var chooseMatch = Regex.Match(text, @"^Choose\s+(?<count>\d+)\s*:?\s*(?<list>.+)$", RegexOptions.IgnoreCase);
        if (!chooseMatch.Success)
        {
            return (new List<string>(), 0);
        }

        var choices = int.Parse(chooseMatch.Groups["count"].Value);
        var listText = Regex.Replace(chooseMatch.Groups["list"].Value, @"^(?:from|in)\s+", string.Empty, RegexOptions.IgnoreCase);
        var options = listText
            .Split(new[] { ",", " or ", " and " }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim().TrimEnd('.'))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();
        return (options, choices);
    }

    private static List<string> ParseWeaponProficiencies(string text)
    {
        var cleaned = Regex.Replace(text, @"\s*\(see[^)]*\)\s*", " ").Trim().TrimEnd('.');
        if (cleaned.Length == 0)
        {
            return new List<string>();
        }

        if (cleaned.Equals("Simple and Martial weapons", StringComparison.OrdinalIgnoreCase))
        {
            return new List<string> { "Simple weapons", "Martial weapons" };
        }

        var restrictedMartial = Regex.Match(cleaned, @"^Simple weapons and (?<martial>Martial weapons.*)$", RegexOptions.IgnoreCase);
        if (restrictedMartial.Success)
        {
            return new List<string>
            {
                "Simple weapons",
                restrictedMartial.Groups["martial"].Value.Trim()
            };
        }

        return new List<string> { cleaned };
    }

    private static List<string> ParseToolProficiencies(string text)
    {
        var cleaned = Regex.Replace(text, @"\s*\(see[^)]*\)\s*", " ").Trim().TrimEnd('.');
        cleaned = Regex.Replace(cleaned, @"\s+", " ");
        return cleaned.Length == 0 ? new List<string>() : new List<string> { cleaned };
    }

    private static List<string> ParseArmorTraining(string text)
    {
        var training = new List<string>();
        if (Regex.IsMatch(text, @"\bNone\b", RegexOptions.IgnoreCase))
        {
            return training;
        }

        if (Regex.IsMatch(text, @"\bLight\b", RegexOptions.IgnoreCase))
        {
            training.Add("Light");
        }

        if (Regex.IsMatch(text, @"\bMedium\b", RegexOptions.IgnoreCase))
        {
            training.Add("Medium");
        }

        if (Regex.IsMatch(text, @"\bHeavy\b", RegexOptions.IgnoreCase))
        {
            training.Add("Heavy");
        }

        if (Regex.IsMatch(text, @"\bShields?\b", RegexOptions.IgnoreCase))
        {
            training.Add("Shields");
        }

        return training;
    }

    private static readonly Regex LevelFeatureRowRegex = new(
        @"^(?<level>\d+)\s+\+(?<prof>\d+)\s+(?<rest>.+)$",
        RegexOptions.Compiled);

    /// <summary>
    /// True for wrapped feature-cell fragments: one to three capitalized words
    /// with no digits, dashes, or punctuation ("Improvement", "Restoration").
    /// </summary>
    private static bool IsWrappedFeatureContinuation(string text)
    {
        if (text.Length == 0 || text.Length > 40)
        {
            return false;
        }

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || words.Length > 3)
        {
            return false;
        }

        return words.All(w => Regex.IsMatch(w, @"^[A-Z][A-Za-z'\u2019\-]*$"));
    }

    private Dictionary<int, ExtractedClassLevel> ExtractLevelFeatures(int startPage, int endPage, CasterTableData? casterData)
    {
        var levelFeatures = new Dictionary<int, ExtractedClassLevel>();

        // The class features table is full-width: "1 +2 Rage, Unarmored Defense, Weapon Mastery 2 +2 2"
        // where the trailing numeric tokens are the Rages/Damage/Mastery (or spell slot) columns.
        for (int p = startPage; p <= endPage; p++)
        {
            var lines = PdfUtils.GetFullWidthLines(this.Document.GetPage(p));

            // Wrapped feature-cell text ("Ability Score" + "Improvement") arrives
            // as its own line after the level row; track the last row to rejoin it
            int? lastLevel = null;
            var lastFeaturesText = string.Empty;

            foreach (var line in lines)
            {
                var text = line.Text.Trim();
                var match = LevelFeatureRowRegex.Match(text);
                if (match.Success)
                {
                    var level = int.Parse(match.Groups["level"].Value);
                    if (level < 1 || level > 20 || levelFeatures.ContainsKey(level))
                    {
                        lastLevel = null;
                        continue;
                    }

                    var prof = int.Parse(match.Groups["prof"].Value);
                    var featuresText = StripTrailingNumbers(match.Groups["rest"].Value);
                    if (string.IsNullOrWhiteSpace(featuresText))
                    {
                        lastLevel = null;
                        continue;
                    }

                    lastLevel = level;
                    lastFeaturesText = featuresText;
                    levelFeatures[level] = new ExtractedClassLevel(level, prof, this.ParseFeatureText(featuresText, level), null);
                    continue;
                }

                if (lastLevel is int wrappedLevel && levelFeatures.TryGetValue(wrappedLevel, out var lastEntry)
                    && !line.IsHeaderLine && IsWrappedFeatureContinuation(text))
                {
                    lastFeaturesText += " " + text;
                    levelFeatures[wrappedLevel] = lastEntry with
                    {
                        Features = this.ParseFeatureText(lastFeaturesText, wrappedLevel)
                    };
                }
                else
                {
                    lastLevel = null;
                }
            }
        }

        // Attach spell slots from the caster table (casters only)
        if (casterData != null)
        {
            foreach (var kvp in casterData.SpellSlots)
            {
                if (levelFeatures.TryGetValue(kvp.Key, out var levelFeature))
                {
                    levelFeatures[kvp.Key] = levelFeature with { SpellSlots = kvp.Value };
                }
            }
        }

        // Fill feature descriptions from the class's prose sections: the level
        // table lists feature names only, the prose lives in "Level N: Feature"
        // sections elsewhere in the class description
        var prose = this.ExtractFeatureProse(startPage, endPage);
        foreach (var levelFeature in levelFeatures.Values)
        {
            for (int f = 0; f < levelFeature.Features.Count; f++)
            {
                var feature = levelFeature.Features[f];

                // Only replace placeholder descriptions (table rows without a
                // colon split already carry real text)
                if (feature.Description != feature.Name)
                {
                    continue;
                }

                if (prose.TryGetValue((levelFeature.Level, feature.Name), out var proseDesc)
                    && !string.IsNullOrWhiteSpace(proseDesc))
                {
                    levelFeature.Features[f] = feature with { Description = proseDesc };
                    continue;
                }

                // Table names may carry parentheticals the prose header omits
                // ("Action Surge (one use)" vs "Level 2: Action Surge")
                var parenIdx = feature.Name.IndexOf('(');
                if (parenIdx > 0)
                {
                    var bare = feature.Name[..parenIdx].Trim();
                    if (prose.TryGetValue((levelFeature.Level, bare), out var bareDesc)
                        && !string.IsNullOrWhiteSpace(bareDesc))
                    {
                        levelFeature.Features[f] = feature with { Description = bareDesc };
                    }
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
    /// Maps (level, feature name) to prose descriptions from the class's main
    /// feature sections ("Level N: Feature" header lines with body text). The
    /// level table lists feature names only; the prose lives in these sections.
    /// Orphan header lines close the current feature so spell-list tables and
    /// other furniture cannot bleed into descriptions.
    /// </summary>
    private Dictionary<(int Level, string Name), string> ExtractFeatureProse(int startPage, int endPage)
    {
        var prose = new Dictionary<(int, string), string>();

        var lines = new List<PdfLine>();
        for (int p = startPage; p <= endPage && p <= this.Document.NumberOfPages; p++)
        {
            lines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        var levelFeatureRegex = new Regex(@"^Level (?<level>\d+): (?<name>.+)$", RegexOptions.Compiled);

        int? currentLevel = null;
        string? currentName = null;
        var body = new List<string>();

        void Flush()
        {
            if (currentLevel is int level && currentName != null && body.Count > 0)
            {
                prose[(level, currentName)] = PdfUtils.JoinLines(body);
            }

            currentLevel = null;
            currentName = null;
            body = new List<string>();
        }

        foreach (var line in lines)
        {
            if (line.IsHeaderLine)
            {
                var match = levelFeatureRegex.Match(line.Text.Trim());
                if (match.Success)
                {
                    Flush();
                    currentLevel = int.Parse(match.Groups["level"].Value);
                    currentName = match.Groups["name"].Value.Trim();
                }
                else
                {
                    Flush();
                }

                continue;
            }

            if (currentName != null)
            {
                body.Add(line.Text);
            }
        }

        Flush();
        return prose;
    }

    /// <summary>
    /// Per-level caster table data extracted via X-position column mapping.
    /// </summary>
    private sealed class CasterTableData
    {
        public Dictionary<int, Dictionary<int, int>> SpellSlots { get; } = new();

        public Dictionary<int, int> Cantrips { get; } = new();

        public Dictionary<int, int> Spells { get; } = new();

        public Dictionary<int, int> Invocations { get; } = new();

        public bool PreparesSpells { get; set; }
    }

    /// <summary>
    /// Extracts spell slots, cantrips, prepared/known spells, and (Warlock) eldritch
    /// invocations per character level from caster class feature tables. The table
    /// header row carries column anchors ("Cantrips"/"Spells"/"Invocations" between
    /// "Features" and the spell-slot columns) plus the spell-slot subheader (a
    /// trailing run of "1" "2" ... "N"); value words in data rows map to the nearest
    /// anchor, with non-value header words acting as blockers so adjacent resource
    /// columns (Wild Shape, Channel Divinity, Sorcery Points, Favored Enemies) can
    /// never bleed into the cantrip/spell counts. Warlock uses a special two-column
    /// layout ("Spell Slots" count + "Slot Level") instead of per-level slot columns.
    /// Returns null for non-caster classes (no table found).
    /// </summary>
    private CasterTableData? ExtractCasterTableData(int startPage, int endPage)
    {
        CasterTableData? data = null;

        for (int p = startPage; p <= endPage; p++)
        {
            var words = PdfUtils.GetWordInfos(this.Document.GetPage(p));
            var rows = PdfUtils.ClusterWordRows(words);

            var header = FindCasterTableHeader(rows);
            if (header == null)
            {
                continue;
            }

            data ??= new CasterTableData { PreparesSpells = header.PreparesSpells };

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
                if (level < 1 || level > 20)
                {
                    continue;
                }

                var slots = new Dictionary<int, int>();
                int? slotCount = null;
                int? slotLevel = null;

                foreach (var word in sorted)
                {
                    // Warlock-style "Spell Slots" count + "Slot Level" columns
                    if (header.WarlockSlotsX > 0)
                    {
                        if (Math.Abs(word.CenterX - header.WarlockSlotsX) <= 10 && int.TryParse(word.Text, out var countValue))
                        {
                            slotCount = countValue;
                            continue;
                        }

                        if (Math.Abs(word.CenterX - header.WarlockSlotLevelX) <= 10 && int.TryParse(word.Text, out var levelValue))
                        {
                            slotLevel = levelValue;
                            continue;
                        }
                    }

                    // Per-level spell slot columns
                    bool inSlotColumn = false;
                    for (int s = 0; s < header.SlotColumns.Length; s++)
                    {
                        if (Math.Abs(word.CenterX - header.SlotColumns[s]) <= 7)
                        {
                            if (word.Text == "—" || word.Text == "-")
                            {
                                slots[s + 1] = 0;
                            }
                            else if (int.TryParse(word.Text, out var slotValue) && slotValue >= 0)
                            {
                                slots[s + 1] = slotValue;
                            }

                            inSlotColumn = true;
                            break;
                        }
                    }

                    if (inSlotColumn)
                    {
                        continue;
                    }

                    // Intermediate numeric columns (Cantrips, Spells, Invocations); skip
                    // the slot zone and non-numeric values like the Bardic Inspiration die
                    if ((header.SlotColumns.Length > 0 && word.CenterX >= header.FirstSlotX - 8)
                        || !int.TryParse(word.Text, out var value))
                    {
                        continue;
                    }

                    var anchor = header.FindNearestAnchor(word.CenterX);
                    if (anchor == null || anchor.Kind == CasterColumnKind.Blocker)
                    {
                        continue;
                    }

                    switch (anchor.Kind)
                    {
                        case CasterColumnKind.Cantrips when !data.Cantrips.ContainsKey(level):
                            data.Cantrips[level] = value;
                            break;
                        case CasterColumnKind.Spells when !data.Spells.ContainsKey(level):
                            data.Spells[level] = value;
                            break;
                        case CasterColumnKind.Invocations when !data.Invocations.ContainsKey(level):
                            data.Invocations[level] = value;
                            break;
                    }
                }

                if (slotCount is > 0 && slotLevel is > 0)
                {
                    data.SpellSlots.TryAdd(level, new Dictionary<int, int> { [slotLevel.Value] = slotCount.Value });
                }
                else if (slots.Count > 0)
                {
                    data.SpellSlots.TryAdd(level, slots);
                }
            }
        }

        return data;
    }

    private enum CasterColumnKind
    {
        /// <summary>Header word for an unrelated resource column; blocks value assignment.</summary>
        Blocker,
        Cantrips,
        Spells,
        Invocations
    }

    private sealed class CasterColumnAnchor
    {
        public CasterColumnAnchor(double centerX, CasterColumnKind kind)
        {
            CenterX = centerX;
            Kind = kind;
        }

        public double CenterX { get; }

        public CasterColumnKind Kind { get; }
    }

    private sealed class CasterTableHeader
    {
        public CasterTableHeader(double[] slotColumns, List<CasterColumnAnchor> anchors, bool preparesSpells)
        {
            SlotColumns = slotColumns;
            Anchors = anchors;
            PreparesSpells = preparesSpells;
            FirstSlotX = slotColumns.Length > 0 ? slotColumns[0] : double.MaxValue;
        }

        public double[] SlotColumns { get; }

        public double FirstSlotX { get; }

        public List<CasterColumnAnchor> Anchors { get; }

        public bool PreparesSpells { get; }

        /// <summary>X of the Warlock "Spell Slots" count column, or -1 when absent.</summary>
        public double WarlockSlotsX { get; set; } = -1;

        /// <summary>X of the Warlock "Slot Level" column, or -1 when absent.</summary>
        public double WarlockSlotLevelX { get; set; } = -1;

        public CasterColumnAnchor? FindNearestAnchor(double x)
        {
            // Nearest anchor wins within 25pt; Blocker anchors (other table column
            // headers like "Wild Shape" or "Channel Divinity") prevent values in
            // adjacent resource columns from bleeding into Cantrips/Spells counts.
            CasterColumnAnchor? best = null;
            var bestDistance = double.MaxValue;

            foreach (var anchor in Anchors)
            {
                var distance = Math.Abs(anchor.CenterX - x);
                if (distance <= 25 && distance < bestDistance)
                {
                    best = anchor;
                    bestDistance = distance;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// Finds the caster feature table header row: slot-column subheader (a trailing
    /// run of 3-9 consecutive integers starting at "1") plus the intermediate column
    /// anchors between "Features" and the first slot column. Falls back to the
    /// Warlock layout ("Invocations Cantrips Spells Slots Level" with no integer run).
    /// </summary>
    private static CasterTableHeader? FindCasterTableHeader(List<List<PdfWordInfo>> rows)
    {
        foreach (var row in rows)
        {
            var sorted = row.OrderBy(w => w.CenterX).ToList();

            // Find the trailing run of consecutive integers "1" "2" ... "N" (N = 3..9)
            int runStart = -1;
            int runLength = 0;
            for (int i = 0; i < sorted.Count; i++)
            {
                if (sorted[i].Text == "1")
                {
                    // Try to grow a consecutive run from position i
                    int length = 1;
                    while (i + length < sorted.Count
                        && sorted[i + length].Text == (length + 1).ToString(CultureInfo.InvariantCulture)
                        && sorted[i + length].CenterX - sorted[i + length - 1].CenterX is >= 4 and <= 35)
                    {
                        length++;
                    }

                    if (length is >= 3 and <= 9 && (runStart < 0 || length > runLength))
                    {
                        runStart = i;
                        runLength = length;
                    }
                }
            }

            if (runStart < 0)
            {
                continue;
            }

            // Require a "Features" column header before the slot columns
            var featuresIndex = sorted.FindIndex(w => w.Text.Equals("Features", StringComparison.OrdinalIgnoreCase));
            if (featuresIndex < 0 || featuresIndex >= runStart)
            {
                continue;
            }

            var slotColumns = Enumerable.Range(0, runLength).Select(s => sorted[runStart + s].CenterX).ToArray();
            var anchors = new List<CasterColumnAnchor>();

            // Intermediate anchors: words strictly between "Features" and the slot run.
            // Value words (Cantrips/Spells/Prepared/Invocations) anchor data values;
            // every other word (Die, Divinity, Shape, Points, Enemy, ...) is a blocker.
            for (int i = featuresIndex + 1; i < runStart; i++)
            {
                var word = sorted[i];
                var kind = word.Text switch
                {
                    _ when word.Text.Equals("Cantrips", StringComparison.OrdinalIgnoreCase) => CasterColumnKind.Cantrips,
                    _ when word.Text.Equals("Spells", StringComparison.OrdinalIgnoreCase)
                        || word.Text.Equals("Prepared", StringComparison.OrdinalIgnoreCase) => CasterColumnKind.Spells,
                    _ when word.Text.Equals("Invocations", StringComparison.OrdinalIgnoreCase) => CasterColumnKind.Invocations,
                    _ => CasterColumnKind.Blocker
                };

                anchors.Add(new CasterColumnAnchor(word.CenterX, kind));
            }

            if (anchors.Any(a => a.Kind != CasterColumnKind.Blocker))
            {
                var prepares = HasPreparedColumnAbove(rows, row, sorted[featuresIndex].CenterX, slotColumns[0]);
                return new CasterTableHeader(slotColumns, anchors, prepares);
            }
        }

        return FindWarlockTableHeader(rows);
    }

    /// <summary>
    /// Detects the stacked "Prepared" header word one row above the main header row
    /// (all SRD caster tables label their spell-count column "Prepared Spells").
    /// </summary>
    private static bool HasPreparedColumnAbove(List<List<PdfWordInfo>> rows, List<PdfWordInfo> headerRow, double featuresX, double firstSlotX)
    {
        var headerTop = headerRow.Max(w => w.Top);

        foreach (var row in rows)
        {
            if (ReferenceEquals(row, headerRow))
            {
                continue;
            }

            var rowTop = row.Max(w => w.Top);
            if (rowTop - headerTop is > 0 and <= 16
                && row.Any(w => w.Text.Equals("Prepared", StringComparison.OrdinalIgnoreCase)
                    && w.CenterX > featuresX - 10 && w.CenterX < firstSlotX + 10))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Warlock feature table: "Invocations Cantrips Spells" value columns plus the
    /// "Spell Slots" count and "Slot Level" columns (no per-level slot run).
    /// </summary>
    private static CasterTableHeader? FindWarlockTableHeader(List<List<PdfWordInfo>> rows)
    {
        foreach (var row in rows)
        {
            var sorted = row.OrderBy(w => w.CenterX).ToList();

            var featuresIndex = sorted.FindIndex(w => w.Text.Equals("Features", StringComparison.OrdinalIgnoreCase));
            var cantripsIndex = sorted.FindIndex(w => w.Text.Equals("Cantrips", StringComparison.OrdinalIgnoreCase));
            var spellsIndex = sorted.FindIndex(w => w.Text.Equals("Spells", StringComparison.OrdinalIgnoreCase));
            var slotsIndex = sorted.FindIndex(w => w.Text.Equals("Slots", StringComparison.OrdinalIgnoreCase));
            if (featuresIndex < 0 || cantripsIndex < 0 || spellsIndex < 0 || slotsIndex < 0 || cantripsIndex < featuresIndex)
            {
                continue;
            }

            // The "Slot Level" column: the "Level" header word right of "Slots"
            var slotLevelIndex = -1;
            for (int i = slotsIndex + 1; i < sorted.Count; i++)
            {
                if (sorted[i].Text.Equals("Level", StringComparison.OrdinalIgnoreCase))
                {
                    slotLevelIndex = i;
                    break;
                }
            }

            if (slotLevelIndex < 0)
            {
                continue;
            }

            var anchors = new List<CasterColumnAnchor>
            {
                new(sorted[cantripsIndex].CenterX, CasterColumnKind.Cantrips),
                new(sorted[spellsIndex].CenterX, CasterColumnKind.Spells),
            };

            var invocationsIndex = sorted.FindIndex(w => w.Text.Equals("Invocations", StringComparison.OrdinalIgnoreCase));
            if (invocationsIndex >= 0 && invocationsIndex < cantripsIndex)
            {
                anchors.Add(new CasterColumnAnchor(sorted[invocationsIndex].CenterX, CasterColumnKind.Invocations));
            }

            var header = new CasterTableHeader(Array.Empty<double>(), anchors, HasPreparedColumnAbove(rows, row, sorted[featuresIndex].CenterX, sorted[slotsIndex].CenterX))
            {
                WarlockSlotsX = sorted[slotsIndex].CenterX,
                WarlockSlotLevelX = sorted[slotLevelIndex].CenterX
            };

            return header;
        }

        return null;
    }

    /// <summary>
    /// Strips trailing numeric column values (Rages, Damage bonus, Mastery, spell slots)
    /// from a features-table row.
    /// </summary>
    private static string StripTrailingNumbers(string text)
    {
        // Trailing tokens that are table data rather than feature names: numbers,
        // rule dashes, Inspiration dice ("D6"), dice notation ("1d6"), and unit
        // fragments ("ft."). Caster tables render empty slots as "—".
        var tokens = text.Split(' ').ToList();
        while (tokens.Count > 0 && Regex.IsMatch(tokens[tokens.Count - 1], @"^(?:[+-]?\d+|[-–—]|D\d+|\d+d\d+|ft\.?)$"))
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

    /// <summary>
    /// Extracts subclass sections: "{Class} Subclass: {Name}" header lines followed by
    /// "Level N: {Feature}" headers with body prose. The name may wrap onto following
    /// header lines ("Monk Subclass: Warrior of the" + "Open Hand") or carry bullet
    /// glyph artifacts ("C Sorcerer Subclass: Draconic" + "M Sorcery"). The SRD 5.2.1
    /// includes exactly one subclass per class.
    /// </summary>
    private List<ExtractedSubclass> ExtractSubclasses(string className, int startPage, int endPage)
    {
        var lines = new List<PdfLine>();
        for (int p = startPage; p <= endPage && p <= this.Document.NumberOfPages; p++)
        {
            lines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        var marker = className + " Subclass:";
        var levelFeatureRegex = new Regex(@"^Level (?<level>\d+): (?<name>.+)$", RegexOptions.Compiled);
        var subclasses = new List<ExtractedSubclass>();

        for (int i = 0; i < lines.Count; i++)
        {
            var markerIndex = lines[i].Text.IndexOf(marker, StringComparison.Ordinal);
            if (markerIndex < 0)
            {
                continue;
            }

            var name = lines[i].Text[(markerIndex + marker.Length)..].Trim();

            // Absorb at most one name continuation line: either the name is empty
            // ("Barbarian Subclass:" + "Path of the Berserker"), dangling on a
            // preposition ("Monk Subclass: Warrior of the" + "Open Hand"), or the
            // continuation is a short title-case fragment ("Sorcerer Subclass:
            // Draconic" + "M Sorcery"). Longer header lines are taglines
            // ("Evoker" + "Create Explosive Elemental Effects") and must not absorb.
            int cursor = i + 1;
            while (cursor < lines.Count && cursor <= i + 1)
            {
                var rawNext = lines[cursor].Text.Trim();
                var nextText = lines[cursor].IsHeaderLine ? rawNext : StripBulletPrefix(rawNext);
                if (nextText.Length == 0
                    || levelFeatureRegex.IsMatch(nextText)
                    || IsTableOrSectionMarker(nextText)
                    || IsNextSectionStart(nextText, lines[cursor].IsHeaderLine, lines, cursor))
                {
                    break;
                }

                if (!lines[cursor].IsHeaderLine && !IsShortTitleLine(nextText))
                {
                    break;
                }

                var nextWordCount = nextText.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                var lastWord = name.Length > 0
                    ? name.Split(' ').Last()
                    : string.Empty;
                var completesName = name.Length == 0
                    || DanglingNameWords.Contains(lastWord, StringComparer.OrdinalIgnoreCase)
                    || nextWordCount <= 2;

                if (!completesName)
                {
                    break;
                }

                name = name.Length > 0 ? name + " " + nextText : nextText;
                cursor++;
            }

            if (name.Length > 0)
            {
                subclasses.Add(ParseSubclassSection(name, lines, cursor, levelFeatureRegex));
            }

            i = cursor - 1;
        }

        return subclasses;
    }

    /// <summary>
    /// Collects the subclass intro prose and "Level N: Feature" entries following the
    /// subclass header line, stopping at the next section or class boundary.
    /// </summary>
    private static ExtractedSubclass ParseSubclassSection(
        string name,
        List<PdfLine> lines,
        int startIndex,
        Regex levelFeatureRegex)
    {
        var intro = new List<string>();
        var features = new List<(int Level, ExtractedFeature Feature)>();
        ExtractedFeature? current = null;
        var currentLevel = 0;
        var currentBody = new List<string>();

        void Flush()
        {
            if (current != null)
            {
                features.Add((currentLevel, current with { Description = PdfUtils.JoinLines(currentBody) }));
                current = null;
                currentBody = new List<string>();
            }
        }

        for (int j = startIndex; j < lines.Count; j++)
        {
            var raw = lines[j].Text.Trim();

            if (IsNextSectionStart(raw, lines[j].IsHeaderLine, lines, j))
            {
                break;
            }

            var stripped = StripBulletPrefix(raw);
            var match = levelFeatureRegex.Match(stripped);
            if (match.Success && (lines[j].IsHeaderLine || IsBulletFeatureLine(raw)))
            {
                Flush();
                var featureName = match.Groups["name"].Value.Trim();
                currentLevel = int.Parse(match.Groups["level"].Value);
                current = new ExtractedFeature(
                    Id: NormalizeId(featureName),
                    Name: featureName,
                    Description: string.Empty,
                    Type: "Passive");
                continue;
            }

            if (lines[j].IsHeaderLine || stripped.Length == 0 || stripped is "—" or "-")
            {
                // Orphan headers (spell-table titles like "Life Domain Spells") and
                // table rule fragments: skip
                continue;
            }

            if (current != null)
            {
                currentBody.Add(raw);
            }
            else if (currentLevel == 0)
            {
                intro.Add(raw);
            }
        }

        Flush();

        var levelFeatures = new Dictionary<int, ExtractedClassLevel>();
        foreach (var (level, feature) in features)
        {
            if (!levelFeatures.TryGetValue(level, out var entry))
            {
                entry = new ExtractedClassLevel(level, ProficiencyBonus(level), new List<ExtractedFeature>(), null);
                levelFeatures[level] = entry;
            }

            entry.Features.Add(feature);
        }

        return new ExtractedSubclass(
            Id: NormalizeId(name),
            Name: name,
            Description: intro.Count > 0 ? PdfUtils.JoinLines(intro) : $"The {name} subclass.",
            AvailableAtLevel: features.Count > 0 ? features.Min(f => f.Level) : 3,
            LevelFeatures: levelFeatures);
    }

    /// <summary>
    /// Prepositions/articles that indicate a subclass name wrapped to the next line
    /// ("Warrior of the" + "Open Hand").
    /// </summary>
    private static readonly HashSet<string> DanglingNameWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "of", "a", "an", "and", "to", "in"
    };

    /// <summary>
    /// Strips leading bullet/icon glyph artifacts ("C ", "M ", "— ") that the PDF's
    /// list markers render as stray single-letter words on some section lines.
    /// </summary>
    private static string StripBulletPrefix(string text)
    {
        return Regex.Replace(text.Trim(), @"^(?:[A-Z]|—)\s+", string.Empty);
    }

    /// <summary>
    /// True for short title-case lines with no sentence punctuation (subclass name
    /// continuations like "Open Hand" or "Sorcery").
    /// </summary>
    private static bool IsShortTitleLine(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || words.Length > 4)
        {
            return false;
        }

        if (text.IndexOfAny(new[] { '.', ',', ':', ';', '?', '!' }) >= 0)
        {
            return false;
        }

        return words.All(w => char.IsUpper(w[0]));
    }

    /// <summary>
    /// True for table/section header fragments that never continue a subclass name
    /// ("Paladin Level Spells", "Level", "Spell School ...").
    /// </summary>
    private static bool IsTableOrSectionMarker(string text)
    {
        return text.EndsWith("Spells", StringComparison.Ordinal)
            || text.EndsWith("Spell List", StringComparison.Ordinal)
            || text.Equals("Level", StringComparison.Ordinal)
            || text.StartsWith("Spell School", StringComparison.Ordinal)
            || text.Contains("Class Traits", StringComparison.Ordinal)
            || text.Contains(" Subclass", StringComparison.Ordinal);
    }

    /// <summary>
    /// True when the line starts the next major section (another class's Core Traits
    /// block or a class-level header) and must end the current subclass scan. A bare
    /// class name only counts when followed by its "Core {Class} Traits" header, so
    /// table column headers ("Sorcerer / Level Spells") do not false-positive.
    /// </summary>
    private static bool IsNextSectionStart(string text, bool isHeaderLine, List<PdfLine> lines, int index)
    {
        if (!isHeaderLine)
        {
            return false;
        }

        if ((text.Contains("Core ", StringComparison.Ordinal) && text.Contains(" Traits", StringComparison.Ordinal))
            || text.StartsWith("Becoming ", StringComparison.Ordinal)
            || text.EndsWith(" Class Features", StringComparison.Ordinal)
            || text.Equals("Proficiencies", StringComparison.Ordinal)
            || text.EndsWith(" Spell List", StringComparison.Ordinal))
        {
            return true;
        }

        if (CoreClasses.Contains(text, StringComparer.Ordinal))
        {
            return index + 1 < lines.Count
                && lines[index + 1].IsHeaderLine
                && lines[index + 1].Text.Contains(" Traits", StringComparison.Ordinal);
        }

        return false;
    }

    /// <summary>
    /// True for bullet-contaminated feature headers ("C Level 3: Draconic Resilience")
    /// that line clustering failed to flag as header lines.
    /// </summary>
    private static bool IsBulletFeatureLine(string text)
    {
        var trimmed = text.Trim();
        var stripped = StripBulletPrefix(trimmed);
        return stripped != trimmed && Regex.IsMatch(stripped, @"^Level \d+: ");
    }

    private static int ProficiencyBonus(int level) => level switch
    {
        >= 17 => 6,
        >= 13 => 5,
        >= 9 => 4,
        >= 5 => 3,
        _ => 2
    };
}
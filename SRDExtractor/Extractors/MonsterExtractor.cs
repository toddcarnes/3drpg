// <copyright file="MonsterExtractor.cs" company="toddcarnes">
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
/// Extracts monster definitions from the SRD PDF (pages 254-364).
/// Uses line-based parsing: a monster starts with a GillSans bold name line
/// followed by a "Size type, alignment" line, then stat lines.
/// </summary>
public class MonsterExtractor : BaseExtractor
{
    private static readonly string[] Sizes = { "Tiny", "Small", "Medium", "Large", "Huge", "Gargantuan" };

    private static readonly string[] SectionHeaders =
    {
        "Actions", "Reactions", "Bonus Actions", "Legendary Actions", "Lair Actions", "Traits", "Spellcasting"
    };

    // Entry names are title-case words, optionally followed by a parenthetical, then a period:
    // "Scimitar.", "Regeneration (50 HP).", but NOT "Hide action as a Bonus Action."
    private static readonly Regex EntryNameRegex = new(
        @"^(?<name>(?:[A-Z][A-Za-z'\-]*)(?:\s+[A-Z][A-Za-z'\-]*)*)\s*(?:\([^)]*\))?\.\s*(?<desc>.*)$",
        RegexOptions.Compiled);

    private static readonly Regex SizeTypeLineRegex = new(
        @"^(?<size>Tiny|Small|Medium|Large|Huge|Gargantuan)\s+(?<rest>.+)$",
        RegexOptions.Compiled);

    // Stat-block size lines always carry an alignment after a comma; table rows
    // ("Tiny d4 ...") do not
    private static readonly Regex AlignmentMarkerRegex = new(
        @",\s*(Lawful|Neutral|Chaotic|Evil|Good|Unaligned|Any Alignment)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ArmorClassRegex = new(@"(?:Armor Class|AC)\s+(?<ac>\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HitPointsRegex = new(@"(?:Hit Points|HP)\s+(?<hp>\d+)\s*\((?<dice>[^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SpeedRegex = new(@"Speed\s+(?<speed>\d+)\s*ft\.?", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex AbilityRegex = new(@"\b(?<ability>Str|Strength|De|Dex|Dexterity|Co|Con|Constitution|Int|Intelligence|Wis|WIS|Wisdom|Ch|Cha|Charisma)\s+(?<score>\d+)\s*(?<mod>[+-]\d+)?", RegexOptions.Compiled);

    private static readonly Regex SensesRegex = new(@"Senses\s+(?<senses>.+?)(?:\nLanguages|\nCR\b|\nChallenge|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex LanguagesRegex = new(@"Languages\s+(?<langs>.+?)(?:\nCR\b|\nChallenge|$)", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex ChallengeRegex = new(@"(?:Challenge|CR)\s+(?<cr>\d+(?:/\d+)?)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] DamageTypes =
    {
        "Acid", "Bludgeoning", "Cold", "Fire", "Force", "Lightning", "Necrotic",
        "Piercing", "Poison", "Psychic", "Radiant", "Slashing", "Thunder"
    };

    private static readonly string[] Conditions =
    {
        "Blinded", "Charmed", "Deafened", "Frightened", "Grappled", "Incapacitated",
        "Invisible", "Paralyzed", "Petrified", "Poisoned", "Prone", "Restrained",
        "Stunned", "Unconscious", "Exhaustion"
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="MonsterExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document.</param>
    public MonsterExtractor(PdfDocument document)
        : base(document)
    {
    }

    /// <summary>
    /// Extracts all monsters from the monster section (pages 254-364).
    /// The whole section is processed as one continuous line stream so stat
    /// blocks that span page boundaries are captured whole.
    /// </summary>
    /// <returns>List of extracted monsters.</returns>
    public List<ExtractedMonster> ExtractAll()
    {
        var allLines = new List<PdfLine>();
        for (int p = 254; p <= this.Document.NumberOfPages; p++)
        {
            allLines.AddRange(PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)));
        }

        var starts = FindMonsterStarts(allLines);
        var monsters = new List<ExtractedMonster>();

        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i];
            int end = (i + 1 < starts.Count) ? starts[i + 1] : allLines.Count;
            var monster = this.ParseMonster(allLines, start, end, allLines[start].PageNumber);
            if (monster != null)
            {
                monsters.Add(monster);
            }
        }

        Console.WriteLine($"Extracted {monsters.Count} monsters");
        return monsters;
    }

    /// <summary>
    /// Extracts monsters from a single page.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <returns>List of extracted monsters from the page.</returns>
    public List<ExtractedMonster> ExtractMonstersFromPage(int pageNumber)
    {
        var monsters = new List<ExtractedMonster>();
        var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(pageNumber));

        var starts = FindMonsterStarts(lines);

        for (int i = 0; i < starts.Count; i++)
        {
            int start = starts[i];
            int end = (i + 1 < starts.Count) ? starts[i + 1] : lines.Count;
            var monster = this.ParseMonster(lines, start, end, pageNumber);
            if (monster != null)
            {
                monsters.Add(monster);
            }
        }

        return monsters;
    }

    private static List<int> FindMonsterStarts(List<PdfLine> lines)
    {
        var starts = new List<int>();

        for (int i = 0; i < lines.Count - 1; i++)
        {
            if (!lines[i].IsHeaderLine)
            {
                continue;
            }

            var name = lines[i].Text.Trim();
            if (SectionHeaders.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            // A monster name is followed by "Size type, alignment" — the alignment
            // requirement rejects table rows like the "Hit Dice by Size" table's
            // "Tiny d4 ..." data row, which otherwise looks like a size line
            if (i + 1 < lines.Count
                && SizeTypeLineRegex.IsMatch(lines[i + 1].Text)
                && AlignmentMarkerRegex.IsMatch(lines[i + 1].Text))
            {
                starts.Add(i);
            }
        }

        return starts;
    }

    private ExtractedMonster? ParseMonster(List<PdfLine> lines, int start, int end, int pageNumber)
    {
        var name = lines[start].Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 60)
        {
            return null;
        }

        var bodyLineList = lines.Skip(start + 1).Take(end - start - 1).ToList();
        var bodyLines = bodyLineList.Select(l => l.Text).ToList();
        var body = string.Join("\n", bodyLines);

        // First line: "Size type, alignment"
        var firstLine = bodyLines.FirstOrDefault() ?? string.Empty;
        var sizeMatch = SizeTypeLineRegex.Match(firstLine);
        var size = sizeMatch.Success ? sizeMatch.Groups["size"].Value : ExtractSize(firstLine);
        var typeLine = sizeMatch.Success ? sizeMatch.Groups["rest"].Value : firstLine;
        var type = ExtractType(typeLine);
        var rawAlignment = ExtractAlignment(typeLine);
        var alignment = NormalizeAlignment(rawAlignment);

        var armorClass = ExtractArmorClass(body);
        var (hitPoints, hitDice) = ExtractHP(body);
        var speed = ExtractSpeed(body);
        var abilityScores = ExtractAbilityScores(body);
        var savingThrows = ExtractSavingThrows(body);
        var skills = ExtractSkills(body);
        var senses = ExtractSenses(body);
        var languages = ExtractLanguages(body);
        var challengeRating = ExtractCR(body);
        var resistances = ExtractFieldTypes(body, @"(?:Damage )?Resistances");
        var immunities = ExtractFieldTypes(body, @"(?:Damage )?Immunities");
        var conditionImmunities = ExtractFieldTypes(body, @"Condition Immunities");
        var traits = ExtractTraits(bodyLineList);
        var (actions, reactions, legendaryActions) = ExtractActionSections(bodyLineList);

        var description = $"{size} {type}, {rawAlignment}";

        return new ExtractedMonster(
            Id: NormalizeId(name),
            Name: name,
            Description: description,
            PageNumber: pageNumber,
            Size: size,
            Type: type,
            Alignment: alignment,
            ArmorClass: armorClass,
            HitPoints: hitPoints,
            HitDice: hitDice.Replace(" ", string.Empty).Replace("\u2212", "-").Replace("\u2013", "-"),
            Speed: speed,
            AbilityScores: abilityScores,
            SavingThrows: savingThrows,
            Skills: skills,
            Resistances: resistances,
            Immunities: immunities,
            ConditionImmunities: conditionImmunities,
            Senses: senses,
            Languages: languages,
            ChallengeRating: challengeRating,
            Traits: traits,
            Actions: actions,
            Reactions: reactions.Count > 0 ? reactions : null,
            LegendaryActions: legendaryActions.Count > 0 ? legendaryActions : null,
            Spellcasting: null);
    }

    /// <summary>
    /// Normalizes alignment text to the schema format ("Chaotic Neutral" → "ChaoticNeutral").
    /// </summary>
    private static string NormalizeAlignment(string alignment)
    {
        if (string.IsNullOrWhiteSpace(alignment))
        {
            return "Unaligned";
        }

        // Remove spaces between alignment words: "Chaotic Neutral" → "ChaoticNeutral"
        var compact = Regex.Replace(alignment.Trim(), @"\s+", string.Empty);
        return compact.Length > 0 ? char.ToUpper(compact[0]) + compact[1..] : "Unaligned";
    }

    private static string ExtractSize(string text)
    {
        foreach (var size in Sizes)
        {
            if (Regex.IsMatch(text, $@"\b{size}\b", RegexOptions.IgnoreCase))
            {
                return size;
            }
        }

        return "Medium";
    }

    private static string ExtractType(string text)
    {
        var types = new[]
        {
            "Aberration", "Beast", "Celestial", "Construct", "Dragon", "Elemental", "Fey",
            "Fiend", "Giant", "Humanoid", "Monstrosity", "Ooze", "Plant", "Undead"
        };

        foreach (var type in types)
        {
            if (Regex.IsMatch(text, $@"\b{type}\b", RegexOptions.IgnoreCase))
            {
                return type;
            }
        }

        return "Beast";
    }

    private static string ExtractAlignment(string text)
    {
        var match = Regex.Match(text, @"\b(lawful|neutral|chaotic)\s+(good|neutral|evil)\b", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return char.ToUpper(match.Groups[1].Value[0]) + match.Groups[1].Value[1..]
                + " " + char.ToUpper(match.Groups[2].Value[0]) + match.Groups[2].Value[1..];
        }

        // Single-word alignment (5.2.1 stat blocks: "Humanoid, Neutral")
        match = Regex.Match(text, @"\b(unaligned|any alignment|neutral|lawful|chaotic)\s*$", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            var word = match.Groups[1].Value;
            return word.Equals("any alignment", StringComparison.OrdinalIgnoreCase)
                ? "Any Alignment"
                : char.ToUpper(word[0]) + word[1..];
        }

        return "Unaligned";
    }

    private static int ExtractArmorClass(string body)
    {
        var match = ArmorClassRegex.Match(body);
        return match.Success ? int.Parse(match.Groups["ac"].Value) : 10;
    }

    private static (int HP, string HitDice) ExtractHP(string body)
    {
        var match = HitPointsRegex.Match(body);
        if (match.Success)
        {
            return (int.Parse(match.Groups["hp"].Value), match.Groups["dice"].Value.Trim());
        }

        return (1, "1d4");
    }

    private static int ExtractSpeed(string body)
    {
        var match = SpeedRegex.Match(body);
        return match.Success ? int.Parse(match.Groups["speed"].Value) : 30;
    }

    private static ExtractedAbilityScores ExtractAbilityScores(string body)
    {
        var abilities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in AbilityRegex.Matches(body))
        {
            var key = match.Groups["ability"].Value.ToLowerInvariant() switch
            {
                "str" or "strength" => "str",
                "de" or "dex" or "dexterity" => "dex",
                "co" or "con" or "constitution" => "con",
                "int" or "intelligence" => "int",
                "wis" or "wisdom" => "wis",
                "ch" or "cha" or "charisma" => "cha",
                _ => string.Empty
            };

            if (!string.IsNullOrEmpty(key))
            {
                abilities[key] = int.Parse(match.Groups["score"].Value);
            }
        }

        return new ExtractedAbilityScores(
            Strength: abilities.GetValueOrDefault("str", 10),
            Dexterity: abilities.GetValueOrDefault("dex", 10),
            Constitution: abilities.GetValueOrDefault("con", 10),
            Intelligence: abilities.GetValueOrDefault("int", 10),
            Wisdom: abilities.GetValueOrDefault("wis", 10),
            Charisma: abilities.GetValueOrDefault("cha", 10));
    }

    /// <summary>
    /// Parses "Saving Throws" stat lines, mapping abbreviated ability names to
    /// the schema's full capitalized names.
    /// </summary>
    private static Dictionary<string, int> ExtractSavingThrows(string body)
    {
        var saves = new Dictionary<string, int>(StringComparer.Ordinal);

        var match = Regex.Match(body, @"Saving Throws\s+([^\n]+)", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return saves;
        }

        foreach (Match entry in Regex.Matches(match.Groups[1].Value, @"([A-Za-z]+)\s*([+-]\d+)"))
        {
            var key = entry.Groups[1].Value.ToLowerInvariant() switch
            {
                "str" or "strength" => "Strength",
                "dex" or "dexterity" => "Dexterity",
                "con" or "constitution" => "Constitution",
                "int" or "intelligence" => "Intelligence",
                "wis" or "wisdom" => "Wisdom",
                "cha" or "charisma" => "Charisma",
                _ => string.Empty
            };

            if (!string.IsNullOrEmpty(key) && int.TryParse(entry.Groups[2].Value, out var mod))
            {
                saves[key] = mod;
            }
        }

        return saves;
    }

    /// <summary>
    /// Parses "Skills" stat lines like "Skills Acrobatics +7, Perception +6, Stealth +10".
    /// </summary>
    private static Dictionary<string, int> ExtractSkills(string body)
    {
        var skills = new Dictionary<string, int>(StringComparer.Ordinal);

        var match = Regex.Match(body, @"^Skills\s+([^\n]+)", RegexOptions.Multiline);
        if (!match.Success)
        {
            return skills;
        }

        foreach (Match entry in Regex.Matches(match.Groups[1].Value, @"([A-Za-z]+)\s*([+-]\d+)"))
        {
            var key = entry.Groups[1].Value;
            if (Regex.IsMatch(key, @"^[a-zA-Z]+$") && int.TryParse(entry.Groups[2].Value, out var mod))
            {
                skills[key] = mod;
            }
        }

        return skills;
    }

    private ExtractedSenses ExtractSenses(string body)
    {
        int passivePerception = 10;
        int? darkvision = null;
        int? blindsight = null;
        int? truesight = null;

        var match = SensesRegex.Match(body);
        if (match.Success)
        {
            var sensesText = match.Groups["senses"].Value;

            var ppMatch = Regex.Match(sensesText, @"passive Perception\s+(\d+)", RegexOptions.IgnoreCase);
            if (ppMatch.Success)
            {
                passivePerception = int.Parse(ppMatch.Groups[1].Value);
            }

            var dvMatch = Regex.Match(sensesText, @"darkvision\s+(\d+)\s*ft", RegexOptions.IgnoreCase);
            if (dvMatch.Success)
            {
                darkvision = int.Parse(dvMatch.Groups[1].Value);
            }

            var bsMatch = Regex.Match(sensesText, @"blindsight\s+(\d+)\s*ft", RegexOptions.IgnoreCase);
            if (bsMatch.Success)
            {
                blindsight = int.Parse(bsMatch.Groups[1].Value);
            }

            var tsMatch = Regex.Match(sensesText, @"truesight\s+(\d+)\s*ft", RegexOptions.IgnoreCase);
            if (tsMatch.Success)
            {
                truesight = int.Parse(tsMatch.Groups[1].Value);
            }
        }

        return new ExtractedSenses(passivePerception, darkvision, blindsight, truesight);
    }

    private static List<string> ExtractLanguages(string body)
    {
        var match = LanguagesRegex.Match(body);
        if (!match.Success)
        {
            return new List<string>();
        }

        var langText = match.Groups["langs"].Value;

        if (langText.Trim().Equals("—", StringComparison.Ordinal) || langText.Trim().Equals("-", StringComparison.Ordinal))
        {
            return new List<string>();
        }

        return langText
            .Split(new[] { ',', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.Contains("understand", StringComparison.OrdinalIgnoreCase) && !l.Contains("speak", StringComparison.OrdinalIgnoreCase) || !l.Contains("(", StringComparison.Ordinal))
            .Where(l => !l.Contains("telepathy", StringComparison.OrdinalIgnoreCase) || l.Contains("("))
            .Select(l => l.Contains("(") ? l[..l.IndexOf('(')].Trim() : l)
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();
    }

    private static string ExtractCR(string body)
    {
        var match = ChallengeRegex.Match(body);
        return match.Success ? match.Groups["cr"].Value : "0";
    }

    private static List<string> ExtractFieldTypes(string body, string fieldPattern)
    {
        var match = Regex.Match(body, $"{fieldPattern}\\s+([^\\n]+)", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return new List<string>();
        }

        var fieldText = match.Groups[1].Value;
        if (fieldText.Trim().Equals("—", StringComparison.Ordinal))
        {
            return new List<string>();
        }

        if (fieldText.Contains("anything", StringComparison.OrdinalIgnoreCase) || fieldText.Contains("all ", StringComparison.OrdinalIgnoreCase))
        {
            return new List<string> { "Everything" };
        }

        var isConditionField = fieldPattern.Contains("Condition", StringComparison.Ordinal);
        var candidates = isConditionField ? Conditions : DamageTypes;
        return candidates.Where(t => Regex.IsMatch(fieldText, $@"\b{t}\b", RegexOptions.IgnoreCase)).ToList();
    }

    private static List<ExtractedTrait> ExtractTraits(List<PdfLine> bodyLineList)
    {
        var traits = new List<ExtractedTrait>();
        bool inTraits = false;
        ExtractedTrait? current = null;

        foreach (var pdfLine in bodyLineList)
        {
            // Header-font lines are stat-block furniture (next monster's name,
            // ability-table fragments); never trait content
            if (pdfLine.IsHeaderLine)
            {
                continue;
            }

            var line = pdfLine.Text;

            if (SectionHeaders.Contains(line.Trim(), StringComparer.OrdinalIgnoreCase) && line.Trim().Length < 25)
            {
                if (current != null)
                {
                    traits.Add(current);
                    current = null;
                }

                inTraits = line.Trim().Equals("Traits", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (!inTraits)
            {
                continue;
            }

            // Trait entries start with a title-case name ending in a period. A match
            // while the current description ends mid-sentence is a continuation line
            // that happens to look like an entry (e.g. "Acid Arrow (level 3
            // version)." finishing Multiattack's sentence), not a new trait.
            var match = EntryNameRegex.Match(line);
            if (match.Success && !(current != null && EndsMidSentence(current.Description)))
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
            }
            else if (current != null && !string.IsNullOrWhiteSpace(line))
            {
                // Wrapped continuation line: append with hyphen repair
                current = current with
                {
                    Description = PdfUtils.JoinLines(new[] { current.Description, line })
                };
            }
        }

        if (current != null)
        {
            traits.Add(current);
        }

        return traits;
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
    /// Extracts the Actions, Bonus Actions, Reactions, and Legendary Actions
    /// sections from a stat block body.
    /// </summary>
    private static (List<ExtractedAction> Actions, List<ExtractedAction> Reactions, List<ExtractedAction> LegendaryActions) ExtractActionSections(List<PdfLine> bodyLineList)
    {
        var actions = new List<ExtractedAction>();
        var reactions = new List<ExtractedAction>();
        var legendaryActions = new List<ExtractedAction>();

        string section = string.Empty; // "", "Actions", "Bonus Actions", "Reactions", "Legendary Actions"
        ExtractedAction? current = null;

        void Flush()
        {
            if (current == null)
            {
                return;
            }

            switch (section)
            {
                case "Reactions":
                    reactions.Add(current);
                    break;
                case "Legendary Actions":
                    legendaryActions.Add(current);
                    break;
                default:
                    actions.Add(current);
                    break;
            }

            current = null;
        }

        foreach (var pdfLine in bodyLineList)
        {
            // Header-font lines are stat-block furniture (next monster's name,
            // ability-table fragments); never action content
            if (pdfLine.IsHeaderLine)
            {
                continue;
            }

            var line = pdfLine.Text;
            var trimmed = line.Trim();

            if (trimmed.Length < 25 && SectionHeaders.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            {
                Flush();
                section = trimmed switch
                {
                    _ when trimmed.Equals("Actions", StringComparison.OrdinalIgnoreCase) => "Actions",
                    _ when trimmed.Equals("Bonus Actions", StringComparison.OrdinalIgnoreCase) => "Bonus Actions",
                    _ when trimmed.Equals("Reactions", StringComparison.OrdinalIgnoreCase) => "Reactions",
                    _ when trimmed.Equals("Legendary Actions", StringComparison.OrdinalIgnoreCase) => "Legendary Actions",
                    _ => string.Empty
                };
                continue;
            }

            // Traits and other non-action sections end action collection
            if (trimmed.Length < 25 && (trimmed.Equals("Traits", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("Spellcasting", StringComparison.OrdinalIgnoreCase)))
            {
                Flush();
                section = string.Empty;
                continue;
            }

            if (section is "" or "Traits" or "Spellcasting")
            {
                continue;
            }

            // An entry-name match while the current description ends mid-sentence is
            // a continuation line that looks like an entry (e.g. "Acid Arrow (level 3
            // version)." finishing Multiattack's sentence), not a new action
            var match = EntryNameRegex.Match(line);
            if (match.Success && !(current != null && EndsMidSentence(current.Description)))
            {
                Flush();

                var actionName = match.Groups["name"].Value.Trim();
                var actionType = section switch
                {
                    "Bonus Actions" => "BonusAction",
                    "Reactions" => "Reaction",
                    "Legendary Actions" => "Special",
                    _ => "Action"
                };

                current = new ExtractedAction(
                    Id: NormalizeId(actionName),
                    Name: actionName,
                    Description: match.Groups["desc"].Value.Trim(),
                    Type: actionType,
                    Recharge: null,
                    Attack: null,
                    Effect: null);
            }
            else if (current != null && !string.IsNullOrWhiteSpace(line))
            {
                // Wrapped continuation line: append with hyphen repair
                current = current with
                {
                    Description = PdfUtils.JoinLines(new[] { current.Description, line })
                };
            }
        }

        Flush();
        return (actions, reactions, legendaryActions);
    }
}
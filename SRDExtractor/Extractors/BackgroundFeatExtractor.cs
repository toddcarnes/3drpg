// <copyright file="BackgroundFeatExtractor.cs" company="toddcarnes">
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
/// Extracts backgrounds and feats from the SRD PDF using line-based matching.
/// </summary>
public class BackgroundFeatExtractor : BaseExtractor
{
    // SRD 5.2.1 includes exactly these four backgrounds (page 83)
    private static readonly string[] BackgroundNames =
    {
        "Acolyte", "Criminal", "Sage", "Soldier"
    };

    // SRD 5.2.1 feat list (pages 87-89)
    private static readonly string[] FeatNames =
    {
        // Origin feats
        "Alert", "Magic Initiate", "Savage Attacker", "Skilled",
        // General feats
        "Ability Score Improvement", "Grappler",
        // Fighting Style feats
        "Archery", "Defense", "Great Weapon Fighting", "Two-Weapon Fighting",
        // Epic Boon feats
        "Boon of Combat Prowess", "Boon of Dimensional Travel", "Boon of Fate",
        "Boon of Irresistible Offense", "Boon of Spell Recall", "Boon of the Night Spirit",
        "Boon of Truesight"
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="BackgroundFeatExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document.</param>
    public BackgroundFeatExtractor(PdfDocument document)
        : base(document)
    {
    }

    /// <summary>
    /// Extracts all backgrounds from the SRD PDF.
    /// </summary>
    /// <returns>List of extracted backgrounds.</returns>
    public List<ExtractedBackground> ExtractBackgrounds()
    {
        var backgrounds = new List<ExtractedBackground>();

        foreach (var name in BackgroundNames)
        {
            var section = this.FindSection(name, 83, 84);
            if (section != null)
            {
                var background = this.ParseBackground(name, section.Value.PageNumber, section.Value.Lines);
                if (background != null)
                {
                    backgrounds.Add(background);
                }
            }
            else
            {
                Console.WriteLine($"  Background not found: {name}");
            }
        }

        return backgrounds;
    }

    /// <summary>
    /// Extracts all feats from the SRD PDF.
    /// </summary>
    /// <returns>List of extracted feats.</returns>
    public List<ExtractedFeat> ExtractFeats()
    {
        var feats = new List<ExtractedFeat>();

        foreach (var name in FeatNames)
        {
            var section = this.FindSection(name, 87, 89);
            if (section != null)
            {
                var feat = this.ParseFeat(name, section.Value.PageNumber, section.Value.Lines);
                if (feat != null)
                {
                    feats.Add(feat);
                }
            }
            else
            {
                Console.WriteLine($"  Feat not found: {name}");
            }
        }

        return feats;
    }

    private (int PageNumber, List<string> Lines)? FindSection(string name, int startPage, int endPage)
    {
        // Build one continuous line stream across the page range so sections that
        // cross page boundaries (feats run pp87-89) are captured whole
        var allLines = new List<(int Page, PdfLine Line)>();
        for (int p = startPage; p <= endPage && p <= this.Document.NumberOfPages; p++)
        {
            foreach (var line in PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p)))
            {
                allLines.Add((p, line));
            }
        }

        var normalizedTarget = NormalizeName(name);

        for (int i = 0; i < allLines.Count; i++)
        {
            if (!allLines[i].Line.IsHeaderLine)
            {
                continue;
            }

            if (!NormalizeName(allLines[i].Line.Text).Equals(normalizedTarget, StringComparison.Ordinal))
            {
                continue;
            }

            // Collect body lines until the next header line
            var body = new List<string>();
            for (int j = i + 1; j < allLines.Count; j++)
            {
                if (allLines[j].Line.IsHeaderLine)
                {
                    break;
                }

                body.Add(allLines[j].Line.Text);
            }

            return (allLines[i].Page, body);
        }

        return null;
    }

    private static string NormalizeName(string text)
    {
        return Regex.Replace(text.ToLowerInvariant(), @"[^a-z0-9]", string.Empty);
    }

    private ExtractedBackground? ParseBackground(string name, int pageNumber, List<string> bodyLines)
    {
        var text = string.Join("\n", bodyLines);

        // 5.2.1 backgrounds grant +1 to three ability scores and one origin feat
        var abilityScores = ExtractColonField(text, "Ability Scores");
        var feat = ExtractBackgroundFeat(text);
        var skillProficiencies = ExtractListField(text, "Skill Proficiencies");

        // SRD 5.2.1 backgrounds use the singular label "Tool Proficiency:"
        var toolProficiencies = ExtractListField(text, @"Tool Proficienc(?:y|ies)");
        var languages = ExtractListField(text, "Languages");
        var equipment = ExtractEquipmentField(bodyLines);
        var feature = ExtractBackgroundFeature(name, feat);
        var description = ExtractDescription(bodyLines);

        if (description is null && skillProficiencies.Count == 0 && equipment.Count == 0)
        {
            return null;
        }

        return new ExtractedBackground(
            Id: NormalizeId(name),
            Name: name,
            Description: description ?? $"Background: {name}",
            PageNumber: pageNumber,
            AbilityScores: abilityScores,
            Feat: feat,
            SkillProficiencies: skillProficiencies,
            ToolProficiencies: toolProficiencies,
            Languages: languages,
            Feature: feature,
            StartingEquipment: equipment);
    }

    /// <summary>
    /// Captures the multi-line Equipment field (the list wraps across lines, e.g.
    /// "Equipment: Choose A or B: (A) Calligrapher's Supplies, / Book (prayers),
    /// Holy Symbol, … Robe, 8 GP; or (B) 50 GP") and returns one entry per choice.
    /// </summary>
    private static List<string> ExtractEquipmentField(List<string> bodyLines)
    {
        var captured = new List<string>();
        var nextFieldRegex = new Regex(@"^(Ability Scores|Feat|Skill Proficienc|Tool Proficienc|Languages|Suggested)", RegexOptions.IgnoreCase);
        var capturing = false;

        foreach (var raw in bodyLines)
        {
            var line = raw.Trim();

            if (!capturing && Regex.IsMatch(line, @"^(Other )?Equipment\s*:"))
            {
                capturing = true;
                var rest = Regex.Replace(line, @"^(Other )?Equipment\s*:\s*", string.Empty);
                if (rest.Length > 0)
                {
                    captured.Add(rest);
                }

                continue;
            }

            if (capturing)
            {
                if (line.Length == 0 || nextFieldRegex.IsMatch(line))
                {
                    break;
                }

                captured.Add(line);
            }
        }

        if (captured.Count == 0)
        {
            return new List<string>();
        }

        var full = PdfUtils.JoinLines(captured);

        // "(A) …, Robe, 8 GP; or (B) 50 GP" → one entry per choice
        return full
            .Split(';')
            .Select(c => c.Trim().TrimStart(',').Trim())
            .Select(c => Regex.Replace(c, @"^or\s+", string.Empty))
            .Where(c => c.Length > 0)
            .ToList();
    }

    /// <summary>
    /// The background's feature IS its origin feat in 5.2.1; reference it so the
    /// field is meaningful instead of a placeholder.
    /// </summary>
    private static ExtractedFeature ExtractBackgroundFeature(string name, string feat)
    {
        if (!string.IsNullOrWhiteSpace(feat))
        {
            return new ExtractedFeature(
                Id: $"{NormalizeId(name)}-origin-feat",
                Name: feat,
                Description: $"Origin feat: {feat}. See the feat entry for its full benefits.",
                Type: "Passive");
        }

        return new ExtractedFeature(
            Id: NormalizeId($"{name}-feature"),
            Name: $"{name} Feature",
            Description: $"Background feature: {name}",
            Type: "Passive");
    }

    private static string? ExtractDescription(List<string> bodyLines)
    {
        var desc = bodyLines
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        return desc.Count > 0 ? PdfUtils.JoinLines(desc) : null;
    }

    /// <summary>
    /// Extracts a colon-delimited list field ("Ability Scores: Constitution,
    /// Intelligence, Wisdom"). The colon is required so sidebar prose listing the
    /// same part names without a colon cannot match.
    /// </summary>
    private static List<string> ExtractColonField(string text, string fieldLabel)
    {
        var match = Regex.Match(text, $"{fieldLabel}:\\s*([^\\n]+)");
        if (!match.Success)
        {
            return new List<string>();
        }

        return match.Groups[1].Value
            .Split(new[] { ",", " and " }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();
    }

    /// <summary>
    /// Extracts the background's origin feat ("Feat: Magic Initiate (Cleric)
    /// (see "Feats")" → "Magic Initiate (Cleric)"), dropping the cross-reference.
    /// </summary>
    private static string ExtractBackgroundFeat(string text)
    {
        var match = Regex.Match(text, @"Feat:\s*([^\n]+)");
        if (!match.Success)
        {
            return string.Empty;
        }

        return Regex.Replace(match.Groups[1].Value, @"\s*\(see[^)]*\)\s*$", string.Empty).Trim();
    }

    private ExtractedFeat? ParseFeat(string name, int pageNumber, List<string> bodyLines)
    {
        var text = string.Join("\n", bodyLines);
        var prereqs = ExtractFeatPrereqs(text);

        var benefits = new List<ExtractedFeature>
        {
            new(
                Id: NormalizeId($"{name}-benefit"),
                Name: name,
                Description: CleanDescription(text),
                Type: "Passive")
        };

        if (string.IsNullOrWhiteSpace(CleanDescription(text)))
        {
            return null;
        }

        return new ExtractedFeat(
            Id: NormalizeId(name),
            Name: name,
            Description: CleanDescription(text),
            PageNumber: pageNumber,
            Prerequisites: prereqs,
            Benefits: benefits);
    }

    private static List<string> ExtractListField(string text, string fieldLabel)
    {
        var match = Regex.Match(text, $"{fieldLabel}[:\\s]+([^\\n]+)", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return new List<string>();
        }

        return match.Groups[1].Value
            .Split(new[] { ",", " and ", " or " }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();
    }

    private static string CleanDescription(string text)
    {
        var lines = text.Split('\n')
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Where(l => !Regex.IsMatch(l, @"^(Prerequisite|Category|Repeatable)[:\s]", RegexOptions.IgnoreCase))
            .Where(l => !l.EndsWith("Feat", StringComparison.Ordinal));

        return PdfUtils.JoinLines(lines);
    }

    private static Dictionary<string, int> ExtractFeatPrereqs(string text)
    {
        var prereqs = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var match = Regex.Match(text, @"Prerequisite[:\s]*([^\n)]+)", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return prereqs;
        }

        var prereqText = match.Groups[1].Value;

        // Ability score prerequisites: "Strength or Dexterity 13+"
        foreach (Match abilityMatch in Regex.Matches(
            prereqText,
            @"(Strength|Dexterity|Constitution|Intelligence|Wisdom|Charisma)\s+(\d+)\+?",
            RegexOptions.IgnoreCase))
        {
            prereqs[abilityMatch.Groups[1].Value] = int.Parse(abilityMatch.Groups[2].Value);
        }

        return prereqs;
    }
}
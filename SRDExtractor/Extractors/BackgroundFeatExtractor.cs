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
        // SRD 5.2.1 backgrounds list three ability scores and one origin feat
        var fields = ExtractBackgroundFields(bodyLines);
        var abilityScores = SplitFieldList(fields.GetValueOrDefault("Ability Scores"));
        var feat = CleanCrossReference(fields.GetValueOrDefault("Feat") ?? string.Empty);
        var skillProficiencies = SplitFieldList(fields.GetValueOrDefault("Skill Proficiencies"));

        // SRD 5.2.1 backgrounds use the singular label "Tool Proficiency:"
        var toolText = CleanCrossReference(fields.GetValueOrDefault("Tool Proficiency") ?? string.Empty);
        var toolProficiencies = string.IsNullOrWhiteSpace(toolText)
            ? new List<string>()
            : new List<string> { toolText };
        var languages = SplitFieldList(fields.GetValueOrDefault("Languages"));
        var equipment = StartingEquipmentParser.Parse(fields.GetValueOrDefault("Equipment"));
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
    /// Captures the background's run-in fields (Ability Scores, Feat, Skill
    /// Proficiencies, Tool Proficiency, Equipment) across wrapped lines until
    /// the next field label.
    /// </summary>
    private static Dictionary<string, string> ExtractBackgroundFields(List<string> bodyLines)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var labelRegex = new Regex(
            @"^(?<label>Ability Scores|Feat|Skill Proficienc(?:y|ies)|Tool Proficienc(?:y|ies)|Languages|Equipment)\s*:\s*(?<value>.*)$",
            RegexOptions.IgnoreCase);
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

        foreach (var raw in bodyLines)
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var match = labelRegex.Match(line);
            if (match.Success)
            {
                Flush();
                var label = match.Groups["label"].Value;
                current = label.StartsWith("Ability", StringComparison.OrdinalIgnoreCase) ? "Ability Scores"
                    : label.StartsWith("Feat", StringComparison.OrdinalIgnoreCase) ? "Feat"
                    : label.StartsWith("Skill", StringComparison.OrdinalIgnoreCase) ? "Skill Proficiencies"
                    : label.StartsWith("Tool", StringComparison.OrdinalIgnoreCase) ? "Tool Proficiency"
                    : label.StartsWith("Language", StringComparison.OrdinalIgnoreCase) ? "Languages"
                    : "Equipment";
                var value = match.Groups["value"].Value.Trim();
                if (value.Length > 0)
                {
                    parts.Add(value);
                }

                continue;
            }

            if (current != null && line.Any(char.IsLetterOrDigit))
            {
                parts.Add(line);
            }
        }

        Flush();
        return fields;
    }

    private static List<string> SplitFieldList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new List<string>();
        }

        return value
            .Split(new[] { ",", " and ", " or " }, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim().TrimEnd('.'))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();
    }

    private static string CleanCrossReference(string text)
    {
        return Regex.Replace(text, @"\s*\(see\s+[^)]*\)\s*$", string.Empty, RegexOptions.IgnoreCase).Trim();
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
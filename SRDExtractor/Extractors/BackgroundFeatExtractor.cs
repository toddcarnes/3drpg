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
        var normalizedTarget = NormalizeName(name);

        for (int p = startPage; p <= endPage && p <= this.Document.NumberOfPages; p++)
        {
            var lines = PdfUtils.GetLinesInReadingOrder(this.Document.GetPage(p));

            for (int i = 0; i < lines.Count; i++)
            {
                if (!lines[i].IsHeaderLine)
                {
                    continue;
                }

                if (!NormalizeName(lines[i].Text).Equals(normalizedTarget, StringComparison.Ordinal))
                {
                    continue;
                }

                // Collect body lines until the next header line
                var body = new List<string>();
                for (int j = i + 1; j < lines.Count; j++)
                {
                    if (lines[j].IsHeaderLine)
                    {
                        break;
                    }

                    body.Add(lines[j].Text);
                }

                return (p, body);
            }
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
        var equipment = ExtractEquipment(text);
        var feature = ExtractBackgroundFeature(name, bodyLines);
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
            Description: $"Feat: {name}",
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

    private static List<string> ExtractEquipment(string text)
    {
        var match = Regex.Match(text, @"(?:Starting )?Equipment[:\s]+([^\n]+)", RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return new List<string>();
        }

        return match.Groups[1].Value
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim())
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .ToList();
    }

    private static ExtractedFeature ExtractBackgroundFeature(string name, List<string> bodyLines)
    {
        // Feature name is typically a line right after "Feature" label, or first bold-ish phrase
        for (int i = 0; i < bodyLines.Count; i++)
        {
            var line = bodyLines[i];
            if (line.Contains("Feature", StringComparison.OrdinalIgnoreCase) && line.Length < 60)
            {
                var afterLabel = Regex.Replace(line, @"^.*?Feature[:\s]*", string.Empty, RegexOptions.IgnoreCase).Trim();
                var featureName = !string.IsNullOrWhiteSpace(afterLabel) ? afterLabel : (i + 1 < bodyLines.Count ? bodyLines[i + 1].Trim() : $"{name} Feature");

                var descLines = new List<string>();
                for (int j = i + 1; j < bodyLines.Count && descLines.Count < 5; j++)
                {
                    if (Regex.IsMatch(bodyLines[j], @"^(Skill|Tool|Languages|Equipment|Suggested)", RegexOptions.IgnoreCase))
                    {
                        break;
                    }

                    descLines.Add(bodyLines[j]);
                }

                return new ExtractedFeature(
                    Id: NormalizeId(featureName),
                    Name: featureName.TrimEnd('.'),
                    Description: PdfUtils.JoinLines(descLines),
                    Type: "Passive");
            }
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
            .Take(6)
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        return desc.Count > 0 ? PdfUtils.JoinLines(desc) : null;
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
// <copyright file="Program.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace SRDExtractor;

using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using SRDExtractor.Extractors;
using SRDExtractor.Models;

/// <summary>
/// SRD 5.2.1 Data Extractor - Parses the official PDF into structured JSON.
/// </summary>
internal static class Program
{
    private static readonly string PdfPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "docs", "reference", "SRD_CC_v5.2.1.pdf"));
    private static readonly string OutputRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Content"));

    // Schema-compliant serialization: camelCase property names, nulls omitted,
    // PageNumber excluded via [JsonIgnore] on the model
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>
    /// Main entry point.
    /// </summary>
    /// <param name="args">Command line arguments.</param>
    /// <returns>Exit code.</returns>
    public static async Task<int> Main(string[] args)
    {
        var extractType = args.Length > 0 ? args[0] : "all";
        var outputDir = args.Length > 1 ? args[1] : OutputRoot;

        Console.WriteLine("SRD 5.2.1 Data Extractor");
        Console.WriteLine($"PDF: {PdfPath}");
        Console.WriteLine($"Output: {outputDir}");
        Console.WriteLine($"Mode: {extractType}");

        if (!File.Exists(PdfPath))
        {
            Console.Error.WriteLine($"PDF not found: {PdfPath}");
            return 1;
        }

        try
        {
            using var document = PdfDocument.Open(PdfPath);
            Console.WriteLine($"PDF loaded: {document.NumberOfPages} pages");

            switch (extractType.ToLowerInvariant())
            {
                case "classes":
                    await ExtractClasses(document);
                    break;
                case "spells":
                    await ExtractSpells(document);
                    break;
                case "monsters":
                    await ExtractMonsters(document);
                    break;
                case "species":
                    await ExtractSpecies(document);
                    break;
                case "items":
                    await ExtractItems(document);
                    break;
                case "backgrounds":
                    await ExtractBackgrounds(document);
                    break;
                case "feats":
                    await ExtractFeats(document);
                    break;
                case "core":
                    await ExtractCore(document);
                    break;
                case "debug":
                    DebugPage(document, args.Length > 1 ? int.Parse(args[1]) : 107);
                    break;
                case "debugfull":
                    DebugFullPage(document, args.Length > 1 ? int.Parse(args[1]) : 91);
                    break;
                case "debugwords":
                    DebugWords(document, int.Parse(args[1]), args.Length > 2 ? args[2] : string.Empty);
                    break;
                case "all":
                default:
                    await ExtractAll(document);
                    break;
            }

            Console.WriteLine("\nExtraction complete!");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fatal error: {ex}");
            return 1;
        }
    }

    private static void DebugPage(PdfDocument document, int pageNumber)
    {
        Console.WriteLine($"\n--- Debug: page {pageNumber} lines ---");
        var lines = SRDExtractor.Utils.PdfUtils.GetLinesInReadingOrder(document.GetPage(pageNumber));
        foreach (var line in lines)
        {
            var marker = line.IsHeaderLine ? "H" : " ";
            Console.WriteLine($"  [{marker}] {line.Text}");
        }
    }

    private static void DebugFullPage(PdfDocument document, int pageNumber)
    {
        Console.WriteLine($"\n--- Debug full-width: page {pageNumber} ---");
        var lines = SRDExtractor.Utils.PdfUtils.GetFullWidthLines(document.GetPage(pageNumber));
        foreach (var line in lines)
        {
            Console.WriteLine($"  {line.Text}");
        }
    }

    private static void DebugWords(PdfDocument document, int pageNumber, string filter)
    {
        Console.WriteLine($"\n--- Debug words: page {pageNumber} (filter: {filter}) ---");
        var words = document.GetPage(pageNumber).GetWords()
            .OrderByDescending(w => w.BoundingBox.Top)
            .ThenBy(w => w.BoundingBox.Left);

        foreach (var word in words)
        {
            if (filter.Length > 0 && !word.Text.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var fontDetails = word.Letters.FirstOrDefault()?.FontDetails;
            Console.WriteLine(
                $"  '{word.Text}' x={word.BoundingBox.Left:F0} y={word.BoundingBox.Top:F0} " +
                $"h={word.Letters.FirstOrDefault()?.BoundingBox.Height:F1} " +
                $"font={word.FontName} bold={fontDetails?.IsBold}");
        }
    }

    private static async Task ExtractAll(PdfDocument document)
    {
        Console.WriteLine("\n=== FULL SRD 5.2.1 EXTRACTION ===");

        await ExtractClasses(document);
        await ExtractSpecies(document);
        await ExtractSpells(document);
        await ExtractMonsters(document);
        await ExtractItems(document);
        await ExtractBackgrounds(document);
        await ExtractFeats(document);

        Console.WriteLine("\nFull extraction complete!");
    }

    private static async Task ExtractCore(PdfDocument document)
    {
        Console.WriteLine("\n=== Extracting Core Content (classes + species) ===");

        await ExtractClasses(document);
        await ExtractSpecies(document);

        Console.WriteLine("\nCore extraction complete!");
    }

    private static async Task ExtractClasses(PdfDocument document)
    {
        Console.WriteLine("\n--- Extracting Classes ---");
        var extractor = new ClassExtractor(document);
        var classes = extractor.ExtractAll();

        var outputDir = Path.Combine(OutputRoot, "Classes");
        Directory.CreateDirectory(outputDir);

        foreach (var cls in classes)
        {
            var json = JsonSerializer.Serialize(cls, JsonOptions);
            var path = Path.Combine(outputDir, $"{cls.Id}.json");
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"  Saved: {cls.Name} ({cls.Id})");
        }
    }

    private static async Task ExtractSpecies(PdfDocument document)
    {
        Console.WriteLine("\n--- Extracting Species ---");
        var extractor = new SpeciesExtractor(document);
        var species = extractor.ExtractAll();

        var outputDir = Path.Combine(OutputRoot, "Species");
        Directory.CreateDirectory(outputDir);

        foreach (var entry in species)
        {
            var json = JsonSerializer.Serialize(entry, JsonOptions);
            var path = Path.Combine(outputDir, $"{entry.Id}.json");
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"  Saved: {entry.Name} ({entry.Id})");
        }
    }

    private static async Task ExtractSpells(PdfDocument document)
    {
        Console.WriteLine("\n--- Extracting All Spells ---");
        var extractor = new SpellExtractor(document);
        var spells = extractor.ExtractAll();

        var outputDir = Path.Combine(OutputRoot, "Spells");
        Directory.CreateDirectory(outputDir);

        foreach (var spell in spells)
        {
            var json = JsonSerializer.Serialize(spell, JsonOptions);
            var path = Path.Combine(outputDir, $"{spell.Id}.json");
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"  Saved: {spell.Name} ({spell.Id})");
        }

        Console.WriteLine($"  Total spells extracted: {spells.Count}");
    }

    private static async Task ExtractMonsters(PdfDocument document)
    {
        Console.WriteLine("\n--- Extracting All Monsters ---");
        var extractor = new MonsterExtractor(document);
        var monsters = extractor.ExtractAll();

        var outputDir = Path.Combine(OutputRoot, "Monsters");
        Directory.CreateDirectory(outputDir);

        foreach (var monster in monsters)
        {
            var json = JsonSerializer.Serialize(monster, JsonOptions);
            var path = Path.Combine(outputDir, $"{monster.Id}.json");
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"  Saved: {monster.Name} ({monster.Id})");
        }

        Console.WriteLine($"  Total monsters extracted: {monsters.Count}");
    }

    private static async Task ExtractItems(PdfDocument document)
    {
        Console.WriteLine("\n--- Extracting Items ---");
        var extractor = new ItemExtractor(document);
        var items = extractor.ExtractAll();

        var outputDir = Path.Combine(OutputRoot, "Items");
        Directory.CreateDirectory(outputDir);

        foreach (var item in items)
        {
            var json = JsonSerializer.Serialize(item, JsonOptions);
            var path = Path.Combine(outputDir, $"{item.Id}.json");
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"  Saved: {item.Name} ({item.Id})");
        }
    }

    private static async Task ExtractBackgrounds(PdfDocument document)
    {
        Console.WriteLine("\n--- Extracting Backgrounds ---");
        var extractor = new BackgroundFeatExtractor(document);
        var backgrounds = extractor.ExtractBackgrounds();

        var outputDir = Path.Combine(OutputRoot, "Backgrounds");
        Directory.CreateDirectory(outputDir);

        foreach (var bg in backgrounds)
        {
            var json = JsonSerializer.Serialize(bg, JsonOptions);
            var path = Path.Combine(outputDir, $"{bg.Id}.json");
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"  Saved: {bg.Name} ({bg.Id})");
        }
    }

    private static async Task ExtractFeats(PdfDocument document)
    {
        Console.WriteLine("\n--- Extracting Feats ---");
        var extractor = new BackgroundFeatExtractor(document);
        var feats = extractor.ExtractFeats();

        var outputDir = Path.Combine(OutputRoot, "Feats");
        Directory.CreateDirectory(outputDir);

        foreach (var feat in feats)
        {
            var json = JsonSerializer.Serialize(feat, JsonOptions);
            var path = Path.Combine(outputDir, $"{feat.Id}.json");
            await File.WriteAllTextAsync(path, json);
            Console.WriteLine($"  Saved: {feat.Name} ({feat.Id})");
        }
    }
}
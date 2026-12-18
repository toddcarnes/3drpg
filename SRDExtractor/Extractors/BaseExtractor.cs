// <copyright file="BaseExtractor.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace SRDExtractor.Extractors;

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using SRDExtractor.Models;
using SRDExtractor.Utils;

/// <summary>
/// Base class for content extractors.
/// </summary>
public abstract class BaseExtractor
{
    private readonly PdfDocument document;
    private readonly Dictionary<int, List<TextBlock>> pageBlocks;

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseExtractor"/> class.
    /// </summary>
    /// <param name="document">PDF document to extract from.</param>
    protected BaseExtractor(PdfDocument document)
    {
        this.document = document;
        this.pageBlocks = new Dictionary<int, List<TextBlock>>();

        // Pre-extract blocks for all pages
        foreach (var page in document.GetPages())
        {
            var blocks = PdfUtils.GetReadingOrderBlocks(page).ToList();
            this.pageBlocks[page.Number] = blocks;
        }
    }

    /// <summary>
    /// Gets the PDF document.
    /// </summary>
    protected PdfDocument Document => this.document;

    /// <summary>
    /// Gets all blocks in reading order for a page.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <returns>Blocks in reading order.</returns>
    protected IEnumerable<TextBlock> GetReadingOrderBlocks(int pageNumber)
    {
        if (!this.pageBlocks.TryGetValue(pageNumber, out var blocks))
        {
            return Enumerable.Empty<TextBlock>();
        }

        return blocks;
    }

    /// <summary>
    /// Gets blocks of a specific type on a page.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <param name="type">Block type to filter.</param>
    /// <returns>Filtered blocks.</returns>
    protected IEnumerable<TextBlock> GetBlocksOfType(int pageNumber, BlockType type)
    {
        return GetReadingOrderBlocks(pageNumber).Where(b => PdfUtils.ClassifyBlock(b) == type);
    }

    /// <summary>
    /// Gets header blocks on a page.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <returns>Header blocks.</returns>
    protected IEnumerable<TextBlock> GetHeaders(int pageNumber)
    {
        return GetReadingOrderBlocks(pageNumber).Where(PdfUtils.IsHeader);
    }

    /// <summary>
    /// Gets text content of a block as a single string.
    /// </summary>
    /// <param name="block">Text block.</param>
    /// <returns>Block text.</returns>
    protected static string GetBlockText(TextBlock block)
    {
        return block.Text.Trim();
    }

    /// <summary>
    /// Gets text content of a block as a single string (instance wrapper).
    /// </summary>
    /// <param name="block">Text block.</param>
    /// <returns>Block text.</returns>
    protected string GetBlockTextInstance(TextBlock block)
    {
        return GetBlockText(block);
    }

    /// <summary>
    /// Finds the next header after a given page/position.
    /// </summary>
    /// <param name="startPage">Start page.</param>
    /// <param name="afterY">Y position after which to search.</param>
    /// <returns>Next header or null.</returns>
    protected TextBlock? FindNextHeader(int startPage, double? afterY = null)
    {
        for (int p = startPage; p <= this.document.NumberOfPages; p++)
        {
            var headers = GetHeaders(p).ToList();
            foreach (var header in headers)
            {
                if (p == startPage && afterY.HasValue && header.BoundingBox.Top >= afterY.Value)
                {
                    continue;
                }
                return header;
            }
        }
        return null;
    }

    /// <summary>
    /// Extracts all text between two Y positions on a page (in reading order).
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <param name="yTop">Top Y coordinate.</param>
    /// <param name="yBottom">Bottom Y coordinate.</param>
    /// <returns>Extracted text.</returns>
    protected string ExtractTextBetween(int pageNumber, double yTop, double yBottom)
    {
        var blocks = GetReadingOrderBlocks(pageNumber)
            .Where(b => b.BoundingBox.Bottom > yBottom && b.BoundingBox.Top < yTop)
            .ToList();

        return string.Join(" ", blocks.Select(GetBlockText));
    }

    /// <summary>
    /// Normalizes an ID string (lowercase, hyphens only).
    /// </summary>
    /// <param name="name">Name to normalize.</param>
    /// <returns>Normalized ID.</returns>
    protected static string NormalizeId(string name)
    {
        var normalized = name.ToLowerInvariant()
            .Replace("\u2019", "'")
            .Replace("\u2018", "'")
            .Replace(" ", "-")
            .Replace("'", "")
            .Replace(",", "")
            .Replace(".", "")
            .Replace("(", "")
            .Replace(")", "")
            .Replace("/", "-")
            .Replace("&", "and")
            .Replace(":", "")
            .Replace(";", "")
            .Replace("[", "")
            .Replace("]", "")
            .Replace("{", "")
            .Replace("}", "")
            .Replace("\"", "")
            .Replace("\u2014", "-")
            .Replace("\u2013", "-");

        // Schema IDs allow only [a-z0-9-]; strip anything else (e.g., "+1" weapons)
        normalized = Regex.Replace(normalized, @"[^a-z0-9-]", string.Empty);

        // Collapse repeated hyphens and trim edges
        normalized = Regex.Replace(normalized, @"-{2,}", "-").Trim('-');

        return normalized;
    }

    /// <summary>
    /// Parses a dice expression (e.g., "2d6+3").
    /// </summary>
    /// <param name="notation">Dice notation.</param>
    /// <returns>Tuple of count, sides, modifier.</returns>
    protected static (int Count, int Sides, int Modifier) ParseDice(string notation)
    {
        var parts = notation.Split('d');
        if (parts.Length != 2)
        {
            return (1, 20, 0);
        }

        int count = int.TryParse(parts[0], out var c) ? c : 1;
        var rest = parts[1];

        int modifier = 0;
        int sides;

        int modIndex = rest.IndexOfAny(['+', '-']);
        if (modIndex >= 0)
        {
            sides = int.TryParse(rest[..modIndex], out var s) ? s : 6;
            modifier = int.TryParse(rest[modIndex..], out var m) ? m : 0;
        }
        else
        {
            sides = int.TryParse(rest, out var s) ? s : 6;
        }

        return (count, sides, modifier);
    }

    /// <summary>
    /// Gets all pages in a page range for a section.
    /// </summary>
    /// <param name="startPage">Start page.</param>
    /// <param name="endPage">End page (optional).</param>
    /// <returns>Page numbers.</returns>
    protected IEnumerable<int> GetSectionPages(int startPage, int? endPage = null)
    {
        var end = endPage ?? this.document.NumberOfPages;
        for (int p = startPage; p <= end; p++)
        {
            yield return p;
        }
    }

    /// <summary>
    /// Checks if a page has a table in a specific region.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <param name="yTop">Top Y coordinate.</param>
    /// <param name="yBottom">Bottom Y coordinate.</param>
    /// <returns>True if table detected.</returns>
    protected bool PageHasTable(int pageNumber, double yTop, double yBottom)
    {
        var page = this.document.GetPage(pageNumber);
        return PdfUtils.HasTable(page, yTop, yBottom);
    }

    /// <summary>
    /// Extracts a table from a page region.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <param name="yTop">Top Y coordinate.</param>
    /// <param name="yBottom">Bottom Y coordinate.</param>
    /// <returns>Extracted table.</returns>
    protected List<List<string>> ExtractTable(int pageNumber, double yTop, double yBottom)
    {
        var page = this.document.GetPage(pageNumber);
        return PdfUtils.ExtractTable(page, yTop, yBottom);
    }

    /// <summary>
    /// Extracts all tables from a page.
    /// </summary>
    /// <param name="pageNumber">Page number.</param>
    /// <returns>List of tables.</returns>
    protected List<List<List<string>>> ExtractAllTables(int pageNumber)
    {
        var page = this.document.GetPage(pageNumber);
        var words = page.GetWords().ToList();
        var tables = new List<List<List<string>>>();

        // Try different Y ranges to find tables
        double[] yRanges = { 100, 200, 300, 400, 500, 600, 700 };
        for (int i = 0; i < yRanges.Length - 1; i++)
        {
            if (PdfUtils.HasTable(page, yRanges[i], yRanges[i + 1]))
            {
                var table = PdfUtils.ExtractTable(page, yRanges[i], yRanges[i + 1]);
                if (table.Count > 1)
                {
                    tables.Add(table);
                }
            }
        }

        return tables;
    }
}
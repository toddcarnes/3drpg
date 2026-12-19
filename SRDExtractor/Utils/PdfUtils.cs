// <copyright file="PdfUtils.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.PdfFonts;

namespace SRDExtractor.Utils;

/// <summary>
/// Utilities for PDF text extraction and structure analysis.
/// </summary>
public static class PdfUtils
{
    private static readonly IPageSegmenter Segmenter = DefaultPageSegmenter.Instance;
    private static readonly IReadingOrderDetector ReadingOrderDetector = DefaultReadingOrderDetector.Instance;

    /// <summary>
    /// Gets text blocks in reading order (handles two-column layout).
    /// </summary>
    /// <param name="page">PDF page.</param>
    /// <returns>Blocks in reading order.</returns>
    public static IEnumerable<TextBlock> GetReadingOrderBlocks(Page page)
    {
        var words = page.GetWords();
        var blocks = Segmenter.GetBlocks(words).ToList();
        return ReadingOrderDetector.Get(blocks);
    }

    /// <summary>
    /// Gets text blocks in reading order for a page number.
    /// </summary>
    /// <param name="document">PDF document.</param>
    /// <param name="pageNumber">Page number (1-based).</param>
    /// <returns>Blocks in reading order.</returns>
    public static IEnumerable<TextBlock> GetReadingOrderBlocks(PdfDocument document, int pageNumber)
    {
        var page = document.GetPage(pageNumber);
        return GetReadingOrderBlocks(page);
    }

    /// <summary>
    /// Gets font details from a word (uses first letter's font details).
    /// </summary>
    /// <param name="word">Word to get font details from.</param>
    /// <returns>Font details or null if not available.</returns>
    private static FontDetails? GetFontDetails(Word word)
    {
        var firstLetter = word.Letters.FirstOrDefault();
        return firstLetter?.FontDetails;
    }

    /// <summary>
    /// Gets visual text lines from a page in reading order (left column top-to-bottom, then right column).
    /// Words are clustered into lines by Y position within each column, and each line is
    /// flagged if every word uses the GillSans semi-bold header font. Running headers and
    /// footers ("107 System Reference Document 5.2.1") are filtered out.
    /// </summary>
    /// <param name="page">PDF page.</param>
    /// <returns>Visual lines in reading order.</returns>
    public static List<PdfLine> GetLinesInReadingOrder(Page page)
    {
        var words = page.GetWords()
            .Where(w => !string.IsNullOrWhiteSpace(w.Text))
            .Where(w => w.Letters.Count > 0)
            .ToList();

        // Prefer the detected column gutter over a fixed page-center split: some
        // pages (e.g., species lineages beside prose) have columns offset from center
        var splitX = FindColumnGutter(words, page.Width) ?? page.Width / 2.0;

        var leftWords = words.Where(w => CenterX(w) < splitX).ToList();
        var rightWords = words.Where(w => CenterX(w) >= splitX).ToList();

        var lines = new List<PdfLine>();
        lines.AddRange(ClusterIntoLines(leftWords, page.Number));
        lines.AddRange(ClusterIntoLines(rightWords, page.Number));

        return lines
            .Where(l => !RunningHeaderFooterRegex.IsMatch(l.Text))
            .ToList();
    }

    /// <summary>
    /// Finds the X position of the column gutter: the widest empty vertical band
    /// in the middle 40% of the page. Returns null when no clear gutter exists
    /// (single-column page), in which case the caller falls back to page center.
    /// </summary>
    private static double? FindColumnGutter(List<Word> words, double pageWidth)
    {
        const double binSize = 6.0;
        var min = pageWidth * 0.30;
        var max = pageWidth * 0.70;
        var binCount = (int)((max - min) / binSize);
        var counts = new int[binCount];

        foreach (var word in words)
        {
            var centerX = CenterX(word);
            if (centerX >= min && centerX < max)
            {
                var bin = (int)((centerX - min) / binSize);
                counts[Math.Clamp(bin, 0, binCount - 1)]++;
            }
        }

        var bestStart = -1;
        var bestLength = 0;
        var i = 0;
        while (i < binCount)
        {
            if (counts[i] == 0)
            {
                var start = i;
                while (i < binCount && counts[i] == 0)
                {
                    i++;
                }

                var length = i - start;
                if (length >= 2 && length > bestLength)
                {
                    bestLength = length;
                    bestStart = start;
                }
            }
            else
            {
                i++;
            }
        }

        if (bestStart < 0)
        {
            return null;
        }

        return min + (bestStart + bestLength / 2.0) * binSize;
    }

    private static readonly Regex RunningHeaderFooterRegex = new(
        @"System Reference Document 5\.2\.1",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// Gets visual text lines from a page WITHOUT column splitting, for full-width tables
    /// (weapons, armor, equipment) whose columns cross the page center line.
    /// Running headers and footers are filtered out.
    /// </summary>
    /// <param name="page">PDF page.</param>
    /// <returns>Visual lines top-to-bottom, words ordered left-to-right within each line.</returns>
    public static List<PdfLine> GetFullWidthLines(Page page)
    {
        var words = page.GetWords()
            .Where(w => !string.IsNullOrWhiteSpace(w.Text))
            .Where(w => w.Letters.Count > 0)
            .ToList();

        return ClusterIntoLines(words, page.Number)
            .Where(l => !RunningHeaderFooterRegex.IsMatch(l.Text))
            .ToList();
    }

    /// <summary>
    /// Gets words with their X/Y positions and font flags for column-aware table parsing.
    /// </summary>
    /// <param name="page">PDF page.</param>
    /// <returns>Word positions with font characteristics.</returns>
    public static List<PdfWordInfo> GetWordInfos(Page page)
    {
        return page.GetWords()
            .Where(w => !string.IsNullOrWhiteSpace(w.Text))
            .Where(w => w.Letters.Count > 0)
            .Select(w =>
            {
                var letter = w.Letters.FirstOrDefault();
                var fontDetails = letter?.FontDetails;
                var fontName = w.FontName ?? string.Empty;
                var isGillSans = fontName.Contains("GillSans", StringComparison.OrdinalIgnoreCase);
                return new PdfWordInfo(
                    w.Text,
                    (w.BoundingBox.Left + w.BoundingBox.Right) / 2.0,
                    w.BoundingBox.Top,
                    fontDetails?.IsItalic ?? false,
                    fontDetails?.IsBold ?? false,
                    isGillSans,
                    isGillSans
                        && (fontName.Contains("SemiBold", StringComparison.OrdinalIgnoreCase) || (fontDetails?.IsBold ?? false)));
            })
            .ToList();
    }

    /// <summary>
    /// Clusters words into visual rows by Y position (tolerance 5pt), ordered top-to-bottom.
    /// </summary>
    /// <param name="words">Words to cluster.</param>
    /// <returns>Rows of words, each ordered left-to-right.</returns>
    public static List<List<PdfWordInfo>> ClusterWordRows(List<PdfWordInfo> words)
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

    private static double CenterX(Word word)
    {
        return (word.BoundingBox.Left + word.BoundingBox.Right) / 2.0;
    }

    private static List<PdfLine> ClusterIntoLines(List<Word> words, int pageNumber)
    {
        var lines = new List<List<Word>>();

        // PDF coordinates have origin at bottom-left, so sort by descending Top
        // to get visual reading order (top of page first). Tolerance of 5pt merges
        // baseline-shifted fragments (italic/bold words) into their visual line.
        foreach (var word in words.OrderByDescending(w => w.BoundingBox.Top).ThenBy(w => w.BoundingBox.Left))
        {
            var line = lines.LastOrDefault(l => Math.Abs(l[0].BoundingBox.Top - word.BoundingBox.Top) < 5);
            if (line == null)
            {
                line = new List<Word>();
                lines.Add(line);
            }
            line.Add(word);
        }

        return lines
            .Select(ws => new PdfLine(
                string.Join(" ", ws.OrderBy(w => w.BoundingBox.Left).Select(w => w.Text)),
                IsGillSansBoldLine(ws),
                ws[0].BoundingBox.Top,
                pageNumber,
                IsBoldWord(ws.OrderBy(w => w.BoundingBox.Left).First()),
                ws.All(w => (w.FontName ?? string.Empty).Contains("GillSans", StringComparison.OrdinalIgnoreCase))))
            .Where(l => !string.IsNullOrWhiteSpace(l.Text))
            .ToList();
    }

    private static bool IsBoldWord(Word word)
    {
        var fontName = word.FontName ?? string.Empty;
        var isBold = word.Letters.FirstOrDefault()?.FontDetails?.IsBold ?? false;
        return isBold || fontName.Contains("Bold", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsGillSansBoldLine(List<Word> words)
    {
        if (words.Count == 0)
        {
            return false;
        }

        return words.All(w =>
        {
            var fontName = w.FontName ?? string.Empty;

            // The GillSans-SemiBold family is the header font; its declared bold
            // flag is unreliable (some instances report false). Plain "GillSans"
            // (no SemiBold) is used for body labels and must not match unless bold.
            var isGillSans = fontName.Contains("GillSans", StringComparison.OrdinalIgnoreCase);
            var isSemiBold = fontName.Contains("SemiBold", StringComparison.OrdinalIgnoreCase);
            var isBold = w.Letters.FirstOrDefault()?.FontDetails?.IsBold ?? false;

            return isGillSans && (isSemiBold || isBold);
        });
    }

    /// <summary>
    /// Joins wrapped text lines, repairing words split by line-end hyphenation.
    /// "profi-" + "ciency" becomes "proficiency" (syllable split, lowercase continuation);
    /// "Two-" + "Handed" becomes "Two-Handed" (compound word, uppercase continuation keeps the hyphen).
    /// </summary>
    /// <param name="lines">Text lines to join.</param>
    /// <returns>Joined text with hyphenation repaired.</returns>
    public static string JoinLines(IEnumerable<string> lines)
    {
        var result = new StringBuilder();

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (result.Length == 0)
            {
                result.Append(line);
                continue;
            }

            if (result[result.Length - 1] == '-')
            {
                if (char.IsLower(line[0]))
                {
                    // Syllable hyphenation across lines: drop the hyphen, join directly
                    result.Length--;
                    result.Append(line);
                }
                else
                {
                    // Compound word split across lines: keep the hyphen, no space
                    result.Append(line);
                }
            }
            else
            {
                result.Append(' ').Append(line);
            }
        }

        return result.ToString();
    }

    /// <summary>
    /// Normalizes wrapped text: repairs hyphenation across line breaks and
    /// collapses newlines and repeated whitespace into single spaces.
    /// </summary>
    /// <param name="text">Raw text possibly containing newlines.</param>
    /// <returns>Normalized single-line text.</returns>
    public static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var joined = JoinLines(text.Split('\n'));
        return Regex.Replace(joined, @"[ \t]{2,}", " ").Trim();
    }

    /// <summary>
    /// Gets the font size in points from a word's first letter's bounding box height.
    /// </summary>
    /// <param name="word">Word to get font size from.</param>
    /// <returns>Font size in points, or 0 if not available.</returns>
    private static double GetFontSize(Word word)
    {
        var firstLetter = word.Letters.FirstOrDefault();
        if (firstLetter == null)
        {
            return 0;
        }

        // The bounding box height of the first letter gives the actual font size in points
        return firstLetter.BoundingBox.Height;
    }

    /// <summary>
    /// Checks if a block is a section header based on font.
    /// SRD 5.2.1 uses GillSans-SemiBold ≥11pt bold for headers.
    /// </summary>
    /// <param name="block">Text block.</param>
    /// <returns>True if header.</returns>
    public static bool IsHeader(TextBlock block)
    {
        if (block.TextLines.Count == 0)
        {
            return false;
        }

        var firstLine = block.TextLines[0];
        if (firstLine.Words.Count == 0)
        {
            return false;
        }

        var word = firstLine.Words[0];
        var fontDetails = GetFontDetails(word);
        if (fontDetails == null)
        {
            return false;
        }

        var fontName = word.FontName ?? string.Empty;
        var fontSize = GetFontSize(word);

        return fontName.Contains("GillSans-SemiBold", StringComparison.OrdinalIgnoreCase)
            && fontSize >= 11
            && fontDetails.IsBold;
    }

    /// <summary>
    /// Gets header level from font size.
    /// </summary>
    /// <param name="block">Header block.</param>
    /// <returns>Header level (1, 2, 3) or 0 if not header.</returns>
    public static int GetHeaderLevel(TextBlock block)
    {
        if (!IsHeader(block))
        {
            return 0;
        }

        if (block.TextLines.Count == 0 || block.TextLines[0].Words.Count == 0)
        {
            return 0;
        }

        var fontSize = GetFontSize(block.TextLines[0].Words[0]);
        return fontSize switch
        {
            >= 17 => 1,  // Major section (Level 1 TOC)
            >= 13 => 2,  // Chapter (Level 2 TOC)
            >= 10 => 3,  // Subsection (Level 3 TOC)
            _ => 0
        };
    }

    /// <summary>
    /// Classifies a text block by its visual characteristics.
    /// </summary>
    /// <param name="block">Text block.</param>
    /// <returns>Block type.</returns>
    public static BlockType ClassifyBlock(TextBlock block)
    {
        if (block.TextLines.Count == 0 || block.TextLines[0].Words.Count == 0)
        {
            return BlockType.Body;
        }

        var word = block.TextLines[0].Words[0];
        var fontDetails = GetFontDetails(word);
        if (fontDetails == null)
        {
            return BlockType.Body;
        }

        var fontName = word.FontName ?? string.Empty;
        var fontSize = GetFontSize(word);
        var isBold = fontDetails.IsBold;
        var isItalic = fontDetails.IsItalic;
        var text = block.Text.Trim();

        // Header detection
        if (fontName.Contains("GillSans-SemiBold", StringComparison.OrdinalIgnoreCase)
            && fontSize >= 11
            && isBold)
        {
            return BlockType.Header;
        }

        // Table header (Optima-Bold)
        if (fontName.Contains("Optima-Bold", StringComparison.OrdinalIgnoreCase)
            && fontSize >= 9)
        {
            return BlockType.TableHeader;
        }

        // Stat block labels (e.g., "Armor Class", "Hit Points")
        if (isBold && text.EndsWith(":") && text.Split(' ').Length <= 3)
        {
            return BlockType.StatBlockLabel;
        }

        // Monster name (large GillSans-SemiBold)
        if (fontName.Contains("GillSans-SemiBold", StringComparison.OrdinalIgnoreCase)
            && fontSize >= 14
            && isBold)
        {
            return BlockType.MonsterName;
        }

        // Spell name (bold, specific size - bboxHeight ~8-12 corresponds to 10-12pt)
        if (isBold && fontSize >= 8 && fontSize <= 12)
        {
            return BlockType.SpellName;
        }

        // Inline bold/italic
        if (isBold)
        {
            return BlockType.BoldInline;
        }

        if (isItalic)
        {
            return BlockType.ItalicInline;
        }

        return BlockType.Body;
    }

    /// <summary>
    /// Extracts table rows from a page region.
    /// </summary>
    /// <param name="page">PDF page.</param>
    /// <param name="yTop">Top Y coordinate.</param>
    /// <param name="yBottom">Bottom Y coordinate.</param>
    /// <returns>Table as list of rows (each row is list of cell texts).</returns>
    public static List<List<string>> ExtractTable(Page page, double yTop, double yBottom)
    {
        var words = page.GetWords()
            .Where(w => w.BoundingBox.Bottom > yBottom && w.BoundingBox.Top < yTop)
            .OrderBy(w => w.BoundingBox.Top)
            .ThenBy(w => w.BoundingBox.Left)
            .ToList();

        // Cluster into rows by Y-position (tolerance ~3pt)
        var rows = new List<List<Word>>();
        foreach (var word in words)
        {
            var row = rows.LastOrDefault(r =>
                Math.Abs(r.First().BoundingBox.Top - word.BoundingBox.Top) < 3);
            if (row == null)
            {
                rows.Add(row = new List<Word>());
            }
            row.Add(word);
        }

        // For each row, cluster into columns by X-position
        var table = new List<List<string>>();
        for (int r = 0; r < rows.Count; r++)
        {
            var rowWords = rows[r].OrderBy(w => w.BoundingBox.Left).ToList();
            var cols = new List<string>();
            var cellText = new List<string>();
            double lastX = -1;
            const double columnGapThreshold = 15; // Points

            foreach (var w in rowWords)
            {
                if (lastX >= 0 && w.BoundingBox.Left - lastX > columnGapThreshold)
                {
                    cols.Add(string.Join(" ", cellText));
                    cellText.Clear();
                }
                cellText.Add(w.Text);
                lastX = w.BoundingBox.Right;
            }
            if (cellText.Count > 0)
            {
                cols.Add(string.Join(" ", cellText));
            }
            table.Add(cols);
        }
        return table;
    }

    /// <summary>
    /// Detects if a table exists at the given page region.
    /// </summary>
    /// <param name="page">PDF page.</param>
    /// <param name="yTop">Top Y coordinate.</param>
    /// <param name="yBottom">Bottom Y coordinate.</param>
    /// <returns>True if table detected.</returns>
    public static bool HasTable(Page page, double yTop, double yBottom)
    {
        var words = page.GetWords()
            .Where(w => w.BoundingBox.Bottom > yBottom && w.BoundingBox.Top < yTop)
            .ToList();

        if (words.Count < 6)
        {
            return false; // Minimum for a small table
        }

        // Check for alignment patterns (multiple words sharing Y or X)
        var yGroups = words.GroupBy(w => Math.Round(w.BoundingBox.Top, 1)).Count(g => g.Count() >= 3);
        var xGroups = words.GroupBy(w => Math.Round(w.BoundingBox.Left, 1)).Count(g => g.Count() >= 3);

        return yGroups >= 2 && xGroups >= 2;
    }
}

/// <summary>
/// A word with its position and font characteristics, for column-aware table parsing.
/// </summary>
/// <param name="Text">Word text.</param>
/// <param name="CenterX">Horizontal center of the word.</param>
/// <param name="Top">Y position of the word.</param>
/// <param name="IsItalic">True if the word's font is italic.</param>
/// <param name="IsBold">True if the word's font is bold.</param>
/// <param name="IsGillSans">True if the word uses the GillSans family (table cells and labels).</param>
/// <param name="IsHeaderFont">True if the word uses the GillSans semi-bold header font.</param>
public sealed record PdfWordInfo(string Text, double CenterX, double Top, bool IsItalic, bool IsBold, bool IsGillSans, bool IsHeaderFont);

/// <summary>
/// A visual text line clustered from PDF words.
/// </summary>
/// <param name="Text">Line text.</param>
/// <param name="IsHeaderLine">True if all words use the GillSans semi-bold header font.</param>
/// <param name="Top">Y position of the line.</param>
/// <param name="PageNumber">1-based page number the line came from.</param>
/// <param name="StartsWithBold">True if the line's first word uses a bold font.</param>
/// <param name="IsTableLine">True if every word uses the GillSans table font.</param>
public sealed record PdfLine(string Text, bool IsHeaderLine, double Top, int PageNumber, bool StartsWithBold = false, bool IsTableLine = false);

/// <summary>
/// Block classification types.
/// </summary>
public enum BlockType
{
    /// <summary>
    /// Regular body text.
    /// </summary>
    Body,

    /// <summary>
    /// Section header.
    /// </summary>
    Header,

    /// <summary>
    /// Table header row.
    /// </summary>
    TableHeader,

    /// <summary>
    /// Stat block label (e.g., "Armor Class:").
    /// </summary>
    StatBlockLabel,

    /// <summary>
    /// Monster name heading.
    /// </summary>
    MonsterName,

    /// <summary>
    /// Spell name heading.
    /// </summary>
    SpellName,

    /// <summary>
    /// Bold inline text.
    /// </summary>
    BoldInline,

    /// <summary>
    /// Italic inline text.
    /// </summary>
    ItalicInline
}
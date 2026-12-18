# D&D 5e SRD 5.2.1 PDF Parsing Research

**Date:** 2026-12-17  
**PDF Location:** `D:\src\3drpg\docs\reference\SRD_CC_v5.2.1.pdf` (6.03 MB, 364 pages)  
**License:** Creative Commons Attribution 4.0 International (CC-BY-4.0)

---

## 1. PDF Structure Analysis

### 1.1 Basic Properties

| Property | Value |
|----------|-------|
| **Pages** | 364 |
| **Format** | PDF 1.6 |
| **Creator** | Adobe InDesign 20.1 (Macintosh) |
| **Producer** | Adobe PDF Library 17.0 |
| **Creation Date** | 2025-04-23 |
| **Text Layer** | ✅ Fully searchable (not scanned) |
| **Bookmarks/TOC** | ✅ 520 entries, 3-level hierarchy |
| **Fonts** | GillSans (headers), Cambria (body), Optima-Bold (some tables) |

### 1.2 Table of Contents Structure

The TOC has 520 entries across 3 levels:
- **Level 1:** Major sections (e.g., "Playing the Game", "Character Creation", "Classes", "Spells", "Monsters")
- **Level 2:** Chapters (e.g., "Barbarian", "Bard", "Cleric", "Spell Descriptions")
- **Level 3:** Subsections (e.g., "Level 1: Rage", "Spell Slots per Spell Level", "Ancient Black Dragon")

Key sections and approximate page ranges:
| Section | Pages | Content |
|---------|-------|---------|
| Legal/Contents | 1–4 | License, full TOC index |
| Playing the Game | 5–18 | Core rules, combat, exploration, social |
| Character Creation | 19–27 | Ability scores, backgrounds, species, feats, advancement |
| Classes | 28–85 | 12 classes with features tables, spell lists, subclasses |
| Equipment | 86–111 | Weapons, armor, gear, magic items |
| Spells | 105–252 | Spellcasting rules + ~350 spell descriptions (A–Z) |
| Monsters | 253–364 | Stat block rules + ~200 monster entries |

### 1.3 Content Structure Details

#### Class Features Tables (e.g., Bard, Cleric, Fighter, etc.)
- **Layout:** Two-column tabular grid
- **Left column:** Level, Proficiency Bonus, Class Features, Cantrips Known
- **Right column:** Spell Slots per Spell Level (1–9)
- **Extraction challenge:** PDF renders as positioned text blocks, not semantic tables
- **Example (Bard Features table, page 31):**
  ```
  Level | Prof Bonus | Features                    | Cantrips | 1st | 2nd | 3rd | 4th | 5th | 6th | 7th | 8th | 9th
  1     | +2         | Bardic Inspiration, Spellcasting | 2      | 4   | —   | —   | —   | —   | —   | —   | —   | —
  2     | +2         | Expertise, Jack of All Trades    | 2      | 5   | —   | —   | —   | —   | —   | —   | —   | —
  ...
  20    | +6         | Words of Creation              | 4      | 22  | 4   | 3   | 3   | 3   | 2   | 2   | 1   | 1
  ```

#### Spell Lists (per class)
- **Layout:** Simple tables: `Spell | School | Special` (C=Concentration, R=Ritual, M=Material)
- **Organization:** By spell level (Cantrip, 1st–9th), then alphabetical
- **Pages:** ~34–79 (interleaved with class descriptions)

#### Spell Descriptions
- **Layout:** Structured text blocks per spell:
  ```
  Spell Name
  Level X School (Class List)
  Casting Time: X
  Range: X
  Components: V, S, M (description)
  Duration: X
  Description text...
  Using a Higher-Level Spell Slot. ...
  ```
- **Two-column layout** on most pages (left/right columns)
- **~350 spells** alphabetical A–Z

#### Monster Stat Blocks
- **Layout:** Structured sections:
  ```
  Monster Name
  Size Type (Tag), Alignment
  AC X
  Initiative +X (XX)
  HP XXX (XXdXX + XX)
  Speed XX ft., Fly XX ft., Swim XX ft.
  Ability Scores table (STR/DEX/CON/INT/WIS/CHA with MOD and SAVE)
  Skills, Immunities, Senses, Languages, CR
  Traits (named abilities)
  Actions (Melee/Ranged/Spellcasting)
  Bonus Actions, Reactions, Legendary Actions (if any)
  ```
- **~200 monsters** alphabetical A–Z (pages 254–364)
- **Two-column layout** for ability scores table

#### Equipment Tables
- **Layout:** Standard tables with headers (e.g., `Item | Cost | Weight`)
- **Examples:** Weapons, armor, adventuring gear, ammunition, mounts, vehicles
- **Pages:** 86–111

### 1.4 Font/Style Signals for Structure Detection

| Font | Size | Flags | Usage |
|------|------|-------|-------|
| GillSans-SemiBold | 18.0 | 16 (bold) | Major section headers (Level 1 TOC) |
| GillSans-SemiBold | 14.0 | 16 | Chapter headers (Level 2 TOC) |
| GillSans-SemiBold | 11–12 | 16 | Subsection headers (Level 3 TOC) |
| GillSans | 11.0 | 0 | Body text |
| Cambria | 10.0 | 4 | Body text (alternating) |
| Cambria-Bold | 10.0 | 20 | Bold emphasis in body |
| Cambria-Italic | 10.0 | 6 | Italic emphasis |
| Optima-Bold | 9.0 | 20 | Table headers (some tables) |
| GillSans-SemiBold-SC700 | 6.8–9.8 | 16 | Small caps in tables |

**Key insight:** Header detection via `GillSans-SemiBold` at size ≥11 with bold flag (16) is reliable.

---

## 2. .NET PDF Libraries (MIT-Compatible Licenses)

### 2.1 License Compatibility Matrix

| Library | License | MIT-Compatible? | Commercial Friendly? |
|---------|---------|-----------------|---------------------|
| **PdfPig** | Apache 2.0 | ✅ Yes | ✅ Yes |
| **PDFsharp** | MIT | ✅ Yes | ✅ Yes |
| **QuestPDF** | MIT | ✅ Yes | ✅ Yes |
| **PdfiumViewer** | MIT (wrapper) | ✅ Yes | ✅ Yes |
| **iText 7** | AGPL | ❌ No (requires commercial license) | ❌ Only with paid license |
| **Syncfusion PDF** | Commercial | ❌ No | ✅ With license |
| **Docotic.Pdf** | Commercial | ❌ No | ✅ With license |
| **Spire.PDF** | Freeware (limitations) | ⚠️ Restricted | ⚠️ Watermark/page limits |

### 2.2 Capability Comparison for SRD Parsing

| Feature | PdfPig | PDFsharp | QuestPDF | PdfiumViewer |
|---------|--------|----------|----------|--------------|
| **Text extraction** | ✅ Excellent | ✅ Good | ❌ Not designed for reading | ✅ Excellent (via Pdfium) |
| **Position/coordinate info** | ✅ Per-character | ✅ Per-word | N/A | ✅ Per-character |
| **Font/style detection** | ✅ Full font info | ✅ Basic | N/A | ✅ Full font info |
| **Table detection** | ⚠️ Manual (via positions) | ❌ None | N/A | ⚠️ Manual |
| **Bookmark/TOC extraction** | ✅ Yes | ✅ Yes | N/A | ✅ Yes |
| **Multi-column handling** | ✅ Via block sorting | ⚠️ Manual | N/A | ✅ Via block sorting |
| **Image extraction** | ✅ Yes | ✅ Yes | N/A | ✅ Yes |
| **Performance (364 pages)** | Good | Good | N/A | Excellent |
| **NuGet package** | `PdfPig` | `PdfSharp` | `QuestPDF` | `PdfiumViewer` |
| **Dependencies** | Minimal | Minimal | None | Native Pdfium binaries |

### 2.3 Recommendation: **PdfPig** (Primary) + **PdfiumViewer** (Fallback)

**Why PdfPig:**
- Apache 2.0 license (MIT-compatible, business-friendly)
- Excellent text extraction with precise positioning (x, y, width, height per character/word/line)
- Full font metadata (name, size, weight, style flags)
- Bookmark/outline extraction
- Active maintenance, good documentation
- Pure .NET (no native dependencies)
- Table reconstruction possible via spatial analysis of text blocks

**Why PdfiumViewer as fallback:**
- Google's Pdfium engine (Chrome's PDF renderer) - best fidelity
- MIT-licensed wrapper
- Handles complex layouts better
- Requires native binaries (x64/x86/ARM64)

**Not recommended:**
- **iText 7** - AGPL is viral; commercial license ~$3K+/year
- **QuestPDF** - Generation only, not parsing
- **Spire.PDF** - Free version adds watermark, 10-page limit

---

## 3. Existing SRD 5.2.1 JSON Datasets

### 3.1 Known Community Datasets (as of 2026)

| Dataset | Version | License | Format | Completeness | Source |
|---------|---------|---------|--------|--------------|--------|
| **5e-SRD** (github.com/5e-bits/5e-srd) | 5.1 | CC-BY-4.0 | JSON | Classes, spells, monsters, items | GitHub |
| **D&D 5e SRD JSON** (github.com/Beyond-Future/DnD-5e-SRD) | 5.1 | MIT | JSON | Good coverage | GitHub |
| **srd-data** (github.com/gahners/srd-data) | 5.0 | CC0 | JSON/YAML | Spells, monsters, classes | GitHub |
| **dnd5e-srd** (npm package) | 5.1 | MIT | JSON | Programmatic access | npm |
| **Open5e** (open5e.com) | 5.1/5.2 | CC-BY-4.0 | API + JSON | Comprehensive, community-maintained | Web/API |
| **5etools** (5etools.com) | 5.2+ | Custom | JSON | Most complete, includes homebrew | Web |

### 3.2 Critical Gap: **No 5.2.1-Specific Public Dataset Found**

- **5.2.1 released April 2025** (per PDF metadata)
- Most community datasets are for **5.0/5.1** (2014/2016 PHB)
- **5.2.1 changes:** Updated rules glossary, reorganized sections, new feats, revised subclasses, updated monster stat blocks (Initiative formula, grapple rules)
- **Open5e** and **5etools** may have 5.2 content but not explicitly versioned as 5.2.1

### 3.3 License Considerations for Reuse

| Source | License | Can Use for 5.2.1 Parsing? |
|--------|---------|---------------------------|
| Wizards SRD PDF | CC-BY-4.0 | ✅ Yes (with attribution) |
| 5e-bits/5e-srd | CC-BY-4.0 | ✅ Yes (but 5.1 only) |
| gahners/srd-data | CC0 | ✅ Yes (public domain, but 5.0) |
| Open5e | CC-BY-4.0 | ✅ Yes (check version) |
| 5etools | Custom (non-commercial) | ⚠️ Restricted |

**Recommendation:** Parse from the official PDF (CC-BY-4.0) rather than relying on outdated community datasets. Use community data only for validation/cross-reference.

---

## 4. Extraction Approach Comparison

### 4.1 Approach A: Direct PDF Parsing (Recommended)

**Tools:** PdfPig (primary), PdfiumViewer (fallback)

**Pros:**
- Single source of truth (the official PDF)
- Preserves all structure (positions, fonts, layout)
- No intermediate conversion loss
- Handles two-column layout natively via block sorting
- Can extract TOC/bookmarks for document hierarchy

**Cons:**
- Table reconstruction requires spatial logic
- Multi-column text needs column detection
- More code to write

**Implementation strategy:**
```csharp
// 1. Extract all pages with PdfPig
// 2. Get text blocks with positions (x, y, width, height)
// 3. Sort blocks by Y then X to handle two-column layout
// 4. Detect headers via font (GillSans-SemiBold, size ≥11, bold)
// 5. Reconstruct tables by aligning cells horizontally
// 6. Use TOC for section hierarchy
```

### 4.2 Approach B: Convert to Markdown/HTML First

**Tools:** 
- **pandoc** (`pandoc -f pdf -t markdown`) - poor PDF support
- **pdf2htmlEX** - good layout preservation, HTML output
- **marker** (marker-project/marker) - ML-based, excellent for scientific PDFs
- **PyMuPDF (fitz)** - `page.get_text("markdown")` - experimental

**Pros:**
- Easier downstream parsing (Markdown/HTML parsers are mature)
- Tables may convert to Markdown tables
- Can use existing MD/HTML tooling

**Cons:**
- **Conversion loss**: PDF → Markdown is lossy for complex layouts
- Two-column layout often merges incorrectly
- Table structure often flattened
- Font/style info lost
- Adds dependency on external tools

**Verdict:** Not recommended for SRD. The two-column spell/class layouts and precise tables need positional fidelity.

### 4.3 Approach C: Hybrid (PDF → Structured Intermediate → JSON)

1. **PdfPig** → Extract positioned text blocks + font info
2. **Custom logic** → Detect sections, tables, columns
3. **Serialize** → Intermediate JSON with full fidelity
4. **Transform** → Domain-specific JSON (classes, spells, monsters)

---

## 5. Table Handling Strategies

### 5.1 Class Features Tables (Level Progression)

**Structure:** Grid with 12 columns (Level, Prof Bonus, Features, Cantrips, Slots 1–9)

**Detection:**
- Header row contains: "Level", "Proficiency Bonus", "Class Features", "Cantrips", "1", "2", ..., "9"
- Rows have Level 1–20
- Left column text spans multiple lines (features list)

**Extraction:**
```csharp
// Group text blocks by Y-position (row)
// Within row, sort by X-position (column)
// Handle multi-line cell content (features column)
```

### 5.2 Spell Lists

**Structure:** 3 columns: Spell | School | Special (C/R/M)

**Detection:**
- Header: "Spell", "School", "Special"
- Rows: Spell name, school abbreviation, tags
- Organized by spell level sections

### 5.3 Monster Stat Blocks - Ability Scores Table

**Structure:** 6 rows (STR/DEX/CON/INT/WIS/CHA) × 3 cols (Score, Mod, Save)

**Detection:**
- "Ability Scores" header
- 6 consecutive rows with ability abbreviations
- Numeric values aligned in columns

### 5.4 Equipment Tables

**Structure:** Standard row/column grids with headers

**Detection:**
- Regular spacing, clear headers
- Can use PdfPig's `Page.GetWords()` + spatial clustering

### 5.5 General Table Reconstruction Algorithm

```csharp
// 1. Get all text words with bounding boxes
var words = page.GetWords();

// 2. Cluster words into rows by Y-position (tolerance ~2-3pt)
// 3. Within each row, cluster into columns by X-position
// 4. Detect header row (bold font, specific keywords)
// 5. Map subsequent rows to columns
// 6. Handle merged cells (spanning) via width analysis
```

---

## 6. Text Structure Recovery

### 6.1 Header Detection

```csharp
bool IsHeader(TextBlock block) {
    var span = block.Spans.FirstOrDefault();
    return span != null 
        && span.FontName.Contains("GillSans-SemiBold") 
        && span.FontSize >= 11 
        && (span.Flags & 16) != 0; // Bold flag
}
```

**Header levels by font size:**
- 18pt → Level 1 (Major section)
- 14pt → Level 2 (Chapter)
- 11-12pt → Level 3 (Subsection)
- 9-10pt bold → Inline bold (not structural)

### 6.2 Two-Column Layout Handling

**Algorithm:**
1. Get all text blocks with bounding boxes
2. Find page center X (≈ 300pt for 612pt wide page)
3. Split blocks: `LeftColumn = blocks.Where(b => b.CenterX < pageCenter)`
4. `RightColumn = blocks.Where(b => b.CenterX >= pageCenter)`
5. Sort each column by Y (top to bottom)
6. Concatenate: LeftColumn + RightColumn

### 6.3 List Detection

- Bullet points: `•` or `�` (U+2022 or replacement char)
- Numbered: `1.`, `2.`, etc.
- Indented blocks with consistent left margin

### 6.4 Cross-Reference Resolution

- TOC entries → page numbers → section hierarchy
- "see 'Rules Glossary'" → link to glossary section
- Spell lists → spell description pages
- Class feature tables → feature descriptions

---

## 7. Validation Strategies

### 7.1 JSON Schema Definitions

**Core schemas needed:**
```json
// Class.json
{
  "name": "string",
  "hitDie": "string",
  "primaryAbility": ["string"],
  "savingThrowProficiencies": ["string"],
  "skillProficiencies": { "choose": "int", "from": ["string"] },
  "features": [
    { "level": "int", "name": "string", "description": "string" }
  ],
  "spellcasting": { "ability": "string", "slotsPerLevel": [[int]] },
  "subclasses": [{ "name": "string", "features": [...] }]
}

// Spell.json
{
  "name": "string",
  "level": "int",
  "school": "string",
  "classes": ["string"],
  "castingTime": "string",
  "range": "string",
  "components": { "V": true, "S": true, "M": "string?" },
  "duration": "string",
  "description": "string",
  "higherLevels": "string?"
}

// Monster.json
{
  "name": "string",
  "size": "enum[Tiny,Small,Medium,Large,Huge,Gargantuan]",
  "type": "string",
  "alignment": "string",
  "ac": "int",
  "hp": { "average": "int", "formula": "string" },
  "speed": { "walk": "int", "fly": "int?", "swim": "int?" },
  "abilities": { "str": "int", "dex": "int", "con": "int", "int": "int", "wis": "int", "cha": "int" },
  "saves": { "str": "int?", "dex": "int?", ... },
  "skills": { "perception": "int", "stealth": "int?" },
  "resistances": ["string"],
  "immunities": ["string"],
  "senses": "string",
  "languages": ["string"],
  "cr": "string",
  "traits": [{ "name": "string", "description": "string" }],
  "actions": [{ "name": "string", "description": "string" }],
  "legendaryActions": [{ "name": "string", "description": "string" }]
}
```

### 7.2 Cross-Reference Counts (Expected Totals)

| Content Type | Expected Count (5.2.1) | Validation Method |
|--------------|------------------------|-------------------|
| Classes | 12 | TOC "Classes" section |
| Subclasses | ~20+ | Count in class sections |
| Spells | ~350 | Spell list TOC entries |
| Monsters | ~200 | Monster TOC entries |
| Feats | ~50 | Feats section |
| Backgrounds | ~15 | Backgrounds section |
| Species | ~10 | Species section |
| Magic Items | ~100 | Equipment section |

### 7.3 Unit Test Strategy

```csharp
[Test] public void Bard_Class_Has_20_Levels_Of_Features() { ... }
[Test] public void Fireball_Is_3rd_Level_Evocation() { ... }
[Test] public void Ancient_Red_Dragon_Has_CR_21() { ... }
[Test] public void All_Classes_Have_Hit_Die_Defined() { ... }
[Test] public void Spell_Slots_Match_PHB_Table_For_Each_Class() { ... }
[Test] public void Monster_Ability_Scores_Have_Mod_And_Save() { ... }
```

### 7.4 Golden Master Tests

- Parse PDF → JSON
- Commit JSON as "golden master"
- Future runs: diff against golden master
- Flag: new content, missing content, structural changes

---

## 8. Sample Code Patterns (PdfPig)

### 8.1 Basic Text Extraction with Positions

```csharp
using PdfPig;
using PdfPig.Content;

var json = new List<PageData>();

using (var doc = PdfDocument.Open("SRD_CC_v5.2.1.pdf"))
{
    foreach (var page in doc.GetPages())
    {
        var blocks = page.GetBlocks();
        var words = page.GetWords();
        var letters = page.GetLetters();
        
        // Blocks have: BoundingBox, Text, Font, FontSize, Color
        foreach (var block in blocks)
        {
            json.Add(new PageData {
                PageNumber = page.Number,
                Bounds = block.BoundingBox,
                Text = block.Text,
                FontName = block.FontName,
                FontSize = block.FontSize,
                IsBold = (block.FontDetail?.Flags & FontFlags.Bold) != 0,
                IsItalic = (block.FontDetail?.Flags & FontFlags.Italic) != 0
            });
        }
    }
}
```

### 8.2 Header Detection

```csharp
public bool IsSectionHeader(Block block)
{
    return block.FontName.Contains("GillSans-SemiBold")
        && block.FontSize >= 11
        && (block.FontDetail.Flags & FontFlags.Bold) != 0;
}

public int GetHeaderLevel(Block block)
{
    return block.FontSize switch
    {
        >= 17 => 1,
        >= 13 => 2,
        >= 10 => 3,
        _ => 0
    };
}
```

### 8.3 Two-Column Text Ordering

```csharp
public IEnumerable<Block> GetReadingOrderBlocks(Page page)
{
    var blocks = page.GetBlocks().ToList();
    var pageCenter = page.Width / 2.0;
    
    var leftColumn = blocks
        .Where(b => b.BoundingBox.Centroid.X < pageCenter)
        .OrderBy(b => b.BoundingBox.Top)  // Top to bottom
        .ThenBy(b => b.BoundingBox.Left);
    
    var rightColumn = blocks
        .Where(b => b.BoundingBox.Centroid.X >= pageCenter)
        .OrderBy(b => b.BoundingBox.Top)
        .ThenBy(b => b.BoundingBox.Left);
    
    return leftColumn.Concat(rightColumn);
}
```

### 8.4 Table Row/Column Reconstruction

```csharp
public class TableCell
{
    public string Text { get; set; }
    public PdfRectangle Bounds { get; set; }
    public int Row { get; set; }
    public int Col { get; set; }
}

public List<List<TableCell>> ExtractTable(Page page, double yTop, double yBottom)
{
    var words = page.GetWords()
        .Where(w => w.BoundingBox.Bottom > yBottom && w.BoundingBox.Top < yTop)
        .OrderBy(w => w.BoundingBox.Top)
        .ThenBy(w => w.BoundingBox.Left)
        .ToList();
    
    // Cluster into rows (Y tolerance)
    var rows = new List<List<Word>>();
    foreach (var word in words)
    {
        var row = rows.LastOrDefault(r => 
            Math.Abs(r.First().BoundingBox.Top - word.BoundingBox.Top) < 3);
        if (row == null) rows.Add(row = new List<Word>());
        row.Add(word);
    }
    
    // For each row, cluster into columns (X tolerance)
    var table = new List<List<TableCell>>();
    for (int r = 0; r < rows.Count; r++)
    {
        var cols = new List<TableCell>();
        var rowWords = rows[r].OrderBy(w => w.BoundingBox.Left).ToList();
        
        // Simple: group by large X gaps
        double lastX = -1;
        int col = 0;
        var cellText = new List<string>();
        
        foreach (var w in rowWords)
        {
            if (lastX >= 0 && w.BoundingBox.Left - lastX > 15) // Gap threshold
            {
                cols.Add(new TableCell { 
                    Text = string.Join(" ", cellText), 
                    Row = r, Col = col++,
                    Bounds = ComputeBounds(cellText) 
                });
                cellText.Clear();
            }
            cellText.Add(w.Text);
            lastX = w.BoundingBox.Right;
        }
        if (cellText.Any())
            cols.Add(new TableCell { Text = string.Join(" ", cellText), Row = r, Col = col });
        
        table.Add(cols);
    }
    return table;
}
```

### 8.5 Font/Style Detection for Special Elements

```csharp
public enum TextElementType
{
    Body,
    Header,
    BoldInline,
    ItalicInline,
    TableHeader,
    StatBlockLabel,  // e.g., "Armor Class", "Hit Points"
    SpellName,
    MonsterName
}

public TextElementType ClassifyBlock(Block block)
{
    var font = block.FontName;
    var size = block.FontSize;
    var bold = (block.FontDetail.Flags & FontFlags.Bold) != 0;
    var italic = (block.FontDetail.Flags & FontFlags.Italic) != 0;
    var text = block.Text.Trim();
    
    if (font.Contains("GillSans-SemiBold") && size >= 11 && bold)
        return TextElementType.Header;
    
    if (font.Contains("Optima-Bold") && size >= 9)
        return TextElementType.TableHeader;
    
    if (bold && text.EndsWith(":") && text.Split(' ').Length <= 3)
        return TextElementType.StatBlockLabel; // "Armor Class", "Hit Points"
    
    if (font.Contains("GillSans-SemiBold") && size >= 14 && bold)
        return TextElementType.MonsterName;
    
    return TextElementType.Body;
}
```

### 8.6 TOC/Bookmark Extraction

```csharp
using (var doc = PdfDocument.Open("SRD_CC_v5.2.1.pdf"))
{
    var bookmarks = doc.GetBookmarks();
    
    foreach (var bm in bookmarks)
    {
        Console.WriteLine($"Level {bm.Level}: {bm.Title} -> Page {bm.PageNumber}");
        // Recurse into bm.Children
    }
}
```

---

## 9. Recommended Implementation Plan

### Phase 1: Foundation (Week 1)
- [ ] Set up PdfPig project, extract all pages to raw positioned blocks
- [ ] Implement two-column reading order
- [ ] Extract TOC/bookmarks for document hierarchy
- [ ] Header detection and section tree building

### Phase 2: Content Type Parsers (Week 2-3)
- [ ] **Class parser:** Features tables → structured JSON
- [ ] **Spell parser:** Spell lists + descriptions → JSON
- [ ] **Monster parser:** Stat blocks → JSON
- [ ] **Equipment parser:** Tables → JSON

### Phase 3: Cross-References & Validation (Week 3-4)
- [ ] Link spells in class lists to spell descriptions
- [ ] Link monsters in TOC to stat blocks
- [ ] JSON Schema validation
- [ ] Unit tests against known values
- [ ] Golden master JSON commit

### Phase 4: Polish (Week 4)
- [ ] Handle edge cases (multi-page tables, split stat blocks)
- [ ] Performance optimization (parallel page processing)
- [ ] Documentation & CLI tool

---

## 10. References & Sources

### PDF Analysis
- Direct inspection via PyMuPDF (fitz) - see Section 1

### Library Licenses
- PdfPig: https://github.com/UglyToad/PdfPig (Apache-2.0)
- PDFsharp: https://github.com/empira/PDFsharp (MIT)
- QuestPDF: https://github.com/QuestPDF/QuestPDF (MIT)
- PdfiumViewer: https://github.com/pvginkel/PdfiumViewer (MIT)
- iText 7: https://itextpdf.com/en/products/itext-7 (AGPL)
- Syncfusion: https://www.syncfusion.com/pdf-framework/net-core (Commercial)
- Docotic.Pdf: https://bitmiracle.com/pdf-library/ (Commercial)
- Spire.PDF: https://www.e-iceblue.com/Introduce/free-pdf-component.html (Freeware)

### Community Datasets
- 5e-bits/5e-srd: https://github.com/5e-bits/5e-srd
- Beyond-Future/DnD-5e-SRD: https://github.com/Beyond-Future/DnD-5e-SRD
- gahners/srd-data: https://github.com/gahners/srd-data
- Open5e: https://open5e.com
- 5etools: https://5etools.com

### SRD License
- Wizards of the Coast SRD 5.2.1: CC-BY-4.0
- https://creativecommons.org/licenses/by/4.0/

### Tools
- PyMuPDF (fitz): https://pymupdf.readthedocs.io/
- pdf2htmlEX: https://github.com/pdf2htmlEX/pdf2htmlEX
- marker: https://github.com/VikParuchuri/marker
- pandoc: https://pandoc.org/

---

## Appendix: Quick Reference - PDF Page Map

| Pages | Content |
|-------|---------|
| 1 | Title / Legal |
| 2–4 | Table of Contents (full index) |
| 5–18 | Playing the Game |
| 19–27 | Character Creation |
| 28–35 | Barbarian + Bard |
| 36–45 | Cleric + Druid |
| 46–52 | Fighter + Monk |
| 53–60 | Paladin + Ranger |
| 61–67 | Rogue + Sorcerer |
| 68–76 | Warlock + Wizard |
| 77–85 | Subclasses (Berserker, Champion, etc.) |
| 86–111 | Equipment |
| 105–106 | Spellcasting Rules |
| 107–252 | Spell Descriptions (A–Z) |
| 253 | Monsters Introduction |
| 254–255 | Stat Block Rules |
| 256–364 | Monster Stat Blocks (A–Z) |
# 0054: Selectable Tilesets, Native 8x8 Rendering, and Classic ASCII Default

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issues:** Playtest feedback and #209 (selectable tile renderers)

## Context

The TUI hardcoded a single pixel tileset: DawnLike 16x16 (CC-BY 4.0, attribution required). Playtest feedback found 16x16 tiles too large on screen and the old downscaled 8x8 zoom mode ugly; the player switched back to Classic ASCII. The codebase is MIT licensed, so newly bundled assets must be MIT-compatible (CC0 or MIT; no GPL/AGPL, CC-BY-SA/LPC, or non-commercial licenses).

## Decision

- Replace the DawnLike-specific `DawnLikeTileRenderer` with a generic `PixelTileRenderer` registry that loads native tile sizes (8 or 16 pixels), uses per-tileset sprite maps with glyph-fallback tiles for missing terrain/features, and renders half-block ANSI output at native resolution without downscaling 16x16 sprites to 8x8.
- Keep Classic ASCII plus three pixel-tile renderers selectable in Settings or via the `P` cycle action:
  - **Classic ASCII** — new default for new/reset settings; compact text glyphs.
  - **Kenney Micro Roguelike 8x8** — CC0 1.0, native 8x8 pixels (8 columns x 4 half-block rows per tile, about 1/4 the screen area of 16x16).
  - **0x72 DungeonTileset II 16x16** — CC0 1.0, native 16x16 pixels.
  - **DawnLike 16x16** — existing CC-BY 4.0 option retained with attribution/license notice preserved.
- Retired `DawnLikeZoom8` remains in the enum only for settings migration and normalizes to `DawnLikeNative16` when available. Persisted modes whose assets are unavailable normalize to Classic ASCII. Cycling skips unavailable renderers.
- Bundle only the assets needed for TUI rendering with their license notices; record all packs and licenses in `DEPENDENCIES.md`. Do not add share-alike or non-commercial tilesets.

## Consequences

- **Positive:** players can choose a compact native 8x8 tileset, an alternative 16x16 style, the existing DawnLike look, or ASCII; screen footprint respects native art; new defaults avoid surprising screen-space usage; bundled asset licensing remains compatible with MIT distribution.
- **Trade-offs / Risks:** 0x72 and Kenney Micro do not cover every terrain/feature sprite, so some cells use crisp glyph-fallback tiles; Kenney Micro renders 4x fewer detail pixels per tile and uses a dark/slate palette; existing users who selected DawnLike keep it via persisted settings.
- **Tests / Verification:** integration tests assert all three pixel tilesets load and render, native 8x8 vs 16x16 half-block row counts and glyph resolution, catalog cycling/fallback/retired-mode normalization, and settings default/round-trip behavior. `DEPENDENCIES.md`, `GLOSSARY.md`, CLI reference, protocol guide, and ADR updated.

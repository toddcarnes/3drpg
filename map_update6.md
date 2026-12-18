## Destination

A shipped, cross-platform (Windows/macOS/Linux) RPG game implementing SRD 5.2.1 rules, with a headless engine server supporting multiple UI clients (TUI via Spectre.Console, 2D Gold Box via Godot/C#, future 3D via Godot), an Avalonia-based mod creation tool for data-driven content authoring, and native multiplayer over Tailscale/TCP. MIT licensed.

## Notes

**Domain**: D&D 5e (SRD 5.2.1) rules engine, client-server architecture, cross-platform .NET game development.

**Skills to consult**: domain-modeling (for glossary/ADRs), grilling (for design decisions), research (for SRD parsing, .NET game dev patterns), tdd (for rules engine testing).

**Standing preferences**:
- C# (.NET 8+), MIT-compatible libraries only
- Engine as server (headless), UIs as clients via MessagePack/TCP
- Hybrid state model: domain objects for rules, ECS-lite for spatial/combat
- Pure functions + pattern matching for rules engine
- Hybrid content pipeline: JSON (dev, hot reload) → MessagePack (release)
- JSON for modding, SQLite for saves
- Single solution: Engine.Core, Engine.Server, Engine.Protocol, UI.TUI, UI.Godot2D, Tools.ModTool
- Start with SRD core (4 classes, 4 races, levels 1-5), expand to full SRD 5.2.1
- First milestone: mini-dungeon (3 rooms, 2 combats, loot, level up) in TUI
- Unit tests for core mechanics first, integration tests later

## Decisions so far

- [SRD Data Ingestion Pipeline](https://github.com/toddcarnes/3drpg/issues/2): Parse SRD 5.2.1 PDF directly using PdfPig (Apache 2.0) with spatial analysis for two-column layout and table reconstruction; output structured JSON with schemas; no existing 5.2.1 dataset available; ~4 week implementation in 4 phases.
- [Rules Engine Core Architecture](https://github.com/toddcarnes/3drpg/issues/3): Pure functional core with GameState/CombatState separation; IAction discriminated union; composable damage pipeline; data-driven conditions; SpellEffect hierarchy; centralized advantage calculation; reaction queue; explicit TurnState; SpellcastingState on Character.
- [Network Protocol Schema](https://github.com/toddcarnes/3drpg/issues/4): MessagePack/TCP with length-prefixed framing; per-session HMAC-SHA256 on state messages; 5 message categories (Connection, State Sync, Player Actions, Server Events, Mod Tool Admin); server-authoritative anti-cheat; ModTool as admin client with elevated permissions.
- [Engine.Server Lifecycle](https://github.com/toddcarnes/3drpg/issues/5): Generic Host with BackgroundService; dual-phase 20Hz loop (network I/O + simulation); in-memory multi-game sessions; Pipelines+Socket networking; graceful shutdown with auto-save; player freeze-on-disconnect with reconnection support.
- [Project Structure & Solution Setup](https://github.com/toddcarnes/3drpg/issues/6): Solution with 6 projects (Engine.Core, Engine.Protocol, Engine.Server, UI.TUI, UI.Godot2D, Tools.ModTool); all dependencies installed; `dotnet build` succeeds.
- [Content Pipeline](https://github.com/toddcarnes/3drpg/issues/13): JSON→MessagePack compilation with NJsonSchema validation; 7 JSON schemas; dev-mode hot reload; manifest generation; cross-reference validation; documentation (README, DEPENDENCIES, CONTRIBUTING).

## Not yet specified

- **Character creation flow**: Stat generation, class/race selection, equipment, validation against SRD rules
- **Combat system**: Initiative, turn order, action economy (action/bonus/reaction/movement), attack rolls, saves, damage, conditions, death/dying
- **Spell system**: Slot management, preparation, casting, concentration, area effects, duration tracking
- **Exploration system**: Movement, vision/lighting, secret detection, traps, rest (short/long), random encounters
- **Inventory/equipment**: Weight, slots, attunement, magic items, containers, currency
- **Progression**: XP, leveling up, feature selection, spell learning, HP increases
- **TUI client architecture**: Spectre.Console layout, input handling, state synchronization, rendering pipeline
- **Godot 2D client architecture**: Scene structure, sprite/animation system, input mapping, network interpolation
- **Mod tool (Avalonia) architecture**: Data grid/tree editors for classes, races, spells, items, monsters; validation; export to JSON
- **Save/load system**: SQLite schema, versioning, migration, serialization of game state
- **Multiplayer authority**: Server-authoritative vs client-predicted, reconnection, latency compensation
- **Testing infrastructure**: xUnit projects, property-based testing (FsCheck), combat scenario fixtures
- **CI/CD**: GitHub Actions for build, test, publish (cross-platform), release automation
- **Documentation**: Architecture decision records (ADRs), API docs, modding guide, contributor guide

## Out of scope

- 3D client implementation (designed for, but not built in this effort)
- Visual scripting for mods (data-driven only; scripting API designed for later)
- Full SRD 5.2.1 content at launch (core only; full SRD is expansion)
- AI/automation for NPCs (basic combat AI only)
- Persistent world / MMO features (session-based multiplayer only)
- Console ports (Windows/macOS/Linux desktop only)
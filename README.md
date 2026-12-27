# 3DRPG

A cross-platform RPG game engine implementing the D&D 5e SRD 5.2.1 rules, with a headless server architecture supporting multiple UI clients and a data-driven mod creation tool.

## Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                      Engine.Server                          │
│  (Headless, authoritative game state, rules engine)         │
└───────────────┬───────────────────────┬─────────────────────┘
                │                       │
        ┌───────▼───────┐       ┌───────▼───────┐
        │   UI.TUI      │       │  UI.Godot2D   │
        │Spectre.Console│       │ (Godot 4/C#)  │
        └───────────────┘       └───────────────┘
                │                       │
        ┌───────▼───────────────────────▼───────┐
        │          Tools.ModTool                │
        │      (Avalonia, content editor)       │
        └───────────────────────────────────────┘
```

All clients connect to the server via **MessagePack over TCP** with length-prefixed framing; players authenticate with profile usernames and passwords (PBKDF2-SHA256 hashes stored server-side).

## Projects

| Project | Description | Tech Stack | Status |
|---------|-------------|------------|--------|
| `Engine.Core` | Domain models, pure functional rules engine, content loaders & validators | .NET 8, MessagePack | Active (NuGet: `ThreeDRPG.Engine.Core`) |
| `Engine.Protocol` | MessagePack message contracts and framing for network communication | .NET 8, MessagePack | Active (NuGet: `ThreeDRPG.Engine.Protocol`) |
| `Engine.Server` | Headless game server, event-driven TCP networking, SQLite persistence | .NET 8, SQLite | Active |
| `UI.TUI` | Terminal UI client (roguelike exploration, combat, character creation, co-op lobby) | .NET 8, Spectre.Console | Active |
| `ContentPipeline` | Build-time JSON Schema (Draft-07 / 2020-12) validator and pack compiler to MessagePack / `.3drpgpack` | .NET 8, NJsonSchema, MessagePack | Active |
| `SRDExtractor` | SRD 5.2.1 PDF parser generating structured JSON content | .NET 8, PdfPig, NJsonSchema | Active (dev tool) |
| `Tools.ModTool` | Cross-platform mod/content editor | .NET 8, Avalonia 11, MVVM | Shell (UI planned) |
| `UI.Godot2D` | 2D Gold Box style client | Godot 4, C# | Planned |
| `Engine.Core.Tests` | Unit, scenario fixture, and FsCheck property-based tests | xUnit, FsCheck, Coverlet | Active |
| `Engine.Server.Tests` | Server service, persistence, lobby, and protocol tests | xUnit, Coverlet | Active |
| `Engine.Integration.Tests` | End-to-end TCP server + TUI client integration tests | xUnit, Coverlet | Active |

## Quick Start

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) (target framework `net8.0`)
- [.NET 9.0.200+ or .NET 10 SDK](https://dotnet.microsoft.com/download) (for `RPGEngine.slnx` solution file support)
- [Godot 4.3+ (.NET)](https://godotengine.org/download) (optional, for future `UI.Godot2D`)

### Build

```bash
dotnet build RPGEngine.slnx -c Release
```

### Run TUI Client (Solo or Co-op)

```bash
dotnet run --project UI.TUI
```

In the TUI main menu, choosing **Play Solo** or **Host Co-op Game** launches a standalone detached `Engine.Server` automatically when connecting to loopback. The client resolves the server from `--server-path <path>`, then the `THREEDRPG_SERVER_PATH` environment variable, then a co-located `Engine.Server` next to the `UI.TUI` executable; it does not search repository or build-output paths. Choosing **Join Co-op Game** connects directly to an existing server (localhost or Tailscale IP:port), so client-only players do not need a local server installation. If no local server can be found, the main menu only offers Join Co-op Game and Set Server Path (plus Help/Settings/Quit).

When running from a source checkout, either point the client at the built server or start the server separately:

```bash
# Option 1: tell UI.TUI where the built server is
dotnet run --project UI.TUI -c Release --no-build -- --server-path Engine.Server/bin/Release/net8.0/Engine.Server.exe

# Option 2: start Engine.Server yourself, then run UI.TUI normally
dotnet run --project Engine.Server -c Release --no-build
dotnet run --project UI.TUI -c Release --no-build
```

### Run Standalone Server

```bash
dotnet run --project Engine.Server
```

## Testing & Coverage

Run the full test suite (unit, property-based, server, and integration tests):

```bash
dotnet test RPGEngine.slnx -c Release --collect:"XPlat Code Coverage" --results-directory TestResults
```

Enforce the CI coverage threshold (`>= 75%` line coverage on `Engine.Core`):

```powershell
./scripts/check-coverage.ps1 -ResultsDirectory TestResults -PackageName Engine.Core -MinLineCoveragePercent 75
```

Verify protocol guide and documentation drift (also run in CI on Linux, Windows, and macOS):

```powershell
pwsh ./scripts/verify-protocol-docs.ps1
```

Verify the generated C# API reference matches the XML documentation on the public API surface (also run in CI on Linux, Windows, and macOS):

```powershell
pwsh ./scripts/generate-api-reference.ps1 -Check
```

## Content Pipeline

The content pipeline validates all built-in **Content Packs** (`Content/Base/`, `Content/Campaigns/`, `Content/Mods/`) against JSON Schemas (`Content/Schemas/`, Draft-07 / 2020-12, **37** content types plus the pack manifest schema), runs cross-reference and domain-rule checks, and compiles them to MessagePack and `.3drpgpack` archives under `Content/Compiled/`:

```bash
# Release validation, MessagePack compilation & .3drpgpack packaging
dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled

# Validation-only mode (no MessagePack/archive output; not a watcher)
dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled --dev
```

Content packs under `Content/`:
- **Base Rules** (`Content/Base/`): classes, species, backgrounds, feats, skills, languages, conditions, spells, items, monsters, light sources, traps, hazards, crafting recipes, services, crimes, economy policies
- **Campaigns** (`Content/Campaigns/<id>/`): scenes, world states, dialogues, quests, localizations, factions, jurisdictions, merchants, encounter tables, loot tables, NPC templates, name tables, name cultures, worldgen themes, quest templates, and faction/jurisdiction/economy/merchant/dialogue archetypes
- **Mods** (`Content/Mods/`): optional mod packs layered on Base Rules and Campaigns
- **Schemas** (`Content/Schemas/`): content schemas (Draft-07 / 2020-12) and `pack.schema.json`
- **Compiled** (`Content/Compiled/`): generated `*.3drpgpack` archives; published `Engine.Server` artifacts ship only these compiled archives (no loose source packs). At runtime a fresh compiled archive is preferred over loose source for the same pack when present; compiled-only deployments work without loose JSON. If neither compiled nor loose content can be found, startup fails with an actionable content error.

See [docs/modding-guide.md](docs/modding-guide.md) for the Modding & Content Authoring Guide (pack manifests, load order, schema/content-type reference, the validated example Mod, procedural generator packs, and world export).

## Publishing & Releases

Self-contained, partially trimmed (`TrimMode=partial`), ReadyToRun publish profiles are checked in for `linux-x64`, `win-x64`, `osx-x64`, and `osx-arm64`:

```bash
dotnet publish Engine.Server/Engine.Server.csproj -c Release /p:PublishProfile=win-x64
dotnet publish UI.TUI/UI.TUI.csproj -c Release /p:PublishProfile=win-x64
dotnet publish Tools.ModTool/Tools.ModTool.csproj -c Release /p:PublishProfile=win-x64
```

GitHub Actions workflows:
- [`.github/workflows/ci.yml`](.github/workflows/ci.yml) — Cross-platform build, documentation/API-reference verification, content validation, tests, coverage gate, and build artifacts on `ubuntu-latest`, `windows-latest`, and `macos-latest`.
- [`.github/workflows/release.yml`](.github/workflows/release.yml) — Tagging `v*` builds all platform archives and NuGet packages and creates a **Draft** GitHub Release with `SHA256SUMS.txt`. Publishing the release pushes strong-named `ThreeDRPG.Engine.Core` and `ThreeDRPG.Engine.Protocol` packages to NuGet.org (when `NUGET_API_KEY` is configured). This single-stream workflow is pre-policy placeholder and will be refactored for the per-product streams defined in [ADR 0039](docs/adr/0039-product-versioning-and-component-release-streams.md).

Published NuGet packages are `ThreeDRPG.Engine.Core` and `ThreeDRPG.Engine.Protocol`. Both are pre-release (`0.1.x`), so pre-release API compatibility is not guaranteed; see the [Engine API Reference](docs/api/README.md), [ADR 0039](docs/adr/0039-product-versioning-and-component-release-streams.md) for the versioning and release-stream policy (`engine-v*`, `tui-v*`, `modtool-v*`, `client2d-v*`, `client3d-v*`), and [ADR 0040](docs/adr/0040-post-1.0-compatibility-and-breaking-change-policy.md) for the post-1.0 compatibility and breaking-change contract.

## Configuration

Server and client configuration is via command-line switches. See [docs/cli-reference.md](docs/cli-reference.md) for the complete reference.

```bash
# Host a LAN / Tailscale co-op server
Engine.Server --bind 0.0.0.0 --port 7777

# Store saves, packs, and profiles in a custom data directory
Engine.Server --data-dir D:\Games\3drpg-data
```

## Multiplayer

- **Solo**: Client launches a standalone local `Engine.Server` when Solo is selected.
- **Co-op**: Host launches `Engine.Server`, friends connect via LAN or Tailscale IP:port.
- Same server-authoritative protocol for all modes.

## Documentation

- [GLOSSARY.md](GLOSSARY.md) — Shared domain terminology and canonical definitions
- [docs/protocol-guide.md](docs/protocol-guide.md) — Language-agnostic Client/Server Protocol Guide for third-party clients (framing, frozen protocol-version handshake, MessagePack envelope, message catalog, flows, projection, visibility, errors, client tips)
- [docs/modding-guide.md](docs/modding-guide.md) — Modding & Content Authoring Guide (Content Pack manifests, load order, JSON schema/content-type reference, ContentPipeline validation/compilation, procedural generator packs, world creation/export, and mod tooling status)
- [docs/api/README.md](docs/api/README.md) — Generated Engine API Reference for the public C# API of `Engine.Core`, `Engine.Protocol`, and `Engine.Server` (built from XML documentation comments; regenerate with `pwsh ./scripts/generate-api-reference.ps1`)
- [scripts/verify-protocol-docs.ps1](scripts/verify-protocol-docs.ps1) — Cross-platform drift check for the protocol guide and top-level docs (run `pwsh ./scripts/verify-protocol-docs.ps1`; also run in CI on Linux, Windows, and macOS)
- [scripts/generate-api-reference.ps1](scripts/generate-api-reference.ps1) — Cross-platform Engine API Reference generator/check (`pwsh ./scripts/generate-api-reference.ps1` to regenerate, `-Check` to verify in CI)
- [docs/adr/](docs/adr/README.md) — Architecture Decision Records (ADRs 0001–0036)
- [docs/cli-reference.md](docs/cli-reference.md) — Command-line reference for `Engine.Server`, `UI.TUI`, and developer tools
- [docs/research/](docs/research/) — Research reports (e.g., SRD PDF parsing)
- [docs/release-notes-template.md](docs/release-notes-template.md) — Release notes template
- [DEPENDENCIES.md](DEPENDENCIES.md) — Full dependency & license inventory
- [CONTRIBUTING.md](CONTRIBUTING.md) — Coding standards, branching, and PR guidelines

## License

MIT License - see [LICENSE](LICENSE) file.

All dependencies are MIT-compatible. See [DEPENDENCIES.md](DEPENDENCIES.md) for full list.

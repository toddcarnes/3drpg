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
        │ (Spectre.Console)     │ (Godot 4/C#)  │
        └───────────────┘       └───────────────┘
                │                       │
        ┌───────▼───────────────────────▼───────┐
        │          Tools.ModTool                │
        │      (Avalonia, content editor)       │
        └───────────────────────────────────────┘
```

All clients connect to the server via **MessagePack over TCP** with per-session HMAC-SHA256 authentication.

## Projects

| Project | Description | Tech Stack | Status |
|---------|-------------|------------|--------|
| `Engine.Core` | Domain models, pure functional rules engine, content loaders & validators | .NET 8, MessagePack | Active (NuGet: `ThreeDRPG.Engine.Core`) |
| `Engine.Protocol` | MessagePack message contracts and framing for network communication | .NET 8, MessagePack | Active (NuGet: `ThreeDRPG.Engine.Protocol`) |
| `Engine.Server` | Headless game server, 20Hz loop, TCP networking, SQLite persistence | .NET 8, Generic Host, SQLite | Active |
| `UI.TUI` | Terminal UI client (roguelike exploration, combat, character creation, co-op lobby) | .NET 8, Spectre.Console | Active prototype |
| `ContentPipeline` | Build-time JSON Schema (Draft-07) validator and JSON → MessagePack compiler | .NET 8, NJsonSchema, MessagePack | Active |
| `SRDExtractor` | SRD 5.2.1 PDF parser generating structured JSON content | .NET 8, PdfPig, NJsonSchema | Active |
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

In the TUI main menu, choosing **Play Solo** or **Host Co-op Game** launches a standalone detached `Engine.Server` automatically; choosing **Join Co-op Game** connects directly to an existing server (localhost or Tailscale IP:port).

### Run Standalone Server

```bash
dotnet run --project Engine.Server
```

## Testing & Coverage

Run the full test suite (405+ unit, property-based, server, and integration tests):

```bash
dotnet test RPGEngine.slnx -c Release --collect:"XPlat Code Coverage" --results-directory TestResults
```

Enforce the CI coverage threshold (`>= 75%` line coverage on `Engine.Core`):

```powershell
./scripts/check-coverage.ps1 -ResultsDirectory TestResults -PackageName Engine.Core -MinLineCoveragePercent 75
```

## Content Pipeline

The content pipeline validates all **31** structured JSON content types against Draft-07 JSON Schemas (`Content/Schemas/`), runs cross-reference and graph integrity checks, and compiles them to MessagePack (`Content/Compiled/`):

```bash
# Release validation & MessagePack compilation
dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled

# Development mode (hot reload)
dotnet run --project ContentPipeline/ContentPipeline.csproj -- --dev
```

Content categories under `Content/`:
- **SRD Rules & Entities**: `Classes`, `Species`, `Spells`, `Items`, `Monsters`, `Backgrounds`, `Feats`, `Skills`, `Languages`, `Conditions`
- **Exploration & Encounters**: `Scenes`, `LightSources`, `Traps`, `EncounterTables`, `Hazards`
- **Narrative, World & Social**: `WorldStates`, `Dialogues`, `Quests`, `Localizations`, `Factions`, `Crimes`, `Jurisdictions`
- **Economy & Crafting**: `Merchants`, `Services`, `CraftingRecipes`, `EconomyPolicies`
- **Procedural Templates**: `WorldgenThemes`, `QuestTemplates`, `LootTables`, `NpcTemplates`, `NameCultures`, `NameTables`
- **Schemas**: `Content/Schemas/`

## Publishing & Releases

Self-contained, partially trimmed (`TrimMode=partial`), ReadyToRun publish profiles are checked in for `linux-x64`, `win-x64`, `osx-x64`, and `osx-arm64`:

```bash
dotnet publish Engine.Server/Engine.Server.csproj -c Release /p:PublishProfile=win-x64
dotnet publish UI.TUI/UI.TUI.csproj -c Release /p:PublishProfile=win-x64
dotnet publish Tools.ModTool/Tools.ModTool.csproj -c Release /p:PublishProfile=win-x64
```

GitHub Actions workflows:
- [`.github/workflows/ci.yml`](.github/workflows/ci.yml) — Cross-platform build, content validation, tests, coverage gate, and build artifacts on `ubuntu-latest`, `windows-latest`, and `macos-latest`.
- [`.github/workflows/release.yml`](.github/workflows/release.yml) — Tagging `v*` builds all platform archives and NuGet packages and creates a **Draft** GitHub Release with `SHA256SUMS.txt`. Publishing the release pushes strong-named `ThreeDRPG.Engine.Core` and `ThreeDRPG.Engine.Protocol` packages to NuGet.org (when `NUGET_API_KEY` is configured).

## Configuration

Server configuration via `appsettings.json`, environment variables, or command line:

```json
{
  "Server": {
    "Port": 7777,
    "TickRateHz": 20,
    "MaxPlayersPerGame": 6
  },
  "Content": {
    "Path": "Content",
    "DevMode": true
  },
  "Saves": {
    "Path": "saves",
    "AutoSaveInterval": "00:05:00"
  },
  "Network": {
    "HmacEnabled": true,
    "ClientTimeout": "00:00:30"
  }
}
```

## Multiplayer

- **Solo**: Client launches a standalone local `Engine.Server` when Solo is selected.
- **Co-op**: Host launches `Engine.Server`, friends connect via LAN or Tailscale IP:port.
- Same server-authoritative protocol for all modes.

## Documentation

- [GLOSSARY.md](GLOSSARY.md) — Shared domain terminology and canonical definitions
- [docs/adr/](docs/adr/README.md) — Architecture Decision Records (ADRs 0001–0023)
- [docs/research/](docs/research/) — Research reports (e.g., SRD PDF parsing)
- [docs/release-notes-template.md](docs/release-notes-template.md) — Release notes template
- [DEPENDENCIES.md](DEPENDENCIES.md) — Full dependency & license inventory
- [CONTRIBUTING.md](CONTRIBUTING.md) — Coding standards, branching, and PR guidelines

## License

MIT License - see [LICENSE](LICENSE) file.

All dependencies are MIT-compatible. See [DEPENDENCIES.md](DEPENDENCIES.md) for full list.

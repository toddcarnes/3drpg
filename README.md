# 3DRPG

A cross-platform RPG game engine implementing the D&D 5e SRD 5.2.1 rules, with a headless server architecture supporting multiple UI clients and a mod creation tool.

## Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                      Engine.Server                          │
│  (Headless, authoritative game state, rules engine)        │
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

All clients connect to the server via **MessagePack over TCP** with HMAC-SHA256 authentication.

## Projects

| Project | Description | Tech Stack |
|---------|-------------|------------|
| `Engine.Core` | Domain models, rules engine, content definitions | .NET 8 |
| `Engine.Protocol` | MessagePack message types for network communication | .NET 8 |
| `Engine.Server` | Headless game server, TCP networking, SQLite persistence | .NET 8, Generic Host |
| `UI.TUI` | Terminal UI client (roguelike style) | Spectre.Console |
| `UI.Godot2D` | 2D Gold Box style client | Godot 4, C# |
| `Tools.ModTool` | Cross-platform mod/content editor | Avalonia 11, MVVM |
| `ContentPipeline` | Build-time JSON → MessagePack compiler | NJsonSchema, MessagePack |

## Quick Start

### Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Godot 4.2+](https://godotengine.org/download) (for UI.Godot2D)

### Build

```bash
dotnet build
```

### Run Server

```bash
dotnet run --project Engine.Server
```

### Run TUI Client

```bash
dotnet run --project UI.TUI
```

### Run Mod Tool

```bash
dotnet run --project Tools.ModTool
```

### Run Godot 2D Client

Open `UI.Godot2D` in Godot 4 and run the project.

## Content Pipeline

The content pipeline validates JSON content files against JSON schemas and compiles them to MessagePack for release builds.

```bash
# Development mode (hot reload)
dotnet run --project ContentPipeline -- --dev

# Release build (compiles to MessagePack)
dotnet run --project ContentPipeline
```

Content files live in `Content/`:
- `Content/Classes/` - Class definitions
- `Content/Species/` - Species/lineage definitions
- `Content/Spells/` - Spell definitions
- `Content/Items/` - Item definitions
- `Content/Monsters/` - Monster/NPC definitions
- `Content/Backgrounds/` - Background definitions
- `Content/Feats/` - Feat definitions
- `Content/Schemas/` - JSON Schema validation files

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

- **Solo**: Client launches local server automatically
- **Co-op**: Host runs server, friends connect via Tailscale IP:port
- Same protocol for all modes - server authoritative

## License

MIT License - see [LICENSE](LICENSE) file.

All dependencies are MIT-compatible. See [DEPENDENCIES.md](DEPENDENCIES.md) for full list.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for guidelines.

## Architecture Decisions

See [docs/adr/](docs/adr/) for Architecture Decision Records (ADRs).

## Research

See [docs/research/](docs/research/) for research reports (e.g., SRD PDF parsing).
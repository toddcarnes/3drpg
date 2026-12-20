# 3DRPG vX.Y.Z

> Release date: YYYY-MM-DD

## Highlights

- Summarize the headline gameplay, engine, content, or tooling improvements in this release.

## Downloads

Each binary archive is self-contained (no separate .NET runtime installation required), trimmed, and ReadyToRun-compiled. Verify downloads against `SHA256SUMS.txt`.

| Component | Linux (`linux-x64`) | Windows (`win-x64`) | macOS Intel (`osx-x64`) | macOS Apple Silicon (`osx-arm64`) |
|---|---|---|---|---|
| **Engine.Server** (headless server + compiled content) | `3drpg-server-X.Y.Z-linux-x64.tar.gz` | `3drpg-server-X.Y.Z-win-x64.zip` | `3drpg-server-X.Y.Z-osx-x64.tar.gz` | `3drpg-server-X.Y.Z-osx-arm64.tar.gz` |
| **UI.TUI** (terminal client) | `3drpg-tui-X.Y.Z-linux-x64.tar.gz` | `3drpg-tui-X.Y.Z-win-x64.zip` | `3drpg-tui-X.Y.Z-osx-x64.tar.gz` | `3drpg-tui-X.Y.Z-osx-arm64.tar.gz` |
| **Tools.ModTool** (Avalonia mod editor) | `3drpg-modtool-X.Y.Z-linux-x64.tar.gz` | `3drpg-modtool-X.Y.Z-win-x64.zip` | `3drpg-modtool-X.Y.Z-osx-x64.tar.gz` | `3drpg-modtool-X.Y.Z-osx-arm64.tar.gz` |

## NuGet Packages

Strong-named packages for building custom clients, servers, or mods:

- `ThreeDRPG.Engine.Core` (`X.Y.Z`)
- `ThreeDRPG.Engine.Protocol` (`X.Y.Z`)

## Breaking Changes & Migration Notes

- List any schema, save-file, or protocol version changes and how existing characters/saves migrate.

## Full Changelog

Generated automatically from merged pull requests via `.github/release.yml`.

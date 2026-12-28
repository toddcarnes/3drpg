# Command-Line Reference

This guide documents all command-line switches supported by the 3DRPG executables.

`Engine.Server` and `UI.TUI` support `-h` / `--help` to display their usage summary directly in the terminal. `ContentPipeline` and `SRDExtractor` are developer tools that use positional arguments; `Tools.ModTool` is currently a non-executable project shell with no CLI yet.

---

## `Engine.Server`

Headless authoritative RPG game server (TCP + length-prefixed MessagePack).

```bash
Engine.Server [options]
```

| Switch | Default | Description |
|--------|---------|-------------|
| `-h`, `--help` | — | Print usage help and exit. |
| `--bind <address>` | `127.0.0.1` | TCP bind address. Use `0.0.0.0` to accept LAN or Tailscale co-op connections. |
| `--port <port>` | `7777` | TCP port to listen on. Pass `0` to let the OS assign an ephemeral port. |
| `--content <path>` | Auto-detected | Path to the built-in `Content/` directory (`Base/`, `Campaigns/`, `Mods/`, `Schemas/`). When omitted, searches `Content/` next to the executable, then the current working directory, then parent directories. |
| `--data-dir <path>` | OS app-data dir | Root directory for user data (`saves/`, `packs/`, `profiles.db`). Overrides the default OS data folder (`%LocalAppData%\3drpg` on Windows, `~/Library/Application Support/3drpg` on macOS, `~/.local/share/3drpg` on Linux) and persisted `settings.json`. |
| `--saves <path>` | `<data-dir>/saves` | Directory storing per-save SQLite `.db` files. |
| `--packs <path>` | `<data-dir>/packs` | Directory storing user-imported `.3drpgpack` campaigns (`campaigns/`) and mods (`mods/`). |
| `--profiles <path>` | `<data-dir>/profiles.db` | SQLite database storing player accounts, friends, and the Character Vault. |
| `--idle-shutdown-seconds <n>` | Disabled (`0`) | Automatically shut down after `<n>` seconds with no connected clients (used when auto-started by a local client). |

### Examples

```bash
# Host a LAN / Tailscale co-op server on port 7777
Engine.Server --bind 0.0.0.0 --port 7777

# Store all saves, packs, and profiles on a secondary drive
Engine.Server --data-dir D:\Games\3drpg-data
```

---

## `UI.TUI`

Interactive Spectre.Console terminal client with selectable map renderers: Classic ASCII (default), Kenney Micro Roguelike 8x8 (CC0), 0x72 DungeonTileset II 16x16 (CC0), and DawnLike 16x16 (CC-BY 4.0).

```bash
UI.TUI [options]
```

| Switch | Default | Description |
|--------|---------|-------------|
| `-h`, `--help` | — | Print usage help and exit. |
| `--host <host>` | `127.0.0.1` | Hostname or IP address of the `Engine.Server` to connect to. |
| `--port <port>` | `7777` | TCP port of the `Engine.Server`. |
| `--no-auto-server` | Auto-start enabled | Prevent `UI.TUI` from automatically launching a local standalone `Engine.Server` when connecting to loopback and no server is listening. |
| `--server-path <path>` | `THREEDRPG_SERVER_PATH`, then co-located server | Path to an `Engine.Server` executable, `Engine.Server.dll`, or directory containing either, used for local auto-start. Precedence: `--server-path`, then the `THREEDRPG_SERVER_PATH` environment variable, then `Engine.Server(.exe)`/`Engine.Server.dll` next to the `UI.TUI` executable. `UI.TUI` never searches repository or build-output paths. |
| `--content <path>` | Server auto-detect | Built-in `Content/` directory forwarded to the auto-started local `Engine.Server`. When omitted, the server uses its own content auto-detection. |
| `--saves <path>` | Server default | Saves directory forwarded to the auto-started local `Engine.Server`. |
| `--profiles <path>` | Server default | `profiles.db` path forwarded to the auto-started local `Engine.Server`. |
| `--prototype` | Off | Launch the offline UI layout prototype harness instead of connecting to a server. |
| `--variant <name>` | `a` | Layout variant for `--prototype`. |
| `--mode <name>` | `exploration` | Preview mode (`exploration` or `combat`) for `--prototype`. |
| `--once` | Off | Render a single prototype frame and exit (used with `--prototype`). |

### Examples

Auto-start only happens when connecting to a loopback host and no server is listening, so remote/co-op clients do not need a local `Engine.Server` installation. If no local server can be located from `--server-path`, `THREEDRPG_SERVER_PATH`, or the client directory, the main menu only offers **Join Co-op Game** (LAN/Tailscale or any existing server), **Set Server Path**, and non-connection items; no local Solo/Host/Load options are shown.

```bash
# Play locally (auto-starts a co-located Engine.Server next to UI.TUI if needed)
UI.TUI

# Play locally with Engine.Server installed elsewhere
UI.TUI --server-path D:\Games\3drpg\server\Engine.Server.exe

# Or configure the server location once for the environment
$env:THREEDRPG_SERVER_PATH = "D:\Games\3drpg\server\Engine.Server.exe"
UI.TUI

# Join a friend's co-op server (client-only install; no local server needed)
UI.TUI --host 100.64.0.12 --port 7777 --no-auto-server
```

---

## `ContentPipeline`

Validates built-in Content Packs (`pack.json` + JSON schemas + cross-references + domain rules) and compiles MessagePack & `.3drpgpack` archives for release builds.

```bash
dotnet run --project ContentPipeline -- [contentRoot] [outputDir] [--dev]
```

| Argument / Switch | Default | Description |
|-------------------|---------|-------------|
| `contentRoot` (arg 0) | `Content` | Path to the `Content/` directory containing `Schemas/`, `Base/`, `Campaigns/`, and `Mods/`. |
| `outputDir` (arg 1) | `<contentRoot>/Compiled` | Output directory for compiled `.msgpack` tables and `.3drpgpack` archives. |
| `--dev` | Off | Validation-only mode; skips MessagePack compilation and `.3drpgpack` packaging. It still runs manifest/schema validation, Base/Campaign composition, and cross-reference/domain checks; it does not watch or hot-reload a running server. Positional arguments must come before `--dev`. |

For authoring workflows, schema references, and examples, see the [Modding & Content Authoring Guide](modding-guide.md).

---

## `SRDExtractor`

Developer tool that parses `docs/reference/SRD_CC_v5.2.1.pdf` into structured JSON under `Content/Base/` (or the specified output root).

```bash
dotnet run --project SRDExtractor -- [extractType] [outputDir]
```

| Argument | Default | Description |
|----------|---------|-------------|
| `extractType` (arg 0) | `all` | Extraction target: `all`, `classes`, `spells`, `monsters`, `species`, `items`, `backgrounds`, `feats`, or `core`. Debug modes `debug`, `debugfull`, and `debugwords` take page/filter arguments instead. |
| `outputDir` (arg 1) | `Content/Base` | Output root for extracted content directories (for example `Content/Base/Classes/`). Not used by debug modes. |

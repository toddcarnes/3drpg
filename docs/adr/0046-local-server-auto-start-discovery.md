# 0046: Local Server Auto-Start Discovery

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issue:** #173 (part of #16); release packaging layout deferred to #174

## Context

`UI.TUI` can launch a detached loopback `Engine.Server` when no server is listening. The original implementation walked up from the current directory for `RPGEngine.slnx`, then checked `Engine.Server/bin/Release/net8.0` and `bin/Debug/net8.0`, and always forwarded `<repoRoot>/Content` via `--content`.

That couples the client binary to a development checkout, breaks portable/release layouts, and is irrelevant to players who only need a client to join a remote co-op server (for example a Tailscale address). Hardcoded client-side server locations also conflict with ADR 0039's independent engine/TUI release streams.

## Decision

- Local server discovery precedence is limited to:
  1. an explicit `--server-path <path>` pointing at an `Engine.Server` executable, `Engine.Server.dll`, or a directory containing either;
  2. the `THREEDRPG_SERVER_PATH` environment variable with the same path forms (server setup/installers can configure this so clients find the installation without a CLI flag); or
  3. a co-located `Engine.Server(.exe)` (preferred) or `Engine.Server.dll` next to the `UI.TUI` executable.
- The client does not consult `RPGEngine.slnx`, repository layout, current working directory, or `bin/Release|Debug` build-output paths.
- If no local server can be located and the client is not yet connected, the main menu offers only **Join Co-op Game** (LAN, Tailscale, or an existing server), **Set Server Path** (accepts a path for the current session), and non-connection items (Help/Settings/Quit). Local Continue/Play Solo/Load/Host/Campaigns options are hidden until either a local server is found or the client connects to a server. `--no-auto-server` disables local server path entry and local options, leaving remote join.
- When launching via `Engine.Server.dll`, the client invokes `dotnet <dll>`. In both launch forms the server's working directory is the directory containing the server binary/dll, so `Engine.Server` performs its own content auto-detection and storage defaults.
- The client forwards only explicit `--content`, `--saves`, and `--profiles` overrides to the auto-started server. Relative paths are resolved by the client before forwarding.
- Auto-start remains limited to loopback connection failures. Remote co-op connections never attempt to locate or start a local server, and `--no-auto-server` disables auto-start explicitly.
- Missing-server errors name the directory searched and point to `--server-path`, starting `Engine.Server` manually, or connecting to a remote server with `--host`/`--port`/`--no-auto-server`.
- How release artifacts bundle or separate the client, server, and compiled content (and whether a bundled server sits alongside the client or in a subdirectory) is explicitly out of scope here and tracked by the `wayfinder:grilling` ticket #174.

## Alternatives Considered

- **Keep repo-root and `bin/Release` discovery as a development fallback:** rejected; it hides deployment mistakes, leaks checkout assumptions into shipped clients, and makes session behavior depend on the player's filesystem.
- **Require `--server-path` even for solo play:** rejected for usability; a co-located server next to the client is the natural default for bundled/portable installs, while explicit path covers custom setups.
- **Always forward a client-computed `--content` path:** rejected; it duplicates server auto-detection and breaks when the server has its own shipped `Content/` directory.

## Consequences

- **Positive:** clients are relocatable and can be distributed to remote co-op players without a server; custom setups use an explicit path; the server owns its content/data discovery; failures explain all supported options.
- **Trade-offs / Risks:** developers running `dotnet run --project UI.TUI` must also build `Engine.Server` and start it manually or pass `--server-path` (or set `THREEDRPG_SERVER_PATH`) to the built server, because the client no longer finds `Engine.Server/bin/...` implicitly. Menu-supplied server paths are session-only; persistent setup uses the environment variable or co-location. Release packaging must eventually co-locate or bundle the server for solo auto-start, tracked by #174.
- **Tests / Verification:** integration tests cover co-located executable and dll discovery, explicit path/directory override, environment-variable precedence, forwarded explicit overrides, main-menu gating for remote-only clients and local-server availability, and actionable missing-server errors; CLI docs and README describe the resolution order.

# 0001: Engine as Headless Server with Client Connections

## Status
Accepted

## Context
We need to support:
- Solo play (single player)
- Co-op multiplayer over Tailscale/internet
- Multiple UI clients (TUI, 2D Godot, future 3D)
- Mod tool that can inspect/edit game state

Key constraints:
- Cross-platform (Windows/macOS/Linux)
- MIT license compatible
- Single developer, hobby timeline
- Must be extensible for 3D client later

Alternatives considered:
1. **Engine as library** - UIs link directly to engine DLL
2. **Engine as server (chosen)** - Headless process, UIs connect via TCP
3. **Hybrid** - Library for solo, server for multiplayer
4. **ECS-only** - Data-oriented core, UIs as views (Bevy/Flecs style)

## Decision
**Engine runs as a headless server process**. All UIs (TUI, Godot 2D, future 3D, Mod Tool) connect as clients via TCP using MessagePack serialization.

- Solo play: UI launches local server process automatically (`localhost:port`)
- Co-op: Host runs server, friends connect via Tailscale IP
- Same protocol, same authority model for all modes
- Mod Tool connects as a special admin client

## Consequences

### Positive
- **Native multiplayer**: No retrofit needed; solo is just "multiplayer with 1 player"
- **Clean API boundary**: Protocol defines exact contract; engine internals can change
- **Language agnostic**: Future UIs could be in other languages (Rust, TypeScript, etc.)
- **Debuggable**: Can inspect/proxy network traffic; replay games from message logs
- **Process isolation**: Engine crash doesn't kill UI; UI crash doesn't kill game state
- **Mod Tool integration**: Connects as admin client, can inspect live game state

### Negative
- **Latency**: Even localhost adds ~0.1ms; Tailscale adds 20-100ms
- **Complexity**: Need connection management, reconnection, state sync, prediction
- **Deployment**: Must distribute/start server executable alongside UI
- **Testing**: Need integration tests with real server process

### Neutral
- Requires client-side prediction for real-time feel (Godot 2D)
- Turn-based TUI unaffected by latency
- Protocol versioning needed for future compatibility
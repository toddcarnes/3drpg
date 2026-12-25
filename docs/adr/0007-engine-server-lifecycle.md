# 0007: Engine.Server Lifecycle & Game Loop

## Status
Accepted (see 2026-12-25 Addendum for implemented lifecycle)

## Context
The headless game server needs to:
- Host multiple concurrent game sessions
- Accept TCP connections from TUI, Godot 2D, Mod Tool clients
- Run authoritative game simulation at fixed timestep (20Hz)
- Handle player connections, disconnections, reconnections
- Persist game state to SQLite (auto-save + manual save)
- Shutdown gracefully on SIGTERM/Ctrl+C

## Decision

### Configuration
```csharp
// appsettings.json + env vars + CLI
public sealed class ServerOptions
{
    public int Port { get; init; } = 7777;
    public int TickRateHz { get; init; } = 20;
    public int MaxPlayersPerGame { get; init; } = 6;
    public string ContentPath { get; init; } = "Content";
    public bool DevMode { get; init; } = false; // hot reload JSON
    public string SavesPath { get; init; } = "saves";
    public TimeSpan AutoSaveInterval { get; init; } = TimeSpan.FromMinutes(5);
    public bool HmacEnabled { get; init; } = true;
    public TimeSpan ClientTimeout { get; init; } = TimeSpan.FromSeconds(30);
}
```
Loaded via `IOptions<ServerOptions>` with validation.

### Hosting Model
- **Generic Host** (`Microsoft.Extensions.Hosting`) with `IHostedService`
- `BackgroundService` derived `GameServer` runs the main loop
- DI for: `IContentLoader`, `ISaveManager`, `INetworkServer`, `ILogger`

### Game Session Management
```csharp
public sealed class GameSession
{
    public Guid GameId { get; }
    public GameState State { get; private set; }
    public CombatState? Combat { get; private set; }
    public Player[] Players { get; } // fixed size [MaxPlayers]
    public DateTime CreatedAt { get; }
    public DateTime LastActivity { get; private set; }
    public bool IsDirty { get; private set; } // needs save
}
```
- `Dictionary<Guid, GameSession>` in memory (multiple games per process)
- Created via `CreateGame(config)`, joined via `JoinGame(gameId, player)`
- Persisted to SQLite via `ISaveManager` (auto-save + manual)

### Main Loop (Dual-Phase, 20Hz)
```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1000 / TickRateHz));
    
    while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
    {
        // Phase 1: Network I/O (async, non-blocking)
        await ProcessNetworkMessagesAsync(stoppingToken);
        
        // Phase 2: Simulation (sync, deterministic)
        TickSimulation();
        
        // Auto-save check
        CheckAutoSave();
    }
    
    // Graceful shutdown
    await ShutdownAsync();
}
```

**Phase 1 - ProcessNetworkMessagesAsync:**
- Accept new connections (`Socket.AcceptAsync`)
- For each connection: read length-prefixed MessagePack frames via `PipeReader`
- Deserialize to `IMessage`, route to session: `session.HandleMessage(playerId, message)`
- Handle disconnects: mark player disconnected, freeze character, skip turns
- HMAC verification on state messages

**Phase 2 - TickSimulation:**
- For each active session with `CombatState`:
  - Advance initiative order
  - Decrement condition durations, concentration timers
  - Process end-of-turn effects (regeneration, ongoing damage)
  - Check win/loss conditions
- Update `LastActivity` for dirty tracking

### Networking: Pipelines + Socket
- `Socket` for `AcceptAsync` / `SendAsync` / `ReceiveAsync`
- Per-connection `PipeReader`/`PipeWriter` for framing
- **Length-prefixed framing**: `[4-byte BE length][MessagePack bytes]`
- `MessagePackSerializer.DeserializeAsync<T>(stream)` for async deserialization
- Backpressure via `PipeReader.AdvanceTo` / `PipeWriter.FlushAsync`

### Player Connection Lifecycle
1. **Connect** -> `ClientHello` -> `ServerHello` (with HMAC secret if new game)
2. **Auth/Join** -> `CreateGame`/`JoinGame` -> `GameJoined` (with `FullSnapshot`)
3. **Play** -> Client sends `PlayerAction` -> Server validates via rules engine -> `DeltaUpdate` + `ServerEvent`s
4. **Disconnect** (intentional or timeout):
   - Mark player disconnected
   - Freeze character in place (skip initiative turns)
   - Auto-save game
   - On reconnect: send `FullSnapshot` (or delta if small gap)
5. **Host quit** -> Graceful shutdown (see below)

### Graceful Shutdown
- `IHostApplicationLifetime.ApplicationStopping` triggers
- Stop accepting new connections
- Finish current tick
- For each dirty session: `await SaveManager.SaveAsync(session)`
- Send `GameOver(GameOverReason.HostQuit)` to all connected clients
- Close all sockets
- Dispose resources

### Auto-Save Triggers
- Interval (configurable, default 5 min)
- Scene transition
- Long rest
- Level up
- Player disconnect
- Manual save request

### Reconnection
- Client sends `ClientHello` with `AuthToken` (from `ServerHello`)
- Server validates token, finds session
- If tick gap < threshold: send missed `DeltaUpdate`s
- Else: send `FullSnapshot`
- Resume player in initiative order

## Consequences

### Positive
- Standard .NET hosting (DI, config, logging, lifecycle)
- Deterministic fixed-timestep simulation
- Clean async network I/O with Pipelines
- Multiple games per process (resource efficient)
- Graceful shutdown preserves all progress
- Reconnection support for flaky connections

### Negative
- Single-threaded simulation (but 20Hz is lightweight)
- In-memory sessions = not horizontally scalable (fine for hobby)
- Custom TCP framing (but simple)

### Neutral
- `PeriodicTimer` requires .NET 6+ (we're on 8)
- MessagePack async deserialization added in 2.0+
- SQLite saves are synchronous (could be async with `Microsoft.Data.Sqlite` async API)

## Addendum (2026-12-25 — Implemented Server Lifecycle Reconciliation)

The hosting/config/tick-loop sketch above was not implemented as written. Actual `Engine.Server` structure:

- **Startup/config**: `Engine.Server/Program.cs` parses CLI switches into `ServerOptions` (bind address, port, content path, data dir, saves/packs/profiles paths, idle-shutdown timeout); there is no `appsettings.json`/environment binding, Generic Host, `IOptions<ServerOptions>`, DI container, or `BackgroundService`. Content is loaded with `JsonContentLoader` and passed to `GameServerRuntime`.
- **Networking/loop**: `TcpGameServer` runs a `TcpListener` accept loop; each connection is handled by an asynchronous per-client loop reading length-prefixed frames, dispatching one typed request through `GameServerRuntime.HandleAsync`, sending the packed response, and broadcasting state mutations/push events to other clients. There is no fixed 20Hz `PeriodicTimer` simulation tick; gameplay advances on requests and shared-time actions. An idle monitor polls for lobby grace expiry, presence refresh, and optional idle shutdown.
- **Persistence/shutdown**: `SaveManager` and `AutosaveCoordinator` handle saves and autosaves; `Program.cs` stops the server on Ctrl+C, and `TcpGameServer.StopAsync` closes connections and shuts down sessions.
- **Auth/reconnection**: profile authentication and reconnect flows use typed protocol DTOs (`AuthenticateProfileRequest`, lobby/session reconnect), not `ClientHello`/`ServerHello`, `AuthToken` handshakes, or HMAC verification.
# 0006: Network Protocol Schema (MessagePack/TCP)

## Status
Accepted (partially superseded by the 2026-12-25 Addendum)

## Context
Engine (server) ↔ UI (clients) communication for:
- Solo play (localhost)
- Co-op multiplayer (Tailscale)
- Multiple client types: TUI, Godot 2D, Mod Tool (admin)
- Anti-cheat: server authoritative, HMAC-signed state

## Decision

### Transport
- **Raw TCP** with **length-prefixed framing**: `[4-byte big-endian length][MessagePack bytes]`
- No WebSocket, no HTTP - direct TCP for minimal latency
- Port configurable (default 7777)

### Serialization
- **MessagePack** (MIT-compatible, no code gen, graceful evolution)
- Only add optional fields; never remove/rename
- Unknown fields ignored by deserializer

### Versioning
- Protocol version in `ClientHello` / `ServerHello`
- Major mismatch = disconnect with "please update"
- No per-message versioning

### Security
- **Per-session HMAC-SHA256** on all state messages (`FullSnapshot`, `DeltaUpdate`)
- Server generates 32-byte secret on game creation
- Secret sent in `ServerHello` (protected by Tailscale/TLS)
- Signed data: `HMAC(tick + timestamp + payload, secret)`
- Failed verification = log + disconnect

### Client Types (in Hello)
- `Player` - TUI, Godot2D (standard permissions)
- `ModTool` - Admin permissions (requires admin token)

### Message Categories

#### 1. Connection/Auth
```csharp
[MessagePackObject]
public record ClientHello(int ProtocolVersion, ClientType ClientType, string? AuthToken);

[MessagePackObject]
public record ServerHello(int ProtocolVersion, Guid ServerId, Guid PlayerId, Guid? GameId, byte[]? HmacSecret, GameState? InitialState);

[MessagePackObject]
public record CreateGame(GameConfig Config);
[MessagePackObject]
public record JoinGame(Guid GameId);
[MessagePackObject]
public record GameJoined(Guid GameId, GameState State);
[MessagePackObject]
public record Error(string Code, string Message);

public enum ClientType { Player, ModTool }
```

#### 2. Game State Sync (Server → Client)
```csharp
[MessagePackObject]
public record FullSnapshot(uint Tick, GameState State, long Timestamp, byte[] Hmac);

[MessagePackObject]
public record DeltaUpdate(uint Tick, EntityChange[] Changes, long Timestamp, byte[] Hmac);

[MessagePackObject]
public abstract record EntityChange;
[MessagePackObject]
public record EntitySpawned(EntityState Entity) : EntityChange;
[MessagePackObject]
public record EntityUpdated(Guid EntityId, ComponentChange[] Changes) : EntityChange;
[MessagePackObject]
public record EntityDespawned(Guid EntityId) : EntityChange;

[MessagePackObject]
public abstract record ComponentChange;
[MessagePackObject]
public record PositionChanged(Vector3 Position) : ComponentChange;
[MessagePackObject]
public record HPChanged(int Current, int Max) : ComponentChange;
[MessagePackObject]
public record ConditionsChanged(Condition[] Conditions) : ComponentChange;
[MessagePackObject]
public record InitiativeChanged(int Initiative, int TurnIndex) : ComponentChange;
[MessagePackObject]
public record SpellcastingChanged(SpellcastingState State) : ComponentChange;
// ... other component types
```

#### 3. Player Actions (Client → Server)
```csharp
[MessagePackObject]
public abstract record PlayerAction(Guid ActionId); // for acknowledgment

[MessagePackObject]
public record AttackAction(Guid ActionId, Guid AttackerId, Guid TargetId, bool IsSpellAttack, Guid? WeaponId) : PlayerAction;
[MessagePackObject]
public record CastSpellAction(Guid ActionId, Guid CasterId, Guid SpellId, int SlotLevel, Targeting Targeting) : PlayerAction;
[MessagePackObject]
public record MoveAction(Guid ActionId, Guid ActorId, Vector3 Destination) : PlayerAction;
[MessagePackObject]
public record UseItemAction(Guid ActionId, Guid ActorId, Guid ItemId, Targeting? Targeting) : PlayerAction;
[MessagePackObject]
public record EndTurnAction(Guid ActionId, Guid ActorId) : PlayerAction;
[MessagePackObject]
public record ReactionAction(Guid ActionId, Guid ActorId, Guid ReactionId, Targeting Targeting) : PlayerAction;
[MessagePackObject]
public record PrepareSpellsAction(Guid ActionId, Guid CasterId, Guid[] SpellIds) : PlayerAction;
[MessagePackObject]
public record LevelUpAction(Guid ActionId, Guid CharacterId, LevelUpChoices Choices) : PlayerAction;
[MessagePackObject]
public record RestAction(Guid ActionId, Guid PartyId, RestType Type) : PlayerAction;
[MessagePackObject]
public record ChatAction(Guid ActionId, string Channel, string Text) : PlayerAction;

public enum RestType { Short, Long }
```

#### 4. Server Events (Server → Client) - Transient UI Notifications
```csharp
[MessagePackObject]
public abstract record ServerEvent;

[MessagePackObject]
public record CombatLogEntry(string Text, LogSeverity Severity, Guid? ActorId) : ServerEvent;
[MessagePackObject]
public record DamageNumber(Guid TargetId, int Amount, DamageType Type, bool Critical) : ServerEvent;
[MessagePackObject]
public record ConditionApplied(Guid TargetId, Condition Condition, int DurationRounds) : ServerEvent;
[MessagePackObject]
public record ConditionRemoved(Guid TargetId, Condition Condition) : ServerEvent;
[MessagePackObject]
public record SpellEffectVisual(EffectType Type, Vector3 Origin, Guid[] TargetIds, EffectVisualData Data) : ServerEvent;
[MessagePackObject]
public record LevelUpAvailable(Guid CharacterId) : ServerEvent;
[MessagePackObject]
public record QuestUpdate(Guid QuestId, int Progress, string Description) : ServerEvent;
[MessagePackObject]
public record ChatMessage(Guid SenderId, string SenderName, string Channel, string Text) : ServerEvent;
[MessagePackObject]
public record GameOver(GameOverReason Reason, string Message) : ServerEvent;
[MessagePackObject]
public record PlayerJoined(PlayerInfo Player) : ServerEvent;
[MessagePackObject]
public record PlayerLeft(Guid PlayerId) : ServerEvent;

public enum LogSeverity { Info, Combat, Damage, Heal, Condition, Critical }
public enum GameOverReason { TPK, Victory, Quit, Disconnect }
```

#### 5. Mod Tool Admin (ModTool → Server) - Requires Admin Token
```csharp
[MessagePackObject]
public abstract record AdminAction;

[MessagePackObject]
public record GetFullState : AdminAction;
[MessagePackObject]
public record SetEntityProperty(Guid EntityId, string PropertyPath, object Value) : AdminAction;
[MessagePackObject]
public record SpawnEntity(string TemplateId, Vector3 Position) : AdminAction;
[MessagePackObject]
public record DespawnEntity(Guid EntityId) : AdminAction;
[MessagePackObject]
public record TeleportParty(Vector3 Position) : AdminAction;
[MessagePackObject]
public record ReloadContent : AdminAction;
[MessagePackObject]
public record SetGameTime(TimeSpan TimeOfDay) : AdminAction;
[MessagePackObject]
public record ToggleGodMode(Guid PlayerId, bool Enabled) : AdminAction;
```

### State Synchronization Strategy
- **On join/reconnect**: `FullSnapshot` (entire `GameState`)
- **Per server tick (20Hz)**: `DeltaUpdate` with only changed components
- **Entity changes**: Spawned / Updated (component-level) / Despawned
- **Reconnection**: Client sends last known tick; server sends `FullSnapshot` if gap > threshold, else missed deltas

### Anti-Cheat Model
- **Server authoritative**: Clients send `PlayerAction` (intent); server validates via rules engine
- **Validation**: Turn order, action economy, range, spell slots, line of sight, cooldowns
- **HMAC**: All state messages signed; clients verify
- **No trust**: Client prediction allowed for movement (Godot), but server reconciles

## Consequences

### Positive
- Clean separation: connection, state, actions, events, admin
- Component-level deltas = low bandwidth
- MessagePack = compact, fast, version-tolerant
- HMAC = tamper detection without TLS overhead
- Mod tool as admin client = real-time world editing

### Negative
- Custom TCP framing (but simple)
- Delta compression logic needed on server
- HMAC adds per-message CPU (negligible for SHA256)
- Reconnection logic complexity

### Neutral
- 20Hz tick rate configurable
- `ActionId` for client-side prediction reconciliation
- `ClientType` enables future client-specific features

## Addendum (2026-12-25 — Implemented Protocol Reconciliation)

The concrete message types and security/tick-sync sketch above were design-time proposals and are not the implemented protocol. The implemented wire protocol is:

- **Framing**: unchanged — `[4-byte big-endian length][MessagePack bytes]` via `MessageFraming` in `Engine.Protocol/ProtocolTransport.cs`.
- **Envelope**: every payload is a `WireMessage { RequestId, Type, Payload }` packed/unpacked by `ProtocolPacketCodec`; `Type` is the protocol DTO full name and `Payload` is the MessagePack-serialized typed DTO.
- **Interaction model**: typed request/response DTOs (for example `GetGameSnapshotRequest`/`GameSnapshotResponse`, `GameActionResponse`, `CombatAttackRequest`, `GameChatRequest`) plus server-pushed event DTOs (`LobbyStateUpdatedEvent`, `GameChatMessageEvent`, `AutoSaveCompletedEvent`, and others). There are no `ClientHello`/`ServerHello`, `PlayerAction`, `FullSnapshot`, `DeltaUpdate`, `EntityChange`, or admin-action message types, and no per-tick delta stream.
- **Versioning**: no protocol-version handshake or per-message version field; compatibility relies on keyed MessagePack DTOs and coordinated client/server changes during pre-release development. (Superseded by the 2026-12-26 Protocol Version Handshake Design addendum.)
- **Authentication/security**: profile creation/authentication uses `CreateProfileRequest`/`AuthenticateProfileRequest` with username/password (PBKDF2-SHA256 password hashes stored server-side); there is no per-session HMAC secret or signed state envelope. Requests carry `PlayerId` and `TcpGameServer` binds connection identity from request/response fields.
- **Downstream references**: protocol wording in ADRs 0009–0021 that references signed `FullSnapshot`/`DeltaUpdate`, `PlayerAction`, `ServerEvent`, or `ActionId` correlation describes the original design vocabulary; where implemented, those concepts map to typed request/response DTOs and push events in the envelope above.

## Addendum (2026-12-25 — Client Protocol Guide)

- [docs/protocol-guide.md](../protocol-guide.md) is the canonical, language-agnostic client contract for the implemented protocol (issue #66); it is self-contained and does not require `Engine.Core` types or libraries. This ADR addendum and the guide stay authoritative over the earlier design sketches above.
- **Wire details for independent clients**: `WireMessage` is a 3-element MessagePack array `[RequestId, Type, Payload]` where `RequestId` is a canonical 36-character hyphenated GUID string, `Type` is the full protocol DTO name (`Engine.Protocol.*`; short names are also accepted inbound), and `Payload` is a nested MessagePack binary blob. DTOs are positional MessagePack arrays indexed by `[Key(n)]` with all declared keys serialized (nulls as `nil`), not maps keyed by property name. Protocol enums and enum-like `int` fields use integer values; timestamps are .NET UTC ticks; explicit reference/short-name/array-key tables live in the guide (Sections 2, 19, 20).
- **Correlation and push behavior**: responses echo the caller's non-empty `RequestId`; unsolicited server pushes use `Guid.Empty`. Per-observer tailored snapshots push to peers only for successful `GameActionResponse`/`GameCharacterManagementResponse` mutations plus selected session/lobby/chat/autosave/system-notice events; other mutation responses return refreshed state only to the requester, so clients needing co-op parity should refresh via `GetGameSnapshotRequest` (guide Sections 8 and 21.6).
- **Defined/unwired and trust caveats**: `GetVaultCharacterRequest`, `SyncVaultCharacterRequest`, and `VaultCharacterSyncedEvent` are defined in `Engine.Protocol` but not wired into runtime dispatch; `CreateProfileRequest`/`AuthenticateProfileRequest` verify credentials but issue no session token, and server identity binding continues to trust asserted `PlayerId` fields (no TLS/HMAC). This preserves the trusted-local/LAN/Tailscale security model documented above; third-party clients must assume client/server builds are coordinated pre-release and must not expose the raw server to untrusted networks.

## Addendum (2026-12-26 — Latency Compensation Ruled Out & Documentation Split)

Decisions from [#98 Client Performance & Documentation Scope](https://github.com/toddcarnes/3drpg/issues/98):

- **Latency compensation is out of scope for 1.0**: client-side prediction/reconciliation for movement and combat latency compensation are not part of the protocol or client contract. The implemented model is server-authoritative, turn-oriented, and discrete-step (typed request/response plus pushes, no real-time simulation tick or delta stream), so gameplay state must not be simulated ahead of server confirmation. Clients may locally interpolate/tween presentation of server-confirmed positions/steps and camera/audio; that presentation interpolation is never authoritative, and snapshots remain the source of truth.
- **Protocol guide stays protocol-only**: [#66](https://github.com/toddcarnes/3drpg/issues/66) owns `docs/protocol-guide.md` as the wire/client contract. Documentation beyond it is split into separate tasks on the main map: the [#99 Modding & Content Authoring Guide](https://github.com/toddcarnes/3drpg/issues/99) is implemented at [docs/modding-guide.md](../modding-guide.md) (content-pack/JSON authoring, validation, compilation, procedural generator packs, world export, and Mod Tool workflow status), the [#100 Engine API Reference](https://github.com/toddcarnes/3drpg/issues/100) is implemented at [docs/api/README.md](../api/README.md) (XML docs + generated C# API reference for `Engine.Core`/`Engine.Protocol`/`Engine.Server`), and the [#101 Protocol Guide Drift Verification Script & CI Step](https://github.com/toddcarnes/3drpg/issues/101) is implemented by `scripts/verify-protocol-docs.ps1` (committed cross-platform verification script covering DTO catalog, wire enums, request/response matrix, and Markdown structure, run in CI alongside the manual narrative checklist in guide Section 22.2).

## Addendum (2026-12-26 — Protocol Version Handshake Design)

Approved design from [#102 Protocol Version Handshake](https://github.com/toddcarnes/3drpg/issues/102), implemented by [#103 Implement Protocol Version Handshake](https://github.com/toddcarnes/3drpg/issues/103). This addendum defines the handshake contract that supersedes the "no handshake/no protocol version" model above.

### Bootstrap wire format

- **Framing is unchanged**: `[4-byte big-endian length][payload]`. The first exchange only uses a permanently frozen, minimal **string-keyed MessagePack map** outside the normal `WireMessage`/`[MessagePackObject]` DTO catalog, so mismatched peers can still parse the handshake or rejection.
- Required core keys on every handshake frame: `magic` (string `"3drpg.handshake"`), `bootstrap` (integer `1`), `kind` (string: `"hello"`, `"welcome"`, or `"rejected"`).
- **Client first frame (`hello`)**: `protocolRevision` (integer), `schemaFingerprint` (string), `clientKind` (string token, e.g., `tui`, `godot2d`, `godot3d`, `modtool`, `thirdparty`), `clientName` (string), `clientVersion` (string), optional `capabilities` (map keyed by capability token).
- **Server accepted reply (`welcome`)**: `protocolRevision`, `schemaFingerprint`, `serverVersion`, optional `capabilities` map and `limits` map (for example `maxFrameBytes`).
- **Server rejection (`rejected`)**: `code`, `message`, `serverVersion`, expected and received `protocolRevision`/`schemaFingerprint` values where applicable.
- Unknown top-level keys and unknown capability tokens are ignored; required keys must be present with exact types. There is no `RequestId` in the bootstrap: one `hello`, one reply, then either normal `WireMessage` traffic or connection close.
- The handshake codec is hand-written/frozen (not generated from the evolving DTO catalog). Handshake frames are capped at 64 KiB; malformed, truncated, oversized, or timed-out first frames are rejected/closed per the state machine below. `schemaFingerprint` is lowercase hex (SHA-256 of the deterministic canonical protocol schema manifest).

### Version identifier and bump policy

- **`ProtocolRevision`**: monotonic integer starting at 1. Bump on any change to framing/envelope, frozen handshake semantics, public `[MessagePackObject]` DTO types/keys/field types/defaults, wire enum integer values or meanings, request/response/push/error semantics, or client-visible state behavior. Do not bump for server-internal changes, tests, docs, content data, or app/build version changes.
- **`SchemaFingerprint`**: deterministic fingerprint generated automatically from `Engine.Protocol` DTO key/type metadata and wire enum integer values (including enums sent as int fields), so accidental unreserved wire-layout drift is rejected by handshake comparison rather than surfacing as decode/runtime errors. Behavior-only contract changes still require manual revision bump and review.
- **Application/build versions** (`clientVersion`, `serverVersion`) are diagnostic only and separate from `ProtocolRevision`/`SchemaFingerprint`, save `SchemaVersion`, content-pack `Version`/`MinEngineVersion`, and generator versions.
- `#101` verification is extended to check the committed revision/fingerprint against the generator and to account for frozen bootstrap schema rules/catalog exclusions. Implemented by `scripts/verify-protocol-docs.ps1` and the CI `Verify protocol documentation` step (2026-12-26).

### Compatibility and negotiation policy

- **Pre-1.0 rule: strict exact match on both `ProtocolRevision` and `SchemaFingerprint`.** No revision ranges, multi-version dispatch, or backward-compatibility shims are implemented now.
- **Mismatch**: server sends frozen `rejected` with machine-readable code (`protocol_revision_mismatch`, `protocol_schema_mismatch`, plus handshake-specific `handshake_required`/`malformed_handshake`/`handshake_too_large`/`handshake_timeout`), expected vs received revision/fingerprint values, `serverVersion`, and a human-readable “update client and server together” message, then closes. Clients talking to a pre-handshake server surface an actionable “server may not support the handshake/older server” error rather than raw decode failure where detectable.
- The handshake shape reserves capability/revision extension space so a future post-1.0 policy (revision ranges, capability negotiation) can be added without redesigning the bootstrap; this is a policy change, not speculative multi-version support now.

### Future-proof extensibility

- Handshake v1 evolves additively: unknown top-level keys and unknown capability tokens are ignored, and required core fields never change meaning. Optional capabilities use lowercase namespaced tokens and are advertised independently by both peers; absent means unsupported, and both sides must advertise support before using an optional behavior. Capabilities never substitute for breaking changes — incompatible wire/contract changes always bump `ProtocolRevision` (and therefore fail strict matching pre-1.0).
- If the bootstrap core itself ever needs an incompatible change, increment `bootstrap` (v2). v2 peers keep v1 parsing for the initial check/rejection path so v1 peers can still receive a frozen v1 rejection; v1 peers receiving an unknown bootstrap version reject it with a frozen v1 rejection.
- Post-1.0 revision-range/multi-version policy can be decided explicitly later using these fields without altering the v1 core.

### Connection state machine and integration

- **Strict first-frame gate**: the server reads only the frozen handshake first frame before accepting traffic, enforced within a configurable timeout (default 10 s). Before `welcome`, any normal `WireMessage`, malformed/truncated/oversized handshake frame, or timeout receives a frozen rejection where possible and the connection closes. After `welcome`, the connection switches to normal `WireMessage` handling unchanged. One handshake attempt per TCP connection; clients reconnect to retry.
- Handshake is transport-layer only and runs before profile authentication; it does not authenticate, bind `PlayerId`, or change lobby/game authorization. Every new TCP connection, including reconnect and local/solo launch, re-handshakes. Concurrent connections handshake independently.
- `GameServerClient.ConnectAsync`/`TuiApplication` perform the handshake transparently before returning and surface structured rejection info in a typed error; `TestClient` and integration helpers follow the same path. Handshake timeout/limits are configurable through server options for tests.

### Security/trust boundary and diagnostics

- A successful handshake means only that both peers speak a compatible protocol revision; it is **not** authentication, encryption, or TLS and does not change the trusted localhost/LAN/Tailscale security model or asserted-`PlayerId` behavior.
- Client metadata is bounded and sanitized (strict max string lengths, no control characters); server logs accepted/rejected handshakes (revision/fingerprint, versions, client kind, rejection code, remote endpoint) without treating client-supplied strings as trusted display/security data. Server exposes only protocol revision/fingerprint, server version, limits, and optional capabilities — no secrets or unnecessary host internals. Handshake strings are never used unescaped in shell/SQL/markup contexts.

### Implementation and documentation follow-up

- One atomic `wayfinder:task` on `#1` covers the frozen codec and version/fingerprint generator in `Engine.Protocol`, server gate/timeouts/rejections/logging in `Engine.Server`, TUI/`TestClient`/reconnect integration, unit/integration/TUI tests, and protocol guide/ADR/GLOSSARY updates.
- `#101` is extended with handshake verification requirements. `docs/protocol-guide.md` documents the implemented handshake (Section 2.2, error codes in Section 17.4, client guidance in Sections 21–22).

### Implementation notes (2026-12-26, #103)

- **Source**: `Engine.Protocol/ProtocolHandshake.cs` (`HandshakeProtocol`, `HandshakeErrorCodes`, `HandshakeCodec`, `HandshakeHello`/`HandshakeWelcome`/`HandshakeRejected`, `HandshakeDecodeResult`, `ProtocolHandshakeException`, `ProtocolAppVersion`), `Engine.Protocol/ProtocolSchema.cs` (`ProtocolVersion.Revision = 8`, `ProtocolSchema` manifest/fingerprint), `Engine.Protocol/ProtocolWireEnums.cs`, `Engine.Server/TcpGameServer.cs` (`TryPerformHandshakeAsync`/rejection/logging), `Engine.Server/GameServerRuntime.cs` (`ServerOptions`), `UI.TUI/GameServerClient.cs`, `UI.TUI/TuiRecovery.cs`, `UI.TUI/Program.cs`. Handshake message classes are plain classes (not `[MessagePackObject]`) so they stay outside the DTO registry/catalog/fingerprint.
- **Concrete wire types**: `capabilities` is a string→string map (bounded lowercase token keys, bounded control-free string values; max 32 entries); `limits` is a string→int64 map (bounded identifier keys, max 32 entries; reference server advertises `maxFrameBytes = ServerOptions.MaxFrameBytes`, default 68 MiB). Rejection keys are `code`, `message`, `serverVersion`, `expectedProtocolRevision`, `receivedProtocolRevision`, `expectedSchemaFingerprint`, `receivedSchemaFingerprint` (expected/received keys written with `nil` where unknown and accepted missing/nil by readers). Metadata bounds: client kind ≤32, client name ≤80, client/server version ≤64, rejection message ≤512, capability token/limit name ≤128, capability value ≤256, error code ≤64 chars; control characters are rejected. Unknown top-level keys, capability tokens, and limit names are ignored.
- **Codes**: protocol/handshake codes are `protocol_revision_mismatch`, `protocol_schema_mismatch`, `handshake_required`, `malformed_handshake`, `handshake_too_large`, `handshake_timeout`, plus `unsupported_bootstrap_version` for a non-v1 `bootstrap` integer (v1 peers reject with a frozen v1 rejection as required above). Client-local `ProtocolHandshakeException` codes add `legacy_server_response` (detected normal `WireMessage` array where a handshake map was expected) and `handshake_failed` (closed/invalid response). Server revision check runs before fingerprint check; both sides independently verify `welcome` values.
- **Fingerprint manifest**: `ProtocolSchema.Manifest` (`3drpg.protocol-schema/1`, LF) covers every `[MessagePackObject]` DTO in `Engine.Protocol` including `WireMessage` (key, member kind/name, runtime-independent canonical type), all public `Engine.Protocol` enums (underlying type + value/name), and the canonical `ProtocolWireEnums` contracts for the 19 external wire enums carried in int fields (verified against Engine.Core/Engine.Server by `ProtocolHandshakeTests`). Current fingerprint: `cd5067c56bd9e0181fc8b226b7b56061c43068062dacfabc8f1d09802f9053db`. Protocol tests hardcode this value and prove DTO key/type changes, added keys, and enum value changes alter the fingerprint.
- **Server/client integration**: `ServerOptions` adds `HandshakeTimeout` (default 10 s), `HandshakeMaxFrameBytes` (default/max 64 KiB), `MaxFrameBytes` (normal frame limit), and optional `LogMessage` sink (defaults to console output); accepted/rejected logs include remote endpoint, revision/fingerprint, client metadata when valid, server version, and rejection code with control-safe text. `GameServerClient.ConnectAsync` sends `hello` (kind `tui`, name `3DRPG TUI`, assembly informational version) transparently before returning and exposes `ServerWelcome`; constructor takes optional `handshakeTimeout`. TUI connect/reconnect surfaces `ProtocolHandshakeException` messages via normal notices/recovery without auto-start bypass. `MessageFraming` throws `FrameTooLargeException` (an `IOException`) for declared lengths above a caller's cap; pre-handshake `TcpGameServer` maps it to `handshake_too_large`.
- **Verification**: `Engine.Server.Tests/ProtocolHandshakeTests.cs` covers codec round-trips/validation/unknown-key tolerance/fingerprint contract, and `Engine.Integration.Tests/ProtocolHandshakeIntegrationTests.cs` covers real-TCP accepted/mismatch/pre-handshake/malformed/oversized/timeout/unsupported-bootstrap/concurrent/reconnect/logging and fake-server client rejection/legacy/malformed/closed/timeout paths.
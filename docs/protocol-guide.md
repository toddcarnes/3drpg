# Client/Server Protocol Guide

**Audience:** anyone implementing an independent client for the 3DRPG server — Godot 2D/3D, web, terminal, Python, Rust, Go, C#, or anything else that can open a TCP socket and decode MessagePack. No `Engine.Core` code, types, or libraries are required to implement this guide.

**Scope:** the implemented TCP + MessagePack protocol exposed by `Engine.Server` and defined by `Engine.Protocol`, including framing, envelope, identity, profiles, character creation, lobbies, content packs, gameplay flows, scene projection, coordinates, visibility/fog-of-war, errors, push events, and rendering guidance.

**Status:** pre-release protocol (current `ProtocolRevision = 8`, `SchemaFingerprint = cd5067c56bd9e0181fc8b226b7b56061c43068062dacfabc8f1d09802f9053db`). Every TCP connection starts with the frozen protocol-version handshake in [Section 2.2](#22-protocol-version-handshake); pre-1.0 clients and servers must match both the protocol revision and schema fingerprint exactly. There is no per-message version field, and breaking changes are allowed between server builds with a `ProtocolRevision` bump. See [Protocol Maintenance & Source of Truth](#22-protocol-maintenance--source-of-truth).

## Table of Contents

1. [Quick Start & Mental Model](#1-quick-start--mental-model)
2. [Wire Protocol](#2-wire-protocol)
3. [Canonical Conventions & Identity](#3-canonical-conventions--identity)
4. [Connection, Profiles, Social & Vault](#4-connection-profiles-social--vault)
5. [Character Creation & Repair](#5-character-creation--repair)
6. [Content Packs, Load Order & World Export](#6-content-packs-load-order--world-export)
7. [Lobbies & Session Start](#7-lobbies--session-start)
8. [Game Session Model, Snapshots & Projection](#8-game-session-model-snapshots--projection)
9. [Visibility, Fog of War & Hidden Data](#9-visibility-fog-of-war--hidden-data)
10. [Exploration, Rest & Recovery](#10-exploration-rest--recovery)
11. [Combat](#11-combat)
12. [Character Sheet, Inventory & Level-Up](#12-character-sheet-inventory--level-up)
13. [Dialogue, Quests, Merchants & Factions](#13-dialogue-quests-merchants--factions)
14. [Overland, Procedural Worlds & Diagnostics](#14-overland-procedural-worlds--diagnostics)
15. [Saves, Autosave & Load](#15-saves-autosave--load)
16. [Chat, Presence & Ping](#16-chat-presence--ping)
17. [Error Model & Codes](#17-error-model--codes)
18. [Complete Request/Response Matrix](#18-complete-requestresponse-matrix)
19. [Wire Integer Enum Values & Protocol Enums](#19-wire-integer-enum-values--protocol-enums)
20. [Complete Message & Type Catalog](#20-complete-message--type-catalog)
21. [Third-Party Client Implementation Guide](#21-third-party-client-implementation-guide)
22. [Protocol Maintenance & Source of Truth](#22-protocol-maintenance--source-of-truth)

---

## 1. Quick Start & Mental Model

3DRPG is a **server-authoritative, turn-oriented RPG server**. Clients send typed intent/query messages and render authoritative snapshots. There is no client-side rules engine, no delta stream, and no real-time simulation tick. Every game state change happens inside a request handled by the server. The server then returns a response containing the refreshed snapshot and/or pushes tailored updates to other connected participants.

### 1.1 Roles and transport at a glance

| Item | Value |
|---|---|
| Transport | Raw TCP, no TLS, no WebSocket, no HTTP |
| Default bind / port | `127.0.0.1:7777` (host `0.0.0.0` for LAN/Tailscale; port `0` asks the OS for an ephemeral port) |
| Framing | `[4-byte big-endian length][MessagePack payload]` |
| Maximum frame | Normal frames: 68 MiB (`71,303,168` bytes). First handshake frame: 64 KiB (`65,536` bytes) |
| Serialization | MessagePack, MessagePack-CSharp 4.1.1 layout, keyed arrays for normal DTOs; frozen string-keyed maps for the handshake |
| Envelope | `WireMessage = [RequestId, Type, Payload]` after the handshake |
| Type identifier | The DTO **full type name** string, e.g. `"Engine.Protocol.PingRequest"` — there are no numeric message type IDs |
| Interaction model | Typed request → one typed response (or structured error); plus unsolicited server pushes (`RequestId == Guid.Empty`) |
| Handshake | Required first exchange on every TCP connection: frozen map `hello` → `welcome` or `rejected`, 64 KiB cap, default 10 s timeout; no normal traffic before `welcome` |
| Authentication | Profile username/password verification returns a `PlayerId`; subsequent requests assert that `PlayerId` (trusted-network model; see [Security & Trust Model](#29-security--trust-model)). The protocol handshake is versioning only, not authentication |
| Pre-release versioning | `ProtocolRevision` (`8`) + deterministic `SchemaFingerprint` (`cd5067...`); exact match required on both values; clients and servers must be updated together when wire contracts change |

### 1.2 End-to-end flow

Before the steps below, every new TCP connection performs the protocol handshake ([Section 2.2](#22-protocol-version-handshake)): the client sends `hello`, the server replies `welcome` (or `rejected` and closes), and only then do normal requests begin. A typical first-time co-op or solo client performs these steps after `welcome`:

```text
TCP connect(host, port)
  │
  ├─ CreateProfileRequest(username, password)      ──▶ CreateProfileResponse(playerId, ...)
  │     (or AuthenticateProfileRequest on later visits)
  │
  ├─ ListContentPacksRequest(playerId)             ──▶ ListContentPacksResponse(packs, ...)
  ├─ ValidateLoadOrderRequest(campaignId, mods)    ──▶ ValidateLoadOrderResponse(valid, errors)
  │
  ├─ [Character creation, independent of a lobby]
  │    CreationStartRequest ─▶ CreationStepResponse
  │    CreationChoiceRequest* ─▶ CreationStepResponse | CreationErrorResponse
  │    PreviewCreationRequest (optional) ─▶ PreviewCreationResponse
  │    CreationFinalizeRequest ─▶ CharacterCreatedMessage (stored in the Vault)
  │
  ├─ CreateLobbyRequest(settings)                  ──▶ LobbyStateUpdatedEvent
  │     (or JoinLobbyRequest / JoinLobby by code / LoadGame ResumeAsLobby)
  │
  ├─ AssignLobbyCharacterRequest(targetPlayerId, vaultCharacterId)
  │                                                ──▶ LobbyStateUpdatedEvent
  ├─ SetLobbyReadyRequest(ready=true)              ──▶ LobbyStateUpdatedEvent
  │     (other members receive pushed LobbyStateUpdatedEvent)
  │
  ├─ StartLobbyRequest (host only)                 ──▶ LobbyStartedEvent(gameId, saveId)
  │     (other members receive pushed LobbyStartedEvent)
  │
  ├─ GetGameSnapshotRequest(gameId, projectionMode, activeZ?)
  │                                                ──▶ GameSnapshotResponse
  ├─ GetCharacterDetailRequest(gameId)             ──▶ GameCharacterDetailResponse
  │
  └─ Observe snapshot. Send actions / queries. Apply response snapshots and pushes.
     Other members connected to the same session receive pushed snapshots/events.
```

For an already-running session joined mid-game, a co-op player joins the lobby after start as Spectator or Lobby-only (Player joins are rejected in-game), then calls `GetGameSnapshotRequest` to receive the current authoritative state.

### 1.3 Response and push shapes

Responses are **not** wrapped in a generic `Response` envelope. The server returns whichever protocol DTO the handler produced. Clients should dispatch on the unpacked DTO type name and/or `instanceof`/type-check equivalent.

There are three broad categories:

| Category | How to recognize | Examples |
|---|---|---|
| Direct response | Envelope `RequestId` equals the request's non-empty `Guid` | `PingResponse`, `GameSnapshotResponse`, `GameActionResponse`, `LobbyErrorEvent` |
| Pushed event / snapshot | Envelope `RequestId == Guid.Empty` (`00000000-0000-0000-0000-000000000000`) | `GameSnapshotResponse` pushed to peers, `LobbyStateUpdatedEvent`, `LobbyStartedEvent`, `GameChatMessageEvent`, `AutoSaveCompletedEvent` |
| Structured failure | A response DTO with a `Success=false`/`Code`/`Message` shape, or a `LobbyErrorEvent` | `SaveFailedEvent`, `CreationErrorResponse`, `OverlandActionResponse { Success=false, Code=... }`, `LobbyErrorEvent { Code, Message }` |

Some DTOs are both direct responses and pushes. For example, `GameSnapshotResponse` is the direct response to `GetGameSnapshotRequest` and is also pushed to other session participants after mutations. `LobbyStateUpdatedEvent` is returned directly by several lobby requests and pushed after lobby changes.

### 1.4 Authoritative-state rules for clients

- Treat `GameSnapshotResponse`, `GameCharacterDetailResponse`, `OverlandMapSnapshotMessage`, `MerchantInventoryResponse`, `QuestJournalResponse`, and `LobbyStateMessage` as authoritative server state. Do not mutate local gameplay state ahead of the server.
- After a successful action, use the **snapshot embedded in the response** (or re-query if the response has no snapshot). Do not rely on a pushed snapshot arriving for your own connection: the server typically excludes the requesting sender from the peer push and returns the tailored snapshot directly in the response.
- A failed action may still carry a fresh snapshot (`GameActionResponse.Success == false` with `Snapshot` populated). Replace local state with that snapshot even when the action failed so time/position/RNG outcomes match the server.
- Server messages contain all participants' public state intentionally; the server performs hidden-data filtering before sending per-observer snapshots (see [Visibility, Fog of War & Hidden Data](#9-visibility-fog-of-war--hidden-data)). Clients must not try to reconstruct hidden data from omitted fields or from other clients.
- Keep a local cache only for presentation concerns such as last-known markers, input focus, hotbar bindings, camera position, and sound/visual interpolation. Never treat local cache as canonical. Presentation interpolation (animating/tweening the display of server-confirmed positions and steps) is the only latency-masking policy allowed in 1.0; client-side prediction/reconciliation and combat latency compensation are out of scope (see Section 22.3).

---

## 2. Wire Protocol

### 2.1 TCP framing

Every logical TCP message is a frame:

```text
┌───────────────────────────┬────────────────────────────────────────────┐
│ 4-byte big-endian length  │  `length` bytes of MessagePack wire bytes  │
│  signed int32             │  (WireMessage array [RequestId, Type,      │
│  (number of payload bytes)│   Payload])                                │
└───────────────────────────┴────────────────────────────────────────────┘
```

Rules:

- The length prefix is **big-endian** (`BinaryPrimitives.WriteInt32BigEndian` / `ReadInt32BigEndian`) and counts only the MessagePack bytes that follow, not the 4-byte prefix.
- The server reads one complete frame at a time per connection. A zero-length normal frame is structurally valid framing but unpacking it fails (`WireMessage` cannot be empty). As the first frame of a connection, an empty or malformed frame is rejected with a frozen handshake rejection (`malformed_handshake`) and the connection closes (Section 2.2).
- The first frame on every connection is the protocol handshake and is capped at **64 KiB** (`HandshakeProtocol.MaxFrameBytes = 65,536` bytes). After the handshake is accepted, normal frames have a **68 MiB** (`68 * 1024 * 1024 = 71,303,168` bytes) maximum (`MessageFraming.DefaultMaxFrameBytes`; server option `MaxFrameBytes`). A first-frame declared length above 64 KiB receives `handshake_too_large` and closes; a post-handshake negative or oversized declared length causes the server reader to drop the connection with no guaranteed error DTO.
- Writes from the server on a single connection are serialized by a per-connection write lock. Frames arrive in the order the server writes them.
- TCP guarantees ordered byte delivery; there are no application-level acknowledgements, sequence numbers, or retransmission messages beyond TCP itself.
- The server processes frames from one client connection **in order and awaits each `GameServerRuntime.HandleAsync` call before reading the next frame** on that connection. Parallel work on the same party can arrive from different client connections concurrently; state mutations are applied in server handling order.
- A clean TCP close at a frame boundary is EOF. A close mid-frame header/payload raises `EndOfStreamException` on the reader and the connection is closed/dropped. A malformed frame length causes the connection to be dropped.

### 2.2 Protocol Version Handshake

Every new TCP connection — including reconnects, local/solo launches, and test clients — begins with exactly one frozen handshake exchange before any normal `WireMessage` frame. The handshake is versioning and diagnostics only: it does not authenticate the peer, encrypt traffic, bind `PlayerId`, or replace profile authentication. There is no legacy/localhost bypass and no multi-version negotiation in the pre-1.0 protocol.

#### Lifecycle, framing, and limits

- Framing is unchanged: `[4-byte big-endian length][payload]`. The first payload is a **frozen string-keyed MessagePack map** outside the normal `WireMessage`/`[MessagePackObject]` DTO catalog, so mismatched peers can still parse `hello` or a `rejected` reply.
- The client sends one `hello` first frame. The server replies with one `welcome` frame (accepted) or one `rejected` frame (failure) and then closes the connection on rejection. A clean EOF before a first frame simply closes; mid-frame EOF, malformed/truncated maps, wrong types, wrong-kind messages, duplicate keys, missing required keys, trailing bytes, or unknown `kind` values are rejected with `malformed_handshake` where possible and closed.
- The server enforces a strict first-frame gate: normal `WireMessage` traffic before `welcome` receives `handshake_required` and the connection closes. The first handshake frame must arrive within a configurable timeout (default **10 seconds**, `ServerOptions.HandshakeTimeout`). Timeout receives `handshake_timeout` and closes; declared first-frame length above the handshake cap receives `handshake_too_large` and closes.
- Handshake frames are capped at **64 KiB** (`HandshakeProtocol.MaxFrameBytes = 65,536`; server option `HandshakeMaxFrameBytes` can only lower it). One handshake attempt is allowed per TCP connection; clients reconnect to retry. Concurrent TCP connections handshake independently.
- After `welcome`, the connection switches to normal `WireMessage` handling exactly as described in Sections 2.3–2.6. A handshake map sent after `welcome` is treated as an ordinary bad message, not a retry.
- Handshake messages carry no `RequestId`; they are not `[MessagePackObject]` DTOs, are excluded from the Section 20 catalog and `ProtocolPacketCodec` type registry, and are not covered by the schema fingerprint manifest except for the frozen contract itself.

Every handshake map has these required core keys:

| Key | Wire type | Value |
|---|---|---|
| `magic` | string | Exactly `"3drpg.handshake"` |
| `bootstrap` | integer | `1` (frozen bootstrap schema version) |
| `kind` | string | Exactly `"hello"`, `"welcome"`, or `"rejected"` |

Unknown top-level keys are ignored and skipped. Known keys present with the wrong wire type are malformed. Required keys must be present with exact types. Strings are UTF-8 MessagePack strings; integers accept standard MessagePack integer encodings within range.

#### `hello` (client -> server first frame)

| Key | Wire type | Required | Meaning |
|---|---|---|---|
| `magic` | string | Yes | `"3drpg.handshake"` |
| `bootstrap` | integer | Yes | `1` |
| `kind` | string | Yes | `"hello"` |
| `protocolRevision` | integer | Yes | Client's `ProtocolRevision` (currently `8`) |
| `schemaFingerprint` | string | Yes | Client's lowercase-hex SHA-256 `SchemaFingerprint` (64 characters) |
| `clientKind` | string | Yes | Lowercase client-kind token, 1–32 chars of `[a-z0-9._-]`, starting with a letter/digit (for example `tui`, `godot2d`, `godot3d`, `modtool`, `thirdparty`) |
| `clientName` | string | Yes | Human-readable client name, 1–80 characters, no control characters |
| `clientVersion` | string | Yes | Diagnostic application/build version, 1–64 characters, no control characters; never used for compatibility |
| `capabilities` | map | No | Optional map of lowercase capability token (1–128 chars of `[a-z0-9._-]`, starting with a letter/digit) to string value (0–256 chars, no control characters); max 32 entries. Unknown tokens are ignored. Absent means no optional capabilities advertised |

#### `welcome` (server -> client accepted reply)

| Key | Wire type | Required | Meaning |
|---|---|---|---|
| `magic` | string | Yes | `"3drpg.handshake"` |
| `bootstrap` | integer | Yes | `1` |
| `kind` | string | Yes | `"welcome"` |
| `protocolRevision` | integer | Yes | Server's `ProtocolRevision` (must exactly match the client's) |
| `schemaFingerprint` | string | Yes | Server's lowercase-hex `SchemaFingerprint` (must exactly match the client's) |
| `serverVersion` | string | Yes | Diagnostic server application/build version (1–64 chars, no control characters) |
| `capabilities` | map | No | Optional string-to-string capability map exactly like `hello.capabilities`; max 32 entries; unknown tokens ignored |
| `limits` | map | No | Optional map of limit name (1–128 chars, ASCII letters/digits/`.`/`_`/`-`, e.g. `maxFrameBytes`) to signed 64-bit integer; max 32 entries. The reference server advertises `maxFrameBytes` for normal post-handshake frames (default `68 MiB`). Unknown limits are ignored |

#### `rejected` (server -> client failure reply; server closes)

| Key | Wire type | Required | Meaning |
|---|---|---|---|
| `magic` | string | Yes | `"3drpg.handshake"` |
| `bootstrap` | integer | Yes | `1` |
| `kind` | string | Yes | `"rejected"` |
| `code` | string | Yes | Machine-readable lowercase rejection code (1–64 chars of `[a-z0-9._-]`, starting with a letter/digit) |
| `message` | string | Yes | Human-readable actionable message (1–512 chars, no control characters) |
| `serverVersion` | string | Yes | Diagnostic server application/build version |
| `expectedProtocolRevision` | integer or nil | Written (parser accepts absent/nil) | Server's `ProtocolRevision` when applicable |
| `receivedProtocolRevision` | integer or nil | Written (parser accepts absent/nil) | Client's revision from `hello` when a valid hello was received |
| `expectedSchemaFingerprint` | string (64 lowercase hex) or nil | Written (parser accepts absent/nil) | Server's expected fingerprint when applicable |
| `receivedSchemaFingerprint` | string (64 lowercase hex) or nil | Written (parser accepts absent/nil) | Client's fingerprint from `hello` when a valid hello was received |

The reference server writes all four expected/received keys (with `nil` where unknown). Rejections are **not** `LobbyErrorEvent` DTOs and are never wrapped in `WireMessage`; parse the frozen map before the socket closes.

| Rejection code | Trigger | Expected/received values |
|---|---|---|
| `protocol_revision_mismatch` | Valid `hello` but `protocolRevision` differs (checked before fingerprint; reported first when both differ) | Expected revision/fingerprint and received revision/fingerprint; server version; actionable update message |
| `protocol_schema_mismatch` | Revision matches but `schemaFingerprint` differs | Expected revision/fingerprint and received revision/fingerprint; server version; actionable update message |
| `handshake_required` | Normal `WireMessage` array arrived as the first frame | Expected revision/fingerprint; received values `nil` |
| `malformed_handshake` | Malformed/truncated map, missing/duplicate/wrong-typed keys, invalid metadata or fingerprint shape, wrong `kind` for the direction, unsupported client frame | Expected revision/fingerprint; received values `nil` (or values if already available) |
| `handshake_too_large` | First frame declared length above the 64 KiB handshake cap | Expected revision/fingerprint; received values `nil` |
| `handshake_timeout` | No complete first frame within the server timeout (default 10 s) | Expected revision/fingerprint; received values `nil` |
| `unsupported_bootstrap_version` | Map has valid magic but `bootstrap` is not `1` | Expected revision/fingerprint; received values `nil`; message includes the unsupported bootstrap version |

Client-side reference behavior (`GameServerClient`):

- `ConnectAsync` writes `hello` (client kind `tui`, name `3DRPG TUI`, assembly version) and validates the `welcome` response before returning or starting the receive loop. It verifies both revision and fingerprint on `welcome` independently.
- Server rejections become a typed `ProtocolHandshakeException` carrying `Code`, `ServerVersion`, and structured expected/received fields (`Rejection`); the exception message is the server's actionable message.
- If a server responds with a normal `WireMessage` array instead of a handshake map (for example a pre-handshake server), the client raises `ProtocolHandshakeException` with local code `legacy_server_response` and guidance that the server may be older and both sides should be updated. Closed, malformed, oversized, or timed-out handshake exchanges similarly produce actionable `ProtocolHandshakeException` codes (`handshake_failed`, `malformed_handshake`, `handshake_too_large`, `handshake_timeout`).
- TUI reconnect (`TuiRecovery.ReconnectAndAuthenticateAsync`) calls `ConnectAsync` again and therefore repeats the handshake on the new TCP socket. No path skips the handshake.

#### Version identity, fingerprint, and compatibility

- **`ProtocolRevision`** is a monotonic integer starting at **1** (`ProtocolVersion.Revision`). Bump it on any wire-visible contract change: framing or envelope, frozen handshake semantics, public `[MessagePackObject]` DTO types/keys/field types/defaults, wire enum integer values or meanings, request/response/push/error semantics, or client-visible state behavior. Do not bump for server-internal changes, tests, docs, content data, or app/build version changes.
- **`SchemaFingerprint`** is the deterministic lowercase-hex SHA-256 of the canonical protocol schema manifest (`ProtocolSchema.Manifest`, format `3drpg.protocol-schema/1`, LF line endings) generated by `Engine.Protocol` from:
  1. every `[MessagePackObject]` DTO in `Engine.Protocol` (including `WireMessage`), sorted by type name, with each `[Key]` member's key, member kind/name, and runtime-independent canonical field type;
  2. every public enum declared in `Engine.Protocol`, sorted by type name, with underlying integer type and sorted member name/integer values;
  3. canonical wire-enum contracts for enum-like `int` fields whose source enums live outside `Engine.Protocol` (Section 19.1: `LobbyRole`, `LobbyVisibility`, `LobbyStatus`, `LobbyChatChannel`, `CreationStep`, `CreationChoiceKind`, `AbilityScoreMethod`, `WorldSize`, `EquipmentSlot`, `RestKind`, `CombatPhase`, `CombatActionKind`, `CombatTriggerKind`, `CombatTriggerSubject`, `CombatAttackOutcome`, `PendingReactionKind`, `SpellCastSourceKind`, `DurationType`, `DurationBoundary`). Protocol tests verify this frozen contract table matches the source enums.
  Current value: `cd5067c56bd9e0181fc8b226b7b56061c43068062dacfabc8f1d09802f9053db`. Handshake classes are not `[MessagePackObject]` and are excluded from both the DTO catalog and this manifest.
- **Pre-1.0 compatibility rule: strict exact match on both `ProtocolRevision` and `SchemaFingerprint`.** No revision ranges, multi-version dispatch, or backward-compatibility shims are implemented now. A mismatch returns the frozen structured rejection above and closes.
- **Application/build versions** (`clientVersion`, `serverVersion`) are diagnostic only. They are separate from `ProtocolRevision`/`SchemaFingerprint`, save `SchemaVersion`, content-pack `Version`/`MinEngineVersion`, and procedural generator version.
- **Additive v1 evolution and future-proofing**: unknown top-level keys and unknown capability/limit names are ignored; required core keys never change meaning. Optional capabilities use lowercase namespaced tokens and string values, advertised independently by both peers; absent means unsupported, and both sides must advertise support before using an optional behavior. Capabilities never substitute for breaking changes: incompatible wire/contract changes always bump `ProtocolRevision` and change `SchemaFingerprint`, which fails strict pre-1.0 matching. If the bootstrap core itself needs an incompatible change, increment `bootstrap` (v2); v2 peers retain v1 parsing for the initial check/rejection path, and v1 peers reject unknown bootstrap versions with a frozen v1 `unsupported_bootstrap_version` rejection. A post-1.0 revision-range/multi-version policy can be added later using the reserved fields without altering the v1 core; it is not part of the current protocol.
- **Trust boundary and diagnostics**: a successful handshake means only that both peers speak a compatible protocol revision — it is not authentication, encryption, or TLS, and it does not change the trusted localhost/LAN/Tailscale model or asserted-`PlayerId` behavior. Client metadata is bounded/sanitized by validation; the server logs accepted/rejected handshakes (remote endpoint, revisions/fingerprints, client kind/name/version when valid, server version, rejection code) without treating client strings as trusted display/security data. Server replies expose only revision/fingerprint, server version, limits, and optional capabilities — no secrets or host internals. Handshake strings are never used unescaped in shell/SQL/markup/log contexts.

Example `hello` map payload (preceded by the normal 4-byte frame length):

```text
{
  "magic": "3drpg.handshake",
  "bootstrap": 1,
  "kind": "hello",
  "protocolRevision": 8,
  "schemaFingerprint": "cd5067c56bd9e0181fc8b226b7b56061c43068062dacfabc8f1d09802f9053db",
  "clientKind": "tui",
  "clientName": "3DRPG TUI",
  "clientVersion": "0.1.0"
}
```

### 2.3 Envelope: `WireMessage`

After a successful handshake, every frame payload is a MessagePack-encoded `WireMessage` object.

| Key | Field | Wire type | Meaning |
|---:|---|---|---|
| 0 | `RequestId` | MessagePack string (`Guid` rendered as canonical 36-character lowercase hyphenated string) | Correlation id for request/response. Clients send a fresh non-empty `Guid` for each request. Responses echo it. Server-initiated pushes use the all-zero `Guid` (`Guid.Empty`). |
| 1 | `Type` | MessagePack string | The protocol DTO's full type name (for example `"Engine.Protocol.PingRequest"`). This is the message type identifier. |
| 2 | `Payload` | MessagePack binary (`bin`) | The MessagePack-serialized bytes of the typed DTO named by `Type`. |

On the wire, because `WireMessage` is itself a `[MessagePackObject]` with keys 0,1,2, the envelope is a 3-element MessagePack array:

```text
[ RequestIdString, TypeNameString, PayloadBin ]
```

**Important:** `Payload` is a **nested MessagePack byte array**, not an inline object. An independent client must:

1. Decode the outer array/map into three values.
2. Read `Type` as a string and select the matching DTO schema.
3. Decode the `Payload` binary blob as a second MessagePack value/schema.

`ProtocolPacketCodec` behavior in the reference server:

- **Outgoing**: serializes the DTO with `MessagePackSerializer.Serialize(message.GetType(), message)`, then serializes `WireMessage { RequestId, Type = type.FullName, Payload }`. The `Type` field is therefore always the full name, e.g. `"Engine.Protocol.GameSnapshotResponse"`.
- **Incoming**: deserializes `WireMessage`, then looks up `Type` in a registry of all `[MessagePackObject]` types in the `Engine.Protocol` assembly. Both the **full name** and the **short type name** (e.g. `"PingRequest"`) are accepted. Outgoing messages should always use the full name.
- **Null/empty checks**: an empty outer envelope (`WireMessage` deserializes to null) or an empty payload DTO causes `InvalidDataException("Wire envelope was empty.")` / `InvalidDataException("Protocol payload for '...' was empty.")`. An unknown `Type` causes `InvalidDataException("Unknown protocol message type '...'.")`.
- On decode/deserialize failures in `TcpGameServer`, the server attempts to send `LobbyErrorEvent { Code = "bad_message", Message = ... }` with `RequestId = Guid.Empty` if the request id could not be recovered, or the recovered request id if the envelope unpacked successfully and only handling failed with `InvalidDataException`/`InvalidOperationException`. Any other exception while handling is returned as `LobbyErrorEvent { Code = "server_error", Message = ... }`.
- **Unsupported but valid request DTOs** (including request-shaped DTOs not wired into the runtime dispatch switch) return `LobbyErrorEvent { Code = "unsupported_message", Message = "Unsupported message '<TypeName>'." }` with the request's `RequestId`.

### 2.4 DTO serialization rules (MessagePack layout)

The protocol uses MessagePack-CSharp 4.x with `[MessagePackObject]` + `[Key(n)]` on every DTO property. This produces **compact arrays indexed by key number**, not maps keyed by property names. For example, a DTO with `[Key(0)] int X`, `[Key(1)] int Y` serializes as `[x, y]`.

Rules to implement:

| Aspect | Encoding |
|---|---|
| DTO root | MessagePack array `[key0Value, key1Value, ...]` in ascending key order. MessagePack arrays are positional: the element at index *n* is `[Key(n)]`. |
| Missing capability / unset integer keys | The server serializes every declared key even when null/default: `null` is MessagePack `nil` (`0xc0`), empty arrays are `[]`, default strings are `""`, default ints are `0`, etc. Clients must not assume absent keys mean optional fields; they are present with null/default values. |
| Optional fields (`int?`, `Guid?`, `string?`, nullable DTOs/arrays) | Either a value or `nil`. |
| `Guid` | MessagePack **string** containing the canonical 36-character hyphenated lowercase representation (e.g. `"00112233-4455-6677-8899-aabbccddeeff"`), not a 16-byte binary extension. This applies to `RequestId`, `PlayerId`, `GameId`, all IDs, and nullable `Guid?` fields. |
| `bool` | MessagePack `true`/`false`. |
| Integers | Standard MessagePack integer encodings. MessagePack-CSharp emits the minimal width; independent decoders should accept all int/uint widths and return a signed 64-bit value. |
| `ulong`/`ulong?` | MessagePack unsigned integer (minimal width). |
| `double` | MessagePack float64 (`0xcb`) for double fields. |
| Strings | UTF-8 MessagePack `str` (`fixstr`/`str8`/`str16`/`str32`). |
| `byte[]` fields (e.g. `ArchiveBytes`, `ExportProceduralWorldResponse.ArchiveBytes`) | MessagePack `bin` (`bin8`/`bin16`/`bin32`). |
| `T[]` arrays | MessagePack array of values (or `nil` where a reference type is not initialized). |
| `Dictionary<string, int>`, `Dictionary<string, string>`, `Dictionary<int, int>`, `Dictionary<string, string[]>`, etc. | MessagePack map (key → value) with typed keys/values. |
| Enums declared in `Engine.Protocol` | MessagePack **integer** of the underlying `int` value (no string names). |
| Enum-like fields typed `int` in a DTO | MessagePack integer using the integer contract tables in [Section 19](#19-wire-integer-enum-values--protocol-enums) (for example `LobbyRole`, `CreationChoiceKind`, `CombatActionKind`, `EquipmentSlot`). |
| `long` timestamps | Signed 64-bit .NET UTC ticks (100-nanosecond units since `0001-01-01T00:00:00Z`), not Unix epoch milliseconds/seconds. See [Time](#33-time). |
| Compression | None. The outer frame payload is the raw `WireMessage` MessagePack bytes. |

> **Arrays by key, not maps by property name.** A client that decodes payloads as `{"X":1,"Y":2}` will not interoperate. Decode payloads positionally in key order: index 0 → key 0, index 1 → key 1, etc. The catalog in [Section 20](#20-complete-message--type-catalog) lists every key number.

MessagePack-CSharp keyed-object deserialization is also tolerant of null/default values in unused positions; clients should still validate required IDs and values before acting.

### 2.5 Request correlation, ordering & unsolicited pushes

- **Client → server**: choose a fresh non-empty `Guid` for every request (`Guid.NewGuid()` in C#). Put it in `WireMessage.RequestId`. Send the packed envelope in one length-prefixed frame.
- **Server → client response**: the response frame contains the same `RequestId` in its envelope. Keep a pending-request table keyed by `Guid`; complete the entry when a frame arrives with matching non-empty `RequestId`.
- **Server → client push**: `WireMessage.RequestId` is `Guid.Empty` (all zeros, serialized as `"00000000-0000-0000-0000-000000000000"`). Route these to an unsolicited-event queue/handler by DTO type.
- **Do not correlate by DTO type alone.** Multiple requests may return the same DTO type (for example many actions return `GameActionResponse`, and pushes also carry `GameSnapshotResponse`). Use `RequestId` first, then dispatch the decoded DTO.
- **Failures before unpacking**: if the server cannot decode the outer envelope, it cannot recover your `RequestId`; it responds with `LobbyErrorEvent` carrying `Guid.Empty`, which looks like a push. If your correlation table has no pending entry, treat it as a protocol-level error/log message.
- **Timeouts**: the reference TUI uses a 15-second default request timeout and cancels/times out pending entries if no response arrives. Pick a reasonable timeout for your UI; long operations (save/load, export, content pack import) can take longer on slow disks and should use a larger timeout or progress UI. A timeout does **not** mean the server did not apply a mutation — re-query state (`GetGameSnapshotRequest`, `ListSavesRequest`, `ListContentPacksRequest`, ...) before retrying a state-changing request.
- **Pipelining**: the server handles frames sequentially per connection, so you may send multiple requests over one connection with unique `RequestId`s; responses return in handling order for that connection. If you need independent request/response concurrency, use separate TCP connections per player (each bound to the same `PlayerId`) or accept ordering.
- **Response followed by pushes**: a single request can produce its direct response and also cause peer pushes or lobby updates. Your receive loop must continuously read frames while requests are in flight. A client that reads only one frame per request will fall behind or mis-associate pushes.

### 2.6 Worked wire example (`PingRequest` / `PingResponse`)

Given:

- `RequestId = 01020304-0506-0708-090a-0b0c0d0e0f10`
- `PlayerId = 00112233-4455-6677-8899-aabbccddeeff`
- `GameId = 00000000-0000-0000-0000-000000000000`
- `ClientUtcTicks = 123456`

The unframed `WireMessage` bytes (spaces added for readability) are:

```text
93
  d9 24  "01020304-0506-0708-090a-0b0c0d0e0f10"       ; RequestId str8 len 36
  bb     "Engine.Protocol.PingRequest"               ; Type fixstr len 27
  c4 52                                              ; Payload bin8 len 82
    93                                               ; PingRequest array(3)
      d9 24 "00112233-4455-6677-8899-aabbccddeeff"   ; key 0 PlayerId (Guid string)
      d9 24 "00000000-0000-0000-0000-000000000000"   ; key 1 GameId (Guid string)
      ce 00 01 e2 40                                 ; key 2 ClientUtcTicks = 123456 (uint32)
```

The complete frame on TCP prepends the 4-byte big-endian payload length (`0x00000097` = 151 bytes):

```text
00 00 00 97 | 93 d9 24 30 31 30 32 ... c4 52 93 d9 24 ... ce 00 01 e2 40
```

The response `PingResponse { PlayerId, ClientUtcTicks, ServerUtcTicks }` with the same correlation id is another `WireMessage` with `Type = "Engine.Protocol.PingResponse"` and payload:

```text
93
  d9 24 "00112233-4455-6677-8899-aabbccddeeff"
  ce 00 01 e2 40
  ce 00 0c 0a 14
```

Conceptually, the envelope's JSON view is:

```json
["01020304-0506-0708-090a-0b0c0d0e0f10", "Engine.Protocol.PingRequest", "<binary payload>"]
```

and the payload's JSON view is:

```json
["00112233-4455-6677-8899-aabbccddeeff", "00000000-0000-0000-0000-000000000000", 123456]
```

> `MessagePack-CSharp` writes `Guid` as a string using the standard hyphenated `"D"` format. If your MessagePack library defaults to binary-16 GUIDs or UUID extension types, configure a custom formatter/string conversion for GUID fields and for `RequestId`.

### 2.7 Limits, malformed input & versioning

| Topic | Contract |
|---|---|
| Frame size | Normal frames after `welcome`: maximum 68 MiB per frame (declared length). First handshake frame: maximum 64 KiB (Section 2.2). Content pack archives are additionally capped at 64 MiB (`ContentPackLoader.DefaultMaxArchiveBytes`), so a `.3drpgpack` import request fits inside the 68 MiB frame limit including envelope overhead; larger archives return `archive_too_large` only after being received, so keep client-side uploads below the frame limit. |
| Invalid frame length | Before handshake: negative length is rejected as `malformed_handshake`, length `> 64 KiB` as `handshake_too_large`, then the connection closes. After handshake: `< 0` or `> 68 MiB` makes the server reader throw `InvalidDataException`; the connection loop catches and closes the socket. No error DTO is guaranteed after handshake. |
| Undecodable envelope/payload | When the frame can be read but unpacking fails with `InvalidDataException`/`InvalidOperationException`, the server responds with `LobbyErrorEvent { Code = "bad_message" }`. If the envelope itself was unreadable, `RequestId` is `Guid.Empty`. |
| Unknown DTO type | Same `bad_message` path (`Unknown protocol message type '…'`). |
| Valid DTO that is not a request | The runtime dispatch falls through to `unsupported_message`. |
| Empty/null payload | `bad_message` from the codec (`Protocol payload for '…' was empty.`). |
| Version handshake | Required first exchange on every TCP connection: frozen string-keyed map `hello` → `welcome` or `rejected`; 64 KiB cap; default 10 s timeout; strict exact match on `ProtocolRevision` and `SchemaFingerprint` pre-1.0 (Section 2.2). |
| Unknown fields | Handshake v1 ignores unknown top-level keys, unknown capability tokens, and unknown limit names. Post-handshake DTO compatibility is managed by appending new keys in `Engine.Protocol` DTOs; schema fingerprint mismatch rejects accidentally divergent DTO layouts, while behavior-only changes rely on bumping `ProtocolRevision`. Pre-release breaking changes are permitted with a revision/fingerprint update. |
| Max participants | Lobby/active party cap: 6 Players. Lobby spectators: configured up to 64. There is no cap enforced on Lobby-only members in `EnsureRoleCapacity`. |
| Server-side timeouts | Shared-time vote default 60 seconds; disconnect grace 90 seconds; presence auto-away 5 minutes; autosave interval default 5 minutes; idle shutdown disabled by default. |

### 2.8 Concurrency, snapshots & no delta stream

- The server is **not tick-based** for clients. It does not stream `DeltaUpdate` or per-tick entity changes. State updates are full, per-observer snapshots (`GameSnapshotResponse`) embedded in responses and pushed to peers.
- Mutations are cached through the server's authoritative state; on success, snapshot-generating handlers return a refreshed snapshot tailored for the requesting player. `TcpGameServer.BroadcastMutationAsync` then builds tailored snapshots per recipient for peers.
- Pushes are best-effort socket writes; a disconnected client simply misses pushes until it reconnects and re-queries state. On reconnect, call `GetGameSnapshotRequest`, `GetLobbyStateRequest`, and `GetGameChatRequest` as appropriate.
- Server-pushed `GameSnapshotResponse` and `LobbyStateUpdatedEvent` can arrive at any time, including without a client request. Keep the receive loop running for the entire connection lifetime.

### 2.9 Security & trust model

This is a **trusted-LAN / local-host protocol**, not an Internet-facing authenticated protocol:

- **No TLS / encryption**: traffic is plaintext TCP. Use loopback, a trusted LAN, or a private overlay such as Tailscale.
- **No HMAC or signed state**: the original ADR sketches described HMAC-signed state; the implemented protocol sends plain snapshots and typed requests. Do not assume tamper detection.
- **Handshake is not authentication**: the Section 2.2 version handshake confirms only that both peers speak the same compatible protocol revision/schema. It issues no credential or session token, binds no `PlayerId`, and changes none of the profile/lobby/session authorization behavior below. A successful handshake does not make the server safe to expose to untrusted networks.
- **No session token**: `CreateProfileRequest`/`AuthenticateProfileRequest` verify credentials and return a `PlayerId`, but the server does not issue or validate a session bearer token. Every request DTO carries a `PlayerId`; `TcpGameServer` binds the connection's player identity from any non-empty `Guid PlayerId` found on an incoming request (reflection over a `PlayerId` property), and from `CreateProfileResponse`/`ProfileAuthenticatedResponse`. The runtime then authorizes using that asserted `PlayerId`.
- **Consequences**: any client that can reach the server can assert another known `PlayerId` if it knows the `Guid`. Do not expose the server to untrusted networks. The protocol is designed for solo local processes, trusted LAN/Tailscale co-op, and playtest tooling.
- **Server authority is still enforced for gameplay**: action legality, line of sight, hidden-creature targeting, resource/allowance limits, loot ownership, and authority checks (host-only save, host-gated diagnostics fields, pack/admin `PlayerId != Guid.Empty` checks, party membership) are validated by the runtime. Client-side cheating is prevented only in the sense that illegal actions are rejected; identity spoofing is not prevented.
- **Admin/content operations are lightly gated**: `ImportContentPackRequest` and `UninstallContentPackRequest` currently require only a non-empty `PlayerId`; they do not verify a server admin token or host relationship. `ExportProceduralWorldRequest` for a live session requires the session host.
- **Passwords**: profile passwords are hashed server-side (PBKDF2-SHA256). Lobby passwords are sent in plaintext over the socket and echoed back inside `LobbyStateMessage.Settings.Password` to lobby members; do not display or log them.
- **Secrets in saved metadata**: `ListSavesRequest` returns only saves owned by the requesting `HostPlayerId`, and `SaveSlotMessage` can include `WorldSeed` and pack metadata for that owner. Do not treat save metadata as public.
- **Lobby seeds**: `LobbySettingsMessage.WorldCreation.WorldSeed` contains an explicitly supplied or preset seed and is visible to lobby members; a server-generated seed is not returned in gameplay snapshots and is exposed only via host-gated diagnostics (and owner save metadata).

---

## 3. Canonical Conventions & Identity

### 3.1 Identifiers

| Identifier | Type on wire | Notes |
|---|---|---|
| `PlayerId` | `Guid` (string on wire) | Stable per server-local profile. Returned by `CreateProfileResponse`/`ProfileAuthenticatedResponse`. Must be included in almost every request. |
| `GameId` | `Guid` | Created when a lobby starts (`LobbyStartedEvent.GameId`) or restored by `LoadGameRequest` (`GameRestoredEvent.GameId`). Use in all in-session requests/events. `LobbyStateMessage.ActiveGameId` also reveals it. |
| `LobbyId` | `Guid` | In-memory only; lost on server restart. `JoinLobbyRequest` accepts either `LobbyId` or `JoinCode`. |
| `JoinCode` | `string` | 6 uppercase hex characters (case-insensitive on join). Share for direct joins. |
| `VaultCharacterId` | `Guid` | Character Vault record. Used in `AssignLobbyCharacterRequest`, `ImportVaultCharacterRequest`, repair requests. |
| `CharacterId` | `Guid` | Campaign-local character copy used inside a running session. Import creates a new campaign id (the server does this automatically at lobby start). `ActiveParty[].CharacterId`, combatant ids for player characters, `GetCharacterDetailRequest.CharacterId`, rest choices, inventory requests (`CharacterId`) use this id. |
| `OwnerId` | `Guid` | Player who owns a party member/character. The server resolves a player's controlled character as the first active party member whose `OwnerId` equals the caller's `PlayerId` (`GetControlledCharacterId`). |
| `NpcId`, `MerchantId`, `DoorId`, `TrapId`, `TriggerId`, `SiteId`, `SceneId`, `PackId` | `string` | Content ids, case-insensitive in most handlers. Generated site scenes use `scene-{siteId}` for settlements and `{siteId}` for adventure sites; wilderness drop-in scenes use `wilderness-{x}-{y}`. |
| `EntryId` / `InstanceId` / `LootId` | `string` / `Guid` | `EntryId` identifies an inventory/hotbar entry in character detail responses; `LootId` identifies a ground loot drop. Equip/sell/drop/container requests use `EntryId`; `PickupLootRequest` uses `LootId`. |
| `RequestId` | `Guid` | Envelope correlation id. Non-empty for requests/responses; all-zero for pushes. |
| `MessageId` | `Guid` | Chat message id; use to deduplicate pushed messages/history replay. |
| `ActionId` | `Guid` | Pending shared-time proposal id (not a generic client action id). |
| `PendingReactionId` | `Guid` | Active blocking reaction window id. |
| `SaveId` | `string` | Save slot id (not a Guid). Opaque server-assigned string; `SaveGameRequest` with empty `SaveId` saves to the active slot. `ListSavesRequest` returns only slots whose `HostPlayerId` equals the caller. |
| `CombatId` | `Guid` | Active combat instance id. |
| `CombatantId` | `Guid` | Player character combatants reuse the campaign `CharacterId`; monsters receive their own ids from the server snapshot. |

**Controlled character resolution:** most exploration/combat/inventory actions operate on the caller's controlled character (the first active party member where `OwnerId == PlayerId`). If a player owns multiple active characters, individual sheet/inventory/management requests accept an optional `CharacterId` (validated to be owned by the caller and in the active party). There is no generic "select active character" protocol message; choose controlled actions by which player owns which member, and use per-request `CharacterId` where available.

**Participant roles:** a session participant is either a `Player` (role int `0`) or a `Spectator` (role int `1`), and optionally a lobby host. Lobby-only members (`LobbyRole.LobbyOnly = 2`) are in lobby chat but are not session participants or spectators. Lobby `Player` members map to session `Player`; lobby `Spectator` maps to session `Spectator`.

### 3.2 Coordinates: local scenes vs overland

3DRPG is 3D-native; 2D clients consume a server-made projection. Three coordinate systems appear in the protocol:

#### A. Local-scene tactical grid (`GameSnapshotResponse`, entities, actions)

| Concept | Convention |
|---|---|
| Grid axes | `X` increases to the **right/east**; `Y` increases **down/south**. Rows in `TerrainRows`/`TerrainCodes` are indexed by `Y` from `0` to `Height-1`; characters in a row are indexed by `X` from `0` to `Width-1`. |
| Cell size | 5 feet per square (canonical grid). Distances are measured in **Chebyshev** steps (diagonal = 1 square = 5 ft) in combat/movement/range checks. |
| `Z` | **Elevation layer index** (integer), not feet. `0` = ground, positive = up, negative = down. Layers can be non-contiguous and connectors can connect arbitrary positions/layers. |
| `ElevationFeet` | Canonical floor elevation in feet for the active/current layer (`GameSnapshotResponse.ElevationFeet`, `SceneLayerSnapshotMessage.ElevationFeet`, `RunDiagnosticsResponse.ActiveElevationFeet`). |
| `CeilingHeightFeet` | Clear ceiling height in feet above the layer floor (`10` is the common default). Use it for 3D ceiling geometry/vertical clearance. |
| `ActiveZ` | The requested/current layer index. If a requested `ActiveZ` has no layer, the server falls back to the scene's first layer; the snapshot's `ActiveZ` tells you the actual layer used. |
| `LayerCount`, `LowestZ`, `HighestZ` | Local scene layer metadata; `0` / default when not in a local scene. |
| `DepthHints[].DropFeet` | Vertical drop from the active layer to the visible lower surface (`BelowZ`): difference of canonical floor elevations, in feet. |
| Vertical movement | Grid movement is one step along exactly one axis (`abs(Dx)+abs(Dy)+abs(Dz) == 1`). To move vertically, the destination cell must be reachable via a vertical connector (or rule-allowed traversal); ordinary `ExplorationMoveRequest`/`CombatMoveRequest` reject illegal moves. |
| Doors/traps/connections | Doors have `(X,Y,Z)`. Traps have `(X,Y,Z)` or `-1` when unplaced. Connectors link `From(X,Y,Z)` to `To(X,Y,Z)`. Exits/NPCs/merchants/loot carry coordinates (`-1` when unplaced). |
| Unexplored/unused scene coordinates | Local scene maps are not fog-filtered cell-by-cell; static scene features are party-shared. Creature visibility and hidden features/traps/secret doors are filtered/flagged separately (see Section 9). |

#### B. Overland map grid (`OverlandMapSnapshotMessage`, `OverlandCoordinateMessage`)

| Concept | Convention |
|---|---|
| Grid | 2D tile grid of `Width` × `Height` overland tiles, origin top-left (`X` east/right, `Y` south/down). |
| Tile size | `TileMiles` miles per tile (normally 6.0 for generated worlds). World sizes map to dimensions from Small up to Giant; read `Width`/`Height`/`TileMiles` from the snapshot rather than hardcoding. |
| Movement | One-action A* travel along passable tiles, or one-tile free exploration step (`OverlandExploreRequest` with Dx/Dy, 8-way). Diagonal steps cost `TileMiles * √2`. |
| Visibility | Only revealed/visited tiles are sent; unexplored tiles are omitted entirely. See Section 9. |
| Bearing | `QuestLocationMessage.BearingDegrees` is degrees clockwise from north (`0=N, 90=E, 180=S, 270=W`), computed as `atan2(dx, -dy)` normalized to `[0,360)`. `BearingLabel` is the nearest of `N, NE, E, SE, S, SW, W, NW`. |
| Overland position | `OverlandMapSnapshotMessage.PartyPosition` / `GameSnapshotResponse.OverlandPosition` / `OverlandActionResponse.Overland` are overland tile coordinates; do not confuse them with local grid `ActiveParty[].X/Y/Z`. |

#### C. Scene projection coordinates (`TerrainRows` / `TerrainCodes` / `DisplayRows`)

- `TerrainRows[y][x]` is the raw terrain symbol for layer `Z` at cell `(x,y)` (for `LayerSlice2D`/`Full3D` active slice) or the highest non-void surface (for `TopDown2D`).
- In `LayerSlice2D`, `TerrainRows` are **display rows**: drop-off cells (`:`) and connector glyphs are overlaid onto the raw layer rows. The raw per-layer terrain is available in `Layers[].TerrainRows` when `ProjectionMode == Full3D`.
- `TerrainCodes[y][x]` encodes movement cost/blocking for that same projected surface:
  - `.` — normal movement
  - `~` — difficult terrain (costs 2 grid steps / double movement)
  - `#` — blocks movement
- `SceneProjectionMode.TopDown2D` collapses all layers by picking the highest non-void surface at each `(X,Y)`; the snapshot still uses active-layer coordinates for doors/entities, so a 2D client using TopDown2D should treat `Z` fields as informational for elevation and resolve cells at `(X,Y)`.
- Connector glyphs `VerticalConnectors[].Glyph` on 2D slices: Stairs `<` (up) / `>` (down), Ramp `=`, Ladder `H`, Ledge `^` (up) / `v` (down), Pit/Chute `v`. In `Full3D`, connector `Glyph` is empty because full 3D clients use `Kind` + `From/To` coordinates instead.

### 3.3 Time

- `GameSnapshotResponse.ElapsedSeconds`, `OverlandActionResponse.ElapsedSeconds`, `SaveSlotMessage.ElapsedSeconds`, and `GameChatMessageEvent.GameElapsedSeconds` are **game-clock seconds elapsed since session start**, advanced only by game events/actions (combat rounds, exploration movement/travel, rests, spell durations). They are not wall-clock time.
- `TimestampUtcTicks`, `CreatedAtTicks`, `UpdatedAtTicks`, `UpdatedAtTicks`, `ExpiresAtUtcTicks`, `ClientUtcTicks`, `ServerUtcTicks` are **.NET UTC ticks**: integer count of 100-nanosecond intervals since `0001-01-01T00:00:00Z`. Convert to Unix epoch with `ticks / 10_000_000 - 62135596800` seconds, or use your language's .NET tick conversion. Do not treat them as Unix milliseconds.
- `PingRequest.clientUtcTicks` is echoed verbatim in `PingResponse.ClientUtcTicks`; `ServerUtcTicks` is the server's UTC tick clock at response creation. The reference TUI measures RTT locally around the request/response rather than trusting absolute clock offset.
- `GameRestStatusMessage` clock fields (`ActiveRestStartedSeconds`, `LastLongRestCompletedSeconds`, `NextLongRestAvailableSeconds`, `LongRestCooldownSeconds`) are **game-clock seconds**, not wall-clock seconds. The shared-time vote deadline `ExpiresAtUtcTicks` is wall-clock UTC ticks.

### 3.4 Currency, strings & content ids

- Currency amounts in protocol DTOs are **copper pieces (`cp`)** (`CurrencyCopper`, `PriceCopper`, `SellPriceCopper`, `CostCopper`, `BountyCopper`, `TotalCost`, etc.). `GameCharacterDetailResponse.Currency` returns a denomination breakdown keyed `cp`, `sp`, `ep`, `gp`, `pp`; SRD values are `1 sp = 10 cp`, `1 ep = 50 cp`, `1 gp = 100 cp`, `1 pp = 1000 cp` (`FromCopper` converts using these rates in platinum-first order). Use `CurrencyCopper` for prices/comparisons and format the denomination dictionary for display.
- String identifiers (content ids, item ids, spell ids, class ids, dialogue/node/choice ids, option ids, scene ids, theme/preset ids) are server-defined opaque strings; preserve case on send, compare case-insensitively where the handler documents it (most content references are case-insensitive), and never hardcode built-in campaign content ids unless your UI is specifically authoring for that pack. Fetch packs/settings/options from the server.
- Status strings (`DialogueStateResponse`, quest `Status`, `GameRestStatusMessage.ActiveRestKind`, `OverlandTileMessage.Visibility`, `SiteKind`, `RoadKind`, `CurrentLightLevel`, etc.) are human-readable server values documented in the catalog. Display them or map known literals; do not send arbitrary strings as enum substitutes when an integer contract exists.

---

## 4. Connection, Profiles, Social & Vault

### 4.1 Connecting and disconnecting

1. Open a TCP connection to the configured host/port. The server immediately starts its read loop; there is no greeting frame.
2. Send `CreateProfileRequest` or `AuthenticateProfileRequest` first (not strictly required for `ListContentPacksRequest`, but you need a returned `PlayerId` for everything else).
3. On socket close, the server treats the connection as disconnected:
   - If the connection was bound to a `PlayerId`, runtime presence becomes `Disconnected` (unless another connection for the same `PlayerId` is active, in which case see below).
   - Any pending autosave for that player's active session is flushed (`FlushAutosaveForPlayerAsync`).
   - Lobby membership is marked offline (`IsOnline=false`, `IsReady=false`) and starts a **90-second disconnect grace** timer. Other lobby members receive a tailored `LobbyStateUpdatedEvent`; if the player was in a session, a snapshot update/presence change is pushed.
   - Grace expiry (server idle monitor polls every 500 ms): the member is removed from the lobby via `LeaveLobby` rules (host migration pre-game; empty/playerless pre-game closes), and remaining members receive `LobbyStateUpdatedEvent` pushes. A session participant going offline stays in the session participant map (with `Disconnected` presence) until grace expiry or explicit leave; gameplay still allows reconnection within grace.
4. A TCP disconnect never sends a DTO by itself. Any in-flight client request may lose its response; retry with a new `RequestId` or re-query state after reconnecting.

**Connection identity binding details:**

- Each inbound request that has a non-empty `Guid PlayerId` property causes `TcpGameServer` to bind (or re-bind) that connection to that `PlayerId` *before* dispatch. If the connection was already bound to a different player, the old player is marked disconnected and the new one connected.
- `CreateProfileResponse.PlayerId` and `ProfileAuthenticatedResponse.PlayerId` also bind the connection after the response is produced.
- Multiple simultaneous connections may exist for the same `PlayerId` (for example a reconnect that overlaps a stale socket). Lobby/session lookups are keyed by `PlayerId`, and pushes go to every connection currently bound to a targeted `PlayerId`. Close stale connections cleanly to avoid duplicate pushes.
- Because binding is asserted by requests, send a consistent `PlayerId` after authentication. The reference client stores the authenticated profile and repeats its `PlayerId` in every request.

**Reconnect sequence (recommended):**

```text
TCP connect(host, port)
  │
  ├─ AuthenticateProfileRequest(username, password) ─▶ ProfileAuthenticatedResponse(playerId)
  │      (server automatically reconnects offline lobby member and pushes LobbyStateUpdatedEvent
  │       to all lobby members)
  │
  ├─ If previously in lobby: GetLobbyStateRequest(lobbyId) ─▶ LobbyStateUpdatedEvent
  ├─ If in session:          GetGameSnapshotRequest(gameId) ─▶ GameSnapshotResponse
  ├─ If in session:          GetGameChatRequest(gameId) ─▶ GameChatHistoryResponse
  └─ Continue request/response loop.
```

### 4.2 Profiles (`CreateProfileRequest`, `AuthenticateProfileRequest`)

There is no separate registration service; profiles are server-local SQLite rows.

| Request | Success response | Failure |
|---|---|---|
| `CreateProfileRequest { Username, Password, Avatar?, Color? }` | `CreateProfileResponse { PlayerId, Username, DisplayName, FriendTag }` | `LobbyErrorEvent` with code `invalid_username`, `invalid_password`, `username_taken`, or `io`. If the runtime returns null code, `invalid_profile` fallback. |
| `AuthenticateProfileRequest { Username, Password }` | `ProfileAuthenticatedResponse { PlayerId, Username, DisplayName, FriendTag }` | `LobbyErrorEvent` with code `invalid_credentials` or `io` (fallback `invalid_credentials`). |

Validation rules (server-enforced):

- Username: trimmed; 3–24 characters matching letters, digits, underscore, dot, or hyphen (`^[A-Za-z0-9_.-]{3,24}$`; SQLite uniqueness is case-insensitive). `DisplayName` is initialized to the cleaned username (same as username). `FriendTag` is a generated unique discriminator string; show it so other players can search/add you.
- Password: 4–128 characters, no control characters.
- `Avatar` and `Color` are optional strings; the server sanitizes/length-caps them (Avatar max 128, Color max 32). They are not returned in the auth DTOs.
- Auth does not return a token; store `PlayerId` and include it in all subsequent requests. See [Security & Trust Model](#29-security--trust-model).

### 4.3 Vault lifecycle (Character Vault)

The Character Vault is per-player persistent storage separate from campaign saves. Character creation (`CreationFinalizeRequest`) writes a new vault character as an **Original**. Clients can create an independent explicit **Copy** (`CopyVaultCharacterRequest`) at the source row's current version, or stage a fresh copy for a campaign; the source/source original stays untouched while the Copy gets its own history. Normal staging ("Play as Vault Character") imports the vault row into a campaign-local character carrying `VaultCharacterId` + `VaultBaseVersion`; campaign progress updates that vault row. Linked campaign characters automatically sync back to their vault character at level-up, manual save, autosave persistence (pre-save hook before writing the snapshot), and session leave/end (and through manual `SyncVaultCharacterRequest`): if the vault is still at the campaign copy's base version it fast-forwards to a new version; if the vault diverged (advanced/imported elsewhere) the server never overwrites it silently and instead creates a new vault **Branch** copy linked to the campaign character and notifies the player. Campaign saves remain authoritative on vault write failure (dirty state retries at later checkpoints); fork/campaign-only copies without a vault link are not synced. Saves record linked vault ids in metadata; copies/branches persist provenance (campaign/world/save and parent vault id), and deleting/cleaning a campaign save removes provenance-backed copy/branch rows whose source save is gone and that no remaining save references while keeping Original/standalone vault characters. Deleting a linked vault character requires `Unlink=true` (`vault_character_in_use` otherwise); unlink detaches active sessions/saves (campaign copies remain playable but stop syncing) before deleting all vault versions. `ListRecoverableVaultCharactersRequest`/`RecoverVaultCharacterRequest` can explicitly restore an unlinked or missing-vault campaign character from a session/save snapshot into the Vault as a new Original v1 and re-link the campaign copy.

| Message | Direction / dispatch | Result / notes |
|---|---|---|
| `ListVaultCharactersRequest { PlayerId }` | Dispatched | `VaultListResponse { PlayerId, Characters: VaultCharacterSummaryMessage[] }`. Summaries include `VaultCharacterId`, owner, name, class, species, level, `CurrentVersion`, created/updated ticks, plus campaign/world/save provenance (`CampaignId?`, `CampaignName?`, `WorldName?`, `SourceSaveId?`, `SourceSaveName?`), `OriginVaultCharacterId?`, `IsBranch`/`IsCopy`/`IsOriginal`/`IsOrphaned`/`IsLinked`, and `LinkedSaveNames[]` so clients can distinguish originals, explicit copies, branches, legacy pre-provenance rows (all role flags false; listing conservatively promotes the earliest-created roleless row per identity when no explicit original exists), and orphaned rows. Sorted most-recently-updated first; `CurrentVersion` is per vault row. `RequiredPackIds` is tracked internally but not included in the protocol summary. |
| `GetVaultCharacterRequest { PlayerId, VaultCharacterId, Version? }` | **Defined in protocol, not wired in runtime** | Currently returns `LobbyErrorEvent { Code = "unsupported_message" }` if sent. Do not rely on it; use vault list summaries and staging/import. |
| `DeleteVaultCharacterRequest { PlayerId, VaultCharacterId, Unlink? }` | Dispatched | If linked to active sessions/saves and `Unlink=false`, returns `LobbyErrorEvent { Code = "vault_character_in_use" }` with campaign/save details. With `Unlink=true` (or unlinked rows), detaches active sessions (`VaultCharacterId`/`VaultBaseVersion` cleared) and save snapshots/metadata, then deletes the vault row and versions, returning `VaultCharacterDeletedEvent { PlayerId, VaultCharacterId, Deleted, UnlinkedCampaignCopies }` (`Deleted=false` when not found/owned). |
| `CopyVaultCharacterRequest { PlayerId, VaultCharacterId }` | Dispatched | Creates a new Vault row (v1) with copied current character data and provenance `IsCopy=true`, `OriginVaultCharacterId=source`; returns `VaultCharacterCopiedEvent { PlayerId, SourceVaultCharacterId, Character }`. Failure `LobbyErrorEvent` lowercased vault code. |
| `ListRecoverableVaultCharactersRequest { PlayerId }` | Dispatched | Returns `ListRecoverableVaultCharactersResponse { PlayerId, Candidates: RecoverableVaultCharacterMessage[] }` for owned campaign characters in active sessions/saves whose vault row is missing or unlinked. |
| `RecoverVaultCharacterRequest { PlayerId, SourceKind, SourceId, CampaignCharacterId }` | Dispatched | Restores the selected campaign character snapshot as a new Vault Original (v1) with campaign provenance, re-links the active session or updates the save snapshot/metadata, and returns `VaultCharacterRecoveredEvent { PlayerId, CampaignCharacterId, SourceKind, SourceId, Character }`. Failure `LobbyErrorEvent` (`invalid_source`, `source_not_found`, `character_not_found`, `vault_character_exists`, lowercased vault code, `save_failed`). |
| `ImportVaultCharacterRequest { PlayerId, VaultCharacterId, CampaignCharacterId, Version? }` | Dispatched | Copies the vault character into a campaign-local character with the supplied `CampaignCharacterId`; response `ImportVaultCharacterResponse`. Failure `LobbyErrorEvent` with lowercased vault error code (`notfound`, `forbidden`, `conflict`, `corrupt`, `io`). In normal lobby play, explicit client import is unnecessary: `StartLobby` imports each staged vault character with a fresh campaign id. |
| `SyncVaultCharacterRequest { PlayerId, VaultCharacterId, BaseVersion }` | Dispatched | Finds the requesting player's active campaign character linked to `VaultCharacterId`, runs the same versioned vault sync (fast-forward or new branch on divergence), updates the campaign linkage in memory, logs a branch notice when branch-created, and returns `VaultCharacterSyncedEvent { VaultCharacterId, ResultVaultCharacterId, Version, BranchCreated }`. Failure `LobbyErrorEvent` (`vault_character_not_linked`, lowercased vault code, `io`). Automatic sync also runs at checkpoints/leave; a missing vault row auto-detaches the campaign copy as standalone instead of failing repeatedly. |

- `VaultCharacterId` may also be passed to `StartCharacterRepairRequest` (with optional `GameId` to repair a character already in a session; without `GameId` it loads/mutates the vault record).
- Lobby character staging (`AssignLobbyCharacterRequest`) enforces vault compatibility with the lobby's campaign/mod stack, including `AllowVaultImport`, `AllowedImportLevelRange`, required content packs, and content references; failures return `character_incomplete` or `vault_character_incompatible`.
- Vault characters staged into a lobby are copied at `StartLobby` using `Vault.ImportToCampaignAsync(player.PlayerId, vaultCharacterId, newGuid)`, so the campaign uses a new `CharacterId` while `OwnerId` is the player. Clients should read new ids from `GameSnapshotResponse` (`ActiveParty`, `Combat`) rather than assuming the vault id continues into the game.

### 4.4 Social / Friends / Profile Search

`PlayerId` is the owner/actor id in all social requests. There are no server-push friend notifications; each request returns an event/response directly to the caller. A `FriendRequestReceivedEvent` is currently the **direct response to the sender's** `SendFriendRequestMessage`; the recipient discovers the request via `ListPendingFriendRequestsRequest`.

| Request | Success response | Failure / notes |
|---|---|---|
| `SearchProfilesRequest { PlayerId, Query }` | `ProfileSearchResponse { PlayerId, Results: ProfileSearchResultMessage[] }` | Query trimmed; empty query returns no results; queries longer than 64 chars are truncated. Excludes the requester. Each result has `PlayerId`, `DisplayName`, `FriendTag`. |
| `SendFriendRequestMessage { PlayerId, TargetPlayerId }` | `FriendRequestReceivedEvent { FromPlayerId, ToPlayerId, CreatedAtTicks }` | `LobbyErrorEvent` code from SocialService (`self_request`, `profile_not_found`, `already_friends`, `request_pending`, `request_cap`, `blocked`) or fallback `friend_error`. |
| `ListPendingFriendRequestsRequest { PlayerId }` | `PendingFriendRequestsResponse { PlayerId, Requests: PendingFriendRequestMessage[] }` | Incoming requests include from-player id, display name, friend tag, created ticks. |
| `RespondFriendRequestMessage { PlayerId, FromPlayerId, Accept }` | `FriendListUpdatedEvent { PlayerId, Friends: FriendProfileMessage[] }` | Failure `LobbyErrorEvent` (`request_not_found`, `friend_error`, ...). On accept/decline, refreshes the caller's friend list; `FriendProfileMessage.Presence` is the integer `GamePresenceStatus` value. |
| `RemoveFriendMessage { PlayerId, FriendId }` | `FriendListUpdatedEvent` | No structured failure path in runtime; returns refreshed friend list. |
| `BlockPlayerMessage { PlayerId, TargetPlayerId }` | `FriendListUpdatedEvent` | Failure `LobbyErrorEvent` (`self_block`, `social_error`, ...). Blocking prevents whispers in either direction. |
| `ListFriendsRequest { PlayerId }` | `FriendListUpdatedEvent` | Refreshed list with presence status ints (`0 Online`, `1 Away`, `2 Disconnected`, `3 Reconnecting`; `Reconnecting` is client-local and never authoritative from the server). |

`PresenceUpdatedEvent` is defined in the protocol (player id, presence int, updated ticks) but is not emitted by the current runtime handlers; lobby/session snapshots and `FriendProfileMessage.Presence` are the live presence surfaces.

---

## 5. Character Creation & Repair

### 5.1 Character creation overview

Character creation is **server-driven**: the server owns the draft, valid choices, derived previews, and validation. A client should render from `CreationStepResponse` + `CreationPreviewMessage`, not hardcode class/species/background rules.

Drafts are keyed by `PlayerId` in server memory. They are not persisted across a server restart; restarting creation calls `CreationStartRequest` again. A draft can be created independently of a lobby/vault; finalization writes to the vault.

**Canonical creation flow:**

```text
CreationStartRequest { PlayerId }
  └─▶ CreationStepResponse (Step, StepNumber, StepName, Options, Prompt,
                            Min/MaxSelections, Metadata, Preview, CompletedSteps, IsComplete)

Loop while not at Review/complete:
  CreationChoiceRequest { PlayerId, Kind, ...fields for that Kind... }
    └─▶ CreationStepResponse          (selection accepted, draft updated/navigated)
        or CreationErrorResponse      (Code, Message; draft not advanced)

Optional helpers at any step:
  PreviewCreationRequest { PlayerId, Choice? }
    └─▶ PreviewCreationResponse { Success, Preview?, Code?, Message? }
        (Choice is a candidate CreationChoiceRequest previewed without committing)
  CreationRollScoresRequest { PlayerId }
    └─▶ CreationRollScoresResponse { Success, Scores, Code?, Message? }
        (only valid during AbilityScores step; rolls 4d6-drop-lowest server-side)
  CreationNameSuggestionsRequest { PlayerId }
    └─▶ CreationNameSuggestionsResponse { Success, Names, Code?, Message? }
        (content-aware suggested names, 6 returned)

When Step is Review and IsComplete/metadata canFinalize is true:
  CreationFinalizeRequest { PlayerId }
    └─▶ CharacterCreatedMessage { CharacterId, OwnerId, Name, Level, ClassId, ... }
        (stored in Vault; draft removed)

Abort:
  CreationCancelRequest { PlayerId } ─▶ CreationCancelledMessage { PlayerId }
```

### 5.2 Creation steps

`CreationStep` is sent as an integer (`CreationStepResponse.Step`, `CompletedSteps[]`, `CreationChoiceRequest.TargetStep`):

| Value | Step | Typical flow / notes |
|---:|---|---|
| 0 | `Class` | Choose class (`SelectClass` with class `Id`), then class skill choices (`SelectSkills` with `Ids[]`, count = class `SkillChoices`). The server advances from Class when skills are complete. |
| 1 | `Background` | Choose background (`SelectBackground` with `Id`). Background grants ability score increases and a feat. |
| 2 | `Species` | Choose species (`SelectSpecies` with `Id` and, if the species has `Lineages`, `SecondaryId` = chosen lineage id). |
| 3 | `AbilityScores` | Choose method and scores (see below). `CreationRollScoresRequest` is only allowed here. |
| 4 | `Equipment` | Choose one class equipment option and one background equipment option (`SetEquipment`, see field mapping). |
| 5 | `FeaturesAndLanguages` | Resolve one pending feature/language choice at a time (`SelectFeatureChoice`); the server reports the next pending choice via options/prompt/metadata (`choiceKey`, `choiceKind`, `choiceTitle`, `choiceIndex`, `choiceTotal`). |
| 6 | `Spells` | Choose cantrips, prepared/known level-1 spells, optional spellbook, and invocations (`SetSpells`). Non-spellcasting classes skip/automatically advance. |
| 7 | `Details` | Set alignment (`SetAlignment` with alignment option `Id`) and character name (`SetName` with `CharacterName` or `Id`). Options for Details are alignment ids; the server expects name via `SetName`. |
| 8 | `Review` | Final review; `CreationStepResponse{ IsComplete = true, Metadata["canFinalize"]="true" }`; call `CreationFinalizeRequest`. |

Steps may be skipped or revisited via navigation choices; do not assume a fixed linear sequence. Read `Step`, `StepNumber`, `CompletedSteps`, `IsComplete`, and `MinSelections`/`MaxSelections` from each `CreationStepResponse`.

### 5.3 `CreationChoiceRequest` field mapping by `Kind`

`Kind` is an integer `CreationChoiceKind` value:

| Value | Kind | Fields used |
|---:|---|---|
| 0 | `SetName` | `CharacterName` (server maps `CharacterName` into `Id` when `Id` is empty; if `Id` is non-empty it takes precedence as the name). `SecondaryId` optionally sets alignment (case/space/hyphen-insensitive enum name), but prefer `SetAlignment`. On the `Details` step, a successful `SetName` advances to `Review`; on other steps it just stores the name without advancing. |
| 1 | `SelectClass` | `Id` = class id. |
| 2 | `SelectSkills` | `Ids` = class skill ids (exact count from class, no duplicates; only valid during Class step). |
| 3 | `SelectSpecies` | `Id` = species id; `SecondaryId` = lineage id when species requires/offers lineages (required if species has lineages; disallowed if none). |
| 4 | `SelectBackground` | `Id` = background id. |
| 5 | `SetAbilityScores` | `AbilityScoreMethod` (0 `StandardArray`, 1 `PointBuy`, 2 `Rolled4d6`); `AbilityScores` dictionary keyed `"Strength"`, `"Dexterity"`, `"Constitution"`, `"Intelligence"`, `"Wisdom"`, `"Charisma"` = base scores; `BackgroundIncreases` dictionary keyed by ability name = background increase allocations. For `Rolled4d6`, `AbilityScores` may be null (server rolls immediately) or supplied from a previous roll preview. Standard array uses 15,14,13,12,10,8; point buy costs 8→0, 9→1, 10→2, 11→3, 12→4, 13→5, 14→7, 15→9. |
| 6 | `SetEquipment` | `ClassEquipmentOptionId` (or `Id` fallback) and `BackgroundEquipmentOptionId` (or `SecondaryId` fallback) — use the raw option ids from `CreationOptionMessage.Metadata["optionId"]` for the `class:`/`background:` options, not the display-prefixed option ids. |
| 7 | `SetSpells` | `Cantrips[]`, `PreparedSpells[]`, `Spellbook[]`, `Invocations[]` (all optional arrays; respect class limits from metadata/options). |
| 8 | `NavigateBack` | No other fields; moves to the previous available step, skipping non-interactive steps (such as fully resolved `FeaturesAndLanguages`, or `Spells` for non-spellcasting classes). |
| 9 | `NavigateToStep` | `TargetStep` = `CreationStep` integer. Only the current or an earlier step is allowed (`invalid_step` if targeting a later step or `Spells` for a non-spellcasting class); use `NavigateBack` for the previous step. |
| 10 | `SelectFeatureChoice` | `Id` = pending choice key (from metadata `choiceKey`) or empty; `Ids` = selected option ids (or `SecondaryId` fallback as a single id). The server validates against the next unresolved choice. |
| 11 | `SetAlignment` | `Id` = alignment option id (one of the alignment ids returned in the Details step options). This updates alignment only and does **not** advance steps; follow with `SetName` (or include `SecondaryId` on `SetName`) to advance from Details to Review. |

`CreationChoiceRequest` keys not used by a `Kind` are ignored; set unused optional fields to null/default. All choice requests require an active draft (`no_active_creation`) and generally validate step (`invalid_step`), option (`unknown_option`/`invalid_selection`), required picks (`invalid_selection`), and prerequisites (`missing_prerequisite`). Domain codes from the creation rules include `invalid_choice`, `name_required`, `ability_score_invalid`, `equipment_invalid`, `spell_invalid`, `unknown_option`, `missing_prerequisite`, `invalid_step`, `invalid_selection`.

### 5.4 Step metadata and preview

`CreationStepResponse` carries server-authored `Options`, `Prompt`, `MinSelections`, `MaxSelections`, `Metadata`, and a non-mutating `Preview` of the draft. Use options/metadata dynamically. Notable metadata keys:

- **Class:** options carry `hitDie`, `primaryAbility`, `skillChoices`, `skillOptions`; skill options carry `ability`.
- **Species:** options carry `details`, `speed`, `size`, `hasLineages`, `lineages`, `lineageLabels` (`id=Name|...`). Lineage choices appear as options after choosing a species with lineages.
- **Background:** options carry `abilityScores` and `feat`.
- **FeaturesAndLanguages:** step metadata carries `choiceKey`, `choiceKind`, `choiceTitle`, `choiceIndex`, `choiceTotal`.
- **AbilityScores:** metadata carries `abilityOrder`, `abilityScoreMethod`, `primaryAbility`, `baseScores`, `backgroundIncreases`, `backgroundAbilities`; options are the three method names.
- **Equipment:** options ids are prefixed `class:`/`background:`; metadata has `source`, `optionId`, `currencyCp`.
- **Spells:** metadata has `cantripChoices`, `preparedChoices`, `spellbookChoices`; spell options carry `level`, `school`.
- **Review:** metadata has `canFinalize: "true"`.

`CreationPreviewMessage` includes chosen identity fields, `HasAbilityScores`, final `AbilityScores`/modifiers, `HitDie`, `MaxHp`, `ProficiencyBonus`, `ArmorClass`, `Initiative`, `PassivePerception`, spell save DC/attack, skill previews (`SkillId`, `Name`, `Ability`, `Bonus`, `Proficient`, `Expertise`), weapon attack previews (`ItemId`, `WeaponName`, `AttackBonus`, `DamageSummary`, `Proficient`, `MasteryProperty`), equipment item ids, currency, languages, feature/feat/trait ids, spells, weapon masteries, and `IsComplete`.

`PreviewCreationRequest.Choice` is a full `CreationChoiceRequest`; the server ignores its `PlayerId` for draft lookup (the draft is resolved from the outer request `PlayerId`) and applies the candidate non-mutatingly.

`CreationFinalizeRequest`: requires an active draft in `Review` with a non-empty character name and all prerequisites complete; errors `no_active_creation`, `review_required`, or completion/storage failure (`completion_failed`, lowercased vault code). On success, returns `CharacterCreatedMessage` with the complete level-1 sheet summary (abilities, HP, AC, initiative, spellcasting, equipment, currency, feature/trait/feat ids) and stores the character in the Vault (`VaultCharacterId` equals created `CharacterId` recorded as `CharacterId`/`OwnerId` in the message).

### 5.5 Character repair

Incomplete characters (older/campaign-mismatched sheets, missing choices) can be repaired through a stepwise audit flow.

```text
StartCharacterRepairRequest { PlayerId, VaultCharacterId (or campaign CharacterId when GameId set), GameId? }
  └─▶ CharacterRepairStepResponse
       { VaultCharacterId, CharacterName, IsComplete, AutoAppliedSummaries,
         ChoiceKey?, ChoiceTitle?, ChoiceKind?, Prompt?, MinSelections, MaxSelections,
         RemainingChoices, Options: CreationOptionMessage[] }

While !IsComplete:
  SubmitCharacterRepairChoiceRequest { PlayerId, VaultCharacterId, ChoiceKey, Ids, GameId? }
    └─▶ CharacterRepairStepResponse (next missing choice or completion)
```

- `StartCharacterRepairRequest` audits the character, applies deterministic repairs automatically (summaries in `AutoAppliedSummaries`), and either returns `IsComplete=true` (after saving deterministic repairs back to vault/session) or the first missing choice.
- `SubmitCharacterRepairChoiceRequest` applies selected option ids; when complete it saves to the Vault or updates the active session character and autosaves. Errors are `LobbyErrorEvent` (`session_not_found`, `character_not_found`, `vault_not_found`, lowercased vault/social error, `vault_sync_failed`, `invalid_selection`).
- `CharacterRepairStepResponse` uses the same `CreationOptionMessage` option shape as creation.
- When this flow completes for a loaded session (`GameId` supplied), the character is updated in session state and saved; if it was only a Vault character, it is synced back to the Vault.

---

## 6. Content Packs, Load Order & World Export

For Content Pack authoring (manifests, JSON schemas, load order/overrides, `ContentPipeline`, procedural generator packs, and current tooling status), see the [Modding & Content Authoring Guide](modding-guide.md). This section documents only the protocol-visible requests, fields, and error behavior.

### 6.1 Content pack discovery

`ListContentPacksRequest { PlayerId, KindFilter?, CompatibleWithCampaignId? }` returns `ListContentPacksResponse`:

- `Packs` — `ContentPackSummaryMessage[]` with `Id`, `Name`, `Description`, `Kind` (`"base" | "campaign" | "mod"`), `Version` (SemVer), `MinEngineVersion?`, `ContentHash` (SHA-256), `Author?`, `IsBuiltIn`, `IsCompiled`, and campaign/mod metadata:
  - campaign extras: `WorldMode` (`"authored" | "procedural" | "hybrid"`), `StartingSceneId?`, `InitialWorldStateId?`, `WorldgenThemeIds[]`, `RecommendedLevelMin?`, `RecommendedLevelMax?`, `AllowVaultImport`, `Tags[]`, `WorldgenPresets[]` (`WorldgenPresetMessage { Id, Name, Description, ThemeId, Seed? }`).
  - mod extras: `DependencyIds[]`, `CompatibleWorldModes[]` (empty = unrestricted), `TargetCampaignIds[]` (empty = universal unless dependency-restricted).
- `KindFilter` is matched case-insensitively against the pack kind name (`"base"`, `"campaign"`, `"mod"`). `CompatibleWithCampaignId` filters only mod packs to those compatible with the named campaign/generator pack; campaigns/base are unaffected by that filter.
- Response also returns server storage paths (`DataDirectory`, `SavesDirectory`, `PacksDirectory`, `ExportsDirectory`) for diagnostics/UI, not as a request parameter contract.

For a new lobby: call `ListContentPacksRequest` to populate Campaign/Generator and compatible Mod choices; `"endless-frontier"` is the procedural generator campaign, `"watchtower-frontier"` is the authored tutorial campaign. Do not assume the server started from repository `Content/`; always use pack summaries and load-order validation.

### 6.2 Load-order validation

`ValidateLoadOrderRequest { PlayerId, CampaignId?, ModPackIds[] }` → `ValidateLoadOrderResponse { Valid, Fingerprint?, Warnings[], Errors[] }`.

- Composes `Base Rules → Campaign → ordered Mods` (last loaded wins) and validates cross-references/domain rules.
- `Warnings` describe whole-record overrides/removals (`"pack overrides ContentType/RecordId from pack"` / `"pack removes ..."`).
- `Errors` are `"code: message"` strings from pack composition (`missing_base_pack`, `missing_campaign`, `invalid_campaign_kind`, `missing_mod`, `invalid_mod_kind`, `missing_dependency`, `incompatible_mod_campaign`, and content validation errors).
- `Fingerprint` is the composed load-order fingerprint (also used in save metadata and content-fingerprint comparisons). A blank `CampaignId` can compose Base-only/fallback content; for lobby creation the runtime defaults to `endless-frontier` when it is registered and no campaign is specified.

### 6.3 Importing and uninstalling packs

| Request | Response | Notes |
|---|---|---|
| `ImportContentPackRequest { PlayerId, FileName, ArchiveBytes }` | `ImportContentPackResponse { Success, Pack?, Code?, Message, Warnings[] }` | Requires `PlayerId != Guid.Empty` (else `Code="unauthorized"`). `FileName` must end with `.3drpgpack`; raw ZIP bytes max 64 MiB (`archive_empty`, `archive_too_large`, `invalid_extension`, `packs_dir_unconfigured`). Validates archive safety (path traversal/zip limits), manifest (`invalid_manifest`), rejects base-kind (`cannot_import_base`). Missing dependencies/incompatible mods are warnings on import; non-dependency composition errors fail with their code. Installs under user packs `campaigns/` or `mods/`. |
| `UninstallContentPackRequest { PlayerId, PackId, Force }` | `UninstallContentPackResponse { Success, PackId, ReferencingSaveIds[], Code?, Message }` | Requires `PlayerId != Guid.Empty` (`unauthorized`). `pack_not_found`, `cannot_uninstall_builtin`, `pack_referenced_by_saves` (with `ReferencingSaveIds` unless `Force=true`). Removes installed archive/directory and refreshes the registry. |

These operations mutate the server's shared pack registry; other clients should refresh `ListContentPacksRequest` afterward. There is no push event for registry changes.

### 6.4 Procedural world export

`ExportProceduralWorldRequest` materializes a procedural world as a deterministic authored campaign `.3drpgpack`:

| Field | Meaning |
|---|---|
| `PlayerId` | Requester; non-empty required. For an active session, must be the session host. |
| `GameId` | Active game id to export; if both `GameId` and `SaveId` are empty, resolves the caller's active session. |
| `SaveId` | Export from a saved slot without resuming; cannot be combined with `GameId` (`ambiguous_source`). |
| `PackId?` | 1–64 chars lowercase ASCII letters/digits/hyphens, starts alphanumeric. |
| `PackVersion?` | SemVer string (default `1.0.0`). |
| `FileName?` | Plain filename inside server exports directory; `.3drpgpack` appended if missing; max 180 chars; no separators/traversal. |
| `Overwrite` | Whether to replace an existing archive (`already_exists` otherwise). |
| `InstallInPackRegistry` | If true, imports the produced archive into the server pack registry after writing it. |

Success response `ExportProceduralWorldResponse` includes `Success=true`, `SourceKind` (`"active"` or `"save"`), `GameId`, `SaveId?`, `WorldName`, `PackId`, `PackVersion`, server `ArchivePath`, `ArchiveFileName`, `ArchiveHash` (lowercase SHA-256), `ArchiveSizeBytes`, deterministic `ArchiveBytes` (so clients can save a local copy), manifest name/description, counts (`SceneCount`, `FactionCount`, `JurisdictionCount`, `EconomyPolicyCount`, `MerchantCount`, `DialogueCount`, `WorldNpcCount`, `EncounterTableCount`), `Installed`, `InstalledPack?`, `InstallCode?`, `InstallMessage`, `Warnings[]`, `Errors[]`.

Failure uses `Success=false` with `Code`/`Message`/`Warnings`/`Errors`; codes include `unauthorized`, `ambiguous_source`, `session_not_found`, `forbidden`, `not_procedural_world`, `invalid_pack_id`, `invalid_version`, `invalid_file_name`, `already_exists`, `write_failed`, `save_not_found`, `pack_composition_failed`, `export_failed`, or an export validation issue code.

---

## 7. Lobbies & Session Start

### 7.1 Lobby model and enum values

`LobbyStateMessage` is the core lobby snapshot:

| Field | Meaning |
|---|---|
| `LobbyId`, `JoinCode` | Lobby identifiers. |
| `Status` | `LobbyStatus` int: `0 PreGame`, `1 InGame`, `2 Closed`. Closed lobbies are removed from `LobbyService`. |
| `Settings` | `LobbySettingsMessage` — see below. |
| `Members` | `LobbyMemberMessage[]` in join order: `PlayerId`, `DisplayName`, `Role` (`0 Player`, `1 Spectator`, `2 LobbyOnly`), `IsReady`, `IsHost`, `IsOnline`, `JoinOrder`, `StagedCharacterId?`, `FollowCharacterId?`, plus denormalized staged character summary (`StagedCharacterName/ClassId/SpeciesId/Level`), and `PresenceStatus` (`GamePresenceStatus`: `0 Online`, `1 Away`, `2 Disconnected`). |
| `ActiveGameId` | Set once started and mapped: the running game id. |
| `RecentChat` | Up to the last 20 `LobbyChatMessageEvent` messages visible to the viewer's role. |

`LobbySettingsMessage`:

| Key | Field | Notes |
|---:|---|---|
| 0 | `Name` | 1–64 chars required. |
| 1 | `Visibility` | `0 Public` (listed), `1 FriendsOrInvite` (invite required to join), `2 Private` (invite required unless a non-empty password is supplied). |
| 2 | `MaxPlayers` | 1–6 (default 6). |
| 3 | `MaxSpectators` | 0–64 (default 16). |
| 4 | `Password?` | Optional; max 128 chars; checked by server; echoed in settings to members (do not display). |
| 5 | `SceneId?` | Optional starting scene override for authored campaigns (ignored/unused for procedural campaigns, which start in the generated starting settlement). |
| 6–9 | Rule variants | `MulticlassingEnabled`, `MilestoneLeveling`, `EncumbranceVariant`, `WeightlessCoins` (all default false). |
| 10 | `WorldCreation` | `WorldCreationSettingsMessage` (see below). |
| 11 | `ResumeSaveId?` | Set for Co-op Resume Lobbies; locks save/campaign/mods and disables host transfer. |

`WorldCreationSettingsMessage`:

| Key | Field | Notes |
|---:|---|---|
| 0 | `CampaignId?` | Campaign/generator pack id; if blank and a campaign is registered, runtime defaults to `endless-frontier` for new lobbies. |
| 1 | `ModPackIds?` | Ordered mod pack ids (non-empty entries). |
| 2 | `WorldName?` | Max 80 chars; optional name for a procedural world. |
| 3 | `WorldgenThemeId?` | Must be supported by selected campaign's `WorldgenThemeIds` when campaign declares a theme list. |
| 4 | `WorldSeed?` | Optional fixed seed (`ulong?`); blank lets server roll a random seed for procedural worlds (or preset fixed seed if configured). Explicit seeds are visible to lobby members. |
| 5 | `WorldgenPresetId?` | Must be one of campaign `WorldgenPresets` if campaign declares presets (only validated when non-empty). |
| 6 | `WorldSize` | `0 Small`, `1 Medium` (default), `2 Large`, `3 ExtraLarge`, `4 Giant`. |
| 7 | `Options?` | `WorldGenerationOptionsMessage` slider overrides; null fields use generator defaults. |

`WorldGenerationOptionsMessage` valid bounds (server validates when supplied):

| Field | Bounds / default semantics |
|---|---|
| `WaterCoverage` | `[0.0, 0.70]` |
| `TemperatureBias`, `MoistureBias` | `[-1.0, 1.0]` |
| `Ruggedness`, `RiverDensity`, `SettlementDensity`, `SiteDensity`, `RoadDensity`, `MonsterAbundance`, `WildlifeAbundance`, `HazardIntensity` | `[0.0, 1.0]` |
| `MaxDangerTier` | `[1, 20]` |
| `MultiClimateWorld` | bool? (null = default) |
| `FactionCount` | clamped/accepted `2–12` (`WorldGenerationOptions.MinFactionCount`/`MaxFactionCount`); outside bounds returns `invalid_worldgen_options`. |

Lobby settings validation errors are returned as `LobbyErrorEvent` (via lobby operations) with codes `invalid_world_size`, `invalid_worldgen_options`, `missing_campaign`, `invalid_campaign_kind`, `invalid_worldgen_theme`, `invalid_worldgen_preset`, `missing_mod`/`invalid_mod_kind`/`incompatible_mod` from compatibility checks, or generic `lobby_error` / `invalid_lobby` for structural validation failures (name length, player/spectator bounds, oversized password, blank mod id, world name > 80).

### 7.2 Roles, visibility, membership and authority rules

| Operation | Request | Who / when / constraints | Response / failure |
|---|---|---|---|
| Create lobby | `CreateLobbyRequest { PlayerId, DisplayName, Settings }` | Any player id; creator becomes `Player`, host, ready=false, online=true. | `LobbyStateUpdatedEvent` or `LobbyErrorEvent` (`lobby_error`, settings validation codes). |
| Join lobby | `JoinLobbyRequest { PlayerId, LobbyId?, JoinCode?, DisplayName, Role, Password? }` | If `LobbyId` non-empty, join by id; otherwise join by `JoinCode` (case-insensitive, 6 chars). Validates lobby active/not closed, not banned, not already member, non-empty display name, visibility/invite/password, in-game role restriction (Players cannot join after start; Spectator/LobbyOnly can), and capacity. | `LobbyStateUpdatedEvent` or `LobbyErrorEvent` (`lobby_not_found`, `join_rejected`, settings/compat errors). |
| List public lobbies | `ListPublicLobbiesRequest { PlayerId }` | Any. Returns active public lobbies sorted by name. | `PublicLobbyListResponse { PlayerId, Lobbies }`; players need not be members. |
| Get lobby state | `GetLobbyStateRequest { PlayerId, LobbyId }` | Member only. | `LobbyStateUpdatedEvent` or `lobby_not_found`/`not_a_member`. |
| Leave lobby | `LeaveLobbyRequest { PlayerId, LobbyId }` | Member. Removing the last member or leaving a pre-game lobby with no Players closes it; pre-game host leaving migrates host to longest-present Player (`JoinOrder`). | `LobbyStateUpdatedEvent` or `LobbyClosedEvent { LobbyId }` (if closed) or `lobby_error`. |
| Update settings | `UpdateLobbySettingsRequest { PlayerId, LobbyId, Settings }` | Host only, pre-game only. If settings changed, all Players' readiness resets. | `LobbyStateUpdatedEvent` or `lobby_error`/validation code. |
| Change role | `SetLobbyRoleRequest { PlayerId, LobbyId, TargetPlayerId, Role }` | Host or the member themselves. Host must remain Player. After game start, only LobbyOnly → Spectator is allowed (by target or host). Capacity checked. Role change resets readiness. If target becomes Spectator in-game they become a session spectator; LobbyOnly is removed from session participants. | `LobbyStateUpdatedEvent` or `lobby_error`. |
| Set ready | `SetLobbyReadyRequest { PlayerId, LobbyId, Ready }` | Pre-game only, Player role only, must be online. | `LobbyStateUpdatedEvent` or `lobby_error`. |
| Stage character | `AssignLobbyCharacterRequest { PlayerId, LobbyId, TargetPlayerId, CharacterId? }` | Host or the Player themselves; target must be a Player; pre-game only. Not another Player's staged character. CharacterId validated for target's vault: incomplete characters rejected (`character_incomplete`) after repair guidance; deterministic repairs auto-applied and synced; lobby pack compatibility checked (`vault_character_incompatible`). Changing staged character resets target readiness. Null clears staging. | `LobbyStateUpdatedEvent` or error (`character_incomplete`, `vault_character_incompatible`, `lobby_error`). |
| Spectator follow | `SetFollowTargetRequest { PlayerId, LobbyId, TargetPlayerId, FollowCharacterId? }` | Host or the spectator themselves; target must be Spectator. Pre-game any/null; in-game non-null must be an active party character id (validated by `LobbyService.SetFollowTarget`). | `LobbyStateUpdatedEvent` or `lobby_error`. Note: current snapshots are tailored by controlling ownership/role, not by a special follow filter (spectators see the active-party visibility union); follow target is used by clients for focus. |
| Start game | `StartLobbyRequest { PlayerId, LobbyId, ActivePartyCharacterIds? }` | Host only, pre-game. At least one Player; all Players online & ready; each Player has staged character; staged ids distinct; optional `ActivePartyCharacterIds` must be non-empty and a subset of staged ids (if omitted defaults to staged characters in Player list order). The current session factory imports every lobby Player's staged character in join order; the optional list is validated/stored as the lobby's active-party hint. | `LobbyStartedEvent { Lobby, GameId, SaveId }` or `lobby_error`; if lobby rules pass but session creation returns null, `LobbyStartedEvent` can have `GameId = Guid.Empty` and empty `SaveId` (check `GameId`). |
| Kick member | `KickLobbyMemberRequest { PlayerId, LobbyId, TargetPlayerId }` | Host only; cannot kick self; target banned from lobby. In-game kick removes session participant, updates shared-time vote eligibility, adds system notice, pushes snapshots. | `LobbyStateUpdatedEvent` or `lobby_error`. |
| Transfer host | `TransferLobbyHostRequest { PlayerId, LobbyId, TargetPlayerId }` | Host only, pre-game only, target must be Player, not self; forbidden in Resume Lobby. | `LobbyStateUpdatedEvent` or `lobby_error`. |
| Invite | `InviteToLobbyRequest { PlayerId, LobbyId, InviteeId }` | Any current lobby member; records invite for `InviteeId` so they can bypass FriendsOrInvite/Private + password requirements once. No direct push to invitee; share the lobby id/join code out of band. | `LobbyStateUpdatedEvent` or `lobby_error` (`lobby_not_found`, `not_member`). |
| Lobby chat | `LobbyChatRequest { PlayerId, LobbyId, Channel, Text }` | Member. Channel `Lobby=0` all members; `Party=2` Player role only; `Observer=1` Spectator or LobbyOnly only. Text sanitized, max 500 chars, 20 messages/min/member. | `LobbyChatMessageEvent` or `chat_rejected`. |

Additional lobby membership details:

- **Bans** are in-memory (`LobbyState.Banned`, not sent in `LobbyStateMessage` explicitly; banned players receive `join_rejected: "Player is banned from this lobby."`).
- **Host migration** on pre-game host leave/disconnect-expiry picks the remaining Player with the lowest `JoinOrder`. In-game host leave is handled by session `LeaveGameRequest` (see Section 8.7), not merely `LeaveLobbyRequest`.
- **Duplicate membership**: a player already a lobby member gets `join_rejected` on join; the service stores lobbies in memory and looks up a player's lobby by membership.
- **Global server lobby state**: a player may be in at most one lobby in practice; `FindLobbyForPlayer` returns the first active lobby containing the player.

### 7.3 Lobby chat visibility & push behavior

- Lobby chat messages are stored with `MessageId`, `LobbyId`, `SenderId`, `SenderName`, `SenderRole`, `Channel`, sanitized `Text`, `GameElapsedSeconds` (0 pre-game, session clock in-game), and UTC timestamp ticks. History limit is 100 messages per lobby; `LobbyStateMessage.RecentChat` returns the last 20 visible messages for the viewer.
- Channel visibility (server-enforced in `GetChatHistory`): `Player` members see `Lobby (0)` and `Party (2)`; `Spectator`/`LobbyOnly` members see `Lobby (0)` and `Observer (1)`. Everyone can send to `Lobby`; Player-role can send to `Party`; Spectator/LobbyOnly can send to `Observer`. Unauthorized sends return `chat_rejected`.
- Text is trimmed and control characters except `\n` and `\t` are removed; empty or over-500 messages fail with `chat_rejected`; per-sender rolling minute limit is 20 messages in lobby chat and 20 in in-game chat (separate stores; shared-time chat also counts for presence activity).
- When a member sends `LobbyChatRequest`, the sender receives a direct `LobbyChatMessageEvent`; other lobby members receive a **pushed tailored `LobbyStateUpdatedEvent`** whose `RecentChat` includes the new message. The server does not push `LobbyChatMessageEvent` to peers for lobby chat. (By contrast, in-game party/whisper chat pushes `GameChatMessageEvent`; see Section 16.)
- `LobbyStateMessage` is tailored per viewer for `RecentChat` visibility. Presence/role/readiness changes and reconnect/grace events push tailored `LobbyStateUpdatedEvent` to all online members (via `BroadcastMutationAsync` after successful lobby requests and `OnLobbyStateChanged` from runtime presence updates).
- Some lobby requests return `LobbyStateUpdatedEvent` directly to the caller, and the server also pushes tailored updates to other members. Deduplicate by `LobbyId`/member list/chat `MessageId` and always apply the latest authoritative lobby snapshot.

### 7.4 Lobby start → session creation

On a successful `StartLobbyRequest`:

1. `LobbyService.StartGame` validates readiness/roles/staged characters, sets `Status = InGame`, and invokes the runtime's session factory.
2. The runtime resolves the lobby's campaign + ordered mods into immutable per-session effective content (using the Pack Registry when packs are registered, otherwise built-in content), binds `CampaignId`/`CampaignVersion`/`CampaignHash`/`ModPackIds`.
3. For a **new** session:
   - Each `Player` member's staged vault character is imported into a fresh campaign-local copy (`CharacterId` new, `OwnerId` = that player). Active party order follows lobby `Players` join order. If a Player lacks a staged character, session creation fails and `StartLobby` returns `lobby_error`.
   - **Procedural campaign** (`campaign.worldMode == "procedural"`, e.g. `endless-frontier`): selects theme (explicit → preset → campaign first theme), seed (explicit → preset seed → random), worldgen options (with requested `WorldSize`), generates the deterministic overland map and starting settlement, starts the session in the starting settlement scene (`scene-{siteId}`), initializes overland position/fog/discovered starting sites, and starts with `GameViewMode.LocalScene` in that settlement. The session is also autosaved immediately. Clients should normally call `PreviewProceduralWorldRequest` first (read-only; returns the effective/rolled seed and ranked `StartingSiteOptionMessage[]` candidates from actual generated settlements), let the player/host choose a candidate, then set `WorldCreation.WorldSeed` and `WorldCreation.StartingSiteId` before starting the lobby. `StartingSiteId` designates that existing generated settlement via `OverlandMap.WithStartingSite`; it never synthesizes or pastes a custom start. If no candidate is eligible, the client can show less-ideal generated settlements or explicitly regenerate with a new seed. The chosen site id is persisted in `ProceduralWorldState.StartingSiteId` (save schema v11) and reapplied on load/export.
   - **Authored campaign** (e.g. `watchtower-frontier`): starts in `LobbySettings.SceneId` if supplied and valid, otherwise campaign `StartingSceneId`; applies initial world state; starts configured `startingQuestIds` (and auto-tracks first if none tracked); places party near scene spawn; may trigger authored encounters; no overland map (`ViewMode` always `LocalScene`). `worldMode` `"hybrid"` is reported in pack metadata, but the current runtime session factory treats only `"procedural"` as generated overland and otherwise uses the authored path.
   - Creates `GameSession` with `GameId = state.GameId`, a save slot id (for new sessions the `GameId` string format, `SaveId` in `LobbyStartedEvent`), host = lobby host, and registers session participants from lobby roles (Player→Player, Spectator→Spectator; LobbyOnly excluded).
4. The host receives `LobbyStartedEvent` with the updated `Lobby` (`Status=InGame`, `ActiveGameId=GameId`), `GameId`, `SaveId`. Other lobby members receive the same event pushed (excluding the requesting host connection). **If lobby rules passed but `CreateSessionFromLobby` returned null (for example a staged character import/content validation failure), the response/push is still `LobbyStartedEvent` with `GameId = Guid.Empty` and empty `SaveId`.** Clients must check `GameId != Guid.Empty` before transitioning to gameplay and treat empty as a failed start needing recovery/leave.
5. Clients then call `GetGameSnapshotRequest { PlayerId, GameId, ProjectionMode?, ActiveZ? }` to fetch their tailored snapshot. The session's starting snapshot is not included in `LobbyStartedEvent`.

### 7.5 Co-op resume lobbies

`LoadGameRequest` with `ResumeAsLobby=true` (host only; save must be owned by caller, not already in use) creates a **Resume Lobby** pre-locked to the save:

- Lobby name `"Resume: {display name}"`, visibility `FriendsOrInvite`, `MaxPlayers = max(1, loaded active party count)`, `SceneId = loaded scene`, world creation settings copied from save metadata (`CampaignId`, saved/override mods, `WorldName`, `WorldgenThemeId`, `WorldSeed`, `WorldgenPresetId`), `ResumeSaveId = request.SaveId`.
- Response is `LobbyStateUpdatedEvent` (not `GameRestoredEvent`) containing the Resume Lobby; friends join the lobby, ready up, and host calls `StartLobbyRequest`. Starting creates the restored session from the save (`CreateResumedSessionFromLobby`), validates host ownership and save not in use, restores procedural runtime/scene if applicable, and emits `LobbyStartedEvent`.
- Host role cannot be transferred in a Resume Lobby (`TransferLobbyHostRequest` rejects). Save ownership remains with the original host; only that host may start/resume.
- To load directly into a live session without a lobby, use `LoadGameRequest{ ResumeAsLobby=false }` → `GameRestoredEvent` (Section 15).

---

## 8. Game Session Model, Snapshots & Projection

### 8.1 Session participants and roles

- A running session is identified by `GameId` (the `Transition` state's `GameState.GameId`).
- Session participants are registered when the lobby starts or when a player joins an in-game lobby as Spectator (`JoinLobbyRequest` while `Status=InGame`, role Spectator). A LobbyOnly member is removed/not present in the session.
- `GetGameSnapshotRequest` includes `SessionParticipants: GameSessionParticipantMessage[]` sorted by role (Players first), then lobby join order, then display name; each has `PlayerId`, `DisplayName`, `Role` (`0 Player`, `1 Spectator`), `PresenceStatus`, `IsHost`. A participant may be both Player-role and host.
- **Pre-dispatch session checks (`TryBuildPreDispatchRejection`)** run for requests with a non-empty `GameId` when the requester is in the participant map for that game. They are enforced before the handler and return `LobbyErrorEvent`:
  1. **Spectators** may only send a small read-only set: `GetGameSnapshotRequest`, `GetRunDiagnosticsRequest`, `LeaveGameRequest`, `PingRequest`, `GameChatRequest` (whisper only; Party sends are rejected in handler), `GetGameChatRequest`, `SetPresenceRequest`. Any other request gets `not_a_player` (`"Spectators are read-only observers and cannot perform that action."`).
  2. While a **shared-time vote** is pending, only these requests are allowed: `GetGameSnapshotRequest`, `GetCharacterDetailRequest`, `VoteSharedTimeActionRequest`, `CancelSharedTimeActionRequest`, `LeaveGameRequest`, `SaveGameRequest`, `GetQuestJournalRequest`, `SetTrackedQuestRequest`, `GetOverlandMapRequest`, `GetRunDiagnosticsRequest`, `OverlandTravelPreviewRequest`, `GetMerchantInventoryRequest`, `GetFactionsAndBountyRequest`, `GetLevelUpOptionsRequest`, `PreviewLevelUpRequest`, `PingRequest`, `GameChatRequest`, `GetGameChatRequest`, `SetPresenceRequest`. Everything else gets `shared_time_pending`. (Read-only lookups that are not in this list still fail while a vote is pending.)
  3. A **Player-role** participant whose controlled character is missing/empty gets `no_controlled_character` for every request except the optional/read-only set: `GetGameSnapshotRequest`, `GetCharacterDetailRequest`, `SaveGameRequest`, `VoteSharedTimeActionRequest`, `CancelSharedTimeActionRequest`, `LeaveGameRequest`, `GetQuestJournalRequest`, `SetTrackedQuestRequest`, `GetOverlandMapRequest`, `GetRunDiagnosticsRequest`, `OverlandTravelPreviewRequest`, `GetMerchantInventoryRequest`, `GetFactionsAndBountyRequest`, `GetLevelUpOptionsRequest`, `PreviewLevelUpRequest`, `PingRequest`, `GameChatRequest`, `GetGameChatRequest`, `SetPresenceRequest`.
- A Spectator's controlled-character resolution is absent; snapshot tailors use the active-party visibility union (Section 9). A player with an active character controls the first active party member they own (`OwnerId == PlayerId`). Many read/inventory requests allow an optional `CharacterId` for owned active members.
- **Host authority**: the host is determined by lobby `IsHost` or `session.HostPlayerId`. Host-gated operations: manual `SaveGameRequest` (host + Player role), host-gated diagnostics fields, active-session world export, some lobby host controls. Host leaving the session ends it for all participants (`LeaveGameRequest` behavior below).

### 8.2 Request lifecycle in a session

A representative mutation flow:

```text
Client A sends ExplorationMoveRequest { PlayerId=A, GameId=G, Dx=1, Dy=0, Dz=0 }
  │
  ├─ TcpGameServer bound A's connection to PlayerId A, unpacks request
  ├─ runtime.HandleAsync:
  │    pre-dispatch checks (spectator / shared-time / controlled character)
  │    handler mutates authoritative state, builds GameSnapshotResponse for A
  │    response tailored by rebuilding snapshot for requester A
  ├─ Server sends GameActionResponse (RequestId = A's request id) to A
  └─ BroadcastMutationAsync: if Success and Snapshot.GameId != empty,
       for every other session participant (Player and Spectator):
         rebuild a tailored snapshot for that participant's observer visibility
         push GameSnapshotResponse with RequestId = Guid.Empty to their connections
```

Important consequences:

- The **sender does not receive a duplicate pushed snapshot** for its own successful action/management request; the response snapshot is its update. Other participants receive pushes.
- **Automatic peer snapshot broadcast is driven by `TcpGameServer.BroadcastMutationAsync` and is intentionally narrow in the current server:**
  - Successful `GameActionResponse` (`Success == true` and `Snapshot.GameId != Guid.Empty`) — all exploration actions, combat actions, merchant trades, rest/vote/cancel mutations, `UseItemRequest`, `UseCharacterOptionRequest`, etc. — pushes tailored `GameSnapshotResponse` to every other session participant (Players and Spectators, excluding the sender's connection).
  - Successful `GameCharacterManagementResponse` (`Success == true` and `Snapshot.GameId != Guid.Empty`) — prepared spells, attunement, drop item — does the same.
  - Failed responses (`Success == false`) do **not** push snapshots to peers.
  - `GameInventoryActionResponse` (equip/unequip/container operations), `DialogueStateResponse`, `QuestJournalResponse`, `OverlandActionResponse`, `OverlandTravelPreviewResponse`, `MerchantInventoryResponse`, `GameInventoryActionResponse`, `LevelUpOptionsResponse`, `LevelUpPreviewResponse`, and `GameSnapshotResponse` queries do **not** automatically push snapshots to peers. They return the refreshed snapshot only to the requester.
  - In addition, `NotifyGameSnapshot` pushes tailored `GameSnapshotResponse` to **all** session participants (including the triggering client) for selected non-action events: player connect/disconnect presence changes, in-game lobby joins, kicks, leave (non-ending), shared-time vote timeout/participant-unavailable updates, and similar membership/roster changes. See `GameServerRuntime.NotifyGameSnapshot` call sites: join, presence change, leave, shared-time expiry/unavailable, kick.
  - Lobby lifecycle events, lobby chat, and in-game chat have their own push rules (Sections 7.3 and 16).
- **Peer sync guidance:** Do not assume every state mutation reaches peers immediately through a push. For co-op clients that need to observe non-broadcast changes (dialogue/quest/overland/inventory/level-up/detail changes by other players), poll `GetGameSnapshotRequest` on a modest interval or after relevant chat/system notices, and always refresh after any `LobbyStateUpdatedEvent`/`GameSnapshotResponse` push. After your own non-broadcast mutation, use the snapshot/detail in your response; re-query the relevant detailed endpoint (for example `GetCharacterDetailRequest` or `GetMerchantInventoryRequest`) when you need detail refreshed.
- **Snapshot rebuild on response:** `TailorSnapshotResponseForRequester` rebuilds snapshots for the requesting player for `GameActionResponse`, `GameCharacterManagementResponse`, `DialogueStateResponse`, `QuestJournalResponse`, and `OverlandActionResponse`. For `GetGameSnapshotRequest`, the handler already builds for the player. For peer pushes, `PushTailoredSnapshotAsync` calls `BuildGameSnapshotForPlayer(template.GameId, playerId, template.ProjectionMode, template.ActiveZ)` per recipient. This rebuilds observer-specific visibility for the recipient but **keeps the template's `ProjectionMode` and `ActiveZ`**; it does not substitute each peer's controlled-character Z. A client that needs a different layer/projection must issue its own `GetGameSnapshotRequest` with its preferred `ActiveZ`/`ProjectionMode`.
- `GameActionResponse` includes `Success`, `Message`, `Snapshot`; failed actions also include refreshed snapshot. There is no `Code` field on `GameActionResponse`; use `Message` and your own preconditions/UI. Structured codes are only on `LobbyErrorEvent` and a few specialized responses.
- **Other push triggers (`SessionEventProduced`)**:
  - Server-authored system notices (`GameChatMessageEvent` with `Channel=System`, `SenderName="System"`, `SenderRole=2`, `IsSystem=true`) broadcast to **all session participants** including spectators and the triggering connection (if any).
  - `NotifyGameSnapshot` pushes tailored `GameSnapshotResponse` to all session participants (including sender) for selected membership/roster/shared-time events described above.
  - Autosave events (`AutoSaveStartedEvent`, `AutoSaveCompletedEvent`, `SaveFailedEvent`) broadcast to all session participants.
  - A `GameChatMessageEvent` produced by a request is broadcast to the computed recipients excluding the sender (sender gets it as the direct response).
- Lobby pushes and session pushes can interleave on the same connection; always dispatch by DTO type after correlation.

### 8.3 `GetGameSnapshotRequest` and projection selection

`GetGameSnapshotRequest`:

| Key | Field | Notes |
|---:|---|---|
| 0 | `PlayerId` | Must be a session participant (or an in-game lobby member who can be registered as participant via `TryRegisterFromLobby`). |
| 1 | `GameId` | Running session id. |
| 2 | `ProjectionMode` | `SceneProjectionMode`: `0 LayerSlice2D` (default), `1 TopDown2D`, `2 Full3D`. |
| 3 | `ActiveZ?` | Optional layer index to project. If null, the server tries the controlled character's current `Z` (when exploration positions exist), otherwise the first layer. |

Response is `GameSnapshotResponse` (or `LobbyErrorEvent { Code="game_not_found" }` when not a member/authorized). Authorization:

- `FindAuthorizedSession` requires the `PlayerId` to be in the session participant map and the game session to exist. `HandleGetGameSnapshot` additionally tries `TryRegisterFromLobby(gameId, playerId)` when the player is an in-game lobby member (Player or Spectator) but not yet registered, adding them to the participant map; if the lobby is closed or not InGame this fails and returns `game_not_found`.
- Spectators are allowed `GetGameSnapshotRequest`.
- `ProjectionMode` is echoed in the snapshot; `ActiveZ` is the actual resolved layer (falling back to first layer if requested layer is absent). `ProjectionMode` defaults to `LayerSlice2D` if the client leaves the key at default.

### 8.4 `GameSnapshotResponse` field guide

The full field table is in the catalog. This grouped guide explains how to consume the snapshot.

**Identity, scene and clock**

- `GameId`, `SceneId?`, `SceneName`, `SceneDescription`, `Width`, `Height`, `ElapsedSeconds`, `ViewMode` (`0 Overland`, `1 LocalScene`), `IsTutorialCampaign`, `ProjectionMode`, `ActiveZ`, `ElevationFeet`, `CeilingHeightFeet`, `LayerCount`, `LowestZ`, `HighestZ`.
- In a local scene: `SceneName`/`SceneDescription` are the scene's name/description; `Width`/`Height` are its grid dimensions. `ActiveParty[].X/Y/Z` are local grid coordinates.
- On a procedural overland map (`ViewMode == Overland`): `SceneId` is null, `SceneName` is `"Overland Map"`, `SceneDescription` is the world name (or `"Endless Frontier"`), `OverlandPosition` gives overland tile coordinates, `PendingTravel` may be set, and local map/entity arrays are empty. `ActiveParty` still reports stats/records, but local grid coordinates are not meaningful on overland; use `OverlandPosition` for party location.
- Authored campaigns are always `LocalScene`; their `OverlandPosition` is null.

**Party state (`ActiveParty[]`, `GamePartyMemberSnapshotMessage`)**

- All active-party members are included for every observer (not hidden by line of sight here): `CharacterId`, `OwnerId`, `Name`, `ClassId`, `Level`, `CurrentHp`, `MaxHp`, `ArmorClass`, `X,Y,Z`, `IsDead`, `HitDiceRemaining`, `HitDiceTotal`, `ExperiencePoints`, `NextLevelXp`, `PendingLevelUps`, `ActiveEffects`, `Exhaustion`, `ConcentrationSpellId/Name`, `TemporaryHp`, `IsStable`, `DeathSaveSuccesses`, `DeathSaveFailures`, `IsHidden`, `HiddenCheckTotal?` (owner-only, null for others/spectators).
- `ActiveParty` is ordered as the active party (marching/party order). `OwnerId` tells you which player controls which member. If a character is dead, show dead state; if `IsStable` show Stable 0 HP; combat-specific stable/death fields come from active combat when present.

**Combat state (`InCombat`, `Combat?`)**

- `Combat == null` when not in combat; otherwise `GameCombatSnapshotMessage` with `CombatId`, `Round`, `Phase` (`0 Active`, `1 AwaitingReaction`, `2 Ended`), `CurrentActorId?` (masked to null if current actor is unseen by this observer), `Combatants[]` (visible combatants ordered by initiative), `AvailableBonusActions[]` (for the controlled/current player actor: known strings `"second-wind"`, `"cunning-dash"`, `"cunning-disengage"` when available), `PendingReaction?` (only if reactor and trigger subject are both visible).
- `GameCombatantSnapshotMessage`: `Id`, `Name`, `Team`, `IsPlayerCharacter`, `MonsterId?`, `Hp`, `MaxHp`, `ArmorClass`, `Initiative`, `X,Y,Z`, `IsCurrentTurn`, `Actions`, `BonusActions`, `Reactions`, `MovementFeet`, `IsDead`, `IsDodging`, `ActiveEffects`, `Exhaustion`, `ConcentrationSpellId/Name`, `TemporaryHp`, `IsStable`, `IsDisengaged`, `HasHelpAdvantage`, `DeathSaveSuccesses`, `DeathSaveFailures`, `AttackRangeFeet` (best available weapon/monster attack range; default 5), `ReadiedAction?` (`GameReadiedActionMessage` with trigger/payload kind + summaries + optional spell id), `IsHidden`, `HiddenCheckTotal?` (owner-only).
- `GamePendingReactionMessage`: `PendingReactionId`, `Kind` (`0 OpportunityAttack`, `1 ReadiedAction`), `Summary`, `TriggerSubjectId`, `TriggerSubjectName`, `ReactorId`, `ReactorName`, `ReadiedPayloadSummary?`.
- `PendingReaction` existence means `Phase == AwaitingReaction`; the only legal action until it resolves is `CombatReactionRequest` from the player controlling `ReactorId` (other clients should show waiting). See Section 11.5.

**Scene geometry and projection**

- `TerrainRows` (`string[Height]`, each row `string[Width]`) — projected terrain display rows for the active layer (or top-down composite).
- `TerrainCodes` (`string[Height]`, each row chars `.`, `~`, `#`) — movement codes for the projected surface, matching `TerrainRows` dimensions. Use for path previews and movement-blocked highlights.
- `VerticalConnectors[]` — `SceneVerticalConnectorSnapshotMessage` (id, kind string, from/to coordinates, bidirectional, climb DC?, glyph?). In `LayerSlice2D`/`TopDown2D`, only connectors touching the active layer (origin or bidirectional target) are sent and `FromZ` is normalized to active Z, `Glyph` populated. In `Full3D`, all scene connectors are sent with original `From/To` and empty `Glyph`.
- `DepthHints[]` — `SceneDepthHintSnapshotMessage` for void cells on the active layer that look down onto a lower surface (only populated for non-`TopDown2D` modes). Fields: `X`, `Y`, `BelowZ`, `DropFeet`, `BelowGlyph`. Glyph `:` appears in `TerrainRows` for these cells.
- `Layers[]` — `SceneLayerSnapshotMessage` (`Z`, `ElevationFeet`, `CeilingHeightFeet`, `TerrainRows[]`) containing all elevation layers **only when `ProjectionMode == Full3D`**; empty otherwise. `TerrainRows` at the top level still contains the active slice's projected rows (with overlay glyphs) in Full3D; use `Layers[].TerrainRows` for raw per-layer data and `[].ElevationFeet`/`CeilingHeightFeet` for 3D geometry.
- `Lights[]` — `GameSceneLightMessage` for lights on the active slice (`X`, `Y`, `Z`, `LightSourceId`, `Name`, `IsLit`, `BrightRadiusFeet`, `DimRadiusFeet`). Static scene data, shared across observers. In `TopDown2D`, Lights still describe the active layer (`ActiveZ`), not necessarily the top surface; use `ActiveZ`/layer context.
- `CurrentLightLevel?` — string `"Bright"`, `"Dim"`, or `"Darkness"` at the observing/controlled character's cell when exploration state exists; null before exploration/if no focus. For a spectator, focus falls back to first active party character if no controlled one.

**Local scene interaction entities**

- `Doors[]` — `GameDoorSnapshotMessage`: `DoorId`, `X`, `Y`, `Z`, `Secret`, `Locked` (initial locked flag), `Unlocked` (runtime), `Open`, `Discovered` (secret discovered), `UnlockDC` (0 if none). In `LayerSlice2D`, only doors on the active layer; in `TopDown2D`/`Full3D`, all scene doors. Secret undiscovered doors are still listed with `Secret=true, Discovered=false`; clients must not reveal or allow secret-door interaction until `Discovered=true` (server rejects interaction, but do not leak the secret visually).
- `Traps[]` — `GameTrapSnapshotMessage`: all trap definitions in the scene (not filtered by projection mode/layer in snapshot building), with `TrapId`, `Name`, `Detected`, `Disarmed`, `Triggered`, `DisarmDC`, `DisarmSkill`, `X/Y/Z` (or `-1` unplaced). **Undetected traps are still present in the payload** with `Detected=false`; this is a transport-level superset by design; clients must hide undetected traps from players (render only `Detected && !Disarmed` etc.) and must not use trap coordinates from undetected entries for gameplay previews. The server enforces detection/disarm rules.
- `Exits[]` — `SceneExitSnapshotMessage`: visible scene exit triggers (`TriggerId`, `TargetSceneId`, `TargetSceneName`, `X/Y/Z` `-1` if unplaced). `TargetSceneId` may be `"overland"` for procedural overland exits.
- `Npcs[]` — `SceneNpcSnapshotMessage`: `NpcId`, `Name`, `Title?`, `Attitude` (`Friendly`/`Indifferent`/`Hostile` string), `DialogueId?`, `X/Y/Z` (`-1` unplaced).
- `Merchants[]` — `SceneMerchantSnapshotMessage`: `MerchantId`, `Name`, `MerchantType` (e.g. `GuildQuartermaster`, `Apothecary`, `Fence`), `X/Y/Z`.
- `Loot[]` — `GameLootDropMessage` for unclaimed ground loot in the current scene: `LootId`, `Label`, `ItemId?`, `Quantity` (0 for coins-only), `CurrencyCopper`, `X/Y/Z`.
- `RecentLog` — recent shared session log lines (max 100), filtered per observer: entries tagged with an owner player id are shown only to that owner, others are public. Log lines include combat/visibility notices, system messages appended to session log, action results, and initial scene entry. Rebuild/refresh from each snapshot; do not assume monotonic append-only across pushes.

**Interpretation/guidance metadata**

- `PendingSharedTimeAction?` — pending vote state (`ActionId`, `Kind` string `"short_rest" | "long_rest" | "attune" | "end_attunement"`, `Description`, `InitiatorPlayerId`, `InitiatorCharacterId`, `InitiatorName`, `Voters[]` with `PlayerId`, `DisplayName`, `Status` int `0 Pending / 1 Approve / 2 Reject`, `HitDiceToSpend`, `ChoiceSummary?`, `EligibleCount`, `YesVotes`, `ExpiresAtUtcTicks`). See Section 8.9.
- `Rest?` — `GameRestStatusMessage` (`ActiveRestKind` string `"ShortRest"`/`"LongRest"` or null, `ActiveRestStartedSeconds`, `ActiveRestInterruptions`, `ActiveRestShortRestBenefitsApplied`, `LastLongRestCompletedSeconds?`, `NextLongRestAvailableSeconds?`, `LongRestCooldownSeconds` default 57600 = 16h). Active rest is generally instantaneous atomic completion in this server; active-rest fields exist for status display/desync.
- `PartyDefeated` (all active party dead), `PartyAllIncapacitated` (no active member can act — all dead or at 0 HP), `TrackedQuest?` (`GameTrackedQuestMessage` with quest id/name/stage/status/first incomplete required objective text + `QuestLocationMessage?`), `SessionParticipants[]`, `IsTutorialCampaign`.
- `Paused`/timeouts are not fields; use `PendingSharedTimeAction.ExpiresAtUtcTicks` for deadline display.

### 8.5 Scene projection modes in detail

`SceneProjectionMode` values:

| Value | Name | Server behavior | Best for |
|---:|---|---|---|
| 0 | `LayerSlice2D` | Projects the active layer `Z` into the snapshot's `TerrainRows`/`TerrainCodes`, overlays connector glyphs and depth hints `:`, sends connectors touching the active layer, depth hints, doors on active layer, lights on active layer, and active-layer terrain. Default when omitted. | Classic 2D/TUI roguelike view, single-floor tactical maps. |
| 1 | `TopDown2D` | Projects the highest non-void surface at each `(X,Y)` across all layers into `TerrainRows`/`TerrainCodes` (picks highest layer where cell is non-void; fallback to first layer/void). `DepthHints` empty; `Layers` empty; connectors from active slice (still filtered to `ActiveZ`), doors from all scene doors, lights from active layer slice. | Gold-box style continuous top-down map where overlapping floors are flattened. |
| 2 | `Full3D` | Sends the active slice fields as in `LayerSlice2D` **plus** `Layers[]` containing every elevation layer (`Z`, `ElevationFeet`, `CeilingHeightFeet`, raw `TerrainRows`) and `VerticalConnectors[]` containing all scene connectors (`From/To` original 3D coords, empty `Glyph`). `TerrainRows` at top-level remain the projected active slice display rows. | Godot 3D or any native 3D renderer; also lets a 2D client cache all layers and switch `ActiveZ` without re-fetching. |

Details that matter when rendering:

- **Layers and elevation.** A scene consists of one or more elevation layers, each with an integer `Z`, a floor `ElevationFeet`, a clear `CeilingHeightFeet`, and rectangular `TerrainRows` (`Height` rows × `Width` chars). Layers may overlap in `(X,Y)` (e.g. upper floor above lower floor) or have void cells where a floor overlooks a lower area. `Z` is a discrete layer index, not physical feet; use `ElevationFeet`/`CeilingHeightFeet` for physical placement of floors/ceilings and connector slopes.
- **Duplicate/overlap cells.** In `LayerSlice2D`, a client renders only the layer `ActiveZ`; entities/doors on other `Z` values are not on that slice (except traps/NPCs/merchants/exits/loot, which are scene-wide in the snapshot, so filter them by `Z == ActiveZ` for a single-floor view unless you intentionally draw ghost markers). Party members and combatants carry their own `Z`; filter to `Z == ActiveZ` for a slice view or project vertically for 3D.
- **Connectors.** On a 2D slice, connector glyphs overlay the terrain at connector origin `(X,Y)` and `VerticalConnectors[]` gives `FromZ`/`ToZ` (with `FromX/FromY` = active layer origin, `ToX/ToY` destination on destination layer). A glyph `<`/`>`/`=`/`H`/`^`/`v` can be drawn directly; a client may also draw a tooltip/directory with `Kind` and `ClimbDC?`. For aligned vertical connectors (`ToX == FromX` and `ToY == FromY`, the normal generated case), traverse by sending an `ExplorationMoveRequest` with `Dz = +1` (up) or `-1` (down) at the connector origin cell; the server checks the connector, destination terrain/doors, and cost. If a connector has a horizontal offset, the connector endpoints are distinct cells; consult `ToX/ToY` and current server movement rules (single-step exploration requests cannot combine horizontal and vertical deltas). In `Full3D`, use `FromX/Y/Z` and `ToX/Y/Z` to build 3D ramps/stairs/ladders and allow movement per server validation.
- **Depth hints.** A void cell with a visible lower surface immediately at `Z-1` is reported in `DepthHints[]` and replaced with `:` in the slice display row (the raw layer terrain is in `Layers[].TerrainRows` in Full3D). `BelowGlyph` is the lower surface's terrain symbol; `DropFeet` is elevation difference; render a drop-off warning/vertical shaft using `BelowZ`/`DropFeet`. `TopDown2D` does not include depth hints; it draws the highest surface instead.
- **Terrain rendering palette.** The server sends raw terrain symbols (from content `terrainLegend` map) and explicit movement codes (`.` normal, `~` difficult, `#` blocked). It does not send colors; clients own visuals. `~` costs double movement, `#` blocks movement. Closed doors are runtime state (`Doors[].Open == false`) and also block movement/line of sight in rules even if their cell's terrain char is floor/void.
- **Doors and secret doors.** Draw `Doors` only for relevant layer; secret undiscovered doors (`Secret=true, Discovered=false`) must be treated as wall/unknown until `Discovered=true`; discovered secrets behave as doors. `Locked` is initial lock flag, `Unlocked`/`Open` are runtime states. `UnlockDC` is 0 if none.
- **Lights and light level.** `Lights[]` are static scene light sources on active slice with lit flag and bright/dim radii in feet (convert feet to cells at 5 ft/cell). `CurrentLightLevel` is the server-computed light level at the observing character's cell (`Bright`, `Dim`, `Darkness`) and already accounts for all lighting/senses. Use it as the authoritative HUD light indicator; don't recompute illumination for gameplay. For visual lighting in 3D, use `Lights[]` plus `CurrentLightLevel`; darkvision/sense nuances are server-side.
- **Projection timing.** `ProjectionMode` and `ActiveZ` are request-time presentation parameters, not persisted game state. Whenever a client changes `ActiveZ` (e.g., character moves vertically to another layer or user toggles layer), request a new snapshot with the desired `ActiveZ` and `ProjectionMode`. Pushed snapshots from other players' actions inherit the template `ProjectionMode`/`ActiveZ` from the action's snapshot; if you need your own projection after a push, send `GetGameSnapshotRequest` with your choice. **Most action handlers build their response snapshot with the default `LayerSlice2D` projection (and the server's resolved active Z), so `GameActionResponse.Snapshot` may not preserve a `Full3D`/`TopDown2D` request's projection mode.** Native 3D clients and clients with a non-default active layer should re-request `GetGameSnapshotRequest` with their desired `ProjectionMode`/`ActiveZ` when the returned snapshot's projection differs, or cache/reconcile layer data separately.

### 8.6 Snapshot post-processing checklist for clients

On every `GameSnapshotResponse`:

1. Replace local authoritative snapshot state with this snapshot.
2. Set `ViewMode`; if `Overland`, switch to overland rendering and require `GetOverlandMapRequest` for map tiles/sites/routes. If `LocalScene`, render the active slice/3D layers.
3. Use `ProjectionMode` + `ActiveZ` + `Layers` + `TerrainRows`/`TerrainCodes` to build the map for the current projection.
4. Filter scene-wide entity lists by layer `Z` when in slice mode (except visuals that intentionally show off-layer markers): doors already filtered in LayerSlice2D; traps/NPCs/merchants/exits/loot are not; loot has `Z`; party/combatants have `Z`.
5. Apply server-side hidden flags: do not draw undetected traps, secret undiscovered doors, or hidden enemy combatants (they are omitted from `Combatants`); show party `IsHidden` status and owner-only `HiddenCheckTotal`; do not fabricate enemy positions from prior memory as authoritative (you may keep client-local last-known markers only as presentation memory and clear them according to Section 9/21).
6. Recompute HUD from `ActiveParty` (HP, conditions, concentration, level-up pending), `Combat` (turn/economy/current actor), `Rest`, `PendingSharedTimeAction`, `TrackedQuest`, `PendingTravel`, `SessionParticipants`, `RecentLog`.
7. If `InCombat` and `Combat != null`, drive combat UI from `Combat`; if `Combat.Phase == AwaitingReaction`, show reaction prompt only to the player controlling `PendingReaction.ReactorId` (others wait).
8. If `ViewMode == Overland`, show overland HUD (map, sites, routes via `GetOverlandMapRequest`; `OverlandPosition`; `PendingTravel`).
9. If `SceneId` is null and not procedural overland, show "No active scene".

### 8.7 Shared-time voting model (rests and focused attunement)

Rests and focused-rest attunement are **shared-time actions** that can require party approval before executing atomically:

- Eligible voters are connected Player-role session participants who own an active-party character (dead/0 HP characters still count as owners/voters; Spectators and LobbyOnly do not vote; offline players are excluded from the electorate). The initiator counts as an approving vote. If there is only one eligible voter (including solo), the action executes immediately.
- In multi-voter sessions, the initiator's request (`ExplorationRestRequest`, `AttuneInventoryItemRequest`, `EndAttunementInventoryItemRequest`) creates a pending action with a random `ActionId`, stores the initiator's rest choices, and returns a `GameActionResponse` with `Success=true`, a message saying approval is pending, and a snapshot with `PendingSharedTimeAction` populated. The actual time advance/recovery/item change has not happened yet.
- Voters call `VoteSharedTimeActionRequest { PlayerId, GameId, ActionId, Approve, CharacterChoices? }`. Approving a rest vote allows attaching that voter's own `CharacterChoices` (validated ownership/active membership/consciousness/limits; duplicate character ids or invalid choices return structured `LobbyErrorEvent` codes `invalid_rest_choice` for bad choices or `not_eligible_voter`, `no_pending_shared_time_action`). Rejecting clears their choices.
- Resolution: strict majority (`yes > count/2`) executes the pending action atomically and returns a `GameActionResponse` with `Success=true` and the result message plus updated snapshot. If rejection becomes mathematically certain (`yes + pending <= count/2`), the proposal fails immediately with `Success=true` and a "Party rejected..." message, no changes, pending cleared. If neither, snapshot still has pending action with updated `YesVotes`/voter statuses. A wall-clock timeout (`SharedTimeVoteTimeout`, default 60s) expires the proposal with no changes. Only the initiator can cancel via `CancelSharedTimeActionRequest` (returns success message, no changes).
- Disconnects during a pending vote remove that voter from the electorate and re-evaluate the threshold; if the initiator disconnects, the proposal cancels. If another voter disconnects, remaining votes are evaluated/cancelled accordingly.
- While a pending action exists, only the allowlisted requests in Section 8.1 are accepted; all other state mutations are rejected with `shared_time_pending`. Read-only requests not in that allowlist (for example `GetLobbyStateRequest` has no GameId so unaffected; in-session queries like `GetCharacterDetail`, `GetOverlandMap`, etc. are in the allowlist) are allowed as listed. `SaveGameRequest` is allowed and saves the pre-action state (pending action is runtime-only and not persisted).
- Pending actions are not persisted in saves; loading a save restores a clean pre-action state. `GamePendingSharedTimeActionMessage.Kind` strings are `"short_rest"`, `"long_rest"`, `"attune"`, `"end_attunement"`; a generic fallback `"shared_time"` exists in code for unknown kinds, but clients should handle the four known strings.

### 8.8 Shared-time/rest request details

`ExplorationRestRequest` keys: `PlayerId`, `GameId`, `RestKind` (`0 ShortRest`, `1 LongRest`), `CharacterChoices?` (`RestCharacterChoiceMessage[]` for the initiator's own characters). Each `RestCharacterChoiceMessage`: `CharacterId`, `HitDiceToSpend` (Short Rest only, 0..available), `PreparedSpellIds?` (Long Rest only), `SwapOutWeaponMasteryId?`/`SwapInWeaponMasteryId?` (both or neither; Long Rest only), `ChoiceUpdates?` dictionary of rest-swap group key → selected option ids for Short/Long Rest features.

`VoteSharedTimeActionRequest` includes `CharacterChoices?` for the voter's own characters when approving a rest. Rest validation (short: Hit Dice/choice updates; long: prepared spells/weapon mastery/choice updates) happens up front on the proposal/vote; invalid choices reject the request without changing state. When the proposal executes, approvals' `CharacterChoices` are merged; each character gets one choice entry; time advances atomically (Short +1h, Long +8h plus 1d4h per Stable 0-HP member awakened), rest completion applies recovery/rest swaps/prepared spell changes, and Long Rest requests an autosave. Results are summarized in the response `Message`; refreshed state is in `Snapshot`.

`AttuneInventoryItemRequest` and `EndAttunementInventoryItemRequest` start a **focused Short Rest** (1h, whole-party recovery) that attunes/ends attunement to one item and runs the same shared-time vote flow (single voter executes immediately). They return `GameCharacterManagementResponse` (with refreshed `Detail` and `Snapshot`) or structured `LobbyErrorEvent` on validation failures. Combat, dead/unconscious characters, or invalid items reject with `Success=false` in the management response (no code) or `LobbyErrorEvent` where noted.

### 8.9 Leaving a session (`LeaveGameRequest`)

`LeaveGameRequest { PlayerId, GameId, SkipSave? }` → `LeaveGameResponse { GameId, Success, Message, SessionEnded }` or `LobbyErrorEvent { Code="game_not_found" }` if not a participant.

- Removes the caller from the session participant map. If a pending shared-time vote exists, their removal updates electorate/initiator-cancel rules.
- `leavingIsHost` is true if the caller is lobby host or `session.HostPlayerId`.
- `endsSession = participants.IsEmpty || leavingIsHost`.
- `SkipSave` is an optional additive boolean (default `false`). When `true` and the leave ends the session, the server discards any pending autosave snapshot and shuts down without the final autosave flush, and skips the session-end vault character sync. Already-written save/autosave generations are preserved. When `false` or omitted, existing behavior applies (flush pending autosave and sync vault on session end). `SkipSave` has no additional effect for a non-ending guest leave because the session continues.
- If `endsSession`: host leaving ends the session for **everyone** (`hostEndedForParty` message "Host ended the game session for all players."); remaining participants are removed, the lobby is disbanded/left, pending shared-time actions cancelled, session shut down (normal leave flushes autosave unless `SkipSave=true`), session runtime/worlds/lobby mappings removed, session chat cleared. Non-host last participant leaving also ends and shuts down the session.
- If not ending: remaining participants continue; a system notice ("<name> left the session.") is added and a snapshot push notifies remaining participants. No `GameSnapshotResponse` push is sent to the leaving client (it gets `LeaveGameResponse`).
- `SessionEnded` is true if the session ended or no remaining participants exist. Non-host co-op clients should watch for host-ended system notices/session disappearance and return to the menu; also poll/refresh `GetGameSnapshotRequest` if they are waiting for the host during defeat.

---

## 9. Visibility, Fog of War & Hidden Data

3DRPG has hidden information in two domains: overland exploration/fog and local-scene stealth/visibility. The server performs filtering **before** sending snapshots. Clients must honor omitted data and avoid reconstructing hidden facts.

### 9.1 Overland fog-of-war guarantees

`OverlandMapSnapshotMessage` is a **sparse projection** of `ProceduralWorldState`:

- `Tiles[]` contains only coordinates in `RevealedTiles ∪ VisitedTiles` (in bounds), each with `Visibility` `"Revealed"` or `"Visited"`, normalized `Elevation` `[0,1]`, biome/theme ids and names, water/river/road/bridge/danger/passability metadata. Unexplored tiles are **not sent at all** — do not assume absent tiles are impassable; they are simply unknown.
- `Sites[]` contains only sites whose `RealizedSiteRecord.Discovered == true` (and existing in the world map), sorted by name/site id. Undiscovered sites (coordinates/names/types) are never included.
- `PartyPosition` is the party overland tile.
- `Routes[]` contains only routes where **both** endpoint sites are discovered. `OverlandRouteMessage.Path` is filtered to coordinates whose tile visibility is not `Unexplored` or that are one of the two discovered route endpoints. Thus route paths never leak unexplored coordinates/biomes/danger.
- `PendingTravel?` exposes only the interrupted travel summary (destination site or tile, pace, encounter clearing scene id, label) for a trip already started by the party.
- The master world seed is **not** in `OverlandMapSnapshotMessage`, `GameSnapshotResponse`, or `GetOverlandMapRequest`. It is also not in game snapshots/events. It is exposed only through:
  - `RunDiagnosticsResponse.WorldSeed` (and `TotalSiteCount`, `UndiscoveredSiteCount`, `RealizedSiteCount`) **only when the requester is the session host with Player role**; all other requesters get `null` for those four fields.
  - `SaveSlotMessage.WorldSeed` returned only to the owning host via `ListSavesRequest` (and save metadata internally).
  - `LobbySettingsMessage.WorldCreation.WorldSeed` if a player explicitly set a fixed seed or preset seed in lobby settings (visible to lobby members); a random server-rolled seed is not returned there (null).
- `GetRunDiagnosticsRequest` is allowed for players and spectators (including during pending shared-time votes). Safe fields include run metadata (world/theme/preset/generator version, dimensions, tile miles), party position, current tile biome/danger/road/water/river/bridge/elevation, region key and dominant culture id/name, revealed/visited/discovered-site/known-route counts, active scene geometry/layers, door/trap/detected-trap/light/connector counts, focus coordinates, pending travel label/scene/pace, combat/view mode. Host-only fields are the seed and total/undiscovered/realized site counts.
- **Travel preview is aggregate-safe**: `OverlandTravelPreviewResponse` returns destination label, total route miles split by highway/road/trail/off-road, bridge/river crossings, route summary, per-pace elapsed/arrival/risk chance + qualitative labels + difficulty/effects summary, and `RoutePath`. `RoutePath` contains only coordinates on already Revealed/Visited tiles plus the known party/target endpoints; unexplored coordinates are omitted. The preview does not mutate fog, advance the clock, or consume RNG. Encounter/hazard risk is given as a probability band + approximate percentage, not as hidden encounter table or monster identities.
- **Do not infer hidden world content** from counts/sizes beyond what is sent; hidden map/site/spawn data must not be displayed. `RunDiagnosticsResponse` non-host fields are intentionally limited; show "hidden (host only)" for null host fields.

### 9.2 Local-scene visibility and hiding guarantees

Static scene features are **party-shared** in snapshots (not per-observer line-of-sight filtered): terrain rows/codes, doors, traps, exits, NPCs, merchants, loot, lights. This is intentional — a shared tabletop map is visible to the party. Hidden state applies to **creatures and secrets**:

- **Combatant visibility filtering (`IsCombatantVisibleToObservers`)**: per-observer combatants are filtered using the observing controlled character (or active-party union for spectators/observers without an owned active character):
  - Player-character combatants are always included.
  - Non-player combatants in `combat.HiddenStates` (Hidden creatures) are omitted.
  - A non-player combatant at an invalid/out-of-bounds position is included (for scenes without valid cell).
  - Otherwise the server checks each observer character's line of sight/senses/Passive Perception against the target position using scene terrain rules and door states (`StealthRules.IsAwareOfCreature`). If no observer can perceive the target, it is omitted from `Combat.Combatants` (id, name, hp, position, etc. all absent).
  - Consequently, `GameCombatSnapshotMessage.CurrentActorId` is `null` when the current actor is not in the visible set; `PendingReaction` is `null` if either reactor or trigger subject is unseen; `AvailableBonusActions` is only populated for the controlled/current player actor.
- **Hiding (`IsHidden`, `HiddenCheckTotal`)**: `GamePartyMemberSnapshotMessage.IsHidden` and `GameCombatantSnapshotMessage.IsHidden` mark Hidden creatures visible in the snapshot. `HiddenCheckTotal` is populated **only** when the observer owns that character (owner player matches `CharacterId`'s `OwnerId` for party members or combatant player-character owner); it is `null` for other players and spectators. Do not display another player's hidden Stealth total.
- **Creature targeting**: the server rejects direct single-target actions against combatants the actor is not aware of (`Target is not visible.`). Area/origin-based and multi-target spell effects still resolve against all occupants, including unseen ones (the rules do not require seeing each target for an AoE). Client target pickers should only list visible combatants; `Combat.Combatants` already excludes unseen non-party combatants.
- **Surprise and combat start logs**: surprise flags are computed at combat start per creature; per-observer logs include "You are surprised..." for the observer's owned party members and "<Visible enemy> is surprised." only for enemies visible to that observer. Hidden-from-party combat narration is generic and must not include hidden names/positions. Session logs are owner-tagged where needed and filtered per observer in `RecentLog`.
- **Hide rules** (implemented server-side): Hide DC 15 Dexterity (Stealth) check, allowed in exploration (`ExplorationHideRequest`) and combat action (`CombatSpecialActionRequest{Action="hide"}`), requires concealment/darkness/cover as appropriate and unseen unless in concealment; armor Stealth Disadvantage applies. Success sets Hidden + Invisible-conditional active effect and stores check total; ends on scene change, attack rolls, Verbal-component spells, being found, stepping into clear visibility, scene-wide Passive Perception meeting the DC, or active Perception Search; damage alone does not end Hidden (per ADR 0011 addendum). Hidden persists through saves and exploration→combat transitions.
- **Secret doors and undetected traps**: snapshots include them with flags (`Secret` + `Discovered`, `Detected` + `Disarmed`/`Triggered`) because static scene features are party-shared data. **Clients must render/allow interaction only for discovered secrets and detected traps.** The server rejects door interaction with undiscovered secret doors ("You have not discovered that door.") and disarm attempts that are not eligible. Do not use undetected trap coordinates for movement warnings or auto-avoidance.
- **Last-known markers**: reference TUI keeps a client-local non-interactive `?` marker at the last cell where an unseen enemy was visible, clearing it on reveal/relocation, party occupancy, combat end, or scene/layer/game change. This is presentation memory only; never send it to the server or present it as live authoritative position. Use `Combat.Combatants` for live visible enemies.
- **Spectators**: spectators receive snapshots filtered with the active-party visibility union (all active party characters as observers), plus player-only fields redacted (`HiddenCheckTotal` null). Spectators may read snapshots, diagnostics, chat (whisper/system; not Party), presence, ping, and leave; they cannot perform gameplay actions (`not_a_player`). `SetFollowTargetRequest` stores a spectator's focus character for UI, but server snapshot filtering does not narrow to the follow target (spectators see the party union).
- **Overland routes/preview**: see Section 9.1; route paths and travel preview paths are filtered server-side. Map snapshot/list-save metadata are not fog-safe for hosts/owners; keep host diagnostic views private in shared-screen contexts as appropriate.

---

## 10. Exploration, Rest & Recovery

Exploration is the mode when `GameSnapshotResponse.InCombat == false` (equivalently no active combat state on the server). It covers local-scene movement, searching, hiding, doors, traps, loot, rests, stable recovery, and scene transitions on the local map, plus overland actions (Section 14).

All local exploration requests carry `PlayerId` + `GameId` and target the caller's controlled active-party character (`OwnerId == PlayerId`, first owned active member). Most return `GameActionResponse { Success, Message, Snapshot }`; authorization/session failures return `LobbyErrorEvent`. Incapacitated characters (dead or 0 HP) are generally rejected with `Success=false` and a message; a Stable 0 HP character can use `ExplorationRecoverStableRequest`.

### 10.1 Exploration action summary

| Action | Request | Preconditions / behavior | Response |
|---|---|---|---|
| Move one step | `ExplorationMoveRequest { PlayerId, GameId, Dx, Dy, Dz }` | Exactly one axis delta nonzero (`abs(Dx)+abs(Dy)+abs(Dz) == 1`; step sum must equal 1). Must be in an exploration scene with a character position. Destination must be free of scene occupants (`Npc`/merchant/other occupant message includes coordinates), pass terrain rules, doors, and connectors. Traps on the target cell trigger and may apply effects; stepping into a generated site encounter zone can start combat; stepping onto a procedural overland exit trigger returns to overland (`CurrentSceneId=null`, exploration cleared, autosave). | `GameActionResponse` with refreshed snapshot; combat start/exit reflected in snapshot. `Success=false` message for invalid step/blocked terrain/occupant/no active scene/incapacitated. |
| Search | `ExplorationSearchRequest` | Controlled character conscious in exploration. Calls the shared hidden-feature Search/Investigation check against undetected traps and secret doors in the scene; successes set `Detected`/`Discovered` flags. Also runs quest investigation hooks and the legacy Watchtower ledger discovery in `collapsed-watchtower`. | `GameActionResponse`; message lists found items/traps/secret doors or "nothing new"; snapshot has updated flags. |
| Hide | `ExplorationHideRequest` | Controlled character conscious. Checks Hide eligibility (concealment/darkness/cover, not seen), rolls Dexterity (Stealth) vs DC 15 with armor/effect modifiers. `Success=true` means the attempt resolved; check message and snapshot `IsHidden`/`HiddenCheckTotal` to know whether hiding succeeded. | `GameActionResponse`; owner-tagged log line and snapshot tailored for caller; failure to roll hide can still return `Success=true` with "Hide failed (Stealth X vs DC 15)." |
| Door action | `ExplorationDoorActionRequest { DoorId, Action }` | Active scene; door exists; secret door must be `Discovered=true`; controlled character within one square horizontally (`max(abs(dx), abs(dy)) <= 1`) of door; action case-insensitive: `"pick"` (Sleight of Hand vs `UnlockDC` default 12; locked and not unlocked), `"bash"` (Strength vs `UnlockDC`; unlocks and opens on success), `"open"` (unlock requirement enforced by rules), `"close"`. Other strings reject. Failed checks still advance RNG and return updated snapshot. | `GameActionResponse`; `Success=true/false` with roll detail or reason. |
| Disarm trap | `ExplorationDisarmTrapRequest { TrapId }` | Controlled character conscious. Server rules validate detected trap/eligibility, skill check, disarm. Message "Disarmed {TrapId}." or "Failed to disarm {TrapId}." `Success` reflects disarm result; snapshot reflects `Disarmed`/state. | `GameActionResponse`. |
| Pick up loot | `PickupLootRequest { LootId }` | Controlled character conscious. Loot must belong to current scene and be unclaimed. Handler does not enforce adjacency. Removes drop, adds coins (`CurrencyCopper`) and/or item to controlled character's inventory, syncs radiant quest inventory. | `GameActionResponse`; message "collected {label}" (+ quest feedback). |
| Recover stable | `ExplorationRecoverStableRequest` | Controlled character Stable at 0 HP out of combat. Rules wait 1d4 hours, advance clock, regain 1 HP. | `GameActionResponse`; message from event, updated snapshot. |
| Rest | `ExplorationRestRequest` | Out of combat, controlled character alive/conscious, not already resting, Long Rest cooldown respected (16h), valid rest kind. Becomes shared-time vote if multiple eligible voters; executes atomically. See Section 8.7/8.8. | `GameActionResponse`; pending proposal or completed rest summary with snapshot. |
| Scene travel / overland exit | `ExplorationTravelRequest { TargetSceneId }` | No active combat. In a procedural session, `TargetSceneId == "overland"` (case-insensitive) captures scene mutations, sets `CurrentSceneId=null`, exploration=null, autosaves, returns "Returned to the overland map." Otherwise resolves target scene in current effective content, places active party in row-major free cells, enters scene, runs visit/radiant hooks, and can start authored encounters (unless e.g. patrol flag cleared). | `GameActionResponse`; `Success=false` if scene not found/combat. |
| Leave session | `LeaveGameRequest` | See Section 8.9. | `LeaveGameResponse` / `LobbyErrorEvent`. |

Notes:

- **Movement output is minimal and authoritative.** `GameActionResponse.Message` may contain trap/encounter/visibility messages; the refreshed `Snapshot` is the state to render. Traps triggering at movement can add effects/conditions, and generated site encounter zones can immediately produce `InCombat=true` with automatic monster turns already processed if the party was surprised or monsters act first.
- **Search and trap/secret visibility.** Until Search succeeds, traps have `Detected=false` and secret doors `Discovered=false`. Clients must not target undiscovered secret doors (server returns "You have not discovered that door." as a failed action) and must only offer disarm for detected, armed traps. `ExplorationDisarmTrapRequest` identifies a trap by `TrapId` content/placement id; use `Traps[].TrapId`.
- **Doors.** `DoorId` is the content id in `Doors[].DoorId`. The server's `open`/`close` validation is rules-driven (locked doors need pick/bash/unlock). Secret doors behave as doors once discovered.
- **Scene exits.** `Exits[]` lists travel triggers (`TargetSceneId`/`TargetSceneName`) and procedural overland exits (`TargetSceneId="overland"`). To use an exit, walk onto its trigger cell (coordinates `X/Y/Z`) or send `ExplorationTravelRequest` with the target scene id (for non-procedural scene travel). Trigger placement and effects are server-side.
- **Scene persistence.** Procedural scene mutations (door/trap states, cleared encounter markers) are captured on scene exit/save via `CaptureSceneMutationForState`; `LeaveToOverland`, exit triggers, and `ExplorationTravelRequest` record site visits/clears and autosave. A client does not need to send a save request for these.
- **Defeat and recovery.** `PartyDefeated` (all active members dead) and `PartyAllIncapacitated` (no active member can act) are snapshot booleans. Defeat is never persisted: entering combat creates a pre-combat checkpoint autosave; defeated-state autosaves/saves are suppressed (`SaveGameRequest` returns `party_defeated`). While not defeated but all active party members are at 0 HP/incapacitated, a stable character can call `ExplorationRecoverStableRequest`; otherwise the host/client can choose retry/load flows using save requests (Section 15). Dead characters can still vote/watch but cannot act.
- **Rest status snapshot fields.** `Rest` reflects active rest kind/start/interruptions/cooldown metadata; `NextLongRestAvailableSeconds`/`LastLongRestCompletedSeconds` are game-clock seconds. After a Long Rest, `CanPrepareSpells` on `GameCharacterDetailResponse` opens a prepared-spell window for casters; call `PrepareSpellsRequest` inside that window (Section 12).

---

## 11. Combat

Combat starts when an exploration event/encounter, scene entry, generated site zone, overland travel encounter, or similar server rule creates `ActiveCombat`. The snapshot then has `InCombat=true` and a `Combat` object. Combat is turn-based on the same 5-ft grid; players act only on their controlled character's turn (`Combat.CurrentActorId == controlled CharacterId`) and only while `Combat.Phase == Active` (except reaction responses during `AwaitingReaction`).

### 11.1 Combat loop for clients

```text
Receive snapshot with InCombat=true, Combat={...}
  │
  ├─ If Combat.Phase == AwaitingReaction:
  │     If PendingReaction != null and I own PendingReaction.ReactorId:
  │        show Accept / Pass prompt; send CombatReactionRequest
  │            { PendingReactionId = PendingReaction.PendingReactionId, Accept = ... }
  │     Else: show waiting; do not send actions.
  │     After response snapshot, repeat.
  │
  ├─ Else (Phase == Active):
  │     If Combat.CurrentActorId == my controlled CharacterId:
  │        present legal actions based on my combatant's allowances
  │        (Actions, BonusActions, Reactions, MovementFeet, AttackRangeFeet),
  │        available spells/items/options, and target pickers from Combat.Combatants.
  │        Send a Combat* request. Use returned GameActionResponse.Snapshot.
  │     Else: it is an ally or monster turn; wait for push/response snapshot.
  │        The server resolves automatic monster turns and auto-reactions; you will
  │        receive updated snapshots when it is your turn or a reaction window opens.
  │
  └─ If snapshot later has InCombat=false: combat ended; continue exploration.
```

Server behavior after each action: apply rules, emit narrated messages, update allowances/positions/conditions, resolve automatic AI/disconnected reactions, run automatic monster turns if combat remains Active, and if combat ended award post-combat XP and loot, mark site cleared, and clear combat (`InCombat=false`, `Combat=null`). A `Combat.Phase == 2 (Ended)` value is defined, but ended combats are cleared from state and appear as `Combat == null`.

### 11.2 Combat snapshot reference

`GameCombatSnapshotMessage`: `CombatId`, `Round`, `Phase` (0 Active, 1 AwaitingReaction, 2 Ended), `CurrentActorId?` (visible only), `Combatants[]`, `AvailableBonusActions[]`, `PendingReaction?`.

`GameCombatantSnapshotMessage` (`Combat.Combatants[]`, ordered by initiative):

| Group | Fields | Notes |
|---|---|---|
| Identity | `Id`, `Name`, `Team`, `IsPlayerCharacter`, `MonsterId?` | Player-character `Id` is the campaign `CharacterId`; monster ids are server-generated combatant ids. `Team` strings include `"party"`/`"monsters"` etc; compare team strings to distinguish allies/enemies, or use `IsPlayerCharacter` for party members. |
| Health/defense | `Hp`, `MaxHp`, `TemporaryHp`, `ArmorClass`, `IsDead`, `IsStable`, `DeathSaveSuccesses`, `DeathSaveFailures`, `Exhaustion` | Downed/stable/death-save display. Dead/0 HP cannot act. |
| Position/initiative | `Initiative`, `X`, `Y`, `Z`, `IsCurrentTurn` | Grid coordinates on active layer; filter/draw per view. |
| Economy | `Actions`, `BonusActions`, `Reactions`, `MovementFeet`, `AttackRangeFeet` | Remaining action/bonus/reaction allowances and movement feet for this round/turn; `AttackRangeFeet` is best available weapon/monster attack range (default 5). `AvailableBonusActions` in the combat snapshot lists known bonus action ids currently usable by the current player actor. |
| States/effects | `ActiveEffects[]`, `IsDodging`, `IsDisengaged`, `HasHelpAdvantage`, `ConcentrationSpellId?`, `ConcentrationSpellName?`, `ReadiedAction?`, `IsHidden`, `HiddenCheckTotal?` | `GameActiveEffectMessage` contains id, name, condition id, description, duration type/value/boundary, duration text, concentration flag, source name. `HiddenCheckTotal` is owner-only. |
| Readied | `ReadiedAction?`: `TriggerKind`, `TriggerSummary`, `PayloadKind`, `PayloadSummary`, `SpellId?` | Summary text plus enum kinds; use for status display/tooltip. |

### 11.3 Combat action requests

All combat actions return `GameActionResponse { Success, Message, Snapshot }` unless authorization fails (`LobbyErrorEvent`). Invalid action legality (not your turn, no action left, out of range, target not visible, no active combat) returns `Success=false` with a message, not a structured `Code`.

| Request | Fields | Allowed values / behavior |
|---|---|---|
| `CombatAttackRequest` | `PlayerId`, `GameId`, `TargetId`, `OnHitOptions?`, `OptionDamageType?` | Current actor makes a basic weapon/unarmed/monster attack against `TargetId` (visible hostile direct target; server rejects unseen direct targets). `OnHitOptions` selects triggered options on hit (e.g. `eldritch-smite`, `lifedrinker`); `OptionDamageType` chooses damage type where allowed. Attack uses Action allowance (unless rules say otherwise); handles range, roll, damage, conditions, death saves, concentration via rules. |
| `CombatMoveRequest` | `PlayerId`, `GameId`, `Dx`, `Dy` | `abs(Dx) <= 1`, `abs(Dy) <= 1`, not both zero; moves one grid step (same `Z`) using movement allowance; difficult terrain costs 2 steps, blocked/occupied rejects. Voluntary movement can trigger opportunity attacks by hostile creatures with Reaction and reach, opening `AwaitingReaction` windows and suspending the move step. `IsDisengaged` suppresses OAs. |
| `CombatEndTurnRequest` | `PlayerId`, `GameId` | Current actor only (controlled). Ends turn; server advances turn order, resets/refreshes reaction at turn start per rules, runs automatic monster turns, and updates snapshot. |
| `CombatSpecialActionRequest` | `PlayerId`, `GameId`, `Action`, `TargetId?`, `SkillId?`, `ObjectId?`, `Operation?` | `Action` (case-insensitive): `dash`, `dodge`, `disengage`, `hide`, `help`, `shove`, `grapple`, `search`, `study`, `utilize`, `stand`. `TargetId` for help/shove/grapple/study (Help requires an ally other than self). `SkillId` for search/study (`search`: insight/medicine/perception/survival, default Perception; `study`: arcana/history/investigation/nature/religion, default Investigation). `ObjectId` for utilize as `door:<id>`, `trap:<id>`, or `loot:<id>`; `Operation` is `open`, `close`, `pick`, `disarm`, or `pickup` (simple open/close/pickup use free object interaction if available else Action; pick/disarm require carried Thieves' Tools and use Action; must be adjacent per rules). `stand` removes Prone by spending half Speed movement (no Action; fails when movement is insufficient or Speed is 0); moving while Prone crawls at double movement cost and does not stand up. Search detects hidden traps/secret doors in scene; Study reveals target info on success (DC 15); Utilize applies door/trap/loot events to state/inventory, and prying locked doors requires carried Smith's Tools (Strength tool check DC 20). |
| `CombatBonusActionRequest` | `PlayerId`, `GameId`, `Action` | Current actor only, requires Bonus Action allowance. Known ids: `second-wind` (if feature resource remaining; heals 1d10+level), `cunning-dash` (adds Speed movement this turn), `cunning-disengage` (sets `IsDisengaged=true`). Check `Combat.AvailableBonusActions` for availability; unsupported ids return failure. |
| `CombatCastSpellRequest` | See Section 11.4 | Casts a spell during combat (or non-offensive beneficial spells during exploration). Consumes action/slot/source, checks range/targeting/visibility/line of effect rules, resolves area/multi-target spells. |
| `CombatReadyRequest` | See Section 11.5 | Takes the Ready action with a structured trigger + fixed payload; consumes Action and requires a Reaction available; no existing readied action. |
| `CombatReactionRequest` | `PlayerId`, `GameId`, `PendingReactionId`, `Accept` | Only during `Phase == AwaitingReaction`. Must control the current `PendingReaction.ReactorId`. `PendingReactionId` should equal `PendingReaction.PendingReactionId`; sending `Guid.Empty` is also accepted as "current window". `Accept=true` uses the Reaction; `false` passes. Stale/mismatched id fails softly with `Success=false` ("Pending reaction window is no longer active."). |
| `UseItemRequest` | See Section 11.6 | Uses a consumable/usable item in combat or exploration. |
| `UseCharacterOptionRequest` | See Section 11.7 | Activates a structured chosen option in combat (`CombatActionKind.UseOption`) or exploration. |

### 11.4 Spell casting (`CombatCastSpellRequest`)

Fields:

| Key | Field | Notes |
|---:|---|---|
| 0–1 | `PlayerId`, `GameId` | Session/player. |
| 2 | `SpellId` | Required content spell id. Use `GameCharacterDetailResponse.CastableSpells[].SpellId`. |
| 3 | `TargetId?` | Single target for single-target/attack spells or healing ally; omit for self-only/area-origin casts. |
| 4 | `SlotLevel?` | Upcast slot level (`>= spell.Level`); omit/null for cantrips or feature sources. If provided with `CastSourceKind=SpellSlot` (or no CastSourceKind), selects slot. |
| 5 | `TargetIds?` | Explicit targets for `MultipleCreatures` spells (respect `GameSpellOptionMessage.MaxTargets`). |
| 6–8 | `OriginX?`, `OriginY?`, `OriginZ?` | Area origin/direction cell. For Area spells, origin/direction determines affected combatants on grid; if any origin component provided, missing components default to `0`. |
| 9 | `MetamagicOptions?` | Chosen Metamagic option ids (e.g. Transmuted/Heightened/Subtle etc. as supported by content/options). |
| 10 | `MetamagicDamageType?` | Replacement damage type for Transmuted Spell (validate via `KnownSpells`/detail; unsupported options reject). |
| 11 | `MetamagicTargetId?` | Target for Heightened Spell (or option-specific target). |
| 12 | `SummonFormId?` | Familiar form id for `find-familiar`; optional (rules choose default/validate). |
| 13 | `CastSourceKind?` | Integer `SpellCastSourceKind`: `0 Cantrip`, `1 SpellSlot`, `2 Ritual`, `3 FreeCast`, `4 Innate`, `5 AtWill`. |
| 14 | `CastSourceId?` | Optional free-cast source key. |
| 15 | `UseFeatureCast` | When true and no explicit source, server picks the first available Innate/AtWill/FreeCast source for this spell (errors if none). |

Rules and client guidance:

- **Spell metadata comes from `GameCharacterDetailResponse`**: `CastableSpells[]` (cantrips, prepared, innate, at-will, free-cast) and `KnownSpells[]` (all known/spellbook with prepared flags) contain `GameSpellOptionMessage`: `SpellId`, `Name`, `Level`, `CastingTime`, `TargetsSelfOrAlly`, `School`, `Range`, `Duration`, `Components`, `Description`, `IsPrepared`, `Concentration`, `Ritual`, `Unsupported`, `UnsupportedReason`, `RangeKind` (`Self`, `Touch`, `Feet`, `Miles`, `Sight`, `Unlimited`, `Special`), `RangeFeet?`, `TargetingKind` (`Self`, `SingleCreature`, `MultipleCreatures`, `Area`, `Touch`, `Object`, `Location` strings), `AreaShape?` (e.g. `Sphere`, `Cylinder`, `Emanation`, `Cube`, `Cone`, `Line`), `AreaSizeFeet?`, `MaxTargets?`.
- Respect `Unsupported == true`: server rules may reject or treat the spell as unsupported; disable it in pickers and show `UnsupportedReason`.
- **Range**: Server validates `Self` (self or same-team ally), `Touch` (5 ft), `Feet` (Chebyshev distance × 5 <= value), `Miles` (value × 5280 ft), and no cap for `Sight`/`Unlimited`/`Special`. Validate in UI for preview, but server is authority.
- **Area / multi-target**: `MultipleCreatures` requires one or more explicit `TargetIds` within range and enforces `MaxTargets`. `Area` computes affected combatants from grid origin/direction using deterministic Chebyshev geometry: Sphere/Cylinder/Emanation distance <= size; Cube distance <= size/2; Cone 90° from caster toward direction cell; Line straight 8-direction ray 1 cell wide. Self Cone/Line use a direction cell and exclude caster; other areas include every living combatant in area, including allies and caster if inside (friendly fire). Damage/healing dice for save/automatic effects are rolled once per cast effect, attack-roll spells per target; each target resolves its own save/attack/conditions/concentration. Direct single-target targets must be visible to the actor; area/multi-target with origin bypasses per-target visibility validation (targets are affected by area regardless of visibility).
- **Slot/upcast**: For leveled spells, choose `SlotLevel` or `CastSourceKind`; if omitted, exploration casting picks a default/valid source, while combat uses rules' source selection. Check `SpellSlots` and `MaxSpellSlots` (keyed spell level; cantrip level 0) before offering slots. Higher slot levels upcast. `SlotLevel` may be sent by itself (treated as SpellSlot source).
- **Exploration casting (`InCombat=false`)**: `HandleExplorationCastSpell` validates conscious/active character, spell exists, rejects offensive-only spells ("There are no hostile targets to cast ..."), resolves Metamagic/familiar form, selects source (default or feature cast), consumes slot/source, applies healing/temp HP or other beneficial effects. For healing, `TargetId` defaults to self; target must not be dead; healing is applied up to MaxHp and removes `unconscious` effect. The server does not run combat action economy outside combat; time/duration handling follows rules.
- **Combat casting** uses `ApplyCombatAndAdvance` (same validation/target rules, action/slot/allowance, automatic reactions/monster turns). A spell cast may end Hidden (`Verbal` components or attack roll rules), break concentration, trigger reactions, etc.; read snapshot/message.

### 11.5 Ready and reaction windows (`CombatReadyRequest`, `CombatReactionRequest`)

Readied action flow:

1. On your turn, send `CombatReadyRequest` with trigger fields and payload fields. Requires Action allowance, at least one Reaction available, and no existing readied action. Readied spells consume slot/source and concentration at Ready time; non-spell readied actions expire at start of your next turn (and lost on death/incapacitation). The server returns `GameActionResponse` and `Combatants[].ReadiedAction` describes the stored trigger/payload.
2. When a trigger matches (e.g. hostile enters range, attacks, casts a spell, turn starts/ends; or opportunity attack on movement), the server opens a blocking `AwaitingReaction` window, pushes tailored snapshots. `Combat.PendingReaction` identifies the current reactor and trigger subject (unless hidden from you, in which case `PendingReaction` is masked to null).
3. Only the player owning `PendingReaction.ReactorId` sends `CombatReactionRequest { PlayerId, GameId, PendingReactionId = PendingReaction.PendingReactionId, Accept }`. Accept resolves the readied payload/opportunity attack; pass declines. Resolution can open nested reaction windows (e.g. readied movement draws opportunity attacks step by step; reaction attack can satisfy another ready) and can suspend/resume movement. The snapshot always exposes only the active top frame.
4. AI monsters automatically accept eligible opportunity attacks/readied reactions; disconnected players auto-pass; ineligible reactors auto-pass. After the window resolves, automatic monster turns resume if it is a monster turn; a player whose turn it is receives updated snapshot.

`CombatReadyRequest` field contract:

| Key | Field | Values |
|---:|---|---|
| 0–1 | `PlayerId`, `GameId` | |
| 2 | `TriggerKind` | `CombatTriggerKind` int: `0 TurnStarted`, `1 TurnEnded`, `2 EnteredRange`, `3 LeftRange`, `4 Attacked`, `5 Damaged`, `6 SpellCast`, `7 ConditionApplied`, `8 Dropped`. |
| 3 | `TriggerSubject` | `CombatTriggerSubject` int: `0 Any`, `1 Self`, `2 Ally`, `3 Hostile`, `4 Specific`. |
| 4 | `TriggerSubjectId?` | Required when subject is Specific (combatant id). |
| 5 | `TriggerRangeFeet?` | Range in feet for EnteredRange/LeftRange triggers. |
| 6 | `TriggerConditionId?` | Condition id for ConditionApplied triggers. |
| 7 | `TriggerAttackOutcome` | `CombatAttackOutcome` int: `0 Any`, `1 Hit`, `2 Miss`, `3 Critical` (used with Attacked trigger). |
| 8 | `PayloadKind` | `CombatActionKind` int for readied payload: `0 Attack`, `1 Move`, `5 Help`, `6 Grapple`, `7 Shove`, `8 CastSpell`, `11 Search`, `12 Study`, `13 Utilize`. Other kinds invalid. |
| 9 | `TargetId?` | Optional payload target; defaults to trigger subject for Attack/Grapple/Shove/Study where rules allow. |
| 10 | `TargetIds?` | Optional payload multiple targets (spell payloads). |
| 11–13 | `OriginX?`, `OriginY?`, `OriginZ?` | Optional payload spell area origin (any provided defaults missing components to 0). |
| 14–16 | `DestinationX?`, `DestinationY?`, `DestinationZ?` | Optional payload movement destination (any provided defaults missing components to 0). |
| 17 | `SpellId?` | Spell id for CastSpell payload. |
| 18 | `SlotLevel?` | Slot level for readied spell (if null, defaults to spell's base/other source rules; readied spells generally require Action cast time spells). |
| 19 | `SkillId?` | Skill id for Search/Study payload. |
| 20 | `ObjectId?` | Object id for Utilize payload (`door:<id>`, etc.). |

Invalid trigger/payload combinations or unknown kinds/ranges/subjects reject at Ready validation with `Success=false` and a message. Readied action summary is in `GameReadiedActionMessage`; current pending window in `GamePendingReactionMessage`.

### 11.6 Using items (`UseItemRequest`)

`UseItemRequest { PlayerId, GameId, ItemId, TargetId? }`:

- Uses a direct-use item by **content item id** (`ItemId`, e.g. a potion/healing item/usable wand or charge item). The character must own a quantity > 0 of that item; if charges/type are usable, server consumes one unit (and charges as rules dictate).
- Outside combat: controlled character must be conscious; usable item classification comes from content mechanics (healing effects, potions, wands with charges, etc.). Unknown/non-usable/already-unowned items reject with `Success=false`.
- In combat: must be current actor's turn; potions/`consume:bonus-action` use Bonus Action, otherwise Action; requires allowance. Healing targeting: `TargetId` defaults to self; target must be a living character (dead target rejected); healing applies up to MaxHp, clears `unconscious` condition if HP > 0; combatant HP/character copies updated. Non-healing item effects are resolved by rules (e.g. wands/spells/conditions); check `Message` and snapshot.
- Hotbar note: items are bound client-side by content `ItemId`; use `UseItemRequest` with that id; server does not store hotbars. See Section 12.6.

### 11.7 Structured options (`UseCharacterOptionRequest`)

`UseCharacterOptionRequest { PlayerId, GameId, OptionId, TargetId?, TargetIds?, ItemId?, DamageType? }` activates a structured chosen option. Discover available options via `GameCharacterDetailResponse.OptionActions[]` (`GameOptionActionMessage`: `Id`, `Name`, `Description`, `Kind`, `Activation`, `Trigger`, `Resource`, `Cost`, `PerTurn`, `Recharge`, `RemainingUses?`, `MaxUses?`, `SelectedValues[]`). `Id` is the stable `OptionId` to send.

- **In combat**: handler maps to `CombatActionKind.UseOption` with `TargetId`/`TargetIds`/`ItemId`/`DamageType`; server validates option ownership, activation/action economy, targets, resources. Implemented combat option ids include `pact-of-the-blade`, `gaze-of-two-minds`, `gift-of-the-protectors`, `familiar-attack`, `investment-resistance`; content-driven options from `OptionActions[]` are the authoritative list.
- **Outside combat (exploration)**: handler supports:
  - `pact-of-the-blade`: configure pact weapon using `ItemId` and optional `DamageType` (binds pact weapon item and damage type).
  - `gaze-of-two-minds`: requires a willing allied active-party `TargetId` (not self), stores gaze target on the character.
  - `gift-of-the-protectors`: `TargetIds` (or `TargetId`, default self) names active-party characters as protector wards; validates option known and slot limits.
  - `investment-resistance`: uses `DamageType` to activate familiar resistance; validates option known/uses.
  - Other exploration option activations return "Unsupported exploration option activation ..." failure; not all option actions are usable outside combat.
- Responses are `GameActionResponse` with `Success`/`Message`/`Snapshot`; details (pact weapon, familiar form, gaze target, wards, resistance) also appear in `GameCharacterDetailResponse.ExtraSheetRows`/`OptionActions`.

### 11.7a Class features and pickpocketing

- `GameCharacterDetailResponse.ClassFeatures[]` lists direct class/subclass feature actions (`GameClassFeatureMessage`). Send `UseClassFeatureRequest { PlayerId, GameId, FeatureId, TargetId?, TargetIds?, OptionId?, SpellId?, ItemId?, DamageType?, Ability?, Amount?, SlotLevels?, SkillId?, ObjectId? }`; the server validates unlock/resource/action economy and returns `GameActionResponse` (combat maps to `CombatActionKind.UseFeature`).
- Pickpocketing is a two-step exploration flow (not allowed in combat): `GetPickpocketOptionsRequest` returns nearby NPC/merchant targets with DC, copper, and stealable items; `ExplorationPickpocketRequest` attempts a Dexterity (Sleight of Hand) check and transfers the chosen item/currency on success. Failure sets `Detected=true`, no transfer occurs, and the server records the `Petty Theft` crime against the appropriate jurisdiction (heat/bounty) and marks the target hostile.

### 11.8 Conditions, active effects and duration

`GameActiveEffectMessage` appears in party members, combatants, and character detail:

| Field | Meaning |
|---|---|
| `Id` | Effect identifier (e.g. hidden effect id). |
| `Name` | Display name. |
| `ConditionId?` | Condition content id when this effect represents a condition (e.g. `unconscious`, `prone`, `hidden-invisible`). |
| `Description` | Rules/display description. |
| `DurationType` | Integer `DurationType` (Domain): `0 Instantaneous`, `1 Rounds`, `2 Minutes`, `3 Hours`, `4 Days`, `5 UntilDispelled`, `6 UntilTriggered`, `7 Special`. |
| `DurationValue` | Numeric duration in the units implied by `DurationType` (`0` when none). |
| `DurationBoundary` | Integer `DurationBoundary`: `0 None`, `1 StartOfTurn`, `2 EndOfTurn`, `3 RoundTick`, `4 ExplorationClock`. |
| `DurationText` | Server-formatted display text. |
| `RequiresConcentration` | Whether maintaining the effect requires concentration. |
| `SourceName?` | Public source display name when known. |

Concentration state is on party/character detail (`ConcentrationSpellId`, `ConcentrationSpellName`, `ConcentrationDurationText`); taking damage can trigger concentration checks; replacing concentration ends the previous effect. Conditions are applied/removed by rules; `DeathSaveSuccesses/Failures`, `IsStable`, `IsDead`, `Exhaustion` are separately exposed.

### 11.9 Combat targeting and visibility rules

- Direct single-target actions (`CombatAttackRequest`, single-target `CombatCastSpellRequest`, `CombatSpecialActionRequest` with a `TargetId`, `UseItemRequest` healing target, etc.) are server-validated for visibility/awareness; targeting an unseen hidden enemy returns failure (`Target is not visible.` or similar).
- Area spells with an explicit `Origin` and multi-target spell effects bypass per-target visibility validation for opponents; area effects hit occupants regardless of visibility (including allies/caster as rules dictate). `MultipleCreatures` still requires explicit target ids; server validates range/caps and visibility via its rules.
- Only visible combatants are present in `Combat.Combatants`; UI target pickers should be built from that list. If an enemy disappears from `Combat.Combatants` after hiding/moving, remove it as a live target (you may keep client-local last-known marker only for presentation).
- `Combat` and `Snapshot` are tailored per observer; always re-read the returned/pushed snapshot for the authoritative set of visible combatants and current actor.

---

## 12. Character Sheet, Inventory & Level-Up

### 12.1 Character detail (`GetCharacterDetailRequest`)

`GetCharacterDetailRequest { PlayerId, GameId, CharacterId? }`:

- Without `CharacterId` (or empty), resolves the caller's controlled active-party character. With `CharacterId`, the server returns it only if the character is owned by `PlayerId` **and** is in the active party; otherwise `LobbyErrorEvent { Code="character_not_found" }`.
- Response `GameCharacterDetailResponse` is the full character sheet for UI/inventory/spellcasting decisions (72 keys; full table in catalog). Key groups:
  - Identity: `CharacterId`, `Name`, `ClassId`/`ClassName`, `SpeciesId`/`SpeciesName`, `LineageId?`, `BackgroundId`/`BackgroundName`, `Level`, `Alignment?`.
  - Defenses/stats: `CurrentHp`, `MaxHp`, `TemporaryHp`, `ArmorClass`, `Initiative`, `Speed`, `ProficiencyBonus`, `HitDie`, `AbilityScores` dictionary (`Strength`, `Dexterity`, `Constitution`, `Intelligence`, `Wisdom`, `Charisma`), `SavingThrows[]`, `Skills[]`, `PassivePerception`, `SpellSaveDC?`, `SpellAttackBonus?`, `ExpertiseSkills[]`, `ToolProficiencies[]`, `WeaponProficiencies[]`, `ArmorTraining[]`, `Languages[]`, `Feats[]`, `Traits[]`.
  - Features/resources: `Features[]` (`GameFeatureSummaryMessage { Id, Name, Description, RemainingUses?, MaxUses? }`), `WeaponMasteries[]` (labels with mastery property), `WeaponAttacks[]` (formatted lines), `ExtraSheetRows` dictionary (custom content rows; e.g. `"Pact Weapon"`, `"Familiar"`, `"Gaze of Two Minds"`, `"Gift of the Protectors Wards"`, `"Familiar Resistance"`).
  - Inventory/equipment: `Inventory[]` (`GameInventoryEntryMessage` with `EntryId`, `ItemId`, `Name`, `Quantity`, `Weight`, `Description`, `EquippedSlot?`, `Attuned`, `Charges`, `IsContainer`, nested `Contents[]`, `AllowedSlots[]`, `IsUsable`, `TargetsEnemy`, `RequiresAttunement`, `AttunementPrerequisite?`, `IsCursed`, `Detail?`, `AttunementPrerequisitesMet`), `Equipped[]` (`Slot`, `EntryId`, `ItemId`, `Name`, `Detail?`), `TotalWeight`, `CarryCapacity`, `Currency` dictionary `cp/sp/ep/gp/pp`. Food/drink items (`Food` type plus `rations`, `ale-mug`, `bread-loaf`) are usable and consumed by `UseItemRequest`.
  - Spellcasting: `Cantrips[]`, `PreparedSpells[]`, `Spellbook[]` (display names), `SpellSlots`/`MaxSpellSlots` dictionaries keyed spell level, `CastableSpells[]`, `KnownSpells[]`, `CanPrepareSpells`, `PreparedSpellLimit`, `PrepareSpellCandidates[]`.
  - Effects/status: `Exhaustion`, `IsDead`, `ConcentrationSpellId/Name`, `ConcentrationDurationText?`, `ActiveEffects[]`, `InCombat`, `IsStable`, `DeathSaveSuccesses`, `DeathSaveFailures`.
  - Progression: `ExperiencePoints`, `NextLevelXp`, `PendingLevelUps`.
  - Options/rest: `OptionActions[]` (`GameOptionActionMessage`), `ShortRestSwapGroups[]`, `LongRestSwapGroups[]` (`GameRestSwapGroupMessage { Key, Title, Prompt, MinPicks, MaxPicks, CurrentOptionIds[], Options[] }`), `AttunedCount`, `MaxAttuned`, `WeaponMasteryReplaceOptions[]`/`WeaponMasteryLearnOptions[]` (`GameWeaponMasteryOptionMessage { ItemId, Name, MasteryProperty }`).
- `GameItemDetailMessage` on entries/equipped/merchant items carries rich item metadata: `Type`, `Category`, `Rarity`, `ValueCopper`, `Weight`, `Size`, `AllowedSlots[]`, weapon fields (`Damage`, `DamageType`, `VersatileDamage`, `WeaponProperties[]`, `MasteryProperty`, `RangeNormalFeet?`, `RangeLongFeet?`, `AmmunitionType?`), armor fields (`ArmorType?`, `BaseArmorClass?`, `ArmorClassBonus?`, `StrengthRequirement?`, `StealthDisadvantage`), `Effects[]`, attunement, charges (`MaxCharges?`, `Recharge?`), tool (`ToolCategory?`, `ToolAbility?`, `ToolUse?`, `ToolProficiencyId?`), container fields (`IsContainer`, `ContainerCapacityWeightLb?`, `ContainerUsedWeightLb`, `ContainerCapacityCount?`, `ContainerUsedCount`, `ContainerAllowedItemType?`, `ContainerMaxItemSize?`, `ContainerExtradimensional`, `ContainerWeightlessContents`), spell casting from item (`SpellId?`, `ChargesPerCast?`, `SpellCastLevel?`), `Unsupported`, `UnsupportedReason?`, `Description`.
- Character detail is **not pushed** by the server; it is fetched on demand (the TUI refreshes it before hotbar rendering/management screens). After a state-changing management response, use the refreshed `Detail` embedded in the response; after other actions, re-fetch detail if your UI needs updated sheet/inventory.

### 12.2 Inventory/equipment management

These requests require `PlayerId`, `GameId`, optional `CharacterId` (defaults to controlled active character; must be owned and active-party), and return either `GameInventoryActionResponse { Success, Message, Detail }` (equip/unequip/container) or `GameCharacterManagementResponse { Success, Message, Detail, Snapshot }` (prepare spells, attune/end attunement, drop). Validation failures for inventory operations are generally **embedded** (`Success=false` + message + refreshed detail), while missing session/character returns `LobbyErrorEvent` (`game_not_found`/`character_not_found`).

| Request | Fields | Behavior / constraints |
|---|---|---|
| `EquipInventoryItemRequest` | `EntryId`, `Slot?` | Out of combat only (cannot change equipment in combat). Finds entry by `EntryId`; `Slot?` integer `EquipmentSlot`; if omitted, server picks first allowed free slot; if item has no allowed slots defaults to `Container`; equips replacing/unequipping displaced items (message lists displaced). Returns `GameInventoryActionResponse`. |
| `UnequipInventoryItemRequest` | `EntryId`, `Slot?` | Out of combat only. Unequips the entry (optionally from specific `Slot`). `GameInventoryActionResponse`. |
| `InsertIntoContainerRequest` | `ContainerEntryId`, `ItemEntryId`, `Quantity` | Out of combat only; container/item must be top-level inventory entries; quantity minimum 1 (server clamps `Math.Max(1, Quantity)`); rules validate capacity/type/size/extradimensional/weight. `GameInventoryActionResponse`. |
| `ExtractFromContainerRequest` | `ContainerEntryId`, `ContainedEntryId`, `Quantity` | Out of combat only; moves nested entry to top-level inventory; validates quantity. `GameInventoryActionResponse`. |
| `PrepareSpellsRequest` | `PreparedSpellIds[]` | Out of combat, alive and conscious, caster; `CanPrepareSpells == true` (open post-Long-Rest preparation window) and not dead; validates against caster's prepared limit/candidates. If spell set unchanged, returns success "Prepared spells unchanged." (window preserved); otherwise updates and consumes the preparation window. `GameCharacterManagementResponse`. |
| `AttuneInventoryItemRequest` | `EntryId` | Out of combat, active party, alive/conscious; item owned, requires attunement, meets prerequisites, attunement cap not exceeded (validated up front). Starts a **focused Short Rest** (1h, whole-party recovery) with shared-time vote behavior (immediate solo/lone voter; pending proposal otherwise). Applies attunement only on approval; cursed items may take hold with warning. `GameCharacterManagementResponse` (or `LobbyErrorEvent` if session/character missing; prechecks embedded). |
| `EndAttunementInventoryItemRequest` | `EntryId` | Out of combat, active party, alive/conscious; item must be attuned (validator rejects invalid up front). Also a focused Short Rest with shared-time vote; applies end-attunement on approval. `GameCharacterManagementResponse`. |
| `DropInventoryItemRequest` | `EntryId`, `Quantity` | Out of combat, active party, alive/conscious, currently exploring a local scene with position; item entry owned; quantity `1..entry.Quantity`; cannot drop equipped cursed attuned item. Removes quantity from inventory and creates a `GroundLoot` at character's cell; snapshot includes it in `Loot`. `GameCharacterManagementResponse`. |
| `UseToolRequest` | `ItemId`, `Dc?` | Out of combat tool-use ability check with a carried tool (DC 5-30, default 15); advances game clock 10 minutes; returns `GameActionResponse` and reports trained/expertise/untrained status in message. |

Attunement/drop failed validations return `Success=false` in the management response and refreshed `Detail`/`Snapshot`; do not look for a structured `Code` there.

### 12.3 Currency and item convenience

- Equip/unequip/sell uses **`EntryId`** (inventory entry), not item content id; merchant buy uses content `ItemId`; loot pickup uses `LootId`.
- Containers expose nested `Contents[]` recursively; `AllowedSlots[]` uses `EquipmentSlot` ints (`0 Armor`, `1 MainHand`, `2 OffHand`, `3 Head`, `4 Neck`, `5 Cloak`, `6 Wrists`, `7 Hands`, `8 Waist`, `9 Legs`, `10 Feet`, `11 Ring1`, `12 Ring2`, `13 Container`).
- `GameInventoryEntryMessage.EntryId` is generated by the server and stable for the current inventory entry; after container splits/sells/drops, re-read detail rather than caching entry ids across responses.
- `CurrentHp`/`MaxHp` on detail reflect non-combat exploration state; during combat, prefer `Combat.Combatants[]` for HP/temp HP/conditions and re-fetch detail for sheet/inventory.

### 12.4 Level-up flow

When a character has pending level-ups (shown by `PendingLevelUps` in snapshot/detail), the owning player can level up their controlled character:

```text
GetLevelUpOptionsRequest { PlayerId, GameId }
  └─▶ LevelUpOptionsResponse { CharacterId, CharacterName, ClassId, ClassName,
        CurrentLevel, NextLevel, PendingLevelUps, HitDie, ConstitutionModifier,
        FixedAverageHpGain, MinRolledHpGain, MaxRolledHpGain,
        AbilityOptions[], PendingGroups[], SkippedChoiceNotes[] }

PreviewLevelUpRequest { PlayerId, GameId, Selection: LevelUpSelectionMessage }
  └─▶ LevelUpPreviewResponse { CanCommit, PendingGroups[], Errors[], Preview, SkippedChoiceNotes[] }

LevelUpCharacterRequest { PlayerId, GameId, Selection: LevelUpSelectionMessage }
  └─▶ GameActionResponse { Success, Message, Snapshot }
```

- `GetLevelUpOptionsRequest` requires active controlled character with pending XP; errors `LobbyErrorEvent` `level_up_unavailable` (no character/no pending XP/rule error).
- `LevelUpOptionsResponse.PendingGroups[]` is an ordered list of `LevelUpChoiceGroupMessage { Key, Kind, Title, Prompt, MinPicks, MaxPicks, Options[] }`, where `Kind` is `LevelUpChoiceKind` (`0 HitPointGain`, `1 Subclass`, `2 AbilityScoreIncreaseOrFeat`, `3 FeatureChoice`, `4 Cantrips`, `5 PreparedSpells`, `6 Spellbook`, `7 Invocations`, `8 OptionSubChoice`). `Options` are `LevelUpChoiceOptionMessage { Id, Label, Description, Metadata? }`. Client should render required picks and build `LevelUpSelectionMessage` from those keys/options.
- `LevelUpSelectionMessage` fields:
  - `HitPointGainMode?`: `0 FixedAverage`, `1 Rolled` (use option's `FixedAverageHpGain`/`MinRolledHpGain`/`MaxRolledHpGain` for preview labels; rolling is server-side on commit).
  - `SubclassId?` for subclass choice.
  - `AbilityScoreIncreases?` dictionary ability name → increase (ASI, respects `AbilityOptions[].CurrentScore`/`Cap`).
  - `FeatId?`, `FeatAbilityIncrease?` (ability name) for feat selection.
  - `FeatureChoices?` dictionary group key → selected option ids[] for generic feature choices.
  - `CantripChoices[]`, `PreparedSpellChoices[]`, `SpellbookChoices[]`, `InvocationChoices[]` for spell/invocation picks.
  - `SubChoices?` dictionary sub-choice key → selected option ids[] (option-scoped sub-choices).
- `PreviewLevelUpRequest` is non-mutating; `LevelUpPreviewResponse.Preview` shows `MaxHpBefore/AfterMin/AfterMax`, `HpGainMin/Max`, `RolledHp`, ability maps before/after, subclass/feat, `NewFeatureNames[]`, `ChosenFeatures[]`, new spell names, spell slots before/after. `Errors[]` carries `Code`, `Message`, `GroupKey?` validation errors; `CanCommit` tells whether commit will be accepted. Missing selection/preview errors return `LobbyErrorEvent` (`invalid_level_up_selection` for conversion failure, `level_up_unavailable` if preview unavailable).
- `LevelUpCharacterRequest` commits: only out of combat, controlled character not dead, pending level-ups > 0; valid selection converted to choices; rules level-up applies once (with RNG for rolled HP), consumes pending level, updates character and snapshot, requests autosave, returns `GameActionResponse` with summary message/XP features unlocked. Invalid selections/combat/dead/no pending return either `LobbyErrorEvent` (`game_not_found` only) or `GameActionResponse{Success=false}` (conversion/rule errors). Preview first to avoid consuming a pending level with a bad choice; the server does not partially apply a failed commit.

### 12.5 Character sheet and rest choices

- `GameCharacterDetailResponse.ShortRestSwapGroups` / `LongRestSwapGroups` list rest-swappable choices with `Key`, `Title`, `Prompt`, `MinPicks`, `MaxPicks`, `CurrentOptionIds[]`, and `Options[]`. Send selected option ids in `RestCharacterChoiceMessage.ChoiceUpdates[group.Key]` on `ExplorationRestRequest.CharacterChoices` or `VoteSharedTimeActionRequest.CharacterChoices`.
- `WeaponMasteryReplaceOptions` / `WeaponMasteryLearnOptions` supply valid `ItemId`/`Name`/`MasteryProperty` labels for the Long Rest swap fields `SwapOutWeaponMasteryId` / `SwapInWeaponMasteryId`; both must be sent together and valid.
- `PrepareSpellCandidates[]` lists legal prepared-spell candidates for `PrepareSpellsRequest`; `PrepareSpellLimit` is the allowed count. `CanPrepareSpells` is false during combat or when no Long Rest window is open.
- Short Rest Hit Dice spending uses `GamePartyMemberSnapshotMessage.HitDiceRemaining` and `HitDiceTotal`; the server rolls and applies each die, minimum 1 healing per die, during rest execution, and reports per-die notes in the rest result message.

### 12.6 Hotbar and client-side quick slots

The server has **no hotbar protocol message and stores no hotbar assignments**. A hotbar is purely a client feature mapped to the normal action requests:

- A slot binds a character (`CharacterId`) to either an **item content id** or a **spell content id** (plus cached display name/kind if desired). The reference TUI persists per-character 10-slot hotbars (digits 0–9) in its local `ClientSettings` (schema version 2), not in server state.
- Activating an item slot sends `UseItemRequest { PlayerId, GameId, ItemId, TargetId? }` after gathering any target prompt; activating a spell slot sends `CombatCastSpellRequest { PlayerId, GameId, SpellId, SlotLevel?, TargetId?, ... }` and reuses the normal slot/upcast/targeting/metamagic/feature-cast prompts. It may also map to `UseCharacterOptionRequest` if you choose to bind options, though the TUI hotbar is item/spell only.
- Before offering a slot, evaluate availability from the latest `GameCharacterDetailResponse` (`Inventory` with `IsUsable`, `CastableSpells`/`KnownSpells`, `SpellSlots`, `InCombat`, `IsDead`, `CurrentHp`) and `GameSnapshotResponse` (`InCombat`, `ActiveParty` conditions). If unavailable, show a reason instead of sending. The server still validates every request; never bypass server checks.
- Hotbar assignments should persist locally across sessions (per character id); they are not synchronized to other clients or included in saves. Assignment UI can be client-local; contextual "assign to hotbar" flows just store the item/spell id locally.

---

## 13. Dialogue, Quests, Merchants & Factions

### 13.1 Local-scene actors in snapshots

Before interacting, use the snapshot arrays:

- `Npcs[]` — `NpcId`, `Name`, `Title?`, `Attitude` (`Friendly`/`Indifferent`/`Hostile`), `DialogueId?`, `X`, `Y`, `Z` (`-1` unplaced).
- `Merchants[]` — `MerchantId`, `Name`, `MerchantType`, `X`, `Y`, `Z` (`-1` unplaced).
- `Exits[]` — exit triggers/targets/coordinates.
- Interaction proximity: dialogue and merchant inventory/trade require the controlled character to be adjacent to a placed NPC/merchant: same `Z` and `max(|dx|, |dy|) <= 1`. If too far, the server returns `LobbyErrorEvent { Code="too_far" }` with a helpful coordinate message (for dialogue start and merchant lookup/trade). If the NPC/merchant has no coordinates (unplaced), proximity check is skipped.

### 13.2 Dialogue flow

```text
StartDialogueRequest { PlayerId, GameId, NpcId (NPC id or explicit dialogue id) }
  └─▶ DialogueStateResponse {
        DialogueId, NodeId, Speaker, Text, Choices[], Ended, Feedback[], Snapshot?
      }
      or LobbyErrorEvent { dialogue_not_found, too_far, dialogue_node_not_found, game_not_found, character_not_found }

Loop while !Ended:
  ChooseDialogueOptionRequest { PlayerId, GameId, DialogueId, ChoiceId }
    └─▶ DialogueStateResponse (next node or ended state)
        or LobbyErrorEvent { no_active_dialogue, choice_not_found, choice_unavailable, game_not_found, character_not_found }
```

Details:

- Active dialogue state is keyed per player (`world.ActiveDialogues[PlayerId] = (DialogueId, NodeId)`); multiple players can talk to different/same NPCs independently. `ChooseDialogueOptionRequest.DialogueId` should match the current response `DialogueId`; the handler resolves from the player's active dialogue state and validates the choice against the current node.
- `StartDialogueRequest.NpcId` lookup order: generated dialogue for that NPC id (procedural worlds), direct dialogue keyed by the string, then first dialogue whose `NpcId` matches. `NpcId` can be an NPC id or explicit dialogue id. `too_far` checks generated/static NPC definition coordinates.
- `DialogueStateResponse`:
  - `DialogueId`, `NodeId`, `Speaker`, `Text` (interpolated server-side for the acting character/world state).
  - `Choices[]` — `DialogueChoiceMessage { ChoiceId, Text, Available, DisabledReason?, EndsDialogue }`. Unavailable choices may be omitted (if content config says hide when unavailable) or included with `Available=false` and `DisabledReason`; disabled choices are not selectable. `ChoiceId` values are content ids; send the exact id. A synthetic choice with `ChoiceId="radiant-turn-in"` is appended to entry node choices when a ready radiant quest can be turned in at that NPC; selecting it completes the turn-in and ends dialogue.
  - `Ended` — true when the dialogue has ended or there are no choices remaining; the server removes the active dialogue and applies `OnExitEffects`.
  - `Feedback` — ordered strings for skill-check rolls (`[label Check DC n] Rolled ... -> SUCCESS/FAILURE`), quest updates, rewards, effects; display alongside text/log.
  - `Snapshot?` — refreshed updated game snapshot (tailored for requester); use it to update world state/log.
- Skill checks in dialogue are resolved server-side; condition/effect changes (quest start/advance, rewards, flags, items, currency, etc.) apply via the world runtime, update snapshot.
- A dialogue node can auto-advance/end if no choices or `EndsDialogue`; check `Ended` on every response.

### 13.3 Quest journal and tracked quest

```text
GetQuestJournalRequest { PlayerId, GameId }
  └─▶ QuestJournalResponse { Quests[], TrackedQuestId?, Snapshot? } | LobbyErrorEvent

SetTrackedQuestRequest { PlayerId, GameId, QuestId? (null/empty to clear) }
  └─▶ QuestJournalResponse | LobbyErrorEvent { quest_not_trackable, game_not_found }
```

- `GetQuestJournalRequest` synchronizes radiant inventory progress and quest progress for the acting character when one is resolvable, reveals quest target scenes, and returns `QuestJournalResponse`. It is allowed while a shared-time vote is pending and does not require a controlled character (it is in the read-only/optional lists); handler resolves a controlled character if available for sync and still returns the journal.
- `QuestJournalResponse.Quests[]` includes authored quests in world quest state plus non-`Available` radiant quests:
  - `QuestJournalEntryMessage`: `QuestId`, `Name`, `Description`, `Status` string (`Active`, `ReadyToTurnIn`, `Completed`, `Failed`, `Expired`, `Reassigned`; authored uses stored status strings), `StageName`, `StageDescription`, `Objectives[]`, `Location?`, `IsTracked`, `ExpiresAtSeconds?` and `RemainingSeconds?` while an active timed radiant quest is running, `CooldownUntilSeconds?` and `CooldownRemainingSeconds?` after a repeatable quest ends (0 remaining means cooldown is complete). `Reassigned` is a terminal lapsed-bounty state (returned to the job pool; a fresh posting may be offered after cooldown); it is not an active handoff or reassignment event.
- `DismissQuestRequest { PlayerId, GameId, QuestId }` removes a terminal (`Completed`, `Failed`, `Expired`, `Reassigned`, `Abandoned`) authored/radiant entry from the journal for the party's view (persisted in `WorldState.Flags`); active/ready quests return `quest_not_dismissible`, and `QuestId="*"` dismisses all terminal entries. Expired/terminal transitions append explanatory system log notices (including replacement cooldown timing when repeatable).
- `AbandonQuestRequest { PlayerId, GameId, QuestId }` abandons an active/ready quest (`quest_not_abandonable` otherwise), clears tracking, marks it terminal `Abandoned`, and exactly revokes any faction reputation changes granted when accepting that radiant quest (recorded at acceptance in `WorldState.Counters`; idempotent/repeat-safe). It returns `QuestJournalResponse`. No completion rewards are granted.
- Radiant quest target selection is local and feasibility-gated: site/merchant/NPC targets must lie within one normal-pace travel day (~24 mi) and within half of the quest's time limit (at normal 3 mph), using effective `OverlandMap.TileMiles`; unsupported quest categories are skipped rather than selecting distant targets. Timed quests therefore offer feasible targets (e.g. ~925 mi targets for ~96h quests are rejected).
  - `QuestObjectiveMessage`: `ObjectiveId`, `Description`, `CurrentCount`, `RequiredCount`, `Completed`, `Optional`, `Location?`.
  - `QuestLocationMessage`: spatial guidance: `SiteId?`, `SceneId?`, `Name`, `Kind` (`"OverlandSite"` or `"Scene"`), `X?`, `Y?`, `IsKnown`, `IsVisited`, `IsCleared`, `IsHere`, `BearingLabel?`, `BearingDegrees?`, `DistanceMiles?`, `EtaFastSeconds?`, `EtaNormalSeconds?`, `EtaSlowSeconds?`.
- `TrackedQuestId` is the party-shared tracked quest id (null if none). `SetTrackedQuestRequest` accepts an active or `ReadyToTurnIn` authored/radiant quest id; unknown/terminal/other returns `quest_not_trackable`; null/empty clears. Setting tracking requests an autosave and returns refreshed `QuestJournalResponse`.
- `GameTrackedQuestMessage` (snapshot `TrackedQuest?`) is the compact HUD summary: `QuestId`, `Name`, `StageName`, `Status`, `ObjectiveText` (first incomplete required objective with progress, `(+N more; done/total objectives)` when multiple, "Ready to turn in" when applicable), `Location?`.
- Location guidance safety: `QuestLocationMessage` for an overland site whose `IsKnown == false` includes `SiteId`/name/kind but **omits coordinates, bearing, distance, ETA**; only discovered/known targets reveal safe metrics. Client should show text-only guidance for unknown sites and reveal travel actions only when the target is known and party is on overland/not in combat/not already there/not a scene-only target. When a quest activates a target site, the server may mark the site discovered/reveal its tile.
- The quest journal is also used to drive the TUI Journal screen; all UI travel affordances are client-side guards over `OverlandTravelPreviewRequest`/`OverlandTravelRequest`.

### 13.4 Merchants and trade

```text
GetMerchantInventoryRequest { PlayerId, GameId, MerchantId }
  └─▶ MerchantInventoryResponse | LobbyErrorEvent { merchant_not_found, too_far, game_not_found, character_not_found }

MerchantTradeRequest { PlayerId, GameId, MerchantId, Action, TargetId, Quantity }
  └─▶ GameActionResponse | LobbyErrorEvent
```

`GetMerchantInventoryRequest`:

- Resolves generated merchant or static content merchant by id; requires controlled character and adjacency if merchant has coordinates (`too_far`).
- Records NPC interaction and syncs radiant quest inventory; side effects logged/state set if feedback.
- Returns `MerchantInventoryResponse`:
  - `MerchantId`, `MerchantName`, `Description`, `MerchantCopper` (merchant's available coins), `PlayerCopper` (controlled character's total copper, capped int), `Stock[]`, `SellableItems[]`, `Services[]`, `Buyback[]`, `PlayerDetail?` (`GameCharacterDetailResponse` for the shopping character, fresh), `Recipes[]`.
  - `MerchantStockItemMessage`: `ItemId`, `Name`, `Quantity`, `PriceCopper`, `Detail?` (`GameItemDetailMessage`).
  - `MerchantSellableItemMessage`: `ItemId`, `Name`, `Quantity`, `SellPriceCopper`, `EntryId`, `Detail?`, `IsEquipped`, `IsAttuned`, `UnsellableReason?` (e.g. container not empty), `Charges`.
  - `MerchantBuybackItemMessage`: `BuybackId`, `ItemId`, `Name`, `Quantity`, `UnitPriceCopper`, `Charges`, `Detail?`.
  - `MerchantServiceMessage`: `ServiceId`, `Name`, `Description`, `CostCopper`.
  - `MerchantRecipeMessage`: `RecipeId`, `Name`, `Description`, `OutputItemId`, `OutputName`, `OutputQuantity`, `RawMaterialCostCopper`, `CommissionFeeCopper`, `TotalCostCopper`, `CraftingHours`, `RequiredTools[]` (display names; commission is performed by the merchant with station/tools supplied).
- Prices are copper pieces; merchant stock/sell price multipliers are applied server-side per merchant trade policy.

`MerchantTradeRequest`:

| Action (case-insensitive) | `TargetId` | `Quantity` | Behavior |
|---|---|---|---|
| `"buy"` | item content `ItemId` | >=1, <= stock | Pays `unitPrice * qty` from controlled character, adds item(s) to inventory, decrements merchant stock, increases merchant copper; message includes total cp. Fails softly (`GameActionResponse.Success=false`) for unknown item/low stock/insufficient coin/overflow. |
| `"sell"` | inventory `EntryId` | 1..owned quantity | Requires top-level entry, no non-empty container contents, merchant enough coin; removes item(s), creates/reuses buyback ledger entry with unit payout, adds currency to player, decreases merchant copper; unequips/ends attunement record for sold entry. |
| `"buyback"` | buyback `BuybackId` | 1..ledger quantity | Pays buyback unit price, restores item(s) (with preserved item state/charges), decrements/removes buyback ledger, adds copper to merchant. |
| `"service"` | service content `ServiceId` | must be `1` | Pays the service's base copper cost and adds it to merchant copper (rejected at the same coin in combat). `Hireling` services create a timed active service (`WorldState.Counters` + snapshot `ActiveServices[]`; duplicate active hiring rejected; dismiss via `DismissActiveServiceRequest`; expires by game clock). `Lodging` starts/advances/completes a Long Rest of the lodging duration (advances clock, restores HP/slots/resources per rest rules, respects Long Rest cooldown; fails without charging if rest cannot start). Healing/spellcasting services restore controlled character HP to max; services without an implemented effect fail without charging. |
| `"commission"` | recipe content `RecipeId` | must be `1` | Requires `AllowMerchantCommission`, no active combat, and deterministic recipe offered by this merchant; consumes any `Consumed` recipe ingredients from inventory and pays `RawMaterialCostCopper + CommissionFeeCopper` atomically, advances game clock by `CraftingHours` (or `CraftingDays * 8h` when hours is 0), adds `OutputQuantity` of the output item, and adds payment to merchant copper. Fails without charging/time advance on missing ingredients, insufficient coin, or non-commissionable recipe. |
| other | - | - | `Success=false` "Unknown merchant trade action ...". |

- Trade response is `GameActionResponse` (refreshed snapshot/message), not a fresh `MerchantInventoryResponse`; **re-request `GetMerchantInventoryRequest`** after a successful trade to refresh stock/sellables/buyback/services/player coin, and fetch `GetCharacterDetailRequest`/use `PlayerDetail` for inventory display. (The trade `Message` and snapshot are authoritative for state; merchant catalog is server-side.)
- `DismissActiveServiceRequest { PlayerId, GameId, ServiceId }` returns `GameActionResponse`; it removes an active purchased service (for example `hireling-skilled`) from `GameState.WorldState.Counters` and the snapshot `ActiveServices[]`, without refunding unused time. Expired counters are ignored by snapshots and can be replaced by purchasing the service again.
- In `MerchantInventoryResponse`/trade, `Dictionary` fields use copper base; format `Currency` breakdown for display.
- Merchants also act as NPC interactions for radiant quests (`RecordNpcInteracted`/inventory sync), so a purchase/sell/inventory open can produce quest feedback in log/snapshot.
- `UseToolRequest { PlayerId, GameId, ItemId, Dc? }` → `GameActionResponse`: outside combat, requires the controlled character to carry the tool item, resolves an ability tool check (tool ability or category default) against `Dc` (clamped 5-30, default 15) with the character's tool proficiency/expertise bonus if trained, advances the game clock by 10 minutes, and returns success/failure with the check breakdown in `Message`. Tool-use item details (`GameItemDetailMessage.ToolAbility/ToolUse/ToolProficiencyId`) drive inventory/context menus; Thieves' Tools are required for lockpicking/trap disarm checks and Smith's Tools can pry locked doors (`ExplorationDoorActionRequest.Action="pry"`).

### 13.5 Factions and bounty

`GetFactionsAndBountyRequest { PlayerId, GameId }` → `FactionsAndBountyResponse { Factions[], Jurisdictions[] }` or `LobbyErrorEvent { game_not_found }`.

- `FactionStandingMessage`: `FactionId`, `Name`, `Reputation` (numeric), `TierName`, `GuardResponse`.
- `JurisdictionStatusMessage`: `JurisdictionId`, `Name`, `Heat`, `BountyCopper`, `WantedTier`.
- Sorted by name; active factions/jurisdictions in current world runtime. Read-only and allowed during shared-time pending votes; no refresh push.

---

## 14. Overland, Procedural Worlds & Diagnostics

Procedural worlds (campaign `worldMode == "procedural"`, e.g. `endless-frontier`) have a 2D overland map layered with local generated scenes. Authored campaigns do not have an overland map; their `GetOverlandMapRequest`/overland actions return `not_procedural_world`.

### 14.1 View mode and overland map snapshot

- `GameSnapshotResponse.ViewMode`: `0 Overland` when procedural world and `CurrentSceneId` is null; `1 LocalScene` otherwise (in a generated settlement/dungeon/wilderness scene, or authored campaign). `OverlandPosition` gives party overland tile while procedural.
- To render overland, call `GetOverlandMapRequest { PlayerId, GameId }` → `OverlandMapResponse { Overland: OverlandMapSnapshotMessage }` (errors `game_not_found`, `not_procedural_world`). The map snapshot is sparse/fog-filtered (Section 9):
  - `WorldName`, `ThemeId`, `PresetId?`, `Width`, `Height`, `TileMiles`, `PartyPosition`.
  - `Tiles[]` — only revealed/visited tiles: `X`, `Y`, `Visibility` (`"Revealed"` or `"Visited"`), `Elevation` normalized `[0,1]`, `BiomeId`, `BiomeName`, `ThemeId`, `IsWater`, `HasRiver`, `RoadKind` (`"None"`, `"Trail"`, `"Road"`, `"Highway"`), `HasBridge`, `DangerTier`, `IsPassable`.
  - `Sites[]` — only discovered sites: `SiteId`, `Name`, `SiteKind` (`"Settlement"`, `"Camp"`, `"Dungeon"`, `"Ruin"`, `"Cave"`, `"Shrine"`, `"Landmark"`, `"Custom"`), `TemplateId`, `X`, `Y`, `SettlementTier` (0 = adventure site), `DangerTier`, `ThemeId`, `BiomeId`, `IsStartingSite`, `IsSettlement`, `IsVisited`, `IsCleared`, `ActiveQuestIds[]`, `IsTrackedQuestTarget`.
  - `Routes[]` — only routes whose both endpoints are discovered: `FromSiteId`, `ToSiteId`, `RoadKind`, `DistanceMiles`, `Path[]` (filtered to revealed/visited coordinates + known endpoints).
  - `PendingTravel?` — interrupted travel summary (`TargetSiteId?`, `TargetX?`, `TargetY?`, `TravelPace`, `EncounterSceneId?`, `DestinationLabel?`).
- Refresh the overland map snapshot after any overland action response's `Overland` field or when `PendingTravel`/fog may have changed; `OverlandActionResponse.Overland` already includes the refreshed filtered map snapshot for successful actions, while `GameSnapshotResponse` does not include map tiles/sites/routes (only `OverlandPosition`/`PendingTravel`/`ViewMode`) — always call `GetOverlandMapRequest` to populate/fog details.
- The map snapshot intentionally contains no master seed, no undiscovered sites, no routes through unexplored tiles, and no hidden encounter table/monster ids. Fog visuals: draw tile glyph/color from `BiomeId`/`IsWater`/`HasRiver`/`RoadKind`/`HasBridge`/`DangerTier`/`Elevation`; dim `"Revealed"` tiles vs full color `"Visited"`; unrevealed tiles blank/unknown. Use localized/theme-specific rendering client-side; no server glyphs/palette are provided for overland tiles except site/route semantics.
- Overland client rendering tips: choose party-centered or overview/camera modes locally (reference TUI uses Local/Overview and overview downsampling with visited-over-revealed priority); place discovered sites at `(X,Y)` with kind/tracked marker (! for tracked target); draw route polylines from safe `Path` only between discovered endpoints; show party at `PartyPosition`; overlay selected preview route using `OverlandTravelPreviewResponse.RoutePath`.

### 14.2 Travel preview (`OverlandTravelPreviewRequest`)

Always preview before committing one-action travel (especially from UI). `OverlandTravelPreviewRequest { PlayerId, GameId, TargetSiteId?, TargetX?, TargetY?, TravelPace }` returns `OverlandTravelPreviewResponse` (or `LobbyErrorEvent` if session auth fails; other validation failures are embedded `Success=false` with `Code`/`Message`):

- Preconditions: procedural world, not in combat, party on overland (`CurrentSceneId` null); target either `TargetSiteId` (must exist and be discovered) or both `TargetX`/`TargetY`; invalid destination returns `invalid_destination`; missing target returns `unknown_site`/`site_not_discovered`; route failure returns `travel_preview_failed`; not procedural `not_procedural_world`; in combat `in_combat`; in local scene `must_be_on_overland`.
- Response on success: `Success=true`, `Message`, `TargetLabel`, `SelectedPace` (echoes request pace), `DistanceMiles` (terrain-weighted step total), `HighwayMiles`, `RoadMiles`, `TrailMiles`, `OffRoadMiles`, `BridgeCrossings`, `RiverCrossings`, `RouteSummary` human-readable composition, `Paces[]` (`OverlandPacePreviewMessage` for Fast/Normal/Slow: `Pace`, `ElapsedSeconds`, `ArrivalClockSeconds`, `EncounterRiskChance [0,1]`, `EncounterRiskLabel`, `HazardRiskChance`, `HazardRiskLabel`, `DifficultyLabel`, `EffectsSummary` e.g. `"Perception Disadvantage, Survival Disadvantage, Stealth Disadvantage"`), `MaxEncounterInterruptions` (currently `1` per leg), and `RoutePath[]` (safe filtered coordinates; see Section 9.1).
- Read-only: preview never mutates state, advances clock, rolls RNG, or reveals fog. It is allowed during shared-time pending votes and does not require a controlled character (it is in the optional list); spectators are not allowed to send it (not in the spectator allowlist).
- Display pace comparison, route miles/types, crossings, qualitative encounter/hazard risk bands + approximate %, difficulty, and pace check effects. If target is current tile, `DistanceMiles=0`, `Paces` elapsed 0; destination is current.

### 14.3 Overland actions

All overland action requests return either `OverlandActionResponse` (for post-auth/precondition failures too, with `Success=false`, `Code`, `Message`, refreshed `Overland`/`Snapshot` where relevant) or `LobbyErrorEvent` for `game_not_found`/`not_procedural_world`. `OverlandActionResponse` fields:

`Success`, `Code?`, `Message`, `Action` (e.g. `"travel"`, `"explore"`, `"enter-site"`, `"drop-in"`, `"leave-to-overland"`, `"continue-travel"`, `"abandon-travel"`), `Arrived`, `PathTaken[]` (ordered overland coords traversed, including start), `ElapsedSeconds`, `DistanceMiles`, `EncounterTriggered`, `EncounterGroups[]` (`MonsterId`, `Name`, `Count`, `Weight`), `EncounterTableId?`, `DiscoveredSiteIds[]`, `Events[]` (`OverlandEventMessage { Kind, SubjectId?, Message? }`; kinds seen include `SiteDiscovered`, `OverlandHazard`, `OverlandEncounter`), `PendingTravel?`, `Overland?` (refreshed filtered map snapshot), `Snapshot?` (refreshed game snapshot), `EnteredSceneId?`.

| Request | Fields | Behavior |
|---|---|---|
| `OverlandTravelRequest` | `PlayerId`, `GameId`, `TargetSiteId?`, `TargetX?`, `TargetY?`, `TravelPace` | One-action A* direct travel. Preconditions: not in combat (`in_combat`), on overland (`must_be_on_overland`), procedural (`not_procedural_world`), destination: `TargetSiteId` must exist (`unknown_site`) and be discovered (`site_not_discovered`); else both X/Y (`invalid_destination`). A* path across passable tiles weighted by terrain/roads; advances clock/miles per step, marks visited, reveals tiles (sight radius), discovers sites on tile/adjacent via passive Perception, may trigger hazards and at most one encounter interruption per leg. Clears previous pending travel when committing. On success, sets party position; if encounter triggered, generates a wilderness clearing scene, enters it, spawns encounter and starts combat (with surprise rules/automatic monster turns), sets `PendingTravel` to destination + pace + encounter scene, autosaves, returns `EncounterTriggered=true`, `EncounterGroups`, `EncounterTableId`, `Events`, `PendingTravel`, `Snapshot`/`Overland`, `EnteredSceneId`. If arrives without encounter, `Arrived=true`, clears pending, autosaves, returns `DiscoveredSiteIds`/`Events`/`Overland`/`Snapshot`. If route fails (`travel_failed`), returns a failure response; the handler clears any prior pending travel before attempting the A* path, so a failed travel may leave no pending travel. |
| `OverlandExploreRequest` | `PlayerId`, `GameId`, `Dx`, `Dy`, `TravelPace` | Free 8-way directional exploration one tile step (`Dx`,`Dy` in -1/0/1, not both zero per rules). Preconditions same not in combat/on overland/procedural; rules validate target passability/fog etc; executes path traversal with sight radius, passive site discovery, hazard/encounter checks (can interrupt with encounter clearing/pending travel); returns `OverlandActionResponse` (`Action="explore"`). |
| `OverlandContinueTravelRequest` | `PlayerId`, `GameId` | Resume interrupted pending travel after an encounter clearing. Requires pending travel (`no_pending_travel`), not in combat (`in_combat`), procedural. If currently in a local scene: only allowed if it is the pending `EncounterSceneId`; otherwise `must_return_to_overland`. If in the encounter scene, captures scene mutations, clears current scene/exploration, autosaves, then resumes A* travel to the pending destination at the saved pace (at most one encounter interruption per leg). If already on overland, resumes directly. Returns `OverlandActionResponse` (`Action="continue-travel"`); `invalid_pending_travel` if no destination. |
| `OverlandAbandonTravelRequest` | `PlayerId`, `GameId` | Clears interrupted pending travel only (does not refund elapsed time/move party/restore anything), not allowed in combat (`in_combat`), requires pending travel (`no_pending_travel`), procedural. Autosaves; response `Action="abandon-travel"`. |
| `OverlandEnterSiteRequest` | `PlayerId`, `GameId`, `SiteId` | Enter a discovered site from overland. Preconditions: not in combat (`in_combat`), on overland (`must_be_on_overland`), site exists (`unknown_site`), discovered (`site_not_discovered`), party at site's overland tile (`not_at_site`), procedural. Generates/loads deterministic settlement scene (for settlements, also civics/populace) or dungeon scene, enters scene with party near spawn, marks site visited/realized, autosaves; response `Action="enter-site"`, `EnteredSceneId`, `Snapshot`/`Overland`. |
| `OverlandDropInRequest` | `PlayerId`, `GameId`, `X?`, `Y?` | Enter a generated 3D wilderness clearing (`wilderness-{x}-{y}`) on the party's current overland tile. Preconditions: not in combat/on overland/procedural, overland position initialized (`overland_not_initialized`), optional X/Y must match current party tile (`invalid_dropin_position`), tile passable (`impassable_tile`). Generates deterministic clearing, enters it, autosaves; `Action="drop-in"`, `EnteredSceneId`, `Snapshot`/`Overland`. |
| `OverlandLeaveToOverlandRequest` | `PlayerId`, `GameId` | Leave current local scene back to overland. Preconditions: procedural, not in combat (`in_combat`), in a local scene (`not_in_scene`). Captures scene mutations, sets `CurrentSceneId=null` and exploration=null, autosaves; response `Action="leave-to-overland"`, `Snapshot` with `ViewMode=Overland`. |
| `ExplorationTravelRequest { TargetSceneId="overland" }` | (Section 10) | Equivalent overland return from a local scene in a procedural world; also captures mutations/autosaves. |
| `GetOverlandMapRequest` | (Section 14.1) | Returns sparse filtered map snapshot. |

Overland encounter-clearing flow (client view):

```text
OverlandTravelRequest / OverlandExploreRequest
  └─▶ OverlandActionResponse { Success=true, EncounterTriggered=true,
        EncounterGroups[], PendingTravel={EncounterSceneId=...},
        Snapshot={ ViewMode=LocalScene, InCombat=true, ... }, EnteredSceneId? }
        (party now in generated clearing, combat may already have auto monster turns)

Resolve combat normally until InCombat=false (cleared).
Option A: OverlandContinueTravelRequest (while still in encounter scene, or after leaving)
Option B: OverlandLeaveToOverlandRequest or ExplorationTravelRequest("overland"), then
          OverlandContinueTravelRequest from overland
Option C: OverlandAbandonTravelRequest (out of combat) to clear pending travel.
```

`PendingTravel` appears in `GameSnapshotResponse`, `OverlandMapSnapshotMessage`, and `OverlandActionResponse`; persist its display in HUD. `RunDiagnosticsResponse` also shows pending label/encounter scene/pace.

### 14.4 Site visit/clear and world determinism

- Starting settlement is visited; entering a site marks `IsVisited=true`; clearing hostile site encounters/combat calls `RecordSiteCleared` (and records monster kills/quest progress), reflected in `OverlandSiteMessage.IsCleared` and quest progress.
- Procedural world determinism: untouched map areas/sites/interiors regenerate from the world seed + content + generation options; mutable state (doors/traps, cleared markers, merchant stock, quests, discoveries, pending travel) persists in saves. Clients never need to generate the world themselves; always use server snapshots/map/exports.
- `GetOverlandMapRequest` is allowed while shared-time vote pending and is read-only (does not refresh presence activity? It is in read-only presence list; yes).
- Hybrid `worldMode` note: pack summary may advertise `"hybrid"`, but current runtime session setup uses the procedural path only when `worldMode == "procedural"`. Third-party clients should rely on `GameSnapshotResponse.ViewMode` and `GetOverlandMapRequest` availability rather than assuming a mode from campaign text.

### 14.5 Playtest diagnostics (`GetRunDiagnosticsRequest`)

`GetRunDiagnosticsRequest { PlayerId, GameId }` is a read-only query allowed for Players and Spectators (including while shared-time votes are pending); it is not gated by controlled character. Response is always `RunDiagnosticsResponse` (with `Success=false`, `Code`, `Message` on failure, e.g. `game_not_found`; pre-dispatch role checks still apply to spectators only through allowlist—diagnostics is allowed).

Response fields (53 keys; full table in catalog):

- Status/metadata: `Success`, `Code?`, `Message`, `IsHost`, `IsProceduralWorld`, `InCombat`, `ViewMode`.
- Procedural overland (when available): `WorldName`, `ThemeId`, `PresetId?`, `GeneratorVersion`, `Width`, `Height`, `TileMiles`, `PartyPosition?`, current tile `TileBiomeId?`/`TileBiomeName?`/`TileDangerTier?`/`TileRoadKind?`/`TileIsWater?`/`TileHasRiver?`/`TileHasBridge?`/`TileElevation?`, `RegionKey?`, `RegionCultureId?`/`RegionCultureName?`, counts `RevealedTileCount`, `VisitedTileCount`, `DiscoveredSiteCount`, `KnownRouteCount`; host-only (null otherwise): `WorldSeed?`, `TotalSiteCount?`, `UndiscoveredSiteCount?`, `RealizedSiteCount?`.
- Current local scene (when in a scene): `CurrentSceneId?`, `CurrentSceneName?`, `SceneWidth`, `SceneHeight`, `SceneLayerCount`, `ActiveZ`, `ActiveElevationFeet`, `ActiveCeilingHeightFeet`, `SceneDoorCount` (active layer), `SceneTrapCount` (active layer), `SceneDetectedTrapCount` (current scene), `SceneLightCount` (active layer), `SceneConnectorCount` (touching active layer), `FocusX?`, `FocusY?`, `FocusZ?` (controlled character or first active party).
- Pending travel: `PendingTravelLabel?`, `PendingTravelEncounterSceneId?`, `PendingTravelPace?`.
- Host gating: `IsHost` true only when `PlayerId` equals `session.HostPlayerId` and has session role Player. Co-op players, spectators, and lobby-only/non-host requesters get null for seed/total/undiscovered/realized counts. The TUI displays `hidden (host only)` for non-host seed.
- Do not use diagnostics for normal gameplay rendering; it is a safe playtest/UI overlay palette. It intentionally excludes hidden map/site/spawn metadata from non-host responses.

---

## 15. Saves, Autosave & Load

Save slots are **owned by their `HostPlayerId` profile**. `ListSavesRequest` returns only saves where `Save.HostPlayerId == request.PlayerId`. All save/load request responses use `SaveCompletedEvent`, `SaveFailedEvent`, `GameRestoredEvent`, `SaveListResponse`, `SaveSlotOperationResponse`, or `LobbyStateUpdatedEvent` (Resume Lobby), not `GameActionResponse`.

### 15.1 Save slot model (`SaveSlotMessage`)

`SaveListResponse { Saves: SaveSlotMessage[] }`:

| Field | Meaning |
|---|---|
| `SaveId` | Slot identifier string. Opaque; may be a GUID-like string for new sessions or user-chosen existing id. |
| `DisplayName` | Player-facing slot name. |
| `CreatedAtTicks`, `UpdatedAtTicks` | .NET UTC ticks. |
| `ElapsedSeconds` | Saved game clock seconds. |
| `GameId` | Game id stored in save. |
| `SceneId?` | Current scene id (null on overland). |
| `PartySummary` | Human-readable party summary. |
| `ContentFingerprint` | Composed content/load-order fingerprint. |
| `SchemaVersion` | Server save schema version (currently v10 internally; not a client protocol version). |
| `Corrupt` | Slot failed validation/corruption checks. |
| `Recovered` | Metadata indicates backup recovery. |
| `NeedsMigration` | Old schema needing migration (pre-release saves often rejected without upcasters). |
| `CampaignId?`, `CampaignVersion?`, `ModPackIds?` | Bound campaign/mods. |
| `WorldSeed?` | Procedural world seed (host owner metadata only). |
| `WorldgenThemeId?`, `WorldName?` | Procedural world metadata (worldgen preset id, if any, is persisted internally but is not a `SaveSlotMessage` field). |
| `HostPlayerId?` | Owner player id. |
| `LastSaveWasAutosave` | Whether latest write was autosave. |
| `Tag?` | Optional player tag/label (<=32 chars). |
| `InUse` | True when a live session currently has this `SaveId` bound. |
| `HasPreviousGeneration` | True when at least one older snapshot generation exists for backup/checkpoint recovery. |
| `Generations` | Recoverable snapshot generation metadata (`SaveGenerationMessage`: index newest-first, created ticks, elapsed seconds, scene id, is-autosave); autosave pruning keeps the recent bounded autosave generations while preserving manual snapshots. |

> Note: `GameRestoredEvent.CharacterCount` exists but the current handler leaves it at its default `0`; derive character count from the snapshot after restore if needed.

### 15.2 Autosave and checkpoint behavior

- Autosave interval default 5 minutes (`ServerOptions.AutoSaveInterval`); state changes mark sessions dirty and coalesce pending autosaves. Long Rest requests an immediate autosave; scene travel/overland transitions/leave also trigger autosave requests; entering combat synchronously saves the living **pre-combat checkpoint** before combat, so defeat can be retried from that checkpoint.
- Autosave pushes session events to all session participants:
  - `AutoSaveStartedEvent { SaveId }`
  - `AutoSaveCompletedEvent { SaveId, UpdatedAtTicks }`
  - `SaveFailedEvent { Code, Message }` on failure
- Autosave snapshot generations are retained (default 9 previous autosave generations plus current = 10 total) and older `is_autosave` snapshots are pruned; manual snapshots are never auto-deleted. Save As/manual snapshot slots write frozen snapshots without retargeting the active autosave slot (#142).
- Legacy unowned/orphaned save files are hidden from owned lists and can be inspected/removed via `ListOrphanedSavesRequest`/`DeleteOrphanedSavesRequest`; deleting an owned slot also removes matching `backups/{saveId}.pre-mod-change-*` files.
- Defeated state (`PartyDefeated` all active members dead) is **never persisted**: pending autosaves are cleared, dirty/periodic/flush/save operations skip writing, and manual `SaveGameRequest` returns `SaveFailedEvent { Code="party_defeated", ... }`. Disconnect/shutdown autosave flushes also skip if defeated. The latest pre-defeat checkpoint remains intact for retry/load flows.
- Saving captures the full authoritative state including procedural runtime overlay (`WorldRuntime`), pending interrupted travel, tracked quest, world state, etc. Clients should never read/write save files directly.

### 15.3 Save requests

| Request | Fields | Response / behavior |
|---|---|---|
| `ListSavesRequest { PlayerId }` | | `SaveListResponse` with only saves owned by `PlayerId`; no error shape in handler (empty list if none). `InUse` computed against live sessions. |
| `SaveGameRequest { PlayerId, SaveId, DisplayName, GameId, Tag? }` | `GameId` optionally selects session (if empty, finds caller's active session). `SaveId` empty uses the session's active save slot; non-empty targeting the active slot overwrites it; targeting a different slot (Save As / manual snapshot) writes a frozen snapshot copy without retargeting the active autosave slot (#142). `DisplayName` empty preserves current session display name; non-empty sets it. `Tag`: null preserves existing slot tag behavior; non-null trimmed max 32 chars sets tag (blank clears). | Host-only and must have session role **Player** (`not_host` otherwise; `session_not_found` if no active session). Reject `party_defeated`, `not_owner`, `invalid_tag`. Success: `SaveCompletedEvent { SaveId, DisplayName, ElapsedSeconds, UpdatedAtTicks, AutoSave=false }`. Failure: `SaveFailedEvent` with code (`session_not_found`, `not_host`, `party_defeated`, `not_owner`, `invalid_tag`, or lowercased SaveErrorCode: `unavailable`, `io`, `missingcontent`, ...). On success targeting the active slot updates session's active SaveId/DisplayName; Save As keeps the original active slot. |
| `LoadGameRequest { PlayerId, SaveId, OverrideModPackIds?, ConfirmModChanges, ResumeAsLobby, UsePreviousGeneration, GenerationIndex }` | `SaveId` required. `OverrideModPackIds` null = saved mods; provided list replaces active mods for load. If mods differ from saved list and `ConfirmModChanges=false`, returns `mod_changes_confirmation_required`. `ResumeAsLobby=true` returns a Resume Lobby (Section 7.5) instead of launching. `GenerationIndex` selects a snapshot generation newest-first (0/latest default); `UsePreviousGeneration=true` is legacy alias for index 1. Older checkpoint generations require solo load (co-op resume rejects non-newest). | Failure `SaveFailedEvent`: `invalid_save_id`, `not_found` (slot missing), `not_owner`, `save_in_use`, `mod_changes_confirmation_required`, `pack_composition_failed`, lowercased load error (`notfound`, `corrupt`, `versiontoonew`, `missingcontent`, `migrationfailed`, `io`), `lobby_error`/lobby validation code if resume lobby fails. Success direct (`ResumeAsLobby=false`): `GameRestoredEvent { GameId, SaveId, ElapsedSeconds, SceneId?, Recovered, Warnings[] }` (CharacterCount default 0) and registers the restored session with requester as the only Player participant. Direct load is intended for solo/host resume; for co-op use Resume Lobby. `ResumeAsLobby=true` success: `LobbyStateUpdatedEvent` with Resume Lobby (`Settings.ResumeSaveId` set, `FriendsOrInvite`, etc.). |
| `DeleteSaveRequest { PlayerId, SaveId, OverrideModPackIds?, ConfirmModChanges, ResumeAsLobby }` | Only `PlayerId`/`SaveId` used by handler; other keys exist on the DTO but are ignored for delete (they mirror load fields; do not rely on them). | Failure `SaveFailedEvent`: `invalid_save_id`, `not_found`, `not_owner`, `save_in_use`. Success: returns `SaveListResponse` of remaining owned saves (after deleting slot and its files). |
| `RenameSaveRequest { PlayerId, SaveId, DisplayName }` | DisplayName trimmed 1–80 chars. | Failure `SaveFailedEvent`: `invalid_save_id`, `invalid_display_name`, `not_found`, `not_owner`, `io_error`. Success: `SaveSlotOperationResponse { Success=true, Message, Slot?, Saves[] }` with refreshed owned list; live sessions bound to the slot update display name. |
| `TagSaveRequest { PlayerId, SaveId, Tag }` | Tag trimmed <=32 chars; blank clears to null. | Failure `SaveFailedEvent`: `invalid_save_id`, `invalid_tag`, `not_found`, `not_owner`, `io_error`. Success: `SaveSlotOperationResponse` with `Slot.Tag`/`Saves`. |
| `DuplicateSaveRequest { PlayerId, SaveId, DisplayName }` | DisplayName optional; blank default `"Copy of {source}"` (source truncated to fit 80). Generates a new unique `SaveId` (`slug-timestamp-6chars`). | Failure `SaveFailedEvent`: `invalid_save_id`, `not_found`, `not_owner`, `save_in_use`, `corrupt` (corrupt slots cannot be duplicated), `invalid_display_name` (1–80), or lowercased duplicate result code (`io`). Success: `SaveSlotOperationResponse` with copied slot + refreshed list. |

- **Owner checks** for rename/tag/duplicate/delete/load/save compare `HostPlayerId` to `PlayerId`. A non-host player cannot save the co-op session (`not_host`); only the host can save, though co-op friends can share the host's saves via Resume Lobby when invited/joined.
- **Mod changes on load:** In `LoadGame`, changing mods requires `ConfirmModChanges=true`, creates an automatic pre-mod-change backup copy, composes `campaign + requestedMods` via pack registry, and reports warnings (campaign updated version, backup filename). Missing referenced content/modules fail `pack_composition_failed`. The campaign is locked per save.
- **Warnings** in `GameRestoredEvent` include campaign version updates, recovery backup use, migration notes, mod-change backup created, etc. Display them to the user; `Recovered=true` warns that backup generation was used.
- **Save failure codes**: `SaveErrorCode` lowercased values are `notfound`, `corrupt`, `versiontoonew`, `missingcontent`, `migrationfailed`, `io`, `unavailable` (note `NotFound` casing conversion gives `notfound` when returned via LoadGame/SaveGame result code path, while explicit missing metadata checks use `not_found` with underscore). Handle both spellings defensively.
- `SaveGameRequest` is allowed while a shared-time vote is pending (saves the clean pre-action state) and during combat/`AwaitingReaction`; defeat is the hard prohibition. If saving during combat, the saved state includes the combat/readied/reaction stack; loading restores it (including re-prompting `AwaitingReaction`). The pre-combat checkpoint is still created when entering combat.

---

## 16. Chat, Presence & Ping

There are two chat systems: **lobby chat** (ephemeral pre-game + in-game lobby channel, in `LobbyStateMessage.RecentChat`) and **in-game chat** (session-scoped channels, not in snapshots). Both are in-memory only and never persisted in saves; history resets when a session/lobby ends and on server restart.

### 16.1 In-game chat (`GameChatRequest`, `GetGameChatRequest`)

`GameChatChannel` enum: `Party=0`, `Whisper=1`, `System=2`.

| Request | Fields | Behavior / errors |
|---|---|---|
| `GameChatRequest` | `PlayerId`, `GameId`, `Channel`, `RecipientName?`, `Text`, `LanguageId?` | Must be session participant (`game_not_found`). `System` sends rejected `chat_rejected` ("System messages are server-generated."). `Party`: Player role only; spectators rejected `chat_rejected` ("Spectators cannot send Party chat."). `Whisper`: resolves recipient display name case-insensitively among session participants; errors `whisper_target_not_found` (missing/empty), `whisper_target_ambiguous` (message lists matching names + id prefixes; send nothing), `whisper_self`, `whisper_blocked` (either direction social block; generic message). Text is sanitized (trim, remove control chars except `\n`/`\t`), max 500 chars; empty rejects; per-session/per-sender rate limit 20 messages per rolling minute (`chat_rejected` "Chat rate limit exceeded."). Optional `LanguageId` is validated against composed content (`language_unknown`) and sender's active owned character languages (`language_not_known`). Success returns `GameChatMessageEvent` directly to sender. |
| `GetGameChatRequest { PlayerId, GameId }` | | Must be participant (`game_not_found`). Returns `GameChatHistoryResponse { Messages: GameChatMessageEvent[] }` with messages visible to viewer role/identity: System visible to all participants; Party visible only to Player-role viewers; Whisper visible only to sender or recipient. Chronological; capped at 200 messages. Empty if no history. |

`GameChatMessageEvent` fields: `MessageId`, `GameId`, `SenderId`, `SenderName`, `SenderRole` int (`0 Player`, `1 Spectator`, `2 System`), `Channel` (`GameChatChannel` int), `RecipientId?`, `RecipientName?`, `Text`, `GameElapsedSeconds`, `TimestampUtcTicks`, `IsSystem`, `LanguageId?`, `LanguageName?`. For language-tagged messages the server tailors each push/history copy per viewer: senders and knowers receive the original text; non-knowers receive an unintelligible notice without plaintext (`(you do not understand <Language>)`).

Push routing for a successful `GameChatRequest`:

- Sender receives the `GameChatMessageEvent` as the direct response (correlated by `RequestId`).
- Party: pushed to every **other** Player-role session participant (spectators do not receive party chat pushes); sender excluded.
- Whisper: pushed only to the recipient's connections if they are a session participant; sender excluded (sender already got response).
- System: server-authored notices are created by runtime events (presence join/leave/reconnect/kick/grace expiry, session notices) and pushed to **all** session participants including sender/spectators via `SessionEventProduced` (not triggered by client `GameChatRequest`).
- Deduplicate by `MessageId` when merging history replay and pushed messages. The reference TUI marks unread for incoming Party/Whisper from others; system/history replay don't increment unread.
- Language mode: set/clear with `/language <language id|off>` in TUI; `/p`, `/w`, or plain messages then carry `LanguageId`. Chat is allowed while shared-time vote pending and for spectators (whisper only for sending; party history not visible to spectators? `GetVisibleHistory` uses viewerIsPlayer false -> Party hidden; Whisper where sender/recipient; System). `SetPresence`/`Ping` also allowed.

### 16.2 Lobby chat (`LobbyChatRequest`)

- `LobbyChatRequest { PlayerId, LobbyId, Channel (int LobbyChatChannel), Text }`: `0 Lobby` (all members send/read), `1 Observer` (Spectator/LobbyOnly send; Spectator/LobbyOnly read), `2 Party` (Player send; Player read). `LobbyStateMessage.RecentChat` is tailored to viewer: Player sees Lobby+Party; others see Lobby+Observer. Sanitized, max 500, 20/min per sender, history 100, RecentChat last 20.
- Sender gets `LobbyChatMessageEvent` response; other members get pushed `LobbyStateUpdatedEvent` with updated `RecentChat`. See Section 7.3.
- `LobbyChatMessageEvent` fields: `MessageId`, `LobbyId`, `SenderId`, `SenderName`, `SenderRole` int, `Channel` int, `Text`, `GameElapsedSeconds`, `TimestampUtcTicks`. Note `LobbyStateMessage.RecentChat` uses these events and `GameElapsedSeconds` may be 0 pre-game.

### 16.3 Presence

- `GamePresenceStatus`: `0 Online` (connected and active within idle threshold; default 5 minutes), `1 Away` (connected idle >=5 min or manual away), `2 Disconnected` (offline within grace), `3 Reconnecting` (client-local only; never assigned by server).
- `GameSessionParticipantMessage.PresenceStatus` in snapshots and `LobbyMemberMessage.PresenceStatus`/`IsOnline` reflect server presence. `FriendProfileMessage.Presence` is the same enum as int.
- Read-only presence requests (listed in Section 8.1/exact list: snapshots, character detail, journal, overland map, travel preview, merchant inventory, factions/bounty, level-up options/preview, lobby state, game chat history, ping, set presence) do **not** refresh activity timestamps. Real gameplay/chat actions and `GetRunDiagnosticsRequest` do record activity via `RecordPlayerActivity` (any request with playerId not in the read-only list). Presence transitions publish `NotifyGameSnapshot`/`LobbyStateChanged` pushes; Away/Online transitions are roster/status-only (no chat line), while connect/disconnect transitions add system notices and autosave flush/lobby offline handling.
- `SetPresenceRequest { PlayerId, GameId, Away }` requires the caller to be a session participant (`game_not_found` otherwise); sets manual away (`Away=true`) or clears manual away/returns online (`Away=false`). Returns `GamePresenceUpdatedEvent { PlayerId, GameId, DisplayName, PresenceStatus, UpdatedAtTicks }`; if status changed, server publishes presence change (pushed snapshot/lobby update). It is allowed for spectators, while shared-time pending.
- Server-driven presence deadlines: disconnect → `Disconnected`, 90s lobby grace then removal from lobby/session (depending on lobby/game mapping; session participant removal occurs when grace expires via `NotifyLobbyMemberExpired`); reconnect via `AuthenticateProfileRequest` marks online and pushes lobby state/notices.

### 16.4 Ping / latency

`PingRequest { PlayerId, GameId, ClientUtcTicks }` → `PingResponse { PlayerId, ClientUtcTicks, ServerUtcTicks }`.

- If `GameId` is non-empty, caller must be a session participant, else `LobbyErrorEvent { Code="game_not_found" }`. If `GameId` is empty, it works for any `PlayerId` (connection bound by request field).
- Echoes `ClientUtcTicks`; `ServerUtcTicks` is server UTC ticks at response creation. Allowed for spectators and while shared-time pending. Reference client sends probes roughly every 5 seconds with a 3-second timeout and computes RTT locally (quality bands Good <=100 ms, Fair <=250 ms, Poor >250 ms, Lost on timeout); latency is not persisted or sent in snapshots.

---

## 17. Error Model & Codes

### 17.1 Error shapes by response family

| Shape | Used by | How to handle |
|---|---|---|
| `HandshakeRejected` (frozen string-keyed map) | Pre-handshake version/handshake failures (Section 2.2), before any `WireMessage` traffic; server closes after sending. | Read frozen map keys `code`, `message`, `serverVersion`, and expected/received values; branch on code; fix client/server versions and reconnect. Not retryable on the same socket. |
| `LobbyErrorEvent { Code, Message }` | Global fallback for unhandled/invalid requests and pre-dispatch/session/lobby/social/interaction/level-up errors; returned with request's `RequestId` (or `Guid.Empty` if envelope could not be unpacked). | Check `Code` first; `Message` is human-readable. Most clients display message and branch on selected codes. |
| `CreationErrorResponse { Code, Message }` | Creation choice/finalize errors; also `PreviewCreationResponse { Success=false, Code?, Message? }`, `CreationRollScoresResponse`, `CreationNameSuggestionsResponse`. | Draft is not advanced on failure; display code/message and keep current step. |
| `OverlandActionResponse { Success=false, Code?, Message, ... }` | Overland action precondition/validation failures after session/procedural checks; includes refreshed `Overland?`/`Snapshot?` where built. | Check `Success`; use `Code` for control flow; apply `Snapshot`/`Overland` if present. |
| `OverlandTravelPreviewResponse { Success=false, Code?, Message }` | Travel preview failures. | Check `Success`; display message. |
| `RunDiagnosticsResponse { Success=false, Code?, Message }` | Diagnostics failure (`game_not_found`). | Check `Success`. |
| `SaveFailedEvent { Code, Message }` | Save/load/delete/rename/tag/duplicate failures and autosave failure pushes. | Check `Code`; codes are lowercased/mapped as in Section 15. |
| `GameActionResponse { Success, Message, Snapshot }` | Exploration/combat/rest/merchant trade/options/item actions. | No `Code` field; `Success=false` + `Message` indicates rejection/failure; always apply `Snapshot`. |
| `GameInventoryActionResponse { Success, Message, Detail }` | Equip/unequip/container operations. | No `Code`; use `Success`/`Message`/`Detail`. |
| `GameCharacterManagementResponse { Success, Message, Detail, Snapshot }` | Prepare spells/attune/end attunement/drop item. | No `Code`; use `Success`/`Message`/`Detail`/`Snapshot`. |
| `ImportContentPackResponse` / `UninstallContentPackResponse` / `ExportProceduralWorldResponse` | Pack/export operations. | Check `Success`, `Code`, `Message`, `Warnings`/`Errors`. |
| `LevelUpPreviewResponse.Errors[].Code` | Level-up preview validation errors per group. | Display group errors; `CanCommit` indicates readiness. |

### 17.2 `LobbyErrorEvent` codes

**Transport, dispatch, session and shared-time:**

| Code | Meaning / trigger |
|---|---|
| `bad_message` | Frame/envelope/payload could not be unpacked (unknown type, empty wire/payload, invalid data). `RequestId` may be empty if envelope failed. |
| `server_error` | Unexpected exception while handling a request. |
| `unsupported_message` | Valid request DTO not handled by runtime dispatch (includes defined-but-unwired `GetVaultCharacterRequest` and any event sent as a request). |
| `game_not_found` | Session not found, caller not a session participant (or in-game lobby member for snapshot registration), or wrong game id. |
| `lobby_not_found` | Lobby id/join code does not exist or is closed. |
| `not_a_member` | Caller is not a member of the lobby (`GetLobbyStateRequest`). |
| `not_member` | Inviter is not a member of the lobby (`InviteToLobbyRequest`). |
| `not_a_player` | Spectator attempted a gameplay/mutation request (only read-only/chat-whisper/presence/ping/leave allowed). |
| `shared_time_pending` | A shared-time vote is pending and the request is not on the allowlist. |
| `no_controlled_character` | Player role has no owned active-party character for a request that requires one. |
| `session_not_found` | Repair requested with unknown `GameId`; or save failure code (in `SaveFailedEvent`). |
| `character_not_found` | Requested/controlled character not found/owned/in active party; dialogue/merchant controlled character missing. |
| `too_far` | Dialogue or merchant target is not adjacent (same Z, Chebyshev <=1). |
| `not_procedural_world` | Overland action/map requested for authored/non-procedural session. |
| `no_pending_shared_time_action` | Vote/cancel refers to stale/nonexistent pending action id. |
| `not_eligible_voter` | Voter not in eligible voter list. |
| `not_initiator` | Non-initiator tried to cancel a pending shared-time action. |
| `invalid_rest_choice` | Invalid rest choices supplied by a voter when approving. |

**Lobby/settings/pack composition (through lobby operations):**

| Code | Meaning |
|---|---|
| `invalid_lobby` | Lobby create validation/argument failure (settings structural validation). |
| `lobby_error` | Generic lobby rule/validation failure (host/state/role/readiness/capacity/password/etc. or settings validator) or fallback. |
| `join_rejected` | Join failure (lobby closed/not found, banned, already member, visibility/invite/password, in-game Player join, capacity, role). |
| `invalid_world_size` | `WorldSize` int not defined. |
| `invalid_worldgen_options` | Generation option outside bounds. |
| `missing_campaign` | Selected campaign pack not installed / invalid campaign for mod compatibility. |
| `invalid_campaign_kind` | Selected pack is not a campaign. |
| `invalid_worldgen_theme` | Theme not supported by campaign's theme list. |
| `invalid_worldgen_preset` | Preset not defined by campaign. |
| `missing_mod` | Mod id not installed / blank in compatibility check. |
| `invalid_mod_kind` | Pack referenced as mod is not a mod. |
| `incompatible_mod` / `incompatible_mod_campaign` | Mod not compatible with campaign/world mode/dependencies; runtime fallback `incompatible_mod`. |
| `missing_base_pack` | No Base Rules pack registered (pack composition). |
| `missing_dependency` | Pack dependency missing (import warns on this; `ValidateLoadOrder` reports). |

**Profile/social/vault:**

| Code | Meaning |
|---|---|
| `invalid_profile` | Fallback create-profile failure if no specific code. |
| `invalid_username` | Username not 3–24 allowed chars. |
| `invalid_password` | Password not 4–128 or contains control chars. |
| `username_taken` | Username already exists (case-insensitive). |
| `invalid_credentials` | Authentication failed (bad username/password/blank). |
| `io` | SQLite/disk I/O error (social/vault/save). |
| `friend_error` | Fallback social friend operation error. |
| `social_error` | Fallback social/block error. |
| `self_request` | Cannot friend yourself. |
| `profile_not_found` | Target profile missing. |
| `already_friends` | Already friends. |
| `request_pending` | Friend request already pending. |
| `request_cap` | Friend request cap reached. |
| `blocked` | Friend request blocked by social block. |
| `request_not_found` | Pending friend request not found. |
| `self_block` | Cannot block yourself. |
| `notfound` / `forbidden` / `conflict` / `corrupt` | Lowercased vault errors on `ImportVaultCharacterRequest`/repair fallback (missing, wrong owner, id conflict/empty campaign id, corrupt payload). |
| `vault_not_found` | Vault character missing for repair. |
| `vault_sync_failed` | Saving repaired character back to vault failed. |
| `vault_character_incompatible` | Staged vault character fails lobby campaign/mod/level/content compatibility. |
| `character_incomplete` | Staged vault character has unresolved required choices; repair needed before staging. |
| `invalid_selection` | Invalid repair/creation selection fallback. |

**Gameplay interaction/level-up/chat:**

| Code | Meaning |
|---|---|
| `chat_rejected` | Chat message rejected (empty/too long/rate limit/unauthorized channel/spectator party send/system send/unsupported channel). |
| `whisper_target_not_found` | Whisper recipient display name missing/not a participant. |
| `whisper_target_ambiguous` | Multiple participant names match; message lists candidates. |
| `whisper_self` | Cannot whisper yourself. |
| `whisper_blocked` | Social block prevents whisper in either direction (generic message). |
| `no_active_dialogue` | `ChooseDialogueOptionRequest` with no active dialogue for player. |
| `dialogue_not_found` | `StartDialogueRequest` could not resolve dialogue for NPC id. |
| `dialogue_node_not_found` | Dialogue entry node missing in content. |
| `choice_not_found` | Requested dialogue choice id not on current node (or no ready radiant turn-in). |
| `choice_unavailable` | Choice condition unmet. |
| `quest_not_trackable` | `SetTrackedQuestRequest` id not active/ready authored or radiant quest. |
| `merchant_not_found` | `GetMerchantInventoryRequest` unknown merchant id. |
| `level_up_unavailable` | No active character/no pending level/XP needed/rule error options/preview. |
| `invalid_level_up_selection` | Conversion failure for level-up draft selection (preview). |

### 17.3 Specialized response codes

**Character creation (`CreationErrorResponse` / helper responses):** `no_active_creation`, `invalid_step`, `invalid_selection`, `invalid_choice`, `unknown_option`, `missing_prerequisite`, `name_required`, `ability_score_invalid`, `equipment_invalid`, `spell_invalid`, `review_required`, `completion_failed`, or lowercased vault code (`io`, `conflict`, etc.) on finalize vault storage failure. `PreviewCreationResponse`/`CreationRollScoresResponse`/`CreationNameSuggestionsResponse` use `no_active_creation`, `invalid_selection`, `invalid_step` as applicable.

**Overland (`OverlandActionResponse.Code` unless noted):** `in_combat`, `must_be_on_overland`, `unknown_site`, `site_not_discovered`, `not_at_site`, `invalid_destination`, `travel_failed`, `no_pending_travel`, `must_return_to_overland`, `invalid_pending_travel`, `overland_not_initialized`, `invalid_dropin_position`, `impassable_tile`, `not_in_scene`; preview adds `travel_preview_failed` (in `OverlandTravelPreviewResponse.Code`). `GetOverlandMapRequest`/session auth returns `LobbyErrorEvent` `game_not_found`/`not_procedural_world`; preview handler returns embedded `not_procedural_world`/`in_combat`/`must_be_on_overland`/`unknown_site`/`site_not_discovered`/`invalid_destination`/`travel_preview_failed` for those state checks (its auth failure is `LobbyErrorEvent game_not_found`).

**Packs/export:**

- Import (`ImportContentPackResponse.Code`): `unauthorized`, `packs_dir_unconfigured`, `invalid_extension`, `archive_empty`, `archive_too_large`, `invalid_manifest`, `cannot_import_base`, plus archive safety/validation/composition codes (`missing_base_pack`, `missing_campaign`, `invalid_campaign_kind`, `missing_mod`, `invalid_mod_kind`, validation errors); missing dependency/incompatible mod are warnings on import.
- Uninstall (`UninstallContentPackResponse.Code`): `unauthorized`, `pack_not_found`, `cannot_uninstall_builtin`, `pack_referenced_by_saves` (with `ReferencingSaveIds` if `Force=false`).
- Validate load order: `ValidateLoadOrderResponse.Errors` strings `"code: message"` (not a single `Code` field).
- Export (`ExportProceduralWorldResponse.Code`): `unauthorized`, `ambiguous_source`, `session_not_found`, `forbidden`, `not_procedural_world`, `invalid_pack_id`, `invalid_version`, `invalid_file_name`, `already_exists`, `write_failed`, `save_not_found`, `pack_composition_failed`, `export_failed`, or export validation issue codes; `Errors[]` has per-issue `Code`/`Message`.

**Saves (`SaveFailedEvent.Code`):** as detailed in Section 15: `invalid_save_id`, `not_found`, `notfound`, `not_owner`, `not_host`, `save_in_use`, `party_defeated`, `invalid_tag`, `invalid_display_name`, `mod_changes_confirmation_required`, `pack_composition_failed`, `corrupt`, `io_error`, `io`, `missingcontent`, `versiontoonew`, `migrationfailed`, `unavailable`, `lobby_error` (Resume Lobby creation failure), or lowercased save error codes.

**Diagnostics:** `RunDiagnosticsResponse` failure uses `Code="game_not_found"` embedded (not `LobbyErrorEvent`).

### 17.4 Handshake rejection codes (frozen `rejected` map, not `LobbyErrorEvent`)

These codes appear in the pre-handshake `rejected` map from Section 2.2; the server sends one rejection and closes the connection. Rejections carry `serverVersion`, expected protocol revision/fingerprint, and received revision/fingerprint where a valid `hello` was parsed.

| Code | Meaning / trigger | Client action |
|---|---|---|
| `protocol_revision_mismatch` | Client `hello.protocolRevision` differs from the server's `ProtocolRevision` (takes precedence if both values differ). | Update client and server together so revisions match; inspect expected/received revision and server version. |
| `protocol_schema_mismatch` | Revision matches but `hello.schemaFingerprint` differs from the server's `SchemaFingerprint`. | Update client and server together; ensure DTO/enum layouts are rebuilt from the same protocol revision. |
| `handshake_required` | A normal `WireMessage` frame arrived before the handshake completed. | Send Section 2.2 `hello` as the very first frame on a new connection. |
| `malformed_handshake` | First frame was not a valid frozen v1 handshake map (wrong/missing/duplicate key types, invalid metadata/fingerprint, wrong `kind` for the direction, truncation/trailing bytes). | Fix handshake encoding to match Section 2.2; do not retry on the same connection. |
| `handshake_too_large` | First frame declared payload length above the 64 KiB handshake cap. | Shrink metadata/capabilities or split traffic; retry on a new connection. |
| `handshake_timeout` | No complete first frame arrived within the server's handshake timeout (default 10 s). | Connect and send `hello` promptly; check network/clock issues or server timeout configuration. |
| `unsupported_bootstrap_version` | Map had valid magic but a `bootstrap` integer other than `1`. | Use frozen handshake bootstrap v1 or upgrade client/server together. |

Client-local codes (not sent by the server; surfaced as `ProtocolHandshakeException.Code` in `UI.TUI`): `legacy_server_response` when the server replies with a normal `WireMessage` array instead of a handshake map (for example a pre-handshake server); `handshake_failed`, `malformed_handshake`, `handshake_too_large`, or `handshake_timeout` for closed/invalid/timed-out handshake responses. All include guidance to update or check server compatibility where applicable.

---

## 18. Complete Request/Response Matrix

All 119 request DTOs currently dispatched by `GameServerRuntime.HandleAsync` are listed below. Every dispatched request can also return `LobbyErrorEvent` for pre-dispatch checks (`not_a_player`, `shared_time_pending`, `no_controlled_character`), session authorization (`game_not_found`), or fallback (`unsupported_message`, `bad_message`, `server_error`); the "Failure notes" column lists specialized / embedded error shapes. See Section 19–20 for full field schemas.

### 18.1 Connection, profiles, social, vault, repair

| Request | Success response | Failure notes |
|---|---|---|
| `CreateProfileRequest` | `CreateProfileResponse` | `LobbyErrorEvent` (`invalid_username`, `invalid_password`, `username_taken`, `io`, fallback `invalid_profile`). |
| `AuthenticateProfileRequest` | `ProfileAuthenticatedResponse` | `LobbyErrorEvent` (`invalid_credentials`, `io`). |
| `SearchProfilesRequest` | `ProfileSearchResponse` | No runtime error path (empty query returns empty results). |
| `UpdateDisplayNameRequest` | `UpdateDisplayNameResponse` | Returns `Success=false` with `Message`/unknown-profile error inside response (does not throw); username/friend tag remain unchanged. |
| `SendFriendRequestMessage` | `FriendRequestReceivedEvent` | `LobbyErrorEvent` (`self_request`, `profile_not_found`, `already_friends`, `request_pending`, `request_cap`, `blocked`, fallback `friend_error`). |
| `RespondFriendRequestMessage` | `FriendListUpdatedEvent` | `LobbyErrorEvent` (`request_not_found`, fallback `friend_error`). |
| `RemoveFriendMessage` | `FriendListUpdatedEvent` | No structured error path. |
| `BlockPlayerMessage` | `FriendListUpdatedEvent` | `LobbyErrorEvent` (`self_block`, fallback `social_error`). |
| `ListFriendsRequest` | `FriendListUpdatedEvent` | — |
| `ListPendingFriendRequestsRequest` | `PendingFriendRequestsResponse` | — |
| `ListVaultCharactersRequest` | `VaultListResponse` | - |
| `DeleteVaultCharacterRequest` | `VaultCharacterDeletedEvent` | `Deleted=false` in event on failure; linked rows require `Unlink=true`, otherwise `LobbyErrorEvent` (`vault_character_in_use`). |
| `CopyVaultCharacterRequest` | `VaultCharacterCopiedEvent` | `LobbyErrorEvent` lowercased vault codes (`notfound`, `forbidden`, `corrupt`, `io`). |
| `ListRecoverableVaultCharactersRequest` | `ListRecoverableVaultCharactersResponse` | - |
| `RecoverVaultCharacterRequest` | `VaultCharacterRecoveredEvent` | `LobbyErrorEvent` (`invalid_source`, `source_not_found`, `character_not_found`, `vault_character_exists`, lowercased vault codes, `save_failed`). |
| `ImportVaultCharacterRequest` | `ImportVaultCharacterResponse` | `LobbyErrorEvent` lowercased vault codes (`notfound`, `forbidden`, `conflict`, `corrupt`, `io`). |
| `SyncVaultCharacterRequest` | `VaultCharacterSyncedEvent` (`VaultCharacterId`, `ResultVaultCharacterId`, `Version`, `BranchCreated`) | `LobbyErrorEvent` (`vault_character_not_linked` when no active campaign character is linked, lowercased vault error code, `io`). |
| `StartCharacterRepairRequest` | `CharacterRepairStepResponse` | `LobbyErrorEvent` (`session_not_found`, `character_not_found`, `vault_not_found`, `invalid_selection`). |
| `SubmitCharacterRepairChoiceRequest` | `CharacterRepairStepResponse` | `LobbyErrorEvent` (`session_not_found`/`character_not_found`/`vault_not_found`/`vault_sync_failed`, repair error code). |
| `GetVaultCharacterRequest` (defined, unwired) | - | `LobbyErrorEvent unsupported_message`. |

### 18.2 Character creation

| Request | Success response | Failure notes |
|---|---|---|
| `CreationStartRequest` | `CreationStepResponse` | — |
| `CreationChoiceRequest` | `CreationStepResponse` | `CreationErrorResponse` (`no_active_creation`, `invalid_step`, `invalid_selection`, `unknown_option`, `missing_prerequisite`, `ability_score_invalid`, `equipment_invalid`, `spell_invalid`, `name_required`, `invalid_choice`). |
| `CreationCancelRequest` | `CreationCancelledMessage` | — |
| `PreviewCreationRequest` | `PreviewCreationResponse` (`Success=true`, `Preview`) | `PreviewCreationResponse` (`Success=false`, `Code=no_active_creation` or creation error code). |
| `CreationRollScoresRequest` | `CreationRollScoresResponse` (`Success=true`, `Scores`) | `CreationRollScoresResponse` (`Success=false`, `Code=no_active_creation`/`invalid_step`). |
| `CreationNameSuggestionsRequest` | `CreationNameSuggestionsResponse` (`Success=true`, `Names`) | `CreationNameSuggestionsResponse` (`Success=false`, `Code=no_active_creation`). |
| `CreationFinalizeRequest` | `CharacterCreatedMessage` | `CreationErrorResponse` (`no_active_creation`, `review_required`, `completion_failed`, lowercased vault code). |

### 18.3 Lobbies

| Request | Success response | Failure notes |
|---|---|---|
| `CreateLobbyRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_error`, `invalid_lobby`, settings validation codes). |
| `JoinLobbyRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_not_found`, `join_rejected`, settings codes). |
| `ListPublicLobbiesRequest` | `PublicLobbyListResponse` | — |
| `LeaveLobbyRequest` | `LobbyStateUpdatedEvent` or `LobbyClosedEvent` | `LobbyErrorEvent` (`lobby_not_found`, `lobby_error`). |
| `UpdateLobbySettingsRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_error`, settings validation codes). |
| `SetLobbyRoleRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_error`). |
| `SetLobbyReadyRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_error`). |
| `AssignLobbyCharacterRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`character_incomplete`, `vault_character_incompatible`, `lobby_error`). |
| `SetFollowTargetRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_error`). |
| `StartLobbyRequest` | `LobbyStartedEvent` | `LobbyErrorEvent` (`lobby_error`); if lobby rules pass but session creation fails, returns `LobbyStartedEvent` with `GameId = Guid.Empty`/empty `SaveId` rather than an error event. |
| `GetLobbyStateRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_not_found`, `not_a_member`). |
| `KickLobbyMemberRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_error`). |
| `TransferLobbyHostRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_error`; incl. Resume Lobby restriction). |
| `InviteToLobbyRequest` | `LobbyStateUpdatedEvent` | `LobbyErrorEvent` (`lobby_not_found`, `not_member`, `lobby_error`). |
| `LobbyChatRequest` | `LobbyChatMessageEvent` | `LobbyErrorEvent` (`chat_rejected`). |

### 18.4 Content packs, load order, export

| Request | Success response | Failure notes |
|---|---|---|
| `ListContentPacksRequest` | `ListContentPacksResponse` | — |
| `ImportContentPackRequest` | `ImportContentPackResponse` (`Success=true`) | `ImportContentPackResponse` (`Success=false`, `Code`, `Message`, `Warnings`). |
| `UninstallContentPackRequest` | `UninstallContentPackResponse` (`Success=true`) | `UninstallContentPackResponse` (`Success=false`, `Code`, `ReferencingSaveIds`). |
| `ValidateLoadOrderRequest` | `ValidateLoadOrderResponse` (`Valid=true`) | `ValidateLoadOrderResponse` (`Valid=false`, `Errors[]`). |
| `ExportProceduralWorldRequest` | `ExportProceduralWorldResponse` (`Success=true`) | `ExportProceduralWorldResponse` (`Success=false`, `Code`, `Errors[]`, `Warnings[]`). |
| `PreviewProceduralWorldRequest` | `PreviewProceduralWorldResponse` (`Success=true`, generated seed/map/candidates) | `PreviewProceduralWorldResponse` (`Success=false`, `ErrorCode`, `Message`; e.g. `not_procedural`, `missing_campaign`, `invalid_worldgen_options`, `content_compose_failed`). |

### 18.5 Session query, diagnostics, communications, leave

| Request | Success response | Failure notes |
|---|---|---|
| `GetGameSnapshotRequest` | `GameSnapshotResponse` | `LobbyErrorEvent` (`game_not_found`). |
| `PingRequest` | `PingResponse` | `LobbyErrorEvent` (`game_not_found` if non-empty game id unauthorized). |
| `GameChatRequest` | `GameChatMessageEvent` | `LobbyErrorEvent` (`game_not_found`, `chat_rejected`, `whisper_target_not_found`, `whisper_target_ambiguous`, `whisper_self`, `whisper_blocked`, `language_unknown`, `language_not_known`). |
| `GetGameChatRequest` | `GameChatHistoryResponse` | `LobbyErrorEvent` (`game_not_found`). |
| `SetPresenceRequest` | `GamePresenceUpdatedEvent` | `LobbyErrorEvent` (`game_not_found`). |
| `GetRunDiagnosticsRequest` | `RunDiagnosticsResponse` (`Success=true`) | `RunDiagnosticsResponse` (`Success=false`, `Code="game_not_found"`); pre-dispatch `LobbyErrorEvent` possible if other checks apply. |
| `LeaveGameRequest` | `LeaveGameResponse` | `LobbyErrorEvent` (`game_not_found`). |

### 18.6 Exploration, shared-time, combat, items/options

| Request | Success response | Failure notes |
|---|---|---|
| `ExplorationMoveRequest` | `GameActionResponse` | Embedded `Success=false` + message (invalid step/occupant/blocked/incapacitated/no scene); may start combat/exit overland. |
| `ExplorationSearchRequest` | `GameActionResponse` | Embedded `Success=false` (no active char/incapacitated/no active scene/rule error). |
| `ExplorationHideRequest` | `GameActionResponse` | Embedded `Success=false` preconditions; `Success=true` may still have failed Stealth check message. |
| `ExplorationDoorActionRequest` | `GameActionResponse` | Embedded `Success=false` (no scene/unknown door/undiscovered secret/too far/incapacitated/lockpick or bash fail/unsupported action). |
| `ExplorationDisarmTrapRequest` | `GameActionResponse` | Embedded `Success=false` (not eligible/failed disarm/incapacitated/no char). |
| `ExplorationRecoverStableRequest` | `GameActionResponse` | Embedded `Success=false` (not stable/incapacitated/no char). |
| `ExplorationRestRequest` | `GameActionResponse` (pending proposal or completed rest) | Embedded `Success=false` (in combat/no char/incapacitated/invalid kind/invalid choices/precheck failure). |
| `PickupLootRequest` | `GameActionResponse` | Embedded `Success=false` (no char/incapacitated/loot not in scene/claimed). |
| `ExplorationTravelRequest` | `GameActionResponse` | Embedded `Success=false` (in combat/destination not found). |
| `VoteSharedTimeActionRequest` | `GameActionResponse` (approved, pending, or rejected message) | `LobbyErrorEvent` (`game_not_found`, `no_pending_shared_time_action`, `not_eligible_voter`, `invalid_rest_choice`). |
| `CancelSharedTimeActionRequest` | `GameActionResponse` | `LobbyErrorEvent` (`game_not_found`, `no_pending_shared_time_action`, `not_initiator`). |
| `CombatAttackRequest` | `GameActionResponse` | Embedded `Success=false` (no active combat/no char/not your turn/no action/target not visible/out of range/rules error). |
| `CombatMoveRequest` | `GameActionResponse` | Embedded `Success=false` (no combat/invalid delta/no char/blocked/insufficient movement/rules error); may open reaction window. |
| `CombatEndTurnRequest` | `GameActionResponse` | Embedded `Success=false` (no combat/no char/not turn/rules error). |
| `CombatSpecialActionRequest` | `GameActionResponse` | Embedded `Success=false` (no combat/no char/not turn/unsupported action/not enough allowance/target/visibility/rule error). |
| `CombatBonusActionRequest` | `GameActionResponse` | Embedded `Success=false` (no combat/no char/not turn/no bonus allocation/unsupported/uses exhausted/feature missing). |
| `CombatCastSpellRequest` | `GameActionResponse` | Embedded `Success=false` (no combat/no char/not turn/unknown spell/unsupported/cannot cast/out of range/target not visible/no slots/rule error). Also handles exploration casting. |
| `CombatReadyRequest` | `GameActionResponse` | Embedded `Success=false` (no combat/no char/not turn/invalid trigger or payload/rule error). |
| `CombatReactionRequest` | `GameActionResponse` | Embedded `Success=false` (no pending window/stale id/not reactor owner/rule error). |
| `UseCharacterOptionRequest` | `GameActionResponse` | Embedded `Success=false` (no active char/unsupported option/not known/prereq/uses/target/rule error). In combat maps to UseOption action. |
| `UseClassFeatureRequest` | `GameActionResponse` | Embedded `Success=false` (no char/incapacitated/feature not unlocked/unsupported/action economy/resource/target/rule error). In combat maps to UseFeature action. |
| `GetPickpocketOptionsRequest` | `PickpocketOptionsResponse` | Empty target list when no nearby target exists; `LobbyErrorEvent` for session/auth failures. |
| `ExplorationPickpocketRequest` | `PickpocketActionResponse` | Embedded `Success=false` (combat/out of reach/empty request/unknown target/capacity/check failure with `Detected=true` and crime consequence). |
| `UseItemRequest` | `GameActionResponse` | Embedded `Success=false` (no char/incapacitated/unknown item/unowned/not usable/no allowance/not turn/bad target/dead target/rule error). |

### 18.7 Character detail, inventory, management, level-up

| Request | Success response | Failure notes |
|---|---|---|
| `GetCharacterDetailRequest` | `GameCharacterDetailResponse` | `LobbyErrorEvent` (`game_not_found`, `character_not_found`). |
| `EquipInventoryItemRequest` | `GameInventoryActionResponse` | Embedded `Success=false` + `Detail` (in combat/not found/rule error); `LobbyErrorEvent` for session/character missing. |
| `UnequipInventoryItemRequest` | `GameInventoryActionResponse` | Embedded `Success=false` + `Detail`; `LobbyErrorEvent` for session/character missing. |
| `InsertIntoContainerRequest` | `GameInventoryActionResponse` | Embedded `Success=false` + `Detail`; `LobbyErrorEvent` for session/character missing. |
| `ExtractFromContainerRequest` | `GameInventoryActionResponse` | Embedded `Success=false` + `Detail`; `LobbyErrorEvent` for session/character missing. |
| `PrepareSpellsRequest` | `GameCharacterManagementResponse` | Embedded `Success=false` + `Detail`/`Snapshot` (in combat/dead/unconscious/not caster/no window/invalid set); `LobbyErrorEvent` for session/character missing. |
| `AttuneInventoryItemRequest` | `GameCharacterManagementResponse` (completed or pending focused rest proposal) | Embedded `Success=false` + `Detail`/`Snapshot` (combat/not active/downed/not found/prereq/cap/rest precheck); `LobbyErrorEvent` for session/character missing. |
| `EndAttunementInventoryItemRequest` | `GameCharacterManagementResponse` (completed or pending) | Embedded `Success=false` + `Detail`/`Snapshot`; `LobbyErrorEvent` for session/character missing. |
| `DropInventoryItemRequest` | `GameCharacterManagementResponse` | Embedded `Success=false` + `Detail`/`Snapshot` (combat/not active/downed/not local scene/not found/cursed attuned/bad quantity); `LobbyErrorEvent` for session/character missing. |
| `GetLevelUpOptionsRequest` | `LevelUpOptionsResponse` | `LobbyErrorEvent` (`game_not_found`, `level_up_unavailable`). |
| `PreviewLevelUpRequest` | `LevelUpPreviewResponse` | `LobbyErrorEvent` (`game_not_found`, `level_up_unavailable`, `invalid_level_up_selection`); validation details in response `Errors[]`. |
| `LevelUpCharacterRequest` | `GameActionResponse` (success) | Embedded `Success=false` + snapshot (combat/dead/no pending/invalid selection/rules error); `LobbyErrorEvent` (`game_not_found`); selection conversion errors are returned embedded in `GameActionResponse` on commit (preview returns `LobbyErrorEvent invalid_level_up_selection`). |

### 18.8 Overland

| Request | Success response | Failure notes |
|---|---|---|
| `GetOverlandMapRequest` | `OverlandMapResponse` | `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |
| `OverlandTravelRequest` | `OverlandActionResponse` (`Success=true`) | Embedded `OverlandActionResponse` (`Success=false`, code `in_combat`, `must_be_on_overland`, `unknown_site`, `site_not_discovered`, `invalid_destination`, `travel_failed`); `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |
| `OverlandTravelPreviewRequest` | `OverlandTravelPreviewResponse` (`Success=true`) | Embedded `OverlandTravelPreviewResponse` (`Success=false`, `not_procedural_world`, `in_combat`, `must_be_on_overland`, `unknown_site`, `site_not_discovered`, `invalid_destination`, `travel_preview_failed`); `LobbyErrorEvent` (`game_not_found`). |
| `OverlandAbandonTravelRequest` | `OverlandActionResponse` (`Success=true`) | Embedded (`in_combat`, `no_pending_travel`); `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |
| `OverlandExploreRequest` | `OverlandActionResponse` (`Success=true`) | Embedded (`in_combat`, `must_be_on_overland`, `travel_failed`); `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |
| `OverlandContinueTravelRequest` | `OverlandActionResponse` (`Success=true`) | Embedded (`in_combat`, `no_pending_travel`, `must_return_to_overland`, `invalid_pending_travel`, `travel_failed`); `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |
| `OverlandEnterSiteRequest` | `OverlandActionResponse` (`Success=true`, `EnteredSceneId`) | Embedded (`in_combat`, `must_be_on_overland`, `unknown_site`, `site_not_discovered`, `not_at_site`); `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |
| `OverlandDropInRequest` | `OverlandActionResponse` (`Success=true`, `EnteredSceneId`) | Embedded (`in_combat`, `must_be_on_overland`, `overland_not_initialized`, `invalid_dropin_position`, `impassable_tile`); `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |
| `OverlandLeaveToOverlandRequest` | `OverlandActionResponse` (`Success=true`) | Embedded (`in_combat`, `not_in_scene`); `LobbyErrorEvent` (`game_not_found`, `not_procedural_world`). |

### 18.9 World interaction

| Request | Success response | Failure notes |
|---|---|---|
| `StartDialogueRequest` | `DialogueStateResponse` | `LobbyErrorEvent` (`game_not_found`, `character_not_found`, `dialogue_not_found`, `too_far`, `dialogue_node_not_found`). |
| `ChooseDialogueOptionRequest` | `DialogueStateResponse` | `LobbyErrorEvent` (`game_not_found`, `character_not_found`, `no_active_dialogue`, `choice_not_found`, `choice_unavailable`). |
| `GetQuestJournalRequest` | `QuestJournalResponse` | `LobbyErrorEvent` (`game_not_found`). |
| `SetTrackedQuestRequest` | `QuestJournalResponse` | `LobbyErrorEvent` (`game_not_found`, `quest_not_trackable`). |
| `DismissQuestRequest` | `QuestJournalResponse` | `LobbyErrorEvent` (`game_not_found`, `quest_not_found`, `quest_not_dismissible`); `QuestId="*"` removes all terminal authored/radiant entries. |
| `AbandonQuestRequest` | `QuestJournalResponse` (`Abandoned` status, untracked) | `LobbyErrorEvent` (`game_not_found`, `quest_not_found`, `quest_not_abandonable`); revokes acceptance-time faction reputation deltas recorded in `WorldState.Counters`. |
| `GetMerchantInventoryRequest` | `MerchantInventoryResponse` | `LobbyErrorEvent` (`game_not_found`, `character_not_found`, `merchant_not_found`, `too_far`). |
| `MerchantTradeRequest` | `GameActionResponse` | Embedded `Success=false` + snapshot (merchant/char not found, too far, bad qty/action, unknown item/entry/buyback/service/recipe, insufficient coin/materials, stock/overflow/container/etc.); `LobbyErrorEvent` (`game_not_found`). |
| `DismissActiveServiceRequest` | `GameActionResponse` | Embedded `Success=false` + snapshot (unknown/not active service, in combat); `LobbyErrorEvent` (`game_not_found`). |
| `UseToolRequest` | `GameActionResponse` | Embedded `Success=false` + snapshot (not a tool, tool not carried, in combat); `LobbyErrorEvent` (`game_not_found`). |
| `GetFactionsAndBountyRequest` | `FactionsAndBountyResponse` | `LobbyErrorEvent` (`game_not_found`). |

### 18.10 Saves

| Request | Success response | Failure notes |
|---|---|---|
| `ListSavesRequest` | `SaveListResponse` | — |
| `SaveGameRequest` | `SaveCompletedEvent` | `SaveFailedEvent` (`session_not_found`, `not_host`, `party_defeated`, `not_owner`, `invalid_tag`, lowercased SaveErrorCode). |
| `LoadGameRequest` | `GameRestoredEvent` or `LobbyStateUpdatedEvent` (`ResumeAsLobby=true`) | `SaveFailedEvent` (`invalid_save_id`, `not_found`, `not_owner`, `save_in_use`, `mod_changes_confirmation_required`, `pack_composition_failed`, lowercased load error code, `lobby_error`). |
| `DeleteSaveRequest` | `SaveListResponse` | `SaveFailedEvent` (`invalid_save_id`, `not_found`, `not_owner`, `save_in_use`). |
| `RenameSaveRequest` | `SaveSlotOperationResponse` | `SaveFailedEvent` (`invalid_save_id`, `invalid_display_name`, `not_found`, `not_owner`, `io_error`). |
| `TagSaveRequest` | `SaveSlotOperationResponse` | `SaveFailedEvent` (`invalid_save_id`, `invalid_tag`, `not_found`, `not_owner`, `io_error`). |
| `DuplicateSaveRequest` | `SaveSlotOperationResponse` | `SaveFailedEvent` (`invalid_save_id`, `not_found`, `not_owner`, `save_in_use`, `corrupt`, `invalid_display_name`, lowercased duplicate error code). |
| `ListOrphanedSavesRequest` | `OrphanedSavesResponse` | Lists unowned, non-live legacy/orphaned save files (`Files`, `TotalBytes`, `SavesDirectory`). |
| `DeleteOrphanedSavesRequest` | `SaveSlotOperationResponse` | `SaveFailedEvent` (`confirmation_required` when `Confirm=false`); removes unowned non-live save files and returns refreshed owned list. |

---


## 19. Wire Integer Enum Values & Protocol Enums

Many protocol DTO fields are typed `int`/`int?` to carry an enum contract. This section lists the numeric values a third-party client must send/interpret. Protocol-declared enums (`SceneProjectionMode`, `OverlandTravelPace`, `GameViewMode`, `GameChatChannel`, `GamePresenceStatus`, `LevelUpChoiceKind`) are also sent as MessagePack integers unless a field explicitly types them as a protocol enum; their values are included here for completeness. The Section 19.1 wire-enum contracts and Section 19.3 protocol-declared enums are included in the handshake `SchemaFingerprint` (Section 2.2); changing any member name, integer value, or declared enum value requires a `ProtocolRevision`/fingerprint update.

### 19.1 Core / gameplay enums carried in `int` fields

These enums are not declared as `Engine.Protocol` enum types, but their integer values are sent in DTO `int`/`int?` fields (for example `CreationChoiceRequest.Kind`, `LobbyStateMessage.Status`, `CombatReadyRequest.*`, `GameCombatSnapshotMessage.Phase`, `GameActiveEffectMessage.DurationType`).

#### `LobbyRole`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Player` | Party character role |
| 1 | `Spectator` | Read-only observer role |
| 2 | `LobbyOnly` | Lobby-chat-only role; not a session participant |

#### `LobbyVisibility`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Public` | Listed and publicly joinable |
| 1 | `FriendsOrInvite` | Join requires an invite |
| 2 | `Private` | Join requires invite or a non-empty password (when not invited) |

#### `LobbyStatus`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `PreGame` | Staging lobby |
| 1 | `InGame` | Session started; lobby remains for chat/observers |
| 2 | `Closed` | Lobby disbanded/removed |

#### `LobbyChatChannel`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Lobby` | All lobby members send/read |
| 1 | `Observer` | Spectators and LobbyOnly members send/read |
| 2 | `Party` | Player-role members send/read |

#### `CreationStep`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Class` | Class and class skill choices |
| 1 | `Background` | Background selection |
| 2 | `Species` | Species and optional lineage |
| 3 | `AbilityScores` | Ability score method/scores |
| 4 | `Equipment` | Class/background equipment choices |
| 5 | `FeaturesAndLanguages` | Pending feature/language choices |
| 6 | `Spells` | Spell/invocation choices |
| 7 | `Details` | Alignment and name |
| 8 | `Review` | Final review/finalize |

#### `CreationChoiceKind`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `SetName` | Set character name |
| 1 | `SelectClass` | Select class |
| 2 | `SelectSkills` | Select class skills |
| 3 | `SelectSpecies` | Select species (+ lineage) |
| 4 | `SelectBackground` | Select background |
| 5 | `SetAbilityScores` | Set ability score method/scores/increases |
| 6 | `SetEquipment` | Select class/background equipment options |
| 7 | `SetSpells` | Select cantrips/prepared/spellbook/invocations |
| 8 | `NavigateBack` | Navigate to previous step |
| 9 | `NavigateToStep` | Navigate to TargetStep |
| 10 | `SelectFeatureChoice` | Resolve pending feature choice |
| 11 | `SetAlignment` | Set alignment |

#### `AbilityScoreMethod`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `StandardArray` | Assign 15,14,13,12,10,8 |
| 1 | `PointBuy` | Spend 27 points across 8-15 |
| 2 | `Rolled4d6` | Roll 4d6 drop lowest server-side |

#### `WorldSize`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Small` | Smallest overland map size |
| 1 | `Medium` | Default size |
| 2 | `Large` |  |
| 3 | `ExtraLarge` |  |
| 4 | `Giant` | Largest overland map size (up to 256x256) |

#### `EquipmentSlot`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Armor` | Body armor |
| 1 | `MainHand` | Main-hand weapon/held item |
| 2 | `OffHand` | Off-hand weapon/shield/focus |
| 3 | `Head` | Head |
| 4 | `Neck` | Neck |
| 5 | `Cloak` | Cloak |
| 6 | `Wrists` | Wrists |
| 7 | `Hands` | Hands |
| 8 | `Waist` | Waist |
| 9 | `Legs` | Legs |
| 10 | `Feet` | Feet |
| 11 | `Ring1` | Ring 1 |
| 12 | `Ring2` | Ring 2 |
| 13 | `Container` | Container slot |

#### `RestKind`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `ShortRest` | Short Rest (1 hour) |
| 1 | `LongRest` | Long Rest (8 hours) |

#### `CombatPhase`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Active` | Normal turn resolution |
| 1 | `AwaitingReaction` | Blocking reaction window; only CombatReactionRequest is valid |
| 2 | `Ended` | Combat ended (cleared from snapshot state) |

#### `CombatActionKind`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Attack` | Basic attack |
| 1 | `Move` | Move (also readied payload) |
| 2 | `Dash` | Dash |
| 3 | `Disengage` | Disengage |
| 4 | `Dodge` | Dodge |
| 5 | `Help` | Help |
| 6 | `Grapple` | Grapple |
| 7 | `Shove` | Shove |
| 8 | `CastSpell` | Cast spell |
| 9 | `Ready` | Ready action |
| 10 | `Hide` | Hide |
| 11 | `Search` | Search |
| 12 | `Study` | Study |
| 13 | `Utilize` | Utilize object |
| 14 | `ReactionResponse` | Reaction window response |
| 15 | `UseOption` | Use structured character option |
| 16 | `EndTurn` | End turn |
| 17 | `Flee` | Flee combat |
| 18 | `OffhandAttack` | Two-weapon off-hand attack |
| 19 | `UseFeature` | Activate class/subclass feature |

#### `CombatTriggerKind`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `TurnStarted` | Subject turn starts |
| 1 | `TurnEnded` | Subject turn ends |
| 2 | `EnteredRange` | Subject enters TriggerRangeFeet |
| 3 | `LeftRange` | Subject leaves TriggerRangeFeet |
| 4 | `Attacked` | Subject is attacked (filter TriggerAttackOutcome) |
| 5 | `Damaged` | Subject takes damage |
| 6 | `SpellCast` | Subject casts a spell |
| 7 | `ConditionApplied` | Subject gains condition (TriggerConditionId) |
| 8 | `Dropped` | Subject drops |

#### `CombatTriggerSubject`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Any` | Any creature |
| 1 | `Self` | Self |
| 2 | `Ally` | Ally |
| 3 | `Hostile` | Hostile |
| 4 | `Specific` | Specific combatant (TriggerSubjectId required) |

#### `CombatAttackOutcome`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Any` | Any attack outcome |
| 1 | `Hit` | Hit |
| 2 | `Miss` | Miss |
| 3 | `Critical` | Critical hit |

#### `PendingReactionKind`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `OpportunityAttack` | Opportunity attack window |
| 1 | `ReadiedAction` | Readied action trigger window |

#### `SpellCastSourceKind`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Cantrip` | Cantrip cast source |
| 1 | `SpellSlot` | Spell slot (level in SlotLevel) |
| 2 | `Ritual` | Ritual |
| 3 | `FreeCast` | Free cast (source key in CastSourceId) |
| 4 | `Innate` | Innate spell source |
| 5 | `AtWill` | At-will spell source |

#### `DurationType (Domain)`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Instantaneous` | Instantaneous |
| 1 | `Rounds` | Duration measured in rounds |
| 2 | `Minutes` | Duration measured in minutes |
| 3 | `Hours` | Duration measured in hours |
| 4 | `Days` | Duration measured in days |
| 5 | `UntilDispelled` | Lasts until dispelled |
| 6 | `UntilTriggered` | Lasts until triggered |
| 7 | `Special` | Special/content-defined duration |

#### `DurationBoundary`

| Value | Member | Meaning |
|---:|---|---|
| 0 | `None` | No automatic boundary expiry |
| 1 | `StartOfTurn` | Start of a creature turn |
| 2 | `EndOfTurn` | End of a creature turn |
| 3 | `RoundTick` | Round tick boundary |
| 4 | `ExplorationClock` | Exploration clock boundary |

### 19.2 Participant, sender, vote and level-up integer conventions

| Context field | Values |
|---|---|
| `GameSessionParticipantMessage.Role` / `GameChatMessageEvent.SenderRole` (participant roles) | `0 Player`, `1 Spectator`; `GameChatMessageEvent.SenderRole` also uses `2 System` for server notices |
| `LobbyChatMessageEvent.SenderRole` | `0 Player`, `1 Spectator`, `2 LobbyOnly` (mirrors `LobbyRole`) |
| `GamePendingSharedTimeVoterMessage.Status` | `0 Pending`, `1 Approve`, `2 Reject` |
| `LevelUpSelectionMessage.HitPointGainMode` | `0 FixedAverage`, `1 Rolled` |
| `FriendProfileMessage.Presence`, `PresenceUpdatedEvent.Status` | `GamePresenceStatus` integers: `0 Online`, `1 Away`, `2 Disconnected`, `3 Reconnecting` (server never assigns 3; client-local) |

### 19.3 Protocol-declared enums

These six enums are declared in `Engine.Protocol` and serialized as their integer values:

#### `GameChatChannel`

In-game chat channel.

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Party` | Player-role party chat. |
| 1 | `Whisper` | Direct member-to-member whisper. |
| 2 | `System` | Server-authored system notice. |

#### `GamePresenceStatus`

Presence status for session and lobby participants.

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Online` | Connected and recently active. |
| 1 | `Away` | Connected but idle or manually away. |
| 2 | `Disconnected` | Disconnected within the rejoin grace period. |
| 3 | `Reconnecting` | Client-local state while attempting to reconnect. |

#### `SceneProjectionMode`

Server-side scene projection mode requested by a client.

| Value | Member | Meaning |
|---:|---|---|
| 0 | `LayerSlice2D` | Server projects the active elevation layer Z into a 2D slice with connector glyphs and drop-off depth hints. |
| 1 | `TopDown2D` | Server projects the highest non-void surface across all elevation layers. |
| 2 | `Full3D` | Server sends all 3D elevation layers and vertical connectors alongside the active slice. |

#### `LevelUpChoiceKind`

Kind of a level-up choice step.

| Value | Member | Meaning |
|---:|---|---|
| 0 | `HitPointGain` | Fixed-average or rolled Hit Point gain. |
| 1 | `Subclass` | Subclass selection. |
| 2 | `AbilityScoreIncreaseOrFeat` | Ability Score Improvement or feat selection. |
| 3 | `FeatureChoice` | Generic feature choice. |
| 4 | `Cantrips` | New cantrips. |
| 5 | `PreparedSpells` | New prepared/known spells. |
| 6 | `Spellbook` | New spellbook additions. |
| 7 | `Invocations` | New invocations. |
| 8 | `OptionSubChoice` | Option-scoped sub-choice step. |

#### `OverlandTravelPace`

Overland travel pace.

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Fast` | Fast pace. |
| 1 | `Normal` | Normal pace. |
| 2 | `Slow` | Slow pace. |

#### `GameViewMode`

Top-level view mode of a game session.

| Value | Member | Meaning |
|---:|---|---|
| 0 | `Overland` | Party is on the overland map. |
| 1 | `LocalScene` | Party is inside a local tactical scene. |


### 19.4 Other string-valued status conventions

- `GameRestStatusMessage.ActiveRestKind`: `"ShortRest"` or `"LongRest"` (or null when no rest active).
- `GamePendingSharedTimeActionMessage.Kind`: `"short_rest"`, `"long_rest"`, `"attune"`, `"end_attunement"` (generic fallback `"shared_time"`).
- `GamePendingSharedTimeVoterMessage.Status`: `0 Pending`, `1 Approve`, `2 Reject`.
- `GameChatMessageEvent.SenderRole`: `0 Player`, `1 Spectator`, `2 System`; `GameSessionParticipantMessage.Role`: `0 Player`, `1 Spectator`; `LobbyChatMessageEvent.SenderRole`: `0 Player`, `1 Spectator`, `2 LobbyOnly`.
- `GameCharacterDetailResponse.AbilityScores` keys: `Strength`, `Dexterity`, `Constitution`, `Intelligence`, `Wisdom`, `Charisma` (same names accepted in `BackgroundIncreases`, `AbilityScoreIncreases`, level-up ability increases).
- `GameCharacterDetailResponse.Currency` keys: `cp`, `sp`, `ep`, `gp`, `pp`.
- `GameSpellOptionMessage.RangeKind`: `Self`, `Touch`, `Feet`, `Miles`, `Sight`, `Unlimited`, `Special`. `TargetingKind`: `Self`, `SingleCreature`, `MultipleCreatures`, `Area`, `Touch`, `Object`, `Location`. `AreaShape`: content strings such as `Sphere`, `Cylinder`, `Emanation`, `Cube`, `Cone`, `Line`.
- `GameSnapshotResponse.CurrentLightLevel`: `"Bright"`, `"Dim"`, `"Darkness"` (or null).
- `OverlandTileMessage.Visibility`: `"Revealed"`, `"Visited"`. `RoadKind`/`OverlandRouteMessage.RoadKind`: `"None"`, `"Trail"`, `"Road"`, `"Highway"`. `SiteKind`: `"Settlement"`, `"Camp"`, `"Dungeon"`, `"Ruin"`, `"Cave"`, `"Shrine"`, `"Landmark"`, `"Custom"`.
- `QuestJournalEntryMessage.Status` / `GameTrackedQuestMessage.Status`: `Active`, `ReadyToTurnIn`, `Completed`, `Failed`, `Expired`, `Reassigned` (case-sensitive display strings from content/runtime; treat as opaque display/status strings and check active/trackable via `quest_not_trackable`/journal flags).
- `LevelUpSelectionMessage.HitPointGainMode`: `0 FixedAverage`, `1 Rolled`.
- `CreationOptionMessage.Metadata` and step metadata are string→string maps; clients should treat them as hints/labels/limits and not assume every key is present in every content/mod configuration.
- `GameOptionActionMessage.Kind`/`Activation`/`Trigger`/`Recharge` and `SelectedValues` are content-defined strings; display them and map only known interaction ids to specialized `UseCharacterOptionRequest` flows (or expose them through content-specific option pickers).

---

## 20. Complete Message & Type Catalog

Every public `[MessagePackObject]` DTO in `Engine.Protocol` is listed here (except `WireMessage`, documented in Section 2.3). The frozen handshake messages (`hello`, `welcome`, `rejected`) are intentionally **not** `[MessagePackObject]` DTOs, are not in this catalog, and are documented separately as string-keyed maps in Section 2.2. For each DTO, the table gives the wire key index, field name, C#/wire field type, and source XML documentation summary (cleaned for brevity). Type names are the exact strings sent in `WireMessage.Type` with the `Engine.Protocol.` prefix, e.g. `Engine.Protocol.GameSnapshotResponse`. Namespaces/type names must match exactly.

> **Reserved / non-live types:** `GetVaultCharacterRequest` is defined but not wired in the runtime (`unsupported_message`); `PresenceUpdatedEvent` is defined but the runtime emits `GamePresenceUpdatedEvent`/snapshot/lobby presence instead; `CreationSelectionConfirmed` and `PartyUpdatedMessage` are only produced by the legacy `CharacterCreationService` and are not returned by live runtime creation handlers (which return `CreationStepResponse`/`CharacterCreatedMessage`); `SaveSlotMessage` does not carry `WorldgenPresetId` even though saves persist it internally.

### 20.1 Connection, Profiles, Social & Vault

#### `CreateProfileRequest`

Request creating a server-local player profile.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Username` | `string` | Login username. |
| 1 | `Password` | `string` | Password. |
| 2 | `Avatar` | `string?` | Optional avatar id/url. |
| 3 | `Color` | `string?` | Optional color string. |

#### `CreateProfileResponse`

Response with newly created profile.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Username` | `string` | Username. |
| 2 | `DisplayName` | `string` | Display name. |
| 3 | `FriendTag` | `string` | Friend tag. |

#### `AuthenticateProfileRequest`

Request authenticating a player profile with username and password.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Username` | `string` | Login username. |
| 1 | `Password` | `string` | Password. |

#### `ProfileAuthenticatedResponse`

Profile authenticated response.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Username` | `string` | Username. |
| 2 | `DisplayName` | `string` | Display name. |
| 3 | `FriendTag` | `string` | Friend tag. |

#### `UpdateDisplayNameRequest`

Request updating the authenticated player's display name (login username is unchanged).

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `DisplayName` | `string` | The new display name. |

#### `UpdateDisplayNameResponse`

Response after updating a profile display name.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the update succeeded. |
| 1 | `DisplayName` | `string` | The persisted display name. |
| 2 | `Message` | `string` | Human-readable result/error message. |
| 3 | `Username` | `string` | Login username (unchanged). |
| 4 | `FriendTag` | `string` | Friend tag (unchanged unless explicitly requested). |

#### `VaultCharacterSummaryMessage`

Vault character summary DTO.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `VaultCharacterId` | `Guid` | Vault character id. |
| 1 | `OwnerPlayerId` | `Guid` | Owner player id. |
| 2 | `Name` | `string` | Name. |
| 3 | `ClassId` | `string` | Class id. |
| 4 | `SpeciesId` | `string` | Species id. |
| 5 | `Level` | `int` | Level. |
| 6 | `CurrentVersion` | `int` | Current version. |
| 7 | `CreatedAtTicks` | `long` | Creation UTC ticks. |
| 8 | `UpdatedAtTicks` | `long` | Update UTC ticks. |
| 9 | `CampaignId` | `string?` | Campaign pack id associated with this vault copy. |
| 10 | `CampaignName` | `string?` | Human-readable campaign name associated with this vault copy. |
| 11 | `WorldName` | `string?` | Optional player-facing procedural world name. |
| 12 | `SourceSaveId` | `string?` | Most recent source save slot id that synced this copy. |
| 13 | `SourceSaveName` | `string?` | Most recent source save display name. |
| 14 | `OriginVaultCharacterId` | `Guid?` | Original vault character id when this row is a divergence branch. |
| 15 | `IsBranch` | `bool` | Whether this row is a divergence branch copy. |
| 16 | `IsOrphaned` | `bool` | Whether this branch is orphaned with no existing save link. |
| 17 | `IsLinked` | `bool` | Whether this vault copy is referenced by an existing campaign save. |
| 18 | `IsCopy` | `bool` | Whether this row is an explicit copy created from another vault row. |
| 19 | `IsOriginal` | `bool` | Whether this row is an original/master vault character. |
| 20 | `LinkedSaveNames` | `string[]` | Display names of existing campaign saves linked to this vault copy. |

#### `ListVaultCharactersRequest`

Request listing a player's vault characters.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |

#### `VaultListResponse`

Response listing vault characters.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Characters` | `VaultCharacterSummaryMessage[]` | Vault character summaries. |

#### `GetVaultCharacterRequest`

Request getting a vault character metadata/snapshot reference.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `VaultCharacterId` | `Guid` | Vault character id. |
| 2 | `Version` | `int?` | Optional version. |

#### `DeleteVaultCharacterRequest`

Request deleting a vault character.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `VaultCharacterId` | `Guid` | Vault character id. |
| 2 | `Unlink` | `bool` | Whether linked campaign copies should be detached before deletion. |

#### `CopyVaultCharacterRequest`

Request creating an explicit independent copy of a vault character.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `VaultCharacterId` | `Guid` | Source vault character id. |

#### `VaultCharacterCopiedEvent`

Event confirming a vault character copy was created.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `SourceVaultCharacterId` | `Guid` | Source vault character id. |
| 2 | `Character` | `VaultCharacterSummaryMessage` | Newly created vault character summary. |

#### `ListRecoverableVaultCharactersRequest`

Request listing unlinked or missing-vault campaign characters that can be restored into the Vault.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |

#### `RecoverableVaultCharacterMessage`

Recoverable campaign character candidate for Vault restoration.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SourceKind` | `string` | Source kind (session or save). |
| 1 | `SourceId` | `string` | Source id (game id for sessions, save id for saves). |
| 2 | `SourceLabel` | `string` | Human-readable source label. |
| 3 | `CampaignCharacterId` | `Guid` | Campaign-local character id. |
| 4 | `Name` | `string` | Character name. |
| 5 | `ClassId` | `string` | Class id. |
| 6 | `SpeciesId` | `string` | Species id. |
| 7 | `Level` | `int` | Character level. |
| 8 | `PreviousVaultCharacterId` | `Guid?` | Previous vault character id when present. |
| 9 | `PreviousVaultBaseVersion` | `int?` | Previous vault base version when present. |
| 10 | `CampaignId` | `string?` | Campaign pack id. |
| 11 | `CampaignName` | `string?` | Campaign name. |
| 12 | `WorldName` | `string?` | Optional world name. |

#### `ListRecoverableVaultCharactersResponse`

Response listing recoverable campaign characters.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `Candidates` | `RecoverableVaultCharacterMessage[]` | Recoverable candidates. |

#### `RecoverVaultCharacterRequest`

Request restoring a campaign character into the Vault as a new master.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `SourceKind` | `string` | Source kind (session or save). |
| 2 | `SourceId` | `string` | Source id (game id for sessions, save id for saves). |
| 3 | `CampaignCharacterId` | `Guid` | Campaign-local character id. |

#### `VaultCharacterRecoveredEvent`

Event confirming a campaign character was restored into the Vault.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `CampaignCharacterId` | `Guid` | Campaign-local character id that was re-linked. |
| 2 | `SourceKind` | `string` | Source kind (session or save). |
| 3 | `SourceId` | `string` | Source id (game id for sessions, save id for saves). |
| 4 | `Character` | `VaultCharacterSummaryMessage` | Restored vault character summary. |

#### `ImportVaultCharacterRequest`

Request importing a vault character as a campaign-local copy.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `VaultCharacterId` | `Guid` | Vault character id. |
| 2 | `CampaignCharacterId` | `Guid` | New campaign-local character id. |
| 3 | `Version` | `int?` | Optional source version. |

#### `ImportVaultCharacterResponse`

Response confirming vault character import.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `CampaignCharacterId` | `Guid` | Campaign-local character id. |
| 2 | `VaultCharacterId` | `Guid` | Source vault character id. |
| 3 | `BaseVersion` | `int` | Recorded base version. |

#### `SyncVaultCharacterRequest`

Request syncing campaign-local changes back to the vault.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `VaultCharacterId` | `Guid` | Linked vault character id. |
| 2 | `BaseVersion` | `int` | Base version of the campaign copy. |

#### `VaultCharacterSyncedEvent`

Event indicating vault sync completed (possibly by creating a new branch).

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `VaultCharacterId` | `Guid` | Original vault character id. |
| 1 | `ResultVaultCharacterId` | `Guid` | Resulting vault character id (branch id on divergence). |
| 2 | `Version` | `int` | New version. |
| 3 | `BranchCreated` | `bool` | Whether a new branch copy was created. |

#### `VaultCharacterDeletedEvent`

Event confirming a vault character was deleted.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owner player id. |
| 1 | `VaultCharacterId` | `Guid` | Vault character id. |
| 2 | `Deleted` | `bool` | Whether deletion succeeded. |
| 3 | `UnlinkedCampaignCopies` | `int` | Number of linked campaign copies detached before deletion. |

#### `SearchProfilesRequest`

Request searching player profiles by friend tag, username, or display name fragment.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `Query` | `string` | Search query. |

#### `ProfileSearchResultMessage`

Profile summary result for player-search pickers.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `DisplayName` | `string` | Display name. |
| 2 | `FriendTag` | `string` | Friend tag. |

#### `ProfileSearchResponse`

Response listing matching profiles for friend request pickers.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `Results` | `ProfileSearchResultMessage[]` | Matching profiles. |

#### `FriendProfileMessage`

Friend profile DTO.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `DisplayName` | `string` | Display name. |
| 2 | `FriendTag` | `string` | Friend tag. |
| 3 | `Presence` | `int` | Presence int value. |

#### `SendFriendRequestMessage`

Request sending a friend request.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requester player id. |
| 1 | `TargetPlayerId` | `Guid` | Target player id. |

#### `RespondFriendRequestMessage`

Request responding to a friend request.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Responder player id. |
| 1 | `FromPlayerId` | `Guid` | Requester id. |
| 2 | `Accept` | `bool` | Acceptance flag. |

#### `RemoveFriendMessage`

Request removing a friend.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `FriendId` | `Guid` | Friend id. |

#### `BlockPlayerMessage`

Request blocking a player.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `TargetPlayerId` | `Guid` | Target player id. |

#### `ListFriendsRequest`

Request listing friends and friend-visible presence.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |

#### `ListPendingFriendRequestsRequest`

Request listing incoming pending friend requests with requester details.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |

#### `PendingFriendRequestMessage`

Incoming pending friend request summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `FromPlayerId` | `Guid` | Requester player id. |
| 1 | `DisplayName` | `string` | Requester display name. |
| 2 | `FriendTag` | `string` | Requester friend tag. |
| 3 | `CreatedAtTicks` | `long` | Creation UTC ticks. |

#### `PendingFriendRequestsResponse`

Response listing incoming pending friend requests.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Requests` | `PendingFriendRequestMessage[]` | Incoming pending requests. |

#### `FriendListUpdatedEvent`

Friend list update / response.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Friends` | `FriendProfileMessage[]` | Friends. |

#### `FriendRequestReceivedEvent`

Incoming friend request event.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `FromPlayerId` | `Guid` | Requester id. |
| 1 | `ToPlayerId` | `Guid` | Recipient id. |
| 2 | `CreatedAtTicks` | `long` | Creation UTC ticks. |

#### `PresenceUpdatedEvent`

Friend presence update event.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Status` | `int` | Presence int value. |
| 2 | `UpdatedAtTicks` | `long` | Update UTC ticks. |

### 20.2 Character Creation & Repair

#### `StartCharacterRepairRequest`

Client request to audit and start repairing an incomplete Vault character.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owning player id. |
| 1 | `VaultCharacterId` | `Guid` | Vault character id (or campaign character id when GameId is specified). |
| 2 | `GameId` | `Guid?` | Optional active campaign game id when repairing a character in a loaded session. |

#### `SubmitCharacterRepairChoiceRequest`

Client request submitting one missing choice during character repair.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Owning player id. |
| 1 | `VaultCharacterId` | `Guid` | Vault character id. |
| 2 | `ChoiceKey` | `string` | Missing choice key. |
| 3 | `Ids` | `string[]` | Selected option ids. |
| 4 | `GameId` | `Guid?` | Optional active campaign game id when repairing a character in a loaded session. |

#### `CharacterRepairStepResponse`

Server response describing either the next required repair choice or repair completion.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `VaultCharacterId` | `Guid` | Vault character id. |
| 1 | `CharacterName` | `string` | Character name. |
| 2 | `IsComplete` | `bool` | Whether repair is complete and saved. |
| 3 | `AutoAppliedSummaries` | `string[]` | Summaries of deterministic grants automatically restored. |
| 4 | `ChoiceKey` | `string?` | Current choice key when not yet complete. |
| 5 | `ChoiceTitle` | `string?` | Current choice title. |
| 6 | `ChoiceKind` | `string?` | Current choice kind. |
| 7 | `Prompt` | `string?` | Client-facing prompt text. |
| 8 | `MinSelections` | `int` | Minimum selections required. |
| 9 | `MaxSelections` | `int` | Maximum selections allowed. |
| 10 | `RemainingChoices` | `int` | Remaining missing choice count including the current one. |
| 11 | `Options` | `CreationOptionMessage[]` | Selectable options for the current missing choice. |

#### `CreationStartRequest`

Client request to begin character creation.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Creating player id. |

#### `CreationCancelRequest`

Client request to cancel an in-progress creation draft.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Creating player id. |

#### `CreationChoiceRequest`

Client request carrying a creation step choice or navigation command.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Creating player id. |
| 1 | `Kind` | `int` | CreationChoiceKind integer value. |
| 2 | `Id` | `string?` | Primary option id. |
| 3 | `Ids` | `string[]?` | Multiple selected ids. |
| 4 | `SecondaryId` | `string?` | Secondary option/lineage/equipment id. |
| 5 | `AbilityScoreMethod` | `int?` | AbilityScoreMethod integer value. |
| 6 | `AbilityScores` | `Dictionary<string, int>?` | Base ability scores keyed by ability name. |
| 7 | `BackgroundIncreases` | `Dictionary<string, int>?` | Background increases keyed by ability name. |
| 8 | `ClassEquipmentOptionId` | `string?` | Class equipment option id. |
| 9 | `BackgroundEquipmentOptionId` | `string?` | Background equipment option id. |
| 10 | `Cantrips` | `string[]?` | Chosen cantrips. |
| 11 | `PreparedSpells` | `string[]?` | Chosen prepared spells. |
| 12 | `Spellbook` | `string[]?` | Chosen spellbook spells. |
| 13 | `Invocations` | `string[]?` | Chosen invocations. |
| 14 | `CharacterName` | `string?` | Character name for SetName choices. |
| 15 | `TargetStep` | `int?` | Target CreationStep integer value for navigation. |

#### `CreationOptionMessage`

One selectable creation option.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Option id. |
| 1 | `Label` | `string` | Display label. |
| 2 | `Description` | `string?` | Optional description. |
| 3 | `Metadata` | `Dictionary<string, string>?` | Optional metadata. |

#### `CreationStepResponse`

Server response containing current step progress and options.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Step` | `int` | CreationStep integer value. |
| 2 | `StepNumber` | `int` | One-based step number. |
| 3 | `StepName` | `string` | Step name. |
| 4 | `Options` | `CreationOptionMessage[]` | Current step options. |
| 5 | `CompletedSteps` | `int[]` | Completed step integer values. |
| 6 | `IsComplete` | `bool` | Whether the draft is ready to complete. |
| 7 | `Prompt` | `string?` | Client-facing instruction for the current step. |
| 8 | `MinSelections` | `int` | Minimum number of selections for the step. |
| 9 | `MaxSelections` | `int` | Maximum number of selections for the step. |
| 10 | `Metadata` | `Dictionary<string, string>?` | Optional extra step metadata. |
| 11 | `Preview` | `CreationPreviewMessage?` | Server-calculated live preview for the current draft. |

#### `CreationSelectionConfirmed`

Server confirmation that a creation selection was accepted.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `Step` | `int` | Current CreationStep integer value. |
| 2 | `StepNumber` | `int` | Current step number. |
| 3 | `StepName` | `string` | Current step name. |
| 4 | `Advanced` | `bool` | Whether the step advanced. |
| 5 | `IsComplete` | `bool` | Whether the draft is ready to complete. |

#### `CreationErrorResponse`

Structured creation error response.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Code` | `string` | Stable error code. |
| 1 | `Message` | `string` | Human-readable error message. |

#### `CharacterCreatedMessage`

Server response carrying a completed level-1 character sheet summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CharacterId` | `Guid` | Character id. |
| 1 | `OwnerId` | `Guid` | Owner player id. |
| 2 | `Name` | `string` | Character name. |
| 3 | `Level` | `int` | Character level. |
| 4 | `ClassId` | `string` | Class id. |
| 5 | `SpeciesId` | `string` | Species id. |
| 6 | `LineageId` | `string?` | Optional lineage id. |
| 7 | `BackgroundId` | `string` | Background id. |
| 8 | `AbilityScores` | `Dictionary<string, int>` | Final ability scores keyed by ability name. |
| 9 | `HitDie` | `int` | Class Hit Die size. |
| 10 | `MaxHp` | `int` | Maximum HP. |
| 11 | `CurrentHp` | `int` | Current HP. |
| 12 | `ProficiencyBonus` | `int` | Proficiency bonus. |
| 13 | `ArmorClass` | `int` | Armor Class. |
| 14 | `Initiative` | `int` | Initiative modifier. |
| 15 | `SpellSaveDC` | `int?` | Spell save DC for casters. |
| 16 | `SpellAttackBonus` | `int?` | Spell attack bonus for casters. |
| 17 | `SpellSlots` | `Dictionary<int, int>?` | Spell slots by spell level. |
| 18 | `Cantrips` | `string[]?` | Cantrips. |
| 19 | `PreparedSpells` | `string[]?` | Prepared spells. |
| 20 | `Spellbook` | `string[]?` | Spellbook spells. |
| 21 | `EquipmentItemIds` | `string[]` | Equipment item ids. |
| 22 | `CurrencyCopper` | `long` | Total currency in copper pieces. |
| 23 | `FeatureIds` | `string[]` | Unlocked feature ids. |
| 24 | `TraitIds` | `string[]` | Species/lineage trait ids. |
| 25 | `FeatIds` | `string[]` | Chosen feat ids. |

#### `PartyUpdatedMessage`

Server broadcast emitted after a created character is placed in the party.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ActiveCharacterIds` | `Guid[]` | Active party character ids in order. |
| 1 | `RosterCharacterIds` | `Guid[]` | Roster character ids. |
| 2 | `UpdatedCharacterId` | `Guid` | Character id added/updated by this event. |

#### `CreationCancelledMessage`

Server confirmation that a creation draft was cancelled.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |

#### `CreationSkillPreviewMessage`

Preview of one skill on the creation preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SkillId` | `string` | Skill id. |
| 1 | `Name` | `string` | Skill display name. |
| 2 | `Ability` | `string` | Default ability name. |
| 3 | `Bonus` | `int` | Total skill bonus. |
| 4 | `Proficient` | `bool` | Whether the character is proficient. |
| 5 | `Expertise` | `bool` | Whether the character has expertise. |

#### `CreationWeaponAttackMessage`

Preview of one weapon attack line on the creation preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ItemId` | `string` | Weapon item id. |
| 1 | `WeaponName` | `string` | Weapon display name. |
| 2 | `AttackBonus` | `int` | Attack bonus. |
| 3 | `DamageSummary` | `string` | Damage summary. |
| 4 | `Proficient` | `bool` | Whether the character is proficient with the weapon. |
| 5 | `MasteryProperty` | `string?` | Optional weapon mastery property. |

#### `CreationPreviewMessage`

Server-derived, non-mutating preview of a character creation draft.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Name` | `string?` | Chosen character name. |
| 1 | `Alignment` | `string?` | Chosen alignment display name. |
| 2 | `ClassId` | `string?` | Chosen class id. |
| 3 | `SpeciesId` | `string?` | Chosen species id. |
| 4 | `LineageId` | `string?` | Chosen lineage id. |
| 5 | `BackgroundId` | `string?` | Chosen background id. |
| 6 | `HasAbilityScores` | `bool` | Whether base ability scores have been assigned. |
| 7 | `AbilityScores` | `Dictionary<string, int>` | Final ability scores keyed by ability name. |
| 8 | `AbilityModifiers` | `Dictionary<string, int>` | Ability modifiers keyed by ability name. |
| 9 | `HitDie` | `int?` | Class Hit Die size. |
| 10 | `MaxHp` | `int?` | Preview maximum HP. |
| 11 | `ProficiencyBonus` | `int?` | Preview proficiency bonus. |
| 12 | `ArmorClass` | `int?` | Preview armor class once equipment is chosen. |
| 13 | `Initiative` | `int?` | Preview initiative modifier. |
| 14 | `PassivePerception` | `int?` | Preview passive Perception. |
| 15 | `SpellSaveDC` | `int?` | Preview spell save DC. |
| 16 | `SpellAttackBonus` | `int?` | Preview spell attack bonus. |
| 17 | `Skills` | `CreationSkillPreviewMessage[]` | Preview skills. |
| 18 | `WeaponAttacks` | `CreationWeaponAttackMessage[]` | Preview weapon attacks. |
| 19 | `EquipmentItemIds` | `string[]` | Preview equipment item ids. |
| 20 | `CurrencyCopper` | `long?` | Preview currency in copper pieces. |
| 21 | `Languages` | `string[]` | Preview languages. |
| 22 | `FeatureIds` | `string[]` | Preview feature ids. |
| 23 | `FeatIds` | `string[]` | Preview feat ids. |
| 24 | `TraitIds` | `string[]` | Preview trait ids. |
| 25 | `Cantrips` | `string[]` | Preview cantrip ids. |
| 26 | `PreparedSpells` | `string[]` | Preview prepared spell ids. |
| 27 | `Spellbook` | `string[]` | Preview spellbook spell ids. |
| 28 | `WeaponMasteries` | `string[]` | Preview weapon mastery ids. |
| 29 | `IsComplete` | `bool` | Whether the draft is complete and awaiting final review confirmation. |

#### `PreviewCreationRequest`

Request a non-mutating preview of the current draft or a candidate creation choice.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Creating player id. |
| 1 | `Choice` | `CreationChoiceRequest?` | Optional candidate choice to preview without committing. |

#### `PreviewCreationResponse`

Response carrying a server-calculated creation preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether preview generation succeeded. |
| 1 | `Preview` | `CreationPreviewMessage?` | Preview. |
| 2 | `Code` | `string?` | Error code. |
| 3 | `Message` | `string?` | Error message. |

#### `CreationRollScoresRequest`

Request a server-side 4d6-drop-lowest rolled ability score preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Creating player id. |

#### `CreationRollScoresResponse`

Response carrying server-rolled base ability scores for preview/acceptance.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether rolling succeeded. |
| 1 | `Scores` | `Dictionary<string, int>` | Rolled base scores keyed by ability name. |
| 2 | `Code` | `string?` | Error code. |
| 3 | `Message` | `string?` | Error message. |

#### `CreationNameSuggestionsRequest`

Request content-aware character name suggestions for the current draft.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Creating player id. |

#### `CreationNameSuggestionsResponse`

Response carrying suggested character names.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether suggestion succeeded. |
| 1 | `Names` | `string[]` | Suggested names. |
| 2 | `Code` | `string?` | Error code. |
| 3 | `Message` | `string?` | Error message. |

#### `CreationFinalizeRequest`

Request explicit finalization from the creation Review step.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Creating player id. |

### 20.3 Content Packs, Load Order & World Export

#### `ContentPackSummaryMessage`

Summary metadata for an installed Content Pack (Base, Campaign, or Mod).

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Pack id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `Description` | `string` | Description. |
| 3 | `Kind` | `string` | Pack kind ("base", "campaign", or "mod"). |
| 4 | `Version` | `string` | SemVer string. |
| 5 | `MinEngineVersion` | `string?` | Optional minimum engine SemVer. |
| 6 | `ContentHash` | `string` | Computed SHA-256 content hash. |
| 7 | `Author` | `string?` | Optional author. |
| 8 | `IsBuiltIn` | `bool` | Whether this pack is built-in. |
| 9 | `IsCompiled` | `bool` | Whether this pack has compiled MessagePack data. |
| 10 | `WorldMode` | `string?` | Campaign world mode ("authored", "procedural", "hybrid") when Kind == "campaign". |
| 11 | `StartingSceneId` | `string?` | Campaign starting scene id. |
| 12 | `InitialWorldStateId` | `string?` | Campaign initial world state id. |
| 13 | `WorldgenThemeIds` | `string[]` | Worldgen theme ids supported by this campaign. |
| 14 | `RecommendedLevelMin` | `int?` | Recommended minimum level. |
| 15 | `RecommendedLevelMax` | `int?` | Recommended maximum level. |
| 16 | `AllowVaultImport` | `bool` | Whether Character Vault import is allowed. |
| 17 | `Tags` | `string[]` | Tags. |
| 18 | `DependencyIds` | `string[]` | Dependency pack ids. |
| 19 | `CompatibleWorldModes` | `string[]` | Compatible world modes when Kind == "mod" (empty means unrestricted). |
| 20 | `TargetCampaignIds` | `string[]` | Target campaign ids when Kind == "mod" (empty means universal unless restricted by dependencies). |
| 21 | `WorldgenPresets` | `WorldgenPresetMessage[]` | Worldgen presets declared by this generator/campaign pack. |

#### `WorldgenPresetMessage`

Generator pack worldgen preset summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Preset id. |
| 1 | `Name` | `string` | Preset display name. |
| 2 | `Description` | `string` | Preset description. |
| 3 | `ThemeId` | `string` | Preset default worldgen theme id. |
| 4 | `Seed` | `ulong?` | Optional preset fixed world seed. |

#### `ListContentPacksRequest`

Request to list installed Content Packs from the server Pack Registry.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `KindFilter` | `string?` | Optional kind filter ("base", "campaign", "mod", or null for all). |
| 2 | `CompatibleWithCampaignId` | `string?` | Optional campaign or generator pack id to filter compatible Mod packs. |

#### `ListContentPacksResponse`

Response listing installed Content Packs and configured storage paths.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Packs` | `ContentPackSummaryMessage[]` | Installed packs. |
| 1 | `DataDirectory` | `string` | Active data root directory. |
| 2 | `SavesDirectory` | `string` | Active saves directory. |
| 3 | `PacksDirectory` | `string` | Active user packs directory. |
| 4 | `ExportsDirectory` | `string` | Active procedural world exports directory. |

#### `ImportContentPackRequest`

Host/admin request to import a .3drpgpack archive into the server Pack Registry.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `FileName` | `string` | Source file name (must end with .3drpgpack). |
| 2 | `ArchiveBytes` | `byte[]` | Raw .3drpgpack ZIP bytes. |

#### `ImportContentPackResponse`

Response to importing a .3drpgpack archive.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether import succeeded. |
| 1 | `Pack` | `ContentPackSummaryMessage?` | Imported pack summary when successful. |
| 2 | `Code` | `string?` | Structured error code when failed. |
| 3 | `Message` | `string` | Human-readable status or error message. |
| 4 | `Warnings` | `string[]` | Any non-blocking warnings. |

#### `UninstallContentPackRequest`

Host/admin request to uninstall a user-installed Content Pack.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `PackId` | `string` | Pack id to uninstall. |
| 2 | `Force` | `bool` | Whether to proceed even when existing saves reference this pack. |

#### `UninstallContentPackResponse`

Response to uninstalling a Content Pack.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether uninstall succeeded. |
| 1 | `PackId` | `string` | Pack id. |
| 2 | `ReferencingSaveIds` | `string[]` | Save ids that reference this pack. |
| 3 | `Code` | `string?` | Structured error or warning code. |
| 4 | `Message` | `string` | Human-readable status or error message. |

#### `ValidateLoadOrderRequest`

Request to pre-validate a Campaign + ordered Mod stack before starting a lobby.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `CampaignId` | `string?` | Selected campaign id. |
| 2 | `ModPackIds` | `string[]` | Ordered mod pack ids. |

#### `ValidateLoadOrderResponse`

Response reporting stack validation results, load-order fingerprint, warnings, and errors.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Valid` | `bool` | Whether the load order is valid. |
| 1 | `Fingerprint` | `string?` | Composed load-order fingerprint. |
| 2 | `Warnings` | `string[]` | Non-blocking override/conflict warnings. |
| 3 | `Errors` | `string[]` | Blocking validation errors. |

#### `ExportProceduralWorldRequest`

Host request to export a generated procedural world as a deterministic .3drpgpack archive.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Optional active game session id to export (when both GameId and SaveId are empty, resolves the player's active session). |
| 2 | `SaveId` | `string?` | Optional saved procedural world slot id to export without resuming it. |
| 3 | `PackId` | `string?` | Optional explicit exported pack id override. |
| 4 | `PackVersion` | `string?` | Optional exported pack SemVer override (defaults to 1.0.0). |
| 5 | `FileName` | `string?` | Optional plain output filename inside the server exports directory. |
| 6 | `Overwrite` | `bool` | Whether to overwrite an existing exported archive file. |
| 7 | `InstallInPackRegistry` | `bool` | Whether to also install the exported archive into the Content Pack Registry. |

#### `ExportProceduralWorldIssue`

Structured export or validation issue.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Code` | `string` | Machine-readable issue code. |
| 1 | `Message` | `string` | Human-readable issue message. |

#### `ExportProceduralWorldResponse`

Response describing a procedural world export result, archive artifact metadata, and counts.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the archive export succeeded. |
| 1 | `Code` | `string?` | Structured failure code when unsuccessful. |
| 2 | `Message` | `string` | Human-readable status or failure message. |
| 3 | `SourceKind` | `string` | Export source kind ("active" or "save"). |
| 4 | `GameId` | `Guid` | Source active game id when available. |
| 5 | `SaveId` | `string?` | Source save slot id when exported from a save. |
| 6 | `WorldName` | `string` | Player-facing world name used in the export. |
| 7 | `PackId` | `string` | Resolved exported pack id. |
| 8 | `PackVersion` | `string` | Resolved exported pack SemVer. |
| 9 | `ArchivePath` | `string` | Absolute path to the archive written on the server. |
| 10 | `ArchiveFileName` | `string` | Archive filename. |
| 11 | `ArchiveHash` | `string` | Lowercase SHA-256 archive hash. |
| 12 | `ArchiveSizeBytes` | `long` | Archive size in bytes. |
| 13 | `ArchiveBytes` | `byte[]` | Deterministic archive bytes so clients may save a local copy. |
| 14 | `ManifestName` | `string` | Exported manifest display name. |
| 15 | `ManifestDescription` | `string` | Exported manifest description. |
| 16 | `SceneCount` | `int` | Number of exported scenes. |
| 17 | `FactionCount` | `int` | Number of exported generated factions. |
| 18 | `JurisdictionCount` | `int` | Number of exported generated jurisdictions. |
| 19 | `EconomyPolicyCount` | `int` | Number of exported generated economy policies. |
| 20 | `MerchantCount` | `int` | Number of exported generated merchants. |
| 21 | `DialogueCount` | `int` | Number of exported generated dialogue graphs. |
| 22 | `WorldNpcCount` | `int` | Number of exported world NPCs. |
| 23 | `EncounterTableCount` | `int` | Number of referenced encounter tables copied into the archive. |
| 24 | `Installed` | `bool` | Whether the exported archive was installed into the Pack Registry. |
| 25 | `InstalledPack` | `ContentPackSummaryMessage?` | Installed pack summary when installation succeeded. |
| 26 | `InstallCode` | `string?` | Structured installation failure code when installation was attempted and failed. |
| 27 | `InstallMessage` | `string` | Installation status or failure message. |
| 28 | `Warnings` | `string[]` | Non-fatal export and installation warnings. |
| 29 | `Errors` | `ExportProceduralWorldIssue[]` | Structured blocking export errors. |

### 20.4 Lobby & Session Start

#### `WorldGenerationOptionsMessage`

Optional procedural world generation slider overrides.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `WaterCoverage` | `double?` | Target ocean coverage fraction in [0.0, 0.70]. |
| 1 | `TemperatureBias` | `double?` | Global temperature shift in [-1.0, 1.0]. |
| 2 | `MoistureBias` | `double?` | Global moisture shift in [-1.0, 1.0]. |
| 3 | `Ruggedness` | `double?` | Terrain relief / mountain ruggedness in [0.0, 1.0]. |
| 4 | `RiverDensity` | `double?` | River network abundance in [0.0, 1.0]. |
| 5 | `SettlementDensity` | `double?` | Settlement abundance in [0.0, 1.0]. |
| 6 | `SiteDensity` | `double?` | Adventure site abundance in [0.0, 1.0]. |
| 7 | `RoadDensity` | `double?` | Road and trail interconnectivity in [0.0, 1.0]. |
| 8 | `MonsterAbundance` | `double?` | Hostile travel encounter abundance in [0.0, 1.0]. |
| 9 | `WildlifeAbundance` | `double?` | Wilderness wildlife abundance in [0.0, 1.0]. |
| 10 | `HazardIntensity` | `double?` | Environmental hazard severity/frequency in [0.0, 1.0]. |
| 11 | `MaxDangerTier` | `int?` | Maximum regional danger tier in [1, 20]. |
| 12 | `MultiClimateWorld` | `bool?` | Whether biomes blend across all loaded themes by climate. |
| 13 | `FactionCount` | `int?` | Optional generated faction count override (clamped 2-12). |

#### `WorldCreationSettingsMessage`

Nested lobby world and pack creation settings.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CampaignId` | `string?` | Campaign or generator pack id. |
| 1 | `ModPackIds` | `string[]?` | Ordered mod pack ids. |
| 2 | `WorldName` | `string?` | Optional player-chosen name for a procedural generated world. |
| 3 | `WorldgenThemeId` | `string?` | Optional worldgen theme id. |
| 4 | `WorldSeed` | `ulong?` | Optional procedural world seed. |
| 5 | `WorldgenPresetId` | `string?` | Optional worldgen preset id. |
| 6 | `WorldSize` | `int` | World size int value (0=Small,1=Medium,2=Large,3=ExtraLarge,4=Giant). |
| 7 | `Options` | `WorldGenerationOptionsMessage?` | Optional world generation slider overrides. |
| 8 | `StartingSiteId` | `string?` | Optional chosen generated starting-site id for procedural worlds. |

#### `LobbySettingsMessage`

Lobby settings DTO.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Name` | `string` | Lobby name. |
| 1 | `Visibility` | `int` | LobbyVisibility int value. |
| 2 | `MaxPlayers` | `int` | Max Players. |
| 3 | `MaxSpectators` | `int` | Max Spectators. |
| 4 | `Password` | `string?` | Optional password. |
| 5 | `SceneId` | `string?` | Optional scene id. |
| 6 | `MulticlassingEnabled` | `bool` | Multiclassing variant flag. |
| 7 | `MilestoneLeveling` | `bool` | Milestone leveling flag. |
| 8 | `EncumbranceVariant` | `bool` | Encumbrance variant flag. |
| 9 | `WeightlessCoins` | `bool` | Weightless coins variant flag. |
| 10 | `WorldCreation` | `WorldCreationSettingsMessage` | Nested world/pack creation settings. |
| 11 | `ResumeSaveId` | `string?` | Optional save id when this lobby is a Co-op Resume Lobby. |

#### `LobbyMemberMessage`

Lobby member DTO.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `DisplayName` | `string` | Display name. |
| 2 | `Role` | `int` | LobbyRole int value. |
| 3 | `IsReady` | `bool` | Readiness. |
| 4 | `IsHost` | `bool` | Host flag. |
| 5 | `IsOnline` | `bool` | Online flag. |
| 6 | `JoinOrder` | `int` | Join order. |
| 7 | `StagedCharacterId` | `Guid?` | Staged character id. |
| 8 | `FollowCharacterId` | `Guid?` | Spectator follow target character id. |
| 9 | `StagedCharacterName` | `string?` | Staged character display name. |
| 10 | `StagedCharacterClassId` | `string?` | Staged character class id. |
| 11 | `StagedCharacterSpeciesId` | `string?` | Staged character species id. |
| 12 | `StagedCharacterLevel` | `int?` | Staged character level. |
| 13 | `PresenceStatus` | `GamePresenceStatus` | Presence status (Online/Away/Disconnected). |

#### `LobbyStateMessage`

Full lobby state DTO.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `LobbyId` | `Guid` | Lobby id. |
| 1 | `JoinCode` | `string` | Join code. |
| 2 | `Status` | `int` | LobbyStatus int value. |
| 3 | `Settings` | `LobbySettingsMessage` | Settings. |
| 4 | `Members` | `LobbyMemberMessage[]` | Members. |
| 5 | `ActiveGameId` | `Guid?` | Active game id when the lobby is in game. |
| 6 | `RecentChat` | `LobbyChatMessageEvent[]` | Recent visible lobby chat messages. |

#### `GetLobbyStateRequest`

Request fetching the latest state of a lobby.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |

#### `CreateLobbyRequest`

Request creating a lobby.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Host player id. |
| 1 | `DisplayName` | `string` | Host display name. |
| 2 | `Settings` | `LobbySettingsMessage` | Lobby settings. |

#### `JoinLobbyRequest`

Request joining a lobby by id or code.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Joining player id. |
| 1 | `LobbyId` | `Guid?` | Optional lobby id. |
| 2 | `JoinCode` | `string?` | Optional join code. |
| 3 | `DisplayName` | `string` | Display name. |
| 4 | `Role` | `int` | LobbyRole int value. |
| 5 | `Password` | `string?` | Optional password. |

#### `ListPublicLobbiesRequest`

Request listing joinable public lobbies.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |

#### `PublicLobbySummaryMessage`

Summary of one public lobby for the browser.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `LobbyId` | `Guid` | Lobby id. |
| 1 | `JoinCode` | `string` | Join code. |
| 2 | `Name` | `string` | Lobby name. |
| 3 | `Visibility` | `int` | LobbyVisibility int value. |
| 4 | `Status` | `int` | LobbyStatus int value. |
| 5 | `PlayerCount` | `int` | Current player count. |
| 6 | `MaxPlayers` | `int` | Maximum players. |
| 7 | `SpectatorCount` | `int` | Current spectator count. |
| 8 | `MaxSpectators` | `int` | Maximum spectators. |

#### `PublicLobbyListResponse`

Response listing public lobbies sorted by name.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `Lobbies` | `PublicLobbySummaryMessage[]` | Public lobby summaries. |

#### `LeaveLobbyRequest`

Request leaving a lobby.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |

#### `UpdateLobbySettingsRequest`

Request updating lobby settings.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `Settings` | `LobbySettingsMessage` | New settings. |

#### `SetLobbyRoleRequest`

Request changing a member role.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Actor id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `TargetPlayerId` | `Guid` | Target member id. |
| 3 | `Role` | `int` | LobbyRole int value. |

#### `SetLobbyReadyRequest`

Request changing readiness.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `Ready` | `bool` | Ready state. |

#### `AssignLobbyCharacterRequest`

Request assigning/staging a character for a Player in a lobby.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Acting member id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `TargetPlayerId` | `Guid` | Target Player member id. |
| 3 | `CharacterId` | `Guid?` | Character id (or null to clear). |

#### `SetFollowTargetRequest`

Request setting spectator follow target.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Actor id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `TargetPlayerId` | `Guid` | Target spectator member id. |
| 3 | `FollowCharacterId` | `Guid?` | Follow target character id. |

#### `StartLobbyRequest`

Request starting a lobby/game.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Host player id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `ActivePartyCharacterIds` | `Guid[]?` | Active party character ids. |

#### `KickLobbyMemberRequest`

Request kicking a lobby member.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Host id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `TargetPlayerId` | `Guid` | Target member id. |

#### `TransferLobbyHostRequest`

Request transferring host role.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Current host id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `TargetPlayerId` | `Guid` | Target Player member id. |

#### `InviteToLobbyRequest`

Request inviting a player to a lobby.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Inviter player id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `InviteeId` | `Guid` | Invitee player id. |

#### `LobbyChatRequest`

Request sending a lobby chat message.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Sender player id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `Channel` | `int` | Channel int value. |
| 3 | `Text` | `string` | Message text. |

#### `LobbyStateUpdatedEvent`

Server lobby state update event/response.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Lobby` | `LobbyStateMessage` | Lobby state. |

#### `LobbyStartedEvent`

Server event indicating lobby started and transitioned to game session.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Lobby` | `LobbyStateMessage` | Lobby state. |
| 1 | `GameId` | `Guid` | Created/restored game id. |
| 2 | `SaveId` | `string` | Save slot id. |

#### `LobbyClosedEvent`

Server event indicating lobby closed.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `LobbyId` | `Guid` | Lobby id. |

#### `LobbyChatMessageEvent`

Server-stamped lobby chat event.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `MessageId` | `Guid` | Message id. |
| 1 | `LobbyId` | `Guid` | Lobby id. |
| 2 | `SenderId` | `Guid` | Sender player id. |
| 3 | `SenderName` | `string` | Sender display name. |
| 4 | `SenderRole` | `int` | Sender role int value. |
| 5 | `Channel` | `int` | Channel int value. |
| 6 | `Text` | `string` | Sanitized text. |
| 7 | `GameElapsedSeconds` | `long` | Game elapsed seconds. |
| 8 | `TimestampUtcTicks` | `long` | Server UTC timestamp ticks. |

#### `LobbyErrorEvent`

Structured lobby/friends/vault error event.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Code` | `string` | Error code. |
| 1 | `Message` | `string` | Error message. |

### 20.5 Game Session, Snapshots, Character & Level-Up

#### `GetGameSnapshotRequest`

Request the authoritative snapshot for a running game.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `ProjectionMode` | `SceneProjectionMode` | Requested server-side scene projection mode. |
| 3 | `ActiveZ` | `int?` | Optional vertical elevation layer Z to project (defaults to the controlled character's Z). |

#### `GameTrapSnapshotMessage`

Trap runtime snapshot for game clients.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `TrapId` | `string` | Trap id. |
| 1 | `Name` | `string` | Trap name. |
| 2 | `Detected` | `bool` | Whether the trap has been detected. |
| 3 | `Disarmed` | `bool` | Whether the trap has been disarmed. |
| 4 | `Triggered` | `bool` | Whether the trap has been triggered. |
| 5 | `DisarmDC` | `int` | Disarm DC. |
| 6 | `DisarmSkill` | `string` | Disarm skill expression. |
| 7 | `X` | `int` | Grid x coordinate (-1 when unplaced). |
| 8 | `Y` | `int` | Grid y coordinate (-1 when unplaced). |
| 9 | `Z` | `int` | Vertical elevation layer Z. |

#### `GameDoorSnapshotMessage`

Door runtime snapshot for game clients.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `DoorId` | `string` | Door id. |
| 1 | `X` | `int` | Grid x coordinate. |
| 2 | `Y` | `int` | Grid y coordinate. |
| 3 | `Secret` | `bool` | Whether the door is secret. |
| 4 | `Locked` | `bool` | Whether the door starts locked. |
| 5 | `Unlocked` | `bool` | Whether the door is currently unlocked. |
| 6 | `Open` | `bool` | Whether the door is currently open. |
| 7 | `Discovered` | `bool` | Whether a secret door has been discovered. |
| 8 | `UnlockDC` | `int` | Unlock DC when defined. |
| 9 | `Z` | `int` | 3D vertical level Z (0 = ground, positive = up, negative = down). |

#### `GamePartyMemberSnapshotMessage`

Active party member snapshot for TUI/game clients.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CharacterId` | `Guid` | Character id. |
| 1 | `OwnerId` | `Guid` | Owning player id. |
| 2 | `Name` | `string` | Character name. |
| 3 | `ClassId` | `string` | Class id. |
| 4 | `Level` | `int` | Character level. |
| 5 | `CurrentHp` | `int` | Current hit points. |
| 6 | `MaxHp` | `int` | Maximum hit points. |
| 7 | `ArmorClass` | `int` | Armor class. |
| 8 | `X` | `int` | Grid x coordinate. |
| 9 | `Y` | `int` | Grid y coordinate. |
| 10 | `Z` | `int` | Vertical elevation layer Z. |
| 11 | `IsDead` | `bool` | Whether this party member is dead. |
| 12 | `HitDiceRemaining` | `int` | Remaining unspent Hit Dice for this character. |
| 13 | `HitDiceTotal` | `int` | Total Hit Dice for this character. |
| 14 | `ExperiencePoints` | `int` | Current experience points. |
| 15 | `NextLevelXp` | `int` | XP required for the next level. |
| 16 | `PendingLevelUps` | `int` | Number of pending level-ups available. |
| 17 | `ActiveEffects` | `GameActiveEffectMessage[]` | Active condition/effect entries. |
| 18 | `Exhaustion` | `int` | Exhaustion level (0-6). |
| 19 | `ConcentrationSpellId` | `string?` | Concentration spell content id when concentrating. |
| 20 | `ConcentrationSpellName` | `string?` | Concentration spell display name when concentrating. |
| 21 | `TemporaryHp` | `int` | Temporary hit points. |
| 22 | `IsStable` | `bool` | Whether this member is Stable at 0 HP. |
| 23 | `DeathSaveSuccesses` | `int` | Death save successes. |
| 24 | `DeathSaveFailures` | `int` | Death save failures. |
| 25 | `IsHidden` | `bool` | Whether this party member is Hidden. |
| 26 | `HiddenCheckTotal` | `int?` | Hidden Stealth check total when visible to its owning player. |

#### `GameSnapshotResponse`

Authoritative game snapshot for the TUI game screen.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `GameId` | `Guid` | Game id. |
| 1 | `SceneId` | `string?` | Scene id. |
| 2 | `SceneName` | `string` | Scene display name. |
| 3 | `SceneDescription` | `string` | Scene description. |
| 4 | `Width` | `int` | Scene width. |
| 5 | `Height` | `int` | Scene height. |
| 6 | `TerrainRows` | `string[]` | Terrain rows. |
| 7 | `ActiveParty` | `GamePartyMemberSnapshotMessage[]` | Active party snapshots. |
| 8 | `ElapsedSeconds` | `long` | Elapsed clock seconds. |
| 9 | `InCombat` | `bool` | Whether combat is active. |
| 10 | `Doors` | `GameDoorSnapshotMessage[]` | Scene doors visible to the party. |
| 11 | `Traps` | `GameTrapSnapshotMessage[]` | Scene trap states. |
| 12 | `Combat` | `GameCombatSnapshotMessage?` | Active combat snapshot when in combat. |
| 13 | `RecentLog` | `string[]` | Recent shared session event log lines. |
| 14 | `Loot` | `GameLootDropMessage[]` | Unclaimed loot drops in the current scene. |
| 15 | `Exits` | `SceneExitSnapshotMessage[]` | Visible exits leading to other scenes. |
| 16 | `Npcs` | `SceneNpcSnapshotMessage[]` | NPCs present in the current scene. |
| 17 | `Merchants` | `SceneMerchantSnapshotMessage[]` | Merchants present in the current scene. |
| 18 | `ProjectionMode` | `SceneProjectionMode` | Server-side projection mode used to build this snapshot. |
| 19 | `ActiveZ` | `int` | Active vertical elevation layer Z. |
| 20 | `ElevationFeet` | `int` | Canonical floor elevation in feet for ActiveZ. |
| 21 | `CeilingHeightFeet` | `int` | Clear ceiling height in feet for ActiveZ. |
| 22 | `VerticalConnectors` | `SceneVerticalConnectorSnapshotMessage[]` | Vertical connectors visible on the active layer (or all layers in Full3D). |
| 23 | `DepthHints` | `SceneDepthHintSnapshotMessage[]` | Drop-off depth hints for void cells looking down onto a lower floor. |
| 24 | `Layers` | `SceneLayerSnapshotMessage[]` | Full 3D elevation layers (populated when ProjectionMode is Full3D). |
| 25 | `ViewMode` | `GameViewMode` | Current view mode (Overland or LocalScene). |
| 26 | `OverlandPosition` | `OverlandCoordinateMessage?` | Current overland position when the session is procedural. |
| 27 | `PendingTravel` | `PendingTravelMessage?` | Pending interrupted overland travel summary, if any. |
| 28 | `PendingSharedTimeAction` | `GamePendingSharedTimeActionMessage?` | Pending shared-time action vote, if any. |
| 29 | `TerrainCodes` | `string[]` | Active-slice terrain movement codes per row ('.' normal, '~' difficult, '#' blocked). |
| 30 | `Rest` | `GameRestStatusMessage?` | Server-authoritative rest state and Long Rest cooldown metadata. |
| 31 | `PartyDefeated` | `bool` | Whether all active-party members are dead (party defeated). |
| 32 | `PartyAllIncapacitated` | `bool` | Whether no active-party member can act (all dead or at 0 HP). |
| 33 | `TrackedQuest` | `GameTrackedQuestMessage?` | Server-computed tracked quest guidance summary, if any. |
| 34 | `SessionParticipants` | `GameSessionParticipantMessage[]` | Session participants with roles and presence status. |
| 35 | `IsTutorialCampaign` | `bool` | Whether the active campaign is tagged as a tutorial. |
| 36 | `Lights` | `GameSceneLightMessage[]` | Visible light sources on the active elevation slice (static scene features). |
| 37 | `LayerCount` | `int` | Total elevation layer count for the active local scene (0 when not in a local scene). |
| 38 | `LowestZ` | `int` | Lowest elevation layer Z in the active local scene. |
| 39 | `HighestZ` | `int` | Highest elevation layer Z in the active local scene. |
| 40 | `CurrentLightLevel` | `string?` | Light level ("Bright", "Dim", or "Darkness") at the observing character's cell when known. |
| 41 | `ActiveServices` | `GameActiveServiceMessage[]` | Active purchased services (hirelings, temporary benefits) currently in effect. |
| 42 | `RuleVariants` | `GameRuleVariantsMessage` | Active session rule/world variants. |

#### `GameRuleVariantsMessage`

Session-level alternate rule/world variants active for all players.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `MulticlassingEnabled` | `bool` | Whether multiclassing is enabled. |
| 1 | `MilestoneLeveling` | `bool` | Whether milestone leveling is enabled. |
| 2 | `EncumbranceVariant` | `bool` | Whether the encumbrance variant is enabled. |
| 3 | `WeightlessCoins` | `bool` | Whether coins are weightless. |

#### `GameActiveServiceMessage`

One active purchased service status entry embedded in a game snapshot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ServiceId` | `string` | Service id. |
| 1 | `Name` | `string` | Service display name. |
| 2 | `Description` | `string` | Service description. |
| 3 | `ExpiresAtSeconds` | `long` | Game-clock second when the service expires. |
| 4 | `RemainingSeconds` | `long` | Remaining duration in seconds. |

#### `GameTrackedQuestMessage`

Compact tracked-quest guidance summary embedded in game snapshots.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `QuestId` | `string` | Quest id. |
| 1 | `Name` | `string` | Quest title. |
| 2 | `StageName` | `string` | Current stage name. |
| 3 | `Status` | `string` | Current quest status. |
| 4 | `ObjectiveText` | `string` | First incomplete required objective text with progress, when present. |
| 5 | `Location` | `QuestLocationMessage?` | Resolved primary location, when available. |

#### `GameRestStatusMessage`

Snapshot projection of rest progress, Long Rest cooldown, and interruption metadata.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ActiveRestKind` | `string?` | Active rest kind ('ShortRest' or 'LongRest') when a rest is in progress. |
| 1 | `ActiveRestStartedSeconds` | `long` | Clock time when the active rest began. |
| 2 | `ActiveRestInterruptions` | `int` | Number of interruptions recorded on an active Long Rest. |
| 3 | `ActiveRestShortRestBenefitsApplied` | `bool` | Whether an interrupted Long Rest already granted Short Rest benefits. |
| 4 | `LastLongRestCompletedSeconds` | `long?` | Clock time when the last Long Rest completed. |
| 5 | `NextLongRestAvailableSeconds` | `long?` | Clock time when the next Long Rest becomes available. |
| 6 | `LongRestCooldownSeconds` | `long` | SRD wait time between Long Rests in seconds. |

#### `SceneLayerSnapshotMessage`

One elevation layer snapshot for `Full3D` clients.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Z` | `int` | Vertical elevation layer Z. |
| 1 | `ElevationFeet` | `int` | Canonical floor elevation in feet. |
| 2 | `CeilingHeightFeet` | `int` | Clear ceiling height in feet. |
| 3 | `TerrainRows` | `string[]` | 2D terrain rows for this layer. |

#### `SceneVerticalConnectorSnapshotMessage`

Vertical connector snapshot linking two elevation layers.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ConnectorId` | `string` | Connector id. |
| 1 | `Kind` | `string` | Connector kind (Stairs, Ramp, Ladder, Ledge, Pit, Chute). |
| 2 | `FromX` | `int` | Source grid X. |
| 3 | `FromY` | `int` | Source grid Y. |
| 4 | `FromZ` | `int` | Source layer Z. |
| 5 | `ToX` | `int` | Destination grid X. |
| 6 | `ToY` | `int` | Destination grid Y. |
| 7 | `ToZ` | `int` | Destination layer Z. |
| 8 | `Bidirectional` | `bool` | Whether bidirectional. |
| 9 | `ClimbDC` | `int?` | Optional Athletics climb DC. |
| 10 | `Glyph` | `string` | Canonical ASCII/2D glyph for this connector on the active slice. |

#### `SceneDepthHintSnapshotMessage`

Drop-off depth hint for an open/void cell looking down onto a lower floor.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `X` | `int` | Grid X. |
| 1 | `Y` | `int` | Grid Y. |
| 2 | `BelowZ` | `int` | Lower layer Z. |
| 3 | `DropFeet` | `int` | Vertical drop in feet. |
| 4 | `BelowGlyph` | `string` | Terrain symbol of the lower surface. |

#### `GameSceneLightMessage`

One visible light source on the active elevation slice.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `X` | `int` | Grid x coordinate. |
| 1 | `Y` | `int` | Grid y coordinate. |
| 2 | `Z` | `int` | Vertical elevation layer Z. |
| 3 | `LightSourceId` | `string` | Light source content id. |
| 4 | `Name` | `string` | Light source display name. |
| 5 | `IsLit` | `bool` | Whether the light source is currently lit. |
| 6 | `BrightRadiusFeet` | `int` | Bright light radius in feet. |
| 7 | `DimRadiusFeet` | `int` | Dim light radius in feet beyond the bright radius. |

#### `GameLootDropMessage`

One unclaimed loot drop in the current scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `LootId` | `Guid` | Loot drop id. |
| 1 | `Label` | `string` | Display label for the loot drop. |
| 2 | `ItemId` | `string?` | Optional item content id. |
| 3 | `Quantity` | `int` | Item quantity (0 when coins only). |
| 4 | `CurrencyCopper` | `int` | Coins in copper pieces. |
| 5 | `X` | `int` | Grid x coordinate. |
| 6 | `Y` | `int` | Grid y coordinate. |
| 7 | `Z` | `int` | 3D vertical level Z (0 = ground, positive = up, negative = down). |

#### `GameCombatantSnapshotMessage`

Combatant snapshot for the TUI combat view.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `Guid` | Combatant id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `Team` | `string` | Team name. |
| 3 | `IsPlayerCharacter` | `bool` | Whether this is a player character. |
| 4 | `MonsterId` | `string?` | Monster id when applicable. |
| 5 | `Hp` | `int` | Current hit points. |
| 6 | `MaxHp` | `int` | Maximum hit points. |
| 7 | `ArmorClass` | `int` | Armor class. |
| 8 | `Initiative` | `int` | Initiative total. |
| 9 | `X` | `int` | Grid x coordinate. |
| 10 | `Y` | `int` | Grid y coordinate. |
| 11 | `Z` | `int` | Vertical elevation layer Z. |
| 12 | `IsCurrentTurn` | `bool` | Whether it is this combatant's turn. |
| 13 | `Actions` | `int` | Remaining actions. |
| 14 | `BonusActions` | `int` | Remaining bonus actions. |
| 15 | `Reactions` | `int` | Remaining reactions. |
| 16 | `MovementFeet` | `int` | Remaining movement in feet. |
| 17 | `IsDead` | `bool` | Whether the combatant is dead. |
| 18 | `IsDodging` | `bool` | Whether the combatant is dodging. |
| 19 | `ActiveEffects` | `GameActiveEffectMessage[]` | Active condition/effect entries. |
| 20 | `Exhaustion` | `int` | Exhaustion level (0-6). |
| 21 | `ConcentrationSpellId` | `string?` | Concentration spell content id when concentrating. |
| 22 | `ConcentrationSpellName` | `string?` | Concentration spell display name when concentrating. |
| 23 | `TemporaryHp` | `int` | Temporary hit points. |
| 24 | `IsStable` | `bool` | Whether the combatant is Stable at 0 HP. |
| 25 | `IsDisengaged` | `bool` | Whether the combatant is Disengaged. |
| 26 | `HasHelpAdvantage` | `bool` | Whether the combatant has Help advantage on their next attack. |
| 27 | `DeathSaveSuccesses` | `int` | Death save successes. |
| 28 | `DeathSaveFailures` | `int` | Death save failures. |
| 29 | `AttackRangeFeet` | `int` | Best available weapon/monster attack range in feet. |
| 30 | `ReadiedAction` | `GameReadiedActionMessage?` | Combatant's readied action summary, if any. |
| 31 | `IsHidden` | `bool` | Whether this combatant is Hidden. |
| 32 | `HiddenCheckTotal` | `int?` | Hidden Stealth check total when visible to its owning player. |

#### `GameReadiedActionMessage`

Presentation summary of a combatant's readied action.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `TriggerKind` | `int` | Trigger kind int value. |
| 1 | `TriggerSummary` | `string` | Player-facing trigger summary. |
| 2 | `PayloadKind` | `int` | Payload action kind int value. |
| 3 | `PayloadSummary` | `string` | Player-facing payload summary. |
| 4 | `SpellId` | `string?` | Optional spell id for readied spells. |

#### `GamePendingReactionMessage`

Presentation summary of the active pending reaction window.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PendingReactionId` | `Guid` | Pending reaction window id. |
| 1 | `Kind` | `int` | Pending reaction kind int value. |
| 2 | `Summary` | `string` | Player-facing trigger summary. |
| 3 | `TriggerSubjectId` | `Guid` | Trigger subject combatant id. |
| 4 | `TriggerSubjectName` | `string` | Trigger subject display name. |
| 5 | `ReactorId` | `Guid` | Current reactor combatant id. |
| 6 | `ReactorName` | `string` | Current reactor display name. |
| 7 | `ReadiedPayloadSummary` | `string?` | Readied payload summary when Kind is ReadiedAction. |

#### `GameCombatSnapshotMessage`

Combat state snapshot for the TUI combat view.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CombatId` | `Guid` | Combat id. |
| 1 | `Round` | `int` | Round number. |
| 2 | `Phase` | `int` | Combat phase int value. |
| 3 | `CurrentActorId` | `Guid?` | Current actor id. |
| 4 | `Combatants` | `GameCombatantSnapshotMessage[]` | Combatants ordered by initiative. |
| 5 | `AvailableBonusActions` | `string[]` | Bonus actions available to the current player actor. |
| 6 | `PendingReaction` | `GamePendingReactionMessage?` | Active pending reaction window, if any. |

#### `GetCharacterDetailRequest`

Request detailed sheet and inventory for a character.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id; defaults to the controlled character. |

#### `GameFeatureSummaryMessage`

Feature summary for character sheet.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Feature id. |
| 1 | `Name` | `string` | Feature name. |
| 2 | `Description` | `string` | Feature description. |
| 3 | `RemainingUses` | `int?` | Remaining uses when tracked. |
| 4 | `MaxUses` | `int?` | Maximum uses when tracked. |

#### `GameInventoryEntryMessage`

Inventory entry summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `EntryId` | `string` | Entry id. |
| 1 | `ItemId` | `string` | Item content id. |
| 2 | `Name` | `string` | Item name. |
| 3 | `Quantity` | `int` | Quantity. |
| 4 | `Weight` | `double` | Total weight. |
| 5 | `Description` | `string` | Description. |
| 6 | `EquippedSlot` | `int?` | Equipped slot int value when equipped. |
| 7 | `Attuned` | `bool` | Whether the item is attuned. |
| 8 | `Charges` | `int` | Remaining charges. |
| 9 | `IsContainer` | `bool` | Whether this item is a container. |
| 10 | `Contents` | `GameInventoryEntryMessage[]` | Nested container contents. |
| 11 | `AllowedSlots` | `int[]` | Allowed equipment slot int values. |
| 12 | `IsUsable` | `bool` | Whether this item can be actively used via Use Item ([U]). |
| 13 | `TargetsEnemy` | `bool` | Whether using this item targets an enemy combatant. |
| 14 | `RequiresAttunement` | `bool` | Whether this item requires attunement. |
| 15 | `AttunementPrerequisite` | `string?` | Formatted attunement prerequisite when required. |
| 16 | `IsCursed` | `bool` | Whether this item is cursed. |
| 17 | `Detail` | `GameItemDetailMessage?` | Server-derived canonical item detail for inspection and comparison. |
| 18 | `AttunementPrerequisitesMet` | `bool` | Whether the viewing character meets this item's attunement prerequisites. |

#### `GameItemDetailMessage`

Server-derived canonical item detail for inspection, sorting, and comparison.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Type` | `string` | Item type name (e.g. Weapon, Armor, Potion). |
| 1 | `Category` | `string` | Item category label (weapon category, armor type, etc.). |
| 2 | `Rarity` | `string` | Rarity name. |
| 3 | `ValueCopper` | `int` | Value in copper pieces. |
| 4 | `Weight` | `int` | Unit weight in pounds. |
| 5 | `Size` | `string` | Effective item size name. |
| 6 | `AllowedSlots` | `int[]` | Allowed equipment slot int values. |
| 7 | `Damage` | `string?` | Weapon damage dice expression. |
| 8 | `DamageType` | `string?` | Weapon damage type name. |
| 9 | `VersatileDamage` | `string?` | Versatile weapon damage dice expression. |
| 10 | `WeaponProperties` | `string[]` | Weapon property names. |
| 11 | `MasteryProperty` | `string?` | Weapon mastery property name. |
| 12 | `RangeNormalFeet` | `int?` | Normal weapon range in feet. |
| 13 | `RangeLongFeet` | `int?` | Long weapon range in feet. |
| 14 | `AmmunitionType` | `string?` | Ammunition type keyword. |
| 15 | `ArmorType` | `string?` | Armor type name. |
| 16 | `BaseArmorClass` | `int?` | Base armor class. |
| 17 | `ArmorClassBonus` | `int?` | Flat armor class bonus (for shields and similar items). |
| 18 | `StrengthRequirement` | `int?` | Strength requirement. |
| 19 | `StealthDisadvantage` | `bool` | Whether the item imposes stealth disadvantage. |
| 20 | `Effects` | `string[]` | Active item effect tags. |
| 21 | `RequiresAttunement` | `bool` | Whether the item requires attunement. |
| 22 | `AttunementPrerequisite` | `string?` | Formatted attunement prerequisite. |
| 23 | `MaxCharges` | `int?` | Maximum charges. |
| 24 | `Recharge` | `string?` | Charge recharge description. |
| 25 | `ToolCategory` | `string?` | Tool category name. |
| 26 | `IsContainer` | `bool` | Whether the item is a container. |
| 27 | `ContainerCapacityWeightLb` | `double?` | Container weight capacity in pounds. |
| 28 | `ContainerUsedWeightLb` | `double` | Current container contents weight in pounds. |
| 29 | `ContainerCapacityCount` | `int?` | Container count capacity. |
| 30 | `ContainerUsedCount` | `int` | Current container contents count. |
| 31 | `ContainerAllowedItemType` | `string?` | Allowed item type for containers. |
| 32 | `ContainerMaxItemSize` | `string?` | Maximum item size name for containers. |
| 33 | `ContainerExtradimensional` | `bool` | Whether the container is extradimensional. |
| 34 | `ContainerWeightlessContents` | `bool` | Whether container contents are weightless. |
| 35 | `SpellId` | `string?` | Magic spell id associated with the item. |
| 36 | `ChargesPerCast` | `int?` | Charges per spell cast. |
| 37 | `SpellCastLevel` | `int?` | Spell cast level. |
| 38 | `Unsupported` | `bool` | Whether the item is marked unsupported by content metadata. |
| 39 | `UnsupportedReason` | `string?` | Unsupported reason when provided. |
| 40 | `Description` | `string` | Item description text. |
| 41 | `ToolAbility` | `string?` | Ability used for tool checks. |
| 42 | `ToolUse` | `string?` | SRD tool-use description. |
| 43 | `ToolProficiencyId` | `string?` | Tool proficiency id granted or required by the tool. |

#### `GameEquippedItemMessage`

Equipped item summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Slot` | `int` | Equipment slot int value. |
| 1 | `EntryId` | `string` | Entry id. |
| 2 | `ItemId` | `string` | Item content id. |
| 3 | `Name` | `string` | Item name. |
| 4 | `Detail` | `GameItemDetailMessage?` | Server-derived canonical item detail for comparison. |

#### `GameCharacterDetailResponse`

Detailed character sheet, equipment, currency, and inventory.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CharacterId` | `Guid` | Character id. |
| 1 | `Name` | `string` | Name. |
| 2 | `ClassId` | `string` | Class id. |
| 3 | `ClassName` | `string` | Class name. |
| 4 | `SpeciesId` | `string` | Species id. |
| 5 | `SpeciesName` | `string` | Species name. |
| 6 | `LineageId` | `string?` | Optional lineage id. |
| 7 | `BackgroundId` | `string` | Background id. |
| 8 | `BackgroundName` | `string` | Background name. |
| 9 | `Level` | `int` | Level. |
| 10 | `CurrentHp` | `int` | Current hit points. |
| 11 | `MaxHp` | `int` | Maximum hit points. |
| 12 | `TemporaryHp` | `int` | Temporary hit points. |
| 13 | `ArmorClass` | `int` | Armor class. |
| 14 | `Initiative` | `int` | Initiative modifier. |
| 15 | `Speed` | `int` | Speed in feet. |
| 16 | `ProficiencyBonus` | `int` | Proficiency bonus. |
| 17 | `HitDie` | `int` | Hit die size. |
| 18 | `AbilityScores` | `Dictionary<string, int>` | Ability scores by name. |
| 19 | `SavingThrows` | `string[]` | Proficient saving throws. |
| 20 | `Skills` | `string[]` | Proficient skills. |
| 21 | `Features` | `GameFeatureSummaryMessage[]` | Unlocked features. |
| 22 | `Cantrips` | `string[]` | Known cantrips. |
| 23 | `PreparedSpells` | `string[]` | Prepared spells. |
| 24 | `Spellbook` | `string[]` | Spellbook spells. |
| 25 | `Inventory` | `GameInventoryEntryMessage[]` | Inventory entries. |
| 26 | `Equipped` | `GameEquippedItemMessage[]` | Equipped items. |
| 27 | `Currency` | `Dictionary<string, int>` | Currency totals by denomination. |
| 28 | `TotalWeight` | `double` | Total carried weight. |
| 29 | `CarryCapacity` | `double` | Carrying capacity in pounds. |
| 30 | `Languages` | `string[]` | Known language names. |
| 31 | `WeaponMasteries` | `string[]` | Mastered weapon labels (with mastery property). |
| 32 | `ExpertiseSkills` | `string[]` | Skill ids with Expertise. |
| 33 | `Alignment` | `string?` | Character alignment display name. |
| 34 | `PassivePerception` | `int` | Passive Perception score. |
| 35 | `SpellSaveDC` | `int?` | Spell save DC when character is a caster. |
| 36 | `SpellAttackBonus` | `int?` | Spell attack bonus when character is a caster. |
| 37 | `ToolProficiencies` | `string[]` | Tool proficiency names. |
| 38 | `WeaponProficiencies` | `string[]` | Weapon proficiency entries. |
| 39 | `ArmorTraining` | `string[]` | Armor training entries. |
| 40 | `Feats` | `string[]` | Feat names (Origin feat, Fighting Style, ASI feats). |
| 41 | `Traits` | `string[]` | Species and lineage trait names. |
| 42 | `WeaponAttacks` | `string[]` | Formatted weapon attack and damage lines. |
| 43 | `ExtraSheetRows` | `Dictionary<string, string>` | Generic data-driven key/value rows for content/mod attributes. |
| 44 | `SpellSlots` | `Dictionary<int, int>` | Remaining spell slots keyed by spell level. |
| 45 | `CastableSpells` | `GameSpellOptionMessage[]` | Castable spells (cantrips and prepared spells) with metadata. |
| 46 | `KnownSpells` | `GameSpellOptionMessage[]` | All known/spellbook spells with readied/prepared status and full descriptions. |
| 47 | `MaxSpellSlots` | `Dictionary<int, int>` | Maximum spell slots by spell level. |
| 48 | `ExperiencePoints` | `int` | Current experience points. |
| 49 | `NextLevelXp` | `int` | XP required for the next level. |
| 50 | `PendingLevelUps` | `int` | Number of pending level-ups available. |
| 51 | `Exhaustion` | `int` | Exhaustion level (0-6). |
| 52 | `IsDead` | `bool` | Whether the character is dead. |
| 53 | `ConcentrationSpellId` | `string?` | Concentration spell content id when concentrating. |
| 54 | `ConcentrationSpellName` | `string?` | Concentration spell display name when concentrating. |
| 55 | `ActiveEffects` | `GameActiveEffectMessage[]` | Active condition/effect entries. |
| 56 | `CanPrepareSpells` | `bool` | Whether the character currently has an open post-Long-Rest prepared-spell window. |
| 57 | `PreparedSpellLimit` | `int` | Maximum prepared spells for the character's spellcasting class. |
| 58 | `PrepareSpellCandidates` | `GameSpellOptionMessage[]` | Legal prepared-spell candidates with current prepared status. |
| 59 | `AttunedCount` | `int` | Number of currently attuned items. |
| 60 | `MaxAttuned` | `int` | Maximum attuned items. |
| 61 | `ConcentrationDurationText` | `string?` | Formatted concentration duration text when concentrating. |
| 62 | `WeaponMasteryReplaceOptions` | `GameWeaponMasteryOptionMessage[]` | Valid currently mastered weapon options for a Long Rest Weapon Mastery swap. |
| 63 | `WeaponMasteryLearnOptions` | `GameWeaponMasteryOptionMessage[]` | Valid proficient weapons with a Mastery property available to learn. |
| 64 | `InCombat` | `bool` | Whether the session is currently in active combat. |
| 65 | `IsStable` | `bool` | Whether this character is Stable at 0 HP. |
| 66 | `DeathSaveSuccesses` | `int` | Death save successes. |
| 67 | `DeathSaveFailures` | `int` | Death save failures. |
| 68 | `OptionActions` | `GameOptionActionMessage[]` | Structured active/triggered option actions with usage metadata. |
| 69 | `ShortRestSwapGroups` | `GameRestSwapGroupMessage[]` | Rest-swap groups available on a Short Rest. |
| 70 | `LongRestSwapGroups` | `GameRestSwapGroupMessage[]` | Rest-swap groups available on a Long Rest. |
| 71 | `ClassFeatures` | `GameClassFeatureMessage[]` | Activatable class/subclass feature actions with usage metadata. |

#### `GameClassFeatureMessage`

Player-facing summary of an activatable class or subclass feature.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Feature id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `Description` | `string` | Feature description. |
| 3 | `Activation` | `string` | Activation token (action, bonus-action, reaction, free, on-hit). |
| 4 | `Recharge` | `string?` | Recharge token when applicable. |
| 5 | `ResourceKey` | `string?` | Tracked resource key when applicable. |
| 6 | `RemainingUses` | `int?` | Remaining uses when tracked. |
| 7 | `MaxUses` | `int?` | Maximum uses when tracked. |
| 8 | `OptionIds` | `string[]` | Selectable option/mode ids. |
| 9 | `RequiresTarget` | `bool` | Whether activation expects a target. |
| 10 | `CombatOnly` | `bool` | Whether activation is only valid in combat. |

#### `GameOptionActionMessage`

Player-facing summary of an active/triggered chosen option.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Option id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `Description` | `string` | Description. |
| 3 | `Kind` | `string` | Mechanic kind. |
| 4 | `Activation` | `string?` | Activation token. |
| 5 | `Trigger` | `string?` | Trigger token. |
| 6 | `Resource` | `string?` | Resource id. |
| 7 | `Cost` | `int?` | Resource cost. |
| 8 | `PerTurn` | `int?` | Per-turn limit. |
| 9 | `Recharge` | `string?` | Recharge token. |
| 10 | `RemainingUses` | `int?` | Remaining owned uses when tracked. |
| 11 | `MaxUses` | `int?` | Maximum owned uses when tracked. |
| 12 | `SelectedValues` | `string[]` | Selected option/sub-choice values. |

#### `GameRestSwapOptionMessage`

One selectable option in a rest-swap group.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Option id. |
| 1 | `Name` | `string` | Option display name. |
| 2 | `Description` | `string` | Option description. |

#### `GameRestSwapGroupMessage`

One rest-swappable choice group with current selection and options.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Key` | `string` | Canonical group/sub-choice key. |
| 1 | `Title` | `string` | Title. |
| 2 | `Prompt` | `string` | Prompt. |
| 3 | `MinPicks` | `int` | Minimum picks. |
| 4 | `MaxPicks` | `int` | Maximum picks. |
| 5 | `CurrentOptionIds` | `string[]` | Current selection ids. |
| 6 | `Options` | `GameRestSwapOptionMessage[]` | Available options. |

#### `GameWeaponMasteryOptionMessage`

Option summary for a Weapon Mastery swap picker.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ItemId` | `string` | Weapon content id. |
| 1 | `Name` | `string` | Weapon display name. |
| 2 | `MasteryProperty` | `string` | Mastery property display label. |

#### `GameSpellOptionMessage`

Summary of one spell for UI spell pickers and spellbooks.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SpellId` | `string` | Spell content id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `Level` | `int` | Spell level (0 = cantrip). |
| 3 | `CastingTime` | `string` | Casting time summary. |
| 4 | `TargetsSelfOrAlly` | `bool` | Whether the spell targets self or heals an ally. |
| 5 | `School` | `string` | Spell school display name. |
| 6 | `Range` | `string` | Spell range summary. |
| 7 | `Duration` | `string` | Spell duration summary. |
| 8 | `Components` | `string` | Spell components summary (e.g. V, S, M). |
| 9 | `Description` | `string` | Full spell description. |
| 10 | `IsPrepared` | `bool` | Whether this spell is currently prepared/readied (always true for cantrips). |
| 11 | `Concentration` | `bool` | Whether this spell requires Concentration. |
| 12 | `Ritual` | `bool` | Whether this spell can be cast as a Ritual. |
| 13 | `Unsupported` | `bool` | Whether the spell is marked unsupported by content metadata. |
| 14 | `UnsupportedReason` | `string?` | Reason the spell is unsupported. |
| 15 | `RangeKind` | `string` | Spell range kind (Self, Touch, Feet, Miles, Sight, Unlimited, Special). |
| 16 | `RangeFeet` | `int?` | Maximum combat range in feet when numerically bounded (Self=0). |
| 17 | `TargetingKind` | `string` | Spell targeting kind (Self, SingleCreature, MultipleCreatures, Area, Touch, Object, Location). |
| 18 | `AreaShape` | `string?` | Area shape when the spell targets an area. |
| 19 | `AreaSizeFeet` | `int?` | Area size in feet when the spell targets an area. |
| 20 | `MaxTargets` | `int?` | Maximum number of targets for multi-target spells, when capped. |

#### `EquipInventoryItemRequest`

Request equipping an inventory item.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `EntryId` | `string` | Entry id. |
| 4 | `Slot` | `int?` | Optional equipment slot int value. |

#### `UnequipInventoryItemRequest`

Request unequipping an inventory item.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `EntryId` | `string` | Entry id. |
| 4 | `Slot` | `int?` | Optional equipment slot int value. |

#### `InsertIntoContainerRequest`

Request moving an inventory item into a container.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `ContainerEntryId` | `string` | Container entry id. |
| 4 | `ItemEntryId` | `string` | Item entry id. |
| 5 | `Quantity` | `int` | Quantity to move. |

#### `ExtractFromContainerRequest`

Request moving an item out of a container to the top-level inventory.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `ContainerEntryId` | `string` | Container entry id. |
| 4 | `ContainedEntryId` | `string` | Contained entry id. |
| 5 | `Quantity` | `int` | Quantity to extract. |

#### `GameInventoryActionResponse`

Result of equip/unequip plus refreshed character detail.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the action succeeded. |
| 1 | `Message` | `string` | Result message. |
| 2 | `Detail` | `GameCharacterDetailResponse` | Refreshed character detail. |

#### `GameActionResponse`

Result of an exploration/game action plus refreshed snapshot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the action succeeded. |
| 1 | `Message` | `string` | Human-readable result message. |
| 2 | `Snapshot` | `GameSnapshotResponse` | Refreshed snapshot. |

#### `GameActiveEffectMessage`

Presentation-ready active condition or effect entry for snapshots and character detail.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Effect identifier. |
| 1 | `Name` | `string` | Display name. |
| 2 | `ConditionId` | `string?` | Optional condition content id. |
| 3 | `Description` | `string` | Condition/effect description. |
| 4 | `DurationType` | `int` | Duration type int value (Domain.DurationType). |
| 5 | `DurationValue` | `int` | Duration value. |
| 6 | `DurationBoundary` | `int` | Duration boundary int value (Domain.DurationBoundary). |
| 7 | `DurationText` | `string` | Formatted duration text. |
| 8 | `RequiresConcentration` | `bool` | Whether the effect requires concentration. |
| 9 | `SourceName` | `string?` | Public source display name when available. |

#### `PrepareSpellsRequest`

Request replacing prepared spells using a post-Long-Rest preparation window.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `PreparedSpellIds` | `string[]` | New prepared spell ids. |

#### `AttuneInventoryItemRequest`

Request attuning to an inventory item through a focused Short Rest.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `EntryId` | `string` | Inventory entry id. |

#### `EndAttunementInventoryItemRequest`

Request ending attunement to an inventory item through a focused Short Rest.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `EntryId` | `string` | Inventory entry id. |

#### `DropInventoryItemRequest`

Request dropping an inventory item onto the current local scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `CharacterId` | `Guid?` | Optional character id. |
| 3 | `EntryId` | `string` | Inventory entry id. |
| 4 | `Quantity` | `int` | Quantity to drop. |

#### `GameCharacterManagementResponse`

Result of a post-creation management action plus refreshed detail and snapshot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the action succeeded. |
| 1 | `Message` | `string` | Result message. |
| 2 | `Detail` | `GameCharacterDetailResponse` | Refreshed character detail. |
| 3 | `Snapshot` | `GameSnapshotResponse` | Refreshed snapshot. |

#### `GamePendingSharedTimeVoterMessage`

Per-voter state in a pending shared-time action vote.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Voter player id. |
| 1 | `DisplayName` | `string` | Voter display name. |
| 2 | `Status` | `int` | Vote status (0 = pending, 1 = approve, 2 = reject). |
| 3 | `HitDiceToSpend` | `int` | Requested Hit Dice to spend for this voter's character during a Short Rest. |
| 4 | `ChoiceSummary` | `string?` | A human-readable summary of this voter's planned personal rest choices. |

#### `GamePendingSharedTimeActionMessage`

Snapshot projection of a pending shared-time action (rest or focused-rest attunement) vote.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ActionId` | `Guid` | Pending action id. |
| 1 | `Kind` | `string` | Action kind (short_rest, long_rest, attune, end_attunement). |
| 2 | `Description` | `string` | Human-readable proposal description. |
| 3 | `InitiatorPlayerId` | `Guid` | Initiating player id. |
| 4 | `InitiatorCharacterId` | `Guid` | Initiating character id. |
| 5 | `InitiatorName` | `string` | Initiating player/character display label. |
| 6 | `Voters` | `GamePendingSharedTimeVoterMessage[]` | Eligible voters and their current votes. |
| 7 | `EligibleCount` | `int` | Number of eligible voters. |
| 8 | `YesVotes` | `int` | Number of approve votes cast so far. |
| 9 | `ExpiresAtUtcTicks` | `long` | Deadline UTC ticks. |

#### `VoteSharedTimeActionRequest`

Request voting on a pending shared-time action.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Voting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `ActionId` | `Guid` | Pending action id. |
| 3 | `Approve` | `bool` | Whether the voter approves the action. |
| 4 | `CharacterChoices` | `RestCharacterChoiceMessage[]?` | Per-character personal rest choices supplied by this voter when approving a rest proposal. |

#### `CancelSharedTimeActionRequest`

Request cancelling a pending shared-time action (initiator only).

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `ActionId` | `Guid` | Pending action id. |

#### `LeaveGameRequest`

Request leaving an in-progress game session.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Leaving player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `SkipSave` | `bool` | Whether ending the session should skip flushing pending autosaves and syncing vault characters. |

#### `LeaveGameResponse`

Response confirming a player left a game session.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `GameId` | `Guid` | Game id. |
| 1 | `Success` | `bool` | Whether leave succeeded. |
| 2 | `Message` | `string` | Result message. |
| 3 | `SessionEnded` | `bool` | Whether this leave ended the session (last participant). |

#### `LevelUpSelectionMessage`

Client level-up draft/commit selection shared by preview and commit requests.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `HitPointGainMode` | `int?` | Hit Point gain mode (0 = FixedAverage, 1 = Rolled) when selected. |
| 1 | `SubclassId` | `string?` | Selected subclass id. |
| 2 | `AbilityScoreIncreases` | `Dictionary<string, int>?` | ASI ability score increases keyed by ability name. |
| 3 | `FeatId` | `string?` | Selected feat id. |
| 4 | `FeatAbilityIncrease` | `string?` | Selected feat ability increase ability name. |
| 5 | `FeatureChoices` | `Dictionary<string, string[]>?` | Feature choice selections keyed by choice group key. |
| 6 | `CantripChoices` | `string[]?` | New cantrip ids. |
| 7 | `PreparedSpellChoices` | `string[]?` | New prepared/known spell ids. |
| 8 | `SpellbookChoices` | `string[]?` | New spellbook spell ids. |
| 9 | `InvocationChoices` | `string[]?` | New invocation ids. |
| 10 | `SubChoices` | `Dictionary<string, string[]>?` | Option-scoped sub-choice selections keyed by canonical sub-choice key. |

#### `GetLevelUpOptionsRequest`

Request server-computed options for the character's pending level-up.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `PreviewLevelUpRequest`

Request a non-mutating preview of a level-up draft selection.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Selection` | `LevelUpSelectionMessage` | Draft selection. |

#### `LevelUpCharacterRequest`

Request committing a level-up with the player's choices.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Selection` | `LevelUpSelectionMessage` | Level-up selection. |

#### `LevelUpChoiceOptionMessage`

One selectable option in a level-up choice group.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Id` | `string` | Option id. |
| 1 | `Label` | `string` | Display label. |
| 2 | `Description` | `string` | Display description. |
| 3 | `Metadata` | `Dictionary<string, string>?` | Optional metadata. |

#### `LevelUpChoiceGroupMessage`

One ordered choice group required for a level-up.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Key` | `string` | Choice group key. |
| 1 | `Kind` | `int` | LevelUpChoiceKind integer value. |
| 2 | `Title` | `string` | Display title. |
| 3 | `Prompt` | `string` | Prompt text. |
| 4 | `MinPicks` | `int` | Minimum picks required. |
| 5 | `MaxPicks` | `int` | Maximum picks allowed. |
| 6 | `Options` | `LevelUpChoiceOptionMessage[]` | Selectable options. |

#### `LevelUpAbilityOptionMessage`

Ability option available for ASI/feat ability increases.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Ability` | `string` | Ability name. |
| 1 | `CurrentScore` | `int` | Current ability score. |
| 2 | `Cap` | `int` | Cap for the step. |

#### `LevelUpOptionsResponse`

Server response carrying level-up options for the pending level.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CharacterId` | `Guid` | Character id. |
| 1 | `CharacterName` | `string` | Character name. |
| 2 | `ClassId` | `string` | Class id. |
| 3 | `ClassName` | `string` | Class display name. |
| 4 | `CurrentLevel` | `int` | Current total level. |
| 5 | `NextLevel` | `int` | Next total level. |
| 6 | `PendingLevelUps` | `int` | Remaining pending level-ups. |
| 7 | `HitDie` | `int` | Class hit die size. |
| 8 | `ConstitutionModifier` | `int` | Constitution modifier. |
| 9 | `FixedAverageHpGain` | `int` | Fixed average HP gain. |
| 10 | `MinRolledHpGain` | `int` | Minimum rolled HP gain. |
| 11 | `MaxRolledHpGain` | `int` | Maximum rolled HP gain. |
| 12 | `AbilityOptions` | `LevelUpAbilityOptionMessage[]` | Ability options for ASI/feat ability selection. |
| 13 | `PendingGroups` | `LevelUpChoiceGroupMessage[]` | Ordered required choice groups. |
| 14 | `SkippedChoiceNotes` | `string[]` | Explicit notes for skipped unsupported choice kinds. |

#### `LevelUpValidationErrorMessage`

Structured validation error for a level-up draft.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Code` | `string` | Error code. |
| 1 | `Message` | `string` | Human-readable message. |
| 2 | `GroupKey` | `string?` | Optional choice group key. |

#### `LevelUpChosenFeatureMessage`

A chosen feature selection in a preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `GroupKey` | `string` | Choice group key. |
| 1 | `FeatureName` | `string` | Feature name. |
| 2 | `OptionId` | `string` | Chosen option id. |
| 3 | `OptionLabel` | `string` | Chosen option label. |
| 4 | `GrantsExpertise` | `bool` | Whether the choice grants Expertise. |

#### `LevelUpPreviewMessage`

Display-ready preview of applying the current level-up draft.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `MaxHpBefore` | `int` | Maximum HP before level-up. |
| 1 | `MaxHpAfterMin` | `int` | Minimum resulting maximum HP. |
| 2 | `MaxHpAfterMax` | `int` | Maximum resulting maximum HP. |
| 3 | `HpGainMin` | `int` | Minimum HP gain. |
| 4 | `HpGainMax` | `int` | Maximum HP gain. |
| 5 | `RolledHp` | `bool` | Whether the previewed HP gain uses a rolled range. |
| 6 | `AbilityScoresBefore` | `Dictionary<string, int>` | Ability scores before level-up by ability name. |
| 7 | `AbilityScoresAfter` | `Dictionary<string, int>` | Ability scores after level-up by ability name. |
| 8 | `SubclassId` | `string?` | Chosen/current subclass id. |
| 9 | `SubclassName` | `string?` | Chosen/current subclass display name. |
| 10 | `FeatId` | `string?` | Chosen feat id. |
| 11 | `FeatName` | `string?` | Chosen feat display name. |
| 12 | `FeatAbilityIncrease` | `string?` | Chosen feat ability increase ability name. |
| 13 | `NewFeatureNames` | `string[]` | Newly unlocked feature names. |
| 14 | `ChosenFeatures` | `LevelUpChosenFeatureMessage[]` | Chosen feature selections. |
| 15 | `NewCantripNames` | `string[]` | Newly learned cantrip names. |
| 16 | `NewPreparedSpellNames` | `string[]` | Newly prepared/known spell names. |
| 17 | `NewSpellbookSpellNames` | `string[]` | Newly added spellbook spell names. |
| 18 | `NewInvocationNames` | `string[]` | Newly gained invocation ids. |
| 19 | `SpellSlotsBefore` | `Dictionary<int, int>` | Remaining spell slots before level-up. |
| 20 | `SpellSlotsAfter` | `Dictionary<int, int>` | Remaining spell slots after level-up. |
| 21 | `MaxSpellSlotsBefore` | `Dictionary<int, int>` | Maximum spell slots before level-up. |
| 22 | `MaxSpellSlotsAfter` | `Dictionary<int, int>` | Maximum spell slots after level-up. |

#### `LevelUpPreviewResponse`

Server response to a preview request.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CanCommit` | `bool` | Whether the draft can be committed. |
| 1 | `PendingGroups` | `LevelUpChoiceGroupMessage[]` | Remaining required choice groups. |
| 2 | `Errors` | `LevelUpValidationErrorMessage[]` | Validation errors. |
| 3 | `Preview` | `LevelUpPreviewMessage` | Best-effort preview. |
| 4 | `SkippedChoiceNotes` | `string[]` | Explicit notes for skipped unsupported choice kinds. |

### 20.6 Exploration, Rest & Combat Actions

#### `ExplorationMoveRequest`

Request moving the controlled character one grid step during exploration.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Dx` | `int` | Grid x delta (-1, 0, or 1). |
| 3 | `Dy` | `int` | Grid y delta (-1, 0, or 1). |
| 4 | `Dz` | `int` | Optional vertical layer delta (-1, 0, or 1) for traversing a vertical connector. |

#### `ExplorationSearchRequest`

Request searching the current scene for hidden features.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `ExplorationHideRequest`

Request attempting the Hide action in exploration.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `ExplorationDoorActionRequest`

Request interacting with a scene door.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `DoorId` | `string` | Door id. |
| 3 | `Action` | `string` | Action: pick, bash, open, or close. |

#### `ExplorationDisarmTrapRequest`

Request attempting to disarm a detected trap.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `TrapId` | `string` | Trap id. |

#### `PickupLootRequest`

Request picking up an unclaimed loot drop in the current scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `LootId` | `Guid` | Loot drop id to pick up. |

#### `CombatAttackRequest`

Request making a basic weapon/unarmed attack with the current combat actor.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `TargetId` | `Guid` | Target combatant id. |
| 3 | `OnHitOptions` | `string[]?` | Optional triggered option ids used on a hit (for example eldritch-smite or lifedrinker). |
| 4 | `OptionDamageType` | `string?` | Optional damage type choice for an on-hit option or pact weapon attack. |

#### `CombatMoveRequest`

Request moving the current combat actor one or more grid steps.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Dx` | `int` | Grid x delta. |
| 3 | `Dy` | `int` | Grid y delta. |

#### `CombatEndTurnRequest`

Request ending the current combat actor's turn.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `CombatSpecialActionRequest`

Request a standard combat action other than basic attack/move.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Action` | `string` | Action: dash, dodge, disengage, help, shove, grapple, hide, search, study, or utilize. |
| 3 | `TargetId` | `Guid?` | Optional target combatant id (help/shove/grapple/study). |
| 4 | `SkillId` | `string?` | Optional skill id for search/study. |
| 5 | `ObjectId` | `string?` | Optional scene object id for utilize (door:&lt;id&gt;, trap:&lt;id&gt;, loot:&lt;id&gt;). |
| 6 | `Operation` | `string?` | Optional utilize operation (open, close, pick, disarm, pickup). |

#### `CombatReadyRequest`

Request taking the Ready action with a structured trigger and fixed payload.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `TriggerKind` | `int` | Trigger kind int value (CombatTriggerKind). |
| 3 | `TriggerSubject` | `int` | Trigger subject filter int value (CombatTriggerSubject). |
| 4 | `TriggerSubjectId` | `Guid?` | Specific trigger subject id when TriggerSubject is Specific. |
| 5 | `TriggerRangeFeet` | `int?` | Range in feet for entered/left-range triggers. |
| 6 | `TriggerConditionId` | `string?` | Optional condition id for condition-applied triggers. |
| 7 | `TriggerAttackOutcome` | `int` | Attack outcome filter int value (CombatAttackOutcome). |
| 8 | `PayloadKind` | `int` | Readied payload action kind int value (CombatActionKind). |
| 9 | `TargetId` | `Guid?` | Optional payload target combatant id. |
| 10 | `TargetIds` | `Guid[]?` | Optional payload multiple target ids. |
| 11 | `OriginX` | `int?` | Optional payload spell area origin/direction x. |
| 12 | `OriginY` | `int?` | Optional payload spell area origin/direction y. |
| 13 | `OriginZ` | `int?` | Optional payload spell area origin/direction z. |
| 14 | `DestinationX` | `int?` | Optional payload movement destination x. |
| 15 | `DestinationY` | `int?` | Optional payload movement destination y. |
| 16 | `DestinationZ` | `int?` | Optional payload movement destination z. |
| 17 | `SpellId` | `string?` | Optional payload spell id. |
| 18 | `SlotLevel` | `int?` | Optional payload spell slot level. |
| 19 | `SkillId` | `string?` | Optional payload skill id. |
| 20 | `ObjectId` | `string?` | Optional payload object id. |

#### `CombatReactionRequest`

Request accepting or passing the current pending reaction window.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Responding player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `PendingReactionId` | `Guid` | Pending reaction window id. |
| 3 | `Accept` | `bool` | Whether the reactor accepts the reaction. |

#### `CombatBonusActionRequest`

Request a character bonus-action ability during combat.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Action` | `string` | Bonus action id (second-wind, cunning-dash, cunning-disengage, offhand-attack, ...). |
| 3 | `TargetId` | `Guid?` | Optional target combatant id for target-requiring bonus actions (offhand-attack). |

#### `CombatCastSpellRequest`

Request casting a spell during combat.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `SpellId` | `string` | Spell content id. |
| 3 | `TargetId` | `Guid?` | Optional target combatant id. |
| 4 | `SlotLevel` | `int?` | Optional spell slot level override. |
| 5 | `TargetIds` | `Guid[]?` | Optional multiple target combatant ids for area/multi-target spells. |
| 6 | `OriginX` | `int?` | Optional spell area origin or direction cell x. |
| 7 | `OriginY` | `int?` | Optional spell area origin or direction cell y. |
| 8 | `OriginZ` | `int?` | Optional spell area origin or direction cell z. |
| 9 | `MetamagicOptions` | `string[]?` | Optional chosen Metamagic option ids. |
| 10 | `MetamagicDamageType` | `string?` | Optional Transmuted Spell replacement damage type. |
| 11 | `MetamagicTargetId` | `Guid?` | Optional Heightened Spell target combatant id. |
| 12 | `SummonFormId` | `string?` | Optional familiar form id when casting Find Familiar. |
| 13 | `CastSourceKind` | `int?` | Optional explicit spell cast source kind int value (SpellCastSourceKind). |
| 14 | `CastSourceId` | `string?` | Optional explicit spell cast source id (free cast source key). |
| 15 | `UseFeatureCast` | `bool` | Whether to prefer a class-feature cast source (innate/at-will/free cast) without a slot. |

#### `UseCharacterOptionRequest`

Request activating or configuring a structured choice option in combat or exploration.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `OptionId` | `string` | Option id (pact-of-the-blade, gaze-of-two-minds, gift-of-the-protectors, familiar-attack, investment-resistance). |
| 3 | `TargetId` | `Guid?` | Optional target combatant/character id. |
| 4 | `TargetIds` | `Guid[]?` | Optional target ids for multi-target option activations. |
| 5 | `ItemId` | `string?` | Optional item id (Pact of the Blade weapon bond). |
| 6 | `DamageType` | `string?` | Optional damage type choice. |

#### `UseClassFeatureRequest`

Request activating a class or subclass feature in combat or exploration.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `FeatureId` | `string` | Feature id. |
| 3 | `TargetId` | `Guid?` | Optional single target character/combatant id. |
| 4 | `TargetIds` | `Guid[]?` | Optional multiple target ids. |
| 5 | `OptionId` | `string?` | Optional feature mode/option id. |
| 6 | `SpellId` | `string?` | Optional spell id (Divine Intervention, Favored Enemy, Memorize Spell). |
| 7 | `ItemId` | `string?` | Optional item id or entry id. |
| 8 | `DamageType` | `string?` | Optional damage type id. |
| 9 | `Ability` | `string?` | Optional ability id. |
| 10 | `Amount` | `int?` | Optional numeric amount. |
| 11 | `SlotLevels` | `int[]?` | Optional spell slot levels for feature recovery/conversion. |
| 12 | `SkillId` | `string?` | Optional skill id. |
| 13 | `ObjectId` | `string?` | Optional scene object id (door/trap). |

#### `GetPickpocketOptionsRequest`

Request nearby pickpocket targets and their stealable contents.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `PickpocketItemMessage`

One stealable item projected for pickpocket selection.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ItemId` | `string` | Item content id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `Quantity` | `int` | Available quantity. |

#### `PickpocketTargetMessage`

Nearby pickpocket target projection.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `TargetId` | `string` | Stable target id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `Kind` | `string` | Target kind ("npc" or "merchant"). |
| 3 | `X` | `int` | Grid x coordinate. |
| 4 | `Y` | `int` | Grid y coordinate. |
| 5 | `Z` | `int` | Vertical layer Z. |
| 6 | `Dc` | `int` | Sleight of Hand DC. |
| 7 | `Copper` | `int` | Stealable currency in copper pieces. |
| 8 | `Items` | `PickpocketItemMessage[]` | Stealable items. |
| 9 | `JurisdictionId` | `string?` | Optional jurisdiction id. |

#### `PickpocketOptionsResponse`

Response listing nearby pickpocket targets.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Targets` | `PickpocketTargetMessage[]` | Nearby targets. |

#### `ExplorationPickpocketRequest`

Request attempting to pickpocket a nearby target.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `TargetId` | `string` | Target NPC or merchant id. |
| 3 | `ItemId` | `string?` | Optional item id to steal. |
| 4 | `Quantity` | `int` | Item quantity to steal. |
| 5 | `CurrencyCopper` | `int` | Copper amount to steal. |

#### `PickpocketActionResponse`

Result of a pickpocket attempt.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the check succeeded. |
| 1 | `Message` | `string` | Player-facing result message. |
| 2 | `Detected` | `bool` | Whether the target noticed the attempt. |
| 3 | `CheckTotal` | `int?` | Sleight of Hand check total. |
| 4 | `Dc` | `int?` | Check DC. |
| 5 | `TransferredItemId` | `string?` | Transferred item id, if any. |
| 6 | `TransferredQuantity` | `int` | Transferred item quantity. |
| 7 | `TransferredCurrencyCopper` | `int` | Transferred copper pieces. |
| 8 | `TargetId` | `string` | Target id. |
| 9 | `Snapshot` | `GameSnapshotResponse?` | Updated game snapshot. |

#### `UseItemRequest`

Request using a consumable item (such as a Potion of Healing) in combat or exploration.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `ItemId` | `string` | Item content id. |
| 3 | `TargetId` | `Guid?` | Optional target character/combatant id (defaults to self). |

#### `ExplorationRecoverStableRequest`

Request waiting 1d4 hours out of combat for a Stable 0 HP character to regain 1 HP.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `RestCharacterChoiceMessage`

Per-character personal choices applied atomically with a rest.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `CharacterId` | `Guid` | Character id. |
| 1 | `HitDiceToSpend` | `int` | Number of Hit Dice to spend during a Short Rest. |
| 2 | `PreparedSpellIds` | `string[]?` | Optional prepared spell ids to apply with a Long Rest. |
| 3 | `SwapOutWeaponMasteryId` | `string?` | Optional mastered weapon item id to replace on a Long Rest. |
| 4 | `SwapInWeaponMasteryId` | `string?` | Optional new weapon item id to master on a Long Rest. |
| 5 | `ChoiceUpdates` | `Dictionary<string, string[]>?` | Optional rest-swap choice updates keyed by canonical feature or sub-choice key. |

#### `ExplorationRestRequest`

Request taking a Short Rest (1 hour, optional party Hit Dice/spell preparation) or Long Rest (8 hours) out of combat.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `RestKind` | `int` | RestKind integer value (0 = ShortRest, 1 = LongRest). |
| 3 | `CharacterChoices` | `RestCharacterChoiceMessage[]?` | Per-character choices for characters controlled by the requesting player. |

### 20.7 World Interaction: Dialogue, Quests, Merchants & Factions

#### `SceneExitSnapshotMessage`

Visible exit trigger in the current scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `TriggerId` | `string` | Trigger id. |
| 1 | `TargetSceneId` | `string` | Destination scene id. |
| 2 | `TargetSceneName` | `string` | Destination scene display name. |
| 3 | `X` | `int` | 3D grid X coordinate (-1 when unplaced). |
| 4 | `Y` | `int` | 3D grid Y coordinate (-1 when unplaced). |
| 5 | `Z` | `int` | 3D vertical level Z (0 = ground, positive = up, negative = down). |

#### `SceneNpcSnapshotMessage`

NPC present in the current scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `NpcId` | `string` | NPC id. |
| 1 | `Name` | `string` | NPC display name. |
| 2 | `Title` | `string?` | Optional title. |
| 3 | `Attitude` | `string` | Current attitude (Friendly, Indifferent, Hostile). |
| 4 | `DialogueId` | `string?` | Optional default dialogue id. |
| 5 | `X` | `int` | 3D grid X coordinate (-1 when unplaced). |
| 6 | `Y` | `int` | 3D grid Y coordinate (-1 when unplaced). |
| 7 | `Z` | `int` | 3D vertical level Z (0 = ground, positive = up, negative = down). |

#### `SceneMerchantSnapshotMessage`

Merchant present in the current scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `MerchantId` | `string` | Merchant id. |
| 1 | `Name` | `string` | Merchant display name. |
| 2 | `MerchantType` | `string` | Merchant type (e.g., GuildQuartermaster, Apothecary, Fence). |
| 3 | `X` | `int` | 3D grid X coordinate (-1 when unplaced). |
| 4 | `Y` | `int` | 3D grid Y coordinate (-1 when unplaced). |
| 5 | `Z` | `int` | 3D vertical level Z (0 = ground, positive = up, negative = down). |

#### `ExplorationTravelRequest`

Request to travel from the current scene through a scene exit trigger.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `TargetSceneId` | `string` | Destination scene id. |

#### `StartDialogueRequest`

Request to initiate dialogue with an NPC in the current scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `NpcId` | `string` | NPC id (or explicit dialogue id). |

#### `ChooseDialogueOptionRequest`

Request to choose an option in the currently active dialogue.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `DialogueId` | `string` | Dialogue id. |
| 3 | `ChoiceId` | `string` | Choice id. |

#### `DialogueChoiceMessage`

One choice displayed in a dialogue node.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ChoiceId` | `string` | Choice id. |
| 1 | `Text` | `string` | Rendered choice text. |
| 2 | `Available` | `bool` | Whether this choice is currently selectable. |
| 3 | `DisabledReason` | `string?` | Optional reason when unavailable. |
| 4 | `EndsDialogue` | `bool` | Whether this choice ends the conversation. |

#### `DialogueStateResponse`

Server response representing the current dialogue node state.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `DialogueId` | `string` | Dialogue id. |
| 1 | `NodeId` | `string` | Node id. |
| 2 | `Speaker` | `string` | Speaker display name. |
| 3 | `Text` | `string` | Interpolated node text. |
| 4 | `Choices` | `DialogueChoiceMessage[]` | Choices to display. |
| 5 | `Ended` | `bool` | Whether the conversation has ended. |
| 6 | `Feedback` | `string[]` | Feedback messages (skill check rolls, quest updates, rewards). |
| 7 | `Snapshot` | `GameSnapshotResponse?` | Updated game snapshot. |

#### `GetQuestJournalRequest`

Request to fetch the party's quest journal.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `QuestObjectiveMessage`

One quest objective entry in the journal.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ObjectiveId` | `string` | Objective id. |
| 1 | `Description` | `string` | Description. |
| 2 | `CurrentCount` | `int` | Current progress count. |
| 3 | `RequiredCount` | `int` | Required count. |
| 4 | `Completed` | `bool` | Whether completed. |
| 5 | `Optional` | `bool` | Whether optional. |
| 6 | `Location` | `QuestLocationMessage?` | Optional spatial location for this objective. |

#### `QuestJournalEntryMessage`

One quest entry in the quest journal.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `QuestId` | `string` | Quest id. |
| 1 | `Name` | `string` | Quest title. |
| 2 | `Description` | `string` | Quest description. |
| 3 | `Status` | `string` | Status (Active, ReadyToTurnIn, Completed, Failed, Expired, Reassigned). |
| 4 | `StageName` | `string` | Current stage name. |
| 5 | `StageDescription` | `string` | Current stage description. |
| 6 | `Objectives` | `QuestObjectiveMessage[]` | Objectives for the current stage. |
| 7 | `Location` | `QuestLocationMessage?` | Primary spatial guidance location for the current stage/objective. |
| 8 | `IsTracked` | `bool` | Whether this quest is the party's tracked quest. |
| 9 | `ExpiresAtSeconds` | `long?` | Game-clock second when an active timed quest expires. |
| 10 | `RemainingSeconds` | `long?` | Remaining seconds before an active timed quest expires. |
| 11 | `CooldownUntilSeconds` | `long?` | Game-clock second when a repeatable terminal quest's re-offer cooldown ends. |
| 12 | `CooldownRemainingSeconds` | `long?` | Remaining seconds until a repeatable terminal quest may be offered again. |

#### `QuestLocationMessage`

Resolved spatial guidance metadata for a quest or objective.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SiteId` | `string?` | Optional overland site id. |
| 1 | `SceneId` | `string?` | Optional scene id. |
| 2 | `Name` | `string` | Display name. |
| 3 | `Kind` | `string` | Location kind ("OverlandSite" or "Scene"). |
| 4 | `X` | `int?` | Overland tile X when the location is a known site. |
| 5 | `Y` | `int?` | Overland tile Y when the location is a known site. |
| 6 | `IsKnown` | `bool` | Whether the location is known to the party. |
| 7 | `IsVisited` | `bool` | Whether the party has visited this site. |
| 8 | `IsCleared` | `bool` | Whether the party has cleared this site. |
| 9 | `IsHere` | `bool` | Whether the party is currently at this location. |
| 10 | `BearingLabel` | `string?` | Compass bearing label ("N", "NE", etc.) when a known overland target exists. |
| 11 | `BearingDegrees` | `int?` | Compass bearing in degrees clockwise from north. |
| 12 | `DistanceMiles` | `double?` | Terrain-weighted route distance in miles for known overland targets. |
| 13 | `EtaFastSeconds` | `long?` | Route ETA seconds at Fast pace. |
| 14 | `EtaNormalSeconds` | `long?` | Route ETA seconds at Normal pace. |
| 15 | `EtaSlowSeconds` | `long?` | Route ETA seconds at Slow pace. |

#### `QuestJournalResponse`

Server response listing active and completed quests.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Quests` | `QuestJournalEntryMessage[]` | Quest entries. |
| 1 | `TrackedQuestId` | `string?` | Party-shared tracked quest id, if any. |
| 2 | `Snapshot` | `GameSnapshotResponse?` | Refreshed game snapshot when available. |

#### `SetTrackedQuestRequest`

Request to track or untrack a party quest.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `QuestId` | `string?` | Quest id to track, or null/empty to untrack. |

#### `AbandonQuestRequest`

Request to abandon an active quest and revoke acceptance-time reputation rewards.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `QuestId` | `string` | Quest id to abandon. |

#### `DismissQuestRequest`

Request to dismiss terminal quest entries from the journal list.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `QuestId` | `string` | Quest id to dismiss, or "*" to dismiss all terminal quests. |

#### `GetMerchantInventoryRequest`

Request to inspect a merchant's stock, buy/sell prices, and services.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `MerchantId` | `string` | Merchant id. |

#### `MerchantStockItemMessage`

One item available for purchase from a merchant.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ItemId` | `string` | Item id. |
| 1 | `Name` | `string` | Item name. |
| 2 | `Quantity` | `int` | Available quantity. |
| 3 | `PriceCopper` | `int` | Buy price in copper pieces. |
| 4 | `Detail` | `GameItemDetailMessage?` | Server-derived item detail for inspection and comparison. |

#### `MerchantSellableItemMessage`

One player item eligible to sell to a merchant.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ItemId` | `string` | Item id. |
| 1 | `Name` | `string` | Item name. |
| 2 | `Quantity` | `int` | Quantity owned by player. |
| 3 | `SellPriceCopper` | `int` | Sell price in copper pieces per unit. |
| 4 | `EntryId` | `string` | Inventory entry id to sell. |
| 5 | `Detail` | `GameItemDetailMessage?` | Server-derived item detail for inspection and comparison. |
| 6 | `IsEquipped` | `bool` | Whether the entry is currently equipped. |
| 7 | `IsAttuned` | `bool` | Whether the entry is currently attuned. |
| 8 | `UnsellableReason` | `string?` | Why the entry cannot be sold, or null when sellable. |
| 9 | `Charges` | `int` | Current charges on the entry. |

#### `MerchantBuybackItemMessage`

One previously sold item available to buy back from a merchant.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `BuybackId` | `string` | Buyback ledger entry id. |
| 1 | `ItemId` | `string` | Item id. |
| 2 | `Name` | `string` | Item name. |
| 3 | `Quantity` | `int` | Available quantity. |
| 4 | `UnitPriceCopper` | `int` | Buyback price per unit in copper pieces. |
| 5 | `Charges` | `int` | Preserved charges of the sold item. |
| 6 | `Detail` | `GameItemDetailMessage?` | Server-derived item detail for inspection and comparison. |

#### `MerchantServiceMessage`

One service offered by a merchant (lodging, spellcasting, healing, etc.).

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `ServiceId` | `string` | Service id. |
| 1 | `Name` | `string` | Service name. |
| 2 | `Description` | `string` | Service description. |
| 3 | `CostCopper` | `int` | Cost in copper pieces. |

#### `MerchantRecipeMessage`

One crafting recipe or special order offered by a merchant.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `RecipeId` | `string` | Recipe id. |
| 1 | `Name` | `string` | Recipe name. |
| 2 | `Description` | `string` | Commission description. |
| 3 | `OutputItemId` | `string` | Output item id. |
| 4 | `OutputName` | `string` | Output item display name. |
| 5 | `OutputQuantity` | `int` | Output quantity. |
| 6 | `RawMaterialCostCopper` | `int` | Raw material cost in copper pieces. |
| 7 | `CommissionFeeCopper` | `int` | Commission fee in copper pieces. |
| 8 | `TotalCostCopper` | `int` | Total commission cost in copper pieces. |
| 9 | `CraftingHours` | `double` | Crafting time in hours. |
| 10 | `RequiredTools` | `string[]` | Required tool item display names. |

#### `MerchantInventoryResponse`

Server response describing a merchant's inventory, services, and player coin balance.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `MerchantId` | `string` | Merchant id. |
| 1 | `MerchantName` | `string` | Merchant display name. |
| 2 | `Description` | `string` | Merchant description. |
| 3 | `MerchantCopper` | `int` | Merchant available copper pieces. |
| 4 | `PlayerCopper` | `int` | Player available copper pieces. |
| 5 | `Stock` | `MerchantStockItemMessage[]` | Items stocked by the merchant. |
| 6 | `SellableItems` | `MerchantSellableItemMessage[]` | Player items that can be sold. |
| 7 | `Services` | `MerchantServiceMessage[]` | Services offered by the merchant. |
| 8 | `Buyback` | `MerchantBuybackItemMessage[]` | Previously sold items available to buy back. |
| 9 | `PlayerDetail` | `GameCharacterDetailResponse?` | Shopping character's fresh detail for comparison and affordability. |
| 10 | `Recipes` | `MerchantRecipeMessage[]` | Crafting recipes/commissions offered by this merchant. |

#### `MerchantTradeRequest`

Request to buy an item, sell an item, or purchase a service from a merchant.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `MerchantId` | `string` | Merchant id. |
| 3 | `Action` | `string` | Action: "buy" (item id target), "sell" (inventory entry id target), "buyback" (buyback ledger entry id target), or "service" (service id target). |
| 4 | `TargetId` | `string` | Item id, inventory entry id, buyback entry id, or service id based on `Action`. |
| 5 | `Quantity` | `int` | Quantity; must be positive and within available limits. |

#### `DismissActiveServiceRequest`

Request to dismiss an active purchased service such as a hired specialist.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `ServiceId` | `string` | Service id to dismiss. |

#### `UseToolRequest`

Request to perform a general tool-use ability check with a carried tool item.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `ItemId` | `string` | Carried tool item id. |
| 3 | `Dc` | `int?` | Optional difficulty class (default 15). |

#### `GetFactionsAndBountyRequest`

Request to view faction reputations and local jurisdiction law/bounty status.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `FactionStandingMessage`

One faction standing summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `FactionId` | `string` | Faction id. |
| 1 | `Name` | `string` | Faction name. |
| 2 | `Reputation` | `int` | Numeric reputation. |
| 3 | `TierName` | `string` | Resolved tier name. |
| 4 | `GuardResponse` | `string` | Guard response at current tier. |

#### `JurisdictionStatusMessage`

One jurisdiction law/bounty summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `JurisdictionId` | `string` | Jurisdiction id. |
| 1 | `Name` | `string` | Jurisdiction name. |
| 2 | `Heat` | `int` | Current heat. |
| 3 | `BountyCopper` | `int` | Current bounty in copper pieces. |
| 4 | `WantedTier` | `string` | Wanted tier name. |

#### `FactionsAndBountyResponse`

Server response reporting faction standings and local jurisdiction law status.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Factions` | `FactionStandingMessage[]` | Faction standings. |
| 1 | `Jurisdictions` | `JurisdictionStatusMessage[]` | Jurisdiction statuses. |

### 20.8 Overland & Procedural World

#### `PreviewProceduralWorldRequest`

Request generating a read-only procedural world preview with candidate starting locations.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `WorldCreation` | `WorldCreationSettingsMessage` | World creation settings to preview. |

#### `PreviewProceduralWorldResponse`

Response describing a generated procedural world preview and ranked starting-location candidates.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether preview generation succeeded. |
| 1 | `Message` | `string` | Result message. |
| 2 | `ErrorCode` | `string?` | Structured error code when preview failed. |
| 3 | `WorldSeed` | `ulong` | The deterministic world seed used for this preview (rolled if no seed was supplied). |
| 4 | `WorldName` | `string` | The generated world name. |
| 5 | `ThemeId` | `string` | The effective worldgen theme id. |
| 6 | `PresetId` | `string?` | The effective worldgen preset id, if any. |
| 7 | `Width` | `int` | Generated map width in tiles. |
| 8 | `Height` | `int` | Generated map height in tiles. |
| 9 | `Candidates` | `StartingSiteOptionMessage[]` | Ranked generated settlement candidates (eligible first, easiest to hardest). |

#### `StartingSiteOptionMessage`

One generated settlement candidate from a procedural world preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SiteId` | `string` | The generated site id. |
| 1 | `Name` | `string` | The generated settlement name. |
| 2 | `TemplateId` | `string` | The source site template id. |
| 3 | `SiteKind` | `string` | The site kind label. |
| 4 | `ThemeId` | `string` | The worldgen theme id. |
| 5 | `BiomeId` | `string` | The biome id. |
| 6 | `X` | `int` | Overland tile X coordinate. |
| 7 | `Y` | `int` | Overland tile Y coordinate. |
| 8 | `SettlementTier` | `int` | Settlement tier (1 camp, 2 village, 3 town). |
| 9 | `DangerTier` | `int` | Site danger tier. |
| 10 | `IsEligible` | `bool` | Whether the site meets preferred starting-location criteria. |
| 11 | `DifficultyTier` | `string` | The qualitative starting difficulty rating (Comfortable, Balanced, Hard). |
| 12 | `DifficultyScore` | `int` | The numeric difficulty score (lower is easier). |
| 13 | `Reasons` | `string[]` | Human-readable factors explaining eligibility and difficulty. |

#### `OverlandCoordinateMessage`

2D overland tile coordinate.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `X` | `int` | Tile X. |
| 1 | `Y` | `int` | Tile Y. |

#### `OverlandTileMessage`

One revealed or visited overland tile.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `X` | `int` | Tile X. |
| 1 | `Y` | `int` | Tile Y. |
| 2 | `Visibility` | `string` | Visibility ("Revealed" or "Visited"). |
| 3 | `Elevation` | `double` | Normalized elevation in [0.0, 1.0]. |
| 4 | `BiomeId` | `string` | Biome id. |
| 5 | `BiomeName` | `string` | Biome display name. |
| 6 | `ThemeId` | `string` | Worldgen theme id. |
| 7 | `IsWater` | `bool` | Whether the tile is deep water/ocean. |
| 8 | `HasRiver` | `bool` | Whether a river runs through the tile. |
| 9 | `RoadKind` | `string` | Road tier ("None", "Trail", "Road", "Highway"). |
| 10 | `HasBridge` | `bool` | Whether a bridge spans water/river on this tile. |
| 11 | `DangerTier` | `int` | Regional danger tier. |
| 12 | `IsPassable` | `bool` | Whether the tile is passable on foot. |

#### `OverlandSiteMessage`

One discovered overland site/POI.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SiteId` | `string` | Stable site id. |
| 1 | `Name` | `string` | Display name. |
| 2 | `SiteKind` | `string` | Site kind ("Settlement", "Camp", "Dungeon", "Ruin", "Cave", "Shrine", "Landmark", "Custom"). |
| 3 | `TemplateId` | `string` | Site template id. |
| 4 | `X` | `int` | Overland tile X. |
| 5 | `Y` | `int` | Overland tile Y. |
| 6 | `SettlementTier` | `int` | Settlement tier (0 = adventure site). |
| 7 | `DangerTier` | `int` | Regional danger tier. |
| 8 | `ThemeId` | `string` | Worldgen theme id. |
| 9 | `BiomeId` | `string` | Biome id. |
| 10 | `IsStartingSite` | `bool` | Whether this is the starting settlement. |
| 11 | `IsSettlement` | `bool` | Whether this is a settlement or camp. |
| 12 | `IsVisited` | `bool` | Whether the party has entered this site. |
| 13 | `IsCleared` | `bool` | Whether the party has cleared this site's hostiles. |
| 14 | `ActiveQuestIds` | `string[]` | Active quest ids whose current target is this site. |
| 15 | `IsTrackedQuestTarget` | `bool` | Whether this site is the tracked quest's target. |

#### `OverlandRouteMessage`

One known overland route connecting discovered sites.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `FromSiteId` | `string` | Source site id. |
| 1 | `ToSiteId` | `string` | Destination site id. |
| 2 | `RoadKind` | `string` | Road kind ("Trail", "Road", "Highway"). |
| 3 | `DistanceMiles` | `double` | Route distance in miles. |
| 4 | `Path` | `OverlandCoordinateMessage[]` | Ordered route coordinates. |

#### `OverlandEncounterGroupMessage`

One rolled encounter group exposed to clients.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `MonsterId` | `string` | Monster content id. |
| 1 | `Name` | `string` | Monster display name. |
| 2 | `Count` | `int` | Creature count. |
| 3 | `Weight` | `int` | Source table weight. |

#### `OverlandEventMessage`

One overland exploration/travel event.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Kind` | `string` | Event kind. |
| 1 | `SubjectId` | `string?` | Optional subject id. |
| 2 | `Message` | `string?` | Optional message. |

#### `PendingTravelMessage`

Pending interrupted travel continuation summary.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `TargetSiteId` | `string?` | Destination site id when traveling to a site. |
| 1 | `TargetX` | `int?` | Destination tile X when traveling to coordinates. |
| 2 | `TargetY` | `int?` | Destination tile Y when traveling to coordinates. |
| 3 | `TravelPace` | `OverlandTravelPace` | Travel pace used for the interrupted trip. |
| 4 | `EncounterSceneId` | `string?` | Encounter clearing scene id when combat interrupted travel. |
| 5 | `DestinationLabel` | `string?` | Destination label for display. |

#### `OverlandMapSnapshotMessage`

Sparse fog-of-war-filtered overland map snapshot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `WorldName` | `string` | Generated world display name. |
| 1 | `ThemeId` | `string` | Active worldgen theme id. |
| 2 | `PresetId` | `string?` | Optional worldgen preset id. |
| 3 | `Width` | `int` | Map width in tiles. |
| 4 | `Height` | `int` | Map height in tiles. |
| 5 | `TileMiles` | `double` | Miles per overland tile. |
| 6 | `PartyPosition` | `OverlandCoordinateMessage` | Current party overland position. |
| 7 | `Tiles` | `OverlandTileMessage[]` | Revealed and visited tiles. |
| 8 | `Sites` | `OverlandSiteMessage[]` | Discovered sites/POIs. |
| 9 | `Routes` | `OverlandRouteMessage[]` | Known routes between discovered sites. |
| 10 | `PendingTravel` | `PendingTravelMessage?` | Pending interrupted travel continuation, if any. |

#### `GetOverlandMapRequest`

Request the current fog-of-war-filtered overland map snapshot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `OverlandMapResponse`

Response carrying the overland map snapshot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Overland` | `OverlandMapSnapshotMessage` | Overland snapshot. |

#### `OverlandTravelRequest`

Request one-action direct overland travel to a known site or tile.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `TargetSiteId` | `string?` | Optional destination site id. |
| 3 | `TargetX` | `int?` | Optional destination tile X. |
| 4 | `TargetY` | `int?` | Optional destination tile Y. |
| 5 | `TravelPace` | `OverlandTravelPace` | Travel pace. |

#### `OverlandTravelPreviewRequest`

Read-only request for a route/time/risk preview before committing overland travel.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `TargetSiteId` | `string?` | Optional destination site id. |
| 3 | `TargetX` | `int?` | Optional destination tile X. |
| 4 | `TargetY` | `int?` | Optional destination tile Y. |
| 5 | `TravelPace` | `OverlandTravelPace` | Selected travel pace. |

#### `OverlandPacePreviewMessage`

Pace-specific metrics in an overland travel preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Pace` | `OverlandTravelPace` | Travel pace. |
| 1 | `ElapsedSeconds` | `long` | Expected elapsed seconds. |
| 2 | `ArrivalClockSeconds` | `long` | Expected arrival game-clock seconds. |
| 3 | `EncounterRiskChance` | `double` | Route encounter risk chance in [0,1]. |
| 4 | `EncounterRiskLabel` | `string` | Qualitative encounter risk label. |
| 5 | `HazardRiskChance` | `double` | Route hazard risk chance in [0,1]. |
| 6 | `HazardRiskLabel` | `string` | Qualitative hazard risk label. |
| 7 | `DifficultyLabel` | `string` | Expected encounter difficulty range label. |
| 8 | `EffectsSummary` | `string` | Travel pace check effects summary. |

#### `OverlandTravelPreviewResponse`

Server response carrying a read-only overland travel preview.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the preview succeeded. |
| 1 | `Code` | `string?` | Structured error code. |
| 2 | `Message` | `string` | Human-readable status/error message. |
| 3 | `TargetLabel` | `string` | Destination display label. |
| 4 | `SelectedPace` | `OverlandTravelPace` | Currently selected travel pace. |
| 5 | `DistanceMiles` | `double` | Total terrain-step distance in miles. |
| 6 | `HighwayMiles` | `double` | Highway distance in miles. |
| 7 | `RoadMiles` | `double` | Road distance in miles. |
| 8 | `TrailMiles` | `double` | Trail distance in miles. |
| 9 | `OffRoadMiles` | `double` | Off-road distance in miles. |
| 10 | `BridgeCrossings` | `int` | Bridge tiles crossed. |
| 11 | `RiverCrossings` | `int` | Unbridged river tiles crossed. |
| 12 | `RouteSummary` | `string` | Human-readable route composition summary. |
| 13 | `Paces` | `OverlandPacePreviewMessage[]` | Per-pace preview options (Fast, Normal, Slow). |
| 14 | `MaxEncounterInterruptions` | `int` | Maximum number of encounter interruptions on one travel leg. |
| 15 | `RoutePath` | `OverlandCoordinateMessage[]` | Ordered route path restricted to already revealed/visited tiles and known endpoints (never contains unexplored map coordinates). |

#### `OverlandAbandonTravelRequest`

Request to clear interrupted pending overland travel without refunding time or moving the party.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `OverlandExploreRequest`

Request free directional exploration one overland tile.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Dx` | `int` | X delta (-1, 0, or 1). |
| 3 | `Dy` | `int` | Y delta (-1, 0, or 1). |
| 4 | `TravelPace` | `OverlandTravelPace` | Travel pace. |

#### `OverlandContinueTravelRequest`

Request exiting an encounter clearing and resuming pending travel.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `OverlandEnterSiteRequest`

Request entering a discovered overland site's local scene.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `SiteId` | `string` | Site id to enter. |

#### `OverlandDropInRequest`

Request dropping into a generated wilderness clearing on the current overland tile.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `X` | `int?` | Optional tile X (must match current tile when provided). |
| 3 | `Y` | `int?` | Optional tile Y (must match current tile when provided). |

#### `OverlandLeaveToOverlandRequest`

Request leaving the current local scene back to the overland map.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `OverlandActionResponse`

Unified response envelope for overland actions.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the action succeeded. |
| 1 | `Code` | `string?` | Structured error code. |
| 2 | `Message` | `string` | Human-readable status/error message. |
| 3 | `Action` | `string` | Action name that was executed. |
| 4 | `Arrived` | `bool` | Whether the party arrived at the requested destination. |
| 5 | `PathTaken` | `OverlandCoordinateMessage[]` | Ordered coordinates traversed. |
| 6 | `ElapsedSeconds` | `long` | Elapsed game-clock seconds. |
| 7 | `DistanceMiles` | `double` | Distance traveled in miles. |
| 8 | `EncounterTriggered` | `bool` | Whether travel was interrupted by an encounter. |
| 9 | `EncounterGroups` | `OverlandEncounterGroupMessage[]` | Rolled encounter groups. |
| 10 | `EncounterTableId` | `string?` | Encounter table id used. |
| 11 | `DiscoveredSiteIds` | `string[]` | Newly discovered site ids. |
| 12 | `Events` | `OverlandEventMessage[]` | Ordered overland events. |
| 13 | `PendingTravel` | `PendingTravelMessage?` | Pending interrupted travel summary, if any. |
| 14 | `Overland` | `OverlandMapSnapshotMessage?` | Updated fog-of-war-filtered overland snapshot. |
| 15 | `Snapshot` | `GameSnapshotResponse?` | Refreshed game snapshot. |
| 16 | `EnteredSceneId` | `string?` | Scene id entered by this action, when applicable. |

### 20.9 Saves, Autosave & Load

#### `SaveGameRequest`

Host request to save the current game to a slot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `SaveId` | `string` | Save slot id. |
| 2 | `DisplayName` | `string` | Display name. |
| 3 | `GameId` | `Guid` | Optional running game id (when empty, resolves the requesting player's active session). |
| 4 | `Tag` | `string?` | Optional player tag for the saved slot (null preserves an existing tag, blank clears it for a new/selected slot). |

#### `LoadGameRequest`

Host request to load a save slot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `SaveId` | `string` | Save slot id. |
| 2 | `OverrideModPackIds` | `string[]?` | Optional override mod pack ids (when adding or removing unreferenced mods). |
| 3 | `ConfirmModChanges` | `bool` | Explicit host confirmation when modifying active mods on load. |
| 4 | `ResumeAsLobby` | `bool` | Whether to open a Co-op Resume Lobby instead of launching immediately. |
| 5 | `UsePreviousGeneration` | `bool` | Whether to restore the previous snapshot generation (pre-combat/checkpoint recovery). |
| 6 | `GenerationIndex` | `int` | Zero-based snapshot generation index to load (0/newest = latest; older generations are checkpoints). |

#### `SaveGenerationMessage`

Metadata for one recoverable snapshot generation within a save slot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Index` | `int` | Zero-based generation index ordered newest first. |
| 1 | `CreatedAtTicks` | `long` | Snapshot creation UTC ticks. |
| 2 | `ElapsedSeconds` | `long` | Game-clock elapsed seconds captured in the snapshot. |
| 3 | `SceneId` | `string?` | Current scene id captured in the snapshot. |
| 4 | `IsAutosave` | `bool` | Whether this generation was written by an autosave. |

#### `ListOrphanedSavesRequest`

Request listing legacy/orphaned save files that are hidden from owned save lists.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |

#### `OrphanedSavesResponse`

Response describing legacy/orphaned save files present in the saves directory.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Files` | `string[]` | Orphaned save file names. |
| 1 | `TotalBytes` | `long` | Total size of orphaned save files in bytes. |
| 2 | `SavesDirectory` | `string` | The saves directory path. |

#### `DeleteOrphanedSavesRequest`

Owner request to delete legacy/orphaned save files.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `Confirm` | `bool` | Explicit confirmation flag. |

#### `ListSavesRequest`

Host request listing save slots.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |

#### `DeleteSaveRequest`

Host request deleting a save slot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `SaveId` | `string` | Save slot id. |
| 2 | `OverrideModPackIds` | `string[]?` | Optional override mod pack ids (when adding or removing unreferenced mods). |
| 3 | `ConfirmModChanges` | `bool` | Explicit host confirmation when modifying active mods on load. |
| 4 | `ResumeAsLobby` | `bool` | Whether to open a Co-op Resume Lobby instead of launching immediately. |

#### `RenameSaveRequest`

Owner request to rename an owned save slot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `SaveId` | `string` | Save slot id. |
| 2 | `DisplayName` | `string` | New display name. |

#### `TagSaveRequest`

Owner request to set or clear an owned save slot's tag.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `SaveId` | `string` | Save slot id. |
| 2 | `Tag` | `string` | Tag text; blank clears the tag. |

#### `DuplicateSaveRequest`

Owner request to duplicate an owned save slot into a new slot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `SaveId` | `string` | Source save slot id. |
| 2 | `DisplayName` | `string` | Optional display name for the copy (blank uses 'Copy of ...'). |

#### `SaveSlotOperationResponse`

Result of a save-slot metadata mutation (rename, tag, or duplicate).

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether the operation succeeded. |
| 1 | `Message` | `string` | Human-readable result message. |
| 2 | `Slot` | `SaveSlotMessage?` | Affected save slot metadata. |
| 3 | `Saves` | `SaveSlotMessage[]` | Refreshed owned save list. |

#### `SaveSlotMessage`

Queryable save slot metadata message.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SaveId` | `string` | Save id. |
| 1 | `DisplayName` | `string` | Display name. |
| 2 | `CreatedAtTicks` | `long` | Creation UTC ticks. |
| 3 | `UpdatedAtTicks` | `long` | Update UTC ticks. |
| 4 | `ElapsedSeconds` | `long` | Elapsed game seconds. |
| 5 | `GameId` | `Guid` | Game id. |
| 6 | `SceneId` | `string?` | Current scene id. |
| 7 | `PartySummary` | `string` | Party summary. |
| 8 | `ContentFingerprint` | `string` | Content fingerprint. |
| 9 | `SchemaVersion` | `int` | Schema version. |
| 10 | `Corrupt` | `bool` | Corrupt flag. |
| 11 | `Recovered` | `bool` | Recovered flag. |
| 12 | `NeedsMigration` | `bool` | Needs-migration flag. |
| 13 | `CampaignId` | `string?` | Bound campaign pack id. |
| 14 | `CampaignVersion` | `string?` | Bound campaign version. |
| 15 | `ModPackIds` | `string[]?` | Active ordered mod pack ids. |
| 16 | `WorldSeed` | `ulong?` | Procedural world seed. |
| 17 | `WorldgenThemeId` | `string?` | Procedural worldgen theme id. |
| 18 | `HostPlayerId` | `Guid?` | Host player id. |
| 19 | `WorldName` | `string?` | Optional player-facing procedural world name. |
| 20 | `LastSaveWasAutosave` | `bool` | Whether the last write to this slot was an autosave. |
| 21 | `Tag` | `string?` | Optional player tag/label for the slot. |
| 22 | `InUse` | `bool` | Whether this slot is currently bound to a live session. |
| 23 | `HasPreviousGeneration` | `bool` | Whether this slot has a previous snapshot generation available for recovery. |
| 24 | `Generations` | `SaveGenerationMessage[]` | Recoverable snapshot generations for this slot, newest first. |

#### `SaveListResponse`

Server response listing save slots.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Saves` | `SaveSlotMessage[]` | Save slots. |

#### `SaveCompletedEvent`

Server event emitted after a successful save.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SaveId` | `string` | Save id. |
| 1 | `DisplayName` | `string` | Display name. |
| 2 | `ElapsedSeconds` | `long` | Elapsed game seconds. |
| 3 | `UpdatedAtTicks` | `long` | Update UTC ticks. |
| 4 | `AutoSave` | `bool` | Whether this was an autosave. |

#### `SaveFailedEvent`

Server event emitted when save/load fails.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Code` | `string` | Structured error code. |
| 1 | `Message` | `string` | Error message. |

#### `GameRestoredEvent`

Server event emitted when a running session is restored from a save slot.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `GameId` | `Guid` | Game id. |
| 1 | `SaveId` | `string` | Save id. |
| 2 | `ElapsedSeconds` | `long` | Elapsed game seconds. |
| 3 | `SceneId` | `string?` | Current scene id. |
| 4 | `CharacterCount` | `int` | Character count. |
| 5 | `Recovered` | `bool` | Recovered-from-backup flag. |
| 6 | `Warnings` | `string[]` | Recovery/migration warnings. |

#### `AutoSaveStartedEvent`

Server event indicating an autosave is starting.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SaveId` | `string` | Save id. |

#### `AutoSaveCompletedEvent`

Server event indicating an autosave completed.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `SaveId` | `string` | Save id. |
| 1 | `UpdatedAtTicks` | `long` | Update UTC ticks. |

### 20.10 Communication, Presence & Diagnostics

#### `GameChatRequest`

Request sending an in-game chat message.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Sender player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Channel` | `GameChatChannel` | Target channel. |
| 3 | `RecipientName` | `string?` | Whisper recipient display name when Channel is Whisper. |
| 4 | `Text` | `string` | Message text. |
| 5 | `LanguageId` | `string?` | Optional in-character language id; recipients who do not know it see an unintelligible notice. |

#### `GameChatMessageEvent`

Stamped in-game chat message event.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `MessageId` | `Guid` | Unique message id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `SenderId` | `Guid` | Sender player id (empty for system messages). |
| 3 | `SenderName` | `string` | Sender display name. |
| 4 | `SenderRole` | `int` | Sender role int value (Player=0, Spectator=1, System=2). |
| 5 | `Channel` | `GameChatChannel` | Channel. |
| 6 | `RecipientId` | `Guid?` | Whisper recipient player id when applicable. |
| 7 | `RecipientName` | `string?` | Whisper recipient display name when applicable. |
| 8 | `Text` | `string` | Sanitized message text. |
| 9 | `GameElapsedSeconds` | `long` | Game elapsed seconds. |
| 10 | `TimestampUtcTicks` | `long` | Server UTC timestamp ticks. |
| 11 | `IsSystem` | `bool` | Whether this is a server-authored system notice. |
| 12 | `LanguageId` | `string?` | Optional language id used for this message. |
| 13 | `LanguageName` | `string?` | Optional display name of the language used for this message. |

#### `GetGameChatRequest`

Request fetching visible in-game chat history.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `GameChatHistoryResponse`

Response carrying chat history visible to the requesting participant.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Messages` | `GameChatMessageEvent[]` | Visible messages in chronological order. |

#### `SetPresenceRequest`

Request toggling manual Away presence.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |
| 2 | `Away` | `bool` | Whether the player should be marked Away. |

#### `GamePresenceUpdatedEvent`

Presence update response/event.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `GameId` | `Guid` | Game id when applicable. |
| 2 | `DisplayName` | `string` | Display name. |
| 3 | `PresenceStatus` | `GamePresenceStatus` | Resulting presence status. |
| 4 | `UpdatedAtTicks` | `long` | Update UTC ticks. |

#### `PingRequest`

Lightweight connection latency probe request.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Optional game id when probing during a session. |
| 2 | `ClientUtcTicks` | `long` | Client UTC ticks at send time. |

#### `PingResponse`

Connection latency probe response.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Echoing player id. |
| 1 | `ClientUtcTicks` | `long` | Echoed client UTC ticks. |
| 2 | `ServerUtcTicks` | `long` | Server UTC ticks at response time. |

#### `GameSessionParticipantMessage`

One session actor with role and presence status.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Player id. |
| 1 | `DisplayName` | `string` | Display name. |
| 2 | `Role` | `int` | Participant role int value (Player=0, Spectator=1). |
| 3 | `PresenceStatus` | `GamePresenceStatus` | Presence status. |
| 4 | `IsHost` | `bool` | Whether this participant is the lobby host. |

#### `GetRunDiagnosticsRequest`

Read-only request for playtest inspection diagnostics (safe for players and spectators; master-seed fields are host-gated).

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `PlayerId` | `Guid` | Requesting player id. |
| 1 | `GameId` | `Guid` | Game id. |

#### `RunDiagnosticsResponse`

Diagnostic summary for the TUI inspector overlay. Player-safe fields describe only already-visible run/map, current tile/region/culture, and active scene/slice metadata; master seed and undiscovered-site/spawn counts are populated only when `IsHost` is true.

| Key | Field | Type | Description |
|---:|---|---|---|
| 0 | `Success` | `bool` | Whether diagnostics were produced. |
| 1 | `Code` | `string?` | Structured error code when failed. |
| 2 | `Message` | `string` | Human-readable status/error message. |
| 3 | `IsHost` | `bool` | Whether the requester is the session host. |
| 4 | `IsProceduralWorld` | `bool` | Whether the session has a procedural overland world. |
| 5 | `WorldName` | `string` | Generated world display name. |
| 6 | `ThemeId` | `string` | Active worldgen theme id. |
| 7 | `PresetId` | `string?` | Optional worldgen preset id. |
| 8 | `GeneratorVersion` | `string` | Procedural generator semantic version. |
| 9 | `Width` | `int` | Overland map width in tiles. |
| 10 | `Height` | `int` | Overland map height in tiles. |
| 11 | `TileMiles` | `double` | Miles per overland tile. |
| 12 | `PartyPosition` | `OverlandCoordinateMessage?` | Current party overland position. |
| 13 | `TileBiomeId` | `string?` | Current tile biome id. |
| 14 | `TileBiomeName` | `string?` | Current tile biome display name. |
| 15 | `TileDangerTier` | `int?` | Current tile regional danger tier. |
| 16 | `TileRoadKind` | `string?` | Current tile road kind. |
| 17 | `TileIsWater` | `bool?` | Whether the current tile is water. |
| 18 | `TileHasRiver` | `bool?` | Whether the current tile has a river. |
| 19 | `TileHasBridge` | `bool?` | Whether the current tile has a bridge. |
| 20 | `TileElevation` | `double?` | Current tile normalized elevation in [0.0, 1.0]. |
| 21 | `RegionKey` | `string?` | Current region key (for example `region-1-0`). |
| 22 | `RegionCultureId` | `string?` | Dominant culture id for the current region. |
| 23 | `RegionCultureName` | `string?` | Dominant culture display name for the current region. |
| 24 | `RevealedTileCount` | `int` | Count of revealed overland tiles. |
| 25 | `VisitedTileCount` | `int` | Count of visited overland tiles. |
| 26 | `DiscoveredSiteCount` | `int` | Count of discovered sites. |
| 27 | `KnownRouteCount` | `int` | Count of routes between discovered sites. |
| 28 | `WorldSeed` | `ulong?` | Master world seed when the requester is the host; null for all other requesters. |
| 29 | `TotalSiteCount` | `int?` | Total map site count when the requester is the host; null otherwise. |
| 30 | `UndiscoveredSiteCount` | `int?` | Undiscovered site count when the requester is the host; null otherwise. |
| 31 | `RealizedSiteCount` | `int?` | Realized site record count when the requester is the host; null otherwise. |
| 32 | `CurrentSceneId` | `string?` | Current local scene id, when in a local scene. |
| 33 | `CurrentSceneName` | `string?` | Current local scene display name, when in a local scene. |
| 34 | `SceneWidth` | `int` | Current local scene grid width. |
| 35 | `SceneHeight` | `int` | Current local scene grid height. |
| 36 | `SceneLayerCount` | `int` | Current local scene elevation layer count. |
| 37 | `ActiveZ` | `int` | Observing character's active elevation layer Z. |
| 38 | `ActiveElevationFeet` | `int` | Active layer floor elevation in feet. |
| 39 | `ActiveCeilingHeightFeet` | `int` | Active layer ceiling height in feet. |
| 40 | `SceneDoorCount` | `int` | Door count on the active layer. |
| 41 | `SceneTrapCount` | `int` | Trap count on the active layer. |
| 42 | `SceneDetectedTrapCount` | `int` | Detected trap count in the current scene. |
| 43 | `SceneLightCount` | `int` | Light source count on the active layer. |
| 44 | `SceneConnectorCount` | `int` | Traversable vertical connector count touching the active layer. |
| 45 | `PendingTravelLabel` | `string?` | Pending interrupted-travel destination label, when present. |
| 46 | `PendingTravelEncounterSceneId` | `string?` | Pending interrupted-travel encounter clearing scene id, when present. |
| 47 | `PendingTravelPace` | `string?` | Pending interrupted-travel pace label, when present. |
| 48 | `InCombat` | `bool` | Whether the session is in active combat. |
| 49 | `ViewMode` | `GameViewMode` | Top-level game view mode. |
| 50 | `FocusX` | `int?` | Observing/controlled character grid X in the active local scene. |
| 51 | `FocusY` | `int?` | Observing/controlled character grid Y in the active local scene. |
| 52 | `FocusZ` | `int?` | Observing/controlled character elevation layer Z in the active local scene. |


---

## 21. Third-Party Client Implementation Guide

### 21.1 Recommended architecture

Use a small transport layer isolated from game state:

```text
┌──────────────────────┐       ┌─────────────────────────┐
│ Network / Codec      │       │ Session/UI State        │
│  - TCP connect/read  │       │  - profile, playerId    │
│  - frame read/write  │◀─────▶│  - lobby state          │
│  - MessagePack codec │       │  - snapshot store       │
│  - pending requests  │       │  - detail/inventory     │
│  - push queue/events │       │  - local UI state       │
└──────────────────────┘       └─────────────────────────┘
```

Implementation checklist:

First, on every new TCP connection (including reconnects and local/solo launches), perform the Section 2.2 handshake: send `hello` as the first frame, require a matching `welcome` (or surface the structured `rejected` map) before starting normal request traffic, and never bypass it for localhost/legacy servers. Then:

1. **One reader task/thread and one writer lock** on the TCP stream. Never write concurrently from multiple UI threads without serialization; readers must continuously drain frames and route responses/pushes.
2. **Pending request table keyed by `Guid`**: generate non-empty request ids; set timeout (15s default like reference TUI; longer for save/load/export/import). Remove/mark-cancelled entries on timeout; do not block UI thread on network reads.
3. **Unsolicited push queue/event bus** keyed by decoded DTO type + `GameId`/`LobbyId`; apply pushes on the UI/main thread or under a state lock. Ignore/drop pushes for closed sessions/lobbies, but keep receiving.
4. **Handshake + envelope codec**: encode/decode the frozen Section 2.2 string-keyed map outside the DTO catalog (validate 64 KiB cap, timeout, required keys/types, revision/fingerprint, structured rejection); only after `welcome`, encode `WireMessage` as a 3-element array with Guid strings, full type name, binary payload and decode outer array, resolve `Type` to schema, decode inner `Payload` binary. Handle unknown types gracefully (log + `protocol_error`); do not crash the receive loop.
5. **Schema registry**: map exact full type names to decoders. Generate this from the catalog/Section 20 or from protocol source when updating. Keep short-name decoding optional for testing.
6. **Snapshot store**: keep latest `GameSnapshotResponse`; replace on every received snapshot (never merge fields from an older snapshot); separately store `OverlandMapSnapshotMessage`, `GameCharacterDetailResponse`, `LobbyStateMessage`, `QuestJournalResponse`, `DialogueStateResponse` as needed.
7. **State machines**:
   - **Boot/Auth**: connect → create/authenticate profile (store playerId, username, displayName, friendTag) → content pack list/validation.
   - **Vault/Creation**: list vault, create character via server-driven steps, repair if incomplete.
   - **Lobby**: create/join/resume; watch pushes for `LobbyStateUpdatedEvent`, `LobbyStartedEvent`, `LobbyClosedEvent`; start transitions to game.
   - **Game (local/overland/combat/observer)**: initial `GetGameSnapshotRequest`; then request/response + push loop; drive UI from latest snapshot; call detail/journal/merchant/map endpoints on demand.
   - **Reconnect**: on socket error/EOF, mark local state Reconnecting; retry TCP + `AuthenticateProfileRequest` up to bounded attempts (reference TUI: 3 attempts with 1s/2s/4s backoff); on success refresh lobby/game state; on failure show recovery menu. Never retry mutations blindly without re-querying state.
8. **Presence/latency**: optional periodic `PingRequest` (~5s, 3s timeout) and local RTT display; avoid counting ping/presence as user activity assumptions. `SetPresenceRequest` for manual away.
9. **Chat**: parse `/p`, `/w <name>`, `/away`, `/back` locally into `GameChatRequest`/`SetPresenceRequest`; dedupe messages by `MessageId`; merge history with pushes; never send `Channel=System`.
10. **Error UX**: show `Message` from failures; branch on stable codes for navigation (e.g. `game_not_found` → recover/return to menu; `not_a_player` → switch to observer; `shared_time_pending` → show pending vote panel; `session_ended`/lobby closed → menu). Treat unknown codes as generic failures and log them.

### 21.2 Framing/codec pseudocode (language-agnostic)

```text
async read_frame(stream, max_bytes=68*1024*1024):
  header = await read_exact(stream, 4) or EOF -> None
  length = int32_big_endian(header)
  if length < 0: raise MalformedFrame
  if length > max_bytes: raise FrameTooLarge
  payload = await read_exact(stream, length)
  return payload

async write_frame(stream, payload_bytes):
  acquire write_lock
  try:
    write uint32_big_endian(len(payload_bytes))
    write payload_bytes
    flush
  finally release write_lock

async connect_and_handshake(host, port):
  open TCP socket
  hello = msgpack_map({
    "magic": "3drpg.handshake",
    "bootstrap": 1,
    "kind": "hello",
    "protocolRevision": PROTOCOL_REVISION,
    "schemaFingerprint": SCHEMA_FINGERPRINT,
    "clientKind": CLIENT_KIND,
    "clientName": CLIENT_NAME,
    "clientVersion": APP_VERSION,
  })
  await write_frame_raw(stream, hello)  // first frame, max 64*1024 bytes
  raw = await read_frame(stream, max_bytes=64*1024, timeout=10s)
  if raw is None: raise HandshakeFailed("server closed during handshake")
  reply = msgpack_decode_map(raw)
  if reply["magic"] != "3drpg.handshake" or reply["bootstrap"] != 1:
    raise HandshakeFailed("invalid or unsupported server handshake")
  if reply["kind"] == "rejected":
    raise HandshakeRejected(reply["code"], reply["message"], ...)
  if reply["kind"] != "welcome":
    raise HandshakeFailed("expected welcome/rejected")
  if reply["protocolRevision"] != PROTOCOL_REVISION:
    raise HandshakeRejected("protocol_revision_mismatch", ...)
  if reply["schemaFingerprint"] != SCHEMA_FINGERPRINT:
    raise HandshakeRejected("protocol_schema_mismatch", ...)
  return reply  // then start normal receive_loop and WireMessage traffic

encode_request(dto, type_name, request_id):
  inner = msgpack_encode_as_array(dto, schema=[keys 0..N])  // Guid -> lowercase string
  outer = msgpack_encode([str(request_id), type_name, bin(inner)])
  return write_frame(outer)

decode_frame(bytes):
  [request_id_str, type_name, payload_bin] = msgpack_decode_array3(bytes)
  schema = schema_registry.get(type_name)   // full name
  dto = msgpack_decode_as_array(payload_bin, schema)
  return (uuid(request_id_str), type_name, dto)

receive_loop():
  while connected:
    bytes = await read_frame(stream)
    if bytes is None: handle_disconnect(); break
    try:
      (request_id, type_name, dto) = decode_frame(bytes)
    except DecodeError as e:
      log_protocol_error(e); continue
    if request_id != ZERO_GUID and request_id in pending:
      complete_request(request_id, dto)
    else:
      enqueue_push(dto)
```

Decoding arrays by key: read array header (expect length >= max key + 1; if shorter, treat missing trailing keys as zero/null defaults; if longer, skip/ignore trailing unknown values after known keys). For maps (dictionaries), decode key/value pairs. For nullable values, accept `nil` as null; for Guids accept string and parse hyphenated format; for timestamps read 64-bit signed integer and treat as .NET ticks.

### 21.3 Persistence and local-only data

- **Store locally**: profile credentials/session playerId (do not log passwords), server host/port, last lobby/session ids for recovery, local UI settings (theme/high contrast/colorblind/compact, key bindings, map renderer, hotbar assignments per character), onboarding seen flags, selected pace/view mode, cached display names, client-local last-known enemy markers (cleared per rules), camera/view state, chat unread counts.
- **Do not store as authoritative**: character stats/sheets (re-fetch), overland map tiles (re-fetch), hidden/omitted data, other players' hidden totals, server seed unless host diagnostics/owner save metadata, hotbar server state (doesn't exist).
- **Reference client settings**: `UI.TUI` stores `settings.json` schema v2 with storage directory overrides, map renderer, accessibility toggles, keybinding overrides, per-character `Hotbars`, onboarding flags. This is a client-local convention, not a protocol contract; independent clients may choose their own format.

### 21.4 Rendering tips

#### 2D / TUI / Gold-box slice rendering (`LayerSlice2D`)

1. Use `snapshot.Width` × `snapshot.Height`; rows are `y=0..Height-1`, chars `x=0..Width-1`. Render `TerrainRows[y][x]` as base glyph; map content terrain ids/symbols only for colors/legend. `TerrainCodes[y][x]` shows `.`/`~`/`#` for movement overlay/tooltips.
2. Overlay in a clear priority order, matching reference TUI semantics:
   - Terrain/display row (`TerrainRows`, already contains `:` depth hints and connector glyphs `< > = H ^ v`).
   - Lit lights `L` (if you choose a light glyph; don't obscure entities/doors/traps/exits/loot/party/enemies).
   - Doors (open/closed/locked/discovered secret; hide undiscovered secret doors), detected traps (undiscovered/secret hidden), exits, loot.
   - NPCs/merchants, party members (owned vs allies), visible enemies from `Combat.Combatants` (only when in combat; enemies are combatants, not separate snapshot arrays), client-local last-known enemy markers (`?` dim/non-interactive) for previously seen unseen enemies (clear per rules).
   - Connector glyphs can be drawn from `TerrainRows` and/or `VerticalConnectors[].Glyph`; depth hints `:` with tooltip `BelowGlyph`, `DropFeet`.
3. Filter scene-wide arrays by layer `Z == ActiveZ` for a single-slice view: `ActiveParty`, `Combat.Combatants` (or draw off-layer markers), `Traps`, `Exits`, `Npcs`, `Merchants`, `Loot`; `Doors` are already slice-filtered in LayerSlice2D; `Lights` are active-slice only. `VerticalConnectors` are active-layer or touching active layer in 2D modes.
4. Show current slice indicator using `ActiveZ`, `ElevationFeet`, `CeilingHeightFeet`, `LayerCount`, `LowestZ`, `HighestZ`, `CurrentLightLevel`. When controlled character's `Z != ActiveZ`, auto-switch view by requesting snapshot with `ActiveZ = focus character Z` if you want character-following slices (or let user toggle layers).
5. If no active scene on authored campaign (rare), show scene description/no map.

#### 2D top-down (`TopDown2D`)

- `TerrainRows`/`TerrainCodes` are the highest non-void surface at each `(X,Y)`; you cannot distinguish layers in the map string, but `TerrainRows`/entities retain `Z` where relevant. Use for a continuous overland-like/top-down local map; draw party/combatants at `(X,Y)` regardless of Z (or shade by Z). `DepthHints` is empty; connectors come from active slice (still useful for vertical moves). For full layered control, use `Full3D` and flatten client-side.

#### 3D (e.g. Godot 3D)

- Request `ProjectionMode = Full3D` (with optional `ActiveZ` for the active slice display/entities focus). Build one floor mesh per `Layers[]`: grid plane dimensions `Width*5` ft × `Height*5` ft, cell height/step from terrain rules/`TerrainCodes` or content mapping; place floor at `ElevationFeet` converted to your world unit scale, ceiling at `ElevationFeet + CeilingHeightFeet`. Use raw `Layers[].TerrainRows` for per-layer tokens (avoid baked overlay glyphs from top-level display rows if building true geometry; top-level `TerrainRows` has `:`/connector overlays).
- Place walls/blocked cells from `#` terrain codes or terrain rule mapping (client may need your own terrain metadata mapping; server only sends symbols/rows + movement codes; if you need exact terrain type names for meshes, use content pack data mirrored client-side or heuristically map symbols/`TerrainCodes`). `Full3D` provides geometry/layers/connectors/elevations, not 3D art assets.
- Build vertical connectors from `VerticalConnectors[]` `FromX/Y/Z`→`ToX/Y/Z` (Kind: Stairs, Ramp, Ladder, Ledge, Pit, Chute; bidirectional, ClimbDC) using `Layers[]` floor elevations. Place characters/combatants at `(X*5, ElevationFeetForZ + feetOffset, Y*5)` in your coordinate convention; interpolate movement presentation locally but keep authoritative positions from snapshots.
- Use `Lights[]` (position, lit, bright/dim radii in feet) for dynamic lights; use `CurrentLightLevel` for gameplay darkness overlay. Respect `ActiveZ` filtering for slice-bound UI; 3D can show all layers but only render entities on their actual `Z` (or fade other layers).
- Overland map as a separate 2D plane/terrain mesh from sparse tile tiles/sites/routes; unexplored tiles remain fog/empty (do not generate hidden terrain client-side). Use route `Path` and travel preview highlights.
- Hidden/secret handling in 3D is identical: never render `Secret && !Discovered` doors, `!Detected` traps, unseen combatants (absent), or other players' hidden totals.

#### Overland rendering

- Render only returned `Tiles[]`; use `BiomeId`/`IsWater`/`HasRiver`/`RoadKind`/`HasBridge`/`DangerTier`/`Elevation` for palette/legend; dim Revealed vs full color Visited; blank unknown tiles. Draw discovered sites by `SiteKind`/`SettlementTier`/`IsTrackedQuestTarget`/`ActiveQuestIds`; draw safe `Routes[].Path`; draw `RoutePath` preview highlight only for revealed/visited coords returned. Use `PartyPosition` and camera centered there or whole-map overview computed client-side (e.g., scale blocks with visited-over-revealed priority, discovered sites marker, tracked `!`). Show `PendingTravel` badge/HUD and continue/abandon controls.

#### TUI / ASCII presentation conventions (reference TUI parity)

The server sends terrain symbols and structured state; it does not require a particular glyph palette. The reference TUI's presentation (established by the TUI polish work and useful for third-party terminal/Gold-box clients) uses these conventions:

- **Local slice overlay priority** (`LocalScenePresenter.BuildSliceView`): start from `TerrainRows`; place lit `Lights` as `L` only on non-wall, non-void cells; overlay doors (secret undiscovered rendered as wall `#`; open `'`; locked `D`; unlocked/closed `+`), detected/triggered traps (`!` detected armed, `*` triggered, `x` disarmed; undetected and untriggered traps skipped), exits `>`, merchants `M`, NPCs `N`, loot `$`, party `@`, visible living enemies grouped by monster kind as sequential letters `a`, `b`, ... on the active slice (threat color by MaxHp band; selected target highlighted by an overlay/border without replacing its glyph), then client-local last-known unseen enemies as `?` (never on `@` or `#`). Connector glyphs (`<` up, `>` down, `=` ramp, `H` ladder, `^`/`v` ledge) and drop-off `:` come from the server display rows/vertical connectors; Pixel-tile modes (DawnLike 16x16, 0x72 DungeonTileset II 16x16, Kenney Micro Roguelike 8x8) map terrain symbols `T` forest, `^` hill, `~` water, `:` marsh, `,` rough to distinct tiles or readable glyph-fallback tiles and overlay target borders rather than replacing the underlying tile; Classic ASCII remains the default compact renderer. Public legend text: `@ party  N npc  M merchant  > exit/down  $ loot  + door  D locked  ' open  # wall  ! trap  * triggered  x disarmed  L light  ? last known  |  < up  = ramp  H ladder  ^/v ledge  : drop`.
- **Slice indicator**: show `Slice Z=<n> · Floor <ElevationFeet> ft · Ceiling <CeilingHeightFeet> ft`, plus layer range/count (`Layers Z=<LowestZ>..<HighestZ> (<LayerCount> total)`) when `LayerCount > 0` and `Light <CurrentLightLevel>` when present; list active-slice connectors from `VerticalConnectors[]` (`kind (glyph) at (x,y) -> Z=toZ`).
- **Overland glyphs**: revealed/visited tiles use road/water/terrain precedence: bridge `=`, water `~`, river `r`, highway `#`, road `-`, trail `:`, forest/wood/timber `"`, hills/crags/mountains/ridges `^`, marsh/moor/swamp `,`, tundra/frozen `` ` ``, otherwise `.`. Discovered sites: Settlement `S`, Camp `C`, Dungeon `D`, Ruin `R`, Cave `V`, Shrine `+`, Landmark `*`, custom/unknown `?`; party `@` overrides; tracked target `!` overrides site glyph. Fog: unexplored blocks blank; Revealed dim (e.g. grey); Visited full color. Overview mode downsamples whole map into the viewport with visited-over-revealed precedence and overlays discovered sites/party; Local mode centers party or camera override. Highlight selected-route cells (reference uses cyan background) without altering plain-text glyphs. Show local viewport bounds or overview scale plus legend (party, tracked `!`, site/terrain/road/fog, route preview).
- **Transitions and HUD**: emit explicit notices when entering a scene from overland, traveling between local scenes, and returning to overland (reference uses `TuiPresentationFeedback.DetectTransition`); HUD shows scene/overland mode, slice indicator, pending travel with `[Enter]` continue hint, tracked quest objective/location with expiry timing, current overland danger tier/home distance, rest/pending shared-time state, active purchased services (`ActiveServices[]`, remaining duration; dismissible via `DismissActiveServiceRequest`), participants/presence/network badge, and logs.
- **Inspector overlay (host-gated diagnostics)**: optional client overlay (reference default `F4`, rebindable) that fetches `GetRunDiagnosticsRequest` when enabled and when view/scene/position/clock changes, then renders an `INSPECTOR` section with run/theme/preset/generator, map dimensions/tile miles, party coordinates, tile biome/danger/road/water/river/bridge/elevation, region key/culture, fog/site/route counts, host seed/total/undiscovered/realized counts (`hidden (host only)` for non-host), local scene/layer/slice/focus/lighting/door/trap/connector stats, pending travel, combat/view mode. Never read hidden map/site data client-side for this; use only snapshots + diagnostics response.
- **State presentation**: show party statuses clearly (`Dying X/Y`, `Stable 0 HP`, `Unconscious 0 HP`, `Dead`), action economy (`Action N | Bonus N | Reaction N | Move N ft`), active effects/conditions/concentration, readied action/pending reaction prompt, shared-time proposal panel with voters/choices/deadline, and defeat summary noting "Defeat was NOT saved" with host retry/load/leave and non-host wait/leave options.

### 21.5 Action UX and validation tips

- **Build target pickers from authoritative lists**: `Combat.Combatants` for combat, `Npcs`/`Merchants` for interaction, `Doors` (discovered only) for door actions, `Traps` (detected, armed only) for disarm, `Exits` for travel, `Loot` for pickup, `Inventory`/`Equipped` for equip, `CastableSpells` for casting, `OptionActions` for options, `ShortRestSwapGroups`/`LongRestSwapGroups`/`WeaponMastery*` for rests. Never allow arbitrary content ids without server validation.
- **Previews should mirror server metadata** (spell range/targeting/area metadata, `TerrainCodes`, `AttackRangeFeet`, `GameCombatantSnapshotMessage` positions, encounter risk strings, rest option states), but always display server rejection messages and apply the returned snapshot. Do not implement hidden rules client-side that contradict server.
- **Multi-step flows**: dialogue choices/feedback, rest confirmation/votes, Ready trigger/payload pickers, reaction modal, level-up preview/commit, merchant refresh, creation previews, travel preview/confirm should be multi-step UI flows over the individual protocol messages; each step is a server round-trip or local preview using server responses.
- **Rest and vote UI**: show pending proposal panel from snapshot with voter statuses, planned choices (`HitDiceToSpend`, `ChoiceSummary`), `YesVotes`/`EligibleCount`, deadline from `ExpiresAtUtcTicks`; while pending, keep allowed actions available (snapshot, detail, journal, map, previews, chat, vote, cancel, save, leave, diagnostics) and disable blocked mutations.
- **Reaction modal**: when `Combat.Phase == AwaitingReaction` and you own `ReactorId`, block normal input and offer Accept/Pass; `PendingReaction.Summary`/`ReadiedPayloadSummary` explain the trigger. If not owner, show waiting indicator. Keep other non-blocking UI/chat available as desired.
- **Combat/action allowlists**: disable action/bonus/reaction buttons based on current actor, `Actions`/`BonusActions`/`Reactions`/`MovementFeet`, `AvailableBonusActions`, and `Phase`. Even if client allows, server rejects illegal actions with `Success=false`.
- **Overland travel**: always call `OverlandTravelPreviewRequest` and show pace comparison/risk before committing; on confirm call `OverlandTravelRequest`/`OverlandExploreRequest`; after response apply `Snapshot`/`Overland`, refresh map if needed, handle `EncounterTriggered`/`PendingTravel` by switching to local clearing/combat; show continue/abandon options when `PendingTravel != null` and not in combat.
- **Read-only/impaired states**: `PartyDefeated`/`PartyAllIncapacitated` lock normal actions; `IsDead`/0 HP shows status and blocks actions; `CanPrepareSpells` gates preparation; `InCombat` disables equipment/container/preparation/level-up/drop/attune (per handlers); handle these proactively in UI while still handling server rejection.

### 21.6 Co-op synchronization and polling

Because automatic peer snapshot pushes are limited (Section 8.2), independent clients wanting full co-op parity should:

- Apply every pushed `GameSnapshotResponse` (your observer-tailored state) and `GameChatMessageEvent`/`System` notice immediately.
- After completing your own action, use its response snapshot (and refresh detail/map/journal as needed). If the action response is non-broadcast (`OverlandActionResponse`, `DialogueStateResponse`, `QuestJournalResponse`, `GameInventoryActionResponse`, etc.), peers will not be notified automatically; send `GetGameSnapshotRequest` on a light periodic timer (for example every 1–2 seconds while active in co-op, or after sending/receiving chat/system notices) to keep peers reasonably current. Respect read-only presence rules (snapshot queries don't refresh activity) and avoid aggressive polling.
- In observer mode, the same polling/push loop applies; you may not send gameplay actions, only snapshots/diagnostics/chat whisper/history/presence/ping/leave.
- Watch `SessionParticipants` and `RecentLog`/system notices for joins/leaves/disconnects/reconnects/kicks/grace expiry and update roster UI even if other snapshots are delayed.

### 21.7 Testing your client against a server

1. Start server: `Engine.Server --bind 127.0.0.1 --port <port> --data-dir <temp> --content <Content dir>` (or let server locate `Content/`). Perform the Section 2.2 handshake: send `hello` as the first frame, expect a `welcome` map with matching revision/fingerprint/serverVersion and `limits.maxFrameBytes`, and verify normal traffic works only after `welcome`.
2. Verify framing/codec with `CreateProfileRequest`/`AuthenticateProfileRequest` then `PingRequest`; confirm request id match and `PingResponse` server ticks.
3. Verify handshake rejection and unknown DTO/frame behavior: send wrong revision/fingerprint, a pre-handshake normal request, malformed/oversized frames, and an idle connection without `hello`; expect a frozen `rejected` map with expected/received values plus connection close. After a valid handshake, send garbage/unknown type and expect `LobbyErrorEvent bad_message` or close; send an event DTO as request and expect `unsupported_message`.
4. Full solo loop: create profile → list packs (`endless-frontier`) → validate load order → create character (server-driven steps) → create lobby (procedural campaign) → assign character → ready → start → snapshot → move/search/door/hide/rest → travel/enter site/overland/combat/cast/use item/level-up/quest/dialogue/merchant/save/load.
5. Authored tutorial loop: use `watchtower-frontier` with starting quests; test dialogue, tracking, merchant, rests, save/load.
6. Co-op: two clients, create lobby + join by code/invite, stage characters, start, verify pushes (lobby/start/actions/chat), shared-time votes, spectators/whisper/join-after-start restrictions, disconnect/reconnect within 90s.
7. Visibility/hidden data: verify fog sparse map, route path filtering, undetected traps/secret doors, hidden enemy omission, owner-only hidden total, host-gated diagnostics seed/totals, spectator restrictions.
8. Wire compatibility: verify GUID strings, .NET ticks conversion, full type names, DTO array key order, dictionary maps, nulls for optional fields.

### 21.8 Common pitfalls

- Skipping or delaying the first-frame handshake, sending `WireMessage` traffic before `welcome`, retrying a rejected handshake on the same socket, or assuming localhost has a no-handshake bypass.
- Treating handshake `hello`/`welcome`/`rejected` as `WireMessage` arrays or `LobbyErrorEvent` DTOs; they are frozen string-keyed MessagePack maps with their own 64 KiB cap and no `RequestId`.
- Trusting the handshake as authentication/TLS or expecting it to bind `PlayerId`; it only checks protocol compatibility and diagnostics.
- Treating protocol DTOs as MessagePack maps or using property names on the wire; they are keyed arrays.
- Using binary UUID MessagePack extension instead of 36-char strings.
- Interpreting `*Ticks` as Unix milliseconds; they are .NET ticks.
- Correlating responses only by expected DTO type or assuming pushes have a non-empty RequestId.
- Using sender's own client snapshot for peers (server tailored pushes/requeries are authoritative; observer-specific hidden data differs).
- Treating undetected traps/secret doors from snapshot arrays as visible/known; treating omitted overland tiles as empty/passable.
- Sending `GameChatRequest` with `System` or expecting lobby chat event pushes (lobby chat is delivered via `LobbyStateUpdatedEvent`).
- Relying on unwired `GetVaultCharacterRequest` (use vault summaries/staging/import and the automatic or manual sync flow) or on automatic peer broadcast for non-action responses.
- Storing hotbars server-side or assuming `UseItemRequest` uses inventory `EntryId` instead of item content id.
- Forgetting that `LevelUpCharacterRequest`/`GameActionResponse` have no `Code` and that action failures still return a fresh snapshot.
- Ignoring `PendingSharedTimeAction` / `AwaitingReaction` (resulting in `shared_time_pending` or invalid action failures).

---

## 22. Protocol Maintenance & Source of Truth

### 22.1 Source files

| Area | Source |
|---|---|
| Framing, envelope, codec | `Engine.Protocol/ProtocolTransport.cs` (`MessageFraming`, `FrameTooLargeException`, `WireMessage`, `ProtocolPacketCodec`) |
| Protocol version, handshake codec, schema fingerprint | `Engine.Protocol/ProtocolHandshake.cs` (`HandshakeProtocol`, `HandshakeCodec`, `HandshakeHello`/`Welcome`/`Rejected`, `ProtocolHandshakeException`, `ProtocolAppVersion`), `Engine.Protocol/ProtocolSchema.cs` (`ProtocolVersion`, `ProtocolSchema`), `Engine.Protocol/ProtocolWireEnums.cs` |
| TCP server, binding, handshake gate, push routing | `Engine.Server/TcpGameServer.cs`, `Engine.Server/GameServerRuntime.cs` (`ServerOptions` handshake timeout/frame limits/log sink) |
| Request dispatch, handler behavior, snapshots, error codes | `Engine.Server/GameServerRuntime.cs` |
| Session save/autosave behavior | `Engine.Server/GameSession.cs`, `AutosaveCoordinator.cs`, `SaveManager.cs`, `ISaveManager.cs` |
| Lobby rules/service | `Engine.Server/LobbyService.cs`, `Engine.Core/Rules/LobbyRules.cs`, `Engine.Server/GameServerRuntime.cs` lobby handlers |
| Profiles/social/vault | `Engine.Server/SocialService.cs`, `CharacterVault.cs` |
| Content pack registry/load-order | `Engine.Server/PackRegistry.cs`, `Engine.Core/Content/ContentPackLoader.cs` |
| Character creation/repair | `Engine.Server/CharacterCreationService.cs` (legacy service), `Engine.Server/GameServerRuntime.cs` creation/repair handlers, `Engine.Core/Rules/CharacterCreationRules.cs`, `CreationPreviewMapper.cs`, `CharacterAuditRules.cs` |
| Scene projection | `Engine.Core/Rules/SceneProjection.cs`, `GameServerRuntime.BuildGameSnapshot` |
| Overland/travel/diagnostics | `Engine.Server/GameServerRuntime.cs` overland/diagnostics handlers, `Engine.Server/SessionWorldRuntime.cs`, `Engine.Core/Rules/OverlandTravelRules.cs` |
| Protocol DTOs | `Engine.Protocol/*Messages.cs` (all `[MessagePackObject]` types; this guide's catalog is generated from these) |
| Reference client behavior | `UI.TUI/GameServerClient.cs` (transparent handshake + `ProtocolHandshakeException`), `UI.TUI/Program.cs`, `UI.TUI/TuiRecovery.cs` |
| Decision records | `docs/adr/0004-messagepack-tcp-protocol.md`, `docs/adr/0006-network-protocol-schema.md`, `docs/adr/0011-...`, `docs/adr/0032-...`, `docs/adr/0033-...`, `docs/adr/0035-...`, etc. |

### 22.2 Keeping the guide accurate

Whenever `Engine.Protocol` or server dispatch changes:

1. Update `Engine.Protocol` DTOs (append keys rather than renumbering/removing; pre-release breaking changes still bump docs accordingly), wire enums, and server handlers/push rules. For any wire-visible contract change, bump `ProtocolVersion.Revision` (`ProtocolRevision`) and update the `SchemaFingerprint` expected value in protocol tests and this guide; do not change required frozen handshake key meanings without incrementing `bootstrap` and preserving v1 rejection parsing. Update `ProtocolWireEnums` whenever a wire-enum int contract in Section 19.1 changes; protocol tests verify it against the source enums.
2. Regenerate/re-verify the [Section 19](#19-wire-integer-enum-values--protocol-enums) integer contracts and [Section 20](#20-complete-message--type-catalog) catalog from the protocol DTOs (the catalog is a direct reflection of `[MessagePackObject]`/`[Key]` declarations; verify every new/renamed field, key, default and summary text). Handshake messages are intentionally excluded from the catalog; verify the frozen handshake Section 2.2 schema and revision/fingerprint values instead.
3. Update narrative sections/flows/error tables when behavior changes (especially request/response shapes, handshake/rejection behavior, error codes, push routing, visibility/hidden-data filtering, host gating, save schema, and defaults).
4. Update `docs/adr/0006-network-protocol-schema.md` addendum/decision records when the interaction model, transport, security, or wire conventions change; update `README.md` documentation list and related ADR/glossary entries.
5. Run verification: build/tests if code changed (protocol/docs-only changes still should keep build green), run `git diff --check`, and run `pwsh ./scripts/verify-protocol-docs.ps1` (also run by CI on Windows, Linux, and macOS). The script reflects over `Engine.Protocol` and verifies: complete DTO catalog keys/types/descriptions against source XML docs; wire enum tables and `ProtocolWireEnums` contracts against `Engine.Core`/`Engine.Server` enums; the request/response matrix against the `GameServerRuntime.HandleAsync` dispatch switch; frozen handshake bootstrap constants, message shapes, exclusions, and Section 2.2/17.4 documentation; `ProtocolVersion.Revision`/`ProtocolSchema.Fingerprint` consistency with the generator, `ProtocolHandshakeTests`, this guide, ADR 0006, and `GLOSSARY.md`; and Markdown tables, code fences, trailing whitespace, TOC anchors, and relative links across top-level docs (including the Modding & Content Authoring Guide and Engine API Reference). It exits non-zero with actionable diffs/missing entries on structural drift. Narrative behavior changes (error codes, push routing, defaults, visibility, flows) still require manual checklist review against this guide.

### 22.3 Scope boundaries & related documentation

- This guide is the canonical third-party client contract for the network protocol (issue #66). It is self-contained and does not require `Engine.Core` assembly references; use the field/key tables and flows here as the wire contract.
- **Latency compensation (decided in [#98](https://github.com/toddcarnes/3drpg/issues/98))**: client-side prediction/reconciliation and combat latency compensation are out of scope for 1.0. The protocol is server-authoritative, turn-oriented, and discrete-step (no real-time simulation tick or delta stream), so clients must not simulate unconfirmed gameplay state. Clients may locally interpolate/tween the presentation of server-confirmed positions/steps and camera/audio, treating snapshots as authoritative (see Section 1.4).
- **Documentation split (decided in [#98](https://github.com/toddcarnes/3drpg/issues/98))**: `#66` owns only the wire/client protocol contract. The [Modding & Content Authoring Guide](modding-guide.md) (#99) documents content-pack/JSON authoring, validation, compilation, procedural generator packs, and Mod Tool workflow status separately. The [Engine API Reference](api/README.md) (#100) is generated from XML documentation on the public `Engine.Core`/`Engine.Protocol`/`Engine.Server` C# API and verified by `scripts/generate-api-reference.ps1 -Check`. The protocol-guide drift verification script/CI step ([#101](https://github.com/toddcarnes/3drpg/issues/101)) is implemented by `scripts/verify-protocol-docs.ps1` and the CI `Verify protocol documentation` step (which also runs structural checks over top-level docs including the Modding & Content Authoring Guide and the Engine API Reference). Narrative behavior changes still rely on the Section 22.2 checklist; the script automates structural and contract drift checks.
- Procedural world content generation, campaign/mod authoring, Mod Tool UX, save file internal format, and SRD rules internals are outside this guide's contract except where their resulting wire fields/behaviors are documented above. Clients should use server snapshots/previews/exports rather than reimplementing engine internals.

---

*End of protocol guide. For protocol changes, keep this file, the `Engine.Protocol` DTO catalog, `ProtocolVersion.Revision`, and the schema fingerprint in sync; pre-1.0 connections require strict exact-match protocol revision and schema fingerprint handshake (Section 2.2), with no revision-range negotiation yet.*

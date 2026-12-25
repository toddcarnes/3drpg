# 0004: MessagePack over TCP for Network Protocol

## Status
Accepted (see Implementation Note)

## Context
Engine (server) ↔ UI (clients) communication needs:
- Low latency for combat (real-time feel in Godot)
- Cross-platform (Windows/macOS/Linux)
- MIT license compatible
- Versionable for future expansion
- Debuggable during development

Alternatives considered:
1. **JSON over WebSocket** - Human readable, standard, slight overhead
2. **Protocol Buffers** - Compact, schema-driven, requires code gen
3. **MessagePack over TCP (chosen)** - Compact binary JSON, no schema/code gen
4. **gRPC** - HTTP/2, streaming, heavy for game traffic

## Decision
**MessagePack over raw TCP** with length-prefixed framing.

**Message structure:**
```csharp
// Frame: [4-byte length][MessagePack bytes]
public interface IMessage { }

[MessagePackObject]
public record ClientHello(string ProtocolVersion, string ClientType, string? AuthToken) : IMessage;

[MessagePackObject]
public record ServerHello(string ProtocolVersion, string ServerId, int AssignedPlayerId) : IMessage;

[MessagePackObject]
public record PlayerAction(Guid ActionId, ActionType Type, object Payload) : IMessage;

[MessagePackObject]
public record StateDelta(Guid GameId, uint Tick, IReadOnlyList<EntityUpdate> Updates) : IMessage;
```

**Protocol versioning**: First message exchanges versions; incompatible versions disconnect.

**Reliability**: TCP handles ordering/retransmission. Application-level ack for critical actions (combat).

## Consequences

### Positive
- **No code generation**: Add `[MessagePackObject]` attribute; done
- **Compact**: ~50-80% smaller than JSON
- **Fast**: Zero-copy deserialization options; stream parsing
- **Schema evolution**: Unknown fields ignored; optional fields default
- **MIT compatible**: MessagePack-CSharp is MIT
- **Debuggable**: Can pretty-print MessagePack to JSON for logs

### Negative
- **Not human-readable on wire**: Need tooling to inspect (built dev proxy)
- **No built-in schema registry**: Discipline required for versioning
- **TCP head-of-line blocking**: One stalled packet blocks all (mitigated: small messages, separate channels for chat)

### Neutral
- Custom framing (length prefix) - simple, no HTTP overhead
- Client-side prediction needed for Godot (movement interpolation)
- TUI turn-based: latency irrelevant
- Protocol version in handshake enables gradual migration

## Implementation Note (2026-12-25)

The concrete message sketches above were superseded by the implemented `WireMessage` envelope and typed request/response DTO model documented in the Addendum to [0006](0006-network-protocol-schema.md). Length-prefixed framing remains `[4-byte big-endian length][MessagePack bytes]`.
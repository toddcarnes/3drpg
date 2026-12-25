# 0032: Multiplayer Communication & Presence

- **Status:** Accepted *(updates [0004](0004-messagepack-tcp-protocol.md) and [0016](0016-lobby-friends-vault-architecture.md))*
- **Date:** 2026-12-25
- **Context / Issue:** [Multiplayer Communication & Presence](https://github.com/toddcarnes/3drpg/issues/87)

## Context

Co-op play had lobby-only chat and no in-game communication or live connection visibility:

- Chat was limited to `LobbyChatRequest`/`LobbyStateMessage.RecentChat` in the lobby screen; there was no in-game Party/Whisper/System channel, no unread indicator, and no key-routed chat input.
- There was no latency/connection-quality indicator during play or lobby, no in-session roster with player presence, and no system notices for joins/leaves/disconnects/reconnects/kicks.
- Session presence was only implied by lobby `IsOnline`; idle/Away and disconnected-in-grace states were not visible to players, and reconnect UX relied solely on manual recovery menu actions.
- Privacy and role boundaries had to remain intact: Party chat is Player-role only, whispers are visible only to sender/recipient, spectators can whisper but not send/read Party chat, and blocks must prevent whispers without leaking block state.

Pre-release breaking protocol additions are authorized; no compatibility shims were added. Spectator/observer dashboard scope from earlier tickets is not redesigned here; observer clients receive presence/roster and read-only system notices and can open whisper chat.

## Decision

### 1. In-game chat channels and privacy

- New in-game channels: **Party** (visible/sendable by Player-role session participants only), **Whisper** (direct session participant to participant, visible only to sender and recipient in pushes and history), and **System** (server-authored notices for all session participants).
- `GameChatRequest` handles Party/Whisper sends; System sends are rejected. `GameChatMessageEvent` carries message id, game id, sender identity/role, channel, whisper recipient fields, sanitized text, game elapsed seconds, UTC timestamp, and `IsSystem`.
- Whisper targets resolve case-insensitively by display name among current session participants; ambiguous names return matching participants with id prefixes and send nothing; self-whispers are rejected; either-direction social blocks reject with a generic “Cannot whisper that player.” error.
- Party pushes go only to Player-role participants; whisper pushes go only to the recipient (sender receives the direct response); system notices broadcast to all session participants including spectators.
- Spectators are authorized for Ping, GetGameChat, GameChat (whisper only), and SetPresence; Party sends are rejected with `chat_rejected`.

### 2. Session-scoped chat store and moderation

- `SessionCommunicationStore` keeps capped in-memory history (200 messages) and per-game/per-sender rate limits (20 messages per rolling minute) keyed by `GameId`; history is cleared when the session ends and is never written to saves or profiles.
- Text is sanitized with the lobby chat rules (trim, strip disallowed control characters, 500-character max). History queries return only visible messages for the viewer’s role and identity.
- `GetGameChatRequest`/`GameChatHistoryResponse` replays visible history on join/resume; TUI deduplicates by message id.

### 3. Input and presentation UX

- Rebindable `KeyActions.OpenChat` (Shared/AllPlay, default `/`, no conflict with existing gameplay keys) opens a dedicated game chat prompt that captures typing until Enter sends or Esc/blank cancels; gameplay keys never leak into text.
- Slash commands: plain text or `/p` sends Party; `/w <display name> <text>` sends a Whisper (longest-matching participant name supports spaces); `/help` shows local command help; `/away` and `/back` set manual presence. Invalid commands/usage show local notices; server errors are shown without sending.
- Chat messages render inside the existing LOG panel with colored tags (`[Party]`, `[Whisper -> Name]`, `[Whisper from Name]`, `[System]`), message-id dedupe, and an unread count in the LOG header (observer uses SHARED LOG header). Incoming Party/Whisper messages from others increment unread; system notices and history replay do not. Opening chat clears unread. No extra panel height is added; compact/narrow layouts remain usable.

### 4. Presence, system notices, and roster

- Server-authoritative `PresenceTracker` derives Online (connected + non-read gameplay/chat activity within 5 minutes), Away (connected idle ≥5 minutes or manual `/away`; any real gameplay/chat action or `/back` clears), and Disconnected (offline within the 90-second rejoin grace). Reconnecting is a local TUI state during recovery attempts.
- Read-only requests (snapshots, journals, maps, previews, details, merchant/faction/level-up reads, chat history, lobby reads, ping, presence settings) do not refresh activity timestamps. `PresenceAwayThreshold` is configurable for tests.
- `GameSnapshotResponse.SessionParticipants` exposes participant id/name/role/presence/host flag; TUI shows compact SESSION roster lines in party and observer panels (actions fallback in narrow layouts). `LobbyMemberMessage.PresenceStatus` drives the lobby Status column; lobby/interaction state uses the same presence source.
- System notices cover session participant join (including in-game spectator joins), leave, disconnect (grace begins), reconnect, grace expiry/removal, kick, and host/session ended where deliverable. Away/Online transitions are silent in chat (roster/presence updates only), delivered through pushed snapshots/lobby updates (`LobbyStateChanged`).

### 5. Latency and connection quality

- `PingRequest`/`PingResponse` probes run every ~5 seconds from the TUI game/observer loop with a 3-second client timeout; client measures RTT locally. `Net: 42ms Good` badge appears in dashboard/observer/lobby headers with thresholds Good ≤100ms, Fair ≤250ms, Poor >250ms, Lost on timeout, and `Net: --` before first sample/`Reconnecting...` during recovery. Latency is never persisted.
- Lobby header latency is measured from the periodic `GetLobbyStateRequest` round-trip.

### 6. Reconnect/resume refinement

- `TuiRecovery` adds bounded auto-reconnect: when a game or lobby is active and credentials are available, retry connect + authenticate up to 3 times with 1s/2s/4s backoff (`AutoReconnectAttempts = 3`, `GetAutoReconnectDelay`), showing `Reconnecting... (attempt n/3)` and updating local Reconnecting state. Success refreshes the same session/lobby through the existing recovery resume path; failure falls back to the existing Connection Recovery menu. No infinite retry loop.

## Alternatives Considered

- **Reuse lobby chat store:** rejected because it mixes pre-game/in-game history and lacks session-scoped privacy/whisper filtering.
- **Persist chat in saves:** rejected; chat is ephemeral and would bloat snapshots/profiles and complicate retention/privacy.
- **Inline typing without a prompt:** rejected; conflicts with Enter/attack/pending-travel/continue-travel handling.
- **Client-derived presence only:** rejected; identity/role authorization and grace state belong on the server, while only local Reconnecting is client-only.
- **Unlimited auto-reconnect:** rejected; can leave players waiting on a dead server; bounded attempts preserve the manual recovery escape hatch.

## Consequences

- **Positive:** Co-op players get usable Party/Whisper/System chat with role/privacy/block enforcement, live presence and latency clarity in session/lobby/observer views, system visibility into membership/connection changes, and smooth short-outage recovery.
- **Trade-offs / Risks:** Breaking protocol additions (`GameChat*`, `GetGameChat*`, `SetPresenceRequest`, `GamePresenceUpdatedEvent`, `Ping*`, `GameSessionParticipantMessage`, snapshot key 34, lobby member key 13) and new server push event (`LobbyStateChanged`); no save schema change. Chat is in-memory only and capped (200 messages; system notices share the cap). Presence auto-away depends on the server idle monitor running (or explicit activity/refresh); Away/Online changes are roster-only by design.
- **Tests:** Protocol round-trips for chat/history/presence/ping/roster/lobby status; server tests for channel authorization, spectator behavior, whisper privacy/resolution/blocks, sanitization/length/rate limit, system notices (disconnect/reconnect/join/grace/leave), manual and auto Away, disconnect/reconnect presence, snapshots/lobby status; real-TCP party/whisper push and ping test; TUI tests for chat parsing/formatting, unread header, presence labels, latency quality badges, roster, keybinding/help, and bounded reconnect helpers. Full suites and Release build/content pipeline pass.

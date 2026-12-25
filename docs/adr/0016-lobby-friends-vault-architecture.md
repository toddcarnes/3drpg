# 0016: Lobby, Friends, Chat, and Character Vault Architecture

## Status
Accepted (updated by ADR 0032; see 2026-12-25 Addendum)

## Context
The Lobby System ticket (`#22`) covers pre-game coordination: lobby creation/joining, roles/readiness, chat, friends/presence/invites, and host start transition into a game session. It builds on ADR 0006/0007 (TCP MessagePack protocol, sessions/auth/reconnect, host authority), ADR 0008 (party/ownership/host override), ADR 0015 (server-side saves, host control, session restoration), and the character creation/progression/inventory/spellcasting rules (#24/#12/#11/#9). During grilling the scope expanded to include spectator mode (watch without party membership, follow any party member), a lobby-only chat role, and a server-level Character Vault enabling character creation before joining a campaign and reuse across campaigns with automatic versioned sync-back. Lobby/profile/vault data are server-side and separate from campaign save snapshots.

## Decision

### Architecture and state ownership
- **Pure `LobbyRules` in `Engine.Core`** validates/transitions lobby members, roles, readiness, host migration, visibility/join rules, settings, and invites; `Engine.Server` owns transient in-memory lobbies via `LobbyService`, persistent `FriendsService`/profile store, and the **Character Vault** store in server-level SQLite separate from per-save files.
- **Lobbies are in-memory and transient** (lost on server restart); `GameState`/`GameSession` is created only when the host starts the game. Friends/profiles/vault persist across restarts/logins in a server profile database. No external account/auth service.
- Engine.Server handles lobby/friends/chat/vault protocol additively under ADR 0006; game state sync after start uses normal HMAC snapshots/deltas and per-observer filtered views (#8/#10/#11/#12/#19).

### Player identity, profiles, and friends
- **Server-local persistent profiles**: stable PlayerId, unique username (3-24 chars, case-insensitive) + password (salted PBKDF2-SHA256 hash, never plaintext), display name, discriminator/friend tag, optional avatar/color, player preferences; validated/sanitized names; server admin can reset passwords/revoke profiles; ClientHello/ServerHello handshake authenticates username/password and issues short-lived internal session auth (never displayed to players). Traditional username/password chosen during TUI testing (2026-12-19) instead of long player-facing auth tokens; Tailscale/self-host friendly.
- **Friend system**: search by PlayerId/tag/friend code; symmetric requests accept/decline, pending/offline requests persisted and delivered on login; accept creates mutual friendship; removal unfriends both; friend/request caps and rate limits; block/mute prevents requests/invites/chat. Persistent friends/requests/blocks keyed by PlayerId.
- **Presence**: server-derived status (Online, InLobby, InGame, Spectating, Away/Appear-offline) from active connections/lobby/session membership, visible only to friends; no global online enumeration beyond public lobby info.
- **Lobby invites**: host/member invites friends respecting lobby visibility/capacity; invitee gets summary and accepts/declines as Player/Spectator/Lobby-only where capacity allows (full party can still join as observer/lobby-only); invites expire on lobby close/timeout/cancellation; public lobbies remain joinable without invites.

### Lobby lifecycle, roles, readiness, and host authority
- **Creation/visibility/join**: host-created lobby with name, settings, visibility Public / Friends-or-invite / Private+password, max Players (default `MaxPlayersPerGame` 6, configurable lower), spectator cap (separate configurable cap, default 8–16), optional content/mod packs/rule variants; unique `LobbyId` + short join code/invite token; public lobby browser lists summaries; join by id/code/invite/password with capacity/ban/state validation; empty lobbies auto-close; host can disband; no automated matchmaking.
- **Three roles**: **Player** (party member, max 6), **Spectator** (wants to watch), **Lobby-only** (stays in lobby chat, not in session). Members choose/switch roles before start within capacity/role rules; host is a Player and can transfer host role to another Player. Readiness applies only to Players; joining defaults Not Ready; settings changes affecting game reset readiness. Host can kick/ban from lobby (unless revoked); kicked member cannot rejoin that lobby.
- **Start**: host may start only when all current Players are Ready, config/scene/content valid, and party valid (1–6 active characters, each Player has one active character in multiplayer; extra owned characters in roster per #21). On start: validate, create `GameState`/`GameSession` + initial save (#19), transfer Player/Spectator connections into session, keep lobby alive in **InGame** state for Lobby-only/observer/chat; session host authority follows ADR 0007/0008.
- **Host departure**: if host leaves/disconnects pre-start, host role transfers to the longest-present remaining Player after the disconnect grace period (or voluntarily via transfer); if no Players remain, lobby auto-closes. No mid-game host transfer/ready logic here.

### Spectators, lobby-only members, and follow view
- **Spectators** transition from lobby into running session as read-only observers; they receive observer-filtered views (party-visible shared combat/exploration/progression state, visible scene/observer fog, public rolls/events/chat; no private per-owner inventories/notes/hidden exploration info; server rejects player actions). They can freely change `FollowCharacterId` at any time to follow any active party member (or party overview); server validates active party target and updates view/camera focus; follow target is presentation focus, not control. Spectators can leave/join in-progress watchable games, host can kick; cannot ready/start/block; not counted toward 6-player cap.
- **Lobby-only** members remain in the InGame lobby chat with each other/others still in lobby; can leave or switch to Spectator to watch in-progress game; cannot affect game; lobby auto-closes when empty. Role switching after start: Lobby-only -> Spectator allowed (observer rules); spectators/lobby-only cannot become Players after start (ownership/reconnect rules handle players); before start host/member role changes allowed within capacity.

### Chat
- Server-relayed structured channels: **Lobby** (all lobby members pre- and InGame), **Observer** (spectators + lobby-only), **Party/Session** (active players); optional future whispers/direct via same model.
- Plain text, server-stamped sender PlayerId/display name/role/channel/game-clock timestamp; length/rate limits, control-character sanitization, no files/rich media; bounded in-memory history (configurable last N per channel), not persisted into save snapshots; optional logging/ModTool moderation later; channel-restricted delivery (spectators never see private player chat/private info).
- Host/ModTool admin moderation: mute/unmute/kick; anti-spam rate limits; no global account bans beyond server admin profile/token controls.

### Session configuration, character staging, and start
- Host-editable lobby/session config: name/visibility/capacity/spectator cap, adventure/scene/starting area, allowed rule variants from prior tickets (milestone leveling, multiclassing, encumbrance, weightless coins, etc.), permitted content/mod packs (server/admin-allowed). Changing config resets readiness.
- Before start, Players create/select characters in lobby via Character Creation flow (#7/#24 and shared rules), manage owned characters/party per #21; staged char/party state is transient lobby state. On start, validated characters/party/config become new `GameState`/`GameSession` and initial save (#19). Loading an existing save restores a session directly via #19, bypassing lobby creation; host/players join normally. New-game lobby and save-load are separate entry paths.

### Character Vault and cross-campaign lifecycle
- **Server-level Character Vault** (server profile DB, separate from campaign saves): per stable PlayerId, multiple persistent characters; players create/view/edit/delete level-1+ characters before joining any campaign using existing creation/progression/inventory/spellcasting rules; vault persists across logins/campaigns; starting new game can create fresh character directly in vault.
- **Campaign copy-on-join**: selecting a vault character for a lobby/campaign copies it into a campaign-local character in `GameState` with owner mapped to PlayerId; the campaign save (#19) stores its copy; changes in play affect only that campaign; multiple different vault characters can be used in different campaigns. Optional import modes: linked (auto-sync), fork/campaign-only (no linkage), fresh/reset copy.
- **Automatic versioned sync-back**: vault characters are versioned (current snapshot + history/metadata); campaign copy records `vaultCharacterId` + base version. Debounced/transactional auto-sync runs at campaign save/autosave checkpoints and session end/shutdown: if vault character still at base version -> fast-forward to new vault version (preserving prior versions); if diverged (same character advanced/imported elsewhere) -> create a new vault branch/version/copy and notify player for conflict resolution, never silently overwrite. Vault writes are atomic in profile DB and never block game tick; vault write failure leaves campaign save authoritative with retry/dirty flag. No live cross-campaign shared state; no cross-server account service. Vault characters are not required for a campaign to function; campaign snapshot remains authoritative in-session.

### Lobby disconnect/reconnect and protocol
- **Disconnect/reconnect**: lobby member marked Offline on disconnect with role/seat/ready/selection reserved for configurable grace (default 60–120s); reconnect with same PlayerId/auth token restores membership/state; host migration after grace per above; expiry removes member/frees slot/closes empty lobby; offline removal by host/mod possible sooner. Lobby/chat memory lost on server restart; game sessions restored via #19, character vault persists.
- **Protocol (additive ADR 0006)**:
  - Lobby actions: `CreateLobby`, `JoinLobby`, `LeaveLobby`, `UpdateLobbySettings`, `SetLobbyRole`, `SetReady`, `SetFollowTarget`, `StartGame`, `KickMember`, `TransferHost`, `InviteToLobby`; events: `LobbyCreated/Joined/Closed`, `LobbyStateUpdated` (members/roles/ready/settings/status), `MemberJoined/Left/Kicked`, `HostChanged`, `LobbyStarted`/`GameRestored` session transfer, `OfflineGraceStarted/Expired`, structured error codes (full/kicked/not-ready/version/content/vault invalid).
  - Friends actions/events: `SendFriendRequest`, `RespondFriendRequest`, `RemoveFriend`, `BlockPlayer`, `ListFriends`, `RespondLobbyInvite`; `FriendListUpdated`, `FriendRequestReceived`, `PresenceUpdated`, `LobbyInviteReceived`; delivery only to involved players.
  - Vault actions/events: `ListVaultCharacters`, `CreateVaultCharacter`, `ImportVaultCharacter`/`ForkVaultCharacter`, `DeleteVaultCharacter`, `SyncVaultCharacter`, `GetVaultCharacter`; vault details private to owning PlayerId; lobby shows only selected public summary (name/species/class/level/owner).
  - Chat extends existing `ChatAction`/`ChatMessage` with channel enum (Lobby/Observer/Party) + server-stamped sender/role/time; delivery filtered by channel membership.
  - Lobby state has no `GameState` until start; lobby messages authenticated by Player token at handshake (no game HMAC secret yet); after start normal session `FullSnapshot`/`DeltaUpdate` HMAC sync and per-observer/spectator filtered views (#8/#10/#11/#12/#19).

## Relationships to earlier ADRs
- **ADR 0006**: additive typed lobby/friends/vault/chat messages; lobby auth via Player profile token; game HMAC starts with session.
- **ADR 0007/0008**: host authority, disconnect/reconnect, host migration pre-game; party/ownership/roster rules used in staging; one active character per player in multiplayer.
- **ADR 0015**: amended — characters also persist in the server-level Character Vault independent of campaign saves; campaign saves store campaign-local copies linked to vault id/base version; auto-sync writes updated copies back with versioning/conflict handling; save sessions remain authoritative in play.
- **ADR 0009–0014**: spectator observer views reuse per-observer filtering; lobby/vault character creation uses #24/#12/#11/#9/#25 rules; party formation #21; saves #19.
- **#24**: updated for Character Vault/Lobby creation entry point and campaign import copy.

## Consequences

### Positive
- Rich pre-game coordination: public/friends/invite lobbies, three roles, persistent friends/presence, chat channels, spectators following party members, lobby-only social space.
- Server-level Character Vault enables creating characters before joining and reusing them across campaigns with progress protection via versioned auto-sync and no silent overwrites.
- Local persistent profiles/friends/vault keep self-hosted/Tailscale architecture with no external dependencies.

### Negative
- More server persistence (profile DB: profiles, friends, blocks, vault versions/history) beyond per-save files; transactional vault sync/conflict resolution adds complexity.
- Spectator/observer views, role transitions, grace periods, and lobby InGame persistence add protocol/state-machine surface.
- Chat moderation/privacy/rate limits require ongoing policy choices.

### Neutral
- Full details and rationale are on the `#22` resolution comment.
- Lobbies remain transient across server restarts; vault/saves are the durable state.

## Addendum (#77 - Role-Aware Session Authority, Spectator Access & Leaving)

- **Session participants**: Running sessions track Player and Spectator participants separately; Lobby-only members are not session participants until they switch to Spectator in an InGame lobby. Late spectator joins and re-entry from an InGame lobby re-register the member on snapshot access.
- **Strict authorization**: Spectators may only request GetGameSnapshot, LeaveGameRequest, follow-target changes, and chat; all other game requests return not_a_player. Players control only the active-party character whose OwnerId matches their PlayerId (no first-character fallback): missing control returns no_controlled_character, and character management/detail requests may target only the caller's own active character (no host inventory override). Follow-target validation uses live session active-party character ids.
- **Observer TUI and lobby gating**: Lobby menus gate staging/readiness to Players, show Enter Game for Players, Watch Game for Spectators, and Switch to Spectator for Lobby-only members. The observer view shows an observer banner, party overview, optional followed-character focus, shared log, read-only pending-vote status, follow-target and stop-watching controls, with no gameplay commands; #77 does not add new hidden/LOS/fog filtering (owned by #71).
- **Leaving**: LeaveGameRequest is role-aware (host Save & Leave, Player Leave Session, Spectator Stop Watching). Leaving removes session membership immediately and updates/cancels pending votes like a disconnect; the session continues for remaining participants and ends only when the last participant leaves (LeaveGameResponse.SessionEnded), returning the TUI to the lobby when the session remains live.

## Addendum (#78 - Failure Recovery, Reconnect & Input Safety)

- **TUI connection recovery boundary**: Connection and request-timeout exceptions in menus or active play are caught by a central recovery boundary instead of terminating the client. The recovery panel offers Retry for active-game request timeouts while the socket appears alive, Reconnect & Resume, and Return to Main Menu; disconnect messaging explains that the server autosaves on disconnect. Return to Main Menu resets and disconnects the client, clears session UI state and in-memory credentials, and keeps the app running; unexpected non-connection errors also return to the menu without a fatal exit.
- **Reconnect flow**: The TUI retains username/password in memory only for the running app session and clears them on reset/quit. Reconnect reconnects TCP, re-authenticates the profile (never persisting or displaying credentials), server-side successful authentication clears offline state and calls lobby reconnect with broadcast lobby state, and the TUI refreshes lobby/session state before resuming the active player or observer view. If the disconnect grace expired or the lobby/session is gone, the TUI falls back to the main menu with a notice.
- **Structured pickers and profile search**: @GameCharacterDetailResponse@ now carries structured Weapon Mastery replace/learn candidates for the Long Rest swap pickers. In-game saving uses an owned-slot picker (current slot / existing slot / new slot with auto-generated safe ID and display-name validation) with no raw slot-ID prompt. Added @SearchProfilesRequest@/@ProfileSearchResponse@ backed by @SocialService.FindProfilesAsync@; Send Friend Request uses a name/friend-tag search and profile picker, and Remove Friend/Block Player use current-friend pickers. Non-gameplay free text (host/port, local paths, world seed, join code, chat, pack authoring metadata) remains validated text.
- **Input safety**: Shared validated retry helpers cover ability-score parsing (exact six values, standard-array/point-buy constraints mirrored client-side), background increases, save display names, range-aware integer prompts for ports/quantities/lobby capacities, and existing seed/options loops, so malformed input never throws.

## Addendum (2026-12-25 — Implemented Auth, Protocol & Session Chat Reconciliation)

- **Session chat/presence (#87)**: ADR 0032 implements session-scoped Party/Whisper/System chat plus server-authoritative presence (`Online`/`Away`/`Disconnected`) and system notices, superseding the "optional future whispers/direct" note above. Lobby chat channels remain Lobby/Observer/Party as implemented.
- **Auth/protocol**: implemented authentication is username/password via `CreateProfileRequest`/`AuthenticateProfileRequest` (PBKDF2-SHA256 password hashes stored server-side), returning `PlayerId`; there is no `ClientHello`/`ServerHello` handshake, short-lived auth token, per-session HMAC, or signed `FullSnapshot`/`DeltaUpdate` stream. Lobby and session traffic uses the typed request/response DTO envelope documented in the Addendum to ADR 0006.

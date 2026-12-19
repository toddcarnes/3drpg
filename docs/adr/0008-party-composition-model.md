# 0008: Party Composition Model

## Status
Accepted

## Context
The engine must support solo play, where one human drives a Gold Box-style party of adventurers, and co-op multiplayer, where each connected human controls one character. Both modes share the same server model (ADR 0001). #7 Character Creation Flow originally assumed one character per player and auto-added each finished character to the party, which leaves no room for reserve characters or swapping. The model has to answer who controls characters, what the party owns, when membership can change, and where those rules live.

Alternatives considered:
1. **One character per human, no roster** - a party is just the connected players' characters.
2. **Shared co-op pool** - any connected player can add, remove, or swap any character.
3. **Host-only management** - only the host manages party membership; players just pilot assigned characters.
4. **Mode-dependent control with roster and ownership (chosen)** - one model that serves solo and multiplayer.

## Decision
- **Party shape**: an ordered **Active Party** of at most 6 characters (index 0 is the front of the marching order) plus an unbounded **Roster** of every character in the session, active included. The party owns no resources: HP, spell slots, gear, and currency live on `Character`, and party-wide effects are computed over active members by rules functions.
- **Control and ownership**: every character has an Owner (its creator; in solo the solo human owns every character). In solo the human controls every active character. In multiplayer each connected human controls one active character; only the owner or the host may add, remove, swap, or reorder characters, and the host may manage any character. No deletion or ownership transfer.
- **Operations**: AddToActive, RemoveFromActive (bench), SwapActive, and ReorderActive. Allowed only outside active combat, with no time or location cost. The active list is dense and ordered: adding appends, removal shifts later members forward, swapping replaces the occupant in place, reordering moves a member within 0..count-1.
- **Creation placement**: a finished character is saved immediately and added to the roster; it is auto-added to the active party when a seat is free (< 6) and either play is solo or the owner has no active character. Otherwise it stays in the roster. Creation is never blocked by party capacity.
- **Benched characters** are frozen in stasis: no healing, rest recovery, hit-die or spell-slot refresh, and no XP while in the roster. Dead characters are not auto-benched. Disconnect/reconnect follows ADR 0007 unchanged: the character stays active and frozen, skip turns, and can be benched by host or owner outside combat; reconnect resumes the character or allows swapping in another owned roster character.
- **Rules location**: `PartyRules` pure functions in Engine.Core validate all structural and ownership/host rules; Engine.Protocol defines typed MessagePack party actions, a `PartyUpdated` session broadcast, and a rejection message; Engine.Server's `PartyService` resolves the requester, blocks operations during combat, delegates to Engine.Core, persists via `ISaveManager`, and broadcasts updates. Party state lives in `GameState`.

## Consequences

### Positive
- Solo supports a full party of up to 6 and multiplayer shares the same rules with one active character per human.
- Ownership/host checks are pure and testable with the rest of the rules (ADR 0003); party mechanics do not leak into character-owned resources.
- Frozen benching removes ambiguity about healing or gaining XP while inactive.

### Negative
- Persistence and protocol must store per-character ownership and the ordered active list; every membership change needs a save and broadcast.
- Players in multiplayer can only have one active character at a time; additional characters wait in the roster.

### Neutral
- Active cap 6 matches `MaxPlayersPerGame` in ADR 0007; the roster has no fixed cap.
- Full rationale and protocol details are on the ticket #21 resolution comment.

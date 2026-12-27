# 0047: Leave Without Saving and Discard-on-Exit

- **Status:** Accepted *(updates [0015](0015-save-load-system-architecture.md) and [0016](0016-lobby-friends-vault-architecture.md))*
- **Date:** 2026-12-27
- **Context / Issue:** #175 (part of #16)

## Context

The host/solo Leave Game dialog only offered **Save & Leave** or **Cancel**. Players wanted an explicit way to abandon pending progress without saving, guarded by an "Are you sure?" warning. Simply omitting the manual `SaveGameRequest` was insufficient because `LeaveGameRequest` already shuts down the ending session by flushing any pending autosave snapshot and syncing vault characters. The game also autosaves periodically and at certain events, so "without saving" must mean “do not write pending progress at exit”, not “roll back previously written autosaves”.

## Decision

- The host/solo TUI Leave Game menu offers **Save & Leave**, **Leave Without Saving**, and **Cancel**, with Save & Leave remaining the default/first option.
- Choosing **Leave Without Saving** displays a confirmation warning explaining that leaving ends the session for all players and that changes since the last autosave or manual save will be discarded. The confirmation defaults safely to **Cancel**.
- `LeaveGameRequest` gains an additive optional `bool SkipSave` key (`[Key(2)]`, default `false`). `LeaveGameRequest.SkipSave = true` on a leave that ends the session causes the server to:
  - discard any pending autosave snapshot rather than flushing it during shutdown,
  - skip the session-end vault character sync,
  - preserve all already-written save and autosave generations unchanged.
- `SkipSave = false`/omitted preserves existing behavior (`Save & Leave`, normal host/last-participant leave). Non-host guest leave behavior is unchanged because the session continues and only the host owns the active save; `SkipSave` has no extra effect there.
- `GameSession`/`AutosaveCoordinator` expose internal discard-and-shutdown paths used by `HandleLeaveGameAsync`; the public `ShutdownAsync`/`DisposeAsync` behavior still flushes pending autosaves.
- Protocol revision bumps to **3** with the updated schema fingerprint for the DTO key addition.

## Alternatives Considered

- **Only add a TUI option without a server flag:** rejected; `ShutdownAsync` would still flush the pending autosave on leave, contradicting the choice.
- **Roll back to the previous save generation on leave without saving:** rejected; the game already writes autosaves during play, so rolling back would unpredictably discard checkpoints the player was relying on and conflate “don't save on exit” with save-scumming.
- **Ask only `y/N` instead of a dialog:** rejected; the request called for an explicit warning dialog, and a safe default Cancel option makes accidental loss less likely.
- **Block leaving without saving in co-op:** rejected; the host's leave ends the session for everyone, and the warning states that clearly; guests continue to use normal Leave Session.

## Consequences

- **Positive:** players can abandon pending progress deliberately; pending autosave is not silently persisted on exit; previous saves remain available; warning copy makes session-wide impact clear.
- **Trade-offs / Risks:** progress may already have been autosaved before the choice, so the warning refers precisely to changes since the last autosave/manual save; every client/server pair must update together due to protocol revision 3.
- **Tests / Verification:** server tests verify pending autosave discard on `SkipSave=true` versus normal flush on omitted/false; integration tests cover leave menu choices, confirmation ordering/warning copy, and request construction; protocol round-trip tests cover `SkipSave`; protocol guide/API reference/GLOSSARY/ADR updated; `verify-protocol-docs.ps1` validates revision/fingerprint consistency.

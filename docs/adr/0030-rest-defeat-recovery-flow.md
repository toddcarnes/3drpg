# 0030: Rest, Defeat & Recovery Flow

- **Status:** Accepted *(updates [0011](0011-exploration-system-architecture.md) and [0015](0015-save-load-system-architecture.md))*
- **Date:** 2026-12-25
- **Context / Issue:** [Rest, Defeat & Recovery Flow](https://github.com/toddcarnes/3drpg/issues/85)

## Context

Rests and defeat recovery worked mechanically but were not transparent or player-safe:

- Short Rest asked for a raw Hit Die count before any preview and only allowed the initiating character to spend dice, while completion restored features/slots for the whole party.
- Long Rest completed instantly without confirmation, did not show time passage/cooldown/interruption rules, lacked party-wide previews, and only the initiator could change prepared spells or swap Weapon Mastery during a shared rest. The weapon-mastery picker already showed names/properties but swap previews were absent.
- Party defeat offered only View Character Sheet / Return to Main Menu; returning did not leave the session, while the defeated state could be flushed by autosave/disconnect/shutdown over the latest checkpoint. Stable/dead status was not consistently exposed outside combat, and co-op clients could be shown a misleading "Your character is Stable" panel.
- Stable recovery existed server-side (`ExplorationRecoverStableRequest`) but was only reachable in the all-party-at-0-HP panel, not as a recovery action for a stable character whose allies could still act.

Pre-release breaking changes are authorized; the rest request shape was replaced instead of adding compatibility fields. Hide/LOS/surprise remain owned by #71.

## Decision

### 1. Atomic rests with server-authoritative metadata

Rests remain single-request atomic (`StartRest -> advance clock -> CompleteRest`) and preserve the existing shared-time voting, timeout, cancel, and disconnect behavior. `ExplorationRules` now exposes its duration/cooldown constants plus `IsPartyDefeated`, `IsPartyAllIncapacitated`, and `GetNextLongRestAvailableSeconds`.

`GameSnapshotResponse.Rest` (`GameRestStatusMessage`) exposes active-rest state, last/next Long Rest availability, and the 16-hour cooldown; `PartyDefeated` and `PartyAllIncapacitated` expose authoritative party state. Active rest state is shown in the HUD if present, but no new mid-rest interruption triggers are simulated. Rest confirmation panels display the SRD interruption/resume rules so consequences are explicit.

### 2. Short Rest: transparent dice preview and party-wide allocation

`ExplorationRestRequest` now carries `RestCharacterChoiceMessage[] CharacterChoices` (breaking replacement of the single-character fields) with `CharacterId`, `HitDiceToSpend`, `PreparedSpellIds`, and `SwapOutWeaponMasteryId`/`SwapInWeaponMasteryId`.

- The TUI shows a per-character picker with remaining Hit Dice, die size, CON modifier, per-die minimum (min 1), total healing range, projected HP cap, and post-rest dice count, followed by a confirmation panel showing clock +1h, selected dice, party resource recharges, and interruption rules.
- Solo/owning player configurations walk every living active character controlled by that player. In co-op the initiator sets their own character's dice; each approving voter chooses their own character's dice when pressing `Y` (Esc cancels the vote), and the pending-vote panel shows planned choices.
- `VoteSharedTimeActionRequest` adds `CharacterChoices` for voter-owned allocations. The server validates ownership, active membership, consciousness, duplicate choices, and remaining dice before accepting an approval; rejection/cancel/timeout spend nothing.
- On approval, dice are spent sequentially per character and the completion message reports each character's per-die roll/HP gain, HP before -> after, and Hit Dice remaining.

### 3. Long Rest: full pre-flight, per-voter personal choices, valid pickers

The Rest menu is a **Rest & Recovery** menu; the separate `Long Rest + Swap Weapon Mastery` entry is merged into the Long Rest flow. Short/Long Rest entries are disabled with reasons (combat, dead/unconscious, active rest, 16-hour cooldown), and Long Rest availability is annotated from snapshot metadata.

- Solo/owning players configure prepared spells and an optional Weapon Mastery swap for every living controlled character. Pickers use `Name (MasteryProperty)` labels from server options; confirmation shows explicit `Old -> New` mastery changes and prepared-spell changes.
- Co-op initiators configure their own choices; approving voters configure their own character's prepared spells/swap and send them with the vote. All approved personal choices are validated and applied atomically with the rest.
- The confirmation panel shows clock before -> after (+8h, plus 1d4h per Stable 0-HP member woken), 16-hour cooldown, per-member effects (living: HP to max, all Hit Dice restored, spell slots/features restored, Exhaustion -1; dead unchanged; Stable 0-HP: wakes at 1 HP after 1d4h and skips Long-Rest benefits while at 0 HP), personal choices, interruption/resume rules, and co-op vote behavior.
- Long Rest autosave behavior is unchanged.

### 4. Downed/stable/dead status and stable recovery

`GamePartyMemberSnapshotMessage` adds `IsStable`, `DeathSaveSuccesses`, and `DeathSaveFailures`; `GameCharacterDetailResponse` adds the same fields. The TUI exposes explicit statuses (`Dying X/Y` in combat, `Stable 0 HP`, `Unconscious 0 HP`, `Dead`) across party HUD/narrow strip, observer/co-op party panel, combatant lines, and the character sheet.

- The blocking recovery/defeat panel only appears when `PartyAllIncapacitated` is true (no active-party member can act); conscious allies are never locked out. If not all members are dead, the panel lists member statuses and offers **Wait to Regain Consciousness (1d4h)** for the controlled Stable 0-HP character, plus character sheet/leave.
- The Rest & Recovery menu also offers **Wait to Regain Consciousness (1d4h)** whenever the controlled character is Stable at 0 HP out of combat (for example in co-op while allies act), with a confirmation showing 1d4 hours and HP 0 -> 1. No new keybinding was added.
- Dead players get clear "dead - cannot act" action errors and can still vote/watch; stable/dead eligible voters remain counted in shared-time votes per ADR 0011 but submit no personal rest choices.

### 5. Defeat is checkpoint-safe and never persisted

Defeat means all active-party members are dead (`ExplorationRules.IsPartyDefeated`).

- `GameSession.SetState` detects the transition into combat and persists the living pre-combat state synchronously as a checkpoint autosave, then suppresses any defeated-state autosave. When a state becomes defeated, pending autosaves are cleared, dirty/triggered/periodic/flush/disconnect/shutdown paths skip writing, and `SaveAsync` rejects with `SaveErrorCode.Unavailable`. `SaveGameRequest` also returns structured `party_defeated` so the latest pre-defeat checkpoint remains intact.
- The Party Defeated panel shows scene/clock, per-character statuses, latest checkpoint slot/name/type/time/playtime, and an explicit "Defeat was NOT saved" notice. Dead state still exposes View Character Sheet.
- Solo/host options: **Retry from Last Save** (cleanly leave/unlock the session, then reload the newest non-corrupt checkpoint), **Load Other Save...** (cleanly leave then open the existing save browser), **View Character Sheet**, **Return to Main Menu** (confirmation, ends session for everyone). In co-op the host's Retry/Load ends the old session for all players and uses the existing co-op Resume Lobby flow so friends can rejoin; solo resumes directly.
- Non-host co-op players see the defeat summary with "Waiting for the host...", View Character Sheet, and Leave Session; interactive clients poll the session and return to the main menu with a session-ended notice if the host ends/reloads. `LeaveGameRequest` from the host now ends the session for all participants and closes the lobby mapping, fixing host-leave session leaks and unlocking the save slot.

## Consequences

- **Positive:** Rests are transparent and safe, previews match server rules, party-wide Hit Dice and personal Long-Rest choices work atomically in co-op, defeat can no longer overwrite the checkpoint, recovery paths are clear and testable, and downed/stable/dead state is visible everywhere.
- **Trade-offs / Risks:** Breaking protocol changes (`RestCharacterChoiceMessage`, `ExplorationRestRequest` keys 3+ replaced, `VoteSharedTimeActionRequest` key 4, pending-voter keys 3-4, snapshot keys 30-32, party member keys 22-24, character detail keys 65-67, `SaveErrorCode.Unavailable`). Checkpoint autosave happens synchronously on entering combat (one extra file write). Active-rest interruption/resume remains rule-layer only; no mid-rest trigger simulation was added. Stable 0-HP characters still skip Long-Rest benefits while at 0 HP (wake via 1d4 hours).
- **Tests:** Core helper tests; server tests for party-wide Hit Dice validation/rolls, per-voter Long-Rest choices and rest metadata/cooldown, defeat save suppression/checkpoint retention/manual-save rejection/host-leave session end, and GameSession defeat suppression; integration tests cover previews/availability/confirmations/statuses/defeat summary/pending-vote choice summaries and real-TCP rest flows. Full suites and Release build/content pipeline pass.

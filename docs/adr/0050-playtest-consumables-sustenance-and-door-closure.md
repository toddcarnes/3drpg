# 0050: Playtest Consumable Sustenance and Door Closure Contracts

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issues:** Playtest reports #198 and #199 (part of #16)

## Context

Playtesting found two gaps in exploration usability: waterskins were not classified as usable and rations had no observable effect beyond being removed from inventory, while doors could be opened with `E` but closing was not presented as a reliable contextual toggle and lacked authoritative closure validation (already-closed state, undiscovered secrets, and blocked doorways). These changes affect content metadata, server-authoritative item effects, and exploration/combat door rules.

## Decision

### 1. Consumable sustenance model (#198)

- Water and food consumables advertise structured effect tokens in content: `waterskin` carries `consumable:water` + `hydration:8h`; `rations` carries `consumable:food` + `nourishment:16h`. `ClassifyUsableItem` treats `consumable:*` tokens (and known waterskin/ration ids) as directly usable non-enemy items, so they appear in Use Item (`U`), Inventory, and Hotbar flows.
- New base conditions `hydrated` (`Hydrated`) and `nourished` (`Well Fed`) provide display metadata for persisted `ActiveEffect` entries. They carry no combat condition mechanics; they are visible survival states in character detail/sheet and snapshot party effects.
- Server-authoritative Use Item behavior:
  - **Waterskin**: consumes 1 waterskin (`Quantity` decrement), removes 1 Exhaustion level (minimum 0), refreshes a single `hydrated` effect (8 hours, `ExplorationClock` boundary), and logs the result including remaining count.
  - **Rations**: consumes 1 ration, raises Temporary HP to at least 2 (non-stacking via `Math.Max`), refreshes a single `nourished` effect (16 hours), and logs the result including remaining count.
  - Combatant state mirrors updated character ActiveEffects/TempHp/Exhaustion when used during combat. Long Rest clears `hydrated`/`nourished` effects.
- Item UI shows explicit usability lines and action labels: `Drink Water` / `Eat Ration`, effect summaries in item detail and use prompts, and disabled reasons (`Out of stock.`, offensive-in-exploration, or not usable). Using when stock is exhausted returns a clear server "does not have" error. Consumables are self-targeted and skip party-target prompts.

### 2. Door closure and contextual E interaction (#199)

- `ExplorationRules.CloseDoor(GameState, GameContent, string)` validates that the scene/door exists, secret doors are discovered, the door is currently open (`The door is already closed.` for repeated close), and no party member position or active combatant occupies the door tile. `OpenDoor` rejects already-open doors. The legacy `CloseDoor(state, doorId)` overload retains the open-state guard.
- The server exploration door handler uses the content-aware close validation, also rejects closure when a generated/authored NPC or merchant occupies the doorway, persists scene mutations, logs `Opened the door.` / `Closed the door.`, and requests autosave after successful pick/bash/pry/open/close actions. Combat Utilize door closure rejects a door tile occupied by a combatant.
- TUI contextual `E` directly opens an unlocked closed door or closes an open door, while locked doors retain the explicit `Pick lock / Pry with Smith's Tools / Bash door / Cancel` menu. Door state labels show `open`, `closed`, or `locked (DC X)` consistently in exploration and combat utilize lists.

## Alternatives Considered

- **Add a full hunger/thirst subsystem with periodic exhaustion penalties:** rejected for this batch; timed visible sustenance states plus immediate exhaustion/temp-HP effects solve the no-op problem without adding routine micromanagement or new save fields.
- **Waterskin charges (4 pints per skin):** deferred; one waterskin item represents a usable water portion and quantity decrement is already visible/persisted. Charges/canteen refilling can be added later without changing the use contract.
- **Silently allow closing doors on occupied tiles:** rejected; door tiles are passable only while open, so closing on an occupant would trap/overlap entities and contradict grid blocking rules.
- **Keep menu on every door interaction:** rejected; contextual toggle matches player expectation from the playtest report and still preserves explicit locked-door actions.

## Consequences

- **Positive:** waterskins and rations are usable through all existing item flows with server-authoritative visible state/log feedback; doors open and close contextually and cannot trap occupants; hidden/undiscovered doors remain protected; repeated open/close and invalid states return clear feedback.
- **Trade-offs / Risks:** Sustenance effects use `ExplorationClock` duration metadata but currently clear on Long Rest rather than expiring on a wall-clock timer; future timed-effect clock expiry work can generalize this. Content condition counts increase to 17; API reference adds the new `CloseDoor` overload. No protocol revision or save schema change is required.
- **Tests / Verification:** Core tests cover close validation/reopen, combat doorway blocking, Long Rest cleansing, and content condition counts; Server tests cover waterskin/ration effects, depletion feedback, and door open/close/blocked/reopen/logging; Integration/TUI tests cover contextual E door actions and consumable usability/action/detail/out-of-stock presentation; ContentPipeline validation and API/protocol doc checks run in CI.

# 0029: Combat Action Wiring and Feedback Parity

- **Status:** Accepted *(updates [0009](0009-combat-engine-architecture.md))*
- **Date:** 2026-12-24
- **Context / Issue:** [Combat Action Suite & Feedback Parity](https://github.com/toddcarnes/3drpg/issues/84); split follow-up [#92](https://github.com/toddcarnes/3drpg/issues/92)

## Context

`CombatRules` already supported Attack, CastSpell, Dash, Disengage, Dodge, Help, Grapple, Shove, and Move, but the TUI/server wiring had gaps: Help was not reachable from `CombatSpecialActionRequest` or the combat action menu; the TUI never sent `CombatCastSpellRequest.SlotLevel`; spell options carried no unsupported/reason or numeric range/targeting metadata; spell targeting had no range validation while weapon attacks did; combat panels omitted Reactions and showed misleading Disengage/Dodge descriptions; and there were no pre-move/range previews. Area/multi-target spell resolution and the missing Ready/Search/Study/Utilize/reaction/opportunity-attack mechanics were split into #92 during grilling to keep #84 focused on wiring/feedback parity.

Pre-release breaking changes are authorized (protocol additions are included); no compatibility shims were added. Hide/LOS/surprise stay with #71.

## Decision

### 1. Help action wiring and ally targeting

`CombatSpecialActionRequest` accepts `Action = "help"` mapped to `CombatActionKind.Help`. `CombatRules.ResolveHelp` now rejects self-targeting (`Help requires an ally other than yourself.`). The TUI combat actions menu always lists `Help Ally`, disabled with a reason when no living same-team ally exists; selecting it opens an ally picker (HP/AC/status) and sends the chosen combatant id. Shove/Grapple remain target-dependent.

### 2. Upcast slot selection

After selecting a leveled spell in combat or exploration, the TUI shows a `Cast at slot level` picker listing every slot level `>= spell.Level` with remaining slots (lowest first/default, higher levels marked `upcast`, remaining counts shown, Esc cancels). Cantrips skip the picker and send `SlotLevel = null`. If no usable slot remains, the TUI refuses client-side with a clear message before sending; the server still validates the chosen slot.

### 3. Unsupported spell presentation

`GameSpellOptionMessage` gains `Unsupported` and `UnsupportedReason` (populated from spell mechanics). The Cast Spell picker shows unsupported prepared spells as disabled `Name [Unsupported]` entries with the reason appended/in details so they cannot be submitted; the spellbook marks them and shows the reason. The server remains the authority/backstop.

### 4. Server-side spell range validation and metadata

`CombatRules.ResolveCastSpell` validates spell range using existing spell range data before spending allowances:
- `Self` → self or same-team ally only;
- `Touch` → 5 ft;
- `Feet` → `ChebyshevDistance × 5 <= value`;
- `Miles` → `value × 5280` ft;
- `Sight`/`Unlimited`/`Special` → no distance cap.
Violations fail with clear messages (`Spell target is out of range (X ft > Y ft).` / `Spell can only target self or an ally.`). `GameSpellOptionMessage` adds `RangeKind`, `RangeFeet`, `TargetingKind`, `AreaShape`, and `AreaSizeFeet` so the client preview reflects server authority.

### 5. Tactical preview and combat feedback

- A new rebindable **Combat Tactical Preview** action (default `H`, combat context) opens a panel built by pure `CombatTacticalPreview` helpers showing: actor action economy, ally/enemy distances, selected-target attack range verdict, reachable destination cells (Chebyshev 5 ft per square, destination terrain blocking/difficult cost x2, occupied cells, simple route preview with crossing warnings), and nearby blocked/occupied cells.
- `GameSnapshotResponse.TerrainCodes` exposes active-slice movement codes (`.`, `~` difficult, `#` blocked) and `GameCombatantSnapshotMessage.AttackRangeFeet` exposes best weapon/monster attack range so previews match server mechanics.
- The dashboard TARGET line shows distance and the controlled character's attack-range verdict; the Cast Spell details show targeting/area metadata and (for enemy-target spells) the range verdict against the selected enemy. Cover is **not** previewed because cover is not modeled in `CombatRules`.
- Combat ACTIONS panel shows `Action N | Bonus N | Reaction N | Move N ft`; existing status tags remain in initiative/active/target lines.
- Descriptions match current behavior: Dodge says attacks against you have Disadvantage (no unimplemented Dexterity-save claim); Disengage/Cunning Disengage state that opportunity attacks are not yet modeled (forward pointer to #92); Help describes granting an ally Advantage.

### 6. Explicit deferrals

Area/multi-target spell resolution (`Area`/`MultipleCreatures` etc.) remains single-target in #84; the picker shows targeting/shape/range info and states that area/multi-target spells currently resolve against one target. Real area/multi-target targeting, Ready, Search, Study, Utilize, reaction windows, and opportunity attacks are owned by #92. Hide/LOS/surprise stay with #71.

## Consequences

- **Positive:** Help is usable and safely targeted; players can upcast and see unsupported spells with reasons; spell range is enforced consistently and previews are truthful without fabricating cover; combat economy/status and target range feedback are visible; pure helper + server tests cover the new metadata.
- **Trade-offs / Risks:** Breaking protocol additions (`GameSpellOptionMessage` keys 13–19, `GameCombatantSnapshotMessage` key 29, `GameSnapshotResponse` key 29) and added terrain-code payload per snapshot; spell range enforcement can reject previously allowed long-range casts; unsupported spells appear disabled in the picker; area spells remain single-target until #92.
- **Tests:** Core combat rules tests cover Help self/ally behavior and spell range enforcement; protocol round-trip tests cover new metadata; integration tests cover helper slot/range/movement/description logic and a real-TCP wizard session verifying spell metadata, TerrainCodes/AttackRangeFeet, Help success/failure, out-of-range rejection, and upcast slot consumption.

## Addendum (#92 — Deferred Items Delivered)

The explicit deferrals above (area/multi-target spell resolution, Ready, Search, Study, Utilize, reaction windows, and opportunity attacks) are implemented in [ADR 0033](0033-combat-actions-reactions-opportunity-attacks.md). Disengage/Cunning Disengage descriptions now state that movement does not provoke Opportunity Attacks; spell pickers show max-target caps and area origin/direction previews instead of the single-target limitation notice.

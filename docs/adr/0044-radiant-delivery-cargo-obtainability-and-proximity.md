# 0044: Radiant Delivery Cargo, Obtainability & Proximity

- **Status:** Accepted
- **Date:** 2026-12-26
- **Context / Issue:** [Delivery quests never grant required cargo items](https://github.com/toddcarnes/3drpg/issues/133)

## Context

Delivery templates previously declared only prose delivery objectives. They could complete by interacting with the recipient without carrying anything, and quest cargo items/manifest satchels did not exist. The delivery feature needed a content-driven cargo contract covering pre-supplied courier cargo, procure-and-deliver, and hunt-and-deliver, while keeping generated targets reachable and deterministic.

## Decision

### 1. Cargo contract

- `QuestTemplateObjective` and persisted `RadiantQuestObjectiveState` carry `deliveryItemId`, `deliveryQuantity`, `deliveryGrantOnAccept`, and `deliverySource` (`courier`, `craft`, `buy`, `hunt`). `quest-template.schema.json` restricts the values and ContentPipeline validates all Deliver objectives.
- `courier` requires `deliveryGrantOnAccept=true`: accepting the quest adds the cargo to the accepting character's inventory (party inventory counts are used for delivery); hand-off requires the exact quantity and consumes it.
- `craft` requires a matching crafting recipe source; `buy` requires merchant archetype stock; `hunt` requires a linked `Kill` objective. Non-courier sources reject `deliveryGrantOnAccept=true`.
- Deliver objectives never progress without the required cargo. All new quest-cargo items (`sealed-letter`, `sealed-supply-satchel`, `caravan-manifest-satchel`, etc.) are zero-value `quest-cargo` items.
- Existing delivery templates were updated to declare explicit cargo and source metadata; `frontier-hunt-deliver-pelt`/`hunter-prize-pelt` demonstrates hunt-and-deliver.

### 2. Hunt-and-deliver guarantee

- `SessionWorldRuntime.RecordMonsterKill` grants guaranteed quest cargo for active/ready radiant quests whose Deliver objective has `deliverySource=hunt`, whose quest has a matching Kill objective, and whose required cargo is not already carried. The grant does not depend on random loot rolls, tops up only the missing quantity, and emits `Quest Item Recovered` feedback.
- Delivery still requires and consumes the exact cargo at the recipient. Save/load preserves objective source/item/quantity state.

### 3. Obtainability and proximity

- Content validation rejects Deliver objectives missing cargo/source wiring, unknown items, missing recipe/merchant sources for craft/buy, and hunt delivery without a linked Kill objective.
- `QuestRules.ResolveMerchantTarget`/`ResolveNpcTemplateTarget` prefer targets in the giver's settlement/region within a bounded map distance (48 tiles), ordering by distance and randomizing only among the closest few valid candidates; if no candidate is within budget the offer cannot bind and is skipped. Site/monster target selection remains seed-deterministic.
- Travel-cap semantics are generation-time bounds; time limits still use the existing quest clock/expiry rules.

## Alternatives Considered

- **Grant cargo as a reward after turn-in only:** rejected; the player must physically carry/deliver the cargo and missing cargo must block completion.
- **Random loot-table drops for hunt cargo:** rejected; the hunt target must not become unlucky/impossible.
- **Ignore distance when selecting recipients:** rejected; large 256x256 worlds could send basic deliveries to the opposite side of the map.

## Consequences

- **Positive:** delivery quests are truthful about what is carried, support multiple cargo models, guaranteed hunt drops, and local targets; validation catches broken delivery templates.
- **Trade-offs / Risks:** Full route-time-vs-time-limit budgeting and dynamic restock/depletion checks at generation time remain bounded by content availability checks and existing world runtime; future additions can refine proximity budgets without schema changes.
- **Tests / Verification:** Core tests cover courier cargo requirement/consumption, hunt template source metadata, nearby merchant selection, and content validation; server runtime test covers hunt kill cargo grant and delivery consumption; ContentPipeline validates all packs; protocol/save DTOs preserve delivery source and docs are updated.

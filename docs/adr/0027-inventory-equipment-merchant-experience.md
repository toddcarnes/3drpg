# 0027: Inventory, Equipment, and Merchant Experience

- **Status:** Accepted *(updates [0012](0012-inventory-equipment-architecture.md), [0015](0015-save-load-system-architecture.md), and [0021](0021-merchants-shops-economy-architecture.md))*
- **Date:** 2026-12-24
- **Context / Issue:** [Inventory, Equipment & Merchant Experience](https://github.com/toddcarnes/3drpg/issues/82)

## Context

The TUI inventory rendered one dense table with descriptions in the main grid, no search/filter/sort, no item comparison, and a flat action list mixing container/equip/attune/drop actions. Equipping silently picked a slot and rejected occupied slots. Containers had only Put/Take lists with no capacity feedback. Merchants traded quantity 1 only, showed no item details or comparisons, required no confirmations, and simply pushed sold items into finite stock with fresh item state on repurchase. Players expect modern find/compare/choose workflows, deliberate equipment slots, understandable containers, safe bulk trading, and buyback that cannot be exploited.

Pre-release breaking changes are authorized. The TUI remains the playable surface, server state remains authoritative, procedural content remains Watchtower-free, and no new game mechanics beyond structured inventory/merchant usability were introduced.

## Decision

### 1. Inventory browser and server-derived item detail

- The inventory screen is a filterable browser: case-insensitive substring search over item name/type/category, filter presets (All, Equipped, Weapons & Armor, Consumables, Gear & Tools, Containers, Other), and sort orders (Equipped-first default, Name A–Z/Z–A, Category, Weight, Value, Quantity). Choices persist for the session and are not saved.
- Selecting an item opens a detail panel (description, derived stats, charges, attunement, container limits, effects) plus a comparison section against the item currently equipped in each candidate slot, with deltas such as AC, damage, properties, weight, value, and attunement. The same detail/comparison formatter is reused for containers and merchant lists.
- The server derives a canonical `GameItemDetailMessage` from item content and embeds it in inventory entries, equipped entries, merchant stock, sellable entries, and buyback entries. Clients never derive authoritative stats or prices.
- Contextual item actions are generated from fresh server detail and shown disabled with the server's reason when unavailable: Equip… (slot picker), Unequip, Attune/End Attunement (existing Short Rest flow), Move to container…, Use Item (existing `UseItemRequest` flow), Inspect container, and Drop…. Combat restrictions are unchanged; `GameCharacterDetailResponse.InCombat` exposes the context to clients.

### 2. Deliberate equipment slots and atomic swap

The equip flow lists every allowed slot and shows current occupants. Choosing an occupied slot, equipping a two-handed main-hand weapon while an off-hand item is equipped, or equipping an off-hand item while a two-handed main-hand weapon is equipped performs one atomic server-side swap through `InventoryRules.EquipReplacing`: displaced items are unequipped back into inventory and the new item is equipped, with the result validated by `InventoryRules`. The strict `Equip` rule remains for direct single-slot callers. Combat still blocks equip/unequip.

### 3. Container view

Containers open from the container item's actions into a dedicated view with a capacity header (weight used/limit, count used/limit, allowed item type, max item size, extradimensional/weightless notes), searchable/sorted contents, the shared detail/comparison panel, Take out… with quantities, and a searchable Put item… picker filtered by eligible top-level items and capped by remaining capacity. Item details elsewhere offer Move to container… listing eligible containers. All transfers remain validated server-side and disabled during combat.

### 4. Merchant browser, quantities, confirmations, and services

- Buy, Sell, Buy Back, and Services share the detail/comparison presentation; Buy/Sell/Buy Back lists support search and Name/Price sorting.
- Quantity prompts show unit price, computed total, and maximum allowed from stock/owned quantity and affordability; the server recomputes and validates everything atomically with `long` arithmetic, rejecting non-positive or out-of-range quantities and never partially applying a trade. Sell requests target a specific inventory `EntryId` while Buy targets an item id, Buyback targets a ledger entry id, and Service targets a service id.
- Non-empty containers are not sellable until emptied (clear reason client-side and server-side rejection). Equipped/attuned items are marked and sellable with an explicit warning that they will be unequipped/de-attuned; the server strips equipment and attunement references even on partial stack sales.
- Confirmation is required for quantity > 1, total ≥ 10 gp (1,000 cp), any sale of equipped/attuned entries, and every service purchase. Single cheap transactions execute directly after the quantity prompt.
- Services show cost, description/effect, affordability feedback, and always confirm before charging; service quantity must be 1.

### 5. Exact-state buyback ledger

Each merchant runtime state owns a persisted buyback ledger of sold item snapshots preserving the exact `ItemEntry` state (charges, identified flag, nested contents, and any future stateful fields; attunement cleared). Sold items move into the ledger instead of regular stock and pay the normal sell price; buyback costs the original unit payout. Buying back restores the snapshot verbatim through `InventoryRules.RestoreItem`, so a spent, damaged, or otherwise degraded item can never be refreshed by selling and buying it back. Identical-state stackable sales merge in the ledger at the same price; differing state stays distinct. The ledger is unbounded per merchant and persisted through save schema v6 via `MerchantRuntimeSnapshot.Buyback`.

## Alternatives Considered

- **Flat action list with inline filter/sort controls:** rejected; detail-first browser better supports comparison and contextual actions.
- **Client-side stat/price derivation:** rejected to avoid drift from content and authority.
- **Requiring manual unequip before swapping slots:** rejected in favor of one atomic swap with clear displaced-item messaging.
- **Tagged buyback inside regular stock / markup with expiry:** rejected; sold items rebuilt at fresh definition state caused the charge-refresh exploit.
- **Separate request types per merchant action:** rejected to keep the existing action-discriminated trade message while making target semantics precise.

## Consequences

- **Positive:** Players can find and compare items, deliberately choose equipment slots, manage containers with capacity clarity, trade quantities safely, and recover sold items in exact condition; TUI flows are testable through `InventoryFlowController` and `MerchantFlowController`.
- **Trade-offs / Risks:** Protocol messages grew richer detail fields; save schema version advanced to 6 with no backward-compatibility shim; merchant sell/ledger semantics changed (sold items no longer enter stock); confirmation thresholds are centralized in `MerchantFlowController`.
- **Tests:** Core rules/save tests, server handler tests (slot swap, quantity atomicity, sell/buyback exact state, unsellable containers), protocol round-trip tests, and real-TCP TUI controller/end-to-end tests cover the implemented behavior.

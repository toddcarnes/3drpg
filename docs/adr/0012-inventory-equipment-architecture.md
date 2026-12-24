# 0012: Inventory and Equipment Architecture

## Status
Accepted

## Context
The Inventory & Equipment ticket (`#11`) defines SRD 5.2.1 carrying capacity, equipment slots, item properties, attunement, magic items, currency, containers, and item transfer. Inventory state is consumed by Combat #8 (weapons/armor/shields/ammunition/action use), Spells #9 (components/foci/spellbook/scrolls/charges), Exploration #10 (weight/encumbrance, light sources, containers, loot, tools/traps, rest recharge), Character Creation #24 (starting equipment/currency), Progression #12 (item grants/proficiencies), and #25 shared skill checks. ADR 0008 states the party owns no resources—gear, currency, and effects live on characters. Content audit found 609 items, but many magic items are prose-only, `potion-of-healing` is typed `AdventuringGear`, `shield` lacks structured armor data, and container/charge/recharge/attunement fields are missing; remediation is tracked in `#27`.

## Decision

### Architecture and ownership
- **Pure `InventoryRules` module in `Engine.Core`** (consistent `*Rules` naming; no separate `InventoryEngine`) with immutable per-character `Inventory` stored on `Character` per ADR 0008. `Engine.Server` orchestrates via a thin `InventoryService` (validation errors, persistence, broadcasts/sync); protocol extends ADR 0006 additively.
- Pure transitions validated against content via `IContentLoader` and explicit `RngState` where randomness is needed: add/remove/split/transfer, equip/unequip, container insert/extract/nesting, attunement, charges/recharge, currency conversion/payment, ground drop/pickup. `InventoryRules` is the shared pure query/transition layer for combat, spells, exploration, creation, and progression.

### Item entries, stashes, and containers
- **`ItemEntry`** holds content item id, quantity, and optional per-instance state (unique instance id, expended charges, attunement key, identified knowledge flags). Stateless stackables merge by item id; magic/charged/unique items are quantity-1 entries. Equipped/attunement references point to specific entries.
- Currency is separate from item entries. **Containers** are entries with structured container properties: capacity weight/volume, own weight, allowed contents filter (e.g. quiver ammunition), extradimensional/weightless-contents flag, access/retrieval action/time. Pure recursive validation prevents cycles, allows ordinary nesting, counts contents toward container capacity and character total weight once (extradimensional contents excluded per item rule), and special containers (Bag of Holding, Handy Haversack) add rules via structured item hooks (#27). Retrieval/use action costs expose hooks for #8/#10 action economy.
- **Equipment slots** are content-driven: Armor/Chest, Shield, Main Hand, Off Hand, worn Head/Neck/Cloak/Wrists/Hands/Waist/Legs/Feet/Ring ×2, plus equipped containers (Backpack, Belt Pouch, Quiver, etc.); item definitions declare allowed slots (defaults by type when reasonable). Hand rules follow SRD/#8/#9: two-handed weapons occupy both hands; versatile weapons switch grip/damage; shield occupies off-hand; focus/component pouch requires a free hand when spells need S/M; armor don/doff timing uses the exploration clock.

### Currency, weight, capacity, variants
- **Currency** stores exact counts of cp, sp, ep, gp, pp with SRD rates (1 pp = 10 gp, 1 gp = 10 sp, 1 sp = 10 cp, 1 ep = 5 sp = 1/2 gp) and SRD coin weight (50 coins = 1 lb) unless the **`WeightlessCoins`** variant is enabled. Pure operations handle add/remove/pay/change/exchange; gems/art objects remain valued items; currency is per-character.
- **Carrying capacity** follows SRD 5.2.1's size/Strength table (Tiny ×7.5 carry/×15 drag-lift-push; Small/Medium ×15/×30; Large ×30/×60; Huge ×60/×120; Gargantuan ×120/×240). Dragging/lifting/pushing above carry capacity limits Speed to 5 ft. Total weight includes items/container contents and coins (unless weightless); feature hooks modify capacity. Optional **`EncumbranceVariant`** (Speed −10 >5×Str, −20 >10×Str) is a structured session/mod rule setting, **off by default**; strict SRD baseline applies otherwise.

### Attunement, magic items, tools, durability
- **Attunement** follows strict SRD 5.2.1: max 3 attuned items per character (hooks such as Use Magic Device can override), never more than one copy of the same item, prerequisites validated from structured item content; attunement takes a Short Rest focused only on that item in physical contact (not the same rest used to learn its properties), interrupted rest fails, completes at rest end. Without attunement only nonmagical benefits apply. Ends when prerequisites cease, item is >100 ft away for ≥24 h, character dies, another creature attunes, or voluntary focused Short Rest unless cursed. Tracked per item instance and persisted.
- **Magic items**: identification via *Identify* (#9) or focused Short Rest in contact (not curses); potion tasting reveals effect; per-character knowledge flags. Activation/use has structured action cost/casting via #9 cast source, charges consumed, passive modifiers/effects composed from #8/#9 primitives. Charges/recharge rules (`on dawn`, Short/Long Rest, rolls/durations) and destruction/consumption are structured content hooks (#27), tracked per instance; rest events invoke recharge hooks. Curses only revealed via hooks/use/attunement/effects.
- **Tools/kits**: structured items (#27) with category/proficiency mapping, kit contents, uses/hooks; tool checks use the shared #25 skill/ability-check engine (`d20 + ability mod + proficiency if proficient`, Expertise doubles PB, centralized advantage/disadvantage); tool actions compose with #8/#9/#10 primitives (e.g. Thieves' Tools trap/lock handling, Healer's Kit stabilization). Future crafting/downtime recipes use tool hooks + clock.
- **Durability**: no mundane wear/HP tracking; breakable objects/structures are world entities with AC/HP/immunities/damage thresholds via #10/content. Magic-item destruction/consumption is structured item hooks/effects; destroyed entries are removed/converted with events and may drop ground items/contents.

### Transfers, looting, protocol, visibility, integration
- **Transfers**: consent-based give/offer/trade between characters within the same scene/reach (receiver accepts/declines; solo's one human controls both); no remote/cross-scene transfers; currency uses same flow. Dropping creates persistent ground/world items in the shared spatial layer; pickup/stow/draw uses SRD object interaction/`Utilize` costs (#8/#10) within reach. Container insert/extract within own inventory immediate; cross-character follows consent. Loot from containers/corpses uses interaction rules; inventories remain owned by character owners (ADR 0008, no host override to take items); contested/steal later via #25 skills.
- **Protocol**: additive ADR 0006 extension: typed inventory actions in existing `PlayerAction`/`CombatAction`/exploration messages (`Equip`, `Unequip`, `UseItem`, `OfferItem`/`RespondTransfer`, `DropItem`, `PickUpItem`, `InsertContainer`/`ExtractContainer`, `Attune`/`EndAttunement`, ...); `ActionId` correlation and explicit errors; ordered `InventoryEvent` `ServerEvent`s; signed `FullSnapshot`/`DeltaUpdate` component changes (`InventoryChanged`, `EquipmentChanged`, `CurrencyChanged`, `AttunementChanged`, `ChargesChanged`). **Private per-owner inventory views**: clients receive full inventory details only for owned/controlled characters (solo sees all party inventories); equipped/worn appearance public for rendering; other players' containers/currency/attunement private except offers/trades; ground items visible per LOS. Extends ADR 0006 per-observer filtering.
- **Cross-system integration**: `InventoryRules` supplies pure queries for equipped weapons/armor/shield, free-hand state, attuned item modifiers, containers/weight, currency, proficiencies, ammunition, spell foci/materials, light sources, charges/recharge. Character Creation (#24) initializes inventory/currency from structured starting equipment through `InventoryRules`; Progression (#12) grants/consumes via same transitions; Combat/Spells/Exploration call shared queries rather than re-reading item JSON. Variant settings (`WeightlessCoins`, `EncumbranceVariant`, future item variants) are structured session/mod rule options defaulting to strict SRD. Item size classes/maximum container item size are an engine convention layered on top of SRD weight/type/count limits; `InventorySettings.IgnoreItemSizeLimits` disables those size tags for players who want strict SRD container behavior. Item schema/content remediation tracked in **`#27`** (blocked by `#11`).

## Relationships to earlier ADRs
- **ADR 0008** character-owned resources: inventories/currency/attunement live on characters; party owns none.
- **ADR 0006** extended additively and with private per-owner inventory views (alongside exploration filtered views from ADR 0011).
- **ADR 0009/0010/0011** combat/spell/exploration consume `InventoryRules` queries; variant defaults stay strict SRD with optional toggles.
- **ADR 0005** `Inventory` is immutable record state on `Character`, serialized in saves.

## Consequences

### Positive
- One pure source for equipment, weight, currency, attunement, components, and magic-item mechanics prevents duplicated/divergent calculations across combat, spells, exploration, and creation.
- Structured containers/magic items/tools support full SRD content and mods; private views protect player-owned inventory information.

### Negative
- Item content remediation (`#27`) is a hard prerequisite: most magic items/properties are currently prose-only or missing.
- Per-instance state, recursive containers, and per-owner inventory filtering add model/protocol/sync complexity.
- Variant toggles and content-driven slot mapping require schema/ModTool support.

### Neutral
- Full details and rationale are on the `#11` resolution comment.
- No mundane durability system; optional variants can be added as structured rule settings later.


## Addendum (#76 - Character Management Actions, Attunement Flow & Persisted Ground Loot)

- **Structured attunement prerequisites**: `ItemMagicMechanics.AttunementPrerequisites` is a list of OR alternatives, each requiring any specified combination of spellcasting, class ids, species ids, or attuned item ids. `InventoryRules.MeetsAttunementPrerequisites` and `DescribeAttunementPrerequisites` enforce and format them. Wand of the War Mage (spellcaster), Dwarven Thrower (dwarf or attuned to Belt of Dwarvenkind), and Holy Avenger (paladin) are populated in base content.
- **Focused Short Rest actions**: Inventory exposes `Attune (Short Rest)` / `End Attunement (Short Rest)` via `AttuneInventoryItemRequest` / `EndAttunementInventoryItemRequest`. On success the server atomically completes a focused 1-hour Short Rest for the whole active party (shared clock advance and normal Short Rest recovery, no Hit Dice spent) and applies the change only to the acting character; out of combat, active party, and conscious targets are required. Cursed attunement succeeds and reveals the curse in the result message; voluntary ending and dropping an attuned cursed item are refused, while `EndAttunement(forceCursedEnd: true)` remains core-only for future curse removal. Non-attuned cursed items can be dropped.
- **Persisted ground loot**: `DropInventoryItemRequest` drops top-level item entries (with quantity prompt for stacks) from local exploration scenes out of combat at the character's grid position; combat and overland drops return validation errors. Dropping strips equip/attunement references (subject to the cursed lock) and preserves remaining item state (charges, container contents). All scene loot — player drops and post-combat rewards — now lives in persisted `GameState.GroundLoot` keyed by scene id, replacing the in-memory `sessionLoot` store. Snapshots expose only current-scene loot; `PickupLootRequest` validates the current scene and restores item state and currency.
- **Protocol**: new management requests return `GameCharacterManagementResponse` (`Success`, `Message`, refreshed `Detail`, refreshed `Snapshot`) and `TcpGameServer` broadcasts the snapshot to other session players on success.

# 0021: Merchants, Shops, and Economy Architecture

## Status
Accepted

## Context
The Merchants, Shops & Economy ticket (`#36`) defines merchants/vendors, shop stock/restocking, buying/selling/trading, trainers/services/downtime crafting, fences/black markets/stolen goods, and pricing/economy. It builds on Inventory/Equipment #11 (currency, items, containers, consent transfers, stolen-item flags), Factions/Guilds/Reputation #35, Crime/Witnesses/Justice #34, Progression #12 (training/rewards), Spell System #9 (spellcasting services/items), Exploration #10 (clock), World State/Dialogue/Quests #30, Procedural Generation #28/#31 (NPC/world/loot/name templates), Skills #25, and Save/Load #19. SRD 5.2.1 baseline: equipment sells for half cost; trade goods/valuables (gems/art objects) retain full value; Spellcasting Services have level/availability costs (Cantrip 30 GP through level 9 100,000 GP, availability by settlement type); hirelings/lodging/lifestyle/food/vehicles/crafting rules exist. Content/schema/tooling is tracked in companion ticket **Merchant, Service & Economy Structured Content** (#40).

## Decision

### Architecture and state
- **Pure `TradeRules`/`ServiceRules` in Engine.Core** + structured `MerchantDefinition`/`ShopDefinition`/`ServiceDefinition`/recipe/order/fence/price-modifier content via `IContentLoader`; no hardcoded merchant/item names or server branches.
- Persistent canonical state in `WorldState`/`GameState` (#30/#19): per-merchant stock entries/item instances/quantities/charges, configurable currency/wealth budget, restock timestamps/state, special orders/commissions/training progress, fence/black-market standing, merchant knowledge of theft/refusal/laundering, price modifier/world-state flags. Character inventory/currency transactions go through #11 `InventoryRules`; server authoritative/deterministic; saves/reconnect exact; additive ADR 0006 protocol; ModTool schemas/validation/preview.

### Stock, buying/selling, restocking, merchant wealth
- **Strict SRD price baseline**: buying pays content/base item price (+ modifiers); selling equipment fetches half its cost, trade goods/valuables (gems/art objects) retain full value, magic items follow structured content/rules. Transactions validate inventory/currency/payment/change/capacity/equip/stolen-contraband/legality/consent and prevent duplication/exploits atomically.
- **Structured finite stock**: stock tables/profiles by specialization/type/level/region/theme/rarity/class/use generate item instances (quantities/charges/unique items) deterministically; finite quantities by default (purchases remove, accepted sales add), unique/limited items don't restock; restock schedules via clock/dawn/Long Rest/events/content with deterministic RNG/state. Player special orders/commissions/crafting/repairs/identification use content recipes/costs/time/checks via #11/#9/#10/#12/#25.
- **Merchant wealth**: configurable currency/wealth budget (finite by default, unlimited convenience option) limiting buybacks/sales; transactions update merchant gold/inventory; merchant death/robbery/theft/stock state persists (#19/#28/#34); shop schedules/access/reputation/faction conditions via #30/#35/#34.

### Pricing, reputation/attitude modifiers, haggling
- **Pure pricing pipeline**: base item value plus content-defined factors: merchant personal attitude/relationship (#30), faction/town/region reputation tiers + guild membership/rank (#35), faction/region control/laws (#35/#34), regional supply/demand/scarcity/events/time (#30), item rarity/type/condition/stolen/contraband (#34), specialization; deterministic rounding/clamping; price quote/breakdown/visible modifiers to clients.
- **Social spells/conditions**: spells/conditions such as *Charm Person* feed NPC attitude/social-check modifiers (#8/#9/#30) and the pricing pipeline (Charmed grants Advantage on social interaction checks/improved attitude per SRD), but pricing still respects content/merchant policies/limits; failed saves or observed casting (V/S components/witnesses via #10) can cause suspicion/refusal/hostility/reputation/crime consequences (#34/#35), and jurisdictions/content may treat unlawful magical influence as a crime; post-spell awareness/consequences are content/condition-defined.
- **Haggling**: #25 social checks (Persuasion/Deception/Intimidation vs merchant DC/attitude/price/time) with bounded attempts/patience/retry limits and success/failure reactions (price adjustment/refusal/attitude/reputation changes), no infinite discount loops; configurable `HagglingEnabled` (SRD baseline prices apply when off/without haggling); player-to-player trades use consent offers/trades (#11) without haggling; bribes/theft/robbery use #34.

### Services, trainers, crafting, orders
- `ServiceDefinition` content covers SRD services and content additions: spellcasting services (spell-level cost/availability by settlement size per SRD table), hirelings (skilled/untrained daily), messengers, lodging/lifestyle/food/drink, mounts/vehicles/repairs, healing/rest services, identification, crafting nonmagical/potions/scrolls (SRD downtime/recipes/tools), trainers/guild services (#35). Definitions declare cost/formula, availability conditions (settlement size/region/faction/reputation/guild rank/level/time), prerequisites/checks (#25), duration/clock advancement, limits/cooldowns, effects via #12/#9/#11/#30.
- **Trainers/training**: content-driven training validates/grants tool/language/weapon/armor/skill proficiencies, formulas/spells, guild ranks/features where rules allow, using time/currency/requirements and #12 validation/hooks; class leveling still follows XP/milestone/pending level-up rules (training cannot bypass level caps). **Crafting/special orders/commissions**: recipe/order definitions with required materials/tools/checks/time/cost; queue/advancement via clock (#10), completion notifications/events, pickup/delivery, failure/cancellation/refund policies; atomic server-authoritative transactions, persistence, structured events, access/schedules/reputation/crime legality, ModTool validation.

### Fences, black markets, stolen/contraband goods
- Content-defined fence/black-market merchant definitions: accepted stolen/contraband categories/items, lower sell fractions/rates, risk, illegal stock/smuggling tables, access requirements (contacts/faction/guild/reputation/quest/black-market location/schedule/visibility), appraisal/identification checks, special orders.
- **Honest merchants refuse** stolen/contraband goods (no automatic reporting); they may refuse/limit other illegal/restricted items per content. **Fences offer a paid laundering service** that clears an item's stolen flag (content-defined cost/time/risk) so the owner can keep the item without authority confiscation; unlaundered stolen/contraband items can be confiscated/searched by authorities (#34) as content/rules define. Selling stolen/contraband to fences tracks provenance/stolen flags (#11/#34) and may carry content-defined risks (sting/raid/witness exposure/heat/bounty/reputation consequences via #30/#34/#35); contraband legality depends on jurisdiction/laws; fences/shops discovered/unlocked via dialogue/quests/world state/worldgen (#28/#30); fence stock/wealth/standing persisted; pricing uses Q3 pipeline with attitude/reputation/guild/fence-tier modifiers.

### Protocol, visibility, settings, authoring
- Additive ADR 0006: shop/service access through existing dialogue/exploration/interact flows; typed actions `BuyItem`/`SellItem`, `TradeOffer`/`AcceptTrade`, `PurchaseService`, `StartTraining`, `PlaceOrder`/`CancelOrder`, `Haggle`/`OfferPrice`, `FenceItem`/`LaunderItem`, etc., validated by `TradeRules`/`ServiceRules`/`InventoryRules`; server computes/validates prices/stock/currency; no client-side authoritative pricing/stock.
- Events/state: `ShopOpened`/`PriceQuote`, `StockChanged`, `TransactionCompleted/Failed`, `ServicePurchased`, `TrainingStarted/Completed`, `CraftingOrderUpdated/Completed`, `MerchantRestocked`, `HaggleResult`, `MerchantKnowledgeChanged` (theft/refusal/laundering); canonical stock/wealth/restock timers/orders/training/fence standing/price modifiers in `WorldState`/signed `FullSnapshot`/`DeltaUpdate`; per-observer filtering (interacting customer sees quote/stock; hidden fence info/merchant crime knowledge filtered per #8/#10/#34); structured errors (`insufficient funds`, `stock unavailable`, `item not accepted`, `illegal/refused`, `capacity full`, `merchant busy`, `prereq unmet`).
- UI shop/trade/service/trainer/crafting/fence screens, price breakdowns/modifiers, haggling prompts/attempts, queues/restock indicators, persistence/reconnect resync.
- Configurable campaign/mod economy settings (default strict SRD/systemic): `HagglingEnabled`, finite/unlimited merchant wealth, buy/sell rates/valuables/magic-item pricing, restock schedules, black-market strictness, laundering/confiscation rules, loot/economy difficulty; server/host/mod configurable.
- Companion **Merchant, Service & Economy Structured Content** (#40, blocked by `#36`) tracks content schemas/ModTool editors/validators/preview; coordinates #31/#38/#37/#39/#27/#23/#29/#28/#12/#9/#25.

## Relationships to earlier ADRs
- **ADR 0012 (#11)**: currency/items/containers/consent transfers; stolen-item flags and laundering coordination.
- **ADR 0019 (#35)**: reputation tiers/attitudes/guild rank/services/faction control/pricing modifiers; **ADR 0020 (#34)**: stolen/contraband/crime/witness/heat/fences/confiscation; **ADR 0018 (#30)**: WorldState/conditions/effects/dialogue/quests/world events; **ADR 0017 (#28)**: merchant/NPC templates/worldgen.
- **ADR 0006**: additive typed actions/events/observer-filtered signed state sync.
- **ADR 0013/0010/0011/0014**: training/progression validation, spell services/items, exploration clock, skills/haggling checks.

## Consequences

### Positive
- Deep moddable economy: finite stock/restock, merchant wealth, reputation/regional pricing, haggling, services/trainers/crafting, fences/laundering with crime/faction/world consequences.
- Deterministic/server-authoritative transactions and price quotes; integrates all previous systems; configurable difficulty/settings.

### Negative
- Large content/tooling surface (#40) and many interdependent systems; economy balance/inflation/restock/pricing/haggling tuning requires playtesting.
- Persistent stock/wealth/orders/training/fence state adds save/protocol/UI complexity; refusal/laundering/confiscation rules need clear UX.

### Neutral
- Full details and rationale are on the `#36` resolution comment.
- Player-to-player trades remain consent-based #11 flows; no automated market/matchmaking economy unless content/mod adds it later.

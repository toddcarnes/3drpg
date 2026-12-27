# 0045: Playtest Batch Tools, Merchant Context, Compiled-Only Content, and Guidance Contracts

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issues:** Playtest reports #143-#172 (part of #16)

## Context

The second TUI playtest batch surfaced cross-cutting contracts rather than isolated UI bugs: merchant actions were split from NPC dialogue, listed services (lodging/hirelings) had no runtime effect, tools/recipes were mostly metadata, compiled content was preferred only when loose source directories existed, and several presentation systems (quest expiry, prone movement, overland danger, DawnLike terrain) were incomplete or ambiguous. These decisions affect content shipping, protocol behavior, saved state, and rules semantics, so they are recorded here rather than only in ticket comments.

## Decision

### 1. Shipping compiled-only content

- The published `Engine.Server` artifact ships only compiled `<packId>.3drpgpack` archives under `Content/Compiled/`; loose `Content/Base`, `Content/Campaigns`, `Content/Mods` JSON, and schemas are not published.
- `ContentPackLoader.DiscoverBuiltInPacks` supports both layouts:
  - Loose source layout (`Base/`, `Campaigns/`, `Mods/`): a `Content/Compiled/<packId>.3drpgpack` archive is preferred when its timestamp is newer than or equal to every loose source file; otherwise the loose directory is used.
  - Compiled-only layout (no loose pack directories): archives under `Content/Compiled/*.3drpgpack` (or directly under the supplied content root) are discovered directly with no freshness comparison. `ContentPipeline` explicitly requests loose discovery (`preferCompiledArchives: false`) so it always validates/compiles source packs.
- If no usable loose Base pack and no compiled `*.3drpgpack` archive can be found, `JsonContentLoader` fails startup with an actionable `InvalidDataException` naming the content root and both expected locations (`Base/pack.json` and `Compiled/<base>.3drpgpack`); it never starts with empty/broken content.
- Compiled archive tables are converted from MessagePack to JSON directly through wire types (`MessagePackSerializer.ConvertToJson`) so integer fields stay integers rather than becoming `11.0` doubles.

### 2. Merchant/service context and tool-use contract

- Talking to a merchant-bound NPC opens a unified contextual menu alongside dialogue: Buy, Sell, Buy Back, Services, Rent a Room, Food & Drink, Commission Crafting, and Leave, with unavailable actions disabled and reasons shown. The old Shop key is no longer bound by default; `N`/Talk is the primary entry point and `KeyActions.Shop` remains an optional rebindable shortcut redirected to the same contextual flow.
- `MerchantTradeRequest` supports `Action="commission"` using authored crafting recipes (`RawMaterialCostCopper + CommissionFeeCopper`, consumed ingredients, crafting time advancing the game clock, atomic output addition). `Action="service"` is authoritative: lodging runs a real Long Rest of the service duration, hirelings create timed active services in `WorldState.Counters` surfaced as snapshot `ActiveServices[]` (dismissible via `DismissActiveServiceRequest`, expiring by game clock), healing services restore HP, and unimplemented services fail without charging.
- Tools use a shared contract: carried Thieves' Tools are required for lockpicking/trap disarm tool checks; Smith's Tools can pry locked doors (`ExplorationDoorActionRequest.Action="pry"`, Strength tool check DC 20); all tool items support `UseToolRequest` ability checks (category/ability metadata, DC 5-30, 10-minute clock cost, proficiency/expertise bonus when trained, clear untrained feedback). Self-crafting direct from inventory remains represented through merchant commissions; recipe/content coverage is expanded with antitoxin, shield, and trail-ration commissions.
- Content validation and tests cover recipe tool references, merchant recipe/service wiring, food/drink consumption, services, and tool checks.

### 3. Prone, diagonal movement, and climb bindings

- Prone persists until removed by standing/healing/effect removal (never expires on a fixed round timer, including wolf bite/Shove/Topple). Standing up costs half Speed movement and no Action; moving while Prone crawls at double movement cost; AI attempts to stand.
- Local and overland movement accept single diagonal steps (NumPad 7/9/1/3 navigation; NumPad never triggers hotbar; top-row digits only trigger hotbar). Vertical traversal moves off PageUp/PageDown (which always scroll the log) to rebindable `ClimbUp`/`ClimbDown` defaults Shift+W/Shift+S, with connector hints from adjacent cells and safe free-landing fallback.

### 4. Encounters, quest expiry, and guidance

- Encounter rolling never relaxes level/CR filters or forces an over-budget monster group; ineligible tables are skipped (overland table picker filters eligible tables first; generated site encounters deterministically fall back to another level/CR-eligible table rather than spawning above-level threats).
- Quest journal entries expose active expiry timers and terminal re-offer cooldown timers, explain `Reassigned` as an expired bounty returned to the job pool rather than an active assignment, notify the player on expiry, and allow dismissing terminal entries (`DismissQuestRequest`, persisted via `WorldState.Flags`). Active quests remain non-dismissible/non-trackable as before.
- Overland header/action guidance surfaces danger tier and distance from home, warnings when stepping into a higher danger tier, and monster quests resolve to a region hunt-area `QuestLocationMessage` (`Kind="Region"`) instead of falling back to the giver settlement.

### 5. Vault sync and presentation

- Linked campaign characters automatically sync to the Character Vault at level-up, manual save (before write so the saved campaign link matches the vault version), autosave completion, and leave/session end. Sync is serialized per session, skips unchanged character payloads, keeps campaign saves authoritative on failure for retry, updates the campaign `VaultCharacterId`/`VaultBaseVersion` linkage (including new branch ids), logs branch/failure notices, and never silently overwrites a diverged vault: divergence creates a new branch/copy. `SyncVaultCharacterRequest` is wired to the same logic and returns `VaultCharacterSyncedEvent`.
- Presentation fixes: terminal resize triggers redraw and refreshes Spectre profile dimensions; F4 inspector is a full-screen modal; enemy map glyphs group by monster kind on the active slice with MaxHp threat colors and non-destructive target overlays; DawnLike renders forest/hill/water/marsh/rough as distinct terrain tiles; merchant list rows show live item details; compiled content archives are loaded on demand.

## Alternatives Considered

- **Keep shipping loose JSON plus compiled archives:** rejected; compiled-only publishing reduces artifact size and avoids source/data drift, with discovery explicitly supporting both layouts for development.
- **Silently start with empty content when packs are missing:** rejected; missing compiled and loose content is a configuration error surfaced at startup.
- **Leave `SyncVaultCharacterRequest` unwired:** rejected; wiring it provides an explicit checkpoint path and lets the protocol guide remove contradictory "never syncs back" guidance.
- **Mark hirelings/lodging unsupported instead of implementing state:** rejected for lodging/hirelings where timed service state and real rest effects are straightforward and observable.

## Consequences

- **Positive:** server releases ship compiled packs only and still load in dev or production; merchant interactions are discoverable from NPC talk; tools, recipes, services, and vault progress have observable server-authoritative effects; encounter and quest timing cannot bypass level/budget/safety rules.
- **Trade-offs / Risks:** protocol revision bumps to 2 with new DTOs/keys (`DismissQuestRequest`, `DismissActiveServiceRequest`, `UseToolRequest`, `MerchantRecipeMessage`, `GameActiveServiceMessage`, tool detail fields, journal timer fields, snapshot `ActiveServices`, `SyncVaultCharacterRequest` now dispatched); clients must rebuild together. Direct player self-crafting and durable item repair remain out of scope and are documented as merchant-commission/tool-check based rather than advertised as supported actions.
- **Tests / Verification:** Core tests cover encounter eligibility/budget, NPC schedules, prone stand/crawl, compiled-only loading and missing-content errors; server tests cover services, lodging, hirelings/dismissal/expiry, commissions, food/tool use, vault sync/branching/manual sync, and quest dismissal; integration/TUI tests cover resize policy, input bindings, map rendering, merchant context menu, previews, quest status timers; ContentPipeline validates/compiles all packs; protocol/API docs and verification scripts run in CI.

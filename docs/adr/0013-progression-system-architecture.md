# 0013: Progression System Architecture

## Status
Accepted

## Context
The Progression System ticket (`#12`) defines XP, level-ups from 1–20, class/subclass features, feats, Hit Points/Hit Dice, resource tracking, and optional multiclassing for SRD 5.2.1. It follows Character Creation #7/#24 (level-1 creation, feats deferred to progression), Spell System #9 (prepared spells, spellbook, pact magic, invocations, slots), Combat #8 (feature hooks, HP/death, actions), Exploration #10 (rests/clock, benched characters frozen), Inventory #11 (equipment/tools), and the shared skill/check direction of #25. Class content already provides levels 1–20 and one subclass per class; 17 feat files exist but feat prerequisites are mostly empty and benefits are prose-only (structured remediation tracked in #23).

## Decision

### Architecture and stored vs derived state
- **Pure `ProgressionRules` module in `Engine.Core`** with immutable progression state on `Character`; `Engine.Server` uses a thin `ProgressionService` for validation errors, persistence, broadcasts/sync; protocol extends ADR 0006 additively.
- **Canonical persisted progression inputs**: class level list (multiclass-ready), XP, subclass choices, feat/ASI choices and ability-score increases, HP gain result per level (rolled or fixed average), skill/expertise/tool/weapon/armor choice picks, feature-choice selections (fighting style, weapon mastery, invocations, etc.), and `SpellcastingState` spell choices (#9).
- **Derived on demand via pure queries** from canonical state + `IContentLoader`: proficiency bonus, HP maximum (retroactively adjusted for Constitution changes), class/subclass feature lists/hooks, saving-throw/skill/tool/weapon/armor proficiencies, expertise, resource maxima, spell slots/prepared counts, feat benefits, AC/attack/DC modifiers, and derived `CharacterSheet` summaries. No duplicated derived state in subsystems.
- `RngState` is explicit for rolled HP and other progression rolls; no I/O. Benched roster characters earn no XP/rest recovery (ADR 0008).

### XP, rewards, milestones
- **Strict SRD XP model by default**: SRD 5.2.1 XP thresholds 1–20 and CR→XP awards; XP from resolved encounters/defeated monsters, traps/hazards/discoveries/quests via structured reward events (#28), and host manual awards. Awarded XP is split equally as integers among active party members; benched characters get none.
- **Structured reward events**: pure `AwardXp` validates recipients/mode, emits `XpAwarded`/`LevelUpAvailable`, and enforces source IDs/idempotency to prevent duplicate awards. Optional **`MilestoneLeveling`** session/mod setting skips monster XP split and lets host/server award milestones through the same `LevelUp` validation flow; manual XP awards remain available if enabled.
- XP thresholds/CR lookup/distribution previews are pure functions; combat/exploration/quests call them instead of hardcoding tables.

### Level-up flow
- Crossing XP thresholds grants pending level-up(s); leveling is blocked during combat (`ActiveCombat != null`), allowed outside combat/downtime/rests. Multiple pending levels resolve sequentially, one atomic `LevelUp` transaction per level, capped at total level 20 (including multiclass levels).
- `LevelUp` takes `LevelUpChoices` and validates everything before commit: class to advance, subclass when due, HP increase (rolled Hit Die via `RngState` or fixed average + Con modifier, minimum 1), ASI/feat choice, skill/expertise/tool choices, invocation/spell/prepared/spellbook choices via `SpellRules` helpers. Invalid/incomplete choices reject with no partial state; players can cancel before commit. Dead/frozen characters cannot level up; pending levels remain available after resurrection/return.

### Class/subclass features, feats, rules
- **Data-driven feature model**: class/subclass features (#23) declare structured activation cost/timing/triggers, effect/modifier primitives/hooks, and resource rules (uses per Short/Long Rest, scaling by class level/ability, recharge); no class-name branches in engine code. Choices persist as canonical inputs; runtime feature resource uses persist on `Character` and are replenished by `#10` rest hooks; activations use `#8/#9/#10` actions/effects; ongoing effects use `ActiveEffect`; subclass spells feed `SpellRules` always-prepared/cast-source lists.
- **Strict SRD ASI/feats**: at content-driven ASI levels choose +2 to one ability or +1 to two (cap 20) **or** an eligible feat. Structured feat content (#23) supplies category (Origin/General/Fighting Style/Epic Boon), prerequisites (level/ability/feature/proficiency/spellcasting), repeatable flag, benefit primitives/choices; Magic Initiate/Skilled/ASI splits carry their choices. Background grants its Origin feat at creation (#7/#24) through the same feat pipeline.
- **Strict SRD HP/Hit Dice/derived stats**: level 1 HP = max Hit Die + Con modifier; higher levels add chosen Hit Die result (roll via `RngState` or fixed average) + Con modifier, minimum 1 per level. Per-level gains are persisted; HP max recalculates retroactively when Constitution changes; temporary HP tracked separately. Hit Dice totals by class level and spent/available state persist; Short/Long Rest spending/restoration follows #10. Proficiency bonus, saves, skills/expertise, AC, spell slots/DCs/attacks, resources, and feature hooks recalculate via `ProgressionRules`.
- **Multiclassing**: full SRD rules behind optional **`MulticlassingEnabled`** session/mod setting, **default off**. When enabled: ability-score prerequisites, separate class levels, total character level for proficiency bonus/XP thresholds, per-class feature/ASI/subclass progression, combined Spellcaster slot table and separate Pact Magic (#9), SRD multiclass proficiency grants and feature non-stacking rules. `LevelUpChoices` includes which class to advance; creation remains single-class level 1.
- **Level range**: levels 1–20 supported from content, total level cap 20; Character Creation remains level 1; higher starting levels via XP or host milestone level-ups (or a future optional creation extension).
- **Retraining**: strict SRD only via structured feature/rest hooks (e.g. Fighter Fighting Style replacement on gaining Fighter level, Weapon Mastery swaps on Long Rest, prepared spell/spellbook changes at rests via `SpellRules`); no free respec. Mods/session config can later add structured retraining rules.

### Protocol
- Additive ADR 0006 extension: typed progression actions in `PlayerAction`/related messages (`LevelUp` with `LevelUpChoices`, `AwardXp`/host milestone, feature activation/resource use where not already covered, `ActionId` correlation, explicit errors).
- Ordered `ServerEvent`s: `XpAwarded`, `LevelUpAvailable`, `LevelUpCompleted`, `FeatureUnlocked`, `FeatureResourceChanged`/`Recharged`, `ProficiencyGranted`, `FeatSelected`, `SubclassSelected`, subclass spell changes via `SpellcastingChanged`/#9 events.
- Authoritative canonical progression state syncs via signed `FullSnapshot`/`DeltaUpdate` component changes (`CharacterProgressChanged`, `XpChanged`, `LevelChanged`, `FeatureResourcesChanged`, `ProficienciesChanged`, `CharacterSheetChanged`/derived summary for UI). Server supplies derived `CharacterSheet`/summary in snapshots so clients need not reimplement derivation; party-visible progression/derived stats follow shared transparent party state while inventory remains private per #11. No separate progression protocol stream.

## Relationships to earlier ADRs
- **ADR 0005/0008**: progression state lives immutably on `Character`; party owns no resources; benched characters frozen/no XP.
- **ADR 0009/0010 (#8/#9)**: feature hooks, `ActiveEffect`, `SpellRules` helpers, combat's no-level-up-in-combat/level-up events, derived stats/slots feed combat/spell calculations.
- **ADR 0011 (#10)**: Short/Long Rest hooks restore feature resources/Hit Dice/spell slots; clock/downtime for retraining/rest.
- **ADR 0012 (#11)**: tool/weapon/armor proficiencies and item modifiers derive from inventory/class state; equipment choices integrate with progression grants.
- **#23** structured content expanded to cover feat categories/prerequisites/repeatable flags/benefits and class/subclass progression table validation; **#24** updated for background Origin feat pipeline and canonical progression initialization.

## Consequences

### Positive
- One pure source for XP, levels, features, feats, derived stats, and resources across combat/spells/inventory/exploration/UI.
- Data-driven feature/feat model supports all 12 classes/subclasses, mod classes/feats, and multiclassing without name branches.
- Exact save/replay with canonical inputs only; no cache drift.

### Negative
- Structured content remediation (#23) is a hard prerequisite for class features/feats/progression tables; 17 feats currently lack structured prerequisites/benefits.
- Pending level-up choice flow, derived recalculation, feature resources, and multiclass rules add engine/protocol complexity.
- Optional toggles (multiclassing, milestone mode) need session/mod configuration surface.

### Neutral
- Full details and rationale are on the `#12` resolution comment.
- No free respec; future respec rules can be added as structured mod/session options.

## Addendum (#75 — Level-Up Choice Flow, Preview Protocol & Spell Progression)

- **Server-driven level-up protocol**: `GetLevelUpOptionsRequest` returns server-computed `LevelUpOptionsResponse` (character/class/level, HP gain options, ability options for ASI/feat sub-choices, ordered required `PendingGroups`, explicit `SkippedChoiceNotes`). `PreviewLevelUpRequest` carries the shared `LevelUpSelectionMessage` draft and returns `LevelUpPreviewResponse` (pending groups, structured `Errors`, `CanCommit`, best-effort `Preview`, skipped notes). `LevelUpCharacterRequest` now carries `{ PlayerId, GameId, Selection }` using the same selection shape; the old flat keys were replaced pre-release. Preview and commit share `ProgressionRules.GetLevelUpOptions`/`EvaluateLevelUp`/`LevelUp`; preview never mutates character state or RNG.
- **Preview semantics**: drafts are evaluated best-effort; missing required groups are reported as **pending** (not errors), invalid choices as structured errors with code/message/group key (`CanCommit` only when complete and valid). Rolled HP preview reports the `dX + Con (min 1)` range with actual roll on commit; fixed average is exact. Preview includes HP old→new, ability changes, subclass, feat + feat ability increase, newly unlocked features, keyed feature choices, spell additions, and slot old/new remaining/max.
- **Choice coverage**: HP mode, subclass, ASI (`+2` one ability or `+1/+1` two abilities) or eligible feat (including feat ability increase restricted to the feat's allowed abilities/cap), Fighting Style/Epic Boon feat-choice features, keyed generic feature choices, and spellcasting progression. Choice kinds whose content has no structured options (warlock invocations, metamagic/spell-kind features, unstructured feature choices) are skipped without blocking level-up and surfaced in `SkippedChoiceNotes`; structured invocation/metamagic/magical-secrets content and a full metadata audit against `docs/reference/SRD_CC_v5.2.1.pdf` are tracked in a dedicated backlog ticket under #72.
- **Spell progression deltas**: required exact-delta picks per caster class level: cantrips = `GetMaxCantrips(new) − known`; spellbook classes add `SpellRules.GetSpellbookLevelUpAdditions(new class level)` spells; prepared/known = `GetMaxPreparedSpells(new) − current prepared count` (spellbook classes choose prepared spells from the updated spellbook). Picks are atomic and validated for count, duplicates, class list, castability at the new class level, and prior knowledge/preparation; extra picks when delta is 0 reject. New slots are added by per-level max delta while preserving expended slots (`newRemaining = clamp(oldRemaining + max(0, newMax − oldMax), 0, newMax)`), not a free refresh.
- **Skill/proficiency grant metadata**: `ClassFeatureMechanics` adds `choiceGrant` (`proficiency` or `expertise`) and `skillReferencesRestricted`. Skill-granting choice features apply canonical `ProficiencyGrant` entries (with `GrantsExpertise` for Expertise) plus `class:{classId}:{featureId}:{option}` entries in `Progression.FeatureChoices` for sheet display, validating proficiency/expertise eligibility and `skillReferences`/`choiceCount`. Wizard Scholar, Bard Expertise, Ranger Deft Explorer/Expertise, and Barbarian Primal Knowledge metadata were corrected against the SRD; spurious `requiresChoice` flags on fixed/per-use features (Monk Deflect Attacks/Heightened Focus, Barbarian Brutal Strike, Cleric/Paladin Channel Divinity, Divine Intervention) were removed and Cleric Blessed Strikes uses explicit `choiceOptions`.
- **TUI wizard**: `LevelUpFlowController` is a testable TUI state machine over the protocol. Steps run in canonical order (HP → subclass → ASI/feat → keyed feature choices → cantrips → spellbook → prepared spells), with live preview after each step, Back preserving prior selections (Esc/Back entry, `/back` in multi-select), Cancel abandoning without commit (`/cancel`), and a final Confirm screen with full preview plus Retry/Back/Cancel on commit failure. After a successful commit, remaining `PendingLevelUps` automatically open a fresh wizard that can be cancelled; skipped kinds are logged explicitly.
- **Tests**: core rule tests cover subclass/ASI/feat ability increase/expertise-proficiency grants/spellbook/cantrip/prepared picks/slot delta/preview non-mutation/validation/skipped notes; protocol round-trip; server runtime options/preview/commit atomicity; real TCP/TUI-controller paths at Fighter subclass+ASI (1→4) and Wizard L2 spell+Expertise milestones.

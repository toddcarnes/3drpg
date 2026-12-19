# 0014: Skills and Ability Checks Architecture

## Status
Accepted

## Context
The Skills & Ability Checks ticket (`#25`) defines the shared SRD 5.2.1 d20-test primitives used by Exploration #10 (Stealth/Perception/Survival/Investigation/Medicine/tools), Combat #8 (Grapple/Shove/Hide/etc.), Inventory #11 (tools/kits), Progression #12 (proficiencies/expertise), Character Creation #7/#24, and structured feature hooks #23. Earlier tickets required standard formulas but left cross-cutting skill mechanics in a companion decision. Content currently has skill names as free-form strings in class/background JSON with no skill schema or ModTool custom-skill support; tools are structured items covered by #27.

## Decision

### Architecture and derived state
- **Pure `SkillRules` module in `Engine.Core`** provides ability checks, skill checks, tool checks, saving-throw base primitives shared with #8, contests (helper only), passive score queries, advantage/disadvantage aggregation, DC comparison, and structured `CheckResult`/events. Explicit `RngState`, no I/O.
- Proficiencies/expertise are **derived** from canonical character inputs + `IContentLoader` via `ProgressionRules` (#12) and `InventoryRules` (#11), not duplicated mutable fields: class/background/species/feat grants, feature choices, tool/weapon/armor proficiency sets, equipment/tool access. Runtime effects/conditions/features add advantage/disadvantage/bonuses via the shared modifier pipeline (#8/#23).
- Combat, Exploration, Inventory tools, Progression, Character Creation, and feature hooks call `SkillRules` rather than implementing formulas.

### Skill catalog and custom skills
- **Hybrid catalog**: the 18 SRD 5.2.1 skills ship as built-in typed definitions with stable string ids and default ability mapping (Acrobatics–Dex, Animal Handling–Wis, Arcana–Int, Athletics–Str, Deception–Cha, History–Int, Insight–Wis, Intimidation–Cha, Investigation–Int, Medicine–Wis, Nature–Int, Perception–Wis, Performance–Cha, Persuasion–Cha, Religion–Int, Sleight of Hand–Dex, Stealth–Dex, Survival–Wis). Per-call ability overrides are allowed (e.g. Intimidation (Strength)).
- The catalog is **extensible with structured content-defined custom skills authored in ModTool** (id, name, default ability, description, metadata; reserved-id/collision validation); custom and built-in skills resolve through the same `SkillRules`. Class/background/species/feat/item skill references are validated by ContentPipeline. Custom-skill content/schema/ModTool/validation work is tracked in **Skill & Check Structured Content (Custom Skills, Tool Categories, Proficiency References)** (`#29`, blocked by `#25`). Tools remain structured item definitions from #27.

### D20 test math, advantage, stacking
- Formula: `d20 + ability modifier + Proficiency Bonus if proficient + circumstantial bonuses/penalties`; Expertise doubles the Proficiency Bonus once when proficient (multiply/divide before adding; only once each); non-proficient checks add only ability modifier. Natural 1/20 have no automatic success/failure on ability checks (only where other rules say, e.g. attacks/death saves).
- Advantage/disadvantage computed centrally from conditions/effects/features/equipment; roll two d20 take high/low; multiple sources of same kind don't stack; one of each cancels. Results are `CheckResult` records (natural rolls, skill/tool/ability id, DC, total, success/margin, advantage state, modifier sources) with ordered events.
- **Stacking/duplicates**: derived proficiency sets deduplicate and never stack; overlapping choice-granting grants present valid replacement choices where SRD/content allows, otherwise ignore duplicate with event. Expertise tracks source but PB doubled at most once per check; Expertise without proficiency/eligibility rejected/ignored per content. Sources retained for UI/validation/retraining; derived values single-source-of-truth. Custom skills follow same rules.

### Passive scores and contests
- **Passive Perception** = `10 + Wisdom (Perception) check modifier`, ±5 for Advantage/Disadvantage, including all applicable modifiers; derived through same modifier calculation without dice roll. Generic `GetPassiveScore(creature, ability/skill/tool)` helper (`10 + bonus`, ±5 adv/dis) available; core automatic detection (hiding, secret doors/traps, encounters) uses Passive Perception unless content explicitly references another passive score.
- **No default opposed contests** (SRD 5.2.1 removed generic contests; Grapple/Shove/etc. are saves vs DC). Provide pure `ResolveContest(actorA, actorB, specs)` only for structured content/mod rules explicitly requesting both sides roll: both check per Q3, higher total wins, ties produce structured `Tie` (situation unchanged), deterministic with `RngState`/events. Core SRD content does not invent contested actions.

### Skill actions, social interaction, Help
- Core skill actions resolve through `SkillRules` with SRD allowed skill/ability choices from structured action definitions: Search (Wis: Insight/Medicine/Perception/Survival), Study (Int: Arcana/History/Investigation/Nature/Religion), Influence (Cha: Deception/Intimidation/Performance/Persuasion or Wis: Animal Handling), Help (assist ability check: choose proficient skill/tool for nearby ally → Advantage on next check; assist attack; administer first aid Medicine DC 10 stabilize), Hide/Stealth per #10, tool checks per #27. Server validates chosen skill/ability against allowed action/DC; callers/content can request specific checks.
- Social interaction uses SRD attitudes (Friendly/Indifferent/Hostile) and Influence rules: default DC 15 or target's Intelligence score (whichever higher); willing/unwilling need no check; same creature can't be influenced same way again for 24 hours (exploration clock) unless effects say otherwise; structured attitude/outcome events.
- No SRD 5.2.1 group-check rule; group/party checks resolve per creature unless content defines a group helper.

### RNG, visibility, protocol
- **Server-authoritative rolls** using secret seed + draw counter `RngState` (#8/#9); advantage/disadvantage draws two d20 deterministically and advances counter; clients never submit dice/fudge modifiers.
- Checks initiated by existing typed action messages (Search/Study/Influence/Help/Hide/Tool/combat actions) carrying chosen skill/tool/ability/DC context where allowed; server validates/rolls; emits ordered `CheckResult` `ServerEvent`s plus resulting state changes/party-visible consequences. Passive scores/detection resolve server-side with no roll events.
- Visibility follows #10/#8/#11: public checks (combat, travel, Influence, Help) broadcast results to party; hidden checks (Stealth, secret-door/trap discovery, passive detection) emit only observer-appropriate events/state via per-observer filtered views (host observes as normal participant, no omniscience). Results saved in event history/state as needed for replay/debug; no separate skill protocol stream — additive ADR 0006.

## Relationships to earlier ADRs
- **ADR 0009 (#8)**: shares modifier/advantage pipeline, saves base formula, RNG state, action protocol/observer visibility.
- **ADR 0011 (#10)**: Passive Perception/Stealth detection, traps/secret doors/encounters, actions/time, hidden information filtering.
- **ADR 0012 (#11)**: tool proficiencies/categories and checks; equipment/armor Stealth Disadvantage; `InventoryRules` tool queries.
- **ADR 0013 (#12)**: derived proficiency/expertise sets from canonical progression state; feat/feature grants; ASI/feat prerequisite checks use ability/skill data.
- **#23**: feature/feat hooks add modifiers/advantage/check triggers; **#27** tools structured items; **#29** custom skills/tool references content remediation.

## Consequences

### Positive
- One pure check/passive/advantage implementation across every subsystem; deterministic rolls and structured auditable results.
- Mod-created custom skills and tools integrate through stable ids and shared derivation without engine changes.
- Hidden checks stay secret via existing observer-filtered protocol.

### Negative
- Custom skill schema/ModTool/validation (#29) is a companion prerequisite for modded skills; skill references in content need validation.
- Source-tracked derived proficiency/expertise calculations add complexity to character queries.
- Replacing mutable fields with derived state means all consumers must use `SkillRules`/`ProgressionRules` queries.

### Neutral
- Full details and rationale are on the `#25` resolution comment.
- No 2014 contests or group-check defaults; mods/content can use helpers explicitly.

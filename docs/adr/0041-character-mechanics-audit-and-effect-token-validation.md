# 0041: Character Mechanics Audit, Effect-Token Validation & Deferred Abilities

- **Status:** Accepted
- **Date:** 2026-12-26
- **Context / Issue:** [Character mechanics audit](https://github.com/toddcarnes/3drpg/issues/114)

## Context

A playtest audit compared class/subclass features, feats, and species traits against runtime rules. Some content tokens were silently ignored by `CharacterEffectRules`, some feats or class features had only sheet metadata, and most species traits were description-only JSON. The engine needs an explicit boundary between implemented rules, authored feature-runtime markers, and known deferred abilities so content authors do not accidentally ship silent no-ops.

## Decision

### 1. Supported token catalog and content validation

- `CharacterEffectContentValidator` validates every effect token on class/subclass features, option definitions/sets, feats, backgrounds, and species/lineage traits during `ContentPackLoader.Compose(validateDomainRules: true)` and ContentPipeline validation.
- Unknown token kinds are rejected. Implemented passive/modifier tokens are handled by `CharacterEffectRules.Derive`; feature-runtime/descriptor markers are recognized no-ops in passive derivation; explicitly deferred tokens are recorded in `CharacterEffectModifiers.DeferredEffects`.
- `extra-damage` currently accepts only `sneak-attack`; invalid variants fail validation. `damage-die-min` requires a numeric minimum and scope.

### 2. Implemented in this change

- **Alert (Initiative Proficiency):** adds proficiency bonus to initiative rolls in `CombatRules.StartCombat`.
- **Unarmored Defense:** Barbarian uses 10 + Dexterity + Constitution; Monk uses 10 + Dexterity + Wisdom and is disabled while wielding a shield. Armor overrides unarmored defense.
- **Great Weapon Fighting:** two-handed/versatile melee weapon damage dice treat rolls below the configured minimum (3) as that minimum.
- **Two-Weapon Fighting:** `light-weapon-bonus-attack-ability-damage` flags off-hand/Nick ability-modifier damage generically instead of relying only on feat-id checks.
- **Savage Attacker:** `weapon-damage-reroll` rolls weapon damage dice twice once per turn and uses the better total, marking the turn option.
- **Sneak Attack** remains implemented under #113.

### 3. Explicitly deferred (tracked as unsupported in this ADR, not silent)

These tokens are recognized and listed in `DeferredEffects`; they are not executed by passive/runtime rules yet:

- **Class active features:** Barbarian `rage` (Rage/Relentless/Persistent/Mindless Rage, plus paladin `aura-of-courage-10` token cleanup), Bard `bardic-inspiration`, Cleric/Paladin `channel-divinity`, Druid `wild-shape`, Druid/Wizard `resource-recovery` (Natural/Arcane Recovery), Fighter `extra-action` (Action Surge), and the `rage` marker on Aura of Courage.
- **Feats:** Alert `initiative-swap`; Grappler `grapple-on-hit` / `restrain`; Epic Boons `miss-reroll-or-critical`, `inspiration-or-reroll`, `bypass-damage-resistance`, `invisibility-in-dim-light-or-darkness`; Magic Initiate legacy `cantrips`/`level1-spell`/`spellcasting-ability` grant shell; Skilled legacy `skill-or-tool-proficiency`.
- **Species/lineage traits without mechanics tokens:** description-only narrative traits remain within the post-1.0 SRD content completeness boundary (ADR 0038) and are explicitly deferred:
  - Dragonborn: `draconic-ancestry`, `breath-weapon`, `damage-resistance`, `darkvision`, `draconic-flight`, lineage ancestry traits.
  - Dwarf: `darkvision`, `dwarven-resilience`, `dwarven-toughness`, `stonecunning`.
  - Elf: `darkvision`, `elven-lineage`, `fey-ancestry`, `trance`, Drow/High Elf/Wood Elf lineage spell/speed traits.
  - Gnome: `darkvision`, `gnomish-cunning`, `gnomish-lineage`, Forest/Rock Gnome lineage spell/device traits.
  - Goliath: `giant-ancestry`, `large-form`, `powerful-build`, giant lineage traits.
  - Halfling: `brave`, `halfling-nimbleness`, `luck`, `naturally-stealthy`.
  - Human: `resourceful` (passive token variant is not currently emitted).
  - Orc: `adrenaline-rush`, `darkvision`, `relentless-endurance`.
  - Tiefling: `darkvision`, `fiendish-legacy`, `otherworldly-presence`, Abyssal/Chthonic/Infernal lineage traits.

No content token was removed; sheet text remains visible with explicit dispositions here so players and authors know which effects are modeled.

## Addendum (2026-12-27, #210)

The class-active deferrals above are now implemented by the all-class feature runtime in [ADR 0055](0055-class-feature-runtime-and-pickpocketing.md). Barbarian `rage`, Bard `bardic-inspiration`, Cleric/Paladin `channel-divinity`, Druid `wild-shape`, Druid/Wizard `resource-recovery`, and Fighter `extra-action` are no longer recorded in `DeferredEffects`; every class/subclass feature carries a validated `passive:<feature-id>` marker and/or a runtime action/on-hit handler. Feat and species/lineage deferrals listed above remain explicitly deferred (with `deferred`/audited tokens still validated), except class feature tokens that were previously deferred. Pickpocketing is implemented as a first-class exploration subsystem with server/TUI/protocol support.

## Alternatives Considered

- **Fail all currently deferred tokens in ContentPipeline:** rejected; it would block the shipped SRD baseline before the deferred abilities are modeled.
- **Silently ignore unknown tokens:** rejected; this caused the original sheet-only ability problem.
- **Implement all class/epic-boon/species mechanics in one pass:** rejected due scope; the audited easy-to-model feats/passives were implemented now and the remainder recorded here.

## Consequences

- **Positive:** typos/unknown tokens fail content validation; Alert, Unarmored Defense, Great Weapon Fighting, Two-Weapon Fighting, and Savage Attacker work at runtime; deferred abilities are surfaced in diagnostics and documented.
- **Trade-offs / Risks:** Active class features and narrative species traits still rely on description/feature-runtime code paths until follow-up implementation; mods using new custom effect tokens must add engine support.
- **Tests / Verification:** Core regression tests cover token validation, Alert initiative, Unarmored Defense AC, Great Weapon Fighting damage floor, Savage Attacker reroll/once-per-turn, and Two-Weapon Fighting token derivation; ContentPipeline dev validation and all base/campaign packs pass.

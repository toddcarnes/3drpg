# 0055: All-Class Feature Runtime and Pickpocketing Subsystem

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issue:** [Implement complete class and subclass feature kits across all 12 classes (#210)](https://github.com/toddcarnes/3drpg/issues/210)

## Context

ADR 0041 explicitly deferred major class actives (Rage, Bardic Inspiration, Channel Divinity, Wild Shape, Arcane/Natural Recovery, Action Surge) and left many subclass features as description-only data. Pickpocketing had no interaction despite `CrimeCategory.Pickpocket` existing in content. #210 expands the scope from Rogue/Thief to every base class and subclass.

## Decision

### 1. Content-derived passive flags

- Every class/subclass feature's mechanics now carries a recognized `passive:<feature-id>` effect token. `CharacterEffectContentValidator` validates the `passive` kind and `CharacterEffectRules.Derive` records the unlocked flag in `CharacterEffectModifiers.PassiveFeatures`.
- `CharacterEffectRules.ClassFeatures.cs` derives scaled passive effects from flags, including Monk Unarmored Movement scaling, Ranger climb/swim speeds, Rogue save proficiencies (Slippery Mind), Sorcerer Draconic Resilience max HP/AC, condition immunities, and Radiant Strikes weapon-hit damage.
- Class active marker tokens (`rage`, `bardic-inspiration`, `channel-divinity`, `wild-shape`, `resource-recovery`, `extra-action`) are treated as implemented runtime descriptors rather than deferred effects; feat/species deferrals from ADR 0041 remain explicit.

### 2. Shared feature runtime and resource pools

- `ClassFeatureRules` exposes a runtime action catalog (`GetFeatureActions`), scaled resource maximums (`TryGetResourceMaximum`), rest recharge rules, and exploration activation (`TryActivateExploration`). Combat activation is resolved through `CombatActionKind.UseFeature` in `CombatRules.Features.cs`.
- Feature resources scale by class level/ability modifier: Rage, Bardic Inspiration, Channel Divinity (Cleric/Paladin), Wild Shape, Focus Points, Action Surge, Indomitable, Second Wind, Lay On Hands pool, Innate Sorcery, Stroke of Luck, Wholeness of Body, Nature's Veil, Dark One's Own Luck, Arcane/Natural Recovery, Favored Enemy, Magical Cunning, and subclass-limited uses. Existing `FeatureResourceUses` persistence is reused (no save schema bump).
- Active feature state persists through `ActiveEffect` entries on characters/combatants (for example `feature:rage-1`, `feature:steady-aim-3`, `feature:wild-shape-2:<form>`, `feature:innate-sorcery-1`).
- Combat integration covers action/bonus/reaction allowances, Rage/Reckless/Frenzy/Brutal Strike, Cunning Action (Dash/Disengage/Hide as Bonus Action), Steady Aim, Cunning Strike/Improved/Devious Strikes (die-cost riders, Poisoner's Kit gate, two riders with Improved), Uncanny Dodge, Reliable Talent, Evasion, Elusive, Stroke of Luck, Fast Hands (Utilize/pick-lock/disarm-trap; exploration pickpocket), Second-Story Work climb speed, Supreme Sneak hidden preservation behind cover, Use Magic Device fourth attunement/charge preservation/scroll rules, Thief's Reflexes second first-round turn, Action Surge, Second Wind/Tactical Shift, Indomitable, Stunning Strike, Quivering Palm, Monk's Focus (Flurry/Patient Defense/Step of the Wind), Open Hand Technique, Deflect Attacks/Energy, Lay On Hands/Restoring Touch, Paladin's Smite, Channel Divinity/Turn Undead/Sear Undead, Sacred Weapon, Holy Nimbus, Aura of Protection saves (including allies), Favored Enemy mark damage/Precise Hunter, Tireless, Nature's Veil, Innate Sorcery/Font of Magic/Sorcery Incarnate, Dragon Wings, Magical Cunning/Eldritch Master, Hurl Through Hell, Dark One's Blessing, Arcane Recovery, and Memorize Spell, plus passive critical thresholds, death-save Survivor, and initiative improvements.
- Unsupported/deferred class active tokens are no longer surfaced as deferred; feats/species tracked in ADR 0041 remain handled there.

### 3. Pickpocketing

- `PickpocketRules` validates non-combat state, adjacency, target contents, requested item/currency, and carrying capacity; rolls Dexterity (Sleight of Hand) using derived proficiency/Expertise, Reliable Talent, and active modifiers; transfers chosen item/currency on success; and returns `Detected=true` with no transfer on failure.
- Server handlers expose `GetPickpocketOptionsRequest` / `PickpocketOptionsResponse` and `ExplorationPickpocketRequest` / `PickpocketActionResponse`. Nearby static/generated merchants contribute live stock/copper; authored/generated NPCs contribute pocket items/copper. Successful theft mutates merchant stock or marks NPC pockets as picked; detected failure updates the target's attitude to Hostile and records the `Petty Theft` crime into the jurisdiction heat/bounty state.
- TUI adds `Class Feature` (`F5`) and `Pickpocket` (`F6`) key actions, target/item/currency pickers with Escape/Back handling, class feature action selection (options, target, amount, slot levels, spell selection), and character-sheet class feature/loading display.

### 4. Protocol and documentation

- Protocol revision bumps to **8** with new DTOs (`UseClassFeatureRequest`, `GetPickpocketOptionsRequest`, `PickpocketOptionsResponse`, `PickpocketTargetMessage`, `PickpocketItemMessage`, `ExplorationPickpocketRequest`, `PickpocketActionResponse`, `GameClassFeatureMessage`), `GameCharacterDetailResponse` key 71, and `CombatActionKind.UseFeature` wire value 19. Fingerprint is updated in protocol tests/docs/ADR 0006/GLOSSARY.
- Save schema remains **v11** because all feature state reuses existing progression/active-effect fields.
- API reference docs are regenerated.

## Consequences

- **Positive:** all 315 base/subclass features have structured mechanics and a non-deferred disposition; players can use class features in exploration and combat through a generic action flow; pickpocketing works for merchants and NPCs with crime consequences.
- **Trade-offs / Risks:** some narrative-heavy high-level feature riders (for example Paladin Smite of Protection, Words of Creation spell duplication, Tactical Master swapping, select summoning companions) are represented by their primary mechanical effect/state rather than bespoke mini-subsystems; future content should extend the runtime catalog and audit tests.
- **Verification:** `ClassFeatureKitTests`, `ClassFeatureServerTests`, protocol round-trip/handshake tests, TUI key-binding/help tests, full solution test suite, API generation, and protocol docs verification.

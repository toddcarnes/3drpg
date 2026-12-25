# 0026: Streamlined Solo Entry and Guided Character Creation

- **Status:** Accepted *(updates [0013](0013-progression-system-architecture.md), [0016](0016-lobby-friends-vault-architecture.md), and [0024](0024-campaigns-content-layering-and-save-lifecycle.md))*
- **Date:** 2026-12-24
- **Context / Issue:** [Streamlined Solo Entry & Guided Character Creation](https://github.com/toddcarnes/3drpg/issues/81); follow-up content decision [#90](https://github.com/toddcarnes/3drpg/issues/90)

## Context

Solo entry previously required selecting a campaign/world, entering a solo lobby, staging a vault character, readying up, and starting manually; an empty vault forced leaving for Character Vault creation. Character creation used comma-separated ability-score and background-increase text prompts, committed rolled 4d6 scores without preview/reroll confirmation, offered no name suggestions, and created immediately when the character name was submitted.

Pre-release breaking changes are authorized. The TUI remains the playable surface, co-op lobby behavior must remain intact, server validation and audit/repair semantics remain authoritative, and procedural content remains Watchtower-free.

## Decision

### 1. Guided solo entry without lobby ceremony

`Play Solo` runs a single coherent flow:

1. Choose an existing vault character, or create one inline. An empty vault goes straight into guided creation; a newly created character is automatically selected as the solo character.
2. Show a compact **World Setup** summary prefilled with defaults for the selected campaign. Default campaign selection prefers the first non-`tutorial` campaign (currently `endless-frontier`); procedural defaults use the first preset/theme, random seed, Medium size, default options, and no mods. Actions are **Start Game**, **Change Campaign**, **Customize World** (existing detailed world/mod wizard), and **Back**.
3. On Start Game, validate load order, create the solo lobby through the existing lobby APIs, stage the chosen character with the existing incomplete-character repair prompt when needed, mark ready, start the session, and enter gameplay directly. Co-op lobby behavior is unchanged.

`watchtower-frontier` is tagged `tutorial` for now (removing `starter`) and shown as **[Tutorial]** in campaign menus so generated worlds are the default experience; its long-term fate is deferred to #90. Legacy fallback constants remain unchanged in this ticket.

### 2. Shared guided creation wizard and first-class Review step

All creation entry points (inline solo creation and Character Vault creation) use one shared creation controller/wizard:

- Class, background, species/lineage, equipment, feature/language, spell, and details choices remain server-validated through the existing creation rules.
- Standard Array and Point Buy are edited with interactive menus; background increases use a menu-driven `+2/+1` or `+1/+1/+1` picker over the background's eligible abilities.
- Rolled 4d6 uses server-side preview/reroll/accept. Each roll advances the server RNG, but the draft changes only when the player accepts the scores by committing them through the normal creation choice.
- Live previews are server-derived from the current draft using the same Core rules as completion; unavailable values (such as AC/attacks before equipment) remain null. Preview requests are non-mutating.
- Details offers content-aware name suggestions generated through `NameGenerator` from composed campaign/content naming tables for the chosen species, with **Suggest Another**, suggested-name selection, or custom entry.
- The creation state machine gains a ninth **Review** step after Details. Submitting name/alignment advances to Review and does not create the character. Review displays the full server-derived summary (identity, abilities, HP, AC, initiative, proficiency, skills, attacks, equipment/currency, languages/features/traits/spells) with **Confirm & Create**, **Back to Edit** (any earlier choice step, preserving the draft), and **Cancel**. An explicit finalize request commits/vaults the character.
- Existing creation protocol clients/tests were updated to the explicit finalize flow; no compatibility shim preserves auto-complete-on-name behavior.

### 3. Protocol and service boundaries

- `CreationStepResponse` carries the live preview and `CreationPreviewMessage` DTO.
- Non-mutating `PreviewCreationRequest`/`PreviewCreationResponse`, `CreationRollScoresRequest`/`CreationRollScoresResponse`, and `CreationNameSuggestionsRequest`/`CreationNameSuggestionsResponse` support editing previews, rolls, and name suggestions without changing the draft (except rolls advancing server RNG).
- `CreationFinalizeRequest` explicitly commits a draft on Review.
- Both the server runtime handlers and `CharacterCreationService` implement the same semantics, and `CharacterCreationRules.BuildPreview` centralizes preview derivation so numbers cannot drift from final creation.

## Alternatives Considered

- **Keep auto-complete on `SetName` and hold confirmation in the TUI:** Rejected because pre-release breaking changes are allowed; a server-side Review state gives canonical preview/edit/finalize semantics and avoids client-side pending-character state.
- **Client-side preview/rolls/rules duplication:** Rejected to prevent drift from Core rules and preserve server authority.
- **Separate solo-only creation wizard:** Rejected so Character Vault and co-op creation do not diverge.
- **Keep Watchtower Frontier as default starter:** Rejected because generated worlds are now the intended main game; its removal/tutorial revamp is tracked in #90.

## Consequences

- **Positive:** Fewer steps from main menu to play for new solo players; no dead-end empty-vault loop; consistent, testable guided creation with authoritative previews, rerolls, names, and review; existing co-op lobby protocol remains intact.
- **Trade-offs / Risks:** Creation protocol/state now has a breaking Review/finalize contract and all tests/clients were migrated; preview builder must stay aligned with new creation mechanics; `watchtower-frontier` temporary `tutorial` tagging and fallback constants need resolution in #90.

## Addendum (#90 — Tutorial Campaign Finalized)

[ADR 0034](0034-watchtower-tutorial-campaign-and-starting-quests.md) resolves the interim state: `watchtower-frontier` is permanently positioned as **Watchtower Frontier Tutorial** with a guided auto-started tutorial quest, `CoreProtectedContent.DefaultCampaignId`/`TuiSaveSlots.DefaultCampaignId` now point to `endless-frontier` for main-game fallbacks, and `TutorialCampaignId` identifies the authored tutorial pack (legacy `Content`-root composition remains a documented authored-test convenience).
- **Tests:** Core preview/review tests, server service preview/roll/suggestion/finalize tests, protocol round-trip tests, and real-TCP TUI controller/solo-entry tests cover the new flow.

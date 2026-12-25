# 0034: Watchtower Frontier Tutorial Campaign & Starting Quests

- **Status:** Accepted *(updates [0024](0024-campaigns-content-layering-and-save-lifecycle.md) and [0026](0026-streamlined-solo-entry-and-guided-character-creation.md); resolves grilling ticket [#90](https://github.com/toddcarnes/3drpg/issues/90))*
- **Date:** 2026-12-25
- **Context / Issue:** [Decide fate of Watchtower Frontier (remove or revamp as Tutorial)](https://github.com/toddcarnes/3drpg/issues/90)

## Context

`Content/Campaigns/watchtower-frontier` began as the temporary authored test campaign and supplied nearly all authored-content regression coverage (scenes, dialogue, quests, merchants, factions, crimes, jurisdiction, loot, encounter tables). After `#81`, procedural `endless-frontier` became the intended main game and Watchtower Frontier received a temporary `tutorial` tag, `[Tutorial]` labeling in solo menus, and exclusion from default solo selection. However:

- its manifest still called it a “Standalone frontier test campaign”;
- `CoreProtectedContent.DefaultStarterCampaignId`, `TuiSaveSlots.DefaultStarterCampaignId`, server fallback composition, and legacy `JsonContentLoader("Content")` composition still pointed at `watchtower-frontier` as if it were the default starter campaign;
- the campaign had no guided onboarding path or step progression beyond the normal Clear the Collapsed Watchtower quest;
- there was no way for campaign metadata to auto-start content-driven quests at session start.

Removing the campaign would require migrating ~97 test/fixture references and losing authored-content coverage. Keeping it as a clearly labeled, genuinely guided Tutorial preserves coverage while making the player-facing role final and useful.

Pre-release breaking changes are authorized; no compatibility shims were added. Procedural world generation remains Watchtower-free.

## Decision

### 1. Keep and position Watchtower Frontier as the Tutorial campaign

- Retain the `watchtower-frontier` pack id and authored content, but finalize its identity:
  - name **Watchtower Frontier Tutorial**;
  - description frames the guided tutorial path (exploration, dialogue, merchants, resting, searching, combat, quests);
  - tags `tutorial`, `onboarding`, `authored`, `frontier`, `village`;
  - version bumped to `1.1.0`.
- Solo/World Setup default selection continues to prefer non-tutorial campaigns (`endless-frontier`); TUI campaign labels avoid duplicating `[Tutorial]` when the pack name already contains “Tutorial”.
- `CoreProtectedContent` replaces `DefaultStarterCampaignId` with:
  - `DefaultCampaignId = "endless-frontier"` (main-game default for server fallback, mod compatibility fallback, save/load/world-creation fallback, and creation naming);
  - `TutorialCampaignId = "watchtower-frontier"` (authored tutorial identity for explicit selection, fixtures, and tests).
- `TuiSaveSlots` replaces `DefaultStarterCampaignId` with `DefaultCampaignId = "endless-frontier"`.
- Legacy `JsonContentLoader("Content")` composition remains Base + `TutorialCampaignId`, explicitly documented as a legacy/test authored-content convenience rather than the main-game default. Tests/fixtures that intentionally use Watchtower scenes pass `CampaignId = "watchtower-frontier"` explicitly.

### 2. Starting quests metadata

- `CampaignMetadata`/`pack.schema.json` gain optional `startingQuestIds` (array of quest ids, unique). `ContentPackLoader` validates every id exists in composed quests (`missing_starting_quest`).
- On authored campaign session start, the server creates the authored `SessionWorldRuntime`, applies `StartQuest` effects for each configured starting quest (auto-tracking the first when no quest is tracked), records the starting scene as visited, and appends initial quest feedback to the session log. Starting quests persist through the existing `WorldRuntimeState.Quests` snapshot.
- `GameSnapshotResponse.IsTutorialCampaign` reports whether the active session's campaign pack carries the `tutorial` tag.

### 3. Guided tutorial quest and authored progression

- New `watchtower-tutorial` quest (“Welcome to Watchtower Village”) is listed in `startingQuestIds`, auto-started and tracked:
  1. **Meet Captain Bren** — `Interact captain-bren`; talking to him advances the stage.
  2. **Accept the Watchtower Job** — `DialogueChoice ask-situation` plus `QuestStatus clear-the-watchtower Active` (covers standard acceptance and Persuasion negotiation paths).
  3. **Prepare in the Village** — required `Visit collapsed-watchtower`; optional visits to the Quartermaster, Apothecary, and Hearthstone Inn rest (`Interact` targets).
  4. **Clear the Collapsed Watchtower** — required `Kill goblin-warrior` (matches the goblin patrol); optional `WorldFlag watchtower.ledger_recovered` from searching the ruins.
  5. **Report to Captain Bren** — `DialogueChoice report-victory`.
  6. **Tutorial Complete** — terminal outcome emitting a completion message and setting `watchtower.tutorial_completed`; no duplicate rewards (the existing `clear-the-watchtower` quest remains intact and keeps its rewards/outcomes/tests).
- `SessionWorldRuntime` authored quest progression now handles `Visit` (scene visits), `Interact` (NPC/merchant interactions, plus the scene `interact-rest` location trigger when rest completes), and exposes `SyncQuestProgress` so world-flag updates from search/journal flows evaluate stage transitions. Existing Kill/DialogueChoice/WorldFlag progression is preserved.
- TUI shows a one-time Tutorial Campaign briefing (controls + current step via `ClientSettings.TutorialBriefingSeen`), a persistent `TUTORIAL` header tag, and a `TUTORIAL STEP` block driven by the auto-tracked quest; the existing tracked HUD/journal continue to show objective progress and locations.

## Alternatives Considered

- **Remove Watchtower Frontier entirely:** rejected; large fixture/test migration and loss of authored-content regression coverage.
- **Expand `clear-the-watchtower` in place:** rejected; existing stage/objective ids are asserted by tests and separate tutorial guidance keeps the job quest stable.
- **Static hint overlay without objectives:** rejected; lacks progression checks and journal/HUD integration.
- **Keep legacy default pointing at Watchtower:** rejected; leaves the Tutorial implied as the main default on server/save fallbacks and preserves misleading “starter” naming.

## Consequences

- **Positive:** Watchtower Frontier is honestly labeled and genuinely guided; starting quests are content-driven for any authored campaign; authored Visit/Interact/rest progression closes a gap used by onboarding; authored coverage is preserved; main-game defaults are unambiguous.
- **Trade-offs / Risks:** Breaking renames of `DefaultStarterCampaignId` and TUI save-slot constant; tests that use Watchtower scenes must specify `CampaignId` explicitly when starting lobbies; legacy `Content`-root loading retains a documented authored tutorial convenience.
- **Tests:** Core pack-loader tests cover composed tutorial metadata/starting quests and missing-starting-quest validation; protocol round-trip covers `IsTutorialCampaign`; TUI helper/settings tests cover tutorial briefing and flag persistence; TCP E2E covers auto-start, stage progression through dialogue/merchant/travel/combat/turn-in, and tutorial completion.

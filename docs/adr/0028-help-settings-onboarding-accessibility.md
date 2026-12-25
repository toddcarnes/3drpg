# 0028: Help, Pause/Settings, Onboarding, and Accessibility

- **Status:** Accepted *(updates [0016](0016-lobby-friends-vault-architecture.md) and the TUI client preferences surface)*
- **Date:** 2026-12-24
- **Context / Issue:** [Help, Pause/Settings, Onboarding & Accessibility](https://github.com/toddcarnes/3drpg/issues/83)
- **Deferred to [#72](https://github.com/toddcarnes/3drpg/issues/72):** localization, audio, and controller/gamepad support remain deferred backlog items.

## Context

The TUI had no in-game help/controls overlay, no pause/system menu, and no first-run guidance. `Q`/`Esc` left the game immediately, storage directories were the only persisted client setting, the map renderer reset every launch, keybindings were hardcoded, and lobby rule variants (`MulticlassingEnabled`, `MilestoneLeveling`, `EncumbranceVariant`, `WeightlessCoins`) existed in the protocol but were not exposed in the TUI. There were no contrast/colorblind/compact display options or small-terminal handling.

Pre-release breaking changes are authorized. The TUI remains the playable surface, server state remains authoritative, procedural content remains Watchtower-free, and no new game mechanics beyond TUI usability were introduced (Hide/LOS/surprise stay owned by #71).

## Decision

### 1. Pause/system menu and leave safety

`Q` (rebindable Pause action) and `Esc` (fixed system key) open a pause/system menu during active gameplay and observer viewing. The menu offers Resume, Save Game, Help & Controls, Settings, and Leave Game (observers get Stop Watching). Leaving happens only through the explicit leave choice, which reuses the existing confirmation and autosave/exit-safety flow from Tickets 1 and 5. `Esc` closes the pause menu and resumes; it never exits directly.

### 2. Context-sensitive help and controls

`?` (rebindable Help default) or `F1` (fixed alias) opens a help overlay filtered to the current mode (local exploration, combat, overland, observer) plus global keys and fixed menu navigation. Help is also reachable from the pause menu and a main-menu `Help & Controls` entry. Displayed keys reflect active bindings.

### 3. Key rebinding

Global actions (`Help`, `Pause`) and all gameplay actions are rebindable from Settings > Controls (Keybindings). Capturing a key supports single keys with optional Ctrl/Alt modifiers; `Esc` cancels capture and `Delete` resets the selected action. Reserved fixed keys (arrows, Enter, Esc, F1, PgUp/PgDn/Home/End) cannot be assigned. Digit keys `0`–`9` are bindable to gameplay actions; menu number-key selection is modal and does not share the gameplay input loop, so digits remain fixed only inside choice menus and text prompts. Assigning a key already used by another action with overlapping mode contexts swaps the two bindings atomically. Menu/dialog navigation and text entry stay fixed. `Esc` remains a fixed system key (menu cancel/back and gameplay pause), `F1` remains a fixed Help alias, and Enter/arrows stay fixed gameplay aliases where they existed. Per-action reset and Reset All to Defaults are provided.

### 4. Client settings persistence

The existing OS app-data `settings.json` is now a versioned `ClientSettings` document covering storage directories, map renderer selection, display/accessibility toggles, keybinding overrides, and onboarding-seen flags. It loads once at startup with safe defaults on missing or corrupt files and is written atomically (temp file + replace). Display, map renderer, and keybinding changes apply immediately; storage directory changes retain the restart-local-server note. The map renderer selection persists across launches whether changed in Settings > Display or via its rebindable cycle action.

### 5. Accessibility and terminal handling

- **High Contrast:** rewrites dim/grey markup to bright white in primary panels/prompts and switches disabled/detail console colors to white.
- **Colorblind-Safe:** health and danger accents use a colorblind-friendly palette and append explicit `[OK]`/`[HURT]`/`[DOWN]`/`[DEAD]` labels so color is never the only cue.
- **Compact Layout:** removes blank action-panel lines and reduces visible log rows.
- **UI scale:** documented as terminal emulator zoom (Settings > Display provides info); not simulated inside the TUI.
- **Small/narrow terminals:** pure `TuiDisplayPolicy` computes layout. Below 100 columns the dashboard hides side panels and renders a stacked view with a party header strip; below a 60×20 floor a resize notice replaces the broken screen until the terminal is enlarged.

### 6. First-run onboarding

A first-run welcome panel appears on the first authenticated main-menu visit, with one-time creation hints before the first character creation wizard and a one-time gameplay hint on first entering a game (controls, pause/save/leave safety). Seen flags persist in client settings; Help remains available at all times.

### 7. Lobby rule variants in the TUI

A `Rules & Variants` editor toggles `MulticlassingEnabled`, `MilestoneLeveling`, `EncumbranceVariant`, and `WeightlessCoins`. It is available in solo World Setup and to co-op lobby hosts before starting (both from the procedural world-settings editor and a standalone host action). Solo choices flow through `CreateSoloLobbySettings`; co-op changes flow through `UpdateLobbySettings`. Non-host lobby members see the active rules read-only in the lobby summary. Choices are per-game-setup, not persisted client preferences.

## Alternatives Considered

- **Keep direct `Q`/`Esc` leave:** rejected; accidental exits and inconsistent with a modern pause/settings surface.
- **Full action rebinding including menus/text:** rejected; destabilizes text entry and dialog navigation.
- **Separate `preferences.json`:** rejected; one versioned client-local settings document avoids split storage.
- **Simulated UI scale presets:** rejected; terminal emulator zoom is the appropriate TUI scale control, with Compact Layout for density.
- **Reflow all content to arbitrary widths:** rejected; a 60×20 floor with a clear resize notice is deterministic and avoids garbled tables.

## Consequences

- **Positive:** players can find controls contextually, pause safely to save/settings/help/leave, rebind actions with swaps/resets, persist renderer and accessibility preferences, set lobby rule variants from solo and co-op setup, and use the TUI on narrow/high-contrast terminals.
- **Trade-offs / Risks:** `settings.json` schema advanced to version 1 with no backward-compatibility shim required; keybinding conflicts are context-aware (actions in disjoint modes may share keys); `?`/`F1` and `Esc` behavior changes are breaking pre-release TUI changes.
- **Tests:** Integration tests cover settings round-trip/corruption recovery, startup loading, keybinding defaults/contexts/reserved-key rejection/swaps/resets/serialization, help surface content, display/theme/policy helpers, onboarding text, rule helper toggles, and TCP solo/host lobby rule updates.

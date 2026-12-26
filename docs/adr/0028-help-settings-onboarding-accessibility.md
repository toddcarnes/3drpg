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

## Addendum (#91 - Item & Spell Hotbar)

- **Slot model and keys**: Ten fixed hotbar slots labeled `0`–`9` bind either a usable inventory item content id or a castable spell content id (not inventory entry ids). Unmodified `0`–`9` are reserved for hotbar slots in local exploration and combat; Settings > Controls rejects binding unmodified digits to gameplay actions, and persisted unmodified-digit overrides from earlier versions are ignored on load. Modifier+digit bindings (such as `Ctrl+1`) remain allowed. Digits stay fixed for menu selection, and the hotbar is inactive in overland and observer views. This is a pre-release breaking change to the `#83` digit-bindability behavior.
- **Client-local persistence**: `ClientSettings` schema advances to version 2 and adds `Hotbars`, a per-`CharacterId` map of fixed ten-slot arrays holding action kind, content id, and cached display name. The settings are normalized on load/save (invalid keys/entries, out-of-range slots, and duplicate actions are dropped; empty characters are removed). No protocol, server, or save-schema changes were made; the hotbar remains a client convenience while server rules remain authoritative.
- **Assignment UX**: Inventory item detail exposes **Assign to Hotbar…** for usable items, Spellbook exposes **Assign to Hotbar…** for castable spells, and the in-game Pause menu adds a **Hotbar** manager listing all slots with availability, replace/clear actions, and Clear All. Assigning an action to a new slot moves it (one binding per action); replacing a different occupant requires confirmation. Bindings are sticky until explicitly cleared/overwritten or All Settings are reset, remaining visible as unavailable when items are depleted or spells unprepared/removed.
- **Triggering and feedback**: Pressing a bound digit skips the item/spell entry picker and reuses the existing downstream prompts (slot/feature-cast level, targeting/area placement, familiar form, Metamagic, item target selection) and server validation. Empty slots report an unassigned-slot message; unavailable slots report specific reasons (none in inventory, not usable, offensive item outside combat, not prepared, not usable outside combat, unsupported, no longer available). Wrong-turn combat presses reuse the existing turn message. No picker fallback or unnecessary server request is used for client-detected unavailable/empty slots.
- **Presentation**: Local exploration and combat dashboards render a compact `HOTBAR` strip in the ACTIONS panel with digits, names, quantity/charges or spell level summaries, `—` for empty, and dimmed `!` markers for unavailable entries; narrow layouts without side panels render a condensed truncated hotbar line in the command footer instead. Help, onboarding, and keybinding text document the reserved digits and assignment paths.
- **Tests**: `HotbarExperienceTests` covers digit detection, move/dedupe normalization, per-character settings normalization/persistence, slot availability states/messages, inventory charge/quantity summaries, strip wrapping/footer truncation, and legacy digit override rejection; `HelpSettingsAccessibilityTests` covers settings v2 hotbar round-trip and keybinding/help changes; `InventoryMerchantExperienceEndToEndTests` asserts the new inventory assignment action.

## Addendum (#71 - Hide Key, Hidden Status & Last-Known Markers)

- Adds rebindable exploration `Hide` action (default `H`, LocalScene context only; Combat Tactical Preview remains `H` in combat, and combat Hide lives in Combat Actions).
- Help/onboarding/ACTIONS text document Hide and last-known markers; party/combatant status summaries show `Hidden (Stealth N)` only when the owner-visible `HiddenCheckTotal` is provided; map legend/ASCII/DawnLike renderers support the dimmed non-interactive `?` last-known marker.

## Addendum (#70 - Overland View & Inspector Keys, Help, Onboarding)

- Adds rebindable `CycleOverlandView` action (default `M`, Overland context) toggling the overland map between Local and Overview, and `ToggleInspector` (default `F4`, all play contexts) toggling the playtest inspector overlay.
- Overland/local help text documents the view toggle, inspector key, expanded terrain/site/fog/route-preview legend, and compact local scene glyph legend; onboarding hints mention the overland view toggle and inspector key (seed host-only); ACTIONS/command bars show the new controls.

## Addendum (#94 - Platform, Input & Accessibility Scope)

Decisions recorded from #94 (Deferred Capabilities & Pre-1.0 Scope):

- **Audio & voice:** Music, sound effects, voice acting, and TUI audio cues remain on the pre-1.0 watchlist and are not promoted into 1.0. The TUI stays text-only and keyboard-only with no audio cues; non-AI voice acting is not ruled out forever, while LLM/AI-generated voice remains out of scope. Any future audio/voice implementation is owned by the Godot clients (#17/#51).
- **Gamepad & mouse:** Gamepad and mouse support remain on the pre-1.0 watchlist and are owned by the Godot clients (#17/#51). The TUI remains keyboard-only, and the protocol stays input-agnostic with existing semantic requests unchanged. No separate input-abstraction ticket is promoted.
- **Screen-reader & audio accessibility:** Beyond the delivered TUI visual/accessibility settings (High Contrast, Colorblind-Safe, Compact Layout, key rebinding, narrow-terminal handling), screen-reader and audio accessibility remain on the pre-1.0 watchlist. The baseline is terminal text with screen readers; if a TUI screen-reader/plain-text mode is pulled in before 1.0 it is a focused TUI ticket, while audio accessibility is owned by the Godot clients.
- **Follow-through:** No implementation tickets were promoted. The same dispositions are recorded in the #72 pre-1.0 watchlist, #93's decisions, and ownership notes on #17/#51; existing TUI playability and the #66 protocol contract are unchanged.

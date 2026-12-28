// <copyright file="KeyBindings.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;

/// <summary>Gameplay mode contexts used to scope keybinding conflict checks.</summary>
[Flags]
internal enum KeyContext
{
    /// <summary>No context.</summary>
    None = 0,

    /// <summary>Local exploration mode.</summary>
    LocalScene = 1,

    /// <summary>Combat mode.</summary>
    Combat = 2,

    /// <summary>Overland map mode.</summary>
    Overland = 4,
}

/// <summary>Definition of one rebindable key action.</summary>
/// <param name="Id">Stable action id persisted in settings.</param>
/// <param name="Label">Player-facing action label.</param>
/// <param name="Group">Help/controls group label.</param>
/// <param name="Contexts">Mode contexts in which the action can fire.</param>
/// <param name="DefaultKey">Default key token.</param>
internal sealed record KeyActionDefinition(
    string Id,
    string Label,
    string Group,
    KeyContext Contexts,
    string DefaultKey);

/// <summary>Stable key action ids and default action definitions.</summary>
internal static class KeyActions
{
    /// <summary>Open help and controls.</summary>
    public const string Help = "help";

    /// <summary>Open the pause/system menu.</summary>
    public const string Pause = "pause";

    /// <summary>Move or explore up.</summary>
    public const string MoveUp = "move_up";

    /// <summary>Move or explore down.</summary>
    public const string MoveDown = "move_down";

    /// <summary>Move or explore left.</summary>
    public const string MoveLeft = "move_left";

    /// <summary>Move or explore right.</summary>
    public const string MoveRight = "move_right";

    /// <summary>Move or explore up-left diagonally.</summary>
    public const string MoveUpLeft = "move_up_left";

    /// <summary>Move or explore up-right diagonally.</summary>
    public const string MoveUpRight = "move_up_right";

    /// <summary>Move or explore down-left diagonally.</summary>
    public const string MoveDownLeft = "move_down_left";

    /// <summary>Move or explore down-right diagonally.</summary>
    public const string MoveDownRight = "move_down_right";

    /// <summary>Attack the current combat target.</summary>
    public const string Attack = "attack";

    /// <summary>Cycle the combat target.</summary>
    public const string CycleTarget = "cycle_target";

    /// <summary>Take a combat special action.</summary>
    public const string CombatAction = "combat_action";

    /// <summary>Use a combat bonus action.</summary>
    public const string BonusAction = "bonus_action";

    /// <summary>Open a nearby merchant in exploration.</summary>
    public const string Shop = "shop";

    /// <summary>Talk to nearby NPCs.</summary>
    public const string Talk = "talk";

    /// <summary>Travel through a local scene exit.</summary>
    public const string TravelExit = "travel_exit";

    /// <summary>Travel to a discovered overland site.</summary>
    public const string OverlandTravel = "overland_travel";

    /// <summary>Enter the site on the current overland tile.</summary>
    public const string EnterSite = "enter_site";

    /// <summary>Drop into the wilderness on the current overland tile.</summary>
    public const string DropIn = "drop_in";

    /// <summary>Cycle overland travel pace.</summary>
    public const string CyclePace = "cycle_pace";

    /// <summary>Cycle overland map view between local and full-world overview.</summary>
    public const string CycleOverlandView = "cycle_overland_view";

    /// <summary>Toggle the playtest inspector/diagnostics overlay.</summary>
    public const string ToggleInspector = "toggle_inspector";

    /// <summary>Continue interrupted travel.</summary>
    public const string ContinueTravel = "continue_travel";

    /// <summary>Open in-game chat input.</summary>
    public const string OpenChat = "open_chat";

    /// <summary>Open the quest journal.</summary>
    public const string Journal = "journal";

    /// <summary>Open factions and law status.</summary>
    public const string Factions = "factions";

    /// <summary>Open the save menu.</summary>
    public const string Save = "save";

    /// <summary>Export the procedural world.</summary>
    public const string Export = "export";

    /// <summary>Climb/ascend a vertical connector at the current cell.</summary>
    public const string ClimbUp = "climb_up";

    /// <summary>Descend a vertical connector at the current cell.</summary>
    public const string ClimbDown = "climb_down";

    /// <summary>Interact with a door.</summary>
    public const string DoorInteraction = "door";

    /// <summary>End the current combat turn.</summary>
    public const string EndTurn = "end_turn";

    /// <summary>Interact with a trap.</summary>
    public const string TrapInteraction = "trap";

    /// <summary>Search the current area.</summary>
    public const string Search = "search";

    /// <summary>Hide in exploration using Dexterity (Stealth).</summary>
    public const string Hide = "hide";

    /// <summary>Open the character sheet.</summary>
    public const string CharacterSheet = "character_sheet";

    /// <summary>Open the inventory browser.</summary>
    public const string Inventory = "inventory";

    /// <summary>Open the spellbook.</summary>
    public const string Spellbook = "spellbook";

    /// <summary>Pick up loot.</summary>
    public const string Loot = "loot";

    /// <summary>Open level-up choices.</summary>
    public const string LevelUp = "level_up";

    /// <summary>Cast a spell.</summary>
    public const string CastSpell = "cast_spell";

    /// <summary>Use an item.</summary>
    public const string UseItem = "use_item";

    /// <summary>Take a rest.</summary>
    public const string Rest = "rest";

    /// <summary>Open the combat tactical preview screen.</summary>
    public const string CombatPreview = "combat_preview";

    /// <summary>Cycle the local-scene map renderer.</summary>
    public const string CycleMapRenderer = "cycle_map_renderer";

    /// <summary>Open the class/subclass feature action picker.</summary>
    public const string ClassFeature = "class_feature";

    /// <summary>Pickpocket a nearby NPC or merchant.</summary>
    public const string Pickpocket = "pickpocket";

    private const KeyContext AllPlay = KeyContext.LocalScene | KeyContext.Combat | KeyContext.Overland;
    private const KeyContext LocalAndCombat = KeyContext.LocalScene | KeyContext.Combat;

    /// <summary>Gets all rebindable action definitions in display order.</summary>
    public static IReadOnlyList<KeyActionDefinition> All { get; } = new[]
    {
        new KeyActionDefinition(Help, "Help & Controls", "Global", AllPlay, "?"),
        new KeyActionDefinition(ToggleInspector, "Toggle Inspector Overlay", "Global", AllPlay, "F4"),
        new KeyActionDefinition(Pause, "Pause / System Menu", "Global", AllPlay, "Q"),
        new KeyActionDefinition(MoveUp, "Move Up / Explore North", "Movement", AllPlay, "W"),
        new KeyActionDefinition(MoveDown, "Move Down / Explore South", "Movement", AllPlay, "S"),
        new KeyActionDefinition(MoveLeft, "Move Left / Explore West", "Movement", AllPlay, "A"),
        new KeyActionDefinition(MoveRight, "Move Right / Explore East", "Movement", AllPlay, "D"),
        new KeyActionDefinition(MoveUpLeft, "Move Up-Left / Explore North-West", "Movement", AllPlay, "NumPad7"),
        new KeyActionDefinition(MoveUpRight, "Move Up-Right / Explore North-East", "Movement", AllPlay, "NumPad9"),
        new KeyActionDefinition(MoveDownLeft, "Move Down-Left / Explore South-West", "Movement", AllPlay, "NumPad1"),
        new KeyActionDefinition(MoveDownRight, "Move Down-Right / Explore South-East", "Movement", AllPlay, "NumPad3"),
        new KeyActionDefinition(Attack, "Attack Target (combat)", "Combat", KeyContext.Combat, "Spacebar"),
        new KeyActionDefinition(CycleTarget, "Cycle Target", "Combat", KeyContext.Combat, "Tab"),
        new KeyActionDefinition(CombatAction, "Combat Action (Dash/Dodge/Shove...)", "Combat", KeyContext.Combat, "X"),
        new KeyActionDefinition(BonusAction, "Bonus Action", "Combat", KeyContext.Combat, "B"),
        new KeyActionDefinition(EndTurn, "End Turn", "Combat", KeyContext.Combat, "E"),
        new KeyActionDefinition(CombatPreview, "Combat Tactical Preview", "Combat", KeyContext.Combat, "H"),
        new KeyActionDefinition(Talk, "Talk to NPCs / Merchants", "Exploration", LocalAndCombat, "N"),
        new KeyActionDefinition(TravelExit, "Travel Through Exit", "Exploration", LocalAndCombat, "O"),
        new KeyActionDefinition(ClimbUp, "Climb / Ascend Connector", "Exploration", KeyContext.LocalScene, "Shift+W"),
        new KeyActionDefinition(ClimbDown, "Descend Connector", "Exploration", KeyContext.LocalScene, "Shift+S"),
        new KeyActionDefinition(DoorInteraction, "Interact with Door", "Exploration", KeyContext.LocalScene, "E"),
        new KeyActionDefinition(TrapInteraction, "Disarm Trap", "Exploration", LocalAndCombat, "T"),
        new KeyActionDefinition(Search, "Search Area", "Exploration", LocalAndCombat, "F"),
        new KeyActionDefinition(Hide, "Hide", "Exploration", KeyContext.LocalScene, "H"),
        new KeyActionDefinition(Loot, "Pick Up Loot", "Exploration", LocalAndCombat, "G"),
        new KeyActionDefinition(LevelUp, "Level Up", "Exploration", LocalAndCombat, "L"),
        new KeyActionDefinition(Rest, "Rest", "Exploration", LocalAndCombat | KeyContext.Overland, "R"),
        new KeyActionDefinition(CycleMapRenderer, "Cycle Map Renderer", "Exploration", AllPlay, "P"),
        new KeyActionDefinition(OverlandTravel, "Travel to Site", "Overland", KeyContext.Overland, "O"),
        new KeyActionDefinition(EnterSite, "Enter Site", "Overland", KeyContext.Overland, "E"),
        new KeyActionDefinition(DropIn, "Drop into Wilderness", "Overland", KeyContext.Overland, "X"),
        new KeyActionDefinition(CyclePace, "Cycle Travel Pace", "Overland", KeyContext.Overland, "G"),
        new KeyActionDefinition(CycleOverlandView, "Cycle Overland Map View (Local/Overview)", "Overland", KeyContext.Overland, "M"),
        new KeyActionDefinition(ContinueTravel, "Continue Interrupted Travel", "Overland", KeyContext.Overland, "T"),
        new KeyActionDefinition(OpenChat, "Open In-Game Chat", "Shared", AllPlay, "/"),
        new KeyActionDefinition(Journal, "Quest Journal", "Shared", AllPlay, "J"),
        new KeyActionDefinition(Factions, "Factions & Law", "Shared", AllPlay, "K"),
        new KeyActionDefinition(Save, "Save Game", "Shared", AllPlay, "V"),
        new KeyActionDefinition(Export, "Export World", "Shared", AllPlay, "Y"),
        new KeyActionDefinition(CharacterSheet, "Character Sheet", "Shared", AllPlay, "C"),
        new KeyActionDefinition(Inventory, "Inventory", "Shared", AllPlay, "I"),
        new KeyActionDefinition(Spellbook, "Spellbook", "Shared", LocalAndCombat, "M"),
        new KeyActionDefinition(CastSpell, "Cast Spell", "Shared", LocalAndCombat, "Z"),
        new KeyActionDefinition(UseItem, "Use Item", "Shared", LocalAndCombat, "U"),
        new KeyActionDefinition(ClassFeature, "Use Class Feature", "Shared", LocalAndCombat, "F5"),
        new KeyActionDefinition(Pickpocket, "Pickpocket Nearby Target", "Exploration", KeyContext.LocalScene, "F6"),
    };

    private static readonly Dictionary<string, KeyActionDefinition> ById =
        All.ToDictionary(definition => definition.Id, StringComparer.Ordinal);

    /// <summary>Finds an action definition by id.</summary>
    /// <param name="id">Action id.</param>
    /// <returns>Definition, or null when unknown.</returns>
    public static KeyActionDefinition? Find(string id)
        => ById.GetValueOrDefault(id);
}

/// <summary>Result of attempting to bind a captured key to an action.</summary>
/// <param name="Success">True when the binding was applied.</param>
/// <param name="Error">Rejection reason when not applied.</param>
/// <param name="SwappedActionId">Action that was swapped to the previous key, when applicable.</param>
/// <param name="SwappedKey">New key assigned to the swapped action, when applicable.</param>
/// <param name="AssignedKey">Display key assigned to the target action.</param>
internal readonly record struct KeyBindResult(
    bool Success,
    string? Error = null,
    string? SwappedActionId = null,
    string? SwappedKey = null,
    string? AssignedKey = null);

/// <summary>
/// Stateful keybinding map with context-aware conflict detection, atomic swaps, and capture validation.
/// </summary>
internal sealed class KeyBindingSet
{
    private readonly Dictionary<string, string> bindings = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="KeyBindingSet"/> class from persisted overrides.
    /// </summary>
    /// <param name="overrides">Optional action id to key token overrides.</param>
    public KeyBindingSet(IReadOnlyDictionary<string, string>? overrides = null)
    {
        foreach (var definition in KeyActions.All)
        {
            this.bindings[definition.Id] = definition.DefaultKey;
        }

        if (overrides is null)
        {
            return;
        }

        foreach (var pair in overrides)
        {
            if (KeyActions.Find(pair.Key) is null || string.IsNullOrWhiteSpace(pair.Value))
            {
                continue;
            }

            if (!TryNormalizeStoredToken(pair.Value, out var token))
            {
                continue;
            }

            if (token.Length == 2 && token[0] == 'D' && char.IsDigit(token[1]))
            {
                token = token[1].ToString();
            }

            if (token.Length == 1 && char.IsDigit(token[0]))
            {
                continue;
            }

            if (this.FindConflictingOwner(pair.Key, token) is not null)
            {
                continue;
            }

            this.bindings[pair.Key] = token;
        }
    }

    /// <summary>Gets every action id and its active key token.</summary>
    public IReadOnlyDictionary<string, string> AllBindings => this.bindings;

    /// <summary>Gets the active key token for an action.</summary>
    /// <param name="actionId">Action id.</param>
    /// <returns>Canonical key token.</returns>
    public string GetToken(string actionId) => this.bindings[actionId];

    /// <summary>Gets the display label for the active key of an action.</summary>
    /// <param name="actionId">Action id.</param>
    /// <returns>Short player-facing key label.</returns>
    public string FormatKey(string actionId) => FormatToken(this.bindings[actionId]);

    /// <summary>Formats a canonical key token for display.</summary>
    /// <param name="token">Canonical token.</param>
    /// <returns>Player-facing label.</returns>
    public static string FormatToken(string token)
    {
        if (string.Equals(token, "Spacebar", StringComparison.Ordinal))
        {
            return "Space";
        }

        var parts = token.Split('+');
        if (parts.Length > 1 && parts[^1].Length == 2 && parts[^1][0] == 'D' && char.IsDigit(parts[^1][1]))
        {
            parts[^1] = parts[^1][1].ToString();
            return string.Join('+', parts);
        }

        return token;
    }

    /// <summary>Returns only overrides that differ from defaults, for persistence.</summary>
    /// <returns>Override dictionary.</returns>
    public Dictionary<string, string> ToOverridesDictionary()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var definition in KeyActions.All)
        {
            var token = this.bindings[definition.Id];
            if (!string.Equals(token, definition.DefaultKey, StringComparison.Ordinal))
            {
                result[definition.Id] = token;
            }
        }

        return result;
    }

    /// <summary>Resolves a pressed key to an action id active in the supplied context.</summary>
    /// <param name="keyInfo">Pressed key.</param>
    /// <param name="context">Active gameplay context.</param>
    /// <returns>Matched action id, or null.</returns>
    public string? MatchAction(ConsoleKeyInfo keyInfo, KeyContext context)
    {
        foreach (var definition in KeyActions.All)
        {
            if ((definition.Contexts & context) == 0)
            {
                continue;
            }

            if (MatchesToken(this.bindings[definition.Id], keyInfo))
            {
                return definition.Id;
            }
        }

        return null;
    }

    /// <summary>Attempts to bind a captured key to an action.</summary>
    /// <param name="actionId">Action id being rebound.</param>
    /// <param name="keyInfo">Captured key.</param>
    /// <returns>Binding result including swap details or rejection reason.</returns>
    public KeyBindResult Bind(string actionId, ConsoleKeyInfo keyInfo)
    {
        var definition = KeyActions.Find(actionId);
        if (definition is null)
        {
            return new KeyBindResult(false, Error: "Unknown action.");
        }

        if (!TryCreateToken(keyInfo, out var token, out var error))
        {
            return new KeyBindResult(false, Error: error);
        }

        var previous = this.bindings[actionId];
        if (string.Equals(previous, token, StringComparison.Ordinal))
        {
            return new KeyBindResult(true, AssignedKey: FormatToken(token));
        }

        var owner = this.FindConflictingOwner(actionId, token);
        if (owner is not null)
        {
            this.bindings[actionId] = token;
            this.bindings[owner] = previous;
            if (this.FindConflictingOwner(owner, previous) is { } thirdParty && !string.Equals(thirdParty, actionId, StringComparison.Ordinal))
            {
                this.bindings[actionId] = previous;
                this.bindings[owner] = token;
                return new KeyBindResult(false, Error: $"Swap would conflict with '{KeyActions.Find(thirdParty)?.Label ?? thirdParty}'.");
            }

            return new KeyBindResult(
                true,
                SwappedActionId: owner,
                SwappedKey: FormatToken(previous),
                AssignedKey: FormatToken(token));
        }

        this.bindings[actionId] = token;
        return new KeyBindResult(true, AssignedKey: FormatToken(token));
    }

    /// <summary>Resets one action to its default binding.</summary>
    /// <param name="actionId">Action id.</param>
    public void Reset(string actionId)
    {
        if (KeyActions.Find(actionId) is not { } definition)
        {
            return;
        }

        var previous = this.bindings[actionId];
        if (string.Equals(previous, definition.DefaultKey, StringComparison.Ordinal))
        {
            return;
        }

        var owner = this.FindConflictingOwner(actionId, definition.DefaultKey);
        this.bindings[actionId] = definition.DefaultKey;
        if (owner is not null)
        {
            this.bindings[owner] = previous;
            if (this.FindConflictingOwner(owner, previous) is { } thirdParty && !string.Equals(thirdParty, actionId, StringComparison.Ordinal))
            {
                this.ResetAll();
            }
        }
    }

    /// <summary>Resets every action to its default binding.</summary>
    public void ResetAll()
    {
        foreach (var definition in KeyActions.All)
        {
            this.bindings[definition.Id] = definition.DefaultKey;
        }
    }

    /// <summary>Tests whether a key event matches an action's current binding in any context.</summary>
    /// <param name="actionId">Action id.</param>
    /// <param name="keyInfo">Key event.</param>
    /// <returns>True when the token matches.</returns>
    public bool IsBoundTo(string actionId, ConsoleKeyInfo keyInfo)
        => KeyActions.Find(actionId) is not null && MatchesToken(this.bindings[actionId], keyInfo);

    private static bool IsReserved(ConsoleKeyInfo keyInfo)
        => IsReservedKey(keyInfo.Key);

    private static bool TryCreateToken(ConsoleKeyInfo keyInfo, out string token, out string? error)
    {
        token = string.Empty;
        error = null;
        if (IsReserved(keyInfo))
        {
            error = "That key is reserved for menus/system controls (arrows, Enter, Esc, F1, PgUp/PgDn/Home/End).";
            return false;
        }

        var modifiers = keyInfo.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt | ConsoleModifiers.Shift);
        if ((modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0)
        {
            token = FormatModifiedToken(keyInfo.Key, modifiers);
            return true;
        }

        if (keyInfo.Key is >= ConsoleKey.NumPad0 and <= ConsoleKey.NumPad9)
        {
            token = keyInfo.Key.ToString();
            return true;
        }

        if (char.IsDigit(keyInfo.KeyChar))
        {
            error = "Digits 0-9 are reserved for the hotbar in gameplay; use a modifier (for example Ctrl+1) or another key.";
            return false;
        }

        if (char.IsLetter(keyInfo.KeyChar))
        {
            token = keyInfo.Key.ToString();
            return true;
        }

        if (!char.IsControl(keyInfo.KeyChar) && !char.IsWhiteSpace(keyInfo.KeyChar))
        {
            token = keyInfo.KeyChar.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        token = keyInfo.Key.ToString();
        return true;
    }

    private static string FormatModifiedToken(ConsoleKey key, ConsoleModifiers modifiers)
    {
        var parts = new List<string>();
        if ((modifiers & ConsoleModifiers.Control) != 0)
        {
            parts.Add("Ctrl");
        }

        if ((modifiers & ConsoleModifiers.Alt) != 0)
        {
            parts.Add("Alt");
        }

        if ((modifiers & ConsoleModifiers.Shift) != 0)
        {
            parts.Add("Shift");
        }

        parts.Add(key.ToString());
        return string.Join('+', parts);
    }

    private static bool TryNormalizeStoredToken(string raw, out string token)
    {
        token = raw.Trim();
        if (token.Length == 0)
        {
            return false;
        }

        var parts = token.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 1)
        {
            if (!Enum.TryParse<ConsoleKey>(parts[^1], ignoreCase: true, out var parsedKey))
            {
                return false;
            }

            var modifiers = ConsoleModifiers.None;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].ToLowerInvariant())
                {
                    case "ctrl":
                    case "control":
                        modifiers |= ConsoleModifiers.Control;
                        break;
                    case "alt":
                        modifiers |= ConsoleModifiers.Alt;
                        break;
                    case "shift":
                        modifiers |= ConsoleModifiers.Shift;
                        break;
                    default:
                        return false;
                }
            }

            if (IsReservedKey(parsedKey))
            {
                return false;
            }

            token = FormatModifiedToken(parsedKey, modifiers);
            return true;
        }

        if (token.Length == 1)
        {
            return !char.IsWhiteSpace(token[0]) && !char.IsDigit(token[0]);
        }

        return Enum.TryParse<ConsoleKey>(token, ignoreCase: true, out var namedKey) && !IsReservedKey(namedKey);
    }

    private static bool IsReservedKey(ConsoleKey key)
        => key is ConsoleKey.Escape or ConsoleKey.Enter or
            ConsoleKey.UpArrow or ConsoleKey.DownArrow or ConsoleKey.LeftArrow or ConsoleKey.RightArrow or
            ConsoleKey.Home or ConsoleKey.End or ConsoleKey.PageUp or ConsoleKey.PageDown or
            ConsoleKey.F1;

    private static bool MatchesToken(string token, ConsoleKeyInfo keyInfo)
    {
        var parts = token.Split('+');
        if (parts.Length > 1)
        {
            if (!Enum.TryParse<ConsoleKey>(parts[^1], ignoreCase: true, out var expectedKey) ||
                keyInfo.Key != expectedKey)
            {
                return false;
            }

            var expectedModifiers = ConsoleModifiers.None;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].ToLowerInvariant())
                {
                    case "ctrl":
                    case "control":
                        expectedModifiers |= ConsoleModifiers.Control;
                        break;
                    case "alt":
                        expectedModifiers |= ConsoleModifiers.Alt;
                        break;
                    case "shift":
                        expectedModifiers |= ConsoleModifiers.Shift;
                        break;
                    default:
                        return false;
                }
            }

            var actual = keyInfo.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt | ConsoleModifiers.Shift);
            return actual == expectedModifiers;
        }

        if (token.Length == 1)
        {
            if (char.IsDigit(token[0]))
            {
                return (keyInfo.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) == 0 &&
                    keyInfo.KeyChar == token[0];
            }

            if (char.IsLetter(token[0]))
            {
                if ((keyInfo.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt | ConsoleModifiers.Shift)) != 0)
                {
                    return false;
                }

                return string.Equals(keyInfo.Key.ToString(), token, StringComparison.OrdinalIgnoreCase);
            }

            return (keyInfo.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) == 0 &&
                keyInfo.KeyChar == token[0];
        }

        if (!Enum.TryParse<ConsoleKey>(token, ignoreCase: true, out var namedKey) || keyInfo.Key != namedKey)
        {
            return false;
        }

        return (keyInfo.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) == 0;
    }

    private string? FindConflictingOwner(string actionId, string token)
    {
        var definition = KeyActions.Find(actionId);
        if (definition is null)
        {
            return null;
        }

        foreach (var other in KeyActions.All)
        {
            if (string.Equals(other.Id, actionId, StringComparison.Ordinal))
            {
                continue;
            }

            if ((other.Contexts & definition.Contexts) == 0)
            {
                continue;
            }

            if (string.Equals(this.bindings[other.Id], token, StringComparison.Ordinal))
            {
                return other.Id;
            }
        }

        return null;
    }
}

// <copyright file="TuiExperience.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Globalization;
using System.Text.RegularExpressions;
using Engine.Protocol;
using Spectre.Console;

/// <summary>Display/accessibility toggles persisted in client settings.</summary>
/// <param name="HighContrast">Whether high-contrast text/borders are enabled.</param>
/// <param name="ColorBlindSafe">Whether colorblind-safe palette and labels are enabled.</param>
/// <param name="CompactLayout">Whether compact spacing/layout is enabled.</param>
internal readonly record struct TuiDisplayOptions(bool HighContrast, bool ColorBlindSafe, bool CompactLayout);

/// <summary>Help screen contexts.</summary>
internal enum TuiHelpContext
{
    /// <summary>Main menu help.</summary>
    MainMenu,

    /// <summary>Local exploration help.</summary>
    LocalScene,

    /// <summary>Combat help.</summary>
    Combat,

    /// <summary>Overland help.</summary>
    Overland,

    /// <summary>Spectator/observer help.</summary>
    Observer,
}

/// <summary>Terminal layout dimensions derived from current console size and display options.</summary>
/// <param name="IsTooSmall">True below the hard minimum floor.</param>
/// <param name="IsNarrow">True below the wide-layout threshold.</param>
/// <param name="ShowSidePanels">Whether party/actions side panels fit.</param>
/// <param name="PartyWidth">Party side panel width in wide layout.</param>
/// <param name="ActionsWidth">Actions side panel width in wide layout.</param>
/// <param name="LogVisibleLines">Visible log rows.</param>
internal readonly record struct TuiDashboardLayout(
    bool IsTooSmall,
    bool IsNarrow,
    bool ShowSidePanels,
    int PartyWidth,
    int ActionsWidth,
    int LogVisibleLines);

/// <summary>Pure terminal size policy: adaptive narrow layout and a hard minimum floor.</summary>
internal static class TuiDisplayPolicy
{
    /// <summary>Minimum supported terminal width.</summary>
    public const int MinWidth = 60;

    /// <summary>Minimum supported terminal height.</summary>
    public const int MinHeight = 20;

    /// <summary>Width at/above which side panels render.</summary>
    public const int WideMinWidth = 100;

    /// <summary>Returns whether the terminal is below the hard minimum.</summary>
    /// <param name="width">Terminal columns.</param>
    /// <param name="height">Terminal rows.</param>
    /// <returns>True when a resize notice should replace the screen.</returns>
    public static bool IsTooSmall(int width, int height) => width < MinWidth || height < MinHeight;

    /// <summary>Builds the resize notice text for an unsupported terminal size.</summary>
    /// <param name="width">Current width.</param>
    /// <param name="height">Current height.</param>
    /// <returns>Notice text.</returns>
    public static string BuildTooSmallNotice(int width, int height)
        => $"Terminal too small ({width}x{height}). Resize to at least {MinWidth}x{MinHeight} to continue. The game is paused while the terminal is too small.";

    /// <summary>Computes dashboard layout for a terminal size and compact setting.</summary>
    /// <param name="width">Terminal columns.</param>
    /// <param name="height">Terminal rows.</param>
    /// <param name="compact">Whether compact layout is enabled.</param>
    /// <returns>Layout policy result.</returns>
    public static TuiDashboardLayout ComputeDashboard(int width, int height, bool compact)
    {
        var tooSmall = IsTooSmall(width, height);
        var narrow = width < WideMinWidth;
        if (narrow)
        {
            return new TuiDashboardLayout(tooSmall, true, false, 0, 0, compact ? 4 : 6);
        }

        return new TuiDashboardLayout(
            tooSmall,
            false,
            true,
            compact ? 28 : 32,
            compact ? 30 : 34,
            compact ? 5 : 8);
    }

    /// <summary>Returns the visible log line count for the compact setting.</summary>
    /// <param name="compact">Whether compact layout is enabled.</param>
    /// <returns>Visible log lines.</returns>
    public static int GetLogVisibleLines(bool compact) => compact ? 5 : 8;
}

/// <summary>High-contrast and colorblind-safe rendering helpers.</summary>
internal static class TuiTheme
{
    private static readonly Regex DimColorTag = new(
        @"\[(?:grey|gray|dim)(?=[\s\]])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Gets or sets a value indicating whether the active client session uses high contrast.</summary>
    public static bool HighContrastActive { get; set; }

    /// <summary>Rewrites dim/grey markup tags to high-contrast white when enabled.</summary>
    /// <param name="markup">Spectre markup string.</param>
    /// <param name="highContrast">Whether high contrast is enabled.</param>
    /// <returns>Adjusted markup.</returns>
    public static string ApplyHighContrast(string markup, bool highContrast)
        => highContrast ? DimColorTag.Replace(markup, "[white") : markup;

    /// <summary>Returns the HP color tag for the active accessibility mode.</summary>
    /// <param name="current">Current hit points.</param>
    /// <param name="max">Maximum hit points.</param>
    /// <param name="options">Display options.</param>
    /// <returns>Spectre color tag name.</returns>
    public static string HealthColor(int current, int max, TuiDisplayOptions options)
    {
        if (options.ColorBlindSafe)
        {
            if (current <= 0)
            {
                return "bold magenta";
            }

            return max > 0 && current * 2 <= max ? "bold yellow" : "bold cyan";
        }

        var color = current <= 0 ? "red" : "green";
        return options.HighContrast ? $"bold {color}" : color;
    }

    /// <summary>Returns an explicit health state label when colorblind-safe mode is enabled.</summary>
    /// <param name="current">Current hit points.</param>
    /// <param name="max">Maximum hit points.</param>
    /// <param name="isDead">Whether the creature is dead.</param>
    /// <param name="colorBlindSafe">Whether colorblind-safe mode is enabled.</param>
    /// <returns>Label suffix, or empty string.</returns>
    public static string HealthStateSuffix(int current, int max, bool isDead, bool colorBlindSafe)
    {
        if (!colorBlindSafe)
        {
            return string.Empty;
        }

        if (isDead)
        {
            return " [DEAD]";
        }

        if (current <= 0)
        {
            return " [DOWN]";
        }

        return max > 0 && current * 2 <= max ? " [HURT]" : " [OK]";
    }

    /// <summary>Returns a border style honoring high contrast.</summary>
    /// <param name="highContrast">Whether high contrast is enabled.</param>
    /// <param name="defaultColor">Default border color.</param>
    /// <returns>Style.</returns>
    public static Style BorderStyle(bool highContrast, Color defaultColor)
        => new(highContrast ? Color.White : defaultColor);
}

/// <summary>Builds context-sensitive help/controls text using active keybindings.</summary>
internal static class TuiHelpSurface
{
    /// <summary>Builds plain-text help lines for a context.</summary>
    /// <param name="context">Current help context.</param>
    /// <param name="bindings">Active keybindings.</param>
    /// <returns>Ordered plain-text lines.</returns>
    public static IReadOnlyList<string> BuildLines(TuiHelpContext context, KeyBindingSet bindings)
    {
        var lines = new List<string>
        {
            "GLOBAL KEYS",
            $"  Help & Controls: {bindings.FormatKey(KeyActions.Help)} or F1 (fixed)",
            $"  Pause / System Menu: {bindings.FormatKey(KeyActions.Pause)} or Esc (fixed in gameplay)",
            $"  In-game Chat: {bindings.FormatKey(KeyActions.OpenChat)} (default Party; type /help for whisper/away commands)",
            "  Menu navigation (fixed): Up/Down or number keys + Enter; Esc closes/cancels",
            $"  Inspector overlay: {bindings.FormatKey(KeyActions.ToggleInspector)} (world/theme/seed gated to host; tile/region/culture, scene/slice, and pending travel diagnostics)",
            string.Empty,
        };

        switch (context)
        {
            case TuiHelpContext.MainMenu:
                lines.Add("MAIN MENU");
                lines.Add("  Continue resumes your newest save; Play Solo starts a guided solo game.");
                lines.Add("  Load / Resume Game Save browses saves; Settings edits display, controls, and storage.");
                lines.Add("  Help & Controls (this screen) is always available from the main menu.");
                break;
            case TuiHelpContext.LocalScene:
                lines.Add("EXPLORATION (LOCAL SCENE)");
                lines.Add($"  Move: {bindings.FormatKey(KeyActions.MoveUp)}/{bindings.FormatKey(KeyActions.MoveLeft)}/{bindings.FormatKey(KeyActions.MoveDown)}/{bindings.FormatKey(KeyActions.MoveRight)} or arrow keys (fixed aliases)");
                lines.Add($"  Climb/Descend connector: {bindings.FormatKey(KeyActions.ClimbUp)}/{bindings.FormatKey(KeyActions.ClimbDown)} (on or adjacent to H/<>=/^ connector; PageUp/PageDown scroll the log)");
                lines.Add($"  Door: {bindings.FormatKey(KeyActions.DoorInteraction)}  Trap: {bindings.FormatKey(KeyActions.TrapInteraction)}  Search: {bindings.FormatKey(KeyActions.Search)}  Hide: {bindings.FormatKey(KeyActions.Hide)}  Talk: {bindings.FormatKey(KeyActions.Talk)}");
                lines.Add($"  Merchants/Services: talk to the NPC ({bindings.FormatKey(KeyActions.Talk)})  Travel: {bindings.FormatKey(KeyActions.TravelExit)}  Loot: {bindings.FormatKey(KeyActions.Loot)}  Rest: {bindings.FormatKey(KeyActions.Rest)}");
                lines.Add($"  Cast: {bindings.FormatKey(KeyActions.CastSpell)}  Spellbook: {bindings.FormatKey(KeyActions.Spellbook)}  Item: {bindings.FormatKey(KeyActions.UseItem)}  Level Up: {bindings.FormatKey(KeyActions.LevelUp)}");
                lines.Add($"  Class Feature: {bindings.FormatKey(KeyActions.ClassFeature)}  Pickpocket: {bindings.FormatKey(KeyActions.Pickpocket)}");
                lines.Add("  Hotbar: digits 0-9 trigger bound items/spells (assign in Inventory, Spellbook, or Pause > Hotbar)");
                lines.Add($"  Renderer: {bindings.FormatKey(KeyActions.CycleMapRenderer)}  Inventory: {bindings.FormatKey(KeyActions.Inventory)}  Sheet: {bindings.FormatKey(KeyActions.CharacterSheet)}");
                lines.Add($"  Journal: {bindings.FormatKey(KeyActions.Journal)}  Factions: {bindings.FormatKey(KeyActions.Factions)}  Save: {bindings.FormatKey(KeyActions.Save)}  Export: {bindings.FormatKey(KeyActions.Export)}");
                lines.Add($"  Inspector overlay: {bindings.FormatKey(KeyActions.ToggleInspector)}  Legend: @ party N npc M merchant > exit $ loot + door D locked ' open ! trap L light ? last known; slice/floor/ceiling/light shown in HUD");
                lines.Add("  Log scroll (fixed): PgUp/PgDn/Home/End");
                break;
            case TuiHelpContext.Combat:
                lines.Add("COMBAT");
                lines.Add($"  Move: {bindings.FormatKey(KeyActions.MoveUp)}/{bindings.FormatKey(KeyActions.MoveLeft)}/{bindings.FormatKey(KeyActions.MoveDown)}/{bindings.FormatKey(KeyActions.MoveRight)} or arrow keys (fixed aliases)");
                lines.Add($"  Attack: {bindings.FormatKey(KeyActions.Attack)} or Enter (fixed alias)  Cycle Target: {bindings.FormatKey(KeyActions.CycleTarget)}");
                lines.Add($"  Action: {bindings.FormatKey(KeyActions.CombatAction)} (Dash/Dodge/Disengage/Hide/Help/Shove/Grapple/Ready/Search/Study/Utilize)  Bonus Action: {bindings.FormatKey(KeyActions.BonusAction)}  End Turn: {bindings.FormatKey(KeyActions.EndTurn)}");
                lines.Add($"  Cast: {bindings.FormatKey(KeyActions.CastSpell)}  Item: {bindings.FormatKey(KeyActions.UseItem)}  Spellbook: {bindings.FormatKey(KeyActions.Spellbook)}  Class Feature: {bindings.FormatKey(KeyActions.ClassFeature)}");
                lines.Add("  Hotbar: digits 0-9 trigger bound items/spells (assign in Inventory, Spellbook, or Pause > Hotbar)");
                lines.Add($"  Inventory: {bindings.FormatKey(KeyActions.Inventory)}  Sheet: {bindings.FormatKey(KeyActions.CharacterSheet)}  Journal: {bindings.FormatKey(KeyActions.Journal)}  Save: {bindings.FormatKey(KeyActions.Save)}");
                lines.Add($"  Tactical Preview: {bindings.FormatKey(KeyActions.CombatPreview)}  Inspector overlay: {bindings.FormatKey(KeyActions.ToggleInspector)}");
                lines.Add("  Log scroll (fixed): PgUp/PgDn/Home/End");
                break;
            case TuiHelpContext.Overland:
                lines.Add("OVERLAND");
                lines.Add($"  Explore: {bindings.FormatKey(KeyActions.MoveUp)}/{bindings.FormatKey(KeyActions.MoveLeft)}/{bindings.FormatKey(KeyActions.MoveDown)}/{bindings.FormatKey(KeyActions.MoveRight)} or arrow keys (fixed aliases)");
                lines.Add($"  Travel to Site: {bindings.FormatKey(KeyActions.OverlandTravel)}  Enter Site: {bindings.FormatKey(KeyActions.EnterSite)}  Drop In: {bindings.FormatKey(KeyActions.DropIn)}");
                lines.Add($"  Travel Pace: {bindings.FormatKey(KeyActions.CyclePace)}  Rest: {bindings.FormatKey(KeyActions.Rest)}  Continue Travel: {bindings.FormatKey(KeyActions.ContinueTravel)} or Enter (fixed alias)");
                lines.Add($"  Map View (Local/Overview): {bindings.FormatKey(KeyActions.CycleOverlandView)}  Inspector overlay: {bindings.FormatKey(KeyActions.ToggleInspector)}");
                lines.Add("  Map legend: @ party ! tracked S settlement C camp D dungeon R ruin V cave + shrine * landmark ~ water r river = bridge #/-/: highway/road/trail \" forest ^ hills . plains , marsh ` tundra; revealed-only dim, visited bright; route preview highlighted");
                lines.Add("  Site badges: [Quest] = active quest-related site, [Tracked] = tracked quest target, [Visited], [Cleared]");
                lines.Add("  Color legend: highway/road/trail gold-yellow, water/river blue, forest/plains green, hills khaki, revealed-only grey; settlements yellow, dungeon/ruin/cave red, shrine/landmark magenta, quest target magenta !, route preview cyan, party yellow @");
                lines.Add($"  Journal: {bindings.FormatKey(KeyActions.Journal)}  Factions: {bindings.FormatKey(KeyActions.Factions)}  Sheet: {bindings.FormatKey(KeyActions.CharacterSheet)}  Inventory: {bindings.FormatKey(KeyActions.Inventory)}");
                lines.Add($"  Save: {bindings.FormatKey(KeyActions.Save)}  Export: {bindings.FormatKey(KeyActions.Export)}");
                break;
            case TuiHelpContext.Observer:
                lines.Add("SPECTATOR / OBSERVER");
                lines.Add("  F (fixed): change follow target");
                lines.Add($"  In-game Chat: {bindings.FormatKey(KeyActions.OpenChat)} (whisper session participants; /help for commands)");
                lines.Add("  Pause menu: change settings, open help, or stop watching.");
                break;
        }

        lines.Add(string.Empty);
        lines.Add("REST, RECOVERY & DEFEAT");
        lines.Add("  Rest opens Rest & Recovery: Short Rest (preview Hit Dice and pool), Long Rest (time, party effects, prepared spells/Weapon Mastery swap), and Wait to Regain Consciousness when Stable at 0 HP out of combat.");
        lines.Add("  Rest confirmations state interruption rules: interrupted Short Rests grant no benefits; interrupted Long Rests resume with +1 hour per interruption.");
        lines.Add("  Statuses show Dying X/Y in combat, Stable 0 HP, Unconscious, and Dead. Party defeat is never auto-saved or manually saved; the host can Retry from Last Save or Load Other Save.");
        lines.Add(string.Empty);
        lines.Add("Rebind keys in Settings > Controls (Keybindings). Esc, Enter, arrows, F1, PgUp/PgDn/Home/End stay fixed; digits 0-9 trigger hotbar slots in gameplay and stay fixed in menus (modifier+digit bindings such as Ctrl+1 remain allowed).");
        return lines;
    }
}

/// <summary>Builds one-time onboarding panel text.</summary>
internal static class TuiOnboardingText
{
    /// <summary>Builds first-run main menu welcome lines.</summary>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildWelcomeLines()
        => new[]
        {
            "Welcome to RPG Engine!",
            string.Empty,
            "Quick start:",
            "  - Continue loads your newest save.",
            "  - Play Solo walks through character selection/creation and world setup.",
            "  - Load / Resume Game Save lets you browse manual and autosaves.",
            "  - Settings has display/accessibility toggles, key rebinding, and storage paths.",
            string.Empty,
            "In game: ? or F1 opens Help & Controls; Q or Esc opens the pause menu.",
            "You can replay these tips from Help & Controls at any time.",
        };

    /// <summary>Builds the first character-creation hint lines.</summary>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildCreationHintLines()
        => new[]
        {
            "Character Creation",
            "Pick options with Up/Down or number keys then Enter; Esc goes back.",
            "Rolled scores can be accepted, rerolled, or edited before confirming.",
            "Nothing is saved to your vault until you confirm the final review step.",
        };

    /// <summary>Builds the first-gameplay hint lines.</summary>
    /// <param name="bindings">Active keybindings.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildGameplayHintLines(KeyBindingSet bindings)
        => new[]
        {
            "You are in the game!",
            $"Help & Controls: {bindings.FormatKey(KeyActions.Help)} or F1 | Pause menu: {bindings.FormatKey(KeyActions.Pause)} or Esc",
            "The pause menu can Save Game, open Settings/Help, or Leave Game (Save & Leave or Leave Without Saving with confirmation).",
            "Use the ACTIONS panel for current controls; arrow keys or WASD move in local scenes and overland.",
            $"Overland: {bindings.FormatKey(KeyActions.CycleOverlandView)} toggles Local/Overview map view. {bindings.FormatKey(KeyActions.ToggleInspector)} toggles the Inspector overlay (seed is host-only).",
            "Assign usable items or castable spells to hotbar digits 0-9 from Inventory, Spellbook, or Pause > Hotbar.",
            "Hide in exploration (H) or combat (Combat Actions) when concealed or behind cover; hidden enemies appear as dim ? last-known markers.",
            $"Open in-game chat with {bindings.FormatKey(KeyActions.OpenChat)} (Party text, /w Name message whisper, /help commands).",
            "Your character is saved to the vault and game progress autosaves as you play. Defeat is never saved; the host can retry from the latest checkpoint.",
        };

    /// <summary>Builds the one-time tutorial campaign briefing lines.</summary>
    /// <param name="bindings">Active keybindings.</param>
    /// <param name="trackedQuest">Current tracked tutorial quest, when available.</param>
    /// <returns>Plain-text lines.</returns>
    public static IReadOnlyList<string> BuildTutorialBriefingLines(
        KeyBindingSet bindings,
        GameTrackedQuestMessage? trackedQuest)
    {
        var lines = new List<string>
        {
            "Tutorial Campaign",
            "This guided campaign teaches the basics of exploring, talking, shopping, resting, searching, combat, and quests.",
            "Follow the TUTORIAL STEP panel and tracked quest in the HUD; open the Journal for objectives and locations.",
            string.Empty,
        };
        if (trackedQuest is not null)
        {
            lines.Add($"Current step: {trackedQuest.StageName}");
            if (!string.IsNullOrWhiteSpace(trackedQuest.ObjectiveText))
            {
                lines.Add($"Objective: {trackedQuest.ObjectiveText}");
            }

            lines.Add(string.Empty);
        }

        lines.Add("Controls:");
        lines.Add($"  Move: arrows or {bindings.FormatKey(KeyActions.MoveUp)}/{bindings.FormatKey(KeyActions.MoveLeft)}/{bindings.FormatKey(KeyActions.MoveDown)}/{bindings.FormatKey(KeyActions.MoveRight)}");
        lines.Add($"  Talk: {bindings.FormatKey(KeyActions.Talk)} (includes merchants/services) | Search: {bindings.FormatKey(KeyActions.Search)} | Hide: {bindings.FormatKey(KeyActions.Hide)} | Rest: {bindings.FormatKey(KeyActions.Rest)}");
        lines.Add($"  Journal: {bindings.FormatKey(KeyActions.Journal)} | Door: {bindings.FormatKey(KeyActions.DoorInteraction)} | Travel: {bindings.FormatKey(KeyActions.TravelExit)} | Help: {bindings.FormatKey(KeyActions.Help)} or F1");
        lines.Add("In combat: Space/Enter attacks, Z casts, X opens Combat Actions, E ends your turn, H shows tactical preview.");
        return lines;
    }
}

/// <summary>Presentation helpers for Character Vault summaries and selection labels.</summary>
internal static class VaultPresentationExperience
{
    /// <summary>Formats the campaign/world provenance label for a vault character row.</summary>
    /// <param name="character">Vault character summary.</param>
    /// <returns>Campaign/world label, or Standalone when unlinked.</returns>
    public static string FormatCampaignWorld(VaultCharacterSummaryMessage character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var campaign = string.IsNullOrWhiteSpace(character.CampaignName) ? null : character.CampaignName!.Trim();
        var world = string.IsNullOrWhiteSpace(character.WorldName) ? null : character.WorldName!.Trim();
        if (!string.IsNullOrWhiteSpace(world) && !string.IsNullOrWhiteSpace(campaign) &&
            !string.Equals(world, campaign, StringComparison.OrdinalIgnoreCase))
        {
            return $"{world} ({campaign})";
        }

        if (!string.IsNullOrWhiteSpace(world))
        {
            return world;
        }

        if (!string.IsNullOrWhiteSpace(campaign))
        {
            return campaign;
        }

        if (!string.IsNullOrWhiteSpace(character.SourceSaveName))
        {
            return character.SourceSaveName!.Trim();
        }

        if (string.IsNullOrWhiteSpace(character.CampaignId))
        {
            return character.IsCopy || character.IsBranch ? "Not in campaign" : "Standalone";
        }

        return character.CampaignId!;
    }

    /// <summary>Formats the vault row role and link status (Original, Copy, Branch, or Orphaned).</summary>
    /// <param name="character">Vault character summary.</param>
    /// <returns>Status label.</returns>
    public static string FormatStatus(VaultCharacterSummaryMessage character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (character.IsOrphaned)
        {
            return "Orphaned";
        }

        if (character.IsBranch)
        {
            return "Branch";
        }

        if (character.IsCopy)
        {
            return "Copy";
        }

        if (character.IsOriginal)
        {
            return character.IsLinked ? "Original (Linked)" : "Original";
        }

        return character.IsLinked ? "Legacy (Linked)" : "Legacy";
    }

    /// <summary>Builds the plain-language legend explaining Vault roles and linkage.</summary>
    /// <returns>Legend line.</returns>
    public static string BuildVaultLegend()
        => "Roles: Original = master vault character; Copy = independent copy made from a vault row; Branch = automatic divergence copy; Legacy = pre-provenance row with unknown role; Orphaned = copy/branch whose campaign save is gone. Status shows whether the row is linked to a campaign save. Sorted by most recently updated; Version is per row.";

    /// <summary>Gets the staging choice label for playing as the existing Vault row.</summary>
    public const string PlayAsVaultCharacter = "Play as Vault Character";

    /// <summary>Gets the staging choice label for starting from a fresh copy.</summary>
    public const string StartFromFreshCopy = "Start from a Fresh Copy";

    /// <summary>Gets the staging cancel choice label.</summary>
    public const string StagingCancel = "Cancel";

    /// <summary>Gets the staging choice labels.</summary>
    /// <returns>Choice labels.</returns>
    public static string[] BuildStagingModeChoices()
        => new[] { PlayAsVaultCharacter, StartFromFreshCopy, StagingCancel };

    /// <summary>Explains what each staging choice does for the selected vault character.</summary>
    /// <param name="character">Selected vault character.</param>
    /// <returns>Detail lines matching BuildStagingModeChoices order.</returns>
    public static string[] BuildStagingModeDetails(VaultCharacterSummaryMessage character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var role = FormatStatus(character);
        return new[]
        {
            $"Use this Vault row directly ({role}, L{character.Level}, v{character.CurrentVersion}). Campaign progress saves back to and updates THIS Vault row when you save/autosave/leave.",
            $"Create a new Vault Copy at L{character.Level}, v{character.CurrentVersion} for this campaign. This source row ({role}) stays untouched; the new Copy gets its own Vault history and is linked to this campaign.",
            "Do not choose or create a character for this campaign.",
        };
    }

    /// <summary>Builds the plain-language confirmation text for a staging choice.</summary>
    /// <param name="character">Selected vault character.</param>
    /// <param name="startFromFreshCopy">Whether the player chose a fresh copy.</param>
    /// <returns>Confirmation prompt.</returns>
    public static string BuildStagingConfirmText(VaultCharacterSummaryMessage character, bool startFromFreshCopy)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (startFromFreshCopy)
        {
            return $"Create a fresh Vault Copy of '{character.Name}' (L{character.Level} {character.ClassId}, v{character.CurrentVersion}) for this campaign? The source row '{character.Name}' stays untouched at its current progress. The new Copy gets its own Vault history and this campaign will sync to the Copy, not the source.";
        }

        return $"Start this campaign with Vault row '{character.Name}' (L{character.Level} {character.ClassId}, v{character.CurrentVersion})?\n\nCampaign progress will sync back to and UPDATE this exact Vault row ({FormatStatus(character)}). Choose '{StartFromFreshCopy}' if you want the original left untouched.";
    }

    /// <summary>Builds the confirmation text for copying a vault character from the Vault menu.</summary>
    /// <param name="character">Source vault character.</param>
    /// <returns>Confirmation prompt.</returns>
    public static string BuildCopyConfirmText(VaultCharacterSummaryMessage character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return $"Create an independent Vault Copy of '{character.Name}' (L{character.Level} {character.ClassId}, v{character.CurrentVersion})? The source row stays untouched ({FormatStatus(character)}). The new Copy starts at v1 with the same current character data and gets its own Vault history when used in a campaign.";
    }

    /// <summary>Builds the deletion/confirmation warning with linkage consequences.</summary>
    /// <param name="character">Selected vault character.</param>
    /// <returns>Prompt; callers should ask for explicit delete/unlink confirmation when linked.</returns>
    public static string BuildDeletePrompt(VaultCharacterSummaryMessage character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (character.IsLinked)
        {
            var saves = character.LinkedSaveNames.Length > 0
                ? string.Join(", ", character.LinkedSaveNames)
                : string.IsNullOrWhiteSpace(character.SourceSaveName) ? "campaign save" : character.SourceSaveName;
            return $"Delete Vault character '{character.Name}' ({FormatStatus(character)}, L{character.Level}, v{character.CurrentVersion})?\n\nUsed by: {FormatCampaignWorld(character)} (save(s): {saves}).\n\nCampaign copies remain playable, but will no longer sync or be backed up to the Vault. This permanently deletes all {character.CurrentVersion} Vault version(s) of this row and cannot be undone.\n\nChoose 'Delete and Unlink' below to confirm.";
        }

        return $"Delete Vault character '{character.Name}' ({FormatStatus(character)}, L{character.Level}, v{character.CurrentVersion})?\n\nThis permanently deletes all {character.CurrentVersion} Vault version(s) and cannot be undone.";
    }

    /// <summary>Builds the confirmation text for restoring a campaign character into the Vault.</summary>
    /// <param name="candidate">Recoverable campaign character candidate.</param>
    /// <returns>Confirmation prompt.</returns>
    public static string BuildRecoveryConfirmText(RecoverableVaultCharacterMessage candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var source = candidate.SourceKind == "session"
            ? $"active campaign '{candidate.SourceLabel}'"
            : $"campaign save '{candidate.SourceLabel}'";
        var campaign = string.IsNullOrWhiteSpace(candidate.CampaignName) ? candidate.CampaignId ?? "unknown campaign" : candidate.CampaignName;
        return $"Restore '{candidate.Name}' (L{candidate.Level} {candidate.ClassId}, {candidate.SpeciesId}) from {source} ({campaign}) into the Vault?\n\nA new Vault Original will be created as version 1 from this campaign snapshot. The campaign copy will be re-linked to it so future saves sync again. Previous deleted Vault versions cannot be recovered.";
    }

    /// <summary>Formats a recoverable candidate label for selection.</summary>
    /// <param name="candidate">Candidate.</param>
    /// <returns>Selection label.</returns>
    public static string BuildRecoveryLabel(RecoverableVaultCharacterMessage candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var source = candidate.SourceKind == "session" ? "Active session" : "Save";
        var campaign = string.IsNullOrWhiteSpace(candidate.CampaignName) ? candidate.CampaignId ?? "unknown campaign" : candidate.CampaignName;
        return $"{candidate.Name} (L{candidate.Level} {candidate.ClassId}, {candidate.SpeciesId}) | {source}: {candidate.SourceLabel} | {campaign}";
    }

    /// <summary>Formats the last-updated UTC ticks in local time.</summary>
    /// <param name="character">Vault character summary.</param>
    /// <returns>Local timestamp label, or a dash when unavailable.</returns>
    public static string FormatUpdated(VaultCharacterSummaryMessage character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.UpdatedAtTicks <= 0
            ? "-"
            : new DateTime(character.UpdatedAtTicks, DateTimeKind.Utc)
                .ToLocalTime()
                .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>Builds a selection label that distinguishes same-name vault copies.</summary>
    /// <param name="character">Vault character summary.</param>
    /// <returns>Selection label.</returns>
    public static string BuildPromptLabel(VaultCharacterSummaryMessage character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return $"{character.Name} (L{character.Level} {character.ClassId}) | {FormatStatus(character)} | {FormatCampaignWorld(character)} | {FormatUpdated(character)}";
    }
}

// <copyright file="LobbyRules.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Result of the guided solo world setup flow.</summary>
/// <param name="WorldCreation">Selected world creation settings.</param>
/// <param name="Rules">Selected rule variants.</param>
internal sealed record SoloWorldSetupSelection(
    WorldCreationSettingsMessage WorldCreation,
    LobbyRuleOptions Rules);

/// <summary>
/// Editable lobby rule variants exposed by the TUI for solo setup and co-op lobby hosts.
/// </summary>
/// <param name="MulticlassingEnabled">Whether multiclassing variant is enabled.</param>
/// <param name="MilestoneLeveling">Whether milestone leveling is enabled.</param>
/// <param name="EncumbranceVariant">Whether encumbrance variant is enabled.</param>
/// <param name="WeightlessCoins">Whether coins are weightless.</param>
internal sealed record LobbyRuleOptions(
    bool MulticlassingEnabled,
    bool MilestoneLeveling,
    bool EncumbranceVariant,
    bool WeightlessCoins)
{
    /// <summary>Gets the default rule variants.</summary>
    public static LobbyRuleOptions Default { get; } = new(false, false, false, false);

    /// <summary>Reads rule variants from lobby settings.</summary>
    /// <param name="settings">Lobby settings.</param>
    /// <returns>Rule options.</returns>
    public static LobbyRuleOptions FromSettings(LobbySettingsMessage settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new LobbyRuleOptions(
            settings.MulticlassingEnabled,
            settings.MilestoneLeveling,
            settings.EncumbranceVariant,
            settings.WeightlessCoins);
    }

    /// <summary>Writes these rule variants onto lobby settings.</summary>
    /// <param name="settings">Settings to update.</param>
    public void ApplyTo(LobbySettingsMessage settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.MulticlassingEnabled = this.MulticlassingEnabled;
        settings.MilestoneLeveling = this.MilestoneLeveling;
        settings.EncumbranceVariant = this.EncumbranceVariant;
        settings.WeightlessCoins = this.WeightlessCoins;
    }

    /// <summary>Builds a compact one-line rule summary.</summary>
    /// <returns>Summary text.</returns>
    public string Describe()
        => $"Multiclassing: {Format(this.MulticlassingEnabled)} | Milestone Leveling: {Format(this.MilestoneLeveling)} | Encumbrance Variant: {Format(this.EncumbranceVariant)} | Weightless Coins: {Format(this.WeightlessCoins)}";

    /// <summary>Gets the explanation shown for each rules variant menu row.</summary>
    /// <returns>Five descriptions: four variants plus Done.</returns>
    public static string[] BuildMenuDescriptions()
        => new[]
        {
            "Allows gaining levels in more than one class; class levels advance separately while total character level governs proficiency bonus and combined spell slots.",
            "Optional progression mode where the host awards level-ups instead of XP from monsters.",
            "Applies optional speed penalties when carrying more than 5x/10x Strength (over 5x: -10 ft, over 10x: -20 ft).",
            "Coins do not count toward a character's carried weight.",
            "Close the Rules & Variants editor.",
        };

    /// <summary>Builds labeled menu entries for the variant editor.</summary>
    /// <returns>Five labels: four toggles plus Done.</returns>
    public string[] BuildMenuLabels()
        => new[]
        {
            $"Multiclassing: {Format(this.MulticlassingEnabled)}",
            $"Milestone Leveling: {Format(this.MilestoneLeveling)}",
            $"Encumbrance Variant: {Format(this.EncumbranceVariant)}",
            $"Weightless Coins: {Format(this.WeightlessCoins)}",
            "Done",
        };

    /// <summary>Applies the toggle at a menu index, returning updated options.</summary>
    /// <param name="menuIndex">Zero-based menu index.</param>
    /// <returns>Updated options, or the same instance when Done/invalid.</returns>
    public LobbyRuleOptions ToggleMenuIndex(int menuIndex)
        => menuIndex switch
        {
            0 => this with { MulticlassingEnabled = !this.MulticlassingEnabled },
            1 => this with { MilestoneLeveling = !this.MilestoneLeveling },
            2 => this with { EncumbranceVariant = !this.EncumbranceVariant },
            3 => this with { WeightlessCoins = !this.WeightlessCoins },
            _ => this,
        };

    private static string Format(bool value) => value ? "On" : "Off";
}

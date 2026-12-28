// <copyright file="CreationSpellSelection.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>
/// Keeps guided creation spell options consistent with server validation rules.
/// </summary>
internal static class CreationSpellSelection
{
    /// <summary>
    /// Filters level-1 prepared spell choices to spells included in the selected spellbook.
    /// </summary>
    /// <param name="levelOneSpells">All level-1 spells available to the class.</param>
    /// <param name="spellbook">Selected spellbook spell ids, or null for classes without a spellbook.</param>
    /// <returns>Options the player may choose as prepared spells.</returns>
    public static IReadOnlyList<CreationOptionMessage> GetPreparedOptions(
        IReadOnlyList<CreationOptionMessage> levelOneSpells,
        IReadOnlyList<string>? spellbook)
    {
        ArgumentNullException.ThrowIfNull(levelOneSpells);
        if (spellbook is null)
        {
            return levelOneSpells;
        }

        var allowed = new HashSet<string>(spellbook, StringComparer.OrdinalIgnoreCase);
        return levelOneSpells.Where(option => allowed.Contains(option.Id)).ToArray();
    }

    /// <summary>
    /// Determines whether a creation preview belongs to a spellcasting character.
    /// </summary>
    /// <param name="preview">Server-derived creation preview.</param>
    /// <returns>True when the selected class can cast spells.</returns>
    public static bool HasSpellcasting(CreationPreviewMessage? preview)
        => preview?.SpellSaveDC is not null;
}

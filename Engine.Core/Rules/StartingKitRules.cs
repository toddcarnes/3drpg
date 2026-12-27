// <copyright file="StartingKitRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Migration helpers for legacy saved characters that still carry unexpanded starting kits (#109).</summary>
public static class StartingKitRules
{
    /// <summary>
    /// Expands any legacy kit items in a character's inventory into their constituent items.
    /// </summary>
    /// <param name="character">Character to migrate.</param>
    /// <param name="content">Loaded content providing item kit definitions.</param>
    /// <param name="expanded">True when at least one kit entry was expanded.</param>
    /// <returns>Migrated character (or the original instance when nothing changed).</returns>
    public static Character ExpandLegacyStartingKits(Character character, GameContent content, out bool expanded)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(content);
        var inventory = InventoryRules.ExpandLegacyStartingKits(character.Inventory, content.Items, out expanded);
        return expanded ? character with { Inventory = inventory } : character;
    }
}

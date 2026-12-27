// <copyright file="StartingKitContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>Validates starting-equipment kit definitions and child item references (#109).</summary>
public static class StartingKitContentValidator
{
    /// <summary>Validates kit content references, quantities, and nesting for all loaded items.</summary>
    /// <param name="content">Composed game content.</param>
    /// <returns>Validation errors; empty when all kit definitions are valid.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        foreach (var item in content.Items.Values.OrderBy(i => i.Id, StringComparer.Ordinal))
        {
            var mechanics = item.Mechanics;
            if (mechanics is null)
            {
                continue;
            }

            var hasContents = mechanics.KitContents is { Count: > 0 };
            if (!mechanics.IsKit && hasContents)
            {
                errors.Add($"Item '{item.Id}': kitContents requires isKit=true.");
            }

            if (!hasContents)
            {
                // Tool kits use isKit as a tool-family marker without child items; only populated kitContents
                // arrays are starting-pack expansion definitions.
                continue;
            }

            foreach (var child in mechanics.KitContents!)
            {
                if (string.IsNullOrWhiteSpace(child.ItemId) || !content.Items.ContainsKey(child.ItemId))
                {
                    errors.Add($"Item '{item.Id}': kitContents references unknown item '{child.ItemId}'.");
                }
                else if (child.Quantity < 1)
                {
                    errors.Add($"Item '{item.Id}': kitContents quantity for '{child.ItemId}' must be >= 1.");
                }

                if (string.Equals(child.ItemId, item.Id, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Item '{item.Id}': kitContents cannot contain itself.");
                }
            }
        }

        return errors;
    }
}

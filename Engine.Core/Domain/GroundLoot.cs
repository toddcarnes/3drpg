// <copyright file="GroundLoot.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// Persisted ground loot pile in a local scene, containing an optional item entry, currency, and placement.
/// </summary>
/// <param name="LootId">Unique loot pile id.</param>
/// <param name="SceneId">Scene id containing the pile.</param>
/// <param name="Label">Display label for the loot pile.</param>
/// <param name="Item">Optional dropped item entry (instance/attunement references cleared on drop).</param>
/// <param name="CurrencyCopper">Currency in copper pieces.</param>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Z">Vertical elevation layer Z.</param>
public sealed record GroundLoot(
    Guid LootId,
    string SceneId,
    string Label,
    ItemEntry? Item = null,
    int CurrencyCopper = 0,
    int X = 0,
    int Y = 0,
    int Z = 0);

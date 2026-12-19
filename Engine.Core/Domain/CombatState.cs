// <copyright file="CombatState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>Minimal combat-state seam (Phase 0); expanded by CombatRules in Phase 2.</summary>
/// <param name="CombatId">Combat id.</param>
public sealed record CombatState(Guid CombatId)
{
    /// <summary>Gets current round number.</summary>
    public int Round { get; init; } = 1;
}

// <copyright file="SpellcastingState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// Minimal immutable spellcasting state on a character (Phase 0 seam).
/// </summary>
/// <param name="Cantrips">Known cantrip ids.</param>
/// <param name="PreparedSpells">Prepared spell ids.</param>
/// <param name="Spellbook">Wizard spellbook spell ids.</param>
/// <param name="SlotsRemaining">Remaining spell slots keyed by spell level.</param>
public sealed record SpellcastingState(
    IReadOnlyList<string> Cantrips,
    IReadOnlyList<string> PreparedSpells,
    IReadOnlyList<string> Spellbook,
    IReadOnlyDictionary<int, int> SlotsRemaining)
{
    /// <summary>Gets empty spellcasting state.</summary>
    public static SpellcastingState Empty { get; } = new(
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        new Dictionary<int, int>());
}

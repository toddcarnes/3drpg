// <copyright file="SpellcastingState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// Immutable spellcasting state on a character: cantrips, prepared spells, spellbook,
/// slot pools, concentration, and granted cast sources.
/// </summary>
/// <param name="Cantrips">Known cantrip ids.</param>
/// <param name="PreparedSpells">Prepared spell ids.</param>
/// <param name="Spellbook">Wizard spellbook spell ids.</param>
/// <param name="SlotsRemaining">Remaining spell slots keyed by spell level.</param>
/// <param name="AlwaysPreparedSpells">Always-prepared spell ids granted by features/content.</param>
/// <param name="KnownInvocations">Known invocation ids.</param>
/// <param name="InnateSpells">Innate/at-will spell ids.</param>
/// <param name="FreeCastUses">Remaining free-cast uses keyed by cast-source id.</param>
/// <param name="ActiveConcentrationSpellId">Spell id currently maintained by concentration.</param>
/// <param name="ActiveConcentrationDuration">Structured duration of the concentration spell.</param>
/// <param name="ActiveConcentrationAdvantage">Whether Extended Spell grants Advantage on concentration saves.</param>
public sealed record SpellcastingState(
    IReadOnlyList<string> Cantrips,
    IReadOnlyList<string> PreparedSpells,
    IReadOnlyList<string> Spellbook,
    IReadOnlyDictionary<int, int> SlotsRemaining,
    IReadOnlyList<string>? AlwaysPreparedSpells = null,
    IReadOnlyList<string>? KnownInvocations = null,
    IReadOnlyList<string>? InnateSpells = null,
    IReadOnlyDictionary<string, int>? FreeCastUses = null,
    string? ActiveConcentrationSpellId = null,
    EffectDuration? ActiveConcentrationDuration = null,
    bool ActiveConcentrationAdvantage = false)
{
    /// <summary>Gets empty spellcasting state.</summary>
    public static SpellcastingState Empty { get; } = new(
        Array.Empty<string>(),
        Array.Empty<string>(),
        Array.Empty<string>(),
        new Dictionary<int, int>());

    /// <summary>Gets always-prepared spell ids as a non-null list.</summary>
    public IReadOnlyList<string> AlwaysPrepared => this.AlwaysPreparedSpells ?? Array.Empty<string>();

    /// <summary>Gets known invocation ids as a non-null list.</summary>
    public IReadOnlyList<string> Invocations => this.KnownInvocations ?? Array.Empty<string>();

    /// <summary>Gets innate spell ids as a non-null list.</summary>
    public IReadOnlyList<string> Innate => this.InnateSpells ?? Array.Empty<string>();
}

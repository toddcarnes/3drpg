// <copyright file="ActiveEffect.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Rules;

/// <summary>
/// Structured duration kinds from the SRD and spell rules.
/// </summary>
public enum DurationType
{
    /// <summary>Instantaneous effect.</summary>
    Instantaneous,

    /// <summary>Duration measured in rounds.</summary>
    Rounds,

    /// <summary>Duration measured in minutes.</summary>
    Minutes,

    /// <summary>Duration measured in hours.</summary>
    Hours,

    /// <summary>Duration measured in days.</summary>
    Days,

    /// <summary>Lasts until dispelled.</summary>
    UntilDispelled,

    /// <summary>Lasts until triggered.</summary>
    UntilTriggered,

    /// <summary>Special or content-defined duration.</summary>
    Special,
}

/// <summary>
/// Boundary at which an active effect expires or is evaluated.
/// </summary>
public enum DurationBoundary
{
    /// <summary>No automatic boundary expiry.</summary>
    None,

    /// <summary>Start of a creature's turn.</summary>
    StartOfTurn,

    /// <summary>End of a creature's turn.</summary>
    EndOfTurn,

    /// <summary>Round tick boundary.</summary>
    RoundTick,

    /// <summary>Exploration clock boundary.</summary>
    ExplorationClock,
}

/// <summary>
/// Stacking behavior for active effects.
/// </summary>
public enum EffectStacking
{
    /// <summary>Same effect id does not stack (first application remains).</summary>
    NoStack,

    /// <summary>Multiple instances may coexist.</summary>
    Stack,
}

/// <summary>
/// Structured duration metadata for an active effect.
/// </summary>
/// <param name="Type">Duration type.</param>
/// <param name="Value">Duration value in units of Type.</param>
/// <param name="Boundary">Expiry boundary.</param>
/// <param name="RequiresConcentration">Whether concentration maintains the effect.</param>
public sealed record EffectDuration(
    DurationType Type,
    int Value = 0,
    DurationBoundary Boundary = DurationBoundary.None,
    bool RequiresConcentration = false);

/// <summary>
/// Unified timed effect on a creature: conditions, buffs, debuffs, concentration effects.
/// </summary>
public sealed record ActiveEffect
{
    /// <summary>Effect identifier (stable for deduplication).</summary>
    public required string Id { get; init; }

    /// <summary>Source identifier (caster, feature, item, trap).</summary>
    public required string SourceId { get; init; }

    /// <summary>Duration metadata.</summary>
    public EffectDuration Duration { get; init; } = new(DurationType.Instantaneous);

    /// <summary>Optional condition content id (e.g. prone, poisoned).</summary>
    public string? ConditionId { get; init; }

    /// <summary>Modifier contributions applied while the effect is active.</summary>
    public IReadOnlyList<ModifierContribution> Modifiers { get; init; } = Array.Empty<ModifierContribution>();

    /// <summary>Stacking behavior.</summary>
    public EffectStacking Stacking { get; init; } = EffectStacking.NoStack;

    /// <summary>Optional ability used for a repeated saving throw.</summary>
    public Ability? RepeatSaveAbility { get; init; }

    /// <summary>Optional DC for a repeated saving throw.</summary>
    public int RepeatSaveDC { get; init; }
}

/// <summary>
/// Pure operations for unified active effects and exhaustion levels.
/// </summary>
public static class ActiveEffectRules
{
    /// <summary>Maximum exhaustion level (death at 6 per SRD).</summary>
    public const int MaxExhaustionLevel = 6;

    /// <summary>
    /// Applies an effect to the list, respecting stacking rules.
    /// </summary>
    /// <param name="effects">Existing effects.</param>
    /// <param name="effect">Effect to add.</param>
    /// <returns>Updated effect list.</returns>
    public static IReadOnlyList<ActiveEffect> Apply(IReadOnlyList<ActiveEffect> effects, ActiveEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(effect);

        if (effect.Stacking == EffectStacking.NoStack && effects.Any(e => e.Id == effect.Id))
        {
            return effects;
        }

        return effects.Append(effect).ToArray();
    }

    /// <summary>Removes all effects with the matching id.</summary>
    /// <param name="effects">Existing effects.</param>
    /// <param name="effectId">Effect id to remove.</param>
    /// <returns>Updated effect list.</returns>
    public static IReadOnlyList<ActiveEffect> Remove(IReadOnlyList<ActiveEffect> effects, string effectId)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return effects.Where(e => e.Id != effectId).ToArray();
    }

    /// <summary>Removes all effects originating from a source.</summary>
    /// <param name="effects">Existing effects.</param>
    /// <param name="sourceId">Source identifier to remove.</param>
    /// <returns>Updated effect list.</returns>
    public static IReadOnlyList<ActiveEffect> RemoveBySource(IReadOnlyList<ActiveEffect> effects, string sourceId)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return effects.Where(e => e.SourceId != sourceId).ToArray();
    }

    /// <summary>Removes effects expiring at a turn/round boundary.</summary>
    /// <param name="effects">Existing effects.</param>
    /// <param name="boundary">Expiry boundary to process.</param>
    /// <returns>Updated effect list.</returns>
    public static IReadOnlyList<ActiveEffect> ExpireAtBoundary(IReadOnlyList<ActiveEffect> effects, DurationBoundary boundary)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return effects.Where(e => e.Duration.Boundary != boundary).ToArray();
    }

    /// <summary>Checks whether a condition is present by case-insensitive content id.</summary>
    /// <param name="effects">Existing effects.</param>
    /// <param name="conditionId">Condition content id.</param>
    /// <returns>True when present.</returns>
    public static bool HasCondition(IReadOnlyList<ActiveEffect> effects, string conditionId)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return effects.Any(e => string.Equals(e.ConditionId, conditionId, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Adjusts exhaustion level clamped to 0..6.</summary>
    /// <param name="currentLevel">Current exhaustion level (0..6).</param>
    /// <param name="delta">Change to apply.</param>
    /// <returns>Clamped exhaustion level.</returns>
    public static int AdjustExhaustion(int currentLevel, int delta)
    {
        if (currentLevel < 0 || currentLevel > MaxExhaustionLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(currentLevel), $"Exhaustion level must be 0..{MaxExhaustionLevel}.");
        }

        return Math.Clamp(currentLevel + delta, 0, MaxExhaustionLevel);
    }
}

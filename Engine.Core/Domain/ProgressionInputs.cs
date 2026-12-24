// <copyright file="ProgressionInputs.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// A recorded ability-score increase from an ASI or feat choice.
/// </summary>
/// <param name="Ability">Ability increased.</param>
/// <param name="Amount">Increase amount.</param>
/// <param name="Source">Source feature or feat id.</param>
public sealed record AbilityScoreIncrease(Ability Ability, int Amount, string Source);

/// <summary>
/// Canonical persisted progression inputs for a character (level-up details, feats, choices).
/// Derived features/bonuses are computed from these inputs and content.
/// </summary>
public sealed record ProgressionInputs
{
    /// <summary>Gets class levels keyed by class content id (multiclass-ready).</summary>
    public required IReadOnlyDictionary<string, int> ClassLevels { get; init; }

    /// <summary>Gets accumulated experience points.</summary>
    public int ExperiencePoints { get; init; }

    /// <summary>Gets chosen subclass by class id.</summary>
    public IReadOnlyDictionary<string, string> SubclassByClass { get; init; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets chosen feat ids.</summary>
    public IReadOnlyList<string> FeatIds { get; init; } = Array.Empty<string>();

    /// <summary>Gets recorded per-level hit point gains.</summary>
    public IReadOnlyList<int> HitPointGains { get; init; } = Array.Empty<int>();

    /// <summary>Gets structured choice option selections keyed by choice group key.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FeatureChoices { get; init; }
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets option-scoped sub-choice selections keyed by choice group key, option id, instance index, and sub-choice key.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ChoiceSubSelections { get; init; }
        = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets recorded ability-score increase allocations from ASI/feat choices.</summary>
    public IReadOnlyList<AbilityScoreIncrease> AbilityScoreIncreases { get; init; } = Array.Empty<AbilityScoreIncrease>();

    /// <summary>Gets runtime expended feature resource uses keyed by feature id.</summary>
    public IReadOnlyDictionary<string, int> FeatureResourceUses { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets spent Hit Dice keyed by class id.</summary>
    public IReadOnlyDictionary<string, int> HitDiceSpent { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets total character level across all classes.</summary>
    public int TotalLevel => this.ClassLevels.Values.Sum();

    /// <summary>
    /// Creates level-1 progression inputs for a single class.
    /// </summary>
    /// <param name="classId">Class content id.</param>
    /// <returns>Level-1 progression inputs.</returns>
    public static ProgressionInputs LevelOne(string classId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(classId);
        return new ProgressionInputs
        {
            ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [classId] = 1 },
        };
    }
}

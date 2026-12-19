// <copyright file="ProgressionInputs.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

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

    /// <summary>Gets selected feature/choice ids.</summary>
    public IReadOnlyList<string> FeatureChoices { get; init; } = Array.Empty<string>();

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

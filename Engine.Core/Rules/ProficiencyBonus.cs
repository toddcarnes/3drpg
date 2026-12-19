// <copyright file="ProficiencyBonus.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

/// <summary>
/// Computes the SRD proficiency bonus from total character level.
/// </summary>
public static class ProficiencyBonus
{
    /// <summary>Minimum supported character level.</summary>
    public const int MinLevel = 1;

    /// <summary>Maximum supported character level.</summary>
    public const int MaxLevel = 20;

    /// <summary>
    /// Gets the proficiency bonus for a total character level (1-20).
    /// </summary>
    /// <param name="level">Total character level.</param>
    /// <returns>Proficiency bonus.</returns>
    public static int ForLevel(int level)
    {
        if (level < MinLevel || level > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), $"Level must be between {MinLevel} and {MaxLevel}.");
        }

        return 2 + ((level - 1) / 4);
    }
}

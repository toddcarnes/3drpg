// <copyright file="WorldState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>Minimal persistent world-state seam (Phase 0); expanded by WorldStateRules in later phases.</summary>
public sealed record WorldState
{
    /// <summary>Gets named boolean flags.</summary>
    public IReadOnlyDictionary<string, bool> Flags { get; init; } = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets named integer counters.</summary>
    public IReadOnlyDictionary<string, int> Counters { get; init; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
}

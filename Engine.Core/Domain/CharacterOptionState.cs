// <copyright file="CharacterOptionState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// Canonical persisted runtime state for active structured option mechanics (pact weapon bond,
/// familiar form, gaze link, protector wards, and temporary familiar resistance).
/// </summary>
public sealed record CharacterOptionState
{
    /// <summary>Gets bonded or conjured Pact of the Blade weapon item id.</summary>
    public string? PactWeaponItemId { get; init; }

    /// <summary>Gets optional Pact of the Blade damage type override.</summary>
    public string? PactWeaponDamageType { get; init; }

    /// <summary>Gets conjured familiar monster/form id.</summary>
    public string? FamiliarFormId { get; init; }

    /// <summary>Gets Gaze of Two Minds linked willing creature id.</summary>
    public Guid? GazeTargetId { get; init; }

    /// <summary>Gets creature ids named on the Gift of the Protectors Book of Shadows page.</summary>
    public IReadOnlyList<Guid> ProtectorWardIds { get; init; } = Array.Empty<Guid>();

    /// <summary>Gets damage type selected for Investment of the Chain Master familiar resistance.</summary>
    public string? FamiliarResistanceDamageType { get; init; }

    /// <summary>Gets combat round through which the familiar resistance applies.</summary>
    public int? FamiliarResistanceRound { get; init; }
}

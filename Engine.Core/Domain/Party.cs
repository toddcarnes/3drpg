// <copyright file="Party.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// A character's membership in a party.
/// </summary>
/// <param name="CharacterId">Character id.</param>
/// <param name="OwnerId">Owning player id.</param>
public sealed record PartyMember(Guid CharacterId, Guid OwnerId);

/// <summary>
/// Result of placing a new character into a party.
/// </summary>
/// <param name="Party">Updated party.</param>
/// <param name="Member">Placed member.</param>
/// <param name="AddedToActive">Whether the member was auto-added to the active party.</param>
public sealed record PartyPlacementResult(Party Party, PartyMember Member, bool AddedToActive);

/// <summary>
/// Ordered active party (max six) plus roster of every character in the session.
/// </summary>
/// <param name="Active">Ordered active party.</param>
/// <param name="Roster">Every character, active or benched.</param>
public sealed record Party(IReadOnlyList<PartyMember> Active, IReadOnlyList<PartyMember> Roster)
{
    /// <summary>Maximum active party size.</summary>
    public const int MaxActive = 6;

    /// <summary>Gets an empty party.</summary>
    public static Party Empty { get; } = new(Array.Empty<PartyMember>(), Array.Empty<PartyMember>());
}

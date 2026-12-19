// <copyright file="PartyRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>
/// Pure structural and ownership rules for the active party and roster (ADR 0008).
/// </summary>
public static class PartyRules
{
    /// <summary>
    /// Places a newly created character into the roster and auto-activates when a seat is free
    /// and either play is solo or the owner has no active character.
    /// </summary>
    /// <param name="party">Current party.</param>
    /// <param name="characterId">New character id.</param>
    /// <param name="ownerId">Owner player id.</param>
    /// <param name="isSolo">Whether the session is solo.</param>
    /// <returns>Placement result.</returns>
    public static PartyPlacementResult PlaceNewCharacter(Party party, Guid characterId, Guid ownerId, bool isSolo)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (party.Roster.Any(m => m.CharacterId == characterId))
        {
            throw new InvalidOperationException($"Character '{characterId}' is already in the party roster.");
        }

        var member = new PartyMember(characterId, ownerId);
        var roster = party.Roster.Append(member).ToArray();
        var hasSeat = party.Active.Count < Party.MaxActive;
        var ownerHasActive = party.Active.Any(m => m.OwnerId == ownerId);
        var autoActivate = hasSeat && (isSolo || !ownerHasActive);
        var active = autoActivate ? party.Active.Append(member).ToArray() : party.Active;
        return new PartyPlacementResult(new Party(active, roster), member, autoActivate);
    }

    /// <summary>
    /// Adds a roster character to the active party.
    /// </summary>
    /// <param name="party">Current party.</param>
    /// <param name="characterId">Character to add.</param>
    /// <param name="isSolo">Whether the session is solo.</param>
    /// <returns>Updated party.</returns>
    public static Party AddToActive(Party party, Guid characterId, bool isSolo)
    {
        ArgumentNullException.ThrowIfNull(party);
        var member = FindRosterMember(party, characterId);
        if (party.Active.Any(m => m.CharacterId == characterId))
        {
            throw new InvalidOperationException($"Character '{characterId}' is already active.");
        }

        if (party.Active.Count >= Party.MaxActive)
        {
            throw new InvalidOperationException("Active party is full.");
        }

        if (!isSolo && party.Active.Any(m => m.OwnerId == member.OwnerId))
        {
            throw new InvalidOperationException("Owner already has an active character.");
        }

        return new Party(party.Active.Append(member).ToArray(), party.Roster);
    }

    /// <summary>
    /// Removes a character from the active party (benches them), keeping them in the roster.
    /// </summary>
    /// <param name="party">Current party.</param>
    /// <param name="characterId">Character to bench.</param>
    /// <returns>Updated party.</returns>
    public static Party RemoveFromActive(Party party, Guid characterId)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (!party.Active.Any(m => m.CharacterId == characterId))
        {
            throw new InvalidOperationException($"Character '{characterId}' is not active.");
        }

        return new Party(party.Active.Where(m => m.CharacterId != characterId).ToArray(), party.Roster);
    }

    /// <summary>
    /// Swaps an active character with a roster character in place.
    /// </summary>
    /// <param name="party">Current party.</param>
    /// <param name="activeCharacterId">Active character to bench.</param>
    /// <param name="rosterCharacterId">Roster character to activate.</param>
    /// <param name="isSolo">Whether the session is solo.</param>
    /// <returns>Updated party.</returns>
    public static Party SwapActive(Party party, Guid activeCharacterId, Guid rosterCharacterId, bool isSolo)
    {
        ArgumentNullException.ThrowIfNull(party);
        var outgoingIndex = -1;
        for (var i = 0; i < party.Active.Count; i++)
        {
            if (party.Active[i].CharacterId == activeCharacterId)
            {
                outgoingIndex = i;
                break;
            }
        }

        if (outgoingIndex < 0)
        {
            throw new InvalidOperationException($"Character '{activeCharacterId}' is not active.");
        }

        var incoming = FindRosterMember(party, rosterCharacterId);
        if (party.Active.Any(m => m.CharacterId == rosterCharacterId))
        {
            throw new InvalidOperationException($"Character '{rosterCharacterId}' is already active.");
        }

        if (!isSolo && party.Active.Where((_, index) => index != outgoingIndex).Any(m => m.OwnerId == incoming.OwnerId))
        {
            throw new InvalidOperationException("Owner already has another active character.");
        }

        var active = party.Active.ToArray();
        active[outgoingIndex] = incoming;
        return new Party(active, party.Roster);
    }

    /// <summary>
    /// Moves an active party member to a new ordered position.
    /// </summary>
    /// <param name="party">Current party.</param>
    /// <param name="characterId">Active character to move.</param>
    /// <param name="newIndex">New zero-based index within 0..Active.Count-1.</param>
    /// <returns>Updated party.</returns>
    public static Party ReorderActive(Party party, Guid characterId, int newIndex)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (newIndex < 0 || newIndex >= party.Active.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(newIndex), "Index must be within the active party.");
        }

        var list = party.Active.ToList();
        var currentIndex = list.FindIndex(m => m.CharacterId == characterId);
        if (currentIndex < 0)
        {
            throw new InvalidOperationException($"Character '{characterId}' is not active.");
        }

        var member = list[currentIndex];
        list.RemoveAt(currentIndex);
        list.Insert(newIndex, member);
        return new Party(list, party.Roster);
    }

    private static PartyMember FindRosterMember(Party party, Guid characterId)
    {
        var member = party.Roster.FirstOrDefault(m => m.CharacterId == characterId);
        if (member is null)
        {
            throw new InvalidOperationException($"Character '{characterId}' is not in the roster.");
        }

        return member;
    }
}

// <copyright file="LocalVisibilityMemory.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Protocol;

/// <summary>Client-local last-known enemy marker for an unseen creature.</summary>
/// <param name="CreatureId">Creature id.</param>
/// <param name="X">Last visible grid X.</param>
/// <param name="Y">Last visible grid Y.</param>
/// <param name="Z">Last visible elevation layer Z.</param>
internal readonly record struct LastKnownMarker(Guid CreatureId, int X, int Y, int Z);

/// <summary>
/// Client-local memory of last-known enemy positions for rendering non-interactive ghost markers.
/// Not persisted; resets on game/scene/layer changes or when combat ends.
/// </summary>
internal sealed class LocalSceneVisibilityMemory
{
    private readonly Dictionary<Guid, (int X, int Y, int Z)> lastKnown = new();
    private Guid? gameId;
    private string? sceneId;
    private int activeZ;

    /// <summary>
    /// Updates last-known markers from a fresh snapshot and returns currently unseen enemy markers.
    /// </summary>
    /// <param name="snapshot">Latest game snapshot.</param>
    /// <returns>Non-interactive last-known markers for unseen enemies.</returns>
    public IReadOnlyList<LastKnownMarker> Update(GameSnapshotResponse snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (this.gameId != snapshot.GameId ||
            !string.Equals(this.sceneId, snapshot.SceneId, StringComparison.Ordinal) ||
            this.activeZ != snapshot.ActiveZ ||
            snapshot.ViewMode != GameViewMode.LocalScene)
        {
            this.lastKnown.Clear();
            this.gameId = snapshot.GameId;
            this.sceneId = snapshot.SceneId;
            this.activeZ = snapshot.ActiveZ;
        }

        if (snapshot.Combat is null || !snapshot.InCombat)
        {
            this.lastKnown.Clear();
            return Array.Empty<LastKnownMarker>();
        }

        var visibleIds = new HashSet<Guid>();
        var visibleCells = new HashSet<(int X, int Y, int Z)>();
        foreach (var combatant in snapshot.Combat.Combatants)
        {
            if (combatant.IsPlayerCharacter)
            {
                continue;
            }

            visibleIds.Add(combatant.Id);
            visibleCells.Add((combatant.X, combatant.Y, combatant.Z));
            if (combatant.IsDead || combatant.Hp <= 0)
            {
                this.lastKnown.Remove(combatant.Id);
            }
            else
            {
                this.lastKnown[combatant.Id] = (combatant.X, combatant.Y, combatant.Z);
            }
        }

        var partyCells = snapshot.ActiveParty
            .Select(member => (member.X, member.Y, member.Z))
            .ToHashSet();
        foreach (var marker in this.lastKnown.ToArray())
        {
            if (visibleIds.Contains(marker.Key) ||
                marker.Value.Z != snapshot.ActiveZ ||
                partyCells.Contains(marker.Value) ||
                visibleCells.Contains(marker.Value))
            {
                if (!visibleIds.Contains(marker.Key))
                {
                    this.lastKnown.Remove(marker.Key);
                }

                continue;
            }
        }

        return this.lastKnown
            .Where(pair => !visibleIds.Contains(pair.Key))
            .OrderBy(pair => pair.Key)
            .Select(pair => new LastKnownMarker(pair.Key, pair.Value.X, pair.Value.Y, pair.Value.Z))
            .ToArray();
    }
}

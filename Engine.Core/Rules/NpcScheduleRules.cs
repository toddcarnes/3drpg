// <copyright file="NpcScheduleRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>Deterministic daily schedule evaluation and ambient NPC wandering positions.</summary>
public static class NpcScheduleRules
{
    /// <summary>Resolves the active schedule slot for a game-clock time.</summary>
    /// <param name="schedule">Daily schedule slots.</param>
    /// <param name="elapsedSeconds">Game-clock seconds since session start.</param>
    /// <returns>Active slot, or null when no schedule slot matches.</returns>
    public static NpcScheduleSlot? ResolveActiveSlot(IReadOnlyList<NpcScheduleSlot>? schedule, long elapsedSeconds)
    {
        if (schedule is null || schedule.Count == 0)
        {
            return null;
        }

        var hour = (int)(((elapsedSeconds / 3600) % 24 + 24) % 24);
        foreach (var slot in schedule)
        {
            var wraps = slot.StartHour > slot.EndHour;
            var matches = wraps
                ? hour >= slot.StartHour || hour < slot.EndHour
                : hour >= slot.StartHour && hour < slot.EndHour;
            if (matches)
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>Computes the deterministic current position of a generated NPC based on authored schedules.</summary>
    /// <param name="npc">Generated NPC with authored schedule and anchor definition.</param>
    /// <param name="scene">Optional scene used to keep wandering positions on walkable cells.</param>
    /// <param name="elapsedSeconds">Game-clock seconds since session start.</param>
    /// <returns>Current grid position.</returns>
    public static GridPosition ResolvePosition(GeneratedNpc npc, SceneDefinition? scene, long elapsedSeconds)
    {
        ArgumentNullException.ThrowIfNull(npc);
        var anchor = new GridPosition(npc.Definition.X ?? 0, npc.Definition.Y ?? 0, npc.Definition.Z ?? 0);
        if (scene is null || npc.MerchantId is not null || npc.Schedule is null || npc.Schedule.Count == 0)
        {
            return anchor;
        }

        var slot = ResolveActiveSlot(npc.Schedule, elapsedSeconds);
        if (slot is null ||
            string.Equals(slot.Activity, "Sleep", StringComparison.OrdinalIgnoreCase))
        {
            return anchor;
        }

        // Building-bound service roles stay at their counters; ambient commoners/hunters/travelers roam a small deterministic area.
        var hour = (int)(((elapsedSeconds / 3600) % 24 + 24) % 24);
        var hash = StableHash($"{npc.NpcId}|{slot.Activity}|{slot.LocationTag}|{hour}");
        var offsets = new List<(int Dx, int Dy)>();
        var radius = string.Equals(slot.Activity, "Socialize", StringComparison.OrdinalIgnoreCase) ? 3 : 2;
        for (var dy = -radius; dy <= radius; dy++)
        {
            for (var dx = -radius; dx <= radius; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                if (Math.Abs(dx) + Math.Abs(dy) <= radius)
                {
                    offsets.Add((dx, dy));
                }
            }
        }

        offsets = offsets
            .OrderBy(offset => StableHash($"{hash}|{offset.Dx}|{offset.Dy}"))
            .ToList();
        foreach (var offset in offsets)
        {
            var candidate = new GridPosition(anchor.X + offset.Dx, anchor.Y + offset.Dy, anchor.Z);
            if (candidate.X < 0 || candidate.Y < 0 || candidate.Y >= scene.Height || candidate.X >= scene.Width)
            {
                continue;
            }

            if (ExplorationRules.IsBlockingTerrain(scene, candidate.X, candidate.Y, candidate.Z))
            {
                continue;
            }

            var layer = scene.Layers.FirstOrDefault(l => l.Z == candidate.Z);
            if (layer is null || candidate.Y >= layer.TerrainRows.Count || candidate.X >= layer.TerrainRows[candidate.Y].Length)
            {
                continue;
            }

            if (layer.TerrainRows[candidate.Y][candidate.X] is '>' or '<' or 'v' or ' ')
            {
                continue;
            }

            return candidate;
        }

        return anchor;
    }

    private static uint StableHash(string text)
    {
        var hash = 2166136261u;
        foreach (var ch in text)
        {
            hash ^= ch;
            hash *= 16777619u;
        }

        return hash;
    }
}

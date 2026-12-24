// <copyright file="NameUniquenessRegistry.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Domain;

/// <summary>
/// Mutable per-world uniqueness registry and assignment cache for procedural name generation.
/// Serialized through <see cref="NameUniquenessSnapshot"/> inside the session runtime snapshot.
/// </summary>
public sealed class NameUniquenessRegistry
{
    private readonly Dictionary<string, HashSet<string>> usedNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> assignments = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes a new empty registry.</summary>
    public NameUniquenessRegistry()
    {
    }

    /// <summary>Initializes a registry from a persisted snapshot.</summary>
    /// <param name="snapshot">Snapshot to import, or null for an empty registry.</param>
    public NameUniquenessRegistry(NameUniquenessSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        foreach (var (key, names) in snapshot.UsedNames)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                set.Add(name);
            }

            this.usedNames[key] = set;
        }

        foreach (var (key, name) in snapshot.Assignments)
        {
            this.assignments[key] = name;
        }
    }

    /// <summary>Gets the number of recorded unique-name scopes.</summary>
    public int ScopeCount => this.usedNames.Count;

    /// <summary>Gets the number of cached entity-name assignments.</summary>
    public int AssignmentCount => this.assignments.Count;

    /// <summary>Exports an immutable, deterministically ordered snapshot of the registry.</summary>
    /// <returns>Registry snapshot.</returns>
    public NameUniquenessSnapshot ExportState()
    {
        var used = this.usedNames
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => (IReadOnlyList<string>)kvp.Value.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray(),
                StringComparer.Ordinal);
        var assigned = this.assignments
            .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
            .ToDictionary(kvp => kvp.Key, kvp => kvp.Value, StringComparer.Ordinal);

        return new NameUniquenessSnapshot(used, assigned);
    }

    /// <summary>Attempts to retrieve a previously assigned name for an entity/category key.</summary>
    /// <param name="assignmentKey">Assignment key.</param>
    /// <param name="name">Assigned display name when found.</param>
    /// <returns>True when an assignment exists.</returns>
    public bool TryGetAssignment(string assignmentKey, out string? name)
    {
        if (this.assignments.TryGetValue(assignmentKey, out var found))
        {
            name = found;
            return true;
        }

        name = null;
        return false;
    }

    /// <summary>Records the stable name assignment for an entity/category key.</summary>
    /// <param name="assignmentKey">Assignment key.</param>
    /// <param name="name">Display name to persist.</param>
    public void RecordAssignment(string assignmentKey, string name)
    {
        this.assignments[assignmentKey] = name;
    }

    /// <summary>Gets whether a normalized name is already used within a scope key.</summary>
    /// <param name="scopeKey">Scope key (region/campaign/global).</param>
    /// <param name="normalizedName">Normalized candidate name.</param>
    /// <returns>True when the name is already recorded.</returns>
    public bool IsUsed(string scopeKey, string normalizedName)
    {
        return this.usedNames.TryGetValue(scopeKey, out var set) && set.Contains(normalizedName);
    }

    /// <summary>Marks a normalized name as used within a scope key.</summary>
    /// <param name="scopeKey">Scope key (region/campaign/global).</param>
    /// <param name="normalizedName">Normalized candidate name.</param>
    public void MarkUsed(string scopeKey, string normalizedName)
    {
        if (!this.usedNames.TryGetValue(scopeKey, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            this.usedNames[scopeKey] = set;
        }

        set.Add(normalizedName);
    }
}

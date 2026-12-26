// <copyright file="ExplorationState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

/// <summary>3D grid coordinate with discrete vertical elevation layer Z (0 = ground, positive = up, negative = down).</summary>
/// <param name="X">Grid X coordinate.</param>
/// <param name="Y">Grid Y coordinate.</param>
/// <param name="Z">Vertical elevation layer index.</param>
public readonly record struct GridPosition(int X, int Y, int Z = 0);

/// <summary>Runtime trap state within a scene.</summary>
/// <param name="TrapId">Trap content id.</param>
/// <param name="Detected">Whether the trap has been detected.</param>
/// <param name="Disarmed">Whether the trap has been disarmed.</param>
/// <param name="Triggered">Whether the trap has been triggered.</param>
public sealed record TrapRuntimeState(
    string TrapId,
    bool Detected = false,
    bool Disarmed = false,
    bool Triggered = false);

/// <summary>Runtime door/secret door state within a scene.</summary>
/// <param name="DoorId">Door id from the scene.</param>
/// <param name="Open">Whether the door is open.</param>
/// <param name="Discovered">Whether a secret door has been discovered.</param>
/// <param name="Unlocked">Whether a locked door has been unlocked.</param>
public sealed record DoorRuntimeState(
    string DoorId,
    bool Open = false,
    bool Discovered = false,
    bool Unlocked = false);

/// <summary>Persisted hidden-creature state with its Stealth check total.</summary>
/// <param name="CreatureId">Creature/character id.</param>
/// <param name="CheckTotal">Stealth check total used as the hidden DC.</param>
public sealed record HiddenCreatureState(
    Guid CreatureId,
    int CheckTotal);

/// <summary>Kinds of rest.</summary>
public enum RestKind
{
    /// <summary>Short Rest (about 1 hour).</summary>
    ShortRest,

    /// <summary>Long Rest (at least 8 hours).</summary>
    LongRest,
}

/// <summary>Active rest tracking state.</summary>
/// <param name="Kind">Rest kind.</param>
/// <param name="StartElapsedSeconds">Clock time when the rest began.</param>
/// <param name="Interruptions">Number of long-rest interruptions requiring extra hours.</param>
/// <param name="ShortRestBenefitsApplied">Whether interrupted long rest already granted short rest benefits.</param>
public sealed record RestProgress(
    RestKind Kind,
    long StartElapsedSeconds,
    int Interruptions = 0,
    bool ShortRestBenefitsApplied = false);

/// <summary>Persistent exploration runtime state stored in GameState.</summary>
public sealed record ExplorationState
{
    /// <summary>Gets current scene id.</summary>
    public string? SceneId { get; init; }

    /// <summary>Gets positions keyed by creature/character id.</summary>
    public IReadOnlyDictionary<Guid, GridPosition> Positions { get; init; } = new Dictionary<Guid, GridPosition>();

    /// <summary>Gets trap states keyed by trap id.</summary>
    public IReadOnlyDictionary<string, TrapRuntimeState> Traps { get; init; } = new Dictionary<string, TrapRuntimeState>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets door states keyed by door id.</summary>
    public IReadOnlyDictionary<string, DoorRuntimeState> Doors { get; init; } = new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets last encounter check clock times keyed by encounter table id.</summary>
    public IReadOnlyDictionary<string, long> LastEncounterCheckSeconds { get; init; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets clock time when the last Long Rest completed.</summary>
    public long? LastLongRestCompletedSeconds { get; init; }

    /// <summary>Gets active rest progress, if any.</summary>
    public RestProgress? ActiveRest { get; init; }

    /// <summary>Gets character ids that may change prepared spells once after finishing a Long Rest.</summary>
    public IReadOnlyList<Guid>? SpellPreparationCharacterIds { get; init; }

    /// <summary>Gets character ids with an open one-shot post-rest prepared-spell window.</summary>
    public IReadOnlyList<Guid> SpellPreparationCharacters => this.SpellPreparationCharacterIds ?? Array.Empty<Guid>();

    /// <summary>Gets persisted hidden character states keyed by character id.</summary>
    public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenCreatures { get; init; } = new Dictionary<Guid, HiddenCreatureState>();

    /// <summary>Gets hidden character states as a non-null map.</summary>
    public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenStates => this.HiddenCreatures ?? new Dictionary<Guid, HiddenCreatureState>();

    /// <summary>Gets empty exploration state.</summary>
    public static ExplorationState Empty { get; } = new();
}

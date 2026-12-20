// <copyright file="CombatState.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Rules;

/// <summary>Phase of a combat encounter.</summary>
public enum CombatPhase
{
    /// <summary>Combat is active and accepting actions.</summary>
    Active,

    /// <summary>Combat has ended.</summary>
    Ended,
}

/// <summary>Per-creature action allowance ledger for the current turn.</summary>
/// <param name="Actions">Remaining Actions.</param>
/// <param name="BonusActions">Remaining Bonus Actions.</param>
/// <param name="Reactions">Remaining Reactions.</param>
/// <param name="MovementFeet">Remaining movement in feet.</param>
/// <param name="FreeObjectInteraction">Whether the free object interaction is available.</param>
public sealed record CombatantAllowances(
    int Actions = 0,
    int BonusActions = 0,
    int Reactions = 0,
    int MovementFeet = 0,
    bool FreeObjectInteraction = false)
{
    /// <summary>Gets empty allowances.</summary>
    public static CombatantAllowances None { get; } = new();

    /// <summary>
    /// Creates baseline turn allowances.
    /// </summary>
    /// <param name="speedFeet">Creature speed.</param>
    /// <returns>Turn allowances.</returns>
    public static CombatantAllowances ForTurn(int speedFeet)
        => new(1, 1, 1, Math.Max(0, speedFeet), true);
}

/// <summary>Damage part used by combat actions.</summary>
/// <param name="Dice">Dice expression string.</param>
/// <param name="DamageType">Damage type.</param>
/// <param name="RequiresAdvantage">Whether this bonus damage only applies when the attack roll had Advantage.</param>
public sealed record CombatDamagePart(string Dice, DamageType DamageType, bool RequiresAdvantage = false);

/// <summary>State of one combatant.</summary>
public sealed record CombatantState
{
    /// <summary>Gets combatant/character id.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets display name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets team identifier ("party" or "monsters").</summary>
    public required string Team { get; init; }

    /// <summary>Gets whether this combatant is a player character.</summary>
    public bool IsPlayerCharacter { get; init; }

    /// <summary>Gets monster content id for monster combatants.</summary>
    public string? MonsterId { get; init; }

    /// <summary>Gets canonical character state for player characters.</summary>
    public Character? Character { get; init; }

    /// <summary>Gets current hit points.</summary>
    public int Hp { get; init; }

    /// <summary>Gets maximum hit points.</summary>
    public int MaxHp { get; init; }

    /// <summary>Gets temporary hit points.</summary>
    public int TempHp { get; init; }

    /// <summary>Gets Armor Class.</summary>
    public int ArmorClass { get; init; }

    /// <summary>Gets initiative roll total.</summary>
    public int Initiative { get; init; }

    /// <summary>Gets speed in feet.</summary>
    public int Speed { get; init; }

    /// <summary>Gets creature size.</summary>
    public Size Size { get; init; } = Size.Medium;

    /// <summary>Gets ability scores.</summary>
    public AbilityScores AbilityScores { get; init; } = AbilityScores.AllTen;

    /// <summary>Gets saving throw bonuses by ability.</summary>
    public IReadOnlyDictionary<Ability, int> SavingThrowBonuses { get; init; } = new Dictionary<Ability, int>();

    /// <summary>Gets damage resistances.</summary>
    public IReadOnlyList<DamageType> Resistances { get; init; } = Array.Empty<DamageType>();

    /// <summary>Gets damage immunities.</summary>
    public IReadOnlyList<DamageType> Immunities { get; init; } = Array.Empty<DamageType>();

    /// <summary>Gets condition immunity ids.</summary>
    public IReadOnlyList<string> ConditionImmunities { get; init; } = Array.Empty<string>();

    /// <summary>Gets active effects/conditions.</summary>
    public IReadOnlyList<ActiveEffect> ActiveEffects { get; init; } = Array.Empty<ActiveEffect>();

    /// <summary>Gets exhaustion level 0-6.</summary>
    public int Exhaustion { get; init; }

    /// <summary>Gets death save successes.</summary>
    public int DeathSaveSuccesses { get; init; }

    /// <summary>Gets death save failures.</summary>
    public int DeathSaveFailures { get; init; }

    /// <summary>Gets whether the combatant is Stable at 0 HP.</summary>
    public bool IsStable { get; init; }

    /// <summary>Gets whether the combatant is dead.</summary>
    public bool IsDead { get; init; }

    /// <summary>Gets whether the combatant is Dodging.</summary>
    public bool IsDodging { get; init; }

    /// <summary>Gets whether the combatant is Disengaged.</summary>
    public bool IsDisengaged { get; init; }

    /// <summary>Gets whether the combatant has Help advantage on their next attack.</summary>
    public bool HasHelpAdvantage { get; init; }

    /// <summary>Gets whether the combatant has already used Cleave this turn.</summary>
    public bool UsedCleaveThisTurn { get; init; }

    /// <summary>Gets whether the combatant has already used Nick this turn.</summary>
    public bool UsedNickThisTurn { get; init; }

    /// <summary>Gets whether the combatant cast a Bonus Action spell this turn.</summary>
    public bool CastBonusActionSpellThisTurn { get; init; }

    /// <summary>Gets target id for Vex Advantage on the next attack roll against that target.</summary>
    public Guid? VexTargetId { get; init; }

    /// <summary>Gets combat round in which Vex was applied (expires at end of next turn).</summary>
    public int? VexSetRound { get; init; }

    /// <summary>Gets whether the combatant has Disadvantage on its next attack roll from Sap.</summary>
    public bool HasSapDisadvantage { get; init; }

    /// <summary>Gets source combatant id that applied Sap.</summary>
    public Guid? SapSourceId { get; init; }

    /// <summary>Gets speed reduction in feet from Slow (non-stacking, max 10).</summary>
    public int SlowPenaltyFeet { get; init; }

    /// <summary>Gets source combatant id that applied Slow.</summary>
    public Guid? SlowSourceId { get; init; }

    /// <summary>Gets grid position.</summary>
    public GridPosition Position { get; init; }
}

/// <summary>Combat action kinds.</summary>
public enum CombatActionKind
{
    /// <summary>Make an attack or save-based action.</summary>
    Attack,

    /// <summary>Move using movement allowance.</summary>
    Move,

    /// <summary>Dash (Action for extra movement).</summary>
    Dash,

    /// <summary>Disengage (Action; avoids opportunity attacks).</summary>
    Disengage,

    /// <summary>Dodge (Action; attacks against actor have disadvantage).</summary>
    Dodge,

    /// <summary>Help an ally (Action; grants advantage on next attack).</summary>
    Help,

    /// <summary>Grapple target (Action; target save).</summary>
    Grapple,

    /// <summary>Shove target prone (Action; target save).</summary>
    Shove,

    /// <summary>Cast a spell through SpellRules.</summary>
    CastSpell,

    /// <summary>End current turn and advance initiative.</summary>
    EndTurn,
}

/// <summary>Atomic combat action submitted to CombatRules.Apply.</summary>
/// <param name="Kind">Action kind.</param>
/// <param name="ActorId">Acting combatant id.</param>
/// <param name="TargetId">Optional target combatant id.</param>
/// <param name="ActionName">Optional monster action id/name.</param>
/// <param name="SpellId">Spell id for CastSpell.</param>
/// <param name="SpellSource">Optional explicit spell cast source.</param>
/// <param name="Destination">Destination cell for Move.</param>
/// <param name="AttackBonus">Explicit attack bonus override.</param>
/// <param name="DamageDice">Explicit single damage dice override.</param>
/// <param name="DamageParts">Explicit damage parts override.</param>
/// <param name="DamageType">Damage type for a single damage dice action.</param>
/// <param name="SaveAbility">Save ability for save-based action/spell.</param>
/// <param name="SaveDC">Save DC for save-based action.</param>
/// <param name="HalfDamageOnSuccess">Whether save success halves damage.</param>
/// <param name="RangeFeet">Optional explicit range/reach in feet.</param>
/// <param name="ConditionId">Optional condition applied on failure/hit.</param>
/// <param name="Conditions">Optional multiple conditions applied on failure/hit.</param>
/// <param name="DurationRounds">Optional condition duration in rounds.</param>
public sealed record CombatAction(
    CombatActionKind Kind,
    Guid ActorId,
    Guid? TargetId = null,
    string? ActionName = null,
    string? SpellId = null,
    SpellCastSource? SpellSource = null,
    GridPosition? Destination = null,
    int? AttackBonus = null,
    DiceExpression? DamageDice = null,
    IReadOnlyList<CombatDamagePart>? DamageParts = null,
    DamageType? DamageType = null,
    Ability? SaveAbility = null,
    int? SaveDC = null,
    bool HalfDamageOnSuccess = false,
    int? RangeFeet = null,
    string? ConditionId = null,
    IReadOnlyList<string>? Conditions = null,
    int? DurationRounds = null);

/// <summary>Combat context supplied explicitly to pure combat rules.</summary>
/// <param name="Content">Loaded game content.</param>
/// <param name="Scene">Optional scene for grid movement/terrain.</param>
public sealed record CombatContext(GameContent Content, SceneDefinition? Scene = null);

/// <summary>Monster spawn request for starting combat.</summary>
/// <param name="MonsterId">Monster content id.</param>
/// <param name="Position">Initial grid position.</param>
/// <param name="Name">Optional display name override.</param>
/// <param name="HpOverride">Optional HP override.</param>
/// <param name="Team">Team identifier (default monsters).</param>
/// <param name="Surprised">Whether the monster is surprised (rolls initiative with disadvantage).</param>
public sealed record MonsterSpawn(
    string MonsterId,
    GridPosition Position,
    string? Name = null,
    int? HpOverride = null,
    string Team = "monsters",
    bool? Surprised = null);

/// <summary>Ordered combat event.</summary>
/// <param name="Kind">Event kind.</param>
/// <param name="ActorId">Optional actor id.</param>
/// <param name="TargetId">Optional target id.</param>
/// <param name="Amount">Optional numeric amount.</param>
/// <param name="Message">Optional message/metadata.</param>
public sealed record CombatEvent(
    string Kind,
    Guid? ActorId = null,
    Guid? TargetId = null,
    int? Amount = null,
    string? Message = null);

/// <summary>Result of a combat transition.</summary>
/// <param name="State">Updated combat state.</param>
/// <param name="Rng">Updated RNG state.</param>
/// <param name="Success">Whether action was valid.</param>
/// <param name="Error">Error message on failure.</param>
/// <param name="Events">Ordered events.</param>
public sealed record CombatResult(
    CombatState State,
    RngState Rng,
    bool Success = true,
    string? Error = null,
    IReadOnlyList<CombatEvent>? Events = null);

/// <summary>Result of starting a combat encounter.</summary>
/// <param name="Combat">Started combat state.</param>
/// <param name="Rng">Updated RNG state.</param>
/// <param name="Success">Whether start succeeded.</param>
/// <param name="Error">Error when start failed.</param>
/// <param name="Events">Ordered events.</param>
public sealed record CombatStartResult(
    CombatState Combat,
    RngState Rng,
    bool Success = true,
    string? Error = null,
    IReadOnlyList<CombatEvent>? Events = null);

/// <summary>
/// Immutable combat aggregate stored in GameState.ActiveCombat (ADR 0009).
/// </summary>
/// <param name="CombatId">Combat id.</param>
public sealed record CombatState(Guid CombatId)
{
    /// <summary>Gets current round number.</summary>
    public int Round { get; init; } = 1;

    /// <summary>Gets optional scene id for spatial grid.</summary>
    public string? SceneId { get; init; }

    /// <summary>Gets fixed initiative order.</summary>
    public IReadOnlyList<Guid> InitiativeOrder { get; init; } = Array.Empty<Guid>();

    /// <summary>Gets current turn index in initiative order.</summary>
    public int CurrentTurnIndex { get; init; }

    /// <summary>Gets combat phase.</summary>
    public CombatPhase Phase { get; init; } = CombatPhase.Active;

    /// <summary>Gets combatants keyed by id.</summary>
    public IReadOnlyDictionary<Guid, CombatantState> Combatants { get; init; } = new Dictionary<Guid, CombatantState>();

    /// <summary>Gets allowance ledgers keyed by combatant id.</summary>
    public IReadOnlyDictionary<Guid, CombatantAllowances> Allowances { get; init; } = new Dictionary<Guid, CombatantAllowances>();

    /// <summary>Gets current actor id, or null when ended.</summary>
    public Guid? CurrentActorId
    {
        get
        {
            if (this.Phase == CombatPhase.Ended || this.CurrentTurnIndex < 0 || this.CurrentTurnIndex >= this.InitiativeOrder.Count)
            {
                return null;
            }

            return this.InitiativeOrder[this.CurrentTurnIndex];
        }
    }
}

/// <summary>Combat state construction helpers for rules tests/server.</summary>
public static class CombatStateExtensions
{
    /// <summary>
    /// Creates a deep-ish copy of combat state with one combatant replaced.
    /// </summary>
    /// <param name="state">Combat state.</param>
    /// <param name="combatant">Updated combatant.</param>
    /// <returns>Updated combat state.</returns>
    public static CombatState WithCombatant(this CombatState state, CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(combatant);
        var combatants = new Dictionary<Guid, CombatantState>(state.Combatants)
        {
            [combatant.Id] = combatant,
        };
        return state with { Combatants = combatants };
    }
}

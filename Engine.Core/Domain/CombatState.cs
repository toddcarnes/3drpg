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

    /// <summary>Combat is paused awaiting a reaction response (ADR 0009).</summary>
    AwaitingReaction,

    /// <summary>Combat has ended.</summary>
    Ended,
}

/// <summary>Perceivable combat trigger kinds for Ready actions and reaction hooks.</summary>
public enum CombatTriggerKind
{
    /// <summary>A combatant's turn starts.</summary>
    TurnStarted,

    /// <summary>A combatant's turn ends.</summary>
    TurnEnded,

    /// <summary>A creature enters the reactor's configured range.</summary>
    EnteredRange,

    /// <summary>A creature leaves the reactor's configured range.</summary>
    LeftRange,

    /// <summary>A creature is attacked (subject is the attack target).</summary>
    Attacked,

    /// <summary>A creature takes damage.</summary>
    Damaged,

    /// <summary>A creature casts or releases a spell.</summary>
    SpellCast,

    /// <summary>A condition is applied to a creature.</summary>
    ConditionApplied,

    /// <summary>A creature drops to 0 hit points or dies.</summary>
    Dropped,
}

/// <summary>Subject filter for a combat trigger.</summary>
public enum CombatTriggerSubject
{
    /// <summary>Any creature.</summary>
    Any,

    /// <summary>The readied creature itself.</summary>
    Self,

    /// <summary>A creature on the readied creature's team (excluding itself).</summary>
    Ally,

    /// <summary>A creature on a different team.</summary>
    Hostile,

    /// <summary>One specific combatant id.</summary>
    Specific,
}

/// <summary>Attack outcome filter for <see cref="CombatTriggerKind.Attacked"/> triggers.</summary>
public enum CombatAttackOutcome
{
    /// <summary>Any attack outcome.</summary>
    Any,

    /// <summary>Attack hit.</summary>
    Hit,

    /// <summary>Attack missed.</summary>
    Miss,

    /// <summary>Attack scored a critical hit.</summary>
    Critical,
}

/// <summary>Structured trigger predicate shared by Ready actions and reaction hooks (ADR 0009).</summary>
/// <param name="Kind">Trigger event kind.</param>
/// <param name="Subject">Subject filter.</param>
/// <param name="SubjectId">Specific subject id when <paramref name="Subject"/> is <see cref="CombatTriggerSubject.Specific"/>.</param>
/// <param name="RangeFeet">Range in feet for entered/left-range triggers.</param>
/// <param name="ConditionId">Optional condition content id for condition-applied triggers.</param>
/// <param name="AttackOutcome">Optional attack outcome filter for attacked triggers.</param>
public sealed record TriggerSpec(
    CombatTriggerKind Kind,
    CombatTriggerSubject Subject = CombatTriggerSubject.Any,
    Guid? SubjectId = null,
    int? RangeFeet = null,
    string? ConditionId = null,
    CombatAttackOutcome AttackOutcome = CombatAttackOutcome.Any);

/// <summary>Fixed payload chosen when taking the Ready action.</summary>
/// <param name="Kind">Payload action kind.</param>
/// <param name="TargetId">Optional single target combatant id.</param>
/// <param name="TargetIds">Optional multiple target combatant ids for area/multi-target spells.</param>
/// <param name="Origin">Optional spell area origin or direction cell.</param>
/// <param name="Destination">Optional movement destination.</param>
/// <param name="SpellId">Optional spell content id for CastSpell payloads.</param>
/// <param name="SpellSource">Optional explicit spell cast source captured at Ready time.</param>
/// <param name="SkillId">Optional skill id for Search/Study payloads.</param>
/// <param name="ObjectId">Optional scene object id for Utilize payloads.</param>
public sealed record ReadiedPayload(
    CombatActionKind Kind,
    Guid? TargetId = null,
    IReadOnlyList<Guid>? TargetIds = null,
    GridPosition? Origin = null,
    GridPosition? Destination = null,
    string? SpellId = null,
    SpellCastSource? SpellSource = null,
    string? SkillId = null,
    string? ObjectId = null);

/// <summary>Readied action held by a combatant until its trigger fires or it expires.</summary>
/// <param name="Trigger">Trigger predicate.</param>
/// <param name="Payload">Readied payload.</param>
/// <param name="EffectiveSlotLevel">Spell slot level used when the readied spell was cast.</param>
public sealed record ReadiedAction(
    TriggerSpec Trigger,
    ReadiedPayload Payload,
    int? EffectiveSlotLevel = null);

/// <summary>Kind of pending reaction window.</summary>
public enum PendingReactionKind
{
    /// <summary>Opportunity attack triggered by leaving reach.</summary>
    OpportunityAttack,

    /// <summary>Readied action triggered by a combat event.</summary>
    ReadiedAction,
}

/// <summary>Kind of suspended combat step resumed after pending reactions resolve.</summary>
public enum SuspendedStepKind
{
    /// <summary>No suspended step.</summary>
    None,

    /// <summary>Complete one voluntary move step after opportunity attacks resolve.</summary>
    CompleteMove,

    /// <summary>Continue a readied multi-step movement path.</summary>
    ReadiedMove,
}

/// <summary>Combat step suspended while pending reactions resolve.</summary>
/// <param name="Kind">Suspended step kind.</param>
/// <param name="ActorId">Acting combatant id.</param>
/// <param name="Destination">Move destination for single-step moves.</param>
/// <param name="Path">Ordered path cells for readied movement.</param>
/// <param name="StepIndex">Next path index to process.</param>
/// <param name="CostFeet">Movement cost for single-step moves.</param>
/// <param name="BudgetFeet">Remaining readied movement budget in feet.</param>
/// <param name="OaChecked">Whether opportunity attacks for the current path step were already opened.</param>
public sealed record SuspendedCombatStep(
    SuspendedStepKind Kind,
    Guid ActorId,
    GridPosition? Destination = null,
    IReadOnlyList<GridPosition>? Path = null,
    int StepIndex = 0,
    int CostFeet = 0,
    int BudgetFeet = 0,
    bool OaChecked = false);

/// <summary>One persisted pending reaction window on the combat reaction stack.</summary>
/// <param name="Id">Unique pending window id.</param>
/// <param name="Kind">Window kind.</param>
/// <param name="Summary">Player-facing trigger summary.</param>
/// <param name="TriggerSubjectId">Trigger subject combatant id.</param>
/// <param name="ReactorId">Current reactor id, or null when this frame is awaiting nested resolution/continuation.</param>
/// <param name="RemainingReactorIds">Remaining eligible reactor ids after the current reactor.</param>
/// <param name="SuspendedStep">Optional suspended step resumed after all reactors resolve.</param>
public sealed record PendingReaction(
    Guid Id,
    PendingReactionKind Kind,
    string Summary,
    Guid TriggerSubjectId,
    Guid? ReactorId,
    IReadOnlyList<Guid> RemainingReactorIds,
    SuspendedCombatStep? SuspendedStep = null);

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

    /// <summary>Gets the readied action held by this combatant, if any.</summary>
    public ReadiedAction? ReadiedAction { get; init; }

    /// <summary>Gets option/feature ids already used this turn (once-per-turn mechanics).</summary>
    public IReadOnlyList<string> UsedTurnOptions { get; init; } = Array.Empty<string>();

    /// <summary>Gets additional pact-weapon attacks remaining in the current Attack action.</summary>
    public int ExtraAttacksRemaining { get; init; }

    /// <summary>Gets creature ids attacked by this combatant during the current turn.</summary>
    public IReadOnlyList<Guid> AttackedThisTurn { get; init; } = Array.Empty<Guid>();

    /// <summary>Gets creature id whose hit activated Multiattack Defense against this combatant this turn.</summary>
    public Guid? MultiattackDefenseSourceId { get; init; }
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

    /// <summary>Ready an action or movement for a perceivable trigger.</summary>
    Ready,

    /// <summary>Hide using Dexterity (Stealth) against DC 15.</summary>
    Hide,

    /// <summary>Search the scene for hidden features using a Wisdom skill.</summary>
    Search,

    /// <summary>Study a target or observable effect using an Intelligence skill.</summary>
    Study,

    /// <summary>Use a nearby nonmagical object.</summary>
    Utilize,

    /// <summary>Accept or pass the current pending reaction window.</summary>
    ReactionResponse,

    /// <summary>Activate a structured choice option with active or triggered mechanics.</summary>
    UseOption,

    /// <summary>End current turn and advance initiative.</summary>
    EndTurn,

    /// <summary>Attempt to flee/withdraw from the encounter (Action; ends combat on success).</summary>
    Flee,

    /// <summary>Bonus Action Light-property off-hand attack with a different Light weapon.</summary>
    OffhandAttack,

    /// <summary>Activate an unlocked class or subclass feature.</summary>
    UseFeature,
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
/// <param name="TargetIds">Optional multiple target combatant ids for area/multi-target spells.</param>
/// <param name="Origin">Optional spell area origin or direction cell.</param>
/// <param name="SkillId">Optional skill id for Search/Study actions.</param>
/// <param name="ObjectId">Optional scene object id for Utilize actions.</param>
/// <param name="Trigger">Optional trigger spec for Ready actions.</param>
/// <param name="ReadiedPayload">Optional readied payload for Ready actions.</param>
/// <param name="PendingReactionId">Optional pending reaction window id for ReactionResponse actions.</param>
/// <param name="AcceptReaction">Whether a ReactionResponse accepts the pending reaction.</param>
/// <param name="MetamagicOptions">Optional chosen Metamagic option ids applied to a spell cast.</param>
/// <param name="MetamagicDamageType">Optional Transmuted Spell replacement damage type.</param>
/// <param name="MetamagicTargetId">Optional Heightened Spell target combatant id.</param>
/// <param name="OnHitOptions">Optional triggered option ids (Eldritch Smite, Lifedrinker) used on a hit.</param>
/// <param name="OptionDamageType">Optional damage type choice for an on-hit or option activation.</param>
/// <param name="OptionId">Option id for UseOption actions.</param>
/// <param name="ItemId">Optional item id for UseOption actions (Pact of the Blade weapon bond).</param>
/// <param name="SummonFormId">Optional familiar form id when casting Find Familiar.</param>
/// <param name="FeatureId">Optional class feature id for UseFeature actions or on-hit feature riders.</param>
/// <param name="FeatureOptionId">Optional class feature mode/option id.</param>
/// <param name="FeatureAmount">Optional class feature numeric amount.</param>
/// <param name="FeatureSlotLevels">Optional spell slot levels for feature recovery/conversion.</param>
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
    int? DurationRounds = null,
    IReadOnlyList<Guid>? TargetIds = null,
    GridPosition? Origin = null,
    string? SkillId = null,
    string? ObjectId = null,
    TriggerSpec? Trigger = null,
    ReadiedPayload? ReadiedPayload = null,
    Guid? PendingReactionId = null,
    bool AcceptReaction = false,
    IReadOnlyList<string>? MetamagicOptions = null,
    string? MetamagicDamageType = null,
    Guid? MetamagicTargetId = null,
    IReadOnlyList<string>? OnHitOptions = null,
    string? OptionDamageType = null,
    string? OptionId = null,
    string? ItemId = null,
    string? SummonFormId = null,
    string? FeatureId = null,
    string? FeatureOptionId = null,
    int? FeatureAmount = null,
    IReadOnlyList<int>? FeatureSlotLevels = null);

/// <summary>Combat context supplied explicitly to pure combat rules.</summary>
/// <param name="Content">Loaded game content.</param>
/// <param name="Scene">Optional scene for grid movement/terrain.</param>
/// <param name="Exploration">Optional exploration state snapshot for scene object/search interactions.</param>
/// <param name="GroundLoot">Optional ground-loot snapshot for Utilize interactions.</param>
public sealed record CombatContext(
    GameContent Content,
    SceneDefinition? Scene = null,
    ExplorationState? Exploration = null,
    IReadOnlyList<GroundLoot>? GroundLoot = null);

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

    /// <summary>Gets persisted pending reaction stack; the last entry is the active/top frame.</summary>
    public IReadOnlyList<PendingReaction> PendingReactions { get; init; } = Array.Empty<PendingReaction>();

    /// <summary>Gets persisted hidden combatant states keyed by combatant id.</summary>
    public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenCreatures { get; init; } = new Dictionary<Guid, HiddenCreatureState>();

    /// <summary>Gets combatants that were surprised when combat started.</summary>
    public IReadOnlyList<Guid> SurprisedCombatantIds { get; init; } = Array.Empty<Guid>();

    /// <summary>Gets hidden combatant states as a non-null map.</summary>
    public IReadOnlyDictionary<Guid, HiddenCreatureState> HiddenStates => this.HiddenCreatures ?? new Dictionary<Guid, HiddenCreatureState>();

    /// <summary>Gets the active pending reaction window when the top frame has a current reactor.</summary>
    public PendingReaction? TopPendingReaction
    {
        get
        {
            if (this.PendingReactions.Count == 0)
            {
                return null;
            }

            var top = this.PendingReactions[^1];
            return top.ReactorId is null ? null : top;
        }
    }

    /// <summary>Gets current actor id, or null when ended.</summary>
    public Guid? CurrentActorId
    {
        get
        {
            if (this.Phase == CombatPhase.Ended || this.Phase == CombatPhase.AwaitingReaction || this.CurrentTurnIndex < 0 || this.CurrentTurnIndex >= this.InitiativeOrder.Count)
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

    /// <summary>
    /// Sets a combatant's persisted Hidden state.
    /// </summary>
    /// <param name="state">Combat state.</param>
    /// <param name="creatureId">Combatant id.</param>
    /// <param name="checkTotal">Stealth check total.</param>
    /// <returns>Updated combat state.</returns>
    public static CombatState WithHiddenCreature(this CombatState state, Guid creatureId, int checkTotal)
    {
        ArgumentNullException.ThrowIfNull(state);
        var hidden = new Dictionary<Guid, HiddenCreatureState>(state.HiddenStates)
        {
            [creatureId] = new HiddenCreatureState(creatureId, checkTotal),
        };
        return state with { HiddenCreatures = hidden };
    }

    /// <summary>
    /// Clears a combatant's persisted Hidden state.
    /// </summary>
    /// <param name="state">Combat state.</param>
    /// <param name="creatureId">Combatant id.</param>
    /// <returns>Updated combat state.</returns>
    public static CombatState WithoutHiddenCreature(this CombatState state, Guid creatureId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!state.HiddenStates.ContainsKey(creatureId))
        {
            return state;
        }

        var hidden = new Dictionary<Guid, HiddenCreatureState>(state.HiddenStates);
        hidden.Remove(creatureId);
        return state with { HiddenCreatures = hidden };
    }
}

# 0005: Rules Engine Core Architecture

## Status
Accepted

## Context
The rules engine must implement SRD 5.2.1 mechanics: ability checks, attack rolls, saving throws, damage, conditions, spells, concentration, reactions, action economy, rest, level up. Requirements:
- Pure functions for testability and determinism
- Composable for complex interactions (conditions + spells + features)
- Serializable for network sync and save/load
- Extensible for new content (spells, feats, conditions)
- C# 12+ with pattern matching

## Decision

### Core State Model
```csharp
// Engine.Core.Domain.GameState - immutable record
public sealed record GameState(
    Guid GameId,
    Party Party,
    Scene CurrentScene,
    CombatState? ActiveCombat,
    WorldState WorldState,
    DateTime Timestamp
);

// CombatState - separate, only exists during combat
public sealed record CombatState(
    Guid CombatId,
    IReadOnlyList<InitiativeEntry> InitiativeOrder,
    int CurrentTurnIndex,
    int Round,
    TurnState CurrentTurnState,
    ConcentrationState? Concentration,
    ReactionQueue ReactionQueue
);

public sealed record InitiativeEntry(Guid EntityId, int InitiativeRoll, int TieBreaker);
public sealed record TurnState(bool ActionUsed, bool BonusActionUsed, bool ReactionUsed, int MovementRemaining, bool FreeInteractionUsed);
public sealed record ConcentrationState(Guid SpellId, Guid CasterId, int RemainingRounds, int SaveDC);
public sealed record ReactionQueue(IReadOnlyList<ReactionOption> Options, Guid TriggeringEntityId, ReactionTrigger Trigger);
```

### Entity Identity
- **Guid IDs everywhere** with type-safe wrappers: `EntityRef<T>` where T : IEntity
- `CharacterId`, `MonsterId`, `ItemId` all wrap Guid
- Stable across network, saves, sessions

### Action Model
```csharp
public interface IAction { }

public sealed record AttackAction(Guid AttackerId, Guid TargetId, bool IsSpellAttack, Guid? WeaponId) : IAction;
public sealed record CastSpellAction(Guid CasterId, Guid SpellId, int SlotLevel, Targeting Targeting) : IAction;
public sealed record MoveAction(Guid ActorId, Vector3 Destination) : IAction;
public sealed record UseItemAction(Guid ActorId, Guid ItemId, Targeting? Targeting) : IAction;
public sealed record EndTurnAction(Guid ActorId) : IAction;
public sealed record ReactionAction(Guid ActorId, Guid ReactionId, Targeting Targeting) : IAction;
```

### Core Resolution Functions (Pure)
```csharp
// Attack resolution
AttackResult ResolveAttack(GameState state, AttackAction action);
AttackResult ResolveAttack(CombatState combat, AttackAction action); // combat-aware

// Saving throws
SaveResult ResolveSave(GameState state, Guid targetId, int dc, Ability ability, SaveSource source);

// Damage pipeline (composable)
DamageInstance ApplyResistance(DamageInstance dmg, Entity target);
DamageInstance ApplyImmunity(DamageInstance dmg, Entity target);
DamageInstance ApplyVulnerability(DamageInstance dmg, Entity target);
DamageResult ApplyDamage(GameState state, Guid targetId, DamageInstance damage);

// Conditions
StateChange ApplyCondition(GameState state, Guid targetId, ConditionApplication application);
StateChange RemoveCondition(GameState state, Guid targetId, Condition condition);

// Advantage/Disadvantage (centralized)
AdvantageState CalculateAdvantage(GameState state, Guid attackerId, Guid targetId, ActionType actionType);

// Concentration
bool CheckConcentration(CombatState combat, Guid casterId, int damageTaken);
CombatState BreakConcentration(CombatState combat, Guid casterId);

// Reactions
ReactionOption[] GatherReactions(CombatState combat, ReactionTrigger trigger);
CombatState ResolveReaction(CombatState combat, ReactionAction action);

// Rest
GameState ShortRest(GameState state, Party party);
GameState LongRest(GameState state, Party party);

// Level up
Character LevelUp(Character character, LevelUpChoices choices);

// Spellcasting
SpellcastingState PrepareSpells(SpellcastingState casting, Guid[] spellIds);
SpellcastingState CastSpell(SpellcastingState casting, Guid spellId, int slotLevel);
SpellcastingState RecoverSlots(SpellcastingState casting, RecoveryType type);
```

### Condition System (Data-Driven)
```csharp
public sealed record ConditionDefinition(
    Condition Condition,
    AdvantageModifiers AttackRollModifiers,
    AdvantageModifiers SaveModifiers,
    AdvantageModifiers AbilityCheckModifiers,
    int SpeedModifier,
    bool PreventsActions,
    bool PreventsMovement,
    bool PreventsReactions,
    // ... other mechanical effects
);
```

### Spell Effects (Hierarchy)
```csharp
public abstract record SpellEffect;
public sealed record DamageEffect(DiceExpression Dice, DamageType Type, SaveInfo? Save) : SpellEffect;
public sealed record HealingEffect(DiceExpression Dice, bool TempHP) : SpellEffect;
public sealed record ConditionEffect(Condition Condition, int Duration, SaveInfo? Save) : SpellEffect;
public sealed record TeleportEffect(Range Range) : SpellEffect;
public sealed record SummonEffect(Guid MonsterId, int Duration, bool Concentration) : SpellEffect;
public sealed record AreaEffect(SpellEffect Inner, AreaShape Shape, int Radius) : SpellEffect;
```

### Damage Pipeline
```
RawDamageInstance
  -> ApplyResistance(target) -> DamageInstance
  -> ApplyImmunity(target) -> DamageInstance
  -> ApplyVulnerability(target) -> DamageInstance
  -> ApplyToHP(target) -> (actualDamage, tempHpConsumed, newHP)
  -> CheckDeath(target, newHP) -> DeathState?
```

## Consequences

### Positive
- **Highly testable**: Every rule is a pure function; no mocking needed
- **Deterministic**: Same input = same output; critical for network sync/replay
- **Composable**: Conditions, spells, features chain via function composition
- **Extensible**: New spells/conditions/feats = new data + minimal code
- **Serializable**: All types are records; MessagePack works out of the box
- **Parallelizable**: Independent rules can run in parallel

### Negative
- **Learning curve**: Functional style vs imperative OOP
- **Verbosity**: More types than mutation-based approach
- **Copy overhead**: Immutable records allocate (mitigated: struct records for hot paths)

### Neutral
- Engine.Core has zero dependencies
- `Random` passed explicitly for deterministic rolls
- Can layer event sourcing later if needed
# 0003: Pure Functional Rules Engine with Pattern Matching

## Status
Accepted

## Context
D&D 5e rules are complex: advantage/disadvantage, saving throws, spell effects, conditions, concentration, action economy, reactions, etc.

We need:
- High testability (unit test every rule in isolation)
- Composability (conditions modify rolls, spells chain effects)
- Determinism (same input → same output for replay/sync)
- Extensibility (new spells, feats, conditions without modifying core)

Alternatives considered:
1. **Traditional OOP** - `character.Attack(target)`, methods on domain objects
2. **Event Sourcing** - Every action is an event; state rebuilt from log
3. **Pure Functions + Pattern Matching (chosen)** - `(state, action) -> newState`

## Decision
**Rules implemented as pure functions on immutable data**, using C# pattern matching (switch expressions, positional patterns) for condition/effect dispatch.

Core signatures:
```csharp
// Core resolution functions
AttackResult ResolveAttack(GameState state, AttackAction action);
SaveResult ResolveSave(GameState state, SaveAction action);
DamageResult ApplyDamage(GameState state, DamageInstance damage);
StateChange ApplyCondition(GameState state, ConditionApplication app);
bool CheckConcentration(GameState state, ConcentrationCheck check);

// Advantage/Disadvantage unified
AdvantageState CalculateAdvantage(GameState state, Entity attacker, Entity target, ActionType type);

// Spell effects as data
EffectResult ApplySpellEffect(GameState state, SpellEffect effect, Targeting targeting);
```

**Pattern matching used for:**
- Condition → mechanical effect mapping
- Spell effect type dispatch
- Damage type → resistance/immunity/vulnerability
- Action type → action economy cost

## Consequences

### Positive
- **Extremely testable**: Each function is a pure unit test; no mocking needed
- **Composable**: Conditions, spells, feats chain via function composition
- **Deterministic**: Same state + same action = same result (critical for sync/replay)
- **Parallelizable**: Independent rules can run in parallel
- **F#-style in C#**: Pattern matching (C# 8+) makes this ergonomic
- **Event sourcing compatible**: Can layer event log on top later if needed

### Negative
- **Learning curve**: Team must think functionally, not imperatively
- **Verbosity**: More types/records than mutation-based approach
- **Performance**: Immutable allocations (mitigated: struct records, object pooling for hot paths)
- **Not idiomatic C#**: Some developers expect `character.TakeDamage(dmg)`

### Neutral
- Engine.Core has zero dependencies (no I/O, no networking, no time)
- `Random` passed explicitly for determinism
- Can add event sourcing later by wrapping pure functions
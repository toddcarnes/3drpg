# 0002: Hybrid State Model (Domain Objects + ECS-lite)

## Status
Accepted

## Context
The engine needs to represent game state for:
- Rules engine (pure functions on immutable data)
- Spatial/combat positioning (grid, movement, AoE)
- Network synchronization (serialize/delta compress)
- Persistence (SQLite saves)

Alternatives considered:
1. **Pure OOP** - Classes with behavior (`character.Attack(target)`)
2. **Pure ECS** - Entities=IDs, Components=data, Systems=logic (Bevy/Flecs)
3. **Hybrid (chosen)** - Domain objects for rules, ECS-lite for spatial/combat

## Decision
**Two-layer state model:**

**Layer 1: Domain Objects (Rules Layer)**
- Immutable records for Character, Monster, Item, Spell, Effect
- Pure functions: `(state, action) -> newState`
- No spatial awareness; knows nothing about grids or positions
- Serialized for network/save via MessagePack

**Layer 2: ECS-lite (Spatial/Combat Layer)**
- Entities = `Guid` (correlates to domain object ID)
- Components: `Position`, `Velocity`, `Initiative`, `Visibility`, `OccupiesSpace`
- Systems: `MovementSystem`, `InitiativeSystem`, `AreaEffectSystem`, `LineOfSightSystem`
- Only used during active combat/exploration scenes
- Optimized for query patterns (spatial indexes, initiative queue)

**Bridge**: `CombatState` holds both - domain objects for rules, ECS views for spatial.

## Consequences

### Positive
- **Rules stay pure/testable**: No ECS pollution in damage calc, saves, spell effects
- **Network efficient**: Serialize domain objects (infrequent) + ECS components (frequent deltas)
- **3D-ready**: Spatial layer maps directly to Godot 3D transforms/physics
- **Separation of concerns**: Rules team vs rendering team can work independently

### Negative
- **Dual representation**: Must keep domain ↔ ECS in sync during combat
- **Complexity**: Two mental models; bridge code can be subtle
- **Not full ECS**: Doesn't get all ECS benefits (archetypes, parallel systems)

### Neutral
- ECS-lite = custom minimal implementation (no Flecs/Bevy dependency)
- Only ~5 component types; 3-4 systems
- Can migrate to full ECS later if needed
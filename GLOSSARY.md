# Glossary

## Core Concepts

**Engine**: The headless server process that enforces all game rules, manages game state, and communicates with clients via the Protocol.

**Client**: Any UI that connects to the Engine (TUI, Godot 2D, future 3D, Mod Tool).

**Protocol**: The MessagePack/TCP message schema defining all Engine↔Client communication.

**Game State**: The complete canonical state of a game session, held authoritatively by the Engine.

**SRD 5.2.1**: The System Reference Document 5.2.1 - the rules reference for D&D 5th Edition content used by this engine.

## Architecture

**Hybrid State Model**: Two-layer representation - Domain Objects (rules layer, immutable records) + ECS-lite (spatial/combat layer, components + systems).

**Pure Functional Rules Engine**: Rules implemented as pure functions `(State, Action) -> NewState` using C# pattern matching. No side effects, no mutation.

**Content Pipeline**: Dev mode loads JSON directly with hot reload; Release builds compile JSON → MessagePack binary for fast loading.

## Game Mechanics

**Action Economy**: The structure of what a creature can do on its turn: Action, Bonus Action, Reaction, Movement, Free Object Interaction.

**Advantage/Disadvantage**: Roll 2d20, take higher (advantage) or lower (disadvantage). Applies to all d20 rolls.

**Concentration**: Maintaining a spell requires concentration. Broken by damage (Con save), incapacitation, death, or casting another concentration spell.

**Conditions**: Mechanical states affecting creatures (Blinded, Prone, Grappled, etc.) with defined rule effects.

**Spell Slots**: Resources for casting leveled spells. Recovered on long rest. Higher-level slots can cast lower-level spells.

**Party**: The adventuring group in a game session: an ordered **Active Party** of at most six characters plus a **Roster** of every character in the session. The party owns no resources — abilities, gear, currency, and effects live on characters; party-wide effects are evaluated over the active party.

**Active Party**: The ordered subset of at most six party members currently adventuring together. Index 0 is the front of the marching order. Only active members act, rest, and gain XP.

**Roster**: Every character in the party, active or benched. An unbounded reserve; benched characters are frozen in stasis (no healing, recovery, or XP) until swapped into the active party.

**Bench**: To remove a character from the active party into the roster.

**Swap**: To exchange an active character with a roster character, with the incoming character taking the outgoing character's position.

**Owner**: The player who created a character; in solo play the solo player owns every character. Only the owner or the host may change a character's party membership.

**Host**: The player with override authority over party composition.

## Technical

**MessagePack**: Compact binary serialization format (like JSON but smaller/faster). No code generation required.

**Tailscale**: VPN mesh network used for peer-to-peer multiplayer without port forwarding.

**Avalonia**: Cross-platform .NET UI framework used for the Mod Tool.

**Spectre.Console**: .NET library for building rich TUIs (Text User Interfaces).

**Godot**: Open-source game engine used for the 2D (and future 3D) client.
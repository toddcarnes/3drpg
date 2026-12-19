# 0019: Factions, Guilds, and Reputation Architecture

## Status
Accepted

## Context
The Factions, Guilds & Reputation ticket (`#35`) defines factions/guilds (fighter/magic/thief/etc.), towns/cities/regions, reputation scales/tiers/consequences, membership/ranks/training/equipment benefits, and inter-faction politics. It builds on Dialogue/Branching Quests/World State #30 (typed `WorldState`, condition/effect primitives, `WorldEvent`, dialogue/quest hooks), Procedural Content Generation #28 (worldgen, NPC/name templates, settlements), Progression #12, Inventory #11, Skills #25, Save/Load #19, Lobby/Vault #22, and existing follow-up tickets #34 Crime/Witnesses/Justice and #36 Merchants/Economy. Content/schema/tooling is tracked in companion ticket **Faction & Guild Structured Content** (#38).

## Decision

### Architecture and state ownership
- **Pure `FactionRules` in `Engine.Core`** + structured `FactionDefinition` content via `IContentLoader` (guilds, orders, towns/cities/regions, cults, criminal organizations, etc.); no hardcoded faction/guild names or per-faction server branches.
- Persistent canonical state in `WorldState`/`GameState` (#30/#19): per-character reputation values, memberships/ranks/dues/invitations/titles, inter-faction relation/control state, region control tags; effects/conditions via typed primitives/event hooks driven by #8/#10/#11/#12/#25/#28/#34/#36; pure queries for thresholds/titles/benefits/membership/relations; server thin orchestration; additive ADR 0006 protocol; saves/reconnect exact; ModTool schemas/validation/preview.

### Reputation scope, scales, tiers, attitudes
- **Per-character canonical reputation** and membership/rank/dues/titles; deed effect primitives specify scope (`actor` default, `party`/active, `witnesses/nearby`, `settlement/region residents`, etc.) with content-defined propagation amounts; town/city/region reputation and crime heat (#34) share the model; benched characters frozen (ADR 0008).
- **Content-defined scales/tiers**: each faction/town/region defines numeric range/default/start, named tiers/thresholds, titles/ranks/privileges/consequences (vendor access/price modifiers, training/services, quest availability, dialogue choices, guard/authority response, encounters/region state). Effects clamp values; pure queries resolve tier/title/derived consequences.
- **NPC effective attitude** combines personal attitude/relationship (#30) + affiliated faction/town/region reputation tiers (+ crime heat #34) via content-configurable rules; final disposition maps to SRD Friendly/Indifferent/Hostile for dialogue/#25 Influence/attitude checks. Shared helpers answer prices/access/trainers/quests/guards/encounters; no duplicated derived fields.

### Membership, ranks, benefits, obligations
- `FactionDefinition` defines membership model: eligibility prerequisites (class/subclass/species/level/ability/skill/tool/weapon/armor proficiency, reputation tier, quest/flag, invitation/sponsor, initiation trial/ritual/dues/payment), rank ladder with promotion/demotion requirements, privileges/benefits (trainers/training, vendor/equipment access, guild-hall/scene access, services/crafting/rest, quests/contracts, titles, discounts/price modifiers, grants via #12/#9/#11), obligations/dues/penalties, exclusivity/conflict rules, voluntary leaving, expulsion/betrayal triggers.
- Membership/rank/dues/standing persisted per character in `WorldState`; pure `FactionRules` validate join/promote/demote/leave/expel actions; triggers through dialogue choices, quests, typed effects, or dedicated actions. Multiple memberships allowed unless exclusivity/conflict declared; benefits/services execute through #12/#36/#11/#9/#25/#30; leaving/expulsion fires structured effects on reputation/relations/access/quests.

### Inter-group politics and relations
- **Content relation graph**: directed/symmetric edges between factions/towns/regions (Ally, Friendly, Neutral, Unfriendly, Hostile, Rival, Vassal, AtWar, controlling faction, etc.) with relation type, reputation propagation coefficients/filters (e.g. gain with A adjusts Ally B +fraction and Rival C −fraction), mutual-exclusion/conflict rules, thresholds for relation-state changes.
- Reputation-effect application computes base deltas then applies content-defined relation propagations deterministically and boundedly (per-rule single-hop or configured depth with processed-set/batch ordering avoiding loops/double-counting), clamped to each scale; no hardcoded names. Dynamic politics—alliances, wars, faction control of towns/regions, schisms, betrayals—are `WorldEvent`/effect-driven relation/region state changes with consequences queried via #30 (dialogues, guards/crime, vendors/access, quests, encounters, safe passage, region alert/control). Overlapping town/city/region/guild scales coexist linked by relation/ownership rules; relation state persists in `WorldState`/saves; pure validation of relation symmetry/refs/propagation bounds; ModTool relation editor/preview; visibility-filtered protocol events.

### World presence and services
- Faction content defines/references physical presence: halls/temples/headquarters/territory sites (scenes/tags), NPC roles (guildmaster/officer/trainer/quartermaster/vendor/quest-giver/guard), schedules/availability, membership/rank/reputation-gated access, services (training/trainers, equipment/vendor stock, crafting/services, quests/contracts, safe rest/guild services), titles/ranks, obligations.
- Services use #12 progression/training costs/requirements, #36 merchants/economy pricing/stock, #11 inventory, #9 spells, #25 checks, #30 dialogue/quests; conditions gate access/benefits/interactions. Faction control/ownership of settlements/regions is canonical state affecting NPCs, guards/crime laws (#34), vendors (#36), encounters, and region tags; dynamic control changes update tags/conditions. Worldgen (#28) can place/link faction sites/territories and choose role NPC templates from region themes/faction relations; handcrafted locations override; generated/exported content editable in ModTool; schemas validated/cross-referenced; membership/control/hall state saved.

### Deeds, attribution, and knowledge propagation
- Structured `Deed`/`ReputationChange` events carry source/character(s), target faction/town/region, numeric/tier delta, scope, visibility/knowledge mode (`public`, `witnessed`, `secret`, `faction-reported`, `rumor`), attribution/identity (known/disguised/unattributed), optional conditions. Quests, dialogue choices, skill checks, combat/exploration outcomes, crimes (#34), and effects emit them through #30 typed effects/event hooks.
- `FactionRules` applies changes per witnesses/knowledge: witnessed/public deeds update applicable observers/factions/regions; secret/disguised deeds only affect those with knowledge/evidence; rumor/faction-reporting propagation follows content rules/delays (exploration clock); unknown deeds don't alter reputation. Personal/faction consequences combine with NPC personal attitudes (#30). Player notices filtered by visibility (`Your standing with X increased`), hidden deeds/witnesses filtered per #8/#10/#34; deed log/events persist in `WorldState`; content defines which actions/quests/dialogue/crimes carry rep effects; deterministic/moddable.

### Protocol, visibility, authoring
- Additive ADR 0006: typed membership actions where player-initiated (`RequestFactionJoin`/`AcceptFactionInvite`/`LeaveFaction`, etc.) validated by `FactionRules`; reputation deltas via #30 effect primitives/requirements. Events `FactionMembershipChanged`, `FactionRankChanged`, `FactionInviteReceived`, `ReputationChanged` (visibility-filtered notices), `FactionRelationChanged`, `FactionControlChanged`, `GuildServiceUnlocked/Locked`.
- Canonical reputation/membership/relation/control state syncs via signed `FullSnapshot`/`DeltaUpdate`; player-visible faction/guild UI panel shows standings/tiers/titles, memberships/ranks/dues/benefits, known relations, available guild services; hidden/secret knowledge filtered per #8/#10/#30; structured errors (requirements unmet, exclusive conflict, insufficient dues/rank, access denied); no client-side faction/rep calculation.
- Companion **Faction & Guild Structured Content** (#38, blocked by `#35`) tracks schemas/ModTool editors/validators/preview for faction definitions, scales/tiers/titles/benefits, relations/propagation, membership/rank requirements/dues, NPC roles/halls/services, deed/reputation definitions; coordinates with #34/#36/#37/#31/#25/#23/#27/#29.

## Relationships to earlier ADRs
- **ADR 0017 (#28)**: faction/town/region sites/NPC templates/name generators integrate with worldgen; faction control/region tags.
- **ADR 0018 (#30)**: `WorldState`/condition/effect primitives/`WorldEvent`/dialogue/quests are the substrate; #30 defines shared hooks and structure; #35 supplies faction-specific data/rules/queries.
- **ADR 0015 (#19)**: reputation/membership/relations/control state in `GameState` snapshot; migrations/remaps.
- **ADR 0006**: additive typed actions/events/observer-filtered signed state sync.
- **ADR 0008/0013/0012/0011**: character-scoped reputation/membership; derived benefits integrate progression/inventory/economy/skills.

## Consequences

### Positive
- Rich moddable guilds/factions/towns with ranks, services, politics, witnessed deeds, and world consequences, integrated with dialogue/quests/worldgen/merchants/crime.
- Per-character reputation with flexible party/witness scopes avoids rigid single pool; relation propagation creates meaningful trade-offs.

### Negative
- Content/schema/tooling (#38) and dependent systems (#34 crime/#36 merchants) add substantial authoring complexity; relation propagation/rumor/deed attribution rules need careful validation/testing.
- State/events/migrations for factions/relations/control add save/protocol surface.

### Neutral
- Full details and rationale are on the `#35` resolution comment.
- Crime/Witnesses/Justice (#34) and Merchants/Economy (#36) remain separate follow-up decisions.

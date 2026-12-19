# 0020: Crime, Witnesses, and Justice Architecture

## Status
Accepted

## Context
The Crime, Witnesses & Wanted Consequences ticket (`#34`) defines what happens when characters steal, assault, murder, trespass, smuggle contraband, or otherwise break laws: witness perception/memory/reporting, evidence, wanted/bounty/heat records per jurisdiction, arrests/trials/sentences, cooperative party jailbreaks, and consequences tied to #35 factions/guilds/reputation, #30 WorldState/dialogue/quests, #28 worldgen/NPCs, #10 exploration/vision/stealth/clock, #11 inventory/currency, #25 skills, #8 combat/nonlethal/death, #19 saves, and #36 merchants/fences. Content/schema/tooling is tracked in companion ticket **Crime, Justice & Law Structured Content** (#39).

## Decision

### Architecture and persistent state
- **Pure `CrimeRules`/`JusticeRules` in `Engine.Core`** over immutable `GameState`, content via `IContentLoader`, explicit `RngState`, and shared primitives; no I/O, no hardcoded town/guard/crime names or per-crime server branches. Structured content definitions: `CrimeDefinition`, jurisdictions/authorities/legal codes, wanted/bounty scales, guard/patrol/prison templates, evidence/witness/trial rules.
- Persistent canonical state in `WorldState`/`GameState` (#30/#19): witness memories/statements, `CrimeEvent`/`CrimeRecord`s, evidence/planted items, per-character × jurisdiction wanted/heat/bounty/status records, arrests/sentences/outcomes, prison/jail/authority alert/patrol state, item stolen/ownership flags via Inventory (#11). All mutations via #30 typed effects/event hooks driven by #8/#10/#11/#25/#28/#35/#36; pure queries for wanted level/guard response/penalties/report eligibility; server authoritative/deterministic; saves/reconnect exact; additive ADR 0006 protocol; ModTool records.

### Crime definitions and triggers
- `CrimeDefinition` content: category/type (theft/pickpocket, burglary/trespass, assault, murder/killing, vandalism, smuggling/contraband, fraud/impersonation, poaching, disturbing peace, etc.), severity/aggravation/repeat modifiers, victim/owner type, jurisdiction scope, required evidence/witness thresholds, intent/justification conditions (accidental/self-defense/defense of others/lawful authority/consent/mind control where content supports), penalty/bounty bases, reporting priority.
- `CrimeEvent` records are derived from authoritative gameplay event hooks: #8 attacks/damage/death (lethal vs nonlethal, attacker/source/outcome), #11 item ownership change/pickpocket/stolen flags, #10 restricted zones/doors/locks/trespass, #25 skill failures caught (pickpocket), #30 effects. Each records actor/victim/owner, location/jurisdiction, time, crime id/severity, evidence/identifiability, observers/witnesses present. Acts are not globally known until observed/discovered/evidenced.

### Witness perception, memory, reporting, evidence
- Only perceivers become witnesses: #10 vision/LOS/light/darkvision/Stealth/Hidden/Invisible/disguise/range/attention; victim/owner may notice at the time or later via loss/damage; later discoveries/bodies/evidence create separate records. Witness memory stores crime id/outcome/time/location/identity (known id or description/disguise/race/build)/confidence/details from distance/light/obscuration/attention/content; planted/forged items (#11/#30) can implicate others/false accusations.
- Reporting is delayed/local: shouts/alarms to nearby creatures, personal reports to guards/authorities when able/safe, messengers/rumors/criers spreading over time/distance/regions via exploration clock (#10); fear/intimidation/bribery/disguise/identity confusion can suppress/mislead; testimony/evidence can be interrogated/challenged via dialogue/#25 (#30). Guards respond per jurisdiction/authority templates (#28/#35); no global omniscient crime knowledge.

### Wanted status, jurisdictions, decay/forgiveness
- Per-character × jurisdiction/authority wanted records linked to #35 faction control/relations: heat/bounty values, status tiers (content-defined, e.g. Unaware/Suspect/Wanted/Hunted), known descriptions/disguise flags, authority/guard response; guard/social/vendor/dialogue/price consequences (#36/#35/#30) scale with tier; warrants/notices/postings. Separation of active heat/wanted from capped/decaying criminal history/repeat-offender records where content needs.
- **Decay/forgiveness**: heat/bounty decays over time with no new crimes, faster/cleared when leaving jurisdiction/region for sufficient time; serving sentence/community service, paying fines/restitution/bounty, bribes/negotiation, amnesty/pardon/quests, proving innocence/false accusation, or content effects reduce/clear records; witness memories/cold-case confidence fade content-defined. Inter-jurisdiction information sharing/extradition is content-defined via #35 relations/authority agreements; clamps/caps prevent unbounded accumulation; player notices filtered by visibility (#8/#10/#35); records persisted.

### Arrest, trial, sentencing, and party rescue
- Guard confrontation/arrest: authorities initiate #30 dialogue/actions (or combat if hostile); choices via #25: surrender, pay fine/bounty, negotiate/bribe/intimidate/deceive, flee/resist/fight; nonlethal/subdual/takedown and surrender (#8) create prisoner state in the appropriate jail/prison scene/container with held/confiscated inventory rules, sentence/status, guard/prisoner state; accused can be detained pending trial/investigation.
- Trial/justice: content-driven simplified resolution (fine/bounty/community service/jail time) or structured trial dialogue/scene with charges/evidence/witnesses/#25 checks/verdict/sentence (fine/restitution, jail time served via exploration clock/rest/time-skip, community service, exile, etc.; content-defined, no hardcoded guilty verdicts); sentences/wanted records update on completion/appeal/pardon.
- Party jail gameplay: arrested character remains owned/frozen in prison; player can watch/spectate or swap to a roster character outside combat per #8/#21/#22 where valid. Other party members may free them via paying fine/bail/bounty, bribe/negotiate/appeal/prove innocence, legal/rogue help, sneak into jail/lockpicking/disable guards (#10/#11/#25), force/stealth/keys/teleport/spells (#9/#8), or wait out sentence; jailbreak/assisting triggers new crime/witness/heat/faction consequences (#2/#3/#4/#35); NPC guards/prisoners/schedules via #28; deterministic/server-authoritative; console/dev test helpers.

### Theft, property, contraband, violence classification
- **Systemic ownership/theft**: item instances/containers/scenes track ownership/consent/owners; unauthorized taking/use/violation of restricted zones creates crime events/stolen flags (#2/#11) without global alert; pickpocket via #25 Sleight of Hand vs victim Passive Perception/Perception (modifiers/light/distraction/stealth), success transfers item, failure/caught creates crime/witness confrontation; locked containers/traps/doors via #10/#11/#25; NPC/vendor stock targets (#28/#36); containers/bodies/unconscious victims; planting/dropping evidence/items; contraband/legality per jurisdiction/laws; vandalism/object damage via #8/#10; stolen/contraband goods fences/black markets (#36). PvP theft between players follows #11 consent/ownership and campaign PvP/crime setting (disabled/consent/crime-enabled; no forced PvP theft by default). Stolen flags/state persisted/events synced.
- **Nonlethal/intent-aware violence**: #8/SRD melee knockout/nonlethal outcomes (Unconscious/Stable instead of dead) tracked with attacker/weapon/spell/victim status/death/heal/revive evidence; crime classifications (assault/attempted murder/murder/vandalism etc.) apply content conditions/intent/justification factors (self-defense/defense of others/lawful authority/consent/accident/control); witness testimony reflects observed facts/outcome not omniscient intent; trials weigh evidence; authorities may prefer subdual/capture; death/revival (#9) doesn't erase evidence/crime records automatically.

### Guards, authorities, response, spread
- Jurisdiction/authority content links to #35 factions/control + guard/patrol NPC templates/ranks/schedules (#28), posts/barracks/jails, alert states/routes, response protocols (investigate report, confront/arrest, subdue, chase, backup escalation, jailbreak response). Guards act on what they know (observed crimes, witness reports, wanted records/descriptions/postings, alarms) and escalate locally; no instant global teleporting authorities; reports/messengers/rumors/criers spread over time/distance via clock (#10) and #35 relations/agreements.
- Response integrates dialogue/#25 checks (bribe/negotiate/deceive/intimidate/surrender), #8 nonlethal capture, #30 quests/dialogue, #35 reputation/politics, #11 equipment, #28 NPC schedules; guards may be corrupt/compromised/varied by content; players/NPCs can report crimes/provide evidence; impersonation/forgery via #11/#25/#30; alert levels decay via Q4.

### Protocol, visibility, settings, authoring
- Additive ADR 0006: actions reuse existing dialogue/combat/exploration/inventory/skill actions; typed actions where needed (`Surrender`, `PayFine/Bounty`, `RespondToArrest`, `AttemptJailEscape`, `PlantEvidence`, `AttemptPickpocket`, `ReportCrime`, etc.) validated by `CrimeRules`/`JusticeRules`.
- Events/state: `CrimeReported`/`CrimeRecorded` (only to knowers/witnesses/authorized observers), `EvidenceFound`, `WantedStatusChanged`/`BountyChanged`, `GuardAlertChanged`, `Arrested`/`Released`, `TrialStarted`/`Verdict`/`SentenceChanged`, `Imprisoned`/`Escaped`, `CrimeDecayed/Forgiven`; notices filtered by visibility (#8/#10/#30/#35); canonical state (witness memories/records, wanted/bounty/heat, sentences/jail/prisoner location, alerts, stolen/evidence flags) syncs via signed `FullSnapshot`/`DeltaUpdate`; UI panels/notices/postings/trial/evidence/crime log; structured errors (`not enough currency`, `no authority`, `cannot escape`, `action illegal`); no client-side crime calculation.
- Configurable campaign/session/world/mod settings (default strict systemic): full systemic vs simplified fines/bounty vs crime disabled; decay/forgiveness rates; witness/evidence strictness; execution/death penalties; PvP theft defaults; authority difficulty/patrol density; dev/console triggers.
- Companion **Crime, Justice & Law Structured Content** (#39, blocked by `#34`) tracks content schemas/ModTool editors/validators/preview for crime/jurisdiction/authority/laws/wanted scales/penalties/trials/guards/prisons; coordinates #38 factions, #37 dialogue/quest/world state, #31 templates/#28 scenes, #27 inventory, #36 economy, #25 skills, #8 combat, #12 rewards.

## Relationships to earlier ADRs
- **ADR 0019 (#35)**: faction/authority control, reputation scales/attitudes, guild/region relations, deed/reputation events and scopes.
- **ADR 0018 (#30)**: `WorldState`, condition/effect primitives, dialogue/quests, witness/testimony, world events, notifications.
- **ADR 0017 (#28)**: worldgen settlements/NPC templates/schedules, guards/prisons/towns.
- **ADR 0015 (#19)**: witness records/wanted/sentences/jail/stolen flags in snapshots/migrations.
- **ADR 0010/0012 (#9/#11)**: item ownership/stolen flags/containers/currency; spells/revival.
- **ADR 0009/0011/0014 (#8/#10/#25)**: combat/nonlethal/death, vision/stealth/clock/locks/traps, checks/Influence.

## Consequences

### Positive
- Systemic, moddable crime/witness/justice with stealth/disguise/evidence/bribes/trials/jailbreaks and fair decay/forgiveness; integrates with factions/reputation/economy/worldgen/dialogue/quests.
- Cooperative party jailbreak gameplay and nonlethal/legal nuance possible without hardcoding.

### Negative
- Large content/tooling surface (#39) and dependent systems (#36 fences/black market); witness memory/rumor/evidence and trial/decay rules require careful validation/balancing/tests.
- Additional persistent state/events/migrations/protocol/UI complexity.

### Neutral
- Full details and rationale are on the `#34` resolution comment.
- Exact trials/penalties/jurisdictions are content-defined; simplified/disabled modes supported.

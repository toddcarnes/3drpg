# Architecture Decision Records (ADRs)

This directory contains the Architecture Decision Records for 3DRPG. Use [template.md](template.md) when adding a new ADR.

| ADR | Title |
|-----|-------|
| [0001](0001-engine-as-server-architecture.md) | Engine as Headless Server with Client Connections |
| [0002](0002-hybrid-state-model.md) | Hybrid State Model (Domain Objects + ECS-lite) |
| [0003](0003-pure-functional-rules-engine.md) | Pure Functional Rules Engine with Pattern Matching |
| [0004](0004-messagepack-tcp-protocol.md) | MessagePack over TCP for Network Protocol |
| [0005](0005-rules-engine-core-architecture.md) | Rules Engine Core Architecture |
| [0006](0006-network-protocol-schema.md) | Network Protocol Schema (MessagePack/TCP) |
| [0007](0007-engine-server-lifecycle.md) | Engine.Server Lifecycle & Game Loop |
| [0008](0008-party-composition-model.md) | Party Composition Model |
| [0009](0009-combat-engine-architecture.md) | Combat Engine Architecture |
| [0010](0010-spell-system-architecture.md) | Spell System Architecture |
| [0011](0011-exploration-system-architecture.md) | Exploration System Architecture |
| [0012](0012-inventory-equipment-architecture.md) | Inventory and Equipment Architecture |
| [0013](0013-progression-system-architecture.md) | Progression System Architecture |
| [0014](0014-skills-ability-checks-architecture.md) | Skills and Ability Checks Architecture |
| [0015](0015-save-load-system-architecture.md) | Save/Load System Architecture |
| [0016](0016-lobby-friends-vault-architecture.md) | Lobby, Friends, Chat, and Character Vault Architecture |
| [0017](0017-procedural-content-generation-architecture.md) | Procedural Content Generation Architecture |
| [0018](0018-dialogue-branching-quests-world-state-architecture.md) | Dialogue, Branching Quests, and World State Architecture |
| [0019](0019-factions-guilds-reputation-architecture.md) | Factions, Guilds, and Reputation Architecture |
| [0020](0020-crime-witnesses-justice-architecture.md) | Crime, Witnesses, and Justice Architecture |
| [0021](0021-merchants-shops-economy-architecture.md) | Merchants, Shops, and Economy Architecture |
| [0022](0022-developer-console-admin-commands-architecture.md) | In-Game Developer Console and Admin Commands Architecture |
| [0023](0023-mod-playtest-live-world-editing-architecture.md) | Mod Playtest and Live World Editing Architecture |
| [0024](0024-campaigns-content-layering-and-save-lifecycle.md) | Campaigns, Content Layering & Save/Lobby Lifecycle |
| [0025](0025-procedural-world-runtime-state-lazy-realization-and-export.md) | Procedural World Runtime State, Lazy Realization & Export |
| [0026](0026-streamlined-solo-entry-and-guided-character-creation.md) | Streamlined Solo Entry and Guided Character Creation |
| [0027](0027-inventory-equipment-merchant-experience.md) | Inventory, Equipment, and Merchant Experience |
| [0028](0028-help-settings-onboarding-accessibility.md) | Help, Pause/Settings, Onboarding, and Accessibility |
| [0029](0029-combat-action-wiring-feedback-parity.md) | Combat Action Wiring and Feedback Parity |
| [0030](0030-rest-defeat-recovery-flow.md) | Rest, Defeat & Recovery Flow |
| [0031](0031-quest-guidance-overland-travel-clarity.md) | Quest Guidance & Overland Travel Clarity |
| [0032](0032-multiplayer-communication-presence.md) | Multiplayer Communication & Presence |
| [0033](0033-combat-actions-reactions-opportunity-attacks.md) | Combat Actions, Reactions, Opportunity Attacks & Area Targeting |
| [0034](0034-watchtower-tutorial-campaign-and-starting-quests.md) | Watchtower Frontier Tutorial Campaign & Starting Quests |
| [0035](0035-tui-overland-scene-presentation-polish-inspection.md) | TUI Overland & Scene Presentation Polish + Inspection Overlays |
| [0036](0036-engine-api-reference-and-xml-docs.md) | Engine API Reference and Public XML Documentation |
| [0037](0037-online-services-saves-achievements-telemetry-scope.md) | Online Services, Achievements & Telemetry Scope |
| [0038](0038-localization-and-srd-content-completeness-scope.md) | Localization & SRD Content Completeness Scope |
| [0039](0039-product-versioning-and-component-release-streams.md) | Product Versioning & Component Release Streams |
| [0040](0040-post-1.0-compatibility-and-breaking-change-policy.md) | Post-1.0 Compatibility & Breaking Change Policy |
| [0041](0041-character-mechanics-audit-and-effect-token-validation.md) | Character Mechanics Audit, Effect-Token Validation & Deferred Abilities |
| [0042](0042-ambient-npc-variety-and-schedules.md) | Ambient NPC Variety, Schedules & Wandering Scope |
| [0043](0043-language-gameplay-and-language-mode-chat.md) | Language Gameplay & In-Character Chat Language Mode |
| [0044](0044-radiant-delivery-cargo-obtainability-and-proximity.md) | Radiant Delivery Cargo, Obtainability & Proximity |
| [0045](0045-playtest-batch-tools-merchants-content-and-guidance.md) | Playtest Batch Tools, Merchant Context, Compiled-Only Content, and Guidance Contracts |
| [0046](0046-local-server-auto-start-discovery.md) | Local Server Auto-Start Discovery |
| [0047](0047-leave-without-saving-and-discard-on-exit.md) | Leave Without Saving and Discard-on-Exit |
| [0048](0048-procedural-world-preview-starting-sites-and-layout-variety.md) | Procedural World Preview, Starting-Site Selection, and Settlement Layout Variety |
| [0049](0049-playtest-batch-quests-dialogue-world-scale-and-inspector.md) | Playtest Batch: Inspector Variants, Quest Locality/Abandonment, Dialogue Knowledge & World Scale/Sparsity |
| [0050](0050-playtest-consumables-sustenance-and-door-closure.md) | Playtest Consumable Sustenance and Door Closure Contracts |
| [0051](0051-vault-sync-ordering-provenance-and-orphan-cleanup.md) | Character Vault Sync Ordering, Branch Provenance, and Orphan Cleanup |
| [0052](0052-vault-originals-copies-safe-deletion-and-recovery.md) | Vault Originals, Explicit Copies, Safe Deletion/Unlink, and Recovery |
| [0053](0053-vault-legacy-role-backfill.md) | Vault Legacy Role Backfill and Explicit Original Marker |

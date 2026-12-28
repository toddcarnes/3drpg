# 0051: Character Vault Sync Ordering, Branch Provenance, and Orphan Cleanup

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issues:** Playtest reports #200 and #201 (part of #16); updates [0016](0016-lobby-friends-vault-architecture.md) and [0045](0045-playtest-batch-tools-merchants-content-and-guidance.md)

## Context

Solo playtests using the Character Vault produced multiple same-name vault rows with confusing per-branch version numbers. Two causes were identified:

1. Autosaves were persisted before vault sync, then `AutosaveFinished` fast-forwarded the vault and updated only the in-memory session link. The saved snapshot retained the old `VaultBaseVersion`; loading it looked like divergence and created a new vault branch. Repeated load/autosave cycles accumulated branches.
2. Vault branch rows had no campaign/save provenance, and deleting a campaign save never cleaned vault rows created from it. The TUI showed only Name/Class/Species/Level/Version, hiding update time, campaign origin, and branch status; a branch with a higher per-branch version could look newer than the actual most recently updated copy.

## Decision

### 1. Vault sync before autosave persistence

- `AutosaveCoordinator` supports an internal `PrepareAutoSaveAsync` hook that runs before `SaveSlotAsync`. `GameServerRuntime` wires it so linked vault characters are synced (fast-forward or intentional branch) **before** the autosave snapshot is written, and the prepared snapshot carries the resulting `VaultCharacterId`/`VaultBaseVersion`.
- Vault sync signature caching now stores the resulting vault id and base version, so stale pending snapshots with matching content are patched to the latest linkage instead of re-syncing/branching. Pending snapshots whose character content is older than live session state (for example pre-combat checkpoints) are not synced back, avoiding spurious branches from stale content.
- Saves record `LinkedVaultCharacterIds` in SQLite metadata (`linked_vault_character_ids_json`, derived from state and backfilled from the latest snapshot when listing legacy saves). `SaveMetadata` exposes the optional list in Core API.

### 2. Vault provenance and orphan cleanup

- The vault schema adds `provenance_json` on `vault_characters` (migrated via `ALTER TABLE` for existing profile DBs). `VaultCharacterProvenance` stores campaign id/name, world name, source save id/name, origin vault id for branches, and `IsBranch`.
- Fast-forward sync records/updates provenance; divergence branch creation marks `IsBranch=true` and stores the parent vault id and current session provenance. Standalone/original rows are never marked as branches.
- `CharacterVault.DeleteOrphanedBranchesAsync(existingSaveIds, linkedVaultIds)` deletes only provenance-backed branch rows whose source save no longer exists and whose vault id is not referenced by any remaining save. Save deletion and orphaned-save cleanup invoke it after deleting save files. Original/standalone vault characters and rows with unknown legacy provenance are preserved.
- `ListVaultCharacters` responses append campaign/world/save provenance plus `OriginVaultCharacterId`, `IsBranch`, `IsOrphaned`, and `IsLinked`; campaign names resolve through the Pack Registry and linked save metadata. Result sorting remains most recently updated first, and `CurrentVersion` is explicitly per vault copy/branch.
- TUI Vault renders `Campaign / World`, `Updated` local timestamp, and `Status` (`Linked`, `Branch`, `Orphaned`, `Vault`) alongside existing columns, explains per-copy version semantics, uses richer selection labels, and offers **Delete Orphaned Branches** when orphaned branch rows exist.

### 3. Protocol revision

`VaultCharacterSummaryMessage` appends keys 9-17 for the provenance/status fields; `ProtocolVersion.Revision` bumps from 5 to 6 with the updated schema fingerprint and protocol-guide/ADR/GLOSSARY updates.

## Alternatives Considered

- **Sync after autosave and rewrite the save on completion:** rejected; introduces a race and still leaves a window where the saved snapshot's base version is stale.
- **Never branch on load:** rejected; deliberate divergence from older manual saves or other campaigns must not silently overwrite vault progress.
- **Delete every vault row not referenced by a save:** rejected; standalone Vault characters and originals used in deleted worlds must remain available for reuse.
- **Store campaign labels on saves only:** rejected for orphaned branches; branch provenance must survive save deletion long enough to explain/clean the copy.

## Consequences

- **Positive:** autosave/load cycles no longer spawn duplicate vault branches; Vault rows clearly show campaign/world, recency, and branch/orphan status; deleting a save cleans exclusively owned orphan branches while preserving shared/original characters; protocol clients can render the same distinctions.
- **Trade-offs / Risks:** Pre-revision-6 clients cannot decode the new summary keys (pre-release protocol bump requires rebuilding client/server together); legacy branch rows created before provenance existed cannot be auto-classified and remain manually deletable as unlinked rows; stale pending snapshots keep their original linkage and may intentionally branch if later restored as an older save.
- **Tests / Verification:** Server tests cover autosave pre-save link persistence and reload without branching, save deletion orphan cleanup, provenance persistence, and ListVault campaign/status flags; vault tests cover provenance/orphan cleanup; TUI tests cover campaign/status/recency formatting; protocol revision/fingerprint docs and API reference are regenerated and verified.

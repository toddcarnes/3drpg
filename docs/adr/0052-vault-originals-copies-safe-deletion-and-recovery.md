# 0052: Vault Originals, Explicit Copies, Safe Deletion/Unlink, and Recovery

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issues:** Playtest reports #202-#205 (part of #16); extends [0016](0016-lobby-friends-vault-architecture.md) and [0051](0051-vault-sync-ordering-provenance-and-orphan-cleanup.md)

## Context

After vault provenance/cleanup (#200/#201), playtest discussion surfaced four needs:
1. Originals were only inferable by not being marked Branch; players wanted an explicit Original marker (#202).
2. Deleting a vault row still used by a campaign left dangling links and repeated sync failures (#203).
3. Players wanting to keep a freshly created level-1 master untouched while trying different campaign playstyles needed an explicit copy/fork flow rather than the first campaign updating the original (#204).
4. Accidental vault deletion could not be undone even though campaign saves retain full character snapshots (#205).

The options also needed plain-language explanations before confirmation so players understand whether progress updates the original or a copy.

## Decision

### 1. Roles and labels (#202)

- Vault provenance distinguishes **Original** (not branch/copy), **Copy** (explicitly created via `CopyVaultCharacterRequest` / fresh-copy staging), and **Branch** (automatic divergence snapshot). Rows expose `IsOriginal`, `IsCopy`, `IsBranch`, `IsOrphaned`, `IsLinked`, and `LinkedSaveNames`.
- TUI status shows `Original`, `Original (Linked)`, `Copy`, `Branch`, or `Orphaned`; campaign/world, last updated, and linked-save information remain visible; header legend explains each role and per-row version semantics.

### 2. Explicit copy workflow (#204)

- `CopyVaultCharacterRequest { PlayerId, VaultCharacterId }` creates a new v1 vault row from the source's current version with provenance `IsCopy=true`, `OriginVaultCharacterId=source`; the source row is untouched.
- Vault menu adds **Copy Character**. Solo and lobby staging show an explained choice: **Play as Vault Character** (updates that row) vs **Start from a Fresh Copy** (creates/links a Copy; source stays untouched) vs Cancel, with plain-language detail/confirmation text before the request.
- Session creation records campaign/save provenance for linked rows and logs a `Vault link:` notice confirming whether the campaign is linked to an Original, Copy, or Branch.
- Provenance-backed copies are cleaned up when their source campaign save is deleted and no remaining save references them (same rule as divergence branches).

### 3. Safe deletion/unlink (#203)

- `DeleteVaultCharacterRequest` appends `Unlink` (key 2); `VaultCharacterDeletedEvent` appends `UnlinkedCampaignCopies` (key 3).
- If active sessions or existing saves reference the vault row and `Unlink=false`, the server returns `LobbyErrorEvent { Code="vault_character_in_use" }` naming linked campaign/save context with a plain-language consequence explanation.
- With `Unlink=true`, active session characters have `VaultCharacterId`/`VaultBaseVersion` cleared and are marked dirty/autosaved; non-active save snapshots are rewritten with detached links and metadata is updated (`SaveManager.DetachVaultCharacterAsync`); then the vault row/versions are deleted.
- TUI deletion shows a consequences panel plus explicit `Delete and Unlink`/`Delete Permanently` vs `Cancel` choices; linked saves and non-sync consequences are stated plainly.
- Vault sync encountering `NotFound` now auto-detaches the campaign character as standalone with a one-time log instead of failing at every checkpoint.

### 4. Explicit recovery (#205)

- Recovery DTOs: `ListRecoverableVaultCharactersRequest/Response`, `RecoverableVaultCharacterMessage`, `RecoverVaultCharacterRequest`, `VaultCharacterRecoveredEvent`.
- Candidates list owned campaign characters from active sessions and host-owned saves whose Vault row is missing or link is unset. Recovery creates a new Vault Original v1 from the chosen campaign snapshot (preserving level/stats/inventory/etc.), re-links the active session or updates the chosen save snapshot/metadata, and returns the restored summary. Previous deleted version history cannot be recovered and the confirmation text states that.
- TUI Vault menu adds **Restore from Campaign Save** with candidate selection and explicit confirmation explaining the snapshot source, new Original v1, re-link, and unrecoverable old versions.

### 5. Protocol

Appends summary fields 18-20, delete `Unlink`, event `UnlinkedCampaignCopies`, and the copy/recovery DTOs; `ProtocolVersion.Revision` bumps 6 -> 7 with updated fingerprint and protocol-guide/ADR/GLOSSARY/API docs.

## Alternatives Considered

- **Implicitly branch on every campaign start:** rejected; players who want linked progress on their main vault character expect staging to update it.
- **Silently recreate vault rows when a link is missing:** rejected; intentional deletion should not resurrect rows on every sync. Recovery is explicit and confirmed.
- **Keep only version-history recovery:** rejected as a UI burden; players wanted a simple untouched-master/template workflow and explicit copy/delete/restore choices.
- **Rewrite all save files eagerly during unlink:** active saves are updated via live session dirty state/autosave; non-active saves are rewritten atomically with a new snapshot generation plus metadata update; old checkpoint generations remain as history and auto-detach if restored with a deleted link.

## Consequences

- **Positive:** originals are clearly labeled; players can preserve an untouched master and experiment with independent copies; deleting in-use vault rows cannot silently strand campaigns; accidental deletion can be recovered from campaign saves; all choices explain consequences in plain language before confirmation.
- **Trade-offs / Risks:** protocol revision 7 requires client/server rebuild; recovery restores only the chosen current snapshot as v1 (no old deleted vault versions); legacy rows without provenance may still appear unlinked and require manual deletion; unlink updates save files and may create an extra snapshot generation.
- **Tests / Verification:** Vault/server tests cover original/copy labels, copy preserving source, explicit-copy campaign sync and orphan cleanup, delete block + unlink detachment, dangling-link auto-detach, and save recovery/re-link; TUI tests cover role labels, staging/copy/delete/recovery explanatory text; protocol round-trip/fingerprint/docs/API checks updated.

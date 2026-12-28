# 0053: Vault Legacy Role Backfill and Explicit Original Marker

- **Status:** Accepted
- **Date:** 2026-12-27
- **Context / Issues:** Playtest report #206 (follow-up to #202/#204); extends [0052](0052-vault-originals-copies-safe-deletion-and-recovery.md)

## Context

Rows created before provenance existed stored `provenance_json = '{}'`. Because role labels derived `IsOriginal = !IsBranch && !IsCopy`, every legacy row (including old divergence branches and orphaned duplicates) appeared as Original. New originals also lacked a positive stored Original marker.

## Decision

- `VaultCharacterProvenance` adds explicit `IsOriginal`. `CreateAsync` defaults null provenance to `IsOriginal=true`; recovered rows set it; copies and branches set `IsBranch`/`IsCopy` and `IsOriginal=false`. `MergeProvenance` preserves positive original status only for non-branch/non-copy rows.
- `ListVaultCharacters` exposes `IsOriginal` only when positively recorded. Legacy rows with no explicit role are labeled `Legacy` / `Legacy (Linked)` in the TUI.
- On listing, `CharacterVault.BackfillLegacyRolesAsync` conservatively promotes the earliest-created roleless row per `(owner, name, class, species)` to stored `IsOriginal=true` when that identity group has no explicit Original; remaining legacy duplicates stay Legacy. The operation is idempotent and never deletes rows.
- TUI legend explains `Legacy`; protocol narrative documents roleless legacy flags.

## Consequences

- **Positive:** legacy duplicates are no longer all labelled Original; one conservative Original is selected per identity without deleting history; new originals/copies/branches have explicit roles; third-party clients can derive Legacy from all role flags false.
- **Trade-offs / Risks:** earliest-created legacy row may not be the player's preferred surviving copy; remaining legacy rows require manual deletion; direct vault provenance JSON changes do not alter wire DTOs/fingerprint (protocol stays revision 7).
- **Tests / Verification:** vault tests simulate legacy `{}` rows with distinct creation times and assert one idempotent Original backfill while others remain untyped; TUI tests cover Legacy/Legacy (Linked) labels/legend; API docs regenerated.

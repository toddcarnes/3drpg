# 0039: Product Versioning & Component Release Streams

- **Status:** Accepted *(post-1.0 compatibility and breaking-change guarantees are defined in [ADR 0040](0040-post-1.0-compatibility-and-breaking-change-policy.md))*
- **Date:** 2026-12-26
- **Context / Issue:** Versioning policy decision for [Wayfinder Map: SRD 5.2.1 RPG Engine + Multi-UI + Mod Tool](https://github.com/toddcarnes/3drpg/issues/1)

## Context

This repository is a monorepo containing several related but distinct products: the engine libraries and server (`Engine.Core`, `Engine.Protocol`, `Engine.Server`), the playable TUI client (`UI.TUI`), the future 2D and 3D clients (`#17`, `#51`), the Mod Tool (`Tools.ModTool`, `#18`), and developer tools (`ContentPipeline`, `SRDExtractor`). Currently `Directory.Build.props` carries a single `VersionPrefix` of `0.1.0`, the Release workflow assumes one `v*` tag stream, and the API reference describes the published NuGet packages as pre-release `0.1.x` with no compatibility guarantee.

Versioning must remain coherent as clients and tools ship on different schedules. Major versions should communicate breaking compatibility, not the order in which products are released, and GitHub Releases in one repository need explicit tag conventions.

## Decision

### 1. Engine lockstep release stream

- `Engine.Core`, `Engine.Protocol`, and `Engine.Server` share one **engine SemVer** and one release stream tagged `engine-vX.Y.Z`.
- Every engine release builds and publishes all three artifacts at that version: self-contained `Engine.Server` binaries and both strong-named NuGet packages (`ThreeDRPG.Engine.Core`, `ThreeDRPG.Engine.Protocol`), even when only one component changed. Keeping the trio lockstep avoids compatibility ambiguity because the server embeds Core/Protocol and the wire contract is coupled to Core domain enums.
- Wire compatibility remains separately governed by `ProtocolVersion.Revision`, `ProtocolSchema.Fingerprint`, and the handshake contract; save schema versions remain monotonic integers (`SaveCodec.CurrentSchemaVersion`), and content packs keep independent SemVer plus content hashes. Engine package SemVer does not replace those contracts.

### 2. Independent client and tool release streams

Each user-facing client or tool has its own SemVer and scoped GitHub release tag:

| Product | Tag pattern | Notes |
|---|---|---|
| Engine (`Core` / `Protocol` / `Server`) | `engine-vX.Y.Z` | Lockstep artifacts and NuGet packages |
| `UI.TUI` | `tui-vX.Y.Z` | Independent client fixes/features; declares engine/protocol compatibility |
| `Tools.ModTool` | `modtool-vX.Y.Z` | Own app assets when executable; declares required engine/content compatibility |
| Future 2D client (`#17`) | `client2d-vX.Y.Z` | Starts at its own `1.0.0` when shipped |
| Future 3D client (`#51`) | `client3d-vX.Y.Z` | Starts at its own `1.0.0` when shipped |

- Client/tool releases state their compatible engine release range, protocol revision, and any content/schema requirements in release notes; they do not automatically bump when the engine or another client releases.
- `ContentPipeline` and `SRDExtractor` remain bundled developer tools with engine/tooling releases unless they are later distributed as standalone products, at which point they would receive their own tag prefixes.
- Client roadmap phases are described in prose ("Phase 1: Engine + TUI", "Phase 2: 2D client", "Phase 3: 3D client") rather than via artificial `2.0`/`3.0` version numbers. Major version bumps occur only for breaking compatibility changes under SemVer.

### 3. Version milestones and pre-release status

- The project remains pre-release `0.1.x` until the first real release gate is met.
- The `1.0.0` milestone applies to the engine and TUI together once TUI playtest sign-off (`#16`) and engine/protocol API stability are confirmed. Future clients and Mod Tool begin at their own `1.0.0` when they ship, not at `2.0.0`/`3.0.0`.
- Pre-release (`0.x`) API compatibility is not guaranteed; published packages should align their documented version with this policy. Once a product reaches `1.0.0`, breaking changes within its existing major version are not authorized; see [ADR 0040](0040-post-1.0-compatibility-and-breaking-change-policy.md).

### 4. GitHub release mechanics

- GitHub supports multiple releases per repository via unique tags; each component stream creates its own release with scoped title, notes, and assets.
- There is one release per tag, and GitHub displays a single "Latest" release per repository. Component streams are canonical; an optional umbrella/suite release may summarize a compatibility matrix without replacing component releases.
- Non-engine releases must not trigger engine NuGet publishing. Release workflows must branch on tag prefix (`engine-v*`, `tui-v*`, `modtool-v*`, `client2d-v*`, `client3d-v*`) or use separate workflows.
- The current `.github/workflows/release.yml` single-`v*` stream is a pre-policy placeholder and must be refactored before the first scoped release; this ADR does not itself change workflows or create release tags. `docs/release-notes-template.md`, `README.md`, and the API reference should be updated alongside that refactor.

## Alternatives Considered

- **Single unified product version for all components:** rejected; `1.0` engine+TUI, `2.0` 2D, `3.0` 3D would imply breaking majors based on roadmap order, force unrelated lockstep releases, and confuse NuGet/protocol compatibility.
- **Independent versions for `Engine.Core`, `Engine.Protocol`, and `Engine.Server`:** rejected; the server embeds Core/Protocol and the strict wire contract couples them, so lockstep engine releases are simpler and safer.
- **One repo-wide SemVer but only publish changed products:** rejected; version numbers would still imply a shared compatibility boundary and create ambiguous "latest" expectations.
- **Split into separate repositories per product:** rejected; the monorepo keeps atomic engine/content/tool changes and shared CI/documentation, while scoped tags and release workflow conditions solve release separation.
- **Delay any versioning policy until after 1.0:** rejected; package versions, release workflow changes, and client planning already depend on a clear policy.

## Consequences

- **Positive:** independent release cadences for engine, TUI, Mod Tool, and future clients; coherent engine lockstep artifacts; scoped GitHub releases and tag conventions; clear mapping from versions to compatibility.
- **Trade-offs / Risks:** the Release workflow must be refactored for scoped tags and NuGet guards before first release; multiple streams share one repository "Latest" badge; release notes must consistently state compatibility ranges; lockstep engine releases may republish unchanged package APIs under an aligned version.
- **Tests / Verification:** No code or workflow behavior changes in this ADR. Documentation updates are checked by `scripts/verify-protocol-docs.ps1`; future release-workflow changes require CI verification across Windows, Ubuntu, and macOS.

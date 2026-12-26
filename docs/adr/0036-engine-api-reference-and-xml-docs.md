# 0036: Engine API Reference and Public XML Documentation

- **Status:** Accepted *(updates the documentation split note in [0006](0006-network-protocol-schema.md))*
- **Date:** 2026-12-26
- **Context / Issue:** [Engine API Reference (XML Docs + Generated Reference)](https://github.com/toddcarnes/3drpg/issues/100)

## Context

The public engine libraries already emitted XML documentation files (`GenerateDocumentationFile` is enabled in `Directory.Build.props`), and most public types and members had XML comments, but `CS1591` (missing XML comment for publicly visible type or member) was suppressed in `NoWarn`. A few content-definition records/enums in `Engine.Core/Content/ContentDefinitions.cs` had no comments at all, and no browsable C# API reference was published.

The repository documentation convention is checked-in Markdown (protocol guide, modding guide, ADRs, glossary) with structural verification in CI. Published NuGet packages are `ThreeDRPG.Engine.Core` and `ThreeDRPG.Engine.Protocol`, versioned `0.1.x` pre-release. The wire protocol stays owned by `docs/protocol-guide.md` (#66) and JSON content authoring by `docs/modding-guide.md` (#99); neither should be duplicated by the C# API reference.

## Decision

### 1. Enforce XML documentation on the public API surface

- Remove `CS1591` from `Directory.Build.props` `NoWarn`. With `TreatWarningsAsErrors=true`, missing XML documentation comments on publicly visible types/members now fail the build for every project, including the public surfaces of `Engine.Core`, `Engine.Protocol`, and the hosting/extensibility surface of `Engine.Server`.
- Document every public type/member that lacked XML comments (`Engine.Core/Content/ContentDefinitions.cs` is the only remaining file that needed new comments at the time of #100). New public API must include clear `<summary>` (and where useful `<param>`, `<returns>`, `<remarks>`, `<exception>`) documentation.
- Keep `GenerateDocumentationFile=true` so Release builds emit `Engine.Core.xml`, `Engine.Protocol.xml`, and `Engine.Server.xml` alongside the assemblies.

### 2. Generate a deterministic, checked-in Markdown API reference

- Add `scripts/ApiReferenceGenerator` (a small .NET console helper, no new third-party dependencies) that reflects over the built public API of `Engine.Core`, `Engine.Protocol`, and `Engine.Server` and combines it with the emitted XML documentation.
- Add `scripts/generate-api-reference.ps1` as the cross-platform entry point:
  - `pwsh ./scripts/generate-api-reference.ps1` regenerates the checked-in reference under `docs/api/`.
  - `pwsh ./scripts/generate-api-reference.ps1 -Check` regenerates in memory and compares against the checked-in files, failing on missing, stale, or unexpected documents. CI and the Release verify job run this check.
- Output is a browsable Markdown index (`docs/api/README.md`) plus one page per namespace (`docs/api/Engine.Core.Abstractions.md`, `Engine.Core.Content.md`, `Engine.Core.Domain.md`, `Engine.Core.Rules.md`, `Engine.Core.Save.md`, `Engine.Protocol.md`, `Engine.Server.md`), with type/member sections, signatures, summaries, parameters, returns, exceptions, enum values, and source assembly metadata. Files are LF-normalized and deterministic across platforms; they are generated artifacts and must not be edited by hand.
- The existing `scripts/verify-protocol-docs.ps1` structural checks (tables, fences, links, anchors, trailing whitespace) also cover the generated `docs/api/` Markdown, while `-Check` verifies freshness/content against the XML docs.

### 3. Scope, ownership, and compatibility messaging

- The API reference covers the **C# API only**. Wire messages/framing remain owned by `docs/protocol-guide.md`; content-pack/JSON authoring remains owned by `docs/modding-guide.md`; architecture decisions and shared terminology remain in ADRs and `GLOSSARY.md`.
- State in the API reference index, `README.md`, and `CONTRIBUTING.md` that published NuGet packages are `ThreeDRPG.Engine.Core` and `ThreeDRPG.Engine.Protocol`, and that pre-release API compatibility is not guaranteed until 1.0.
- `Engine.Server` is documented for its public hosting/extensibility surface even though it ships as an application rather than a NuGet package.

## Alternatives Considered

- **Adopt DocFX or another external documentation generator:** rejected for now; it adds a separate toolchain dependency and HTML asset/output churn for only seven namespaces, while the repository already uses checked-in Markdown and a PowerShell/C# metadata-helper pattern (`scripts/ProtocolMetadata`). The small in-repo generator stays MIT-compatible, deterministic, and easy to verify with `-Check`; a future switch to DocFX can still consume the same XML docs.
- **Check in rendered HTML:** rejected; generated HTML is noisy in diffs and less reviewable than Markdown on GitHub. A future publishing workflow can render HTML from the same XML docs without changing this contract.
- **Keep XML doc files only:** rejected; `.xml` doc files are build artifacts and not browsable in the repository.
- **Hand-maintain an API markdown page:** rejected; it drifts from the public API and XML comments. Generation plus a CI stale check keeps it accurate.
- **Document `UI.TUI`/`Tools.ModTool` internals:** rejected; the reference targets library consumers/contributors and Mod Tool integration against the public engine libraries, not application-private UI code.

## Consequences

- **Positive:** missing public XML docs fail fast in every build; consumers and Mod Tool developers get a browsable, searchable-by-browser reference without loading `Engine.Core`; docs remain split cleanly from protocol and content-authoring contracts; CI catches API/doc drift.
- **Trade-offs / Risks:** public API or XML doc edits require running `pwsh ./scripts/generate-api-reference.ps1` and committing `docs/api/` changes; the generator is an in-repo tool that must be kept in sync with C# signature/doc-ID conventions. Pre-release breaking changes are allowed but will produce larger API-reference diffs.
- **Tests / Verification:** Release build is warning-clean with `CS1591` enforced; `pwsh ./scripts/generate-api-reference.ps1 -Check` passes; `pwsh ./scripts/verify-protocol-docs.ps1` passes with the generated Markdown pages included; CI and Release verify run the API-reference check on Windows, Linux, and macOS.

# Contributing

Thank you for contributing to 3DRPG!

## Code Style

- **C# 12+ / .NET 8** — Use modern language features (`LangVersion=latest`, `TargetFramework=net8.0`).
- **Analyzers & StyleCop** — `Microsoft.CodeAnalysis.NetAnalyzers` and `StyleCop.Analyzers` are enabled with `TreatWarningsAsErrors=true` in `Directory.Build.props`. Builds must pass with **0 warnings and 0 errors**.
- **Nullable** — Enabled project-wide (`<Nullable>enable</Nullable>`).
- **Documentation** — Public APIs should have clear XML docs where helpful; keep domain terms aligned with [GLOSSARY.md](GLOSSARY.md).

## Branching & Merging

- `main` — Protected branch; merge only via PR or reviewed true merge.
- `feat/*` — Feature branches.
- `fix/*` — Bug fixes.
- `docs/*` — Documentation updates.
- **Merge strategy**: All merges to `main` must use a **true merge commit (`git merge --no-ff`)** to preserve full branch topology and history. Squash merges and fast-forward merges are prohibited on `main`.

## Commit Messages

Follow conventional commits:

```
type(scope): description

[optional body]

[optional footer]
```

Types: `feat`, `fix`, `docs`, `refactor`, `test`, `chore`, `ci`, `perf`

Example:
```
feat(combat): add opportunity attack reaction

Implements OA reaction per SRD 5.2.1 rules.
Triggers on enemy leaving reach without Disengage.

Closes #8
```

## Pull Requests

1. Create a feature branch from `main`.
2. Write unit, property-based, or integration tests for new functionality.
3. Ensure `dotnet build RPGEngine.slnx -c Release`, `ContentPipeline`, and `dotnet test RPGEngine.slnx -c Release` all pass.
4. If you changed `Engine.Protocol`, server dispatch (`GameServerRuntime.HandleAsync`), or protocol documentation, run `pwsh ./scripts/verify-protocol-docs.ps1` and keep `docs/protocol-guide.md`, ADR 0006, and `GLOSSARY.md` in sync with any `ProtocolRevision`/`SchemaFingerprint` update. The script runs in CI on Linux, Windows, and macOS and catches structural/contract drift automatically; narrative behavior changes (error codes, push routing, defaults, visibility, flows) still require manual review against the protocol guide's Section 22.2 checklist.
5. Ensure `Engine.Core` line coverage stays at or above the 75% CI floor (`./scripts/check-coverage.ps1`).
6. Open a PR with a description linking the relevant issue.
7. Wait for review and green CI across Linux, Windows, and macOS.
8. Merge to `main` using a true merge commit (`git merge --no-ff`).

## Testing

- **Unit & Property Tests**: `Engine.Core.Tests` — pure rules engine tests, SRD scenario fixtures, and FsCheck property-based invariants.
- **Server Tests**: `Engine.Server.Tests` — server lifecycle, SQLite persistence, lobby, character vault, and protocol tests.
- **Integration Tests**: `Engine.Integration.Tests` — end-to-end TCP server + TUI client integration tests.

Run tests with coverage:
```bash
dotnet test RPGEngine.slnx -c Release --collect:"XPlat Code Coverage" --results-directory TestResults
pwsh ./scripts/check-coverage.ps1 -ResultsDirectory TestResults -PackageName Engine.Core -MinLineCoveragePercent 75
```

Verify protocol guide/documentation drift (requires a built `Engine.Protocol`/`Engine.Server` Release output; the helper project builds automatically):
```bash
pwsh ./scripts/verify-protocol-docs.ps1
```

## Architecture Decisions

All significant architectural decisions are recorded as ADRs in `docs/adr/`. See the [ADR Index](docs/adr/README.md).

When making a decision that is:
- Hard to reverse
- Surprising without context
- The result of a real trade-off

Create a new ADR using [docs/adr/template.md](docs/adr/template.md).

## Content Pipeline

When adding new content types:

1. Add a JSON Schema (Draft-07 or Draft 2020-12, matching neighboring schemas) to `Content/Schemas/`.
2. Add C# models and loader support in `Engine.Core`.
3. Add a pure validator in `Engine.Core` and wire it into `ContentPipeline`.
4. Add content files to the appropriate pack directory (`Content/Base/<Type>/`, `Content/Campaigns/<id>/<Type>/`, or `Content/Mods/<id>/<Type>/`) and verify with `dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled` (add `--dev` at the end for validation-only mode).
5. Add unit tests covering valid content and negative validation cases.

See [docs/modding-guide.md](docs/modding-guide.md) for the authoring reference, schema/content-type tables, load-order/override rules, and validation workflow (including the fact that `ContentPipeline` schema-validates Mods but full Mod composition runs through `PackRegistry`/lobby validation).

## License

By contributing, you agree your contributions will be licensed under the MIT License.

# Contributing

Thank you for contributing to 3DRPG!

## Code Style

- **C# 12 / .NET 8** - Use modern language features
- **StyleCop** - Enforced via analyzers (warnings only in early dev)
- **Nullable** - Enabled, treat warnings as errors
- **Documentation** - Public APIs must have XML docs

## Branching

- `main` - Protected, only merge via PR with review
- `feat/*` - Feature branches
- `fix/*` - Bug fixes
- `docs/*` - Documentation updates

## Commit Messages

Follow conventional commits:

```
type(scope): description

[optional body]

[optional footer]
```

Types: `feat`, `fix`, `docs`, `refactor`, `test`, `chore`, `perf`

Example:
```
feat(combat): add opportunity attack reaction

Implements OA reaction per SRD 5.2.1 rules.
Triggers on enemy leaving reach without Disengage.

Closes #8
```

## Pull Requests

1. Create feature branch from `main`
2. Write tests for new functionality
3. Ensure `dotnet build` and `dotnet test` pass
4. Open PR with description linking issue
5. Wait for review and CI
6. Squash merge to `main` (no fast-forward)

## Testing

- **Unit tests**: `Engine.Core.Tests` - pure function tests
- **Integration tests**: `Engine.Server.Tests` - full server scenarios
- **Property tests**: FsCheck for rules engine invariants

Run tests:
```bash
dotnet test
```

## Architecture Decisions

All significant decisions recorded as ADRs in `docs/adr/`. See [ADR Index](docs/adr/README.md).

When making a decision that is:
- Hard to reverse
- Surprising without context
- Result of a real trade-off

Create an ADR using the template in `docs/adr/template.md`.

## Content Pipeline

When adding new content types:

1. Add JSON Schema to `Content/Schemas/`
2. Add content files to `Content/<Type>/`
3. Update ContentPipeline to handle new type
4. Update cross-reference validation

## License

By contributing, you agree your contributions will be licensed under the MIT License.
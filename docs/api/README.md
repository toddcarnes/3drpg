# Engine API Reference

Generated C# API reference for the 3DRPG engine libraries, built from XML documentation comments on the public API surface of `Engine.Core`, `Engine.Protocol`, and `Engine.Server` (including the public hosting/extensibility surface).

> **Generated file - do not edit by hand.** Regenerate with `pwsh ./scripts/generate-api-reference.ps1` after changing public APIs or XML documentation comments. CI runs `pwsh ./scripts/generate-api-reference.ps1 -Check`.

## Packages and Compatibility

- Published NuGet packages are `ThreeDRPG.Engine.Core` and `ThreeDRPG.Engine.Protocol` (strong-named, with XML documentation and symbols).
- The libraries are pre-release (`0.1.x`). Pre-release API compatibility is **not guaranteed**; breaking changes may occur between releases until 1.0.
- `Engine.Server` is documented here for its public hosting/extensibility surface; it is shipped as an application, not a NuGet package.

## Scope

- This reference covers the C# API only. Wire messages and framing remain owned by the [Client/Server Protocol Guide](../protocol-guide.md).
- Content-pack and JSON authoring remain owned by the [Modding & Content Authoring Guide](../modding-guide.md).
- Architecture decision records remain in the [ADR index](../adr/README.md), and shared domain terms are in [GLOSSARY.md](../../GLOSSARY.md).

## Namespaces

- [`Engine.Core.Abstractions`](Engine.Core.Abstractions.md) - 3 types
- [`Engine.Core.Content`](Engine.Core.Content.md) - 298 types
- [`Engine.Core.Domain`](Engine.Core.Domain.md) - 140 types
- [`Engine.Core.Rules`](Engine.Core.Rules.md) - 156 types
- [`Engine.Core.Save`](Engine.Core.Save.md) - 80 types
- [`Engine.Protocol`](Engine.Protocol.md) - 288 types
- [`Engine.Server`](Engine.Server.md) - 43 types

## Regenerating

```powershell
pwsh ./scripts/generate-api-reference.ps1
pwsh ./scripts/generate-api-reference.ps1 -Check
```

The generator reads the XML documentation files emitted by the Release build (`GenerateDocumentationFile` is enabled for all projects, and missing public API XML comments are build errors through `CS1591` + `TreatWarningsAsErrors`).

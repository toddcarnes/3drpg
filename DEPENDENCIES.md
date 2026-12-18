# Dependencies & Licenses

All dependencies are MIT-compatible (MIT, Apache-2.0, or similar permissive licenses).

## Runtime Dependencies

### Engine.Core
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| Newtonsoft.Json | 13.0.4 | MIT | JSON serialization (legacy/compatibility) |
| System.Text.Json | 8.0.5 (pinned) | MIT | JSON serialization (primary) |

### Engine.Protocol
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| MessagePack | 4.1.1 | MIT | Binary serialization for network protocol |

### Engine.Server
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| MessagePack | 4.1.1 | MIT | Binary serialization |
| Microsoft.Data.Sqlite | 8.0.10 | MIT | SQLite database for saves |
| Microsoft.Extensions.Hosting | 8.0.1 | MIT | Generic Host for service lifecycle |
| Microsoft.Extensions.* | 8.0.x | MIT | Configuration, DI, Logging |

### UI.TUI
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| Spectre.Console | 0.57.2 | MIT | Terminal UI framework |

### Tools.ModTool
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| Avalonia | 11.2.3 | MIT | Cross-platform UI framework |
| Avalonia.Desktop | 11.2.3 | MIT | Desktop platform support |
| CommunityToolkit.Mvvm | 8.3.2 | MIT | MVVM toolkit |

### ContentPipeline
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| NJsonSchema | 11.6.2 | MIT | JSON Schema validation (Draft 2020-12) |
| MessagePack | 4.1.1 | MIT | Binary serialization for compiled content |

## Transitive Dependencies (Key)

| Package | License | Notes |
|---------|---------|-------|
| System.Text.Json | 8.0.5 | MIT - Pinned for net8.0 compatibility |
| System.Text.Encodings.Web | 8.0.0 | MIT |
| System.IO.Pipelines | 8.0.0 | MIT |
| Microsoft.Bcl.AsyncInterfaces | 8.0.0 | MIT |
| System.Memory | 4.5.5 | MIT |
| NJsonSchema.Annotations | 11.6.2 | MIT |
| Namotion.Reflection | 3.5.0 | MIT |
| Newtonsoft.Json | 13.0.3 | MIT (via NJsonSchema) |
| SQLitePCLRaw.* | MIT | SQLite native bindings |
| SkiaSharp | MIT | 2D graphics (Avalonia) |
| HarfBuzzSharp | MIT | Text shaping (Avalonia) |

## Development Dependencies

| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| Microsoft.CodeAnalysis.NetAnalyzers | 9.0.0 | MIT | Roslyn analyzers |
| StyleCop.Analyzers | 1.1.118 | MIT | Code style enforcement |
| xUnit | (planned) | Apache-2.0 | Unit testing |
| FsCheck | (planned) | Apache-2.0 | Property-based testing |
| coverlet | (planned) | Apache-2.0 | Code coverage |

## License Compliance

All packages use permissive licenses compatible with MIT:
- **MIT**: Most packages
- **Apache-2.0**: NJsonSchema, xUnit, FsCheck, coverlet

No GPL, AGPL, or copyleft licenses in the dependency tree.

## Verification

To verify licenses locally:

```bash
# Install license checker
dotnet tool install --global NuGetPackageExplorer

# Or use dotnet-licenses (community tool)
dotnet tool install --global dotnet-licenses
dotnet licenses list
```

## Adding New Dependencies

Before adding a new NuGet package:

1. Check license at nuget.org or GitHub repo
2. Ensure it's MIT, Apache-2.0, BSD, or similar permissive
3. Avoid GPL, AGPL, LGPL, or commercial-only licenses
4. Document in this file with version and purpose
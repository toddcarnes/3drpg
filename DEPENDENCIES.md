# Dependencies & Licenses

All dependencies are MIT-compatible (MIT, Apache-2.0, or similar permissive licenses).

## Runtime Dependencies

### Engine.Core
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| MessagePack | 4.1.1 | MIT | Binary serialization for compiled content and state |
| Newtonsoft.Json | 13.0.4 | MIT | JSON serialization for content packs, saves, vault, and procedural export |
| System.Text.Json | 8.0.5 (pinned) | MIT | JSON serialization (primary) |

### Engine.Protocol
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| MessagePack | 4.1.1 | MIT | Binary serialization for network protocol |

### Engine.Server
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| MessagePack | 4.1.1 | MIT | Binary serialization |
| Microsoft.Data.Sqlite | 8.0.10 | MIT | SQLite database for saves and profiles |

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
| NJsonSchema | 11.6.2 | MIT | JSON Schema validation (Draft-07) |
| MessagePack | 4.1.1 | MIT | Binary serialization for compiled content |

### SRDExtractor
| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| PdfPig | 0.1.16 | Apache-2.0 | Spatial PDF text & table extraction for SRD 5.2.1 |
| NJsonSchema | 11.6.2 | MIT | Schema validation of extracted SRD JSON |

## Pinned Shared Transitive Dependencies (`Directory.Build.props`)

| Package | Version | License | Notes |
|---------|---------|---------|-------|
| System.Text.Json | 8.0.5 | MIT | Pinned for `net8.0` compatibility |
| System.Text.Encodings.Web | 8.0.0 | MIT | Pinned for `net8.0` compatibility |
| System.IO.Pipelines | 8.0.0 | MIT | Pinned for `net8.0` compatibility |
| Microsoft.Bcl.AsyncInterfaces | 8.0.0 | MIT | Pinned for `net8.0` compatibility |
| System.Memory | 4.5.5 | MIT | Pinned for `net8.0` compatibility |
| System.Buffers | 4.5.1 | MIT | Pinned for `net8.0` compatibility |
| System.Threading.Tasks.Extensions | 4.5.4 | MIT | Pinned for `net8.0` compatibility |

## Key Transitive Dependencies

| Package | License | Notes |
|---------|---------|-------|
| NJsonSchema.Annotations | MIT | Via NJsonSchema |
| Namotion.Reflection | MIT | Via NJsonSchema |
| SQLitePCLRaw.* | Apache-2.0 | SQLite native bindings |
| SkiaSharp | MIT | 2D graphics (Avalonia) |
| HarfBuzzSharp | MIT | Text shaping (Avalonia) |

## Third-Party Art & Asset Packs

| Asset Pack | Version | License | Attribution & Purpose |
|------------|---------|---------|-----------------------|
| [DawnLike](https://opengameart.org/content/dawnlike-16x16-universal-rogue-like-tileset-v181) | 1.81 | CC-BY 4.0 | 16x16 universal roguelike tileset by **DragonDePlatino**, using the 16-color palette by **DawnBringer**. Kept as an optional TUI pixel-tile renderer (`Assets/Tilesets/DawnLike/`); 2D client sprites planned. Attribution and license notice are preserved in `README.txt`. |
| [0x72 DungeonTileset II](https://0x72.itch.io/dungeontileset-ii) | 1.7 | CC0 1.0 | 16x16 fantasy dungeon tileset by **0x72**. Selected frames used for the optional TUI "0x72 DungeonTileset II 16x16" renderer (`Assets/Tilesets/DungeonTileset2/`); source/license note in `LICENSE.txt`. |
| [Kenney Micro Roguelike](https://kenney.nl/assets/micro-roguelike) | 1.4 | CC0 1.0 | Native 8x8 compact roguelike tileset by **Kenney** (credit optional). Used for the optional TUI "Kenney Micro Roguelike 8x8" renderer (`Assets/Tilesets/KenneyMicro/`); license in `License.txt`. |

## Development & Test Dependencies

| Package | Version | License | Purpose |
|---------|---------|---------|---------|
| Microsoft.CodeAnalysis.NetAnalyzers | 9.0.0 | MIT | Roslyn code analyzers |
| StyleCop.Analyzers | 1.1.118 | Apache-2.0 | Code style enforcement |
| Microsoft.NET.Test.Sdk | 17.12.0 | MIT | .NET test host and runner |
| xunit | 2.9.2 | Apache-2.0 | Unit, server, and integration testing |
| xunit.runner.visualstudio | 2.8.2 | Apache-2.0 | xUnit test adapter |
| FsCheck | 2.16.6 | BSD-3-Clause | Property-based testing for rules invariants |
| FsCheck.Xunit | 2.16.6 | BSD-3-Clause | xUnit integration for FsCheck |
| coverlet.collector | 6.0.2 | MIT | Cross-platform Cobertura code coverage |

## License Compliance

All packages and bundled assets use permissive licenses compatible with MIT distribution:
- **MIT**: Core .NET packages, MessagePack, Spectre.Console, Avalonia, NJsonSchema, Coverlet
- **Apache-2.0**: PdfPig, xUnit, StyleCop.Analyzers, SQLitePCLRaw
- **BSD-3-Clause**: FsCheck
- **CC0 1.0**: 0x72 DungeonTileset II, Kenney Micro Roguelike (public-domain dedication; attribution recorded above)
- **CC-BY 4.0**: DawnLike (attribution required; copyright, license notice, and source are preserved in `Assets/Tilesets/DawnLike/README.txt` and this file; the asset remains CC-BY 4.0, not MIT)

No GPL, AGPL, LGPL, CC-BY-SA, non-commercial, or other copy-restricted licenses are in the dependency or asset tree.

## Verification

To verify licenses locally:

```bash
# Install community license checker
dotnet tool install --global dotnet-licenses
dotnet licenses list
```

## Adding New Dependencies

Before adding a new NuGet package:

1. Check license at nuget.org or the upstream GitHub repo.
2. Ensure it is MIT, Apache-2.0, BSD, or similar permissive license.
3. Avoid GPL, AGPL, LGPL, or commercial-only licenses.
4. Document the package in this file with its version and purpose.

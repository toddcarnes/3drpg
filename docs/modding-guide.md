# Modding & Content Authoring Guide

**Audience:** content authors, campaign designers, and mod creators working with 3DRPG's Content Packs, JSON schemas, `ContentPipeline`, and procedural generator packs.

**Scope:** the implemented Content Pack format (`pack.json` and `.3drpgpack`), load order and override rules, the 37 content-type schemas under `Content/Schemas/`, validation and compilation with `ContentPipeline`, procedural generator-pack authoring, world creation settings, deterministic procedural world export, and the current state of mod-development tooling.

**Out of scope:** the TCP/MessagePack wire protocol is owned by the [Client Protocol Guide](protocol-guide.md); the public C# API is documented in the [Engine API Reference](api/README.md); this guide is not an SRD 5.2.1 rules tutorial.

The Content Pack, schema, and pipeline behavior described here is verified automatically in CI by the Content Pipeline step, the unit/integration test suites, and `scripts/verify-protocol-docs.ps1` (which also checks this guide's Markdown structure, links, anchors, and tables). Tooling that is designed but not yet available is called out explicitly in [Section 8](#8-mod-development-workflows-and-tooling-status).

## Table of Contents

1. [Scope and Where to Start](#1-scope-and-where-to-start)
2. [Content Pack Model and Load Order](#2-content-pack-model-and-load-order)
3. [Pack Manifest Reference](#3-pack-manifest-reference)
4. [Archive Format, Import, and Pack Manager](#4-archive-format-import-and-pack-manager)
5. [Content-Type and JSON Schema Reference](#5-content-type-and-json-schema-reference)
6. [Authoring Workflow](#6-authoring-workflow)
7. [Procedural Generator Packs](#7-procedural-generator-packs)
8. [Mod Development Workflows and Tooling Status](#8-mod-development-workflows-and-tooling-status)
9. [Verification and Maintenance](#9-verification-and-maintenance)
10. [Related Documentation](#10-related-documentation)

## 1. Scope and Where to Start

3DRPG is data-driven. Base Rules, Campaigns, and Mods are all **Content Packs** with the same directory layout: a `pack.json` manifest at the root plus optional content-type directories (`Items/`, `Spells/`, `Scenes/`, `WorldgenThemes/`, and so on). The engine loads built-in packs from `Content/` and user-installed packs from the user packs directory, composes them in a strict load order, validates the result, and runs sessions against the composed content.

A quick map for new authors:

| If you want to... | Start with |
|-------------------|------------|
| Add an item, spell, monster, or rule record | [Section 5.1](#51-base-rules-content-types), then the [example Mod pack](#55-validated-minimal-example-pack) |
| Override a Base Rules record without editing `Content/Base/` | [Section 2](#2-content-pack-model-and-load-order) and the `torch` override in the example pack |
| Build an authored adventure or campaign | [Section 3](#3-pack-manifest-reference), then [Section 5.2](#52-campaign-and-world-content-types) |
| Build a reusable procedural world generator | [Section 7](#7-procedural-generator-packs) and [Section 5.3](#53-procedural-generator-content-types) |
| Validate and package a pack | [Section 6](#6-authoring-workflow) |
| Install, export, or remove packs in the TUI | [Section 4](#4-archive-format-import-and-pack-manager) |
| Check what mod-development tooling exists today | [Section 8](#8-mod-development-workflows-and-tooling-status) |

Terminology used throughout (Base Rules, Campaign, Generator Pack, Mod, Universal Mod, Campaign-Specific Mod, Content Pack, Load Order, Generated World, Generated World Export, World Creation Settings, Worldgen Preset, and so on) is defined in [GLOSSARY.md](../GLOSSARY.md).

## 2. Content Pack Model and Load Order

### 2.1 Pack kinds and built-in layout

All packs share one format. The `kind` field in `pack.json` determines the role in the load order:

| Kind | Role | Built-in location | Notes |
|------|------|-------------------|-------|
| `base` | SRD 5.2.1 rules foundation loaded first | `Content/Base/` (`base-srd`) | Exactly one Base Rules pack per load order; Base files stay read-only on disk and cannot be imported or uninstalled as user packs |
| `campaign` | Playable authored world, hybrid world, or procedural Generator Pack | `Content/Campaigns/<id>/` (`watchtower-frontier`, `endless-frontier`) | At most one Campaign per session; must immediately follow Base Rules; requires a `campaign` block in `pack.json` |
| `mod` | Optional additive/override pack layered after the Campaign | `Content/Mods/<id>/` (currently the example pack) | Zero or more per session, in the order selected by the host; may declare `mod` compatibility metadata |

The built-in repository layout is:

```text
Content/
  Schemas/                     JSON Schemas (37 content types + pack.schema.json)
  Base/
    pack.json                  base-srd
    Classes/ Species/ Spells/ Items/ Monsters/ Backgrounds/ Feats/ Skills/
    Languages/ Conditions/ LightSources/ Traps/ Hazards/ CraftingRecipes/
    Services/ Crimes/ EconomyPolicies/
  Campaigns/
    watchtower-frontier/       authored tutorial Campaign
    endless-frontier/          procedural Generator Pack (strictly Watchtower-free)
  Mods/
    example-hearthfire-charm/  validated example Mod used by this guide
  Compiled/                    generated ContentPipeline output (git-ignored)
```

The loader does not hard-code which content types a kind may contain: a Mod or Campaign can carry any of the 37 directories. The grouping into Base Rules, Campaign/world, and procedural categories in [Section 5](#5-content-type-and-json-schema-reference) reflects what the built-in packs use and what each subsystem consumes. In particular, procedural Generator Packs must remain isolated from authored-campaign content (see [Section 7.1](#71-world-modes-and-pack-isolation)).

### 2.2 Pack discovery and storage paths

`ContentPackLoader.DiscoverBuiltInPacks(contentRoot, preferCompiledArchives: true)` scans:

1. `Content/Base/` if it contains `pack.json`; otherwise `Content/base-srd.3drpgpack` (or a compiled-only `Content/Compiled/*.3drpgpack` set).
2. Every loose directory containing `pack.json`, and every `*.3drpgpack` archive, directly under `Content/Campaigns/`.
3. The same for `Content/Mods/`.
4. When `preferCompiledArchives` is true (runtime default), compiled archives under `Content/Compiled/*.3drpgpack` are used for each pack when the archive is newer than or equal to all loose source files; when loose pack directories are absent (compiled-only deployment), those archives are discovered directly with no freshness check. Passing the `Content/Compiled` directory itself as the content root also works. `ContentPipeline` passes `preferCompiledArchives: false` so it always validates and compiles loose source packs.
5. If neither loose packs nor compiled archives are found, `JsonContentLoader` fails startup with an actionable `InvalidDataException` naming the content root and the expected `Base/pack.json` / `Compiled/*.3drpgpack` locations; it does not run with empty content.

At runtime the server also builds a **Pack Registry** from a user packs root (default `<data-dir>/packs`). It scans three locations, in order:

1. The user packs root itself.
2. `<packs-root>/campaigns/`.
3. `<packs-root>/mods/`.

Each location may contain loose pack directories (`pack.json` present) and `.3drpgpack` archives. Built-in packs are registered first; user packs are then registered by `id`, so a user pack with the same id as a built-in Campaign or Mod replaces that entry in the registry. A user `base` pack cannot replace an already-registered built-in Base pack, and `PackRegistry.ImportArchive` rejects all `kind: "base"` archives. Imported archives are always installed as `<packs-root>/campaigns/<id>.3drpgpack` or `<packs-root>/mods/<id>.3drpgpack`, replacing any existing archive with the same id.

Storage locations are resolved by `ServerStoragePaths` from OS defaults, persistent `settings.json` overrides, and CLI overrides (CLI wins):

| Path | Default | CLI override |
|------|---------|--------------|
| Data root | `%LocalAppData%\3drpg` (Windows), `~/Library/Application Support/3drpg` (macOS), `$XDG_DATA_HOME/3drpg` or `~/.local/share/3drpg` (Linux) | `--data-dir <path>` |
| Saves | `<data-root>/saves` | `--saves <path>` |
| User packs | `<data-root>/packs` (with `campaigns/`, `mods/`) | `--packs <path>` |
| Profiles database | `<data-root>/profiles.db` | `--profiles <path>` |
| Exports | `<data-root>/exports` | fixed under the data root |

`--content <path>` on `Engine.Server` overrides the built-in `Content/` root used for built-in packs and the JSON content loader. See [docs/cli-reference.md](cli-reference.md) for the full switch list.

### 2.3 Load order rules

`ContentPackLoader.Compose` composes an ordered pack list into an immutable `GameContent`. Order is strictly:

```text
Base Rules -> optional selected Campaign/Generator Pack -> ordered Mods
```

The last-loaded pack wins when records collide. The structural rules are enforced before any content is composed:

| Rule | Error code when violated |
|------|--------------------------|
| At least one pack is present and pack 0 is `base` | `empty_load_order`, `missing_base_pack` |
| Only one Base Rules pack; no duplicate pack ids | `multiple_base_packs`, `duplicate_pack` |
| At most one Campaign; it must be at index 1 (immediately after Base) | `multiple_campaigns`, `campaign_order` |
| Every dependency must be loaded earlier and satisfy its SemVer range | `missing_dependency`, `dependency_version_mismatch` |
| `minEngineVersion` must be satisfied by the engine version (`1.0.0` currently) | `engine_version_mismatch` |
| Mod metadata is allowed only on `kind: "mod"` | `invalid_mod_metadata` |
| A selected Mod must be compatible with the active Campaign/Generator Pack | `incompatible_mod_world_mode`, `incompatible_mod_campaign` |
| The Campaign's declared references must exist in composed content | `missing_starting_scene`, `missing_world_state`, `missing_starting_quest`, `missing_worldgen_theme` |
| Protected core records cannot be tombstoned | `protected_core_removal` |
| Records must deserialize and domain validators must pass | `deserialization_error`, `domain_validation` |

Registry/lobby lookups additionally use `missing_base_pack`, `missing_campaign`, `invalid_campaign_kind`, `missing_mod`, and `invalid_mod_kind` when a requested id is absent or the wrong kind.

Campaign manifest checks:

- `startingSceneId`, when present, must resolve in composed scenes for `authored` and `hybrid` campaigns (not checked for `procedural`).
- `initialWorldStateId`, when present, must resolve in composed `WorldStates`.
- Every `startingQuestIds` entry must resolve in composed `Quests`.
- Every `worldgenThemeIds` entry must resolve in composed `WorldgenThemes`.

### 2.4 Overrides and removals

Packs layer records **by content type and record `id`**. There is no partial JSON merge: a later pack's record for an existing `id` replaces the earlier record whole. The loader emits a non-blocking `PackConflictWarning` (and `ContentPipeline` prints a warning line for Campaign-over-Base overrides) of the form `"<overriding> overrides <ContentType>/<id> from <overridden>"`.

- To override a record, place a complete record with the same `id` in the same content-type directory of the later pack. The file name should match the id by convention; for Skills and Languages, the id must match the file name.
- To remove an earlier record, add it to the pack manifest's `removals` map:

```json
{
  "removals": {
    "LightSources": ["some-unused-lamp"],
    "NameCultures": ["common-tongue"]
  }
}
```

  Removal keys are content-type directory names matched case-insensitively; ids are matched exactly. Removing a record that exists produces a conflict warning with `IsRemoval = true`. Removing a non-existent id is a no-op in composition; a typo therefore fails silently in that case, so validate the resulting load order.

**Immutable core boundaries:** engine rule formulas and code are never data-modifiable. The 18 built-in SRD skill ids (`acrobatics`, `animal-handling`, `arcana`, `athletics`, `deception`, `history`, `insight`, `intimidation`, `investigation`, `medicine`, `nature`, `perception`, `performance`, `persuasion`, `religion`, `sleight-of-hand`, `stealth`, `survival`) and the 15 built-in condition ids (`blinded`, `charmed`, `deafened`, `exhaustion`, `frightened`, `grappled`, `incapacitated`, `invisible`, `paralyzed`, `petrified`, `poisoned`, `prone`, `restrained`, `stunned`, `unconscious`) cannot be removed through `removals`; attempting it produces `protected_core_removal`. `ContentPipeline` also enforces that the full built-in skill and language catalogs are present with canonical names/abilities/categories and that custom skills cannot claim `builtIn: true`.

### 2.5 Mod compatibility and procedural isolation

A Mod's compatibility depends on the active Campaign/Generator Pack and is evaluated by `ContentPackLoader.CheckModCompatibility` and `PackRegistry`:

| Metadata on the Mod | Effect |
|---------------------|--------|
| `mod.compatibleWorldModes` (optional) | When non-empty, the active Campaign's `campaign.worldMode` must be listed, otherwise `incompatible_mod_world_mode` |
| `mod.targetCampaignIds` (optional) | When non-empty, the active Campaign id must be listed (or no Campaign is active in Base-only composition); otherwise `incompatible_mod_campaign` |
| `dependencies` | Each dependency must be loaded before the Mod. If a dependency is a Campaign pack, it binds the Mod to that Campaign. If a dependency is another Mod, campaign restrictions are checked transitively through that Mod's metadata and dependencies |

A **Universal Mod** declares no target restriction and neither directly nor transitively depends on a Campaign pack. It is compatible with both authored Campaigns and procedural Generator Packs. A **Campaign-Specific Mod** targets one or more campaigns (or depends on one) and is filtered out of unrelated Campaigns and all procedural worlds. The lobby's `ListContentPacksRequest` with `CompatibleWithCampaignId` and `ValidateLoadOrderRequest` apply the same checks; invalid selections are rejected before a lobby starts.

Procedural Generator Packs are composed only from Base Rules, the Generator Pack, and compatible Universal Mods. The built-in `endless-frontier` pack is strictly Watchtower-free; keep authored campaign scenes, NPCs, names, and themes out of procedural packs so generated worlds remain isolated.

### 2.6 Save and resume implications

A Game Save records its Campaign id/version/hash, ordered Mods (id/version/hash), procedural theme/seed/preset, rule variants, and host. What authors and hosts should expect:

- The Campaign is permanently locked for a save.
- A same-id pack version update may load with a warning if cross-reference validation (after migrations) passes.
- Adding a Mod, or removing a Mod that is unreferenced by the save, requires explicit host confirmation and an automatic backup snapshot.
- Removing a Mod that is referenced by the save, or loading with missing referenced ids, is refused rather than silently stripping content.
- Vault characters created inside a lobby may carry `RequiredPackIds`; staging them into an incompatible lobby is blocked.

See [ADR 0024](adr/0024-campaigns-content-layering-and-save-lifecycle.md) for the full save-binding contract and [docs/protocol-guide.md](protocol-guide.md) Section 6 for the protocol-visible pack and load-order requests.

## 3. Pack Manifest Reference

Every pack root contains `pack.json`, validated against [Content/Schemas/pack.schema.json](../Content/Schemas/pack.schema.json). Unknown top-level and nested properties are rejected (`additionalProperties: false`), so keep to the fields below.

### 3.1 Top-level fields

| Field | Required | Type / constraint | Purpose |
|-------|----------|-------------------|---------|
| `id` | Yes | String matching `^[a-z0-9-]+$` | Unique pack id, used in load order, save metadata, URLs, and user-pack archive filename |
| `name` | Yes | Non-empty string | Display name in pack lists and lobby summaries |
| `description` | Yes | String | Short description shown in pack managers |
| `kind` | Yes | `base`, `campaign`, or `mod` | Role in the three-tier load order |
| `version` | Yes | SemVer string (`major.minor.patch` with optional prerelease/build metadata) | Pack version for dependency ranges, conflict messages, and save metadata |
| `minEngineVersion` | No | SemVer string (no build metadata per schema) | Minimum engine version; checked against `CoreProtectedContent.CurrentEngineVersion` (`1.0.0`) |
| `dependencies` | No | Array of `{ "id": "<pack-id>", "versionRange": "<range>" }` | Packs that must already be loaded before this pack; `versionRange` is optional |
| `contentHash` | No | String | Informational only; the loader computes the effective hash itself (see below) |
| `author` | No | String | Display metadata |
| `homepage` | No | String | Display metadata |
| `updateUrl` | No | String | Display metadata; no automatic update downloader is implemented |
| `changelog` | No | String | Free-form display text |
| `removals` | No | Map of content-type directory name to array of record ids | Tombstones records from earlier layers; core-protected ids rejected |
| `campaign` | Required when `kind` is `campaign`; not allowed on other kinds | Object | Campaign/Generator Pack metadata (table below) |
| `mod` | Optional only when `kind` is `mod` | Object | Mod compatibility metadata (table below) |

**SemVer ranges.** `dependencies[].versionRange` supports blank/`*` (any), exact versions, `=`, `>=`, `<=`, `>`, `<`, `^` (compatible with major, or minor for `0.x`, or patch for `0.0.x`), `~` (same major/minor), and multiple clauses separated by spaces or commas (all clauses must pass). For example `>=1.0.0 <2.0.0`, `^1.2.0`, `~1.2.0`, or `=1.0.0`. Prerelease versions are accepted by the parser and compared with a simple string ordering after the numeric fields.

**Content hashes and fingerprints.** `PackDescriptor.ComputedHash` is a lowercase SHA-256 over the pack manifest (normalized compact JSON with any `contentHash` field removed) plus each `*.json` file under the 37 content-type directories in ordinal path order (archive descriptors hash all non-directory entries except `pack.json` in ordinal name order). The composed load-order fingerprint is the lowercase SHA-256 of the concatenation of `"{id}@{version}:{computedHash}\n"` for each pack in load order. That fingerprint keys the registry's immutable composition cache and is recorded with saves; content hash values are not supplied by authors.

### 3.2 Campaign metadata (`campaign` block)

| Field | Required | Notes |
|-------|----------|-------|
| `worldMode` | Yes | `authored`, `procedural`, or `hybrid` (see [Section 7.1](#71-world-modes-and-pack-isolation)) |
| `startingSceneId` | No (conventionally set for authored/hybrid) | Scene id; validated to exist in composed scenes when present for authored/hybrid campaigns and used as the export's starting scene for generated worlds |
| `initialWorldStateId` | No | `WorldStates` catalog id that must exist in composed content |
| `startingQuestIds` | No | Array of unique quest ids started/tracked at session start; each must exist in composed quests |
| `worldgenThemeIds` | Procedural/hybrid | Array of `WorldgenThemes` ids supported by this pack; each must exist in composed themes |
| `worldgenPresets` | No | Array of named presets; each has `id` (lowercase slug), `name`, `description`, `themeId`, and optional `seed` (non-negative integer) |
| `recommendedLevelRange` | No | `{ "min": 1..20, "max": 1..20 }` display guidance |
| `defaultRuleVariants` | No | `multiclassingEnabled`, `milestoneLeveling`, `encumbranceVariant`, `weightlessCoins` booleans; lobby defaults only, hosts can override |
| `allowVaultImport` | No | Boolean, default `true`; whether vault characters may be staged into lobbies using this pack |
| `allowedImportLevelRange` | No | `{ "min", "max" }` inclusive level range for vault imports |
| `tags` | No | Array of strings; `tutorial` marks a Tutorial Campaign for solo setup |
| `generatedWorldOrigin` | No | Provenance metadata on authored exports of procedural worlds: `worldName`, `worldSeed`, `themeId`, and optional `presetId`, `generatorVersion`, `sourceGeneratorPackId` |

### 3.3 Mod metadata (`mod` block)

| Field | Required | Notes |
|-------|----------|-------|
| `compatibleWorldModes` | No | Array of `authored`, `procedural`, `hybrid`; empty/absent means unrestricted by world mode |
| `targetCampaignIds` | No | Array of Campaign/Generator Pack ids (lowercase slug pattern); when non-empty the Mod is Campaign-Specific and may only load with one of those packs |

A Mod with neither restriction and no Campaign dependency is a Universal Mod. Only Mods may declare `mod`; `kind: "mod"` does not require the block.

### 3.4 Manifest examples

The built-in Base manifest ([Content/Base/pack.json](../Content/Base/pack.json)):

```json
{
  "id": "base-srd",
  "name": "SRD 5.2.1 Base Rules",
  "description": "Core SRD 5.2.1 classes, species, spells, items, monsters, backgrounds, feats, skills, languages, conditions, traps, hazards, crimes, services, and economy baselines.",
  "kind": "base",
  "version": "1.0.0",
  "minEngineVersion": "1.0.0",
  "author": "3DRPG Core",
  "changelog": "Initial unified Content Pack layout for SRD 5.2.1 Base Rules."
}
```

A procedural Generator Pack manifest (excerpt from [Content/Campaigns/endless-frontier/pack.json](../Content/Campaigns/endless-frontier/pack.json)):

```json
{
  "id": "endless-frontier",
  "name": "Endless Frontier (Generator Pack)",
  "description": "Reusable procedural world generator pack built strictly on SRD 5.2.1 Base Rules.",
  "kind": "campaign",
  "version": "1.0.0",
  "minEngineVersion": "1.0.0",
  "dependencies": [
    { "id": "base-srd", "versionRange": ">=1.0.0" }
  ],
  "campaign": {
    "worldMode": "procedural",
    "startingSceneId": "frontier-camp",
    "initialWorldStateId": "endless-world",
    "worldgenThemeIds": ["wilds-borderlands", "frostbound-reaches"],
    "worldgenPresets": [
      {
        "id": "raider-gauntlet",
        "name": "Raider Gauntlet",
        "description": "Deterministic frontier seed packed with ruined borderland sites and raider redoubts.",
        "themeId": "wilds-borderlands",
        "seed": 424242
      }
    ],
    "recommendedLevelRange": { "min": 1, "max": 5 },
    "allowVaultImport": true,
    "allowedImportLevelRange": { "min": 1, "max": 20 },
    "tags": ["procedural", "generator-pack", "sandbox", "random-world"]
  }
}
```

An exported procedural world's manifest is an authored Campaign pack with dependencies on `base-srd` (`>=1.0.0`), tags `generated-world`, `procedural-export`, and the source theme id, and a `generatedWorldOrigin` block recording the world name, seed, theme, preset, generator version, and source Generator Pack id.

### 3.5 Manifest parsing checks

`ContentPackLoader.ReadDescriptor` parses `pack.json` with string-enum and lenient-missing-member settings and immediately rejects manifests that are missing `id` or `name`, have an invalid SemVer `version`, declare `kind: campaign` without a `campaign` block, or declare a `mod` block on a non-Mod pack. `ContentPipeline` runs the full JSON Schema check on every discovered manifest, including enum spelling, slug patterns, and unknown properties.

## 4. Archive Format, Import, and Pack Manager

### 4.1 `.3drpgpack` container layout

A `.3drpgpack` is a standard ZIP archive with `pack.json` at the archive root:

```text
pack.json
Items/<id>.json
LightSources/<id>.json
...                          # any of the 37 content-type directories
Compiled/items.msgpack       # optional compiled MessagePack tables
Compiled/manifest.json       # optional compile manifest
...                          # other Compiled/*.msgpack files
```

The loader reports `IsCompiled = true` when the archive contains any `Compiled/*.msgpack` entry. `ContentPackLoader` prefers compiled `.msgpack` entries when present and falls back to raw JSON entries if no compiled tables produce records; raw JSON packs work without compilation. `ContentPipeline` compiles each built-in pack into `<outputDir>/<id>/` and builds `<outputDir>/<id>.3drpgpack` from the source directory plus the compiled directory. Archive creation by directory copy uses standard ZIP timestamps; deterministic byte-for-byte archives are produced by `ContentPackLoader.CreateArchiveBytes` / `WriteArchive` (sorted entries, fixed 1980-01-01 timestamps) and used by the procedural world exporter.

A ContentPipeline compile output directory looks like:

```text
Content/Compiled/
  base-srd/
    classes.msgpack
    items.msgpack
    ...
    manifest.json
  base-srd.3drpgpack
  endless-frontier/
  endless-frontier.3drpgpack
  watchtower-frontier/
  watchtower-frontier.3drpgpack
  example-hearthfire-charm/
  example-hearthfire-charm.3drpgpack
```

The generated `manifest.json` in each compiled pack records `PackId`, `PackVersion`, `ContentHash`, `GeneratedAt` (UTC), `ContentTypes` present, and `FileHashes` (lowercase SHA-256 per compiled `.msgpack` file). `Content/Compiled/` is git-ignored and rebuilt by CI/release; it is not required for local JSON authoring. Published `Engine.Server` artifacts ship only the compiled `Content/Compiled/*.3drpgpack` archives (not the loose `Base/`, `Campaigns/`, `Mods/` JSON source directories or `Schemas/`). `Compiled/<id>/` sidecar directories are build intermediates used to assemble archives and are not required at runtime.

### 4.2 Archive safety and import behavior

`ContentPackLoader.ValidateArchiveSafety` and `PackRegistry.ImportArchive` enforce:

| Check | Limit / behavior | Error code |
|-------|------------------|------------|
| Archive present and non-empty | Must exist and contain bytes | `archive_not_found`, `archive_empty` |
| Compressed archive size | At most 64 MiB (`DefaultMaxArchiveBytes`) | `archive_too_large` |
| Uncompressed total size | At most 4x the 64 MiB cap (ZIP-bomb guard) | `archive_zip_bomb` |
| Entry paths | No leading `/`, no `..` traversal, no `:`; normalized backslashes | `archive_path_traversal` |
| ZIP integrity | Must be a readable ZIP | `archive_corrupt` |
| Root manifest | `pack.json` must exist at archive root | `missing_manifest` |
| File name | Import filename must end in `.3drpgpack` (case-insensitive) | `invalid_extension` |
| User packs root | Must be configured | `packs_dir_unconfigured` |
| Manifest parsing | Must parse and satisfy descriptor checks | `invalid_manifest` |
| Base packs | Cannot be imported or overwritten | `cannot_import_base` |
| Composition sanity | Checked against Base Rules with domain rules off; non-dependency composition errors fail import; missing dependencies and campaign-incompatible Mods are warnings | composition code (for example `protected_core_removal` or `deserialization_error`) |

On success the archive is copied to `<user-packs-root>/campaigns/<id>.3drpgpack` for Campaigns or `<user-packs-root>/mods/<id>.3drpgpack` for Mods, overwriting an archive with the same name, and the registry is refreshed. Import and uninstall mutate the server's shared pack registry; there is no push event, so clients refresh with `ListContentPacksRequest`. See [docs/protocol-guide.md](protocol-guide.md) Section 6.3 for the request/response contract.

`PackRegistry.UninstallPack(packId, findReferencingSaves, force)` returns `pack_not_found`, `cannot_uninstall_builtin`, or `pack_referenced_by_saves` with the referencing save ids. `force: true` removes the pack even when saves reference it, so only use it when you accept that those saves will refuse to load until the pack is restored. On success the installed archive or directory is deleted and the registry is refreshed.

### 4.3 Pack registry and composition cache

`PackRegistry` is the server-side index of built-in and user packs. It exposes:

- `Packs` sorted by kind then id, `GetByKind`, `GetPack`, and `GetCompatibleMods(campaignId)`.
- `Refresh()` to rescan built-in and user pack locations; this clears the composition cache.
- `ResolveAndCompose(campaignId, modPackIds, validateDomainRules)` which validates kind/order, computes the load-order fingerprint, and returns a cached immutable `PackCompositionResult` keyed by `fingerprint:validateDomainRules`. Only successful compositions are cached.

Composition happens once per distinct load-order fingerprint, so changing any pack's files changes its computed hash and fingerprint and produces a fresh composition on refresh/restart. Content loading is not hot-swapped in place today; restart the server or re-import the pack to refresh the registry after changing files (see [Section 8](#8-mod-development-workflows-and-tooling-status)).

### 4.4 Pack Manager and world export in the TUI

The terminal client (`dotnet run --project UI.TUI`, which can auto-launch a local server) exposes pack workflows from the main menu:

1. **Campaigns & Mods** lists all registered packs (kind, id, name, version, Built-in/User) and the current packs/saves directories. Its **Pack Manager** actions are:
   - **Import .3drpgpack Archive** - prompts for a local archive path, sends the archive bytes to the server, and prints the import result plus any warnings (for example missing dependencies or override notices).
   - **Export Procedural World** - lists the active procedural session and procedural saves; selecting one opens export options (default or custom pack id/version/file name, overwrite confirmation on conflicts, and optional install into the Pack Registry). After export, the TUI displays counts, hash, server export path, and can save a local copy of the archive. The same export prompt is available from the in-game **Export** action outside combat.
   - **Uninstall User Pack** - lists user-installed packs; if saves reference the pack, it shows the referencing save ids and requires an explicit Force Uninstall choice.
2. **Play Solo -> World Setup -> Customize World** (and co-op lobby world setup) lets the host choose the Campaign/Generator Pack and, when compatible Mods are installed, select and order Mods. Procedural hosts can edit the staged world settings (name, preset, theme, seed, size, options, mods) before start; the lobby summary shows the effective setup to all members.
3. **Campaigns & Mods** also shows loose user pack directories installed manually under `<packs-root>/` or its `campaigns/` and `mods/` subfolders after the registry refreshes (restart the server or re-import to trigger a rescan).

The protocol-visible equivalents are `ListContentPacksRequest`, `ValidateLoadOrderRequest`, `ImportContentPackRequest`, `UninstallContentPackRequest`, and `ExportProceduralWorldRequest` documented in the [Client Protocol Guide](protocol-guide.md) Section 6.

## 5. Content-Type and JSON Schema Reference

### 5.1 Base Rules content types

Each content type lives in a directory whose name matches the tables below. Every schema has `additionalProperties: false` at the top level and uses string enum names matching the engine enums. Unless noted, record ids use `^[a-z0-9-]+$`; file names should match the id.

| Directory / schema | Required fields | Key constraints and validation |
|--------------------|-----------------|--------------------------------|
| `Classes` / [class.schema.json](../Content/Schemas/class.schema.json) | `id`, `name`, `description`, `hitDie`, `primaryAbility`, `savingThrowProficiencies`, `skillOptions`, `skillChoices`, `weaponProficiencies`, `toolProficiencies`, `armorTraining`, `startingEquipment`, `levelFeatures` | `hitDie` 4-12; `primaryAbility` enum; skill/tool/language and starting-equipment item references validated; mechanics `skillReferences`, `toolReferences`, `grantedLanguages`, `choiceSpec`/`choiceSpecs`/`subChoices` validated; level-1 `requiresChoice` features need `choiceKind`, `choiceCount`, and options for `feature-choice`; optional `spellcasting`, `subclasses`, `choiceOptionSets`, `resources` |
| `Species` / [species.schema.json](../Content/Schemas/species.schema.json) | `id`, `name`, `description`, `abilityScoreIncreases`, `speed`, `size`, `languages`, `traits` | `speed` 0-60; language references and trait mechanics references validated; `skill-proficiency` traits need `skillReferences`, `choiceCount >= 1`, or a structured skill `choiceSpec`; optional `lineages` with the same trait checks |
| `Spells` / [spell.schema.json](../Content/Schemas/spell.schema.json) | `id`, `name`, `description`, `level`, `school`, `castingTime`, `range`, `components`, `duration`, `concentration`, `ritual`, `classes`, `effect`, `mechanics` | `level` 0-9; school enum; casting time/range/duration/effect/mechanics structure; effect `conditionId` must resolve in `Conditions`; optional `higherLevels` |
| `Items` / [item.schema.json](../Content/Schemas/item.schema.json) | `id`, `name`, `description`, `type`, `weight`, `value`, `rarity`, `requiresAttunement`, `mechanics` | `type`, `rarity`, and `size` enums; weight/value integers >= 0; `Tool` items require `mechanics.toolCategory` (valid tool category) and `mechanics.toolProficiencyId` equal to the item id; optional mechanics `container`, `weapon`, `armor`, `magic`, `effects`, kit/unsupported fields |
| `Monsters` / [monster.schema.json](../Content/Schemas/monster.schema.json) | `id`, `name`, `description`, `size`, `type`, `alignment`, `armorClass`, `hitPoints`, `hitDice`, `speed`, `abilityScores`, `savingThrows`, `skills`, `resistances`, `immunities`, `conditionImmunities`, `senses`, `languages`, `challengeRating`, `traits`, `actions` | AC 0-30; hit points >= 1; `hitDice` pattern like `2d6+4`; challenge rating pattern including `1/8`, `1/4`, `1/2`; action/reaction/legendary action `mechanics.conditions` must resolve; optional `spellcasting` and `legendaryActions` |
| `Backgrounds` / [background.schema.json](../Content/Schemas/background.schema.json) | `id`, `name`, `description`, `abilityScores`, `feat`, `skillProficiencies`, `toolProficiencies`, `languages`, `feature`, `startingEquipment` | Language, skill, tool-proficiency, feature-mechanics, and starting-equipment item references validated; feature description/type metadata |
| `Feats` / [feat.schema.json](../Content/Schemas/feat.schema.json) | `id`, `name`, `description`, `category`, `prerequisites`, `repeatable`, `benefits` | Category enum (`Origin`, `General`, `FightingStyle`, `EpicBoon`); each benefit's mechanics skill/tool/language references validated |
| `Skills` / [skill.schema.json](../Content/Schemas/skill.schema.json) | `id`, `name`, `description`, `defaultAbility`, `builtIn` | Id pattern `^[a-z][a-z0-9-]*$` and must match the file name; the 18 SRD skills are mandatory and immutable with canonical names/abilities; custom skills must be kebab-case with non-empty name/description and `builtIn: false`; metadata keys must be non-empty |
| `Languages` / [language.schema.json](../Content/Schemas/language.schema.json) | `id`, `name`, `description`, `category`, `builtIn` | Id pattern `^[a-z][a-z0-9-]*$` and must match the file name; the 19 SRD Standard/Rare languages are mandatory and immutable with canonical names/categories; custom languages must set `builtIn: false` |
| `Conditions` / [condition.schema.json](../Content/Schemas/condition.schema.json) | `id`, `name`, `description`, `mechanics` | The 15 built-in condition ids are protected from removal; `mechanics` holds structured modifiers (for example attack/check disadvantages) |
| `LightSources` / [light-source.schema.json](../Content/Schemas/light-source.schema.json) | `id`, `name`, `description`, `brightRadiusFeet`, `dimRadiusFeet` | Radii integers >= 0; optional `durationMinutes`, `consumable`, `itemId`; referenced by scenes and worldgen terrain palettes/site templates |
| `Traps` / [trap.schema.json](../Content/Schemas/trap.schema.json) | `id`, `name`, `description`, `trigger`, `passivePerceptionDC`, `detectionDC`, `disarmDC`, `disarmSkill`, `effects` | DCs integers >= 0; optional `resetMode` enum and `hidden`; referenced by scenes and worldgen site templates |
| `Hazards` / [hazard.schema.json](../Content/Schemas/hazard.schema.json) | `id`, `name`, `description`, `kind` | `kind` enum (falling, suffocation, dehydration, malnutrition, extreme heat/cold, burning, poison, disease); optional save ability/DC, damage dice/type, exhaustion, effects; referenced by biomes and site templates |
| `CraftingRecipes` / [crafting-recipe.schema.json](../Content/Schemas/crafting-recipe.schema.json) | `id`, `name`, `description`, `recipeKind`, `outputItemId`, `outputQuantity`, `rawMaterialCostCopper` | `recipeKind` and `failurePolicy` enums; output/ingredient/tool/skill/spell references and commission fields validated by the content pipeline and crafting rules |
| `Services` / [service.schema.json](../Content/Schemas/service.schema.json) | `id`, `name`, `description`, `category`, `baseCostCopper`, `costUnit` | Category/cost-unit enums; `Spellcasting` requires `spellcasting` metadata with spell level in 0-9, non-negative costs, and matching spell id/level; `Training` requires `training` metadata; skill, faction, rank, tier, and guild references validated; optional migrations |
| `Crimes` / [crime.schema.json](../Content/Schemas/crime.schema.json) | `id`, `name`, `description`, `category`, `severity`, `baseBountyCopper`, `baseHeat`, `reportingPriority`, `victimScope`, `defaultPenalties` | Bounty/heat/jail/min-witness/evidence bounds; `requiresWitness` requires `minWitnessCount >= 1`; aggravator/justification/repeat-offense/default-penalty bounds validated; dialogue/quest hooks must resolve; `version >= 1`; migrations |
| `EconomyPolicies` / [economy-policy.schema.json](../Content/Schemas/economy-policy.schema.json) | `id`, `name`, `description`, `settings` | At most one `isDefault: true` policy; settings multipliers/fractions bounds and min/max price ordering; spellcasting service table levels 0-9 with non-negative, non-decreasing costs; reputation tier modifiers must reference known faction tiers; attitude modifiers unique per attitude; migrations |

Common Base Rules IDs in practice look like `potion-of-healing`, `fireball`, `longsword`, `goblin`, `alert`, and `torch`. Minimal records such as [potion-of-healing.json](../Content/Base/Items/potion-of-healing.json), [torch.json](../Content/Base/LightSources/torch.json), and [perception.json](../Content/Base/Skills/perception.json) are good templates.

### 5.2 Campaign and world content types

| Directory / schema | Required fields | Key constraints and validation |
|--------------------|-----------------|--------------------------------|
| `Scenes` / [scene.schema.json](../Content/Schemas/scene.schema.json) | `id`, `name`, `description`, `width`, `height`, `layers`, `terrainLegend`, `terrainRules`, `lights`, `doors`, `trapIds`, `triggers` | 3D-native layers (`z`, `elevationFeet`, `ceilingHeightFeet`, `terrainRows`) and optional `verticalConnectors`; every `terrainLegend` token needs a `terrainRules` entry and vice versa; every non-door cell token must be declared in both; `lights[].lightSourceId`, `trapIds`, `trapPlacements[].trapId`, and `encounterTableId` references validated |
| `EncounterTables` / [encounter-table.schema.json](../Content/Schemas/encounter-table.schema.json) | `id`, `name`, `description`, `entries` | Each entry has a `monsterId` that must resolve in `Monsters`, plus weights/count ranges and level bounds; optional `checkFrequency` (`hour`, `watch`, `travel-leg`, `rest`) and `terrainTags` |
| `WorldStates` / [world-state.schema.json](../Content/Schemas/world-state.schema.json) | `id`, `name`, `namespace`, `flags`, `counters`, `variables`, `factions`, `npcs`, `regions` | Keys unique across flags/counters/variables (and not shared across kinds); counter defaults within min/max; variable defaults in allowed values; duplicate NPC/faction/region/discovery ids rejected; NPC faction/scene/dialogue refs and region scene refs validated; migration remaps target declared keys with cycle detection |
| `Dialogues` / [dialogue.schema.json](../Content/Schemas/dialogue.schema.json) | `id`, `name`, `npcId`, `entryNodeId`, `nodes` | `npcId` must resolve in `WorldStates`; unique node/choice ids; entry node exists; reachable nodes and paths to an exit (no unintended dead ends or inescapable loops); choices need `nextNodeId`, `skillCheck`, or `endsDialogue`; skill/tool/node references and condition/effect operands validated; disallowed HTML/script markup rejected; dynamic text tokens must be supported/declared |
| `Quests` / [quest.schema.json](../Content/Schemas/quest.schema.json) | `id`, `name`, `description`, `entryStageId`, `stages` | Unique stage/objective ids; entry stage exists; all stages reachable from entry and able to reach a terminal outcome (`Completed`, `Failed`, or `Expired`); transitions, objective targets, rewards, faction/quest-chain references validated; non-repeatable quests cannot contain cycles; condition/effect operands validated; localizations/text tokens validated |
| `Localizations` / [localization.schema.json](../Content/Schemas/localization.schema.json) | `id`, `name`, `locale`, `entries` | `locale` pattern `xx` or `xx-XX`; `entries` is an object of non-empty strings; localization keys referenced by other content must exist |
| `Factions` / [faction.schema.json](../Content/Schemas/faction.schema.json) | `id`, `name`, `description`, `category`, `reputationScale` | `category` enum; reputation scale min < max, defaults within bounds, contiguous non-overlapping tiers covering the scale, unique tier ids, price modifiers within [-50, 200]; bounds/defaults must agree with any matching `WorldStates` faction; membership ranks/dues/obligations, halls, NPC roles, services, quest hooks, relations (including symmetric/reciprocal and propagation checks), deeds, and migrations validated; id must match dictionary key |
| `Jurisdictions` / [jurisdiction.schema.json](../Content/Schemas/jurisdiction.schema.json) | `id`, `name`, `description`, `scope`, `controllingFactionId`, `wantedScale`, `decayPolicy`, `legalCode`, `witnessRules`, `trialProcedure` | `scope` enum; controlling faction must exist; wanted tiers contiguous and unique; legal code crime ids must resolve and be unique; witness ranges/DC bounds; authorities/prisons/trial procedure and inter-jurisdiction agreements validated; hook/quest references validated; `version >= 1`; migrations |
| `Merchants` / [merchant.schema.json](../Content/Schemas/merchant.schema.json) | `id`, `name`, `description`, `merchantType`, `wealth`, `tradePolicy` | `merchantType` enum; wealth/trade/haggle/fence bounds; stock entries need valid item ids and quantity/weight/tier ranges; stock profiles need valid roll ranges and item/loot-table references; optional scene/faction/jurisdiction/NPC/economy policy/service/recipe references validated; migrations |

A complete small scene is [frontier-camp.json](../Content/Campaigns/endless-frontier/Scenes/frontier-camp.json); a complete dialogue and quest set lives under [Content/Campaigns/watchtower-frontier/](../Content/Campaigns/watchtower-frontier/). Scenes with elevation layers and traps are also present in the tutorial campaign.

### 5.3 Procedural generator content types

These types power Generator Packs and are loaded and validated alongside authored content. They are described in more detail in [Section 7](#7-procedural-generator-packs).

| Directory / schema | Required fields | Key constraints and validation |
|--------------------|-----------------|--------------------------------|
| `WorldgenThemes` / [worldgen-theme.schema.json](../Content/Schemas/worldgen-theme.schema.json) | `id`, `name`, `description`, `schemaVersion`, `terrainPalette`, `biomes`, `siteTemplates`, `budget` | `schemaVersion >= 1`; single-character unique palette symbols; each biome has a positive travel speed modifier and non-empty terrain weights using defined symbols; hazard/encounter table references validated; optional `defaultNameTableId` and `defaultFallbackSceneId` must resolve; `regionRules` chunk dimensions >= 4x4 and valid region/route ranges; site templates need valid room/size/corridor/layer ranges and valid biome/trap/light/hazard/encounter/loot/NPC/merchant/name-table/fallback-scene references; `budget` level 1-20 and non-negative counts; triggers unique ids, non-empty scope prefix, valid cooldown/max generated, valid target site template; migrations |
| `QuestTemplates` / [quest-template.schema.json](../Content/Schemas/quest-template.schema.json) | `id`, `name`, `description`, `schemaVersion`, `category`, `minLevel`, `maxLevel`, `weight`, `targetSelectors`, `objectives`, `rewards`, `titleTemplate` | Levels 1-20 with min <= max; weight >= 1; non-negative cooldown and positive time limit when present; selectors/objectives target slots must resolve with valid kinds; `Deliver` objectives require `deliveryItemId`, `deliveryQuantity`, `deliverySource`, and valid courier/craft/buy/hunt cargo wiring (hunt requires a linked `Kill` objective); worldgen theme/name-table/quest chain references validated (including cycle detection); preconditions validated; migration remaps |
| `LootTables` / [loot-table.schema.json](../Content/Schemas/loot-table.schema.json) | `id`, `name`, `description`, `schemaVersion`, `scope`, `rollsMin`, `rollsMax`, `entries` | `scope`/`rarityTier` enums; rolls and CR/level ranges ordered; currency chance in [0, 1] and valid dice notation; unique valuable ids with positive value/weight/quantities; entries non-empty with weight >= 1 and valid quantity/level ranges; `Item` entries need a known item id and min quantity >= 1; `NestedTable` entries need a known table id and no nested cycles; `Valuable` entries need a declared valuable; name table and condition references validated; migrations |
| `NpcTemplates` / [npc-template.schema.json](../Content/Schemas/npc-template.schema.json) | `id`, `name`, `description`, `schemaVersion`, `role`, `speciesIds`, `minLevel`, `maxLevel`, `defaultAttitude` | Role/attitude enums; levels 1-20 and ordered; at least one species id and all species/class/background/skill/language/feat/spell/starting-item/name-table/loot-table/faction/dialogue/merchant/quest-template/service references validated; `abilityMethod: Fixed` requires `fixedAbilities` with scores 1-30; schedule hours within 0-23 with non-empty activity and location tag; currency min/max ordered; migrations |
| `NameTables` / [name-table.schema.json](../Content/Schemas/name-table.schema.json) | `id`, `name`, `description`, `schemaVersion`, `category`, `pools`, `patterns` | Category enum; at least one pool with unique id and non-empty entries (non-empty text, weight >= 1); at least one pattern with weight >= 1, ordered lengths, at least one `{poolId}` token, and references to defined pools; uniqueness policy collision retries >= 0 and suffix pool must exist; culture/species/region/faction references validated; migrations |
| `NameCultures` / [name-culture.schema.json](../Content/Schemas/name-culture.schema.json) | `id`, `name`, `description` | When cultures exist, at least one must set `isFallback: true`; weight >= 1; `version >= 1`; referenced species and biome ids validated; optional tags/theme tags/faction tags |
| `FactionArchetypes` / [faction-archetype.schema.json](../Content/Schemas/faction-archetype.schema.json) | `id`, `name`, `description`, `category`, `alignment`, `reputationScale` | At least one faction archetype must set `isFallback: true` when the category is populated; weight >= 1; alignment non-empty; reputation scale and tiers valid; name-table, required/excluded archetype, relation target, and affinity references validated; no self-requirements |
| `JurisdictionArchetypes` / [jurisdiction-archetype.schema.json](../Content/Schemas/jurisdiction-archetype.schema.json) | `id`, `name`, `description`, `wantedScale`, `decayPolicy`, `witnessRules`, `trialProcedure` | At least one `isFallback: true` when populated; weight >= 1; wanted scale tiers required and valid; eligible/excluded faction archetype, authority monster/fallback monster, contraband crime, and affinity references validated; no self-exclusion |
| `EconomyArchetypes` / [economy-archetype.schema.json](../Content/Schemas/economy-archetype.schema.json) | `id`, `name`, `description` | At least one `isFallback: true` when populated; weight >= 1; `basePolicyId` must resolve; eligible/excluded jurisdiction archetype references and reputation price-modifier tier references validated; affinities validated |
| `MerchantArchetypes` / [merchant-archetype.schema.json](../Content/Schemas/merchant-archetype.schema.json) | `id`, `name`, `description`, `merchantType`, `wealth`, `tradePolicy` | At least one `isFallback: true` when populated; schema/version >= 1; weight >= 1; wealth and trade policy required; danger tier range and eligible settlement tiers 1-3; NPC template, service, recipe, item, and loot table references validated; unique stock entry ids with valid item/quota/weight/tier ranges; stock profile roll ranges; affinity references |
| `DialogueArchetypes` / [dialogue-archetype.schema.json](../Content/Schemas/dialogue-archetype.schema.json) | `id`, `name`, `description`, `entryNodeId`, `nodes` | At least one `isFallback: true` when populated; schema/version >= 1; weight >= 1; at least one node; entry node exists; unique node and choice ids; speakers/text non-empty; choices need `nextNodeId`, `skillCheck`, or `endsDialogue`; skill and quest template references validated; dialogue tokens restricted to the supported token set; effects/conditions validated |

Existing generator content under [Content/Campaigns/endless-frontier/](../Content/Campaigns/endless-frontier/) is the reference collection: [WorldgenThemes/wilds-borderlands.json](../Content/Campaigns/endless-frontier/WorldgenThemes/wilds-borderlands.json), [QuestTemplates/frontier-apex-predator-bounty.json](../Content/Campaigns/endless-frontier/QuestTemplates/frontier-apex-predator-bounty.json), [LootTables/boss-stronghold-treasure.json](../Content/Campaigns/endless-frontier/LootTables/boss-stronghold-treasure.json), [NpcTemplates/frontier-commoner.json](../Content/Campaigns/endless-frontier/NpcTemplates/frontier-commoner.json), [NameTables/barrow-keepers-dungeon.json](../Content/Campaigns/endless-frontier/NameTables/barrow-keepers-dungeon.json), [NameCultures/barrow-keepers.json](../Content/Campaigns/endless-frontier/NameCultures/barrow-keepers.json), [FactionArchetypes/apothecaries-circle.json](../Content/Campaigns/endless-frontier/FactionArchetypes/apothecaries-circle.json), [JurisdictionArchetypes/barrow-pact.json](../Content/Campaigns/endless-frontier/JurisdictionArchetypes/barrow-pact.json), [EconomyArchetypes/arcane-emporium.json](../Content/Campaigns/endless-frontier/EconomyArchetypes/arcane-emporium.json), [MerchantArchetypes/frontier-alchemist.json](../Content/Campaigns/endless-frontier/MerchantArchetypes/frontier-alchemist.json), and [DialogueArchetypes/dialogue-adventurer-banter.json](../Content/Campaigns/endless-frontier/DialogueArchetypes/dialogue-adventurer-banter.json).

### 5.4 Validation layers

Validation is layered; fixing errors in this order is fastest:

1. **JSON Schema validation** (`ContentPipeline`, NJsonSchema): every `pack.json` against `pack.schema.json` and every JSON file in the 37 content-type directories against its schema. This catches missing required fields, wrong types, bad enum spellings, pattern violations, and unknown properties. All discovered packs (Base, Campaigns, and Mods) are schema-validated individually.
2. **Manifest and load-order checks** (`ContentPackLoader.Compose`): pack kinds/order, duplicate ids, dependencies and SemVer ranges, `minEngineVersion`, Mod metadata/compatibility, core-protected removals, deserialization, and Campaign manifest references.
3. **Cross-reference checks** (`ContentPipeline.ValidateCrossReferences`): built-in skill/language catalog completeness and canonical values; custom skill id shape; Tool item mechanics; starting-equipment item ids; spell/monster condition references; encounter-table monster references; scene light/trap/placement/encounter-table references; class/background skill/tool/language references; level-feature and subclass choice mechanics references; feat/species/background mechanics references and skill-proficiency trait choice rules.
4. **Domain validators** (`Engine.Core.Rules`): `SceneContentValidator` (terrain legend/rules/used cells), `DialogueQuestContentValidator` (world state, dialogue graphs, quest graphs, conditions/effects, dynamic text, localizations), `ProceduralContentValidator` (themes, quest templates, loot tables, NPC templates, names, archetypes, migrations), `CharacterEffectContentValidator` (class/subclass feature, option, background, feat, and species/lineage trait effect tokens against the ADR 0041 support matrix), `FactionGuildContentValidator`, `CrimeJusticeContentValidator`, and `MerchantEconomyContentValidator`.

**Important ContentPipeline boundary:** `ContentPipeline` validates Base alone and composes each Campaign over Base (running domain validators and cross-reference checks), and it schema-validates and compiles Mod files. It does not compose Mods with Base/Campaigns during the pipeline run. Mod load-order, compatibility, cross-reference, and domain validation run when the server composes a selected stack (`PackRegistry.ResolveAndCompose` / `ValidateLoadOrderRequest`) and during `PackRegistry.ImportArchive` (with domain rules off on import; lobby/start composition runs full validation). The built-in example Mod is additionally composed with full domain validation in `Engine.Core.Tests/ContentPackLoaderTests.cs`.

Error formats to expect:

- Manifest schema errors: `<packId>/pack.json: <Kind> - <Property> - <error>`.
- Content schema errors: `<packId>/<Type>/<file>.json: <Kind> - <Property> - <error>`.
- Composition/domain errors: `[<packId>] <code>: <message>` (some domain errors use `[<packId>] domain_validation: <message>`).
- Cross-reference errors: `[<packId>] <message>`.
- `ContentPipeline` prints warnings for Campaign-over-Base overrides as `Warning: <pack> overrides <Type>/<Id> from <pack>`.

### 5.5 Validated minimal example pack

A complete, end-to-end validated example pack lives at [Content/Mods/example-hearthfire-charm/](../Content/Mods/example-hearthfire-charm/). It adds one item and overrides one Base Rules light source; both `ContentPipeline` (schema validation + compile) and `Engine.Core.Tests/ContentPackLoaderTests.BuiltInExampleMod_ComposesOverBaseInAuthoredAndProceduralWorlds` (full domain composition over both built-in campaigns) validate it.

`Content/Mods/example-hearthfire-charm/pack.json`:

```json
{
  "id": "example-hearthfire-charm",
  "name": "Example: Hearthfire Charm",
  "description": "Minimal sample Mod pack used by docs/modding-guide.md: adds one trinket and overrides the base torch light source.",
  "kind": "mod",
  "version": "1.0.0",
  "minEngineVersion": "1.0.0",
  "author": "3DRPG Docs",
  "dependencies": [
    {
      "id": "base-srd",
      "versionRange": ">=1.0.0"
    }
  ],
  "mod": {
    "compatibleWorldModes": ["authored", "procedural", "hybrid"]
  }
}
```

`Content/Mods/example-hearthfire-charm/Items/hearthfire-charm.json`:

```json
{
  "id": "hearthfire-charm",
  "name": "Hearthfire Charm",
  "description": "A palm-sized brass charm warmed by a coal that never cools. While attuned, the bearer can use a Bonus Action to warm a small meal or steady a frightened ally, granting advantage on the next Charisma (Persuasion) check made to calm them within the next minute.",
  "type": "WondrousItem",
  "weight": 0,
  "value": 15000,
  "rarity": "Uncommon",
  "requiresAttunement": true,
  "mechanics": {
    "magic": {
      "requiresAttunement": true
    },
    "effects": [
      "utility"
    ]
  }
}
```

`Content/Mods/example-hearthfire-charm/LightSources/torch.json` (whole-record override of Base Rules `torch`):

```json
{
  "id": "torch",
  "name": "Hearthfire Torch",
  "description": "A pitch-soaked torch packed with hearth ash. It sheds Bright Light in a 25-foot radius and Dim Light for an additional 45 feet for 90 minutes.",
  "brightRadiusFeet": 25,
  "dimRadiusFeet": 45,
  "durationMinutes": 90,
  "consumable": true,
  "itemId": "torch"
}
```

Because the override keeps the same id in the same directory, composing `base-srd -> watchtower-frontier -> example-hearthfire-charm` (or `base-srd -> endless-frontier -> example-hearthfire-charm`) replaces `LightSources/torch` in memory with a non-blocking warning and adds `hearthfire-charm` to `Items`. Nothing under `Content/Base/` is edited on disk.

## 6. Authoring Workflow

### 6.1 Create and lay out a pack

1. Choose a lowercase slug id prefixed by your namespace (for example `mycampaign-` or `mymod-`) and a kind: `base` (only for full SRD replacements; normally use `campaign` or `mod`), `campaign`, or `mod`.
2. Create the pack directory. For repository built-ins use `Content/Campaigns/<id>/` or `Content/Mods/<id>/`; for user-only local packs use a loose directory under `<packs-root>/mods/<id>/` (or `campaigns/`) or build an archive and import it through the Pack Manager.
3. Write `pack.json` with the required fields and a `dependencies` entry on `base-srd` (and on any Campaign/generator pack or Mod you build on). Campaigns need a `campaign` block; Mods can add a `mod` block.
4. Add content JSON files under the capitalized content-type directory (`Items/<id>.json`, `Scenes/<id>.json`, and so on). Use UTF-8 JSON without comments or trailing commas. Keep the id and file name identical; ids are lowercase kebab-case except Skills/Languages (`^[a-z][a-z0-9-]*$`). Use exact enum spellings from the schema.
5. For overrides, copy the full original record, change only what you intend, and keep its id in the same content-type directory. For tombstones use `removals` in `pack.json`, never edit Base files.
6. Validate and compile with `ContentPipeline`, then test the load order in the TUI or via a test. Do not hand-edit `Content/Compiled/`.

### 6.2 Validate and compile with ContentPipeline

Run commands from the repository root. `ContentPipeline` takes positional arguments **before** the `--dev` switch (`contentRoot` arg 0, `outputDir` arg 1):

```bash
# Release validation, MessagePack compilation, and .3drpgpack packaging
dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled

# Validation-only (schema/cross-reference/domain checks, no MessagePack/archives)
dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled --dev
```

`--dev` only skips compilation and packaging; it still loads all schemas, validates manifests and content files, composes Base and each Campaign over Base, runs cross-reference and domain checks, and returns exit code 1 on any error. It does not watch files, reload a running server, or bypass validation. Passing `--dev` as the first argument makes it the `contentRoot` and fails with a missing-schema error, so always pass the content root and output directory first.

What `ContentPipeline` does, in order:

1. Loads the 37 content-type schemas plus `pack.schema.json` from `<contentRoot>/Schemas/`.
2. Discovers built-in packs under `<contentRoot>/Base/`, `Campaigns/`, and `Mods/`.
3. Validates each `pack.json` and every JSON content file against its schema.
4. Composes Base alone with domain validation and cross-reference checks, then composes each Campaign over Base with warnings for overrides and runs the same domain/cross-reference checks on the merged content.
5. Exits with code 1 and prints `VALIDATION ERRORS:` if anything failed; otherwise prints `All multi-pack validation passed!`.
6. In release mode (without `--dev`), writes compiled `.msgpack` tables, `<packId>/manifest.json`, and `<outputDir>/<packId>.3drpgpack` for every discovered pack; in `--dev` mode it prints `Dev mode: skipping MessagePack compilation and archive packaging (validation only)` and does not write output. (There is no watcher or live reload in `ContentPipeline` itself; see [Section 8](#8-mod-development-workflows-and-tooling-status).)

Because Mods are not composed by this pipeline run, also verify a Mod's full stack when it uses cross-references or domain-sensitive content: load it in a lobby (`ValidateLoadOrderRequest`), import the archive through the Pack Manager (import validation runs), or add/run a composition test like the one for the example Mod.

### 6.3 Install, test, and manage packs

- **Built-in packs** under `Content/` are discovered at server start (or when `--content` points at another root). They appear as Built-in in **Campaigns & Mods**.
- **User loose packs** under `<packs-root>/mods/<id>/` or `<packs-root>/campaigns/<id>/` are discovered when the registry is created or refreshed (restart the server after adding or editing loose files manually).
- **Archives** can be imported from **Main Menu -> Campaigns & Mods -> Pack Manager -> Import .3drpgpack Archive** (or `ImportContentPackRequest`). The TUI prints the result and any warnings. Re-importing the same pack id replaces the installed archive and refreshes the registry.
- **Selecting Mods**: in **Play Solo -> World Setup -> Customize World** or a co-op lobby, choose the Campaign/Generator Pack and then Select/Edit Mods. The order shown (for example `mod-a -> mod-b`) is the load order; later mods win conflicts. Only compatible Mods are offered for the selected Campaign.
- **Uninstalling**: **Pack Manager -> Uninstall User Pack**; referenced saves require an explicit Force Uninstall. Built-in packs cannot be uninstalled.
- **Archives for distribution**: run the release `ContentPipeline` command, then import `<outputDir>/<id>.3drpgpack` or copy the archive to another machine's Pack Manager. A hand-built ZIP is acceptable if `pack.json` is at the archive root and paths contain no traversal; keep it under 64 MiB compressed.

### 6.4 Common validation errors and fixes

| Symptom / code | Likely cause | Fix |
|----------------|--------------|-----|
| Schema error reporting a missing property or unknown property | Required field omitted, enum misspelled, or `additionalProperties` rejected a field name/casing | Compare with the schema in `Content/Schemas/`; enum values are exact case-sensitive strings; remove unknown fields |
| `missing_dependency` / `dependency_version_mismatch` | Dependency not loaded before the pack, or version range excludes it | Add `dependencies` with the right id/range and include the dependency earlier in load order |
| `engine_version_mismatch` | `minEngineVersion` is above `1.0.0` | Lower `minEngineVersion` to a version the current engine satisfies (`1.0.0` today) |
| `incompatible_mod_world_mode` / `incompatible_mod_campaign` | Mod targets a different world mode/Campaign, or transitively depends on an incompatible Campaign | Adjust `mod.compatibleWorldModes` / `mod.targetCampaignIds`, or load it with its target Campaign |
| `protected_core_removal` | `removals` lists one of the 18 protected skills or 15 protected conditions | Override the record instead of removing it, or leave core primitives intact |
| `missing_starting_scene`, `missing_world_state`, `missing_starting_quest`, `missing_worldgen_theme` | Campaign manifest references an id not present in composed content | Add the record to the Campaign/pack or correct the id |
| Unknown reference in a cross-reference/domain validator | An id in `mechanics`, equipment, scene, quest, archetype, etc. does not exist in the composed stack | Add the target record earlier in the load order or fix the id; remember Mods are composed at runtime, not by ContentPipeline |
| `cannot_import_base` | Trying to import a `kind: "base"` archive | Base Rules are built-in/read-only; ship the change as a Campaign or Mod |
| `archive_path_traversal` / `archive_too_large` / `archive_zip_bomb` / `archive_corrupt` / `missing_manifest` | Unsafe, oversized, corrupt, or root-manifest-less archive | Repackage with `pack.json` at root, safe relative paths, and compressed size <= 64 MiB; keep uncompressed contents within 4x |
| `already_exists` on world export | Export archive file name already exists and `Overwrite` is false | Choose another name or confirm overwrite |
| `pack_referenced_by_saves` on uninstall | Existing saves record the pack | Restore/keep the pack or explicitly Force Uninstall (saves will then need the pack available to load) |

## 7. Procedural Generator Packs

### 7.1 World modes and pack isolation

| `campaign.worldMode` | Meaning | Required/allowed procedural content |
|----------------------|---------|-------------------------------------|
| `authored` | Hand-authored scenes, quests, dialogues, and world state; no generated overland map | No generated world; `startingSceneId` required |
| `procedural` | Generated overland world from seed/theme/options; built-in `endless-frontier` | `worldgenThemeIds` and theme/preset content; must not contain authored campaign content |
| `hybrid` | Authored core scenes combined with procedural regions | Authored scenes plus `worldgenThemeIds`; `startingSceneId` required |

Procedural worlds (`worldMode: procedural`) compose only `base-srd` + reusable Generator Packs + compatible Universal Mods. Campaign-Specific Mods are filtered/rejected, and `endless-frontier` is strictly Watchtower-free. Built-in `watchtower-frontier` is the authored tutorial campaign (tags include `tutorial`/`onboarding`); the default main-game campaign is procedural `endless-frontier`.

### 7.2 Generator Pack manifest

A Generator Pack is a `kind: "campaign"` pack with `campaign.worldMode: "procedural"` (or `"hybrid"`). It supplies:

- `worldgenThemeIds`: themes it accepts (must resolve in `WorldgenThemes`).
- `worldgenPresets`: optional named starting configurations that prefill theme and fixed seed in the lobby; presets never lock fields, and choosing Custom sends no preset id. When a preset omits `seed`, the lobby treats the seed as random (rolled at start).
- `startingSceneId`: the authored start/fallback scene referenced by procedural generation (for `endless-frontier`, `frontier-camp`) and, for authored/hybrid, the session's starting scene.
- `initialWorldStateId`: world-state catalog for authored/hybrid/world declarations; in procedural worlds generated runtime state layers on top.
- `recommendedLevelRange`, `defaultRuleVariants`, `allowVaultImport`, `allowedImportLevelRange`, `tags`, and optional `worldgenPresets` as in [Section 3.2](#32-campaign-metadata-campaign-block).

The built-in [Content/Campaigns/endless-frontier/pack.json](../Content/Campaigns/endless-frontier/pack.json) shows presets with and without fixed seeds: `borderlands-standard` uses `wilds-borderlands` with a random seed, `raider-gauntlet` pins seed `424242`, and `frozen-frontier` uses `frostbound-reaches` with a random seed.

### 7.3 Worldgen themes

A [WorldgenTheme](../Content/Campaigns/endless-frontier/WorldgenThemes/wilds-borderlands.json) defines the deterministic terrain, biome, site, and budget rules for generated worlds:

- **`terrainPalette`**: single-character unique symbols with `terrainType`, `walkable`, `elevationDelta`, optional `lightSourceId` (must resolve in `LightSources`), and `tags`.
- **`biomes`**: each biome has `id`, `name`, `travelSpeedModifier` (> 0), `terrainWeights` (symbols from the palette, weight >= 1), optional `hazardIds` and `encounterTableIds` that must resolve, and optional `weatherTags`.
- **`regionRules`** (optional): `chunkWidth`/`chunkHeight` >= 4, `minRegions`/`maxRegions` with min <= max and min >= 1, `minRoutesPerRegion`/`maxRoutesPerRegion` with min >= 1 and min <= max, waypoint connectivity and hand-crafted override flags.
- **`siteTemplates`**: `id`, `name`, `siteKind` (`Settlement`, `Dungeon`, `Cave`, `Ruin`, `Camp`, `Shrine`, `Landmark`, `Custom`), room counts/sizes with valid ordered ranges, `corridorWidth`/`elevationLayers` >= 1, door/lock/secret flags, optional `biomeIds` (must be defined in the same theme), and optional `trapIds`, `lightSourceIds`, `hazardIds`, `encounterTableIds`, `lootTableIds`, `npcTemplateIds`, `merchantIds` (a merchant id or merchant archetype id), `nameTableId`, and `fallbackSceneId` (must resolve in composed scenes).
- **`budget`**: `minLevel`/`maxLevel` (1-20, min <= max), `maxChunkCount`/`maxSitesPerRegion` >= 1, `maxEncountersPerSite`/`maxTrapsPerSite`/`maxRetries` >= 0, and connectivity/solvability/spawn-safety flags.
- **`triggers`** (optional): unique `id`, `triggerKind` (`CampaignInit`, `RegionEnter`, `SiteEnter`, `QuestDemand`, `HostCommand`, `TimeThreshold`, `DistanceThreshold`), non-empty `scopeKeyPrefix`, `cooldownHours` >= 0, `maxGeneratedPerTrigger` >= 1, optional `targetSiteTemplateId` resolving to a template in the theme.
- Optional `defaultNameTableId`, `defaultFallbackSceneId`, `themeTags`, `schemaVersion`, and `migrations`.

Example excerpt (from `wilds-borderlands.json`):

```json
{
  "id": "wilds-borderlands",
  "name": "Wilds Borderlands",
  "description": "Temperate pine woods, grassy plains, river marshes, misty moorlands, and craggy highlands ready for procedural world generation.",
  "schemaVersion": 1,
  "themeTags": ["frontier", "borderlands", "temperate", "wilds"],
  "defaultFallbackSceneId": "frontier-camp",
  "terrainPalette": [
    { "symbol": ".", "terrainType": "Floor", "walkable": true, "elevationDelta": 0, "tags": ["open"] },
    { "symbol": "#", "terrainType": "Wall", "walkable": false, "elevationDelta": 10, "tags": ["stone", "blocking"] },
    { "symbol": "T", "terrainType": "Forest", "walkable": true, "elevationDelta": 0, "tags": ["cover", "woods"] },
    { "symbol": "~", "terrainType": "Water", "walkable": false, "elevationDelta": -5, "tags": ["stream"] },
    { "symbol": "=", "terrainType": "Road", "walkable": true, "elevationDelta": 0, "tags": ["paved", "route"] }
  ],
  "biomes": [
    {
      "id": "borderland-woods",
      "name": "Borderland Pine Woods",
      "travelSpeedModifier": 0.85,
      "hazardIds": ["extreme-cold"],
      "encounterTableIds": ["wilds-patrol", "wilds-beasts-low"],
      "terrainWeights": [
        { "symbol": ".", "weight": 45 },
        { "symbol": "T", "weight": 40 },
        { "symbol": "~", "weight": 10 },
        { "symbol": "=", "weight": 5 }
      ]
    }
  ],
  "budget": {
    "minLevel": 1,
    "maxLevel": 5,
    "maxChunkCount": 36,
    "maxSitesPerRegion": 5,
    "maxEncountersPerSite": 5,
    "maxTrapsPerSite": 4,
    "maxRetries": 6,
    "requireConnectivity": true,
    "requireSolvability": true,
    "requireSpawnSafety": true
  }
}
```

The excerpt shows only the palette entries and one biome used here; a real theme must define every symbol/site/template it references and should normally include the full palette and all site templates. Use the full file as the source of truth. Generation is deterministic from the world seed, theme/preset, options, generator version, and content fingerprint; untouched sites and chunks are realized lazily, while mutations, discoveries, quests, merchant stock, and name assignments persist in runtime overlays (ADR 0017 and ADR 0025). The master seed stays server-side and is never sent to clients; overland snapshots are fog-filtered.

### 7.4 Quest templates

[QuestTemplates](../Content/Campaigns/endless-frontier/QuestTemplates/frontier-apex-predator-bounty.json) define radiant quests:

- `category`: `Bounty`, `ClearSite`, `Fetch`, `Delivery`, `Escort`, `Defend`, `Investigation`, `Exploration`, `Crafting`, `FactionTask`, or `Custom`.
- `minLevel`/`maxLevel` (1-20, ordered), `weight` >= 1, optional `themeTags` and `worldgenThemeIds` (must resolve), `repeatable`, `cooldownHours` >= 0, optional positive `timeLimitHours`, and `expiryBehavior` (`None`, `Fail`, `Expire`, `Reassign`).
- `targetSelectors`: each has `slotId`, `targetKind` (`Monster`, `MonsterType`, `Npc`, `NpcTemplate`, `Item`, `Region`, `Poi`, `Site`, `Merchant`, `Faction`), and relevant id/type/CR/region/site-kind/NPC/item/merchant/faction filters, `canGenerateIfMissing`, and `fallbackSceneId`. Ids that reference content must resolve.
- `objectives`: `id`, `objectiveType` (`Kill`, `Clear`, `Collect`, `Visit`, `Deliver`, `Escort`, `Defend`, `Investigate`, `Survive`, `Craft`, `Talk`), `targetSlotId` matching a selector, `countMin`/`countMax` (non-negative, min <= max), `textTemplate`, optional `optional`, `descriptionTemplate`, and `craftingRecipeId`. `Deliver` objectives also require `deliveryItemId`, `deliveryQuantity` >= 1, `deliverySource` (`courier`, `craft`, `buy`, or `hunt`), and `deliveryGrantOnAccept`: `courier` pre-supplies/consumes cargo on accept/delivery; `craft`/`buy` require a matching recipe/merchant source; `hunt` requires a linked `Kill` objective and grants guaranteed quest cargo on that kill before delivery consumes it. Delivery targets prefer nearby merchants/NPCs within a generation distance budget; see ADR 0044/#133 and `docs/protocol-guide.md`/`GLOSSARY.md` for the cargo contract.
- `rewards`: `xpMin`/`xpMax`, `currencyCpMin`/`currencyCpMax`, `lootTableIds` (must resolve), `guaranteedItemIds`, `factionReputationChanges` (faction id must resolve), `unlockQuestTemplateIds`, and optional `effects`. Bounds must be ordered/non-negative and template references cannot form cycles.
- `titleTemplate` is required; `summaryTemplate`, `offerDialogueTemplate`, `completionDialogueTemplate`, `preconditions`, prerequisite/follow-up template ids, `nameTableId`, and versioned `migrations` are optional. Text templates use supported dynamic tokens; unsupported tokens fail domain validation.

### 7.5 Loot tables

[LootTables](../Content/Campaigns/endless-frontier/LootTables/boss-stronghold-treasure.json) describe weighted treasure:

- `scope`: `Individual`, `Hoard`, `Container`, `QuestReward`, `MerchantStock`, `Boss`, or `Custom`.
- `rollsMin`/`rollsMax` (non-negative, ordered), optional CR/level ranges (`minCr` <= `maxCr`, `minLevel` <= `maxLevel`), `rarityTier`, `themeTags`, `uniqueDrops`, `schemaVersion >= 1`, and `migrations`.
- `currencyRolls`: `denomination` (`Cp`, `Sp`, `Ep`, `Gp`, `Pp`), valid `diceNotation` (for example `5d6`), `chance` in [0, 1].
- `valuables`: unique `id`, `name`, category (`Gem`, `ArtObject`, `TradeGood`), `valueGp` >= 1, weight >= 1, and ordered quantities >= 1.
- `entries`: non-empty array of weighted entries (`weight` >= 1) with `entryKind`: `Item` (requires a known `itemId` and min quantity >= 1), `NestedTable` (requires a known `nestedLootTableId`; nested cycles are rejected), `Valuable` (requires a declared `valuableId`), or `Nothing`; optional `minLevel`/`maxLevel` ordered, `rarity`, `nameTableId` (must resolve), `condition`, and `generateName`.

### 7.6 NPC templates

[NpcTemplates](../Content/Campaigns/endless-frontier/NpcTemplates/frontier-commoner.json) define generated inhabitants:

- Required: `id`, `name`, `description`, `schemaVersion`, `role` (`Guard`, `Scout`, `Merchant`, `Innkeeper`, `Artisan`, `Scholar`, `Priest`, `Bandit`, `Adventurer`, `Noble`, `Commoner`, `GuildAgent`, `Fence`, `Custom`), `speciesIds` (at least one, all must resolve), `minLevel`/`maxLevel` (1-20, ordered), `defaultAttitude` (`Friendly`, `Indifferent`, `Hostile`).
- Optional: `classIds`, `backgroundIds`, `alignmentOptions`, `nameTableId`, `abilityMethod` (`StandardArray`, `PointBuy`, `Fixed`), `fixedAbilities` (required for `Fixed`; each score 1-30), `skillProficiencyIds`, `languageIds`, `featIds`, `spellIds`, `startingItemIds`, `lootTableId`, `currencyCpMin`/`currencyCpMax` (ordered, >= 0), `factionId`, `eligibleFactionCategories`/`eligibleFactionTags`, `dispositionTags`, `schedule` (`startHour`/`endHour` 0-23, non-empty `activity`/`locationTag`), `dialogueIds` (must resolve in Dialogues or DialogueArchetypes), `merchantId` (Merchants or MerchantArchetypes), `questTemplateIds`, `serviceIds`, `uniqueOverrideNpcId` (must exist in WorldStates NPCs), `exportableToModPack`, and `migrations`. Ambient frontier roles (`frontier-farmer`, `frontier-hunter`, `frontier-traveler`, `frontier-child`) ship with schedules and are placed in settlement/camp site templates (ADR 0042); runtime wandering is deferred to #143.

### 7.7 Name cultures and name tables

Name generation is culture-scoped and deterministic:

- [NameCultures](../Content/Campaigns/endless-frontier/NameCultures/barrow-keepers.json) select a seeded naming identity using optional `themeTags`, `anyBiomeIds`, `speciesIds`, `factionTags`, `weight`, `tags`, `isFallback`, and `version`. At least one culture in a populated campaign stack must set `isFallback: true`; referenced species and biome ids must resolve.
- [NameTables](../Content/Campaigns/endless-frontier/NameTables/barrow-keepers-dungeon.json) define generation pools and patterns:
  - `category`: `Person`, `Place`, `Settlement`, `Region`, `Faction`, `Dungeon`, `Item`, `Quest`, `Tavern`, or `Custom`.
  - `pools`: unique `poolId` values with non-empty `entries` of `{ "text": "...", "weight": >= 1 }`.
  - `patterns`: `pattern` using `{poolId}` tokens, `weight` >= 1, optional `minLength`/`maxLength` with min <= max. At least one pattern is required and each pattern must reference at least one defined pool.
  - `uniquenessPolicy`: `enforceUniqueWithinScope` (default true), `scope` (`Region`, `Campaign`, `Global`), `maxCollisionRetries` >= 0, optional `collisionSuffixPoolId` that must name a defined pool, `forbiddenNames`, and `titleCase`.
  - Optional filters `speciesIds`, `regionIds`, `factionIds`, `cultureIds` (must resolve to loaded content), `weight`, `schemaVersion`, and `migrations`.

Used names and assignments are persisted per world through the name-uniqueness snapshot so lazy realization, save/reload, and export do not change generated names.

### 7.8 Civics and populace archetypes

The built-in generator pack also supplies reusable archetypes for settlements and populace. Each populated archetype category must contain at least one record with `isFallback: true` so generation always has a valid deterministic fallback:

- **FactionArchetypes**: `category` (Guild, Order, Town, City, Region, Militia, MerchantLeague, Cult, CriminalOrganization, Tribe, Custom), `alignment`, `reputationScale`, optional `weight`, `tags`/`themeTags`/`anyBiomeIds`, `eligibleSettlementTiers`, `nameTableId`, `relationPreferences`, `affinities`, and required/excluded archetype ids. All references must resolve; self-requirements/self-exclusions are rejected.
- **JurisdictionArchetypes**: `wantedScale`, `decayPolicy`, `witnessRules`, `trialProcedure`, and optional `lawPolicy`, `authorities`, `contrabandRules`, `namePattern`, legal status defaults/multipliers, eligibility filters, and `affinities`. Authority monster/fallback-monster ids, contraband crime ids, faction archetype filters, and affinity targets must resolve.
- **EconomyArchetypes**: optional `basePolicyId` (must resolve), `settings` deltas, `reputationPriceModifiers` (tier ids must exist), `attitudePriceModifiers`, `priceModifiers`, `affinities`, eligibility filters, and tags.
- **MerchantArchetypes**: `merchantType`, `wealth`, `tradePolicy`, optional `themeTags`, `anyBiomeIds`, settlement/danger tier bounds, faction/economy filters, `npcTemplateIds`, `specializations`, `restockSchedule`, `operatingHours`, `haggling`, `fence`, `stockEntries` (items must resolve; unique entry ids; ordered quantities; weight >= 1; valid tier bounds), `stockProfiles` (ordered roll ranges; allowed/excluded item ids and loot table refs must resolve), `serviceIds`, `recipeIds`, `priceModifiers`, and `affinities`.
- **DialogueArchetypes**: a full dialogue graph (`entryNodeId`, `nodes`, choices) with speaker/text templates, optional `tags`/`themeTags`/`anyBiomeIds`, eligibility filters, `entryConditions`, effects, and quest-template filters. Choices need `nextNodeId`, `skillCheck`, or `endsDialogue: true`; skill and quest template references must resolve; only supported dynamic tokens are allowed.

### 7.9 World Creation Settings

Procedural lobbies expose nested `WorldCreationSettings` (protocol `WorldCreationSettingsMessage`, persisted in save metadata and shown in the lobby summary). Hosts edit world setup in the TUI World Setup screen (Solo) or lobby world setup (Full co-op); edits are staged as a draft and preserve unrelated lobby settings until applied.

| Setting | Default / range | Behavior |
|---------|-----------------|----------|
| Campaign/generator pack | Server default (`endless-frontier` for new lobbies when registered) | Must be an installed Campaign/Generator Pack |
| Mod load order | Empty (`None`) | Ordered compatible Mod ids; at least one may apply; applied after the pack |
| World name | Blank (auto-generated); max 80 characters | Player-facing name used in UI and export |
| Worldgen theme | First `worldgenThemeIds` entry | Must be declared by the selected Generator Pack when it declares themes |
| Worldgen preset | None (`Custom`) | Must be one of the pack's presets when non-empty; selecting a preset prefills theme and fixed seed, but name/size/options/mods stay editable |
| World seed | Blank (server rolls random); explicit unsigned 64-bit integer | Explicit seeds are visible to lobby members; preset fixed seed prefills the field |
| World size | `1` Medium (`16x16` Small @6 mi/tile, `32x32` Medium @6, `64x64` Large @5, `128x128` ExtraLarge @4, `256x256` Giant @3) | Default faction count by size: Small 3, Medium 4, Large 6, ExtraLarge 8, Giant 10 |
| `Options` | Omitted when all defaults | Optional per-field overrides for the sliders below; null fields use defaults |

`WorldGenerationOptions` defaults and valid bounds (clamped/normalized by validation):

| Option | Default | Range |
|--------|---------|-------|
| `WaterCoverage` | 0.20 | 0.00-0.70 |
| `TemperatureBias` | 0.0 | -1.0 to 1.0 |
| `MoistureBias` | 0.0 | -1.0 to 1.0 |
| `Ruggedness` | 0.45 | 0.0-1.0 |
| `RiverDensity` | 0.40 | 0.0-1.0 |
| `SettlementDensity` | 0.50 | 0.0-1.0 |
| `SiteDensity` | 0.50 | 0.0-1.0 |
| `RoadDensity` | 0.60 | 0.0-1.0 |
| `MonsterAbundance` | 0.50 | 0.0-1.0 |
| `WildlifeAbundance` | 0.50 | 0.0-1.0 |
| `HazardIntensity` | 0.50 | 0.0-1.0 |
| `MaxDangerTier` | 5 | 1-20 |
| `MultiClimateWorld` | `true` | Boolean; blends biomes across loaded themes by climate when on |
| `FactionCount` | `null` (size default) | 2-12 override; clamped/normalized |

### 7.10 Deterministic Generated World Export

Any procedural world (active session or saved slot) can be materialized into a standalone authored Campaign `.3drpgpack`:

- The pure `Engine.Core.Content.ProceduralWorldExporter` takes a `ProceduralWorldExportRequest` (persisted `ProceduralWorldState`, composed `GameContent`, world name, optional pack id/version/source Generator Pack id) and emits **byte-for-byte deterministic** archive bytes via sorted ZIP entries, fixed timestamps, and stable JSON serialization. It returns a manifest, pack id, lowercase SHA-256 `ArchiveHash`, counts (scenes, factions, jurisdictions, economy policies, merchants, dialogues, world NPCs, encounter tables), warnings, and errors.
- The archive contains `pack.json` (authored Campaign, tagged `generated-world`/`procedural-export`/theme id, dependency `base-srd`, `generatedWorldOrigin` provenance), generated `Scenes/`, `Factions/`, `Jurisdictions/`, `EconomyPolicies/`, `Merchants/`, `Dialogues/` (sanitized), referenced `EncounterTables/`, and a synthesized `WorldStates/` catalog for generated NPCs and effect declarations.
- `Engine.Server` owns orchestration: active-session export requires the host and a procedural world; saved export reads without mutating the save; source cannot combine `GameId` and `SaveId`; `PackId` is 1-64 lowercase ASCII letters/digits/hyphens starting alphanumeric; `PackVersion` is SemVer; `FileName` is a plain filename inside `<data-dir>/exports` with `.3drpgpack` appended if omitted, max 180 chars, and `Overwrite` controls replacement (`already_exists` otherwise). Writes are atomic; `InstallInPackRegistry: true` imports the produced archive after writing and reports install success/failure separately.
- TUI: **Campaigns & Mods -> Pack Manager -> Export Procedural World** or the in-game **Export** action (not during combat). Choose the active session or a procedural save, optionally customize pack id/version/file name, choose whether to install into the Pack Registry, confirm overwrite if prompted, then inspect the export summary and save a local copy if desired.
- Editing the exported pack: unzip the `.3drpgpack`, edit the JSON under a valid campaign copy (keep `pack.json` `worldMode: "authored"` and provenance intact if you want to retain history), validate with `ContentPipeline`, and re-pack or import. The exported pack is a normal authored Campaign; it can be loaded directly, extended with Mods, or used as a starting point for a hand-authored campaign.

The wire contract for export (`ExportProceduralWorldRequest` / `ExportProceduralWorldResponse` and all error codes) is documented in [docs/protocol-guide.md](protocol-guide.md) Section 6.4.

## 8. Mod Development Workflows and Tooling Status

This section separates workflows that work today from designs recorded in ADRs but not yet implemented. Do not assume a planned feature exists because an ADR or GLOSSARY term describes it.

### 8.1 What works today

| Capability | Status | How to use |
|------------|--------|------------|
| JSON Schema + manifest + Base/Campaign validation and compile | Implemented | Run `ContentPipeline` release or `--dev` validation-only command ([Section 6.2](#62-validate-and-compile-with-contentpipeline)) |
| Loose JSON packs, `.3drpgpack` raw/compiled archives, archive safety checks | Implemented | `ContentPackLoader`, `PackRegistry`, server `--content`/`--packs` |
| Load-order composition, overrides/removals, compatibility filtering, composition cache, load-order fingerprint | Implemented | `PackRegistry.ResolveAndCompose`, `ValidateLoadOrderRequest`, lobby composition |
| Pack Manager import/uninstall and generated world export | Implemented | TUI **Campaigns & Mods**, `ImportContentPackRequest`, `UninstallContentPackRequest`, `ExportProceduralWorldRequest` ([Section 4.4](#44-pack-manager-and-world-export-in-the-tui), [Section 7.10](#710-deterministic-generated-world-export)) |
| Deterministic procedural world export | Implemented | `ProceduralWorldExporter`, TUI export action, protocol export |
| Loader reload API | Implemented, not wired to server | `IContentLoader.ReloadAsync` / `ContentReloaded` and `JsonContentLoader` exist for programmatic hosts; `Engine.Server` does not yet expose a reload command or watcher, so restart/re-import to pick up changes |
| `ContentPipeline --dev` validation-only mode | Implemented (no watcher) | Skips MessagePack/archive output; validates schemas and Base/Campaign composition; it does not hot-reload a running session |
| Mod Tool (`Tools.ModTool`) | Shell only | Project has no executable CLI/UI yet; tracked by #18 |

Example iteration loop today:

1. Edit JSON under `Content/Mods/<id>/` (or a user pack directory).
2. Run `dotnet build RPGEngine.slnx -c Release` if you changed code, and run the `ContentPipeline` release or `--dev` command; fix all reported schema/cross-reference/domain errors.
3. For Mod stacks, validate in the TUI lobby or via `ValidateLoadOrderRequest`/a test; then test the actual gameplay flow (for example pick the Mod in **World Setup -> Customize World**, start a world, or import the archive).
4. Package the release `ContentPipeline` archive and share/import it; refresh the server/registry after manual file changes.

### 8.2 Planned/dev-only workflows (ADR 0022 and ADR 0023)

The following are accepted architectural designs and are **not implemented in `Engine.Server`, `UI.TUI`, or the protocol today**:

- **Developer console modes and command platform (ADR 0022)**: `--console=off|readonly|on|dev` / `--dev-mode` gates, typed command catalog, `ConsoleCommandRequest`/`ConsoleCommandResponse`, permission roles (`ServerAdmin`, `ModToolAdmin`, `Host`, `DevPlaytestCreator`, `Player`), audit logs, confirmations, and `/generate`/`/inspect`/state-adjacent commands. No console service, console protocol DTOs, startup gate, or TUI console (`~`) exist in the current codebase.
- **Playtest Sessions, isolated test saves, transactional Hot Reload, Live Reconciliation, and Live Editing/EditBatch (ADR 0023)**: `StartPlaytestSession`, `ReloadContent`, `PreviewEditBatch`/`ApplyEditBatch`/`RevertEditBatch`, `GetEditHistory`, `ExportEdits`, `GetContentDiagnostics`, playtest invites, edit-batch validation/undo, and dev test-save isolation are design-only. `EditBatch` is not currently a type or protocol message in the repository.
- **Mod Tool editor and remote admin UI (ADR 0023, #18)**: `Tools.ModTool` remains a non-executable shell project; scene/entity/NPC/quest/dialogue editors, remote admin tokens, and clone-as-new/revert-to-base UI described in ADR 0024/0023 are planned.
- **Export of live edits to mod packs (ADR 0023)**: implemented export today is only the deterministic procedural world export in [Section 7.10](#710-deterministic-generated-world-export); exporting arbitrary live `EditBatch` edits is planned.

When these features land, this guide and the relevant sections of `GLOSSARY.md`, `docs/cli-reference.md`, and the ADRs should be updated together. In particular, ADR 0024's Mod Tool UX defaults ("Clone as New ID" with explicit override opt-in and "Revert to Base") are not yet available in a UI and remain manual JSON/CLI operations today.

### 8.3 Related development commands

- `Engine.Server --content <path>` points the server at a different built-in `Content/` root (for example a staging copy with your pack added under `Mods/`).
- `Engine.Server --packs <path>` points the registry at a custom user packs directory; `UI.TUI` reads the same server paths from the `ListContentPacksResponse` diagnostics.
- `Engine.Server --help` and `UI.TUI --help` show the currently supported flags; the authoritative list is [docs/cli-reference.md](cli-reference.md). `Engine.Server` has no `--dev` or console flag yet; only the flags in that reference are accepted.

## 9. Verification and Maintenance

### 9.1 Commands to run when authoring or changing content

```bash
# 1. Build the solution (Release; analyzers and StyleCop are warnings-as-errors)
dotnet build RPGEngine.slnx -c Release

# 2. Validate and compile all built-in packs (repeat with --dev for validation-only)
dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled
dotnet run --project ContentPipeline/ContentPipeline.csproj -c Release -- Content Content/Compiled --dev

# 3. Run tests (includes the example Mod's full composition test in Engine.Core.Tests)
dotnet test RPGEngine.slnx -c Release --collect:"XPlat Code Coverage" --results-directory TestResults
pwsh ./scripts/check-coverage.ps1 -ResultsDirectory TestResults -PackageName Engine.Core -MinLineCoveragePercent 75

# 4. Verify documentation structure, links, anchors, tables, and protocol-guide drift
pwsh ./scripts/verify-protocol-docs.ps1

# 5. Check Git hygiene for whitespace errors
git diff --check
```

The example Mod test is `Engine.Core.Tests/ContentPackLoaderTests.BuiltInExampleMod_ComposesOverBaseInAuthoredAndProceduralWorlds`: it discovers the built-in example pack, composes it with `base-srd` plus each built-in campaign with domain validation enabled, checks the added item and torch override, and asserts the override warning. The example pack is also schema-validated and compiled by the `Validate and compile content` step in CI on Windows, Ubuntu, and macOS.

### 9.2 Keeping this guide and content in sync

- When a JSON schema or content type changes, update `Content/Schemas/`, the affected content, the tables in [Section 5](#5-content-type-and-json-schema-reference), and any manifest reference in [Section 3](#3-pack-manifest-reference). If the change introduces a rule authors must follow, update the relevant ADR and [GLOSSARY.md](../GLOSSARY.md).
- When adding or changing a built-in pack or example, keep `Content/Mods/example-hearthfire-charm/` and its test in sync; run `ContentPipeline` both with and without `--dev`.
- When adding or changing protocol-visible pack/load-order/export behavior, update [docs/protocol-guide.md](protocol-guide.md), the relevant ADR (particularly ADR 0006/0024/0025), and `GLOSSARY.md`, then run `scripts/verify-protocol-docs.ps1` (it verifies DTO/enum/matrix/handshake contracts and this guide's structure/links).
- When #18 or ADR 0022/0023 tooling lands, replace the corresponding rows in [Section 8](#8-mod-development-workflows-and-tooling-status) with implemented workflows and update the development command references; keep the status distinction explicit until then.
- Narrative behavior (defaults, error codes, explainers, examples) is not fully machine-checked by `verify-protocol-docs.ps1`; review this guide manually whenever those behaviors change. Schema/required-field tables are backed by `Content/Schemas/` and the pipeline tests; the verifier checks Markdown structure, anchors, links, tables, trailing whitespace, and top-level protocol/doc contracts.

## 10. Related Documentation

- [README.md](../README.md) - project overview, quick start, Content Pipeline commands, documentation index
- [GLOSSARY.md](../GLOSSARY.md) - canonical domain and authoring terminology
- [docs/protocol-guide.md](protocol-guide.md) - language-agnostic wire/client protocol, content-pack protocol requests, and load-order/export contracts
- [docs/cli-reference.md](cli-reference.md) - complete CLI reference for `Engine.Server`, `UI.TUI`, `ContentPipeline`, and `SRDExtractor`
- [docs/adr/README.md](adr/README.md) - Architecture Decision Records index
- [ADR 0017](adr/0017-procedural-content-generation-architecture.md) - procedural generation architecture and deterministic seeds
- [ADR 0022](adr/0022-developer-console-admin-commands-architecture.md) and [ADR 0023](adr/0023-mod-playtest-live-world-editing-architecture.md) - planned console/playtest/live-editing designs
- [ADR 0024](adr/0024-campaigns-content-layering-and-save-lifecycle.md) - Content Pack layering, overrides, save binding, and user pack paths
- [ADR 0025](adr/0025-procedural-world-runtime-state-lazy-realization-and-export.md) - procedural runtime state, lazy realization, and deterministic export
- [CONTRIBUTING.md](../CONTRIBUTING.md) - coding standards, PR workflow, and Content Pipeline contribution steps
- [DEPENDENCIES.md](../DEPENDENCIES.md) - dependency and license inventory
- [docs/release-notes-template.md](release-notes-template.md) - release notes template

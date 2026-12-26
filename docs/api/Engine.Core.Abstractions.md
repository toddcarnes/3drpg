# Engine.Core.Abstractions API

[Back to Engine API Reference](README.md)

Generated from XML documentation in `Engine.Core.xml`. Do not edit by hand.

## Types

- [`ContentVersion`](#contentversion) - public sealed record
- [`GameContent`](#gamecontent) - public sealed record
- [`IContentLoader`](#icontentloader) - interface

## `ContentVersion`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<ContentVersion>`

Content version for compatibility checking.

### Constructors

#### `public ContentVersion(int Major, int Minor, int Patch, string Hash)`

Content version for compatibility checking.

### Properties

#### `public string Hash { get; init; }`

#### `public int Major { get; init; }`

#### `public int Minor { get; init; }`

#### `public int Patch { get; init; }`

### Methods

#### `public bool IsCompatibleWith(ContentVersion other)`

Checks if this version is compatible with another.

**Parameters:**

- `other` (`ContentVersion`): Other version.

**Returns:** True if compatible.

## `GameContent`

- **Assembly:** `Engine.Core`
- **Kind:** `public sealed record`
- **Implements:** `IEquatable<GameContent>`

Complete game content loaded from data files.

### Constructors

#### `public GameContent()`

### Properties

#### `public IReadOnlyDictionary<string, BackgroundDefinition> Backgrounds { get; init; }`

Background definitions.

#### `public IReadOnlyDictionary<string, ClassDefinition> Classes { get; init; }`

Class definitions.

#### `public IReadOnlyDictionary<string, ConditionDefinition> Conditions { get; init; }`

Condition definitions.

#### `public IReadOnlyDictionary<string, CraftingRecipeDefinition> CraftingRecipes { get; init; }`

Crafting recipe and merchant special order/commission definitions.

#### `public IReadOnlyDictionary<string, CrimeDefinition> Crimes { get; init; }`

Crime definitions (categories, severity, aggravators, justifications, repeat policies, penalties).

#### `public IReadOnlyDictionary<string, DialogueArchetypeDefinition> DialogueArchetypes { get; init; }`

Procedural dialogue archetype definitions instantiated per generated NPC by PopulaceGenerator.

#### `public IReadOnlyDictionary<string, DialogueDefinition> Dialogues { get; init; }`

Dialogue graph definitions.

#### `public IReadOnlyDictionary<string, EconomyArchetypeDefinition> EconomyArchetypes { get; init; }`

Procedural economy archetype definitions instantiated per settlement by CivicsGenerator.

#### `public IReadOnlyDictionary<string, EconomyPolicyDefinition> EconomyPolicies { get; init; }`

Economy policy and pricing table definitions (SRD baselines, spellcasting tables, reputation/attitude/regional modifiers).

#### `public IReadOnlyDictionary<string, EncounterTableDefinition> EncounterTables { get; init; }`

Encounter table definitions.

#### `public IReadOnlyDictionary<string, FactionArchetypeDefinition> FactionArchetypes { get; init; }`

Procedural faction archetype definitions instantiated into local world factions by CivicsGenerator.

#### `public IReadOnlyDictionary<string, FactionDefinition> Factions { get; init; }`

Faction and guild definitions (reputation scales, memberships, ranks, relations, services, deeds).

#### `public IReadOnlyDictionary<string, FeatDefinition> Feats { get; init; }`

Feat definitions.

#### `public IReadOnlyDictionary<string, HazardDefinition> Hazards { get; init; }`

Environmental hazard definitions.

#### `public IReadOnlyDictionary<string, ItemDefinition> Items { get; init; }`

Item definitions.

#### `public IReadOnlyDictionary<string, JurisdictionArchetypeDefinition> JurisdictionArchetypes { get; init; }`

Procedural jurisdiction archetype definitions instantiated per settlement by CivicsGenerator.

#### `public IReadOnlyDictionary<string, JurisdictionDefinition> Jurisdictions { get; init; }`

Jurisdiction and legal code definitions (wanted scales, laws, contraband, witnesses, authorities, prisons, trials).

#### `public IReadOnlyDictionary<string, LanguageDefinition> Languages { get; init; }`

Language definitions (SRD Standard and Rare languages plus custom mod languages).

#### `public IReadOnlyDictionary<string, LightSourceDefinition> LightSources { get; init; }`

Light source definitions.

#### `public DateTime LoadedAt { get; init; }`

When content was loaded.

#### `public IReadOnlyDictionary<string, LocalizationTableDefinition> Localizations { get; init; }`

Localization text table definitions.

#### `public IReadOnlyDictionary<string, LootTableDefinition> LootTables { get; init; }`

Procedural loot and treasure table definitions (currency rolls, gems/art objects, weighted item and nested table drops).

#### `public IReadOnlyDictionary<string, MerchantArchetypeDefinition> MerchantArchetypes { get; init; }`

Procedural merchant archetype definitions instantiated per settlement by PopulaceGenerator.

#### `public IReadOnlyDictionary<string, MerchantDefinition> Merchants { get; init; }`

Merchant and shop definitions (stock tables, restock schedules, wealth, trade/haggle policies, fences).

#### `public IReadOnlyDictionary<string, MonsterDefinition> Monsters { get; init; }`

Monster definitions.

#### `public IReadOnlyDictionary<string, NameCultureDefinition> NameCultures { get; init; }`

Procedural name culture definitions selected as seeded rosters per generated world.

#### `public IReadOnlyDictionary<string, NameTableDefinition> NameTables { get; init; }`

Procedural name generator table definitions (syllable/word pools, patterns, uniqueness and collision policies).

#### `public IReadOnlyDictionary<string, NpcTemplateDefinition> NpcTemplates { get; init; }`

Procedural NPC template definitions (roles, species/class/background pools, equipment, schedules, faction/dialogue hooks).

#### `public IReadOnlyDictionary<string, QuestTemplateDefinition> QuestTemplates { get; init; }`

Procedural radiant quest template definitions (target selectors, objectives, rewards, chains, preconditions).

#### `public IReadOnlyDictionary<string, QuestDefinition> Quests { get; init; }`

Quest graph definitions.

#### `public IReadOnlyDictionary<string, SceneDefinition> Scenes { get; init; }`

Scene definitions.

#### `public IReadOnlyDictionary<string, ServiceDefinition> Services { get; init; }`

Service definitions (SRD spellcasting, hirelings, lodging, repairs, healing, identification, training, guild services).

#### `public IReadOnlyDictionary<string, SkillDefinition> Skills { get; init; }`

Skill definitions (18 built-in SRD skills plus custom mod skills).

#### `public IReadOnlyDictionary<string, SpeciesDefinition> Species { get; init; }`

Species definitions.

#### `public IReadOnlyDictionary<string, SpellDefinition> Spells { get; init; }`

Spell definitions.

#### `public IReadOnlyDictionary<string, TrapDefinition> Traps { get; init; }`

Trap definitions.

#### `public ContentVersion Version { get; init; }`

Content version.

#### `public IReadOnlyDictionary<string, WorldStateCatalogDefinition> WorldStates { get; init; }`

World-state catalog definitions (typed flags, counters, variables, factions, NPCs, regions, migrations).

#### `public IReadOnlyDictionary<string, WorldgenThemeDefinition> WorldgenThemes { get; init; }`

Procedural worldgen theme definitions (terrain palettes, biomes, regions, site templates, budgets, triggers).

## `IContentLoader`

- **Assembly:** `Engine.Core`
- **Kind:** `interface`

Abstraction for loading game content (classes, species, spells, items, etc.) Implementation: `JsonContentLoader` (multi-pack or legacy JSON content root).

### Methods

#### `public abstract Task<GameContent> LoadAsync(CancellationToken cancellationToken)`

Load all content from the content directory.

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** Game content.

#### `public abstract Task ReloadAsync(CancellationToken cancellationToken)`

Reload content (for hot-reload in dev mode).

**Parameters:**

- `cancellationToken` (`CancellationToken`): Cancellation token.

**Returns:** A task representing the reload operation.

### Events

#### `public event Action<GameContent> ContentReloaded`

Event fired when content is reloaded.


// <copyright file="IContentLoader.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Abstractions;

using Engine.Core.Content;

/// <summary>
/// Abstraction for loading game content (classes, species, spells, items, etc.)
/// Implementation: <see cref="JsonContentLoader"/> (multi-pack or legacy JSON content root).
/// </summary>
public interface IContentLoader
{
    /// <summary>
    /// Load all content from the content directory.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Game content.</returns>
    Task<GameContent> LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reload content (for hot-reload in dev mode).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the reload operation.</returns>
    Task ReloadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Event fired when content is reloaded.
    /// </summary>
    event Action<GameContent>? ContentReloaded;
}

/// <summary>
/// Complete game content loaded from data files.
/// </summary>
public sealed record GameContent
{
    /// <summary>Class definitions.</summary>
    public required IReadOnlyDictionary<string, ClassDefinition> Classes { get; init; }

    /// <summary>Species definitions.</summary>
    public required IReadOnlyDictionary<string, SpeciesDefinition> Species { get; init; }

    /// <summary>Spell definitions.</summary>
    public required IReadOnlyDictionary<string, SpellDefinition> Spells { get; init; }

    /// <summary>Item definitions.</summary>
    public required IReadOnlyDictionary<string, ItemDefinition> Items { get; init; }

    /// <summary>Monster definitions.</summary>
    public required IReadOnlyDictionary<string, MonsterDefinition> Monsters { get; init; }

    /// <summary>Background definitions.</summary>
    public required IReadOnlyDictionary<string, BackgroundDefinition> Backgrounds { get; init; }

    /// <summary>Feat definitions.</summary>
    public required IReadOnlyDictionary<string, FeatDefinition> Feats { get; init; }

    /// <summary>Skill definitions (18 built-in SRD skills plus custom mod skills).</summary>
    public required IReadOnlyDictionary<string, Engine.Core.Rules.SkillDefinition> Skills { get; init; }

    /// <summary>Language definitions (SRD Standard and Rare languages plus custom mod languages).</summary>
    public required IReadOnlyDictionary<string, LanguageDefinition> Languages { get; init; }

    /// <summary>Condition definitions.</summary>
    public required IReadOnlyDictionary<string, ConditionDefinition> Conditions { get; init; }

    /// <summary>Scene definitions.</summary>
    public required IReadOnlyDictionary<string, SceneDefinition> Scenes { get; init; }

    /// <summary>Light source definitions.</summary>
    public required IReadOnlyDictionary<string, LightSourceDefinition> LightSources { get; init; }

    /// <summary>Trap definitions.</summary>
    public required IReadOnlyDictionary<string, TrapDefinition> Traps { get; init; }

    /// <summary>Encounter table definitions.</summary>
    public required IReadOnlyDictionary<string, EncounterTableDefinition> EncounterTables { get; init; }

    /// <summary>Environmental hazard definitions.</summary>
    public required IReadOnlyDictionary<string, HazardDefinition> Hazards { get; init; }

    /// <summary>World-state catalog definitions (typed flags, counters, variables, factions, NPCs, regions, migrations).</summary>
    public IReadOnlyDictionary<string, WorldStateCatalogDefinition> WorldStates { get; init; } = new Dictionary<string, WorldStateCatalogDefinition>();

    /// <summary>Dialogue graph definitions.</summary>
    public IReadOnlyDictionary<string, DialogueDefinition> Dialogues { get; init; } = new Dictionary<string, DialogueDefinition>();

    /// <summary>Quest graph definitions.</summary>
    public IReadOnlyDictionary<string, QuestDefinition> Quests { get; init; } = new Dictionary<string, QuestDefinition>();

    /// <summary>Localization text table definitions.</summary>
    public IReadOnlyDictionary<string, LocalizationTableDefinition> Localizations { get; init; } = new Dictionary<string, LocalizationTableDefinition>();

    /// <summary>Faction and guild definitions (reputation scales, memberships, ranks, relations, services, deeds).</summary>
    public IReadOnlyDictionary<string, FactionDefinition> Factions { get; init; } = new Dictionary<string, FactionDefinition>();

    /// <summary>Crime definitions (categories, severity, aggravators, justifications, repeat policies, penalties).</summary>
    public IReadOnlyDictionary<string, CrimeDefinition> Crimes { get; init; } = new Dictionary<string, CrimeDefinition>();

    /// <summary>Jurisdiction and legal code definitions (wanted scales, laws, contraband, witnesses, authorities, prisons, trials).</summary>
    public IReadOnlyDictionary<string, JurisdictionDefinition> Jurisdictions { get; init; } = new Dictionary<string, JurisdictionDefinition>();

    /// <summary>Merchant and shop definitions (stock tables, restock schedules, wealth, trade/haggle policies, fences).</summary>
    public IReadOnlyDictionary<string, MerchantDefinition> Merchants { get; init; } = new Dictionary<string, MerchantDefinition>();

    /// <summary>Service definitions (SRD spellcasting, hirelings, lodging, repairs, healing, identification, training, guild services).</summary>
    public IReadOnlyDictionary<string, ServiceDefinition> Services { get; init; } = new Dictionary<string, ServiceDefinition>();

    /// <summary>Crafting recipe and merchant special order/commission definitions.</summary>
    public IReadOnlyDictionary<string, CraftingRecipeDefinition> CraftingRecipes { get; init; } = new Dictionary<string, CraftingRecipeDefinition>();

    /// <summary>Economy policy and pricing table definitions (SRD baselines, spellcasting tables, reputation/attitude/regional modifiers).</summary>
    public IReadOnlyDictionary<string, EconomyPolicyDefinition> EconomyPolicies { get; init; } = new Dictionary<string, EconomyPolicyDefinition>();

    /// <summary>Procedural worldgen theme definitions (terrain palettes, biomes, regions, site templates, budgets, triggers).</summary>
    public IReadOnlyDictionary<string, WorldgenThemeDefinition> WorldgenThemes { get; init; } = new Dictionary<string, WorldgenThemeDefinition>();

    /// <summary>Procedural radiant quest template definitions (target selectors, objectives, rewards, chains, preconditions).</summary>
    public IReadOnlyDictionary<string, QuestTemplateDefinition> QuestTemplates { get; init; } = new Dictionary<string, QuestTemplateDefinition>();

    /// <summary>Procedural loot and treasure table definitions (currency rolls, gems/art objects, weighted item and nested table drops).</summary>
    public IReadOnlyDictionary<string, LootTableDefinition> LootTables { get; init; } = new Dictionary<string, LootTableDefinition>();

    /// <summary>Procedural NPC template definitions (roles, species/class/background pools, equipment, schedules, faction/dialogue hooks).</summary>
    public IReadOnlyDictionary<string, NpcTemplateDefinition> NpcTemplates { get; init; } = new Dictionary<string, NpcTemplateDefinition>();

    /// <summary>Procedural name generator table definitions (syllable/word pools, patterns, uniqueness and collision policies).</summary>
    public IReadOnlyDictionary<string, NameTableDefinition> NameTables { get; init; } = new Dictionary<string, NameTableDefinition>();

    /// <summary>Procedural name culture definitions selected as seeded rosters per generated world.</summary>
    public IReadOnlyDictionary<string, NameCultureDefinition> NameCultures { get; init; } = new Dictionary<string, NameCultureDefinition>();

    /// <summary>Procedural faction archetype definitions instantiated into local world factions by CivicsGenerator.</summary>
    public IReadOnlyDictionary<string, FactionArchetypeDefinition> FactionArchetypes { get; init; } = new Dictionary<string, FactionArchetypeDefinition>();

    /// <summary>Procedural jurisdiction archetype definitions instantiated per settlement by CivicsGenerator.</summary>
    public IReadOnlyDictionary<string, JurisdictionArchetypeDefinition> JurisdictionArchetypes { get; init; } = new Dictionary<string, JurisdictionArchetypeDefinition>();

    /// <summary>Procedural economy archetype definitions instantiated per settlement by CivicsGenerator.</summary>
    public IReadOnlyDictionary<string, EconomyArchetypeDefinition> EconomyArchetypes { get; init; } = new Dictionary<string, EconomyArchetypeDefinition>();

    /// <summary>Procedural merchant archetype definitions instantiated per settlement by PopulaceGenerator.</summary>
    public IReadOnlyDictionary<string, MerchantArchetypeDefinition> MerchantArchetypes { get; init; } = new Dictionary<string, MerchantArchetypeDefinition>();

    /// <summary>Procedural dialogue archetype definitions instantiated per generated NPC by PopulaceGenerator.</summary>
    public IReadOnlyDictionary<string, DialogueArchetypeDefinition> DialogueArchetypes { get; init; } = new Dictionary<string, DialogueArchetypeDefinition>();

    /// <summary>Content version.</summary>
    public required ContentVersion Version { get; init; }

    /// <summary>When content was loaded.</summary>
    public required DateTime LoadedAt { get; init; }
}

/// <summary>
/// Content version for compatibility checking.
/// </summary>
public sealed record ContentVersion(int Major, int Minor, int Patch, string Hash)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Major}.{Minor}.{Patch}-{Hash[..8]}";

    /// <summary>
    /// Checks if this version is compatible with another.
    /// </summary>
    /// <param name="other">Other version.</param>
    /// <returns>True if compatible.</returns>
    public bool IsCompatibleWith(ContentVersion other) => Major == other.Major;
}
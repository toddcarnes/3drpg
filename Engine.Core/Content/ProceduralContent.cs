// <copyright file="ProceduralContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

/// <summary>
/// Kind of procedural local site generated within a world region.
/// </summary>
public enum ProceduralSiteKind
{
    /// <summary>Multi-room dungeon complex.</summary>
    Dungeon,

    /// <summary>Town, village, or outpost settlement.</summary>
    Settlement,

    /// <summary>Natural cavern system.</summary>
    Cave,

    /// <summary>Ancient or ruined structure.</summary>
    Ruin,

    /// <summary>Temporary or frontier camp.</summary>
    Camp,

    /// <summary>Religious or arcane shrine.</summary>
    Shrine,

    /// <summary>Notable overland landmark.</summary>
    Landmark,

    /// <summary>Custom mod-defined site kind.</summary>
    Custom,
}

/// <summary>
/// Trigger condition that initiates deterministic procedural generation.
/// </summary>
public enum GenerationTriggerKind
{
    /// <summary>Initial world-base generation at campaign creation.</summary>
    CampaignInit,

    /// <summary>Lazy generation when entering an unrealized region.</summary>
    RegionEnter,

    /// <summary>Lazy generation when entering an unrealized local site.</summary>
    SiteEnter,

    /// <summary>On-demand generation when a radiant quest needs a target or location.</summary>
    QuestDemand,

    /// <summary>Explicit host or developer console trigger.</summary>
    HostCommand,

    /// <summary>Triggered after an in-game elapsed time threshold.</summary>
    TimeThreshold,

    /// <summary>Triggered after an overland distance threshold.</summary>
    DistanceThreshold,
}

/// <summary>
/// High-level radiant quest template category.
/// </summary>
public enum QuestTemplateCategory
{
    /// <summary>Hunt or defeat specific creatures.</summary>
    Bounty,

    /// <summary>Clear hostiles from a generated or hand-crafted site.</summary>
    ClearSite,

    /// <summary>Retrieve specific items or relics.</summary>
    Fetch,

    /// <summary>Deliver goods or messages to an NPC or settlement.</summary>
    Delivery,

    /// <summary>Escort an NPC safely along a route.</summary>
    Escort,

    /// <summary>Defend a site or NPC against waves or threats.</summary>
    Defend,

    /// <summary>Investigate clues, discoveries, or anomalies.</summary>
    Investigation,

    /// <summary>Explore and discover a region or point of interest.</summary>
    Exploration,

    /// <summary>Craft or commission an item via a crafting recipe.</summary>
    Crafting,

    /// <summary>Faction-sponsored assignment or contract.</summary>
    FactionTask,

    /// <summary>Custom mod-defined quest category.</summary>
    Custom,
}

/// <summary>
/// What happens when a timed radiant quest exceeds its time limit.
/// </summary>
public enum QuestExpiryBehavior
{
    /// <summary>No expiry behavior.</summary>
    None,

    /// <summary>Marks the quest as failed.</summary>
    Fail,

    /// <summary>Marks the quest as expired without failure penalties.</summary>
    Expire,

    /// <summary>Expires and allows re-offering/reassignment.</summary>
    Reassign,
}

/// <summary>
/// Target domain bound by a quest template selector.
/// </summary>
public enum QuestTargetKind
{
    /// <summary>Specific monster definition(s).</summary>
    Monster,

    /// <summary>Monsters matching a creature type or CR range.</summary>
    MonsterType,

    /// <summary>Hand-crafted NPC id from world state.</summary>
    Npc,

    /// <summary>Procedurally instantiated NPC template.</summary>
    NpcTemplate,

    /// <summary>Specific item definition(s).</summary>
    Item,

    /// <summary>Overland region.</summary>
    Region,

    /// <summary>Point of interest.</summary>
    Poi,

    /// <summary>Local dungeon/ruin/settlement site.</summary>
    Site,

    /// <summary>Merchant definition.</summary>
    Merchant,

    /// <summary>Faction or guild definition.</summary>
    Faction,
}

/// <summary>
/// Objective verb for radiant quest templates.
/// </summary>
public enum QuestTemplateObjectiveType
{
    /// <summary>Defeat target creatures.</summary>
    Kill,

    /// <summary>Clear all hostiles from a site.</summary>
    Clear,

    /// <summary>Acquire target items.</summary>
    Collect,

    /// <summary>Travel to and visit a region or site.</summary>
    Visit,

    /// <summary>Deliver an item to a target NPC or merchant.</summary>
    Deliver,

    /// <summary>Escort a target NPC.</summary>
    Escort,

    /// <summary>Defend a target NPC or location.</summary>
    Defend,

    /// <summary>Investigate a location or clue.</summary>
    Investigate,

    /// <summary>Survive for a duration or number of encounters.</summary>
    Survive,

    /// <summary>Craft a required item.</summary>
    Craft,

    /// <summary>Speak with a target NPC.</summary>
    Talk,
}

/// <summary>
/// Intended usage scope of a loot/treasure table.
/// </summary>
public enum LootTableScope
{
    /// <summary>Individual creature pocket loot.</summary>
    Individual,

    /// <summary>Multi-creature or dungeon treasure hoard.</summary>
    Hoard,

    /// <summary>Chest, crate, or container contents.</summary>
    Container,

    /// <summary>Quest completion bonus reward.</summary>
    QuestReward,

    /// <summary>Merchant rotating stock supplement.</summary>
    MerchantStock,

    /// <summary>Boss encounter reward table.</summary>
    Boss,

    /// <summary>Custom mod-defined loot scope.</summary>
    Custom,
}

/// <summary>
/// Standard SRD coin denomination.
/// </summary>
public enum CoinDenomination
{
    /// <summary>Copper pieces.</summary>
    Cp,

    /// <summary>Silver pieces.</summary>
    Sp,

    /// <summary>Electrum pieces.</summary>
    Ep,

    /// <summary>Gold pieces.</summary>
    Gp,

    /// <summary>Platinum pieces.</summary>
    Pp,
}

/// <summary>
/// Category of non-item valuable treasure.
/// </summary>
public enum LootValuableCategory
{
    /// <summary>Precious or semi-precious gemstone.</summary>
    Gem,

    /// <summary>Decorative or historical art object.</summary>
    ArtObject,

    /// <summary>Bulk trade good.</summary>
    TradeGood,
}

/// <summary>
/// Kind of entry in a loot table.
/// </summary>
public enum LootEntryKind
{
    /// <summary>Drops a concrete item definition.</summary>
    Item,

    /// <summary>Rolls on a nested loot table.</summary>
    NestedTable,

    /// <summary>Drops a gem, art object, or trade good from this table's valuables list.</summary>
    Valuable,

    /// <summary>Empty roll (no drop).</summary>
    Nothing,
}

/// <summary>
/// Functional role of a generated NPC template.
/// </summary>
public enum NpcTemplateRole
{
    /// <summary>Settlement or faction guard.</summary>
    Guard,

    /// <summary>Wilderness scout or ranger.</summary>
    Scout,

    /// <summary>Shopkeeper or trader.</summary>
    Merchant,

    /// <summary>Tavern or inn host.</summary>
    Innkeeper,

    /// <summary>Craftsperson or smith.</summary>
    Artisan,

    /// <summary>Sage or researcher.</summary>
    Scholar,

    /// <summary>Temple priest or healer.</summary>
    Priest,

    /// <summary>Hostile outlaw or raider.</summary>
    Bandit,

    /// <summary>Fellow adventurer or mercenary.</summary>
    Adventurer,

    /// <summary>Local noble or magistrate.</summary>
    Noble,

    /// <summary>Everyday townsfolk.</summary>
    Commoner,

    /// <summary>Faction or guild representative.</summary>
    GuildAgent,

    /// <summary>Black-market fence.</summary>
    Fence,

    /// <summary>Custom mod-defined role.</summary>
    Custom,
}

/// <summary>
/// Method used to generate ability scores for an NPC template.
/// </summary>
public enum NpcAbilityGenerationMethod
{
    /// <summary>SRD standard array (15, 14, 13, 12, 10, 8).</summary>
    StandardArray,

    /// <summary>SRD 27-point buy.</summary>
    PointBuy,

    /// <summary>Explicit fixed ability scores from the template.</summary>
    Fixed,
}

/// <summary>
/// Category of procedural name generator table.
/// </summary>
public enum NameTableCategory
{
    /// <summary>Personal / character names.</summary>
    Person,

    /// <summary>General geographic place names.</summary>
    Place,

    /// <summary>Settlement or town names.</summary>
    Settlement,

    /// <summary>Overland region names.</summary>
    Region,

    /// <summary>Faction or guild names.</summary>
    Faction,

    /// <summary>Dungeon or ruin names.</summary>
    Dungeon,

    /// <summary>Named magic or unique item names.</summary>
    Item,

    /// <summary>Dynamic radiant quest titles.</summary>
    Quest,

    /// <summary>Tavern or inn names.</summary>
    Tavern,

    /// <summary>Custom mod-defined name category.</summary>
    Custom,
}

/// <summary>
/// Scope across which generated names must remain unique.
/// </summary>
public enum NameUniquenessScope
{
    /// <summary>No uniqueness enforcement.</summary>
    None,

    /// <summary>Unique within the containing region.</summary>
    Region,

    /// <summary>Unique across the entire campaign.</summary>
    Campaign,

    /// <summary>Globally unique across all generated outputs.</summary>
    Global,
}

/// <summary>
/// Terrain tile palette entry for a worldgen theme.
/// </summary>
public sealed record TerrainPaletteEntry(
    string Symbol,
    string TerrainType,
    bool Walkable,
    int ElevationDelta = 0,
    string? LightSourceId = null,
    IReadOnlyList<string>? Tags = null);

/// <summary>
/// Weighted terrain symbol reference within a biome.
/// </summary>
public sealed record WeightedTerrainSymbol(string Symbol, int Weight);

/// <summary>
/// Biome configuration inside a worldgen theme.
/// </summary>
public sealed record BiomeDefinition(
    string Id,
    string Name,
    double TravelSpeedModifier,
    IReadOnlyList<WeightedTerrainSymbol> TerrainWeights,
    IReadOnlyList<string>? HazardIds = null,
    IReadOnlyList<string>? EncounterTableIds = null,
    IReadOnlyList<string>? WeatherTags = null);

/// <summary>
/// Overland region and chunk connectivity rules.
/// </summary>
public sealed record RegionGenerationRules(
    int ChunkWidth = 16,
    int ChunkHeight = 16,
    int MinRegions = 1,
    int MaxRegions = 4,
    int MinRoutesPerRegion = 1,
    int MaxRoutesPerRegion = 3,
    bool RequireWaypointConnectivity = true,
    bool AllowHandCraftedOverrides = true);

/// <summary>
/// Procedural site template (dungeon, settlement, ruin, cave, etc.).
/// </summary>
public sealed record SiteTemplate(
    string Id,
    string Name,
    ProceduralSiteKind SiteKind,
    int MinRooms,
    int MaxRooms,
    int MinRoomSize,
    int MaxRoomSize,
    int CorridorWidth = 1,
    int ElevationLayers = 1,
    bool AllowLockedDoors = true,
    bool AllowSecretDoors = true,
    IReadOnlyList<string>? BiomeIds = null,
    IReadOnlyList<string>? TrapIds = null,
    IReadOnlyList<string>? LightSourceIds = null,
    IReadOnlyList<string>? HazardIds = null,
    IReadOnlyList<string>? EncounterTableIds = null,
    IReadOnlyList<string>? LootTableIds = null,
    IReadOnlyList<string>? NpcTemplateIds = null,
    IReadOnlyList<string>? MerchantIds = null,
    string? NameTableId = null,
    string? FallbackSceneId = null);

/// <summary>
/// Density, difficulty, and retry budget for procedural worldgen.
/// </summary>
public sealed record GenerationBudget(
    int MinLevel,
    int MaxLevel,
    int MaxChunkCount,
    int MaxSitesPerRegion,
    int MaxEncountersPerSite,
    int MaxTrapsPerSite,
    int MaxRetries,
    bool RequireConnectivity = true,
    bool RequireSolvability = true,
    bool RequireSpawnSafety = true);

/// <summary>
/// Rule controlling when procedural generation triggers.
/// </summary>
public sealed record GenerationTriggerRule(
    string Id,
    GenerationTriggerKind TriggerKind,
    string ScopeKeyPrefix,
    int CooldownHours = 0,
    int MaxGeneratedPerTrigger = 1,
    string? TargetSiteTemplateId = null);

/// <summary>
/// Versioned migration record for worldgen themes.
/// </summary>
public sealed record WorldgenThemeMigration(
    int FromVersion,
    int ToVersion,
    string? Notes = null,
    IReadOnlyDictionary<string, string>? ThemeIdRemaps = null);

/// <summary>
/// Top-level worldgen theme definition for ProceduralRules.
/// </summary>
public sealed record WorldgenThemeDefinition(
    string Id,
    string Name,
    string Description,
    int SchemaVersion,
    IReadOnlyList<TerrainPaletteEntry> TerrainPalette,
    IReadOnlyList<BiomeDefinition> Biomes,
    IReadOnlyList<SiteTemplate> SiteTemplates,
    GenerationBudget Budget,
    IReadOnlyList<string>? ThemeTags = null,
    string? DefaultNameTableId = null,
    string? DefaultFallbackSceneId = null,
    RegionGenerationRules? RegionRules = null,
    IReadOnlyList<GenerationTriggerRule>? Triggers = null,
    IReadOnlyList<WorldgenThemeMigration>? Migrations = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Target selector binding a radiant quest slot to world entities or generated targets.
/// </summary>
public sealed record QuestTargetSelector(
    string SlotId,
    QuestTargetKind TargetKind,
    IReadOnlyList<string>? MonsterIds = null,
    IReadOnlyList<string>? MonsterTypes = null,
    double? MinCr = null,
    double? MaxCr = null,
    IReadOnlyList<string>? RegionIds = null,
    IReadOnlyList<ProceduralSiteKind>? SiteKinds = null,
    IReadOnlyList<string>? NpcIds = null,
    IReadOnlyList<string>? NpcTemplateIds = null,
    IReadOnlyList<string>? ItemIds = null,
    IReadOnlyList<string>? MerchantIds = null,
    IReadOnlyList<string>? FactionIds = null,
    bool CanGenerateIfMissing = false,
    string? FallbackSceneId = null);

/// <summary>
/// Objective entry inside a radiant quest template.
/// </summary>
public sealed record QuestTemplateObjective(
    string Id,
    QuestTemplateObjectiveType ObjectiveType,
    string TargetSlotId,
    int CountMin,
    int CountMax,
    string TextTemplate,
    bool Optional = false,
    string? DescriptionTemplate = null,
    string? CraftingRecipeId = null,
    string? DeliveryItemId = null,
    int DeliveryQuantity = 1,
    bool DeliveryGrantOnAccept = false,
    string? DeliverySource = null);

/// <summary>
/// Faction reputation change granted on radiant quest completion.
/// </summary>
public sealed record QuestTemplateFactionReputationDelta(string FactionId, int Delta);

/// <summary>
/// Structured reward bundle for a radiant quest template.
/// </summary>
public sealed record QuestTemplateReward(
    int XpMin = 0,
    int XpMax = 0,
    int CurrencyCpMin = 0,
    int CurrencyCpMax = 0,
    IReadOnlyList<string>? LootTableIds = null,
    IReadOnlyList<string>? GuaranteedItemIds = null,
    IReadOnlyList<QuestTemplateFactionReputationDelta>? FactionReputationChanges = null,
    IReadOnlyList<string>? UnlockQuestTemplateIds = null,
    IReadOnlyList<EffectAction>? Effects = null);

/// <summary>
/// Versioned migration record for quest templates.
/// </summary>
public sealed record QuestTemplateMigration(
    int FromVersion,
    int ToVersion,
    string? Notes = null,
    IReadOnlyDictionary<string, string>? TemplateIdRemaps = null);

/// <summary>
/// Top-level radiant quest template definition.
/// </summary>
public sealed record QuestTemplateDefinition(
    string Id,
    string Name,
    string Description,
    int SchemaVersion,
    QuestTemplateCategory Category,
    int MinLevel,
    int MaxLevel,
    int Weight,
    IReadOnlyList<QuestTargetSelector> TargetSelectors,
    IReadOnlyList<QuestTemplateObjective> Objectives,
    QuestTemplateReward Rewards,
    string TitleTemplate,
    IReadOnlyList<string>? ThemeTags = null,
    IReadOnlyList<string>? WorldgenThemeIds = null,
    bool Repeatable = false,
    int CooldownHours = 0,
    int? TimeLimitHours = null,
    QuestExpiryBehavior ExpiryBehavior = QuestExpiryBehavior.None,
    IReadOnlyList<ConditionExpression>? Preconditions = null,
    IReadOnlyList<string>? PrerequisiteQuestIds = null,
    IReadOnlyList<string>? PrerequisiteTemplateIds = null,
    IReadOnlyList<string>? FollowUpTemplateIds = null,
    string? SummaryTemplate = null,
    string? OfferDialogueTemplate = null,
    string? CompletionDialogueTemplate = null,
    string? NameTableId = null,
    IReadOnlyList<QuestTemplateMigration>? Migrations = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Currency roll specification inside a loot table.
/// </summary>
public sealed record LootCurrencyRoll(CoinDenomination Denomination, string DiceNotation, double Chance);

/// <summary>
/// Gem, art object, or trade good entry inside a loot table.
/// </summary>
public sealed record LootValuableEntry(
    string Id,
    string Name,
    LootValuableCategory Category,
    int ValueGp,
    int Weight,
    int MinQuantity,
    int MaxQuantity);

/// <summary>
/// Single weighted drop entry inside a loot table.
/// </summary>
public sealed record LootTableEntry(
    LootEntryKind EntryKind,
    int Weight,
    int MinQuantity,
    int MaxQuantity,
    string? ItemId = null,
    string? NestedLootTableId = null,
    string? ValuableId = null,
    int? MinLevel = null,
    int? MaxLevel = null,
    Rarity? Rarity = null,
    string? NameTableId = null,
    ConditionExpression? Condition = null,
    bool GenerateName = false);

/// <summary>
/// Versioned migration record for loot tables.
/// </summary>
public sealed record LootTableMigration(
    int FromVersion,
    int ToVersion,
    string? Notes = null,
    IReadOnlyDictionary<string, string>? TableIdRemaps = null);

/// <summary>
/// Top-level loot/treasure table definition.
/// </summary>
public sealed record LootTableDefinition(
    string Id,
    string Name,
    string Description,
    int SchemaVersion,
    LootTableScope Scope,
    int RollsMin,
    int RollsMax,
    IReadOnlyList<LootTableEntry> Entries,
    double? MinCr = null,
    double? MaxCr = null,
    int? MinLevel = null,
    int? MaxLevel = null,
    Rarity? RarityTier = null,
    IReadOnlyList<string>? ThemeTags = null,
    bool UniqueDrops = false,
    IReadOnlyList<LootCurrencyRoll>? CurrencyRolls = null,
    IReadOnlyList<LootValuableEntry>? Valuables = null,
    IReadOnlyList<LootTableMigration>? Migrations = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Fixed ability score block for NPC templates using Fixed generation.
/// </summary>
public sealed record FixedAbilityBlock(
    int Strength = 10,
    int Dexterity = 10,
    int Constitution = 10,
    int Intelligence = 10,
    int Wisdom = 10,
    int Charisma = 10);

/// <summary>
/// Daily schedule slot for a generated NPC.
/// </summary>
public sealed record NpcScheduleSlot(int StartHour, int EndHour, string Activity, string LocationTag);

/// <summary>
/// Versioned migration record for NPC templates.
/// </summary>
public sealed record NpcTemplateMigration(
    int FromVersion,
    int ToVersion,
    string? Notes = null,
    IReadOnlyDictionary<string, string>? TemplateIdRemaps = null);

/// <summary>
/// Top-level procedural NPC template definition.
/// </summary>
public sealed record NpcTemplateDefinition(
    string Id,
    string Name,
    string Description,
    int SchemaVersion,
    NpcTemplateRole Role,
    IReadOnlyList<string> SpeciesIds,
    int MinLevel,
    int MaxLevel,
    NpcAttitude DefaultAttitude,
    IReadOnlyList<string>? ClassIds = null,
    IReadOnlyList<string>? BackgroundIds = null,
    IReadOnlyList<string>? AlignmentOptions = null,
    string? NameTableId = null,
    NpcAbilityGenerationMethod AbilityMethod = NpcAbilityGenerationMethod.StandardArray,
    FixedAbilityBlock? FixedAbilities = null,
    IReadOnlyList<string>? SkillProficiencyIds = null,
    IReadOnlyList<string>? LanguageIds = null,
    IReadOnlyList<string>? FeatIds = null,
    IReadOnlyList<string>? SpellIds = null,
    IReadOnlyList<string>? StartingItemIds = null,
    string? LootTableId = null,
    int CurrencyCpMin = 0,
    int CurrencyCpMax = 0,
    string? FactionId = null,
    IReadOnlyList<string>? DispositionTags = null,
    IReadOnlyList<NpcScheduleSlot>? Schedule = null,
    IReadOnlyList<string>? DialogueIds = null,
    string? MerchantId = null,
    IReadOnlyList<string>? QuestTemplateIds = null,
    IReadOnlyList<string>? ServiceIds = null,
    bool ExportableToModPack = true,
    string? UniqueOverrideNpcId = null,
    IReadOnlyList<NpcTemplateMigration>? Migrations = null,
    IReadOnlyList<FactionCategory>? EligibleFactionCategories = null,
    IReadOnlyList<string>? EligibleFactionTags = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Weighted text entry inside a name pool.
/// </summary>
public sealed record WeightedNameEntry(string Text, int Weight);

/// <summary>
/// Named pool of syllables, words, or fragments for procedural name generation.
/// </summary>
public sealed record NamePool(string PoolId, IReadOnlyList<WeightedNameEntry> Entries);

/// <summary>
/// Pattern template combining `{poolId}` tokens for procedural name generation.
/// </summary>
public sealed record NamePattern(
    string Pattern,
    int Weight,
    int? MinLength = null,
    int? MaxLength = null);

/// <summary>
/// Collision and formatting policy for generated names.
/// </summary>
public sealed record NameUniquenessPolicy(
    bool EnforceUniqueWithinScope = true,
    NameUniquenessScope Scope = NameUniquenessScope.Campaign,
    int MaxCollisionRetries = 10,
    string? CollisionSuffixPoolId = null,
    IReadOnlyList<string>? ForbiddenNames = null,
    bool TitleCase = true);

/// <summary>
/// Versioned migration record for name tables.
/// </summary>
public sealed record NameTableMigration(
    int FromVersion,
    int ToVersion,
    string? Notes = null,
    IReadOnlyDictionary<string, string>? TableIdRemaps = null);

/// <summary>
/// Reusable cultural naming identity selected as a seeded roster per generated world.
/// Name tables opt into one or more cultures through <see cref="NameTableDefinition.CultureIds"/>.
/// </summary>
public sealed record NameCultureDefinition(
    string Id,
    string Name,
    string Description,
    int Weight = 10,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? ThemeTags = null,
    IReadOnlyList<string>? AnyBiomeIds = null,
    IReadOnlyList<string>? SpeciesIds = null,
    IReadOnlyList<string>? FactionTags = null,
    bool IsFallback = false,
    int Version = 1)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Top-level procedural name generator table definition.
/// </summary>
public sealed record NameTableDefinition(
    string Id,
    string Name,
    string Description,
    int SchemaVersion,
    NameTableCategory Category,
    IReadOnlyList<NamePool> Pools,
    IReadOnlyList<NamePattern> Patterns,
    IReadOnlyList<string>? SpeciesIds = null,
    IReadOnlyList<string>? RegionIds = null,
    IReadOnlyList<string>? FactionIds = null,
    IReadOnlyList<string>? CultureIds = null,
    NameUniquenessPolicy? UniquenessPolicy = null,
    IReadOnlyList<NameTableMigration>? Migrations = null,
    int Weight = 10)
    : ContentDefinition(Id, Name, Description);
// <copyright file="MerchantEconomyContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

/// <summary>
/// High-level merchant/shop archetype.
/// </summary>
public enum MerchantType
{
    /// <summary>General goods store.</summary>
    GeneralStore,

    /// <summary>Weaponsmith / blacksmith.</summary>
    Blacksmith,

    /// <summary>Armorer.</summary>
    Armorer,

    /// <summary>Apothecary / herbalist.</summary>
    Apothecary,

    /// <summary>Alchemist.</summary>
    Alchemist,

    /// <summary>Arcane curios and magic goods.</summary>
    ArcaneShop,

    /// <summary>Tavern serving food and drink.</summary>
    Tavern,

    /// <summary>Inn offering lodging and meals.</summary>
    Inn,

    /// <summary>Temple offering healing and spellcasting services.</summary>
    Temple,

    /// <summary>Stables and mounts.</summary>
    Stable,

    /// <summary>Guild quartermaster.</summary>
    GuildQuartermaster,

    /// <summary>Traveling peddler or caravan merchant.</summary>
    TravelingMerchant,

    /// <summary>Fence buying/laundering stolen or contraband goods.</summary>
    Fence,

    /// <summary>Black market vendor.</summary>
    BlackMarket,

    /// <summary>Skill/proficiency/formula trainer.</summary>
    Trainer,

    /// <summary>Specialist artisan fulfilling commissions.</summary>
    Artisan,

    /// <summary>Custom mod-defined merchant type.</summary>
    Custom,
}

/// <summary>
/// Settlement scale controlling service and stock availability.
/// </summary>
public enum SettlementSize
{
    /// <summary>Frontier outpost or camp.</summary>
    Outpost,

    /// <summary>Small hamlet.</summary>
    Hamlet,

    /// <summary>Rural village.</summary>
    Village,

    /// <summary>Regional town.</summary>
    Town,

    /// <summary>Major city.</summary>
    City,

    /// <summary>Great metropolis.</summary>
    Metropolis,

    /// <summary>Itinerant / traveling.</summary>
    Traveling,
}

/// <summary>
/// How a stock entry replenishes when a merchant restocks.
/// </summary>
public enum StockRestockBehavior
{
    /// <summary>Restock fully to rolled/max quantity.</summary>
    Full,

    /// <summary>Add a fixed increment up to max quantity.</summary>
    Incremental,

    /// <summary>Never restock once depleted.</summary>
    None,

    /// <summary>Restock probabilistically using RestockChance.</summary>
    Chance,
}

/// <summary>
/// Schedule cadence for merchant restocking.
/// </summary>
public enum RestockScheduleMode
{
    /// <summary>Never restocks.</summary>
    Never,

    /// <summary>Restocks each day at dawn.</summary>
    DailyDawn,

    /// <summary>Restocks when the party finishes a Long Rest.</summary>
    OnLongRest,

    /// <summary>Restocks every N in-game hours.</summary>
    IntervalHours,

    /// <summary>Restocks every N in-game days.</summary>
    IntervalDays,

    /// <summary>Restocks when a specific world event triggers.</summary>
    OnWorldEvent,
}

/// <summary>
/// Scope of a pricing modifier rule.
/// </summary>
public enum PriceModifierScope
{
    /// <summary>Applies when a player buys from a merchant.</summary>
    Buy,

    /// <summary>Applies when a player sells to a merchant.</summary>
    Sell,

    /// <summary>Applies when a player purchases a service.</summary>
    Service,

    /// <summary>Applies to buy, sell, and service quotes.</summary>
    All,
}

/// <summary>
/// Category of an SRD or custom service.
/// </summary>
public enum ServiceCategory
{
    /// <summary>Spellcasting service (SRD table or custom).</summary>
    Spellcasting,

    /// <summary>Skilled or untrained hireling.</summary>
    Hireling,

    /// <summary>Messenger / courier.</summary>
    Messenger,

    /// <summary>Inn lodging.</summary>
    Lodging,

    /// <summary>Lifestyle upkeep.</summary>
    Lifestyle,

    /// <summary>Food and drink.</summary>
    FoodAndDrink,

    /// <summary>Item repair service.</summary>
    Repair,

    /// <summary>Mundane or magical healing / rest service.</summary>
    Healing,

    /// <summary>Item appraisal or magical identification.</summary>
    Identification,

    /// <summary>Downtime training service.</summary>
    Training,

    /// <summary>Guild-specific member service.</summary>
    GuildService,

    /// <summary>Mount, coach, ship, or passage transport.</summary>
    Transport,

    /// <summary>Fence item laundering service.</summary>
    Laundering,

    /// <summary>Custom mod service.</summary>
    Custom,
}

/// <summary>
/// Unit of pricing for a service definition.
/// </summary>
public enum ServiceCostUnit
{
    /// <summary>Single flat fee.</summary>
    Flat,

    /// <summary>Fee per day.</summary>
    PerDay,

    /// <summary>Fee per mile.</summary>
    PerMile,

    /// <summary>Fee per hour.</summary>
    PerHour,

    /// <summary>Fee as a fraction of target item value.</summary>
    PerItemValueFraction,

    /// <summary>Fee derived from spell level table.</summary>
    PerSpellLevel,
}

/// <summary>
/// Type of progression granted by a training service.
/// </summary>
public enum TrainingType
{
    /// <summary>Grants a skill proficiency.</summary>
    SkillProficiency,

    /// <summary>Grants a tool proficiency (item id).</summary>
    ToolProficiency,

    /// <summary>Grants a language.</summary>
    Language,

    /// <summary>Grants a weapon proficiency.</summary>
    WeaponProficiency,

    /// <summary>Grants an armor proficiency.</summary>
    ArmorProficiency,

    /// <summary>Teaches a spell formula or scroll copy.</summary>
    SpellFormula,

    /// <summary>Grants a feat where campaign rules allow.</summary>
    Feat,

    /// <summary>Advances or unlocks a guild rank.</summary>
    GuildRank,

    /// <summary>Custom training grant.</summary>
    Custom,
}

/// <summary>
/// Kind of crafting recipe or special order.
/// </summary>
public enum CraftingRecipeKind
{
    /// <summary>SRD nonmagical equipment crafting.</summary>
    NonmagicalCrafting,

    /// <summary>Potion brewing (e.g., Herbalism Kit).</summary>
    PotionBrewing,

    /// <summary>Spell scroll scribing.</summary>
    ScrollScribing,

    /// <summary>Magic item crafting.</summary>
    MagicItemCrafting,

    /// <summary>Merchant special order.</summary>
    SpecialOrder,

    /// <summary>Artisan commission.</summary>
    Commission,

    /// <summary>Item repair recipe.</summary>
    Repair,

    /// <summary>Custom mod recipe.</summary>
    Custom,
}

/// <summary>
/// Policy applied when a crafting check or commission fails.
/// </summary>
public enum CraftingFailurePolicy
{
    /// <summary>Raw materials are consumed on failure.</summary>
    LoseMaterials,

    /// <summary>Player may retry without losing materials.</summary>
    RetryAllowed,

    /// <summary>Partial refund of fee/materials.</summary>
    PartialRefund,

    /// <summary>Crafting takes additional time but succeeds.</summary>
    DelayOnly,
}

/// <summary>
/// Rounding mode for deterministic price calculation.
/// </summary>
public enum EconomyRoundingMode
{
    /// <summary>Round to nearest copper piece.</summary>
    NearestCopper,

    /// <summary>Always round up to next copper piece.</summary>
    RoundUpCopper,

    /// <summary>Always round down to copper piece.</summary>
    RoundDownCopper,
}

/// <summary>
/// NPC attitude bucket used for pricing and haggling modifiers.
/// </summary>
public enum MerchantAttitudeTier
{
    /// <summary>Hostile NPC.</summary>
    Hostile,

    /// <summary>Unfriendly NPC.</summary>
    Unfriendly,

    /// <summary>Indifferent NPC.</summary>
    Indifferent,

    /// <summary>Friendly NPC.</summary>
    Friendly,

    /// <summary>Helpful NPC.</summary>
    Helpful,

    /// <summary>Charmed NPC (per SRD Charmed condition).</summary>
    Charmed,
}

/// <summary>
/// Merchant wealth budget configuration.
/// </summary>
public sealed record MerchantWealthDefinition(
    bool Unlimited = false,
    int StartingCopper = 0,
    int? MaxCopper = null,
    int RestockCopperDelta = 0,
    int? RestockTargetCopper = null);

/// <summary>
/// Single structured stock entry in a merchant's inventory table.
/// </summary>
public sealed record MerchantStockEntryDefinition(
    string EntryId,
    string ItemId,
    int MinQuantity,
    int MaxQuantity,
    int Weight = 1,
    bool Unique = false,
    bool Limited = false,
    int? InitialCharges = null,
    StockRestockBehavior RestockBehavior = StockRestockBehavior.Full,
    double RestockChance = 1.0,
    int RestockAmount = 0,
    double? PriceMultiplierOverride = null,
    ConditionExpression? AvailabilityCondition = null,
    bool IsContraband = false,
    bool IsStolen = false);

/// <summary>
/// Procedural stock generation profile for a merchant.
/// </summary>
public sealed record StockTableProfileDefinition(
    string ProfileId,
    int MinRolls,
    int MaxRolls,
    IReadOnlyList<string>? Categories = null,
    IReadOnlyList<string>? Rarities = null,
    int? MinLevel = null,
    int? MaxLevel = null,
    int? BudgetCopper = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? AllowedItemIds = null,
    IReadOnlyList<string>? ExcludedItemIds = null,
    string? LootTableId = null);

/// <summary>
/// Restock schedule rules for a merchant.
/// </summary>
public sealed record RestockScheduleDefinition(
    RestockScheduleMode Mode,
    int IntervalHours = 24,
    string? TriggerEventKey = null,
    ConditionExpression? RestockCondition = null,
    bool ClearPlayerSoldItemsOnRestock = false);

/// <summary>
/// Shop hours and access gate rules.
/// </summary>
public sealed record ShopScheduleDefinition(
    bool AlwaysOpen = false,
    int OpenHour = 8,
    int CloseHour = 20,
    IReadOnlyList<string>? ClosedDays = null,
    ConditionExpression? AccessCondition = null,
    string? RequiredFactionId = null,
    int? MinReputationScore = null,
    string? RequiredGuildRankId = null,
    string? GreetingDialogueId = null,
    string? ClosedDialogueId = null);

/// <summary>
/// Buy/sell and stolen/contraband acceptance policy for a merchant.
/// </summary>
public sealed record MerchantTradePolicyDefinition(
    double BuyPriceMultiplier = 1.0,
    double SellEquipmentFraction = 0.5,
    double SellValuablesFraction = 1.0,
    double SellMagicItemFraction = 0.5,
    IReadOnlyList<string>? AcceptedItemTypes = null,
    IReadOnlyList<string>? RefusedItemTypes = null,
    IReadOnlyList<string>? AcceptedItemIds = null,
    IReadOnlyList<string>? RefusedItemIds = null,
    bool AcceptsStolenGoods = false,
    bool AcceptsContraband = false,
    bool ReportsStolenAttempt = false,
    int MinBuyValueCopper = 0,
    int? MaxBuyValueCopper = null);

/// <summary>
/// Haggling parameters and reactions for a merchant.
/// </summary>
public sealed record MerchantHagglePolicyDefinition(
    bool AllowHaggling = true,
    int BaseDc = 12,
    IReadOnlyList<string>? AllowedSkills = null,
    int MaxAttemptsPerVisit = 2,
    double MaxDiscountPercent = 0.2,
    double MaxSellBonusPercent = 0.15,
    double SuccessDiscountStep = 0.1,
    double FailureMarkupStep = 0.05,
    bool RefuseTradeOnCriticalFail = false,
    int CooldownHours = 24,
    int AttitudeDeltaOnFail = -5,
    IReadOnlyList<EffectAction>? OnHaggleSuccessEffects = null,
    IReadOnlyList<EffectAction>? OnHaggleFailureEffects = null);

/// <summary>
/// Fence and black-market trading/laundering configuration.
/// </summary>
public sealed record FencePolicyDefinition(
    double StolenSellFraction,
    double ContrabandSellFraction,
    bool IsBlackMarket = false,
    IReadOnlyList<string>? AcceptedStolenCategories = null,
    IReadOnlyList<string>? AcceptedContrabandCategories = null,
    bool LaunderingEnabled = true,
    double LaunderingFeeFraction = 0.2,
    int LaunderingMinFeeCopper = 100,
    int LaunderingDurationHours = 24,
    double HeatRiskPerTransaction = 0.05,
    double StingRiskChance = 0.0,
    string? ExposureCrimeId = null,
    IReadOnlyList<EffectAction>? ExposureEffects = null,
    ConditionExpression? DiscoveryCondition = null,
    string? ContactNpcId = null);

/// <summary>
/// Typed pricing modifier rule evaluated by the pricing pipeline.
/// </summary>
public sealed record PriceModifierRuleDefinition(
    string Id,
    string Name,
    PriceModifierScope Scope,
    double MultiplierDelta = 0.0,
    int FlatCopperDelta = 0,
    int Priority = 0,
    IReadOnlyList<string>? RegionIds = null,
    IReadOnlyList<string>? FactionIds = null,
    IReadOnlyList<string>? ItemTypes = null,
    IReadOnlyList<string>? ItemTags = null,
    ConditionExpression? Condition = null,
    bool VisibleToPlayer = true,
    string? DisplayLabel = null,
    string? DisplayLabelKey = null);

/// <summary>
/// Versioned migration record for a merchant definition.
/// </summary>
public sealed record MerchantMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string>? MerchantIdRemaps = null,
    IReadOnlyDictionary<string, string>? ItemIdRemaps = null,
    IReadOnlyDictionary<string, string>? ServiceIdRemaps = null,
    IReadOnlyDictionary<string, string>? RecipeIdRemaps = null);

/// <summary>
/// Complete structured merchant / shop definition.
/// </summary>
public sealed record MerchantDefinition(
    string Id,
    string Name,
    string Description,
    MerchantType MerchantType,
    MerchantWealthDefinition Wealth,
    MerchantTradePolicyDefinition TradePolicy,
    string? NameKey = null,
    string? DescriptionKey = null,
    int SchemaVersion = 1,
    IReadOnlyList<string>? Specializations = null,
    string? NpcId = null,
    string? MonsterTemplateId = null,
    string? RegionId = null,
    string? SceneId = null,
    string? JurisdictionId = null,
    string? FactionId = null,
    SettlementSize? SettlementSize = null,
    IReadOnlyList<MerchantStockEntryDefinition>? StockEntries = null,
    IReadOnlyList<StockTableProfileDefinition>? StockProfiles = null,
    RestockScheduleDefinition? RestockSchedule = null,
    ShopScheduleDefinition? OperatingHours = null,
    MerchantHagglePolicyDefinition? Haggling = null,
    FencePolicyDefinition? Fence = null,
    IReadOnlyList<string>? ServiceIds = null,
    IReadOnlyList<string>? RecipeIds = null,
    string? EconomyPolicyId = null,
    IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<MerchantMigrationDefinition>? Migrations = null,
    int? X = null,
    int? Y = null,
    int? Z = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Spellcasting-specific metadata for a service definition.
/// </summary>
public sealed record SpellcastingServiceDefinition(
    int SpellLevel,
    string? SpellId = null,
    SettlementSize? MinSettlementSize = null,
    bool RequiresMaterialComponents = false,
    int ConsumedComponentCostCopper = 0,
    int CastingTimeMinutes = 1);

/// <summary>
/// Training-specific metadata for a service definition.
/// </summary>
public sealed record TrainingServiceDefinition(
    TrainingType TrainingType,
    string TargetId,
    int RequiredDays,
    int CostPerDayCopper = 0,
    string? RequiredAbilityCheckSkillId = null,
    int? AbilityCheckDc = null,
    int MinLevel = 1,
    int? MaxLevel = null);

/// <summary>
/// Versioned migration record for a service definition.
/// </summary>
public sealed record ServiceMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string>? ServiceIdRemaps = null);

/// <summary>
/// Structured definition for an SRD or custom service (spellcasting, hirelings, lodging, repairs, training, etc.).
/// </summary>
public sealed record ServiceDefinition(
    string Id,
    string Name,
    string Description,
    ServiceCategory Category,
    int BaseCostCopper,
    ServiceCostUnit CostUnit,
    string? NameKey = null,
    string? DescriptionKey = null,
    int SchemaVersion = 1,
    double? ItemValueCostFraction = null,
    double? SpellComponentCostMultiplier = null,
    SpellcastingServiceDefinition? Spellcasting = null,
    TrainingServiceDefinition? Training = null,
    double DurationHours = 0.0,
    double CooldownHours = 0.0,
    int? MaxUsesPerCharacter = null,
    SettlementSize? MinSettlementSize = null,
    string? RequiredFactionId = null,
    int? MinReputationScore = null,
    string? RequiredGuildRankId = null,
    string? RequiredSkillId = null,
    int? RequiredSkillDc = null,
    ConditionExpression? AvailabilityCondition = null,
    IReadOnlyList<EffectAction>? Effects = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<ServiceMigrationDefinition>? Migrations = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Required ingredient for a crafting recipe or commission.
/// </summary>
public sealed record RecipeIngredientDefinition(
    string ItemId,
    int Quantity,
    bool Consumed = true);

/// <summary>
/// Versioned migration record for a crafting recipe definition.
/// </summary>
public sealed record RecipeMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string>? RecipeIdRemaps = null,
    IReadOnlyDictionary<string, string>? ItemIdRemaps = null);

/// <summary>
/// Structured definition for downtime crafting, repairs, and merchant special orders/commissions.
/// </summary>
public sealed record CraftingRecipeDefinition(
    string Id,
    string Name,
    string Description,
    CraftingRecipeKind RecipeKind,
    string OutputItemId,
    int OutputQuantity,
    int RawMaterialCostCopper,
    string? NameKey = null,
    string? DescriptionKey = null,
    int SchemaVersion = 1,
    string? OutputSpellId = null,
    int? OutputCharges = null,
    IReadOnlyList<RecipeIngredientDefinition>? Ingredients = null,
    IReadOnlyList<string>? RequiredToolItemIds = null,
    string? RequiredSkillId = null,
    int? CheckDc = null,
    int? MinCasterLevel = null,
    string? RequiredSpellId = null,
    int CommissionFeeCopper = 0,
    double DepositFraction = 0.5,
    double CancellationRefundFraction = 0.5,
    double CraftingDays = 1.0,
    double CraftingHours = 0.0,
    bool AllowPlayerCrafting = true,
    bool AllowMerchantCommission = true,
    SettlementSize? MinSettlementSize = null,
    CraftingFailurePolicy FailurePolicy = CraftingFailurePolicy.RetryAllowed,
    ConditionExpression? AvailabilityCondition = null,
    IReadOnlyList<EffectAction>? OnCompleteEffects = null,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<RecipeMigrationDefinition>? Migrations = null)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Campaign/mod economy settings record.
/// </summary>
public sealed record EconomySettingsDefinition(
    bool HagglingEnabled = true,
    bool FiniteMerchantWealth = true,
    double DefaultBuyPriceMultiplier = 1.0,
    double DefaultEquipmentSellFraction = 0.5,
    double DefaultValuablesSellFraction = 1.0,
    double DefaultMagicItemSellFraction = 0.5,
    double MinPriceMultiplier = 0.25,
    double MaxPriceMultiplier = 4.0,
    bool EnforceContrabandConfiscation = true,
    bool AllowFenceLaundering = true,
    EconomyRoundingMode RoundingMode = EconomyRoundingMode.NearestCopper);

/// <summary>
/// Single spell-level entry in the SRD spellcasting service pricing/availability table.
/// </summary>
public sealed record SpellcastingServiceTierDefinition(
    int SpellLevel,
    int BaseCostCopper,
    SettlementSize MinSettlementSize,
    string? Notes = null);

/// <summary>
/// Pricing multiplier adjustment tied to a faction reputation tier.
/// </summary>
public sealed record ReputationPriceModifierDefinition(
    string ReputationTierId,
    string? FactionId = null,
    double BuyMultiplierDelta = 0.0,
    double SellMultiplierDelta = 0.0,
    double ServiceMultiplierDelta = 0.0);

/// <summary>
/// Pricing and haggling adjustment tied to an NPC attitude tier.
/// </summary>
public sealed record AttitudePriceModifierDefinition(
    MerchantAttitudeTier Attitude,
    double BuyMultiplierDelta = 0.0,
    double SellMultiplierDelta = 0.0,
    double ServiceMultiplierDelta = 0.0,
    int HaggleDcDelta = 0);

/// <summary>
/// Versioned migration record for an economy policy definition.
/// </summary>
public sealed record EconomyPolicyMigrationDefinition(
    int FromVersion,
    int ToVersion,
    IReadOnlyDictionary<string, string>? PolicyIdRemaps = null);

/// <summary>
/// Structured economy policy containing baseline settings, SRD spellcasting service tables, and pricing modifiers.
/// </summary>
public sealed record EconomyPolicyDefinition(
    string Id,
    string Name,
    string Description,
    EconomySettingsDefinition Settings,
    string? NameKey = null,
    string? DescriptionKey = null,
    int SchemaVersion = 1,
    bool IsDefault = false,
    IReadOnlyList<SpellcastingServiceTierDefinition>? SpellcastingServiceTable = null,
    IReadOnlyList<ReputationPriceModifierDefinition>? ReputationPriceModifiers = null,
    IReadOnlyList<AttitudePriceModifierDefinition>? AttitudePriceModifiers = null,
    IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers = null,
    IReadOnlyList<EconomyPolicyMigrationDefinition>? Migrations = null,
    double RestockIntervalHoursMultiplier = 1.0,
    int ServiceTierShift = 0)
    : ContentDefinition(Id, Name, Description);
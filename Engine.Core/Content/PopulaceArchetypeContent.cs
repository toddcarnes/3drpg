// <copyright file="PopulaceArchetypeContent.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Content;

/// <summary>Declarative stock pool entry in a procedural merchant archetype.</summary>
/// <param name="EntryId">Stable entry id unique within the archetype.</param>
/// <param name="ItemId">Fixed item id to stock, or null when rolling from <paramref name="ItemIds"/>.</param>
/// <param name="ItemIds">Candidate item ids rolled for this entry when <paramref name="ItemId"/> is null.</param>
/// <param name="MinQuantity">Minimum rolled quantity at base tier.</param>
/// <param name="MaxQuantity">Maximum rolled quantity at base tier.</param>
/// <param name="Weight">Relative selection weight.</param>
/// <param name="MinSettlementTier">Minimum settlement tier (1..3) required for this entry.</param>
/// <param name="MaxSettlementTier">Maximum settlement tier (1..3) allowed for this entry.</param>
/// <param name="MinDangerTier">Minimum overland danger tier (1..4) required for this entry.</param>
/// <param name="MaxDangerTier">Maximum overland danger tier (1..4) allowed for this entry.</param>
/// <param name="Unique">Whether the entry may only stock one item instance.</param>
/// <param name="Limited">Whether the entry is limited stock.</param>
/// <param name="RestockBehavior">Restock behavior for this entry.</param>
/// <param name="RestockChance">Restock chance for Chance behavior.</param>
/// <param name="RestockAmount">Restock amount for Incremental behavior.</param>
/// <param name="PriceMultiplierOverride">Optional per-entry price multiplier override.</param>
/// <param name="IsContraband">Whether the stocked item is contraband.</param>
/// <param name="IsStolen">Whether the stocked item is stolen goods.</param>
public sealed record MerchantStockPoolEntryDefinition(
    string EntryId,
    string? ItemId = null,
    IReadOnlyList<string>? ItemIds = null,
    int MinQuantity = 1,
    int MaxQuantity = 1,
    int Weight = 1,
    int MinSettlementTier = 1,
    int MaxSettlementTier = 3,
    int MinDangerTier = 1,
    int MaxDangerTier = 4,
    bool Unique = false,
    bool Limited = false,
    StockRestockBehavior RestockBehavior = StockRestockBehavior.Full,
    double RestockChance = 1.0,
    int RestockAmount = 0,
    double? PriceMultiplierOverride = null,
    bool IsContraband = false,
    bool IsStolen = false);

/// <summary>
/// Reusable procedural merchant archetype selected per settlement and instantiated into a
/// <see cref="MerchantDefinition"/> by <c>PopulaceGenerator</c>.
/// </summary>
/// <param name="Id">Archetype id.</param>
/// <param name="Name">Archetype display name.</param>
/// <param name="Description">Archetype description.</param>
/// <param name="MerchantType">Merchant type for the generated merchant.</param>
/// <param name="Wealth">Base merchant wealth before tier/danger/economy scaling.</param>
/// <param name="TradePolicy">Base buy/sell trade policy before economy overrides.</param>
/// <param name="Weight">Relative selection weight.</param>
/// <param name="Tags">Archetype tags.</param>
/// <param name="ThemeTags">Compatible worldgen theme tags.</param>
/// <param name="AnyBiomeIds">Compatible biome ids.</param>
/// <param name="EligibleSettlementTiers">Compatible settlement tiers (1..3).</param>
/// <param name="MinDangerTier">Minimum overland danger tier (1..4).</param>
/// <param name="MaxDangerTier">Maximum overland danger tier (1..4).</param>
/// <param name="EligibleFactionCategories">Compatible controlling faction categories.</param>
/// <param name="ExcludedFactionCategories">Excluded controlling faction categories.</param>
/// <param name="EligibleFactionTags">Compatible controlling faction tags.</param>
/// <param name="EligibleEconomyTags">Compatible economy archetype tags.</param>
/// <param name="EligibleEconomyArchetypeIds">Compatible economy archetype ids.</param>
/// <param name="NpcTemplateIds">Compatible keeper NPC template ids.</param>
/// <param name="Specializations">Merchant specialization labels.</param>
/// <param name="SchemaVersion">Schema version.</param>
/// <param name="RestockSchedule">Base restock schedule before economy interval multiplier.</param>
/// <param name="OperatingHours">Operating hours policy.</param>
/// <param name="Haggling">Base haggling policy.</param>
/// <param name="Fence">Fence/black-market policy.</param>
/// <param name="StockEntries">Declarative stock pool entries.</param>
/// <param name="StockProfiles">Declarative category/rarity stock profiles.</param>
/// <param name="ServiceIds">Service ids offered (filtered by economy policy service tiers).</param>
/// <param name="RecipeIds">Crafting recipe ids offered.</param>
/// <param name="PriceModifiers">Price modifier rules with token bindings bound at generation time.</param>
/// <param name="IsFallback">Whether this archetype is only used when no normal archetype matches.</param>
/// <param name="Version">Content version.</param>
public sealed record MerchantArchetypeDefinition(
    string Id,
    string Name,
    string Description,
    MerchantType MerchantType,
    MerchantWealthDefinition Wealth,
    MerchantTradePolicyDefinition TradePolicy,
    int Weight = 10,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? ThemeTags = null,
    IReadOnlyList<string>? AnyBiomeIds = null,
    IReadOnlyList<int>? EligibleSettlementTiers = null,
    int MinDangerTier = 1,
    int MaxDangerTier = 4,
    IReadOnlyList<FactionCategory>? EligibleFactionCategories = null,
    IReadOnlyList<FactionCategory>? ExcludedFactionCategories = null,
    IReadOnlyList<string>? EligibleFactionTags = null,
    IReadOnlyList<string>? EligibleEconomyTags = null,
    IReadOnlyList<string>? EligibleEconomyArchetypeIds = null,
    IReadOnlyList<string>? NpcTemplateIds = null,
    IReadOnlyList<string>? Specializations = null,
    int SchemaVersion = 1,
    RestockScheduleDefinition? RestockSchedule = null,
    ShopScheduleDefinition? OperatingHours = null,
    MerchantHagglePolicyDefinition? Haggling = null,
    FencePolicyDefinition? Fence = null,
    IReadOnlyList<MerchantStockPoolEntryDefinition>? StockEntries = null,
    IReadOnlyList<StockTableProfileDefinition>? StockProfiles = null,
    IReadOnlyList<string>? ServiceIds = null,
    IReadOnlyList<string>? RecipeIds = null,
    IReadOnlyList<PriceModifierRuleDefinition>? PriceModifiers = null,
    bool IsFallback = false,
    int Version = 1)
    : ContentDefinition(Id, Name, Description);

/// <summary>
/// Reusable procedural dialogue archetype selected for a generated NPC and instantiated into a
/// standard <see cref="DialogueDefinition"/> with tokens resolved by <c>PopulaceGenerator</c>.
/// </summary>
/// <param name="Id">Archetype id.</param>
/// <param name="Name">Archetype display name.</param>
/// <param name="Description">Archetype description.</param>
/// <param name="EntryNodeId">Entry node id.</param>
/// <param name="Nodes">Dialogue node templates (text and structured fields may contain generation tokens).</param>
/// <param name="Weight">Relative selection weight.</param>
/// <param name="Tags">Archetype tags.</param>
/// <param name="ThemeTags">Compatible worldgen theme tags.</param>
/// <param name="AnyBiomeIds">Compatible biome ids.</param>
/// <param name="EligibleSettlementTiers">Compatible settlement tiers (1..3).</param>
/// <param name="EligibleNpcRoles">Compatible NPC template roles.</param>
/// <param name="EligibleFactionCategories">Compatible NPC faction categories.</param>
/// <param name="ExcludedFactionCategories">Excluded NPC faction categories.</param>
/// <param name="EligibleFactionTags">Compatible NPC faction tags.</param>
/// <param name="RequiresQuestTemplate">Whether this archetype requires a bound quest template.</param>
/// <param name="EligibleQuestTemplateCategories">Compatible quest template categories.</param>
/// <param name="EligibleQuestTemplateIds">Compatible quest template ids.</param>
/// <param name="SchemaVersion">Schema version.</param>
/// <param name="OnEnterEffects">Dialogue on-enter effect templates.</param>
/// <param name="OnExitEffects">Dialogue on-exit effect templates.</param>
/// <param name="EntryConditions">Optional entry conditions.</param>
/// <param name="IsFallback">Whether this archetype is only used when no normal archetype matches.</param>
/// <param name="Version">Content version.</param>
public sealed record DialogueArchetypeDefinition(
    string Id,
    string Name,
    string Description,
    string EntryNodeId,
    IReadOnlyList<DialogueNodeDefinition> Nodes,
    int Weight = 10,
    IReadOnlyList<string>? Tags = null,
    IReadOnlyList<string>? ThemeTags = null,
    IReadOnlyList<string>? AnyBiomeIds = null,
    IReadOnlyList<int>? EligibleSettlementTiers = null,
    IReadOnlyList<NpcTemplateRole>? EligibleNpcRoles = null,
    IReadOnlyList<FactionCategory>? EligibleFactionCategories = null,
    IReadOnlyList<FactionCategory>? ExcludedFactionCategories = null,
    IReadOnlyList<string>? EligibleFactionTags = null,
    bool RequiresQuestTemplate = false,
    IReadOnlyList<QuestTemplateCategory>? EligibleQuestTemplateCategories = null,
    IReadOnlyList<string>? EligibleQuestTemplateIds = null,
    int SchemaVersion = 1,
    IReadOnlyList<EffectAction>? OnEnterEffects = null,
    IReadOnlyList<EffectAction>? OnExitEffects = null,
    ConditionExpression? EntryConditions = null,
    bool IsFallback = false,
    int Version = 1)
    : ContentDefinition(Id, Name, Description);

// <copyright file="PopulaceModels.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;

/// <summary>
/// Deterministically generated named NPC instantiated from an <see cref="NpcTemplateDefinition"/>.
/// </summary>
/// <param name="NpcId">Generated world NPC id (<c>civic-npc-{siteId}-{n}</c>).</param>
/// <param name="TemplateId">Source NPC template id.</param>
/// <param name="Name">Generated unique display name.</param>
/// <param name="SpeciesId">Rolled species id.</param>
/// <param name="ClassId">Rolled class id (optional).</param>
/// <param name="BackgroundId">Rolled background id (optional).</param>
/// <param name="Level">Rolled level.</param>
/// <param name="Alignment">Rolled alignment label.</param>
/// <param name="Attitude">Initial attitude toward the party.</param>
/// <param name="FactionId">Resolved generated faction id (optional).</param>
/// <param name="SceneId">Settlement scene id.</param>
/// <param name="AnchorId">Source anchor id (or merchant keeper anchor id).</param>
/// <param name="Position">Validated 3D position.</param>
/// <param name="BuildingId">Optional containing building id.</param>
/// <param name="AbilityScores">Deterministic ability scores.</param>
/// <param name="MaxHp">Deterministic maximum hit points.</param>
/// <param name="SkillProficiencyIds">Skill proficiency ids copied from the template.</param>
/// <param name="LanguageIds">Language ids copied from the template.</param>
/// <param name="FeatIds">Feat ids copied from the template.</param>
/// <param name="SpellIds">Spell ids copied from the template.</param>
/// <param name="StartingItemIds">Starting item ids copied from the template.</param>
/// <param name="CurrencyCp">Rolled starting currency in copper pieces.</param>
/// <param name="Schedule">Daily schedule copied from the template.</param>
/// <param name="DialogueIds">Generated dialogue ids bound to this NPC.</param>
/// <param name="MerchantId">Generated merchant id when this NPC keeps a shop.</param>
/// <param name="LootTableId">Optional loot table id copied from the template.</param>
/// <param name="DispositionTags">Disposition tags copied from the template.</param>
/// <param name="Definition">Synthesized world NPC definition for scene snapshots and static dialogue validation.</param>
public sealed record GeneratedNpc(
    string NpcId,
    string TemplateId,
    string Name,
    string SpeciesId,
    string? ClassId,
    string? BackgroundId,
    int Level,
    string Alignment,
    NpcAttitude Attitude,
    string? FactionId,
    string SceneId,
    string AnchorId,
    GridPosition Position,
    string? BuildingId,
    FixedAbilityBlock AbilityScores,
    int MaxHp,
    IReadOnlyList<string> SkillProficiencyIds,
    IReadOnlyList<string> LanguageIds,
    IReadOnlyList<string> FeatIds,
    IReadOnlyList<string> SpellIds,
    IReadOnlyList<string> StartingItemIds,
    int CurrencyCp,
    IReadOnlyList<NpcScheduleSlot> Schedule,
    IReadOnlyList<string> DialogueIds,
    string? MerchantId,
    string? LootTableId,
    IReadOnlyList<string> DispositionTags,
    WorldNpcDefinition Definition);

/// <summary>
/// Deterministically generated merchant instantiated from a <see cref="MerchantArchetypeDefinition"/>
/// and bound to an NPC, scene, faction, jurisdiction, and generated economy policy.
/// </summary>
/// <param name="MerchantId">Generated merchant id (<c>civic-merchant-{siteId}-{n}</c>).</param>
/// <param name="ArchetypeId">Source merchant archetype id.</param>
/// <param name="NpcId">Generated keeper NPC id.</param>
/// <param name="SceneId">Settlement scene id.</param>
/// <param name="AnchorId">Source merchant anchor id.</param>
/// <param name="Position">Validated 3D position.</param>
/// <param name="BuildingId">Optional containing building id.</param>
/// <param name="Definition">Synthesized standard merchant definition.</param>
public sealed record GeneratedMerchant(
    string MerchantId,
    string ArchetypeId,
    string NpcId,
    string SceneId,
    string AnchorId,
    GridPosition Position,
    string? BuildingId,
    MerchantDefinition Definition);

/// <summary>
/// Deterministically generated dialogue graph instantiated from a <see cref="DialogueArchetypeDefinition"/>
/// with tokens resolved and bound to a generated NPC.
/// </summary>
/// <param name="DialogueId">Generated dialogue id (<c>civic-dialogue-{npcId}</c>).</param>
/// <param name="ArchetypeId">Source dialogue archetype id.</param>
/// <param name="NpcId">Bound generated NPC id.</param>
/// <param name="Definition">Synthesized standard dialogue definition.</param>
/// <param name="BoundQuestTemplateId">Optional hint template id selected for quest-offer archetype selection; runtime dynamically selects eligible offers.</param>
public sealed record GeneratedDialogue(
    string DialogueId,
    string ArchetypeId,
    string NpcId,
    DialogueDefinition Definition,
    string? BoundQuestTemplateId = null);

/// <summary>
/// Complete settlement-level generated populace: NPCs, merchants, and bound dialogue graphs.
/// </summary>
/// <param name="SiteId">Settlement site id.</param>
/// <param name="SettlementName">Settlement display name.</param>
/// <param name="SettlementTier">Normalized settlement tier (1..3).</param>
/// <param name="SceneId">Settlement scene id (<c>scene-{siteId}</c>).</param>
/// <param name="DangerTier">Overland danger tier at the settlement.</param>
/// <param name="Npcs">Generated NPCs (anchor NPCs followed by merchant keeper NPCs).</param>
/// <param name="Merchants">Generated merchants.</param>
/// <param name="Dialogues">Generated dialogue graphs bound to generated NPCs.</param>
public sealed record SettlementPopulace(
    string SiteId,
    string SettlementName,
    int SettlementTier,
    string SceneId,
    int DangerTier,
    IReadOnlyList<GeneratedNpc> Npcs,
    IReadOnlyList<GeneratedMerchant> Merchants,
    IReadOnlyList<GeneratedDialogue> Dialogues)
{
    /// <summary>Attempts to find a generated NPC by id.</summary>
    /// <param name="npcId">Generated NPC id.</param>
    /// <param name="npc">Found NPC when present.</param>
    /// <returns>True when found.</returns>
    public bool TryGetNpc(string npcId, out GeneratedNpc? npc)
    {
        foreach (var candidate in this.Npcs)
        {
            if (string.Equals(candidate.NpcId, npcId, StringComparison.OrdinalIgnoreCase))
            {
                npc = candidate;
                return true;
            }
        }

        npc = null;
        return false;
    }

    /// <summary>Attempts to find a generated merchant by id.</summary>
    /// <param name="merchantId">Generated merchant id.</param>
    /// <param name="merchant">Found merchant when present.</param>
    /// <returns>True when found.</returns>
    public bool TryGetMerchant(string merchantId, out GeneratedMerchant? merchant)
    {
        foreach (var candidate in this.Merchants)
        {
            if (string.Equals(candidate.MerchantId, merchantId, StringComparison.OrdinalIgnoreCase))
            {
                merchant = candidate;
                return true;
            }
        }

        merchant = null;
        return false;
    }

    /// <summary>Attempts to find a generated dialogue by id or by bound NPC id.</summary>
    /// <param name="dialogueOrNpcId">Generated dialogue id or bound generated NPC id.</param>
    /// <param name="dialogue">Found dialogue when present.</param>
    /// <returns>True when found.</returns>
    public bool TryGetDialogue(string dialogueOrNpcId, out GeneratedDialogue? dialogue)
    {
        foreach (var candidate in this.Dialogues)
        {
            if (string.Equals(candidate.DialogueId, dialogueOrNpcId, StringComparison.OrdinalIgnoreCase))
            {
                dialogue = candidate;
                return true;
            }
        }

        foreach (var candidate in this.Dialogues)
        {
            if (string.Equals(candidate.NpcId, dialogueOrNpcId, StringComparison.OrdinalIgnoreCase))
            {
                dialogue = candidate;
                return true;
            }
        }

        dialogue = null;
        return false;
    }
}

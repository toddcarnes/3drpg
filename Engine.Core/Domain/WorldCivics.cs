// <copyright file="WorldCivics.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Domain;

using Engine.Core.Content;

/// <summary>Instantiated procedural faction with its source archetype and alignment metadata.</summary>
/// <param name="ArchetypeId">Source faction archetype id from <see cref="FactionArchetypeDefinition"/>.</param>
/// <param name="Alignment">Generated faction alignment label (e.g. "Lawful Neutral").</param>
/// <param name="Definition">Complete generated faction definition with name, reputation scale, and relations.</param>
public sealed record GeneratedFaction(
    string ArchetypeId,
    string Alignment,
    FactionDefinition Definition)
{
    /// <summary>Gets the generated faction id.</summary>
    public string Id => this.Definition.Id;

    /// <summary>Gets the generated faction display name.</summary>
    public string Name => this.Definition.Name;
}

/// <summary>World-level generated civic roster: local factions and their pairwise relations.</summary>
/// <param name="WorldSeed">Master deterministic world seed.</param>
/// <param name="ThemeId">Primary worldgen theme id.</param>
/// <param name="EffectiveFactionCount">Effective faction count selected for this world.</param>
/// <param name="Factions">Generated factions ordered by selection index.</param>
public sealed record WorldCivics(
    ulong WorldSeed,
    string ThemeId,
    int EffectiveFactionCount,
    IReadOnlyList<GeneratedFaction> Factions)
{
    /// <summary>Gets generated faction ids keyed by id.</summary>
    /// <returns>Dictionary of generated factions.</returns>
    public IReadOnlyDictionary<string, GeneratedFaction> ToFactionIndex()
    {
        var index = new Dictionary<string, GeneratedFaction>(StringComparer.OrdinalIgnoreCase);
        foreach (var faction in this.Factions)
        {
            index[faction.Id] = faction;
        }

        return index;
    }

    /// <summary>Attempts to find a generated faction by id.</summary>
    /// <param name="factionId">Generated faction id.</param>
    /// <param name="faction">Found faction when present.</param>
    /// <returns>True when found.</returns>
    public bool TryGetFaction(string factionId, out GeneratedFaction? faction)
    {
        foreach (var candidate in this.Factions)
        {
            if (string.Equals(candidate.Id, factionId, StringComparison.OrdinalIgnoreCase))
            {
                faction = candidate;
                return true;
            }
        }

        faction = null;
        return false;
    }
}

/// <summary>Complete settlement-level civic synthesis result: controlling faction, jurisdiction, and economy policy.</summary>
/// <param name="SiteId">Settlement site id.</param>
/// <param name="SettlementName">Settlement display name.</param>
/// <param name="SettlementTier">Normalized settlement tier (1..3).</param>
/// <param name="ControllingFactionId">Generated faction id controlling the settlement.</param>
/// <param name="ControllingFactionArchetypeId">Archetype id of the controlling faction.</param>
/// <param name="JurisdictionArchetypeId">Selected jurisdiction archetype id.</param>
/// <param name="EconomyArchetypeId">Selected economy archetype id.</param>
/// <param name="Jurisdiction">Generated jurisdiction definition.</param>
/// <param name="EconomyPolicy">Generated settlement economy policy definition.</param>
public sealed record SettlementCivics(
    string SiteId,
    string SettlementName,
    int SettlementTier,
    string ControllingFactionId,
    string ControllingFactionArchetypeId,
    string JurisdictionArchetypeId,
    string EconomyArchetypeId,
    JurisdictionDefinition Jurisdiction,
    EconomyPolicyDefinition EconomyPolicy);

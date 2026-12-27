// <copyright file="SessionWorldRuntime.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;

/// <summary>Per-session runtime state for a single quest.</summary>
public sealed class QuestRuntimeEntry
{
    /// <summary>Gets or sets quest id.</summary>
    public string QuestId { get; set; } = string.Empty;

    /// <summary>Gets or sets quest status ("Active", "Completed", "Failed").</summary>
    public string Status { get; set; } = "Active";

    /// <summary>Gets or sets current stage id.</summary>
    public string StageId { get; set; } = string.Empty;

    /// <summary>Gets objective progress counts keyed by objective id.</summary>
    public Dictionary<string, int> ObjectiveCounts { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Per-session runtime state for a merchant's wealth and stock.</summary>
public sealed class MerchantRuntimeState
{
    /// <summary>Gets or sets merchant id.</summary>
    public string MerchantId { get; set; } = string.Empty;

    /// <summary>Gets or sets remaining merchant copper.</summary>
    public int Copper { get; set; }

    /// <summary>Gets current stock quantities keyed by item id.</summary>
    public Dictionary<string, int> Stock { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets buyback ledger entries preserving exact sold item state.</summary>
    public List<MerchantBuybackRuntimeEntry> Buyback { get; } = new();
}

/// <summary>Runtime buyback ledger entry for a merchant.</summary>
public sealed class MerchantBuybackRuntimeEntry
{
    /// <summary>Gets or sets stable ledger entry id.</summary>
    public string BuybackId { get; set; } = string.Empty;

    /// <summary>Gets or sets exact sold item entry snapshot.</summary>
    public ItemEntry Entry { get; set; } = new ItemEntry(string.Empty);

    /// <summary>Gets or sets buyback price per unit in copper pieces.</summary>
    public int UnitPriceCopper { get; set; }
}

/// <summary>
/// Per-session runtime state and evaluators for world variables, NPC attitudes, faction reputations,
/// quests, dialogues, merchants, and jurisdiction law status.
/// </summary>
public sealed class SessionWorldRuntime
{
    private const string AcceptanceReputationCounterPrefix = "quest.accept.rep|";

    private readonly Dictionary<string, FactionDefinition> activeFactions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JurisdictionDefinition> activeJurisdictions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SettlementCivics> settlementCivicsBySite = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SettlementPopulace> populaceBySite = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GeneratedNpc> generatedNpcs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GeneratedDialogue> generatedDialogues = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GeneratedMerchant> generatedMerchants = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RadiantQuestInstance> radiantQuests = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RadiantQuestInstance> pendingRadiantOffers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> radiantOfferSequences = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> unlockedRadiantTemplates = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RolledLoot> rolledContainerLoot = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RolledEncounter> rolledSiteEncounters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SceneMutationState> sceneMutations = new(StringComparer.OrdinalIgnoreCase);
    private NameUniquenessRegistry nameRegistry = new();
    private OverlandMap? overlandMap;
    private GameContent? contentReference;

    /// <summary>Gets generated world civic roster when this runtime belongs to a procedural world.</summary>
    public WorldCivics? GeneratedCivics { get; private set; }

    /// <summary>Gets the generated overland map associated with this runtime, when set.</summary>
    public OverlandMap? OverlandMap => this.overlandMap;

    /// <summary>Gets the shared procedural name uniqueness registry for this runtime.</summary>
    public NameUniquenessRegistry NameRegistry => this.nameRegistry;

    /// <summary>Gets all instantiated radiant quests (active, completed, failed, expired, reassigned) keyed by quest id.</summary>
    public IReadOnlyDictionary<string, RadiantQuestInstance> RadiantQuests => this.radiantQuests;

    /// <summary>Gets pending (unaccepted) radiant quest offers keyed by giver NPC id.</summary>
    public IReadOnlyDictionary<string, RadiantQuestInstance> PendingRadiantOffers => this.pendingRadiantOffers;

    /// <summary>Gets lazily rolled container/site loot keyed by "siteId|lootId".</summary>
    public IReadOnlyDictionary<string, RolledLoot> RolledContainerLoot => this.rolledContainerLoot;

    /// <summary>Gets lazily rolled site encounter compositions keyed by "siteId|zoneId".</summary>
    public IReadOnlyDictionary<string, RolledEncounter> RolledSiteEncounters => this.rolledSiteEncounters;

    /// <summary>Gets templates unlocked by completed radiant quest rewards and follow-ups.</summary>
    public IReadOnlySet<string> UnlockedRadiantTemplates => this.unlockedRadiantTemplates;

    /// <summary>Gets per-scene mutation overlays keyed by scene id.</summary>
    public IReadOnlyDictionary<string, SceneMutationState> SceneMutations => this.sceneMutations;

    /// <summary>
    /// Exports the mutable runtime state as a serializable snapshot for persistence.
    /// </summary>
    /// <returns>Immutable snapshot of current runtime state.</returns>
    public WorldRuntimeState ExportState()
    {
        var quests = new Dictionary<string, QuestRuntimeSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in this.Quests)
        {
            quests[kvp.Key] = new QuestRuntimeSnapshot(
                kvp.Value.QuestId,
                kvp.Value.Status,
                kvp.Value.StageId,
                new Dictionary<string, int>(kvp.Value.ObjectiveCounts, StringComparer.OrdinalIgnoreCase));
        }

        var merchants = new Dictionary<string, MerchantRuntimeSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in this.Merchants)
        {
            merchants[kvp.Key] = new MerchantRuntimeSnapshot(
                kvp.Value.MerchantId,
                kvp.Value.Copper,
                new Dictionary<string, int>(kvp.Value.Stock, StringComparer.OrdinalIgnoreCase),
                kvp.Value.Buyback
                    .Select(entry => new MerchantBuybackRecord(
                        entry.BuybackId,
                        entry.Entry,
                        entry.UnitPriceCopper))
                    .ToArray());
        }

        var jurisdictions = new Dictionary<string, JurisdictionRuntimeSnapshot>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in this.Jurisdictions)
        {
            jurisdictions[kvp.Key] = new JurisdictionRuntimeSnapshot(kvp.Key, kvp.Value.Heat, kvp.Value.BountyCopper);
        }

        var sceneMutationsCopy = new Dictionary<string, SceneMutationState>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in this.sceneMutations)
        {
            sceneMutationsCopy[kvp.Key] = new SceneMutationState(
                kvp.Value.SceneId,
                new Dictionary<string, DoorRuntimeState>(kvp.Value.Doors, StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, TrapRuntimeState>(kvp.Value.Traps, StringComparer.OrdinalIgnoreCase),
                kvp.Value.ClearedMarkerIds.ToArray());
        }

        return new WorldRuntimeState
        {
            Variables = new Dictionary<string, string>(this.Variables, StringComparer.OrdinalIgnoreCase),
            FactionReputations = new Dictionary<string, int>(this.FactionReputations, StringComparer.OrdinalIgnoreCase),
            NpcAttitudes = new Dictionary<string, NpcAttitude>(this.NpcAttitudes, StringComparer.OrdinalIgnoreCase),
            RegionStates = new Dictionary<string, string>(this.RegionStates, StringComparer.OrdinalIgnoreCase),
            Discoveries = this.Discoveries.ToArray(),
            Quests = quests,
            Merchants = merchants,
            Jurisdictions = jurisdictions,
            ActiveDialogues = this.ActiveDialogues
                .Select(kvp => new ActiveDialogueSnapshot(kvp.Key, kvp.Value.DialogueId, kvp.Value.NodeId))
                .ToArray(),
            RadiantQuests = new Dictionary<string, RadiantQuestInstance>(this.radiantQuests, StringComparer.OrdinalIgnoreCase),
            PendingRadiantOffers = new Dictionary<string, RadiantQuestInstance>(this.pendingRadiantOffers, StringComparer.OrdinalIgnoreCase),
            RadiantOfferSequences = new Dictionary<string, int>(this.radiantOfferSequences, StringComparer.OrdinalIgnoreCase),
            UnlockedRadiantTemplates = this.unlockedRadiantTemplates.ToArray(),
            RolledContainerLoot = new Dictionary<string, RolledLoot>(this.rolledContainerLoot, StringComparer.OrdinalIgnoreCase),
            RolledSiteEncounters = new Dictionary<string, RolledEncounter>(this.rolledSiteEncounters, StringComparer.OrdinalIgnoreCase),
            SceneMutations = sceneMutationsCopy,
            NameUniqueness = this.nameRegistry.ExportState(),
        };
    }

    /// <summary>
    /// Imports a previously persisted runtime snapshot into this runtime, replacing mutable state.
    /// Deterministic content caches (civics, populace, generated definitions) are regenerated separately.
    /// </summary>
    /// <param name="state">Runtime snapshot to import, or null for no-op.</param>
    public void ImportState(WorldRuntimeState? state)
    {
        if (state is null)
        {
            return;
        }

        this.Variables.Clear();
        foreach (var kvp in state.Variables)
        {
            this.Variables[kvp.Key] = kvp.Value;
        }

        this.FactionReputations.Clear();
        foreach (var kvp in state.FactionReputations)
        {
            this.FactionReputations[kvp.Key] = kvp.Value;
        }

        this.NpcAttitudes.Clear();
        foreach (var kvp in state.NpcAttitudes)
        {
            this.NpcAttitudes[kvp.Key] = kvp.Value;
        }

        this.RegionStates.Clear();
        foreach (var kvp in state.RegionStates)
        {
            this.RegionStates[kvp.Key] = kvp.Value;
        }

        this.Discoveries.Clear();
        foreach (var discovery in state.Discoveries)
        {
            this.Discoveries.Add(discovery);
        }

        this.Quests.Clear();
        foreach (var kvp in state.Quests)
        {
            var entry = new QuestRuntimeEntry
            {
                QuestId = kvp.Value.QuestId,
                Status = kvp.Value.Status,
                StageId = kvp.Value.StageId,
            };
            foreach (var objective in kvp.Value.ObjectiveCounts)
            {
                entry.ObjectiveCounts[objective.Key] = objective.Value;
            }

            this.Quests[kvp.Key] = entry;
        }

        this.Merchants.Clear();
        foreach (var kvp in state.Merchants)
        {
            var merchant = new MerchantRuntimeState
            {
                MerchantId = kvp.Value.MerchantId,
                Copper = kvp.Value.Copper,
            };
            foreach (var stock in kvp.Value.Stock)
            {
                merchant.Stock[stock.Key] = stock.Value;
            }

            foreach (var buyback in kvp.Value.BuybackEntries)
            {
                merchant.Buyback.Add(new MerchantBuybackRuntimeEntry
                {
                    BuybackId = buyback.BuybackId,
                    Entry = buyback.Entry,
                    UnitPriceCopper = buyback.UnitPriceCopper,
                });
            }

            this.Merchants[kvp.Key] = merchant;
        }

        this.Jurisdictions.Clear();
        foreach (var kvp in state.Jurisdictions)
        {
            this.Jurisdictions[kvp.Key] = (kvp.Value.Heat, kvp.Value.BountyCopper);
        }

        this.ActiveDialogues.Clear();
        foreach (var dialogue in state.ActiveDialogues)
        {
            this.ActiveDialogues[dialogue.PlayerId] = (dialogue.DialogueId, dialogue.NodeId);
        }

        this.radiantQuests.Clear();
        foreach (var kvp in state.RadiantQuests)
        {
            this.radiantQuests[kvp.Key] = kvp.Value;
        }

        this.pendingRadiantOffers.Clear();
        foreach (var kvp in state.PendingRadiantOffers)
        {
            this.pendingRadiantOffers[kvp.Key] = kvp.Value;
        }

        this.radiantOfferSequences.Clear();
        foreach (var kvp in state.RadiantOfferSequences)
        {
            this.radiantOfferSequences[kvp.Key] = kvp.Value;
        }

        this.unlockedRadiantTemplates.Clear();
        foreach (var templateId in state.UnlockedRadiantTemplates)
        {
            this.unlockedRadiantTemplates.Add(templateId);
        }

        this.rolledContainerLoot.Clear();
        foreach (var kvp in state.RolledContainerLoot)
        {
            this.rolledContainerLoot[kvp.Key] = kvp.Value;
        }

        this.rolledSiteEncounters.Clear();
        foreach (var kvp in state.RolledSiteEncounters)
        {
            this.rolledSiteEncounters[kvp.Key] = kvp.Value;
        }

        this.sceneMutations.Clear();
        foreach (var kvp in state.SceneMutations)
        {
            this.sceneMutations[kvp.Key] = new SceneMutationState(
                kvp.Value.SceneId,
                new Dictionary<string, DoorRuntimeState>(kvp.Value.Doors, StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, TrapRuntimeState>(kvp.Value.Traps, StringComparer.OrdinalIgnoreCase),
                kvp.Value.ClearedMarkerIds.ToArray());
        }

        this.nameRegistry = new NameUniquenessRegistry(state.NameUniqueness);
    }

    /// <summary>
    /// Creates a naming context bound to this runtime's world seed, overland map, culture roster, and name registry.
    /// </summary>
    /// <param name="content">Composed game content.</param>
    /// <returns>Shared naming context for deterministic name generation.</returns>
    public NameGenerationContext CreateNamingContext(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var seed = this.GeneratedCivics?.WorldSeed ?? 0UL;
        if (this.overlandMap is not null)
        {
            var roster = NameGenerator.SelectWorldCultures(seed, content, this.overlandMap);
            return new NameGenerationContext(seed, content, roster, this.nameRegistry, this.overlandMap);
        }

        return new NameGenerationContext(seed, content, NameGenerator.SelectFallbackCultures(content), this.nameRegistry, map: null);
    }

    /// <summary>
    /// Captures the mutable door/trap state of a scene into its compact mutation overlay.
    /// </summary>
    /// <param name="sceneId">Scene id being left or saved.</param>
    /// <param name="exploration">Exploration state for that scene.</param>
    /// <returns>True when the scene has persisted mutations after capture.</returns>
    public bool CaptureSceneMutation(string sceneId, ExplorationState? exploration)
    {
        if (string.IsNullOrWhiteSpace(sceneId) || exploration is null)
        {
            return false;
        }

        var doors = new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in exploration.Doors)
        {
            if (kvp.Value.Open || kvp.Value.Discovered || kvp.Value.Unlocked)
            {
                doors[kvp.Key] = kvp.Value;
            }
        }

        var traps = new Dictionary<string, TrapRuntimeState>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in exploration.Traps)
        {
            if (kvp.Value.Detected || kvp.Value.Disarmed || kvp.Value.Triggered)
            {
                traps[kvp.Key] = kvp.Value;
            }
        }

        var existingMarkers = this.sceneMutations.TryGetValue(sceneId, out var existing)
            ? existing.ClearedMarkerIds
            : Array.Empty<string>();
        if (doors.Count == 0 && traps.Count == 0 && existingMarkers.Count == 0)
        {
            this.sceneMutations.Remove(sceneId);
            return false;
        }

        this.sceneMutations[sceneId] = new SceneMutationState(sceneId, doors, traps, existingMarkers.ToArray());
        return true;
    }

    /// <summary>
    /// Applies a stored per-scene mutation overlay to an entered scene's exploration state.
    /// </summary>
    /// <param name="sceneId">Scene id.</param>
    /// <param name="state">State after entering the scene.</param>
    /// <returns>State with persisted door/trap mutations applied.</returns>
    public GameState ApplySceneMutation(string sceneId, GameState state)
    {
        if (state.Exploration is null ||
            !string.Equals(state.Exploration.SceneId, sceneId, StringComparison.OrdinalIgnoreCase) ||
            !this.sceneMutations.TryGetValue(sceneId, out var overlay))
        {
            return state;
        }

        var doors = new Dictionary<string, DoorRuntimeState>(state.Exploration.Doors, StringComparer.OrdinalIgnoreCase);
        foreach (var door in overlay.Doors.Values)
        {
            if (doors.ContainsKey(door.DoorId))
            {
                doors[door.DoorId] = door;
            }
        }

        var traps = new Dictionary<string, TrapRuntimeState>(state.Exploration.Traps, StringComparer.OrdinalIgnoreCase);
        foreach (var trap in overlay.Traps.Values)
        {
            if (traps.ContainsKey(trap.TrapId))
            {
                traps[trap.TrapId] = trap;
            }
        }

        return state with
        {
            Exploration = state.Exploration with { Doors = doors, Traps = traps },
        };
    }

    /// <summary>
    /// Marks a realized procedural site as mutated when its scene mapping matches the given scene id.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="sceneId">Scene id whose site should be marked mutated.</param>
    /// <returns>Updated state.</returns>
    public GameState MarkSiteMutated(GameState state, string sceneId)
    {
        if (state.ProceduralWorld?.RealizedSites is null || string.IsNullOrWhiteSpace(sceneId))
        {
            return state;
        }

        var siteId = this.ResolveSiteIdForScene(sceneId);
        if (siteId is null ||
            !state.ProceduralWorld.RealizedSites.TryGetValue(siteId, out var record) ||
            record.Mutated)
        {
            return state;
        }

        var records = new Dictionary<string, RealizedSiteRecord>(state.ProceduralWorld.RealizedSites, StringComparer.OrdinalIgnoreCase)
        {
            [siteId] = record with { Mutated = true },
        };
        return state with { ProceduralWorld = state.ProceduralWorld with { RealizedSites = records } };
    }

    /// <summary>
    /// Marks the realized procedural site matching a scene or site id as visited.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="sceneId">Scene id or site id entered by the party.</param>
    /// <returns>Updated state.</returns>
    public GameState MarkSiteVisited(GameState state, string sceneId)
        => this.UpdateSiteRecord(state, sceneId, record => record with { Discovered = true, Visited = true });

    /// <summary>
    /// Marks the realized procedural site matching a scene or site id as cleared.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="sceneId">Scene id or site id cleared by the party.</param>
    /// <returns>Updated state.</returns>
    public GameState MarkSiteCleared(GameState state, string sceneId)
        => this.UpdateSiteRecord(state, sceneId, record => record with { Cleared = true });

    /// <summary>
    /// Reveals a quest target scene/site on the procedural overland map without changing party position or clock.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="sceneId">Target scene id or site id.</param>
    /// <returns>Updated state.</returns>
    public GameState RevealQuestTargetScene(GameState state, string? sceneId)
    {
        if (state.ProceduralWorld is not { } procedural || this.overlandMap is null || string.IsNullOrWhiteSpace(sceneId))
        {
            return state;
        }

        var siteId = this.ResolveSiteIdForScene(sceneId);
        if (siteId is null || !this.overlandMap.Sites.TryGetValue(siteId, out var site))
        {
            return state;
        }

        var realized = new Dictionary<string, RealizedSiteRecord>(procedural.RealizedSites, StringComparer.OrdinalIgnoreCase);
        realized[site.SiteId] = realized.TryGetValue(site.SiteId, out var existing)
            ? existing with { Discovered = true }
            : new RealizedSiteRecord(site.SiteId, site.TemplateId, Discovered: true, Mutated: false, RealizedAtSeconds: state.Clock.ElapsedSeconds);
        var revealed = new HashSet<OverlandCoordinate>(procedural.RevealedTiles)
        {
            new OverlandCoordinate(site.X, site.Y),
        };
        return state with
        {
            ProceduralWorld = procedural with
            {
                RealizedSites = realized,
                RevealedTiles = revealed.OrderBy(c => c.Y).ThenBy(c => c.X).ToList(),
            },
        };
    }

    private string? ResolveSiteIdForScene(string sceneId)
    {
        if (sceneId.StartsWith("scene-", StringComparison.OrdinalIgnoreCase))
        {
            return sceneId["scene-".Length..];
        }

        return this.overlandMap?.Sites.ContainsKey(sceneId) == true ? sceneId : null;
    }

    private GameState UpdateSiteRecord(GameState state, string sceneId, Func<RealizedSiteRecord, RealizedSiteRecord> update)
    {
        if (state.ProceduralWorld is not { } procedural || string.IsNullOrWhiteSpace(sceneId))
        {
            return state;
        }

        var siteId = this.ResolveSiteIdForScene(sceneId);
        if (siteId is null)
        {
            return state;
        }

        if (!procedural.RealizedSites.TryGetValue(siteId, out var record))
        {
            if (this.overlandMap is null || !this.overlandMap.Sites.TryGetValue(siteId, out var site))
            {
                return state;
            }

            record = new RealizedSiteRecord(site.SiteId, site.TemplateId, Discovered: true, Mutated: false, RealizedAtSeconds: state.Clock.ElapsedSeconds);
        }

        var updated = update(record);
        if (updated == record)
        {
            return state;
        }

        var records = new Dictionary<string, RealizedSiteRecord>(procedural.RealizedSites, StringComparer.OrdinalIgnoreCase)
        {
            [siteId] = updated,
        };
        return state with { ProceduralWorld = procedural with { RealizedSites = records } };
    }

    /// <summary>Associates the procedural overland map with this runtime for quest target binding and reveal.</summary>
    /// <param name="map">Generated overland map.</param>
    public void SetOverlandMap(OverlandMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        this.overlandMap ??= map;
    }

    /// <summary>Gets active factions for this session (generated roster in procedural worlds; static content otherwise).</summary>
    public IReadOnlyDictionary<string, FactionDefinition> ActiveFactions => this.activeFactions;

    /// <summary>Gets active jurisdictions for this session (generated per settlement in procedural worlds; static content otherwise).</summary>
    public IReadOnlyDictionary<string, JurisdictionDefinition> ActiveJurisdictions => this.activeJurisdictions;

    /// <summary>Gets string/enum world variables.</summary>
    public Dictionary<string, string> Variables { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets faction reputations keyed by faction id.</summary>
    public Dictionary<string, int> FactionReputations { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets NPC attitudes keyed by NPC id.</summary>
    public Dictionary<string, NpcAttitude> NpcAttitudes { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets region states keyed by region id.</summary>
    public Dictionary<string, string> RegionStates { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets unlocked discovery ids.</summary>
    public HashSet<string> Discoveries { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets active/completed/failed quests keyed by quest id.</summary>
    public Dictionary<string, QuestRuntimeEntry> Quests { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets merchant runtime states keyed by merchant id.</summary>
    public Dictionary<string, MerchantRuntimeState> Merchants { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets jurisdiction heat and bounty keyed by jurisdiction id.</summary>
    public Dictionary<string, (int Heat, int BountyCopper)> Jurisdictions { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets active dialogue state per player id.</summary>
    public Dictionary<Guid, (string DialogueId, string NodeId)> ActiveDialogues { get; } = new();

    /// <summary>Initializes defaults from the session's composed GameContent (hand-crafted campaigns).</summary>
    /// <param name="content">Composed GameContent.</param>
    /// <param name="nameRegistry">Optional shared name uniqueness registry.</param>
    /// <returns>Initialized runtime state.</returns>
    public static SessionWorldRuntime Create(GameContent content, NameUniquenessRegistry? nameRegistry = null)
    {
        var runtime = new SessionWorldRuntime { contentReference = content, nameRegistry = nameRegistry ?? new NameUniquenessRegistry() };
        runtime.SeedCatalogsAndMerchants(content, includeCatalogFactions: true, includeCatalogNpcs: true, includeStaticMerchants: true);

        foreach (var faction in content.Factions.Values)
        {
            runtime.activeFactions[faction.Id] = faction;
            runtime.FactionReputations.TryAdd(faction.Id, 0);
        }

        foreach (var jurisdiction in content.Jurisdictions.Values)
        {
            runtime.activeJurisdictions[jurisdiction.Id] = jurisdiction;
            runtime.Jurisdictions.TryAdd(jurisdiction.Id, (0, 0));
        }

        return runtime;
    }

    /// <summary>
    /// Initializes runtime state for a procedural world using generated-only active factions and jurisdictions.
    /// Static pack factions remain resolvable for content references but are not seeded as active world factions.
    /// </summary>
    /// <param name="content">Composed GameContent.</param>
    /// <param name="worldCivics">Generated world civic roster.</param>
    /// <param name="nameRegistry">Optional shared name uniqueness registry.</param>
    /// <returns>Initialized procedural-world runtime state.</returns>
    public static SessionWorldRuntime CreateForProceduralWorld(
        GameContent content,
        WorldCivics worldCivics,
        NameUniquenessRegistry? nameRegistry = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(worldCivics);
        var runtime = new SessionWorldRuntime
        {
            contentReference = content,
            GeneratedCivics = worldCivics,
            nameRegistry = nameRegistry ?? new NameUniquenessRegistry(),
        };
        runtime.SeedCatalogsAndMerchants(content, includeCatalogFactions: false, includeCatalogNpcs: false, includeStaticMerchants: false);

        foreach (var generatedFaction in worldCivics.Factions)
        {
            var definition = generatedFaction.Definition;
            runtime.activeFactions[definition.Id] = definition;
            var initial = definition.ReputationScale?.StartingValue ?? definition.ReputationScale?.DefaultValue ?? 0;
            runtime.FactionReputations[definition.Id] = initial;
        }

        return runtime;
    }

    /// <summary>Lazily generates and caches settlement civics for a procedural-world settlement, seeding jurisdiction state.</summary>
    /// <param name="site">Settlement overland site.</param>
    /// <param name="content">Composed GameContent.</param>
    /// <param name="isStartingSite">Whether this is the party's starting settlement.</param>
    /// <returns>Cached or newly generated settlement civics.</returns>
    public SettlementCivics GetOrGenerateSettlementCivics(OverlandSite site, GameContent content, bool isStartingSite = false)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(content);
        if (this.GeneratedCivics is null)
        {
            throw new InvalidOperationException("Settlement civics can only be generated for a procedural-world runtime created with CreateForProceduralWorld.");
        }

        if (this.settlementCivicsBySite.TryGetValue(site.SiteId, out var existing))
        {
            return existing;
        }

        var civics = CivicsGenerator.GenerateSettlementCivics(this.GeneratedCivics, site, content, isStartingSite);
        this.settlementCivicsBySite[site.SiteId] = civics;
        this.activeJurisdictions[civics.Jurisdiction.Id] = civics.Jurisdiction;
        this.Jurisdictions.TryAdd(civics.Jurisdiction.Id, (0, 0));
        this.FactionReputations.TryAdd(civics.ControllingFactionId, 0);
        return civics;
    }

    /// <summary>Attempts to retrieve cached settlement civics for a site.</summary>
    /// <param name="siteId">Settlement site id.</param>
    /// <param name="civics">Cached civics when present.</param>
    /// <returns>True when settlement civics have been generated.</returns>
    public bool TryGetSettlementCivics(string siteId, out SettlementCivics? civics)
        => this.settlementCivicsBySite.TryGetValue(siteId, out civics);

    /// <summary>Gets the cached generated jurisdiction for a settlement site.</summary>
    /// <param name="siteId">Settlement site id.</param>
    /// <returns>Generated jurisdiction or null when not yet generated.</returns>
    public JurisdictionDefinition? GetJurisdictionForSite(string siteId)
        => this.settlementCivicsBySite.TryGetValue(siteId, out var civics) ? civics.Jurisdiction : null;

    /// <summary>Gets the cached generated economy policy for a settlement site.</summary>
    /// <param name="siteId">Settlement site id.</param>
    /// <returns>Generated economy policy or null when not yet generated.</returns>
    public EconomyPolicyDefinition? GetEconomyPolicyForSite(string siteId)
        => this.settlementCivicsBySite.TryGetValue(siteId, out var civics) ? civics.EconomyPolicy : null;

    /// <summary>
    /// Lazily generates and caches a settlement populace (NPCs, merchants, and dialogue graphs) for a procedural-world
    /// settlement, seeding generated NPC attitudes and merchant runtime state.
    /// </summary>
    /// <param name="site">Settlement overland site.</param>
    /// <param name="map">Generated overland map.</param>
    /// <param name="content">Composed GameContent.</param>
    /// <param name="isStartingSite">Whether this is the party's starting settlement.</param>
    /// <param name="settlement">Optional pre-generated settlement; generated from the map when null.</param>
    /// <returns>Cached or newly generated settlement populace.</returns>
    public SettlementPopulace GetOrGenerateSettlementPopulace(
        OverlandSite site,
        OverlandMap map,
        GameContent content,
        bool isStartingSite = false,
        GeneratedSettlement? settlement = null)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(content);
        if (this.GeneratedCivics is null)
        {
            throw new InvalidOperationException("Settlement populace can only be generated for a procedural-world runtime created with CreateForProceduralWorld.");
        }

        if (this.populaceBySite.TryGetValue(site.SiteId, out var existing))
        {
            return existing;
        }

        this.overlandMap ??= map;
        var naming = this.CreateNamingContext(content);
        var civics = this.GetOrGenerateSettlementCivics(site, content, isStartingSite);
        settlement ??= SettlementGenerator.GenerateForSite(map, site, content, naming).Value;
        var populace = PopulaceGenerator.GenerateSettlementPopulace(
            this.GeneratedCivics.WorldSeed,
            map,
            site,
            settlement,
            content,
            this.GeneratedCivics,
            civics,
            this.nameRegistry);
        this.populaceBySite[site.SiteId] = populace;
        foreach (var npc in populace.Npcs)
        {
            this.generatedNpcs[npc.NpcId] = npc;
            this.NpcAttitudes.TryAdd(npc.NpcId, npc.Attitude);
        }

        foreach (var dialogue in populace.Dialogues)
        {
            this.generatedDialogues[dialogue.DialogueId] = dialogue;
        }

        foreach (var merchant in populace.Merchants)
        {
            this.generatedMerchants[merchant.MerchantId] = merchant;
            if (!this.Merchants.ContainsKey(merchant.MerchantId))
            {
                this.Merchants[merchant.MerchantId] = CreateMerchantRuntimeState(merchant.Definition);
            }
        }

        return populace;
    }

    /// <summary>Attempts to retrieve cached settlement populace for a site.</summary>
    /// <param name="siteId">Settlement site id.</param>
    /// <param name="populace">Cached populace when present.</param>
    /// <returns>True when settlement populace has been generated.</returns>
    public bool TryGetSettlementPopulace(string siteId, out SettlementPopulace? populace)
        => this.populaceBySite.TryGetValue(siteId, out populace);

    /// <summary>Finds a generated NPC by id.</summary>
    /// <param name="npcId">Generated NPC id.</param>
    /// <returns>Generated NPC or null when not generated/found.</returns>
    public GeneratedNpc? FindGeneratedNpc(string npcId)
        => this.generatedNpcs.TryGetValue(npcId, out var npc) ? npc : null;

    /// <summary>Finds a generated dialogue by dialogue id or bound NPC id.</summary>
    /// <param name="dialogueOrNpcId">Generated dialogue id or bound generated NPC id.</param>
    /// <returns>Generated dialogue or null when not generated/found.</returns>
    public GeneratedDialogue? FindGeneratedDialogue(string dialogueOrNpcId)
    {
        if (this.generatedDialogues.TryGetValue(dialogueOrNpcId, out var dialogue))
        {
            return dialogue;
        }

        foreach (var candidate in this.generatedDialogues.Values)
        {
            if (string.Equals(candidate.NpcId, dialogueOrNpcId, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Finds a generated merchant by id.</summary>
    /// <param name="merchantId">Generated merchant id.</param>
    /// <returns>Generated merchant or null when not generated/found.</returns>
    public GeneratedMerchant? FindGeneratedMerchant(string merchantId)
        => this.generatedMerchants.TryGetValue(merchantId, out var merchant) ? merchant : null;

    /// <summary>Gets generated NPCs located in a scene.</summary>
    /// <param name="sceneId">Scene id.</param>
    /// <returns>Generated NPCs in the scene.</returns>
    public IEnumerable<GeneratedNpc> GetGeneratedNpcsForScene(string sceneId)
        => this.generatedNpcs.Values.Where(n => string.Equals(n.SceneId, sceneId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets generated merchants located in a scene.</summary>
    /// <param name="sceneId">Scene id.</param>
    /// <returns>Generated merchants in the scene.</returns>
    public IEnumerable<GeneratedMerchant> GetGeneratedMerchantsForScene(string sceneId)
        => this.generatedMerchants.Values.Where(m => string.Equals(m.SceneId, sceneId, StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets radiant quests associated with a giver NPC.</summary>
    /// <param name="giverNpcId">Generated giver NPC id.</param>
    /// <returns>Quests ordered by quest id.</returns>
    public IEnumerable<RadiantQuestInstance> GetRadiantQuestsForGiver(string giverNpcId)
        => this.radiantQuests.Values
            .Where(q => string.Equals(q.GiverNpcId, giverNpcId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(q => q.QuestId, StringComparer.Ordinal);

    /// <summary>Gets the ready-to-turn-in radiant quest for a giver, if any.</summary>
    /// <param name="giverNpcId">Generated giver NPC id.</param>
    /// <returns>Ready quest or null.</returns>
    public RadiantQuestInstance? GetReadyRadiantQuestForGiver(string giverNpcId)
        => this.radiantQuests.Values
            .Where(q => q.Status == RadiantQuestStatus.ReadyToTurnIn &&
                        string.Equals(q.GiverNpcId, giverNpcId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(q => q.QuestId, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>Gets the active (or ready) radiant quest for a giver, if any.</summary>
    /// <param name="giverNpcId">Generated giver NPC id.</param>
    /// <returns>Active quest or null.</returns>
    public RadiantQuestInstance? GetActiveRadiantQuestForGiver(string giverNpcId)
        => this.radiantQuests.Values
            .Where(q => (q.Status == RadiantQuestStatus.Active || q.Status == RadiantQuestStatus.ReadyToTurnIn) &&
                        string.Equals(q.GiverNpcId, giverNpcId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(q => q.QuestId, StringComparer.Ordinal)
            .FirstOrDefault();

    /// <summary>
    /// Resolves talk-time quest tokens in a generated dialogue using the giver's active radiant quest or a
    /// freshly prepared deterministic pending offer.
    /// </summary>
    /// <param name="generated">Generated dialogue.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Optional feedback sink.</param>
    /// <returns>Resolved dialogue definition.</returns>
    public DialogueDefinition ResolveGeneratedDialogueForTalk(
        GeneratedDialogue generated,
        GameState state,
        Character actor,
        GameContent content,
        List<string>? feedback = null)
    {
        ArgumentNullException.ThrowIfNull(generated);
        this.ApplyRadiantExpiry(state, feedback);
        var npc = this.FindGeneratedNpc(generated.NpcId);
        RadiantQuestInstance? questContext = npc is null ? null : this.GetActiveRadiantQuestForGiver(generated.NpcId);
        if (questContext is null &&
            npc is not null &&
            content.DialogueArchetypes.TryGetValue(generated.ArchetypeId, out var archetype) &&
            (archetype.RequiresQuestTemplate ||
             archetype.EligibleQuestTemplateCategories is { Count: > 0 } ||
             archetype.EligibleQuestTemplateIds is { Count: > 0 }))
        {
            questContext = this.PrepareRadiantOffer(state, actor, content, generated.NpcId, feedback);
        }

        if (questContext is null)
        {
            this.pendingRadiantOffers.TryGetValue(generated.NpcId, out questContext);
        }

        var settlementName = "the frontier";
        if (this.overlandMap is not null && npc is not null)
        {
            var site = this.overlandMap.Sites.Values.FirstOrDefault(s =>
                string.Equals($"scene-{s.SiteId}", npc.SceneId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.SiteId, npc.SceneId, StringComparison.OrdinalIgnoreCase));
            if (site is not null)
            {
                settlementName = site.Name;
            }
        }

        var resolved = QuestRules.ResolveGeneratedDialogue(generated, questContext, settlementName);
        if (questContext is { Status: RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn })
        {
            var progress = string.Join("; ", questContext.Objectives.Select(o =>
                $"{o.Description} ({o.CurrentCount}/{o.RequiredCount})"));
            var speaker = npc?.Name ?? resolved.Nodes.FirstOrDefault()?.Speaker ?? "Quest Giver";
            var text = questContext.Status == RadiantQuestStatus.ReadyToTurnIn
                ? $"{questContext.CompletionText} ({progress})"
                : $"I am still waiting on: {questContext.Title}. {progress}".TrimEnd();
            var node = new DialogueNodeDefinition(
                Id: "quest-active-status",
                Speaker: speaker,
                Text: text,
                Choices: new[]
                {
                    new DialogueChoiceDefinition(
                        Id: "leave-active-quest",
                        Text: "I will get it done.",
                        EndsDialogue: true),
                });
            return resolved with
            {
                EntryNodeId = node.Id,
                Nodes = new[] { node },
            };
        }

        return resolved;
    }

    /// <summary>
    /// Lazily selects and instantiates the current deterministic radiant quest offer for a generated giver NPC,
    /// caching it until accepted or eligibility changes.
    /// </summary>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character (used for conditions).</param>
    /// <param name="content">Composed content.</param>
    /// <param name="giverNpcId">Generated giver NPC id.</param>
    /// <param name="feedback">Optional feedback sink.</param>
    /// <returns>Pending offer or null when no eligible template exists.</returns>
    public RadiantQuestInstance? PrepareRadiantOffer(
        GameState state,
        Character actor,
        GameContent content,
        string giverNpcId,
        List<string>? feedback = null)
    {
        if (this.GeneratedCivics is null || this.overlandMap is null)
        {
            return null;
        }

        this.ApplyRadiantExpiry(state, feedback);
        var giverNpc = this.FindGeneratedNpc(giverNpcId);
        if (giverNpc is null)
        {
            return null;
        }

        if (this.GetActiveRadiantQuestForGiver(giverNpcId) is not null)
        {
            return null;
        }

        var now = state.Clock.ElapsedSeconds;
        var world = this.BuildRadiantWorldView(state, actor, content, giverNpc);
        if (world is null)
        {
            return null;
        }

        var history = this.BuildRadiantHistory(state, content);
        if (this.pendingRadiantOffers.TryGetValue(giverNpcId, out var pending))
        {
            if (content.QuestTemplates.TryGetValue(pending.TemplateId, out var pendingTemplate) &&
                QuestRules.IsEligibleForOffer(pendingTemplate, content, world, history, now))
            {
                return pending;
            }

            this.pendingRadiantOffers.Remove(giverNpcId);
        }

        var sequence = this.radiantOfferSequences.GetValueOrDefault(giverNpcId) + 1;
        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var attempt = 0; attempt < 32; attempt++)
        {
            var template = QuestRules.SelectOfferTemplate(content, world, history, now, this.GeneratedCivics.WorldSeed, sequence, excluded);
            if (template is null)
            {
                break;
            }

            excluded.Add(template.Id);
            var questId = QuestRules.BuildQuestId(template.Id, giverNpcId, sequence);
            var build = QuestRules.BuildQuestInstance(template, content, world, questId, sequence, now, this.GeneratedCivics.WorldSeed, this.CreateNamingContext(content));
            if (!build.Success || build.Instance is null)
            {
                continue;
            }

            this.radiantOfferSequences[giverNpcId] = sequence;
            this.pendingRadiantOffers[giverNpcId] = build.Instance;
            return build.Instance;
        }

        feedback?.Add($"{giverNpc.Name} has no work available right now. The frontier is quiet for now. Check back later.");
        return null;
    }

    /// <summary>Accepts the pending radiant quest offer for a giver and reveals its bound site target.</summary>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="giverNpcId">Generated giver NPC id (or template id hint resolved against pending offers).</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and accepted quest instance when successful.</returns>
    public (GameState State, RadiantQuestInstance? Quest) AcceptRadiantOffer(
        GameState state,
        Character actor,
        GameContent content,
        string giverNpcId,
        List<string> feedback)
    {
        var resolvedGiverId = giverNpcId;
        if (!this.pendingRadiantOffers.ContainsKey(resolvedGiverId) && !string.IsNullOrWhiteSpace(giverNpcId))
        {
            var byTemplate = this.pendingRadiantOffers.Values.FirstOrDefault(o =>
                string.Equals(o.TemplateId, giverNpcId, StringComparison.OrdinalIgnoreCase));
            if (byTemplate is not null)
            {
                resolvedGiverId = byTemplate.GiverNpcId;
            }
            else if (this.FindGeneratedNpc(giverNpcId) is not null)
            {
                resolvedGiverId = giverNpcId;
                _ = this.PrepareRadiantOffer(state, actor, content, resolvedGiverId, feedback);
            }
        }

        if (this.GetActiveRadiantQuestForGiver(resolvedGiverId) is { } alreadyActive)
        {
            feedback.Add($"Quest already active: {alreadyActive.Title}");
            return (state, null);
        }

        if (!this.pendingRadiantOffers.TryGetValue(resolvedGiverId, out var pending))
        {
            _ = this.PrepareRadiantOffer(state, actor, content, resolvedGiverId, feedback);
            if (!this.pendingRadiantOffers.TryGetValue(resolvedGiverId, out pending))
            {
                return (state, null);
            }
        }

        var active = QuestRules.AcceptOffer(pending, state.Clock.ElapsedSeconds);
        this.pendingRadiantOffers.Remove(resolvedGiverId);
        this.radiantQuests[active.QuestId] = active;
        state = this.RevealRadiantQuestSites(state, active);
        if (string.IsNullOrWhiteSpace(state.TrackedQuestId))
        {
            state = state with { TrackedQuestId = active.QuestId };
        }

        feedback.Add($"Quest Started: {active.Title} - {active.Summary}");
        foreach (var objective in active.Objectives.Where(o =>
                     o.ObjectiveType == QuestTemplateObjectiveType.Deliver &&
                     o.DeliveryGrantOnAccept &&
                     !string.IsNullOrWhiteSpace(o.DeliveryItemId)))
        {
            var cargoId = objective.DeliveryItemId!;
            if (!content.Items.TryGetValue(cargoId, out var cargoDef))
            {
                continue;
            }

            var quantity = Math.Max(1, objective.DeliveryQuantity);
            actor = actor with { Inventory = InventoryRules.AddItem(actor.Inventory, content.Items, cargoId, quantity).Inventory };
            state = UpdateActor(state, actor);
            feedback.Add($"Quest Cargo Received: {cargoDef.Name} x{quantity}.");
        }

        return (state, active);
    }

    /// <summary>Applies expiry and a typed radiant quest event across active quests.</summary>
    /// <param name="ev">Progress event.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and actor.</returns>
    public (GameState State, Character Actor) ApplyRadiantEvent(
        RadiantQuestEvent ev,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        if (this.GeneratedCivics is null)
        {
            return (state, actor);
        }

        state = this.ApplyRadiantExpiry(state, feedback);
        IReadOnlyDictionary<string, int>? itemCounts = null;
        if (ev.Kind is RadiantQuestEventKind.InventorySynced or RadiantQuestEventKind.NpcInteracted)
        {
            itemCounts = BuildPartyItemCounts(state, actor);
        }

        foreach (var quest in this.radiantQuests.Values.Where(q => q.Status == RadiantQuestStatus.Active).ToArray())
        {
            if (ev.Kind == RadiantQuestEventKind.ExplicitProgress &&
                !string.IsNullOrWhiteSpace(ev.SecondaryId) &&
                !string.Equals(ev.SecondaryId, quest.QuestId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var result = QuestRules.ApplyEvent(quest, ev, content, itemCounts);
            if (!result.Changed)
            {
                continue;
            }

            this.radiantQuests[quest.QuestId] = result.Instance;
            feedback.AddRange(result.Feedback);
            if (!string.IsNullOrWhiteSpace(result.ConsumedItemId))
            {
                actor = RemoveInventoryItems(actor, result.ConsumedItemId!, Math.Max(1, result.ConsumedItemQuantity));
                state = UpdateActor(state, actor);
            }
        }

        state = this.ClearTrackedIfTerminal(state);
        return (state, actor);
    }

    /// <summary>Records a scene/site visit for radiant Visit and Investigate objectives.</summary>
    /// <param name="sceneId">Entered scene or site id.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and actor.</returns>
    public (GameState State, Character Actor) RecordSceneVisited(
        string sceneId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        (state, actor) = this.ProgressAuthoredObjectives(state, actor, content, feedback, QuestObjectiveKind.Visit, sceneId);
        return this.ApplyRadiantEvent(new RadiantQuestEvent(RadiantQuestEventKind.SiteVisited, sceneId), state, actor, content, feedback);
    }

    /// <summary>Records an investigation interaction for radiant Investigate objectives.</summary>
    /// <param name="targetId">Investigated site/scene id.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and actor.</returns>
    public (GameState State, Character Actor) RecordInvestigation(
        string targetId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
        => this.ApplyRadiantEvent(new RadiantQuestEvent(RadiantQuestEventKind.Investigated, targetId), state, actor, content, feedback);

    /// <summary>Records a site-cleared event for radiant Clear objectives.</summary>
    /// <param name="siteOrSceneId">Cleared site or scene id.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and actor.</returns>
    public (GameState State, Character Actor) RecordSiteCleared(
        string siteOrSceneId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        var (updatedState, updatedActor) = this.ApplyRadiantEvent(
            new RadiantQuestEvent(RadiantQuestEventKind.SiteCleared, siteOrSceneId),
            state,
            actor,
            content,
            feedback);
        if (string.IsNullOrWhiteSpace(siteOrSceneId))
        {
            return (updatedState, updatedActor);
        }

        var existing = this.sceneMutations.TryGetValue(siteOrSceneId, out var overlay)
            ? overlay
            : new SceneMutationState(
                siteOrSceneId,
                new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, TrapRuntimeState>(StringComparer.OrdinalIgnoreCase),
                Array.Empty<string>());
        var markers = existing.ClearedMarkerIds.ToList();
        if (!markers.Contains(siteOrSceneId, StringComparer.OrdinalIgnoreCase))
        {
            markers.Add(siteOrSceneId);
            this.sceneMutations[siteOrSceneId] = existing with { ClearedMarkerIds = markers.ToArray() };
        }

        updatedState = this.MarkSiteMutated(updatedState, siteOrSceneId);
        updatedState = this.MarkSiteCleared(updatedState, siteOrSceneId);
        return (updatedState, updatedActor);
    }

    /// <summary>Records an NPC or merchant interaction for radiant Talk and Deliver objectives.</summary>
    /// <param name="targetId">NPC or merchant id interacted with.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and actor.</returns>
    public (GameState State, Character Actor) RecordNpcInteracted(
        string targetId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        (state, actor) = this.ProgressAuthoredObjectives(state, actor, content, feedback, QuestObjectiveKind.Interact, targetId);
        return this.ApplyRadiantEvent(new RadiantQuestEvent(RadiantQuestEventKind.NpcInteracted, targetId), state, actor, content, feedback);
    }

    /// <summary>Synchronizes radiant Collect objectives against current party inventories.</summary>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and actor.</returns>
    public (GameState State, Character Actor) SyncRadiantInventory(
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
        => this.ApplyRadiantEvent(new RadiantQuestEvent(RadiantQuestEventKind.InventorySynced), state, actor, content, feedback);

    /// <summary>Turns in a ready radiant quest, granting its pre-rolled reward bundle exactly once.</summary>
    /// <param name="quest">Ready quest instance.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character receiving rewards.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state, actor, and completed quest instance.</returns>
    public (GameState State, Character Actor, RadiantQuestInstance? Quest) CompleteRadiantQuestTurnIn(
        RadiantQuestInstance quest,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        if (quest.Status != RadiantQuestStatus.ReadyToTurnIn)
        {
            return (state, actor, null);
        }

        var completed = QuestRules.TurnIn(quest, state.Clock.ElapsedSeconds);
        this.radiantQuests[completed.QuestId] = completed;
        foreach (var templateId in completed.Rewards.UnlockedTemplateIds.Concat(completed.Rewards.FollowUpTemplateIds))
        {
            if (!string.IsNullOrWhiteSpace(templateId))
            {
                this.unlockedRadiantTemplates.Add(templateId);
            }
        }

        feedback.Add($"{completed.GiverName}: {completed.CompletionText}");
        var rewards = completed.Rewards;
        if (rewards.Xp > 0)
        {
            actor = actor with
            {
                Progression = actor.Progression with { ExperiencePoints = actor.Progression.ExperiencePoints + rewards.Xp },
            };
            state = UpdateActor(state, actor);
            feedback.Add($"Quest Reward: +{rewards.Xp} XP");
        }

        if (rewards.CurrencyCp > 0)
        {
            actor = actor with { Inventory = InventoryRules.AddCurrency(actor.Inventory, Currency.FromCopper(rewards.CurrencyCp)) };
            state = UpdateActor(state, actor);
            feedback.Add($"Quest Reward: {FormatCopper(rewards.CurrencyCp)}");
        }

        foreach (var itemGrant in rewards.Items)
        {
            if (!content.Items.TryGetValue(itemGrant.ItemId, out var itemDef))
            {
                continue;
            }

            actor = actor with
            {
                Inventory = InventoryRules.AddItem(actor.Inventory, content.Items, itemGrant.ItemId, itemGrant.Quantity).Inventory,
            };
            state = UpdateActor(state, actor);
            feedback.Add($"Quest Reward: {itemGrant.Quantity}x {itemDef.Name}");
        }

        foreach (var rep in rewards.Reputation)
        {
            var next = Math.Clamp(this.FactionReputations.GetValueOrDefault(rep.FactionId) + rep.Delta, -100, 100);
            this.FactionReputations[rep.FactionId] = next;
            var fname = this.FindFaction(rep.FactionId, content)?.Name ?? rep.FactionId;
            feedback.Add($"Quest Reward: {fname} reputation {(rep.Delta >= 0 ? "+" : string.Empty)}{rep.Delta} (now {next})");
        }

        if (rewards.Effects.Count > 0)
        {
            (state, actor) = this.ApplyEffects(rewards.Effects, state, actor, content, feedback);
            state = UpdateActor(state, actor);
        }

        feedback.Add($"Quest Completed: {completed.Title}");
        state = this.ClearTrackedIfTerminal(state);
        return (state, actor, completed);
    }

    /// <summary>Finds and turns in the ready radiant quest for a giver NPC.</summary>
    /// <param name="giverNpcId">Generated giver NPC id.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state, actor, and completed quest when present.</returns>
    public (GameState State, Character Actor, RadiantQuestInstance? Quest) TurnInRadiantQuestForGiver(
        string giverNpcId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        var ready = this.GetReadyRadiantQuestForGiver(giverNpcId);
        return ready is null
            ? (state, actor, null)
            : this.CompleteRadiantQuestTurnIn(ready, state, actor, content, feedback);
    }

    /// <summary>Lazily rolls and caches loot for a generated site loot placement.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="site">Generated site.</param>
    /// <param name="placement">Loot placement within the site.</param>
    /// <param name="partyLevel">Party level for table filters.</param>
    /// <returns>Deterministic rolled loot for the placement.</returns>
    public RolledLoot GetOrRollSiteLoot(
        GameContent content,
        GeneratedSite site,
        SiteLootPlacement placement,
        int partyLevel)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(placement);
        var key = $"{site.SiteId}|{placement.LootId}";
        if (this.rolledContainerLoot.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var loot = LootRules.RollSitePlacement(content, site, placement, partyLevel, this.GeneratedCivics?.WorldSeed ?? 0UL, this.CreateNamingContext(content));
        this.rolledContainerLoot[key] = loot;
        return loot;
    }

    /// <summary>Lazily rolls and caches a deterministic encounter composition for a generated site encounter zone.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="site">Generated site.</param>
    /// <param name="zone">Encounter zone within the site.</param>
    /// <param name="partyLevel">Average party level.</param>
    /// <param name="partySize">Party size.</param>
    /// <returns>Deterministic rolled encounter composition.</returns>
    public RolledEncounter GetOrRollSiteEncounter(
        GameContent content,
        GeneratedSite site,
        SiteEncounterZone zone,
        int partyLevel,
        int partySize)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(zone);
        var key = $"{site.SiteId}|{zone.ZoneId}";
        if (this.rolledSiteEncounters.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var worldSeed = this.GeneratedCivics?.WorldSeed ?? 0UL;
        var encounter = EncounterRules.RollDeterministic(
            content,
            zone.EncounterTableId,
            partyLevel,
            partySize,
            zone.DangerTier,
            worldSeed,
            $"world/site/{site.SiteId}/encounter/{zone.ZoneId}");

        // If the zone's authored table has no level/CR-eligible entries for this party,
        // skip it and deterministically pick another eligible table from the theme/biome or catalog.
        if (encounter.IsEmpty)
        {
            var candidateIds = new List<string>();
            if (content.WorldgenThemes.TryGetValue(site.ThemeId, out var siteTheme))
            {
                var biome = siteTheme.Biomes.FirstOrDefault(b =>
                    string.Equals(b.Id, site.BiomeId, StringComparison.OrdinalIgnoreCase));
                if (biome?.EncounterTableIds is not null)
                {
                    candidateIds.AddRange(biome.EncounterTableIds);
                }
            }

            candidateIds.AddRange(content.EncounterTables.Keys.OrderBy(id => id, StringComparer.Ordinal));
            foreach (var candidateId in candidateIds
                .Where(id => !string.Equals(id, zone.EncounterTableId, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!EncounterRules.HasEligibleEntries(content, candidateId, partyLevel, zone.DangerTier))
                {
                    continue;
                }

                var fallback = EncounterRules.RollDeterministic(
                    content,
                    candidateId,
                    partyLevel,
                    partySize,
                    zone.DangerTier,
                    worldSeed,
                    $"world/site/{site.SiteId}/encounter/{zone.ZoneId}/fallback/{candidateId}");
                if (!fallback.IsEmpty)
                {
                    encounter = fallback with
                    {
                        Diagnostics = fallback.Diagnostics
                            .Concat(new[] { $"Zone table '{zone.EncounterTableId}' had no eligible entries; used eligible table '{candidateId}'." })
                            .ToArray(),
                    };
                    break;
                }
            }
        }

        this.rolledSiteEncounters[key] = encounter;
        return encounter;
    }

    /// <summary>Checks whether a cleared-marker id has been recorded for a scene.</summary>
    /// <param name="sceneId">Scene id.</param>
    /// <param name="markerId">Marker id (for example a generated site encounter zone id).</param>
    /// <returns>True when the marker is cleared.</returns>
    public bool IsSceneMarkerCleared(string sceneId, string markerId)
        => this.sceneMutations.TryGetValue(sceneId, out var overlay) &&
           overlay.ClearedMarkerIds.Contains(markerId, StringComparer.OrdinalIgnoreCase);

    /// <summary>Records a cleared marker id for a scene, preserving existing door/trap mutation state.</summary>
    /// <param name="sceneId">Scene id.</param>
    /// <param name="markerId">Marker id to mark cleared.</param>
    public void MarkSceneMarkerCleared(string sceneId, string markerId)
    {
        if (string.IsNullOrWhiteSpace(sceneId) || string.IsNullOrWhiteSpace(markerId))
        {
            return;
        }

        var existing = this.sceneMutations.TryGetValue(sceneId, out var overlay)
            ? overlay
            : new SceneMutationState(
                sceneId,
                new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<string, TrapRuntimeState>(StringComparer.OrdinalIgnoreCase),
                Array.Empty<string>());
        var markers = existing.ClearedMarkerIds.ToList();
        if (!markers.Contains(markerId, StringComparer.OrdinalIgnoreCase))
        {
            markers.Add(markerId);
            this.sceneMutations[sceneId] = existing with { ClearedMarkerIds = markers.ToArray() };
        }
    }

    /// <summary>Gets or lazily seeds runtime wealth/stock state for a merchant definition.</summary>
    /// <param name="merchant">Merchant definition.</param>
    /// <returns>Runtime merchant state.</returns>
    public MerchantRuntimeState GetOrCreateMerchantState(MerchantDefinition merchant)
    {
        ArgumentNullException.ThrowIfNull(merchant);
        if (this.Merchants.TryGetValue(merchant.Id, out var existing))
        {
            return existing;
        }

        var state = CreateMerchantRuntimeState(merchant);
        this.Merchants[merchant.Id] = state;
        return state;
    }

    /// <summary>Resolves a faction definition by id across active factions and fallback static content.</summary>
    /// <param name="factionId">Faction id.</param>
    /// <param name="content">Optional composed content for static fallback lookup.</param>
    /// <returns>Resolved faction definition or null.</returns>
    public FactionDefinition? FindFaction(string factionId, GameContent? content = null)
    {
        if (this.activeFactions.TryGetValue(factionId, out var active))
        {
            return active;
        }

        if (this.contentReference is not null && this.contentReference.Factions.TryGetValue(factionId, out var staticFaction))
        {
            return staticFaction;
        }

        if (content is not null && content.Factions.TryGetValue(factionId, out var fallbackFaction))
        {
            return fallbackFaction;
        }

        return null;
    }

    private void SeedCatalogsAndMerchants(
        GameContent content,
        bool includeCatalogFactions,
        bool includeCatalogNpcs,
        bool includeStaticMerchants)
    {
        foreach (var catalog in content.WorldStates.Values)
        {
            if (catalog.Variables is not null)
            {
                foreach (var v in catalog.Variables)
                {
                    this.Variables.TryAdd(v.Key, v.DefaultValue);
                }
            }

            if (includeCatalogFactions && catalog.Factions is not null)
            {
                foreach (var f in catalog.Factions)
                {
                    this.FactionReputations.TryAdd(f.Id, f.DefaultReputation);
                }
            }

            if (includeCatalogNpcs && catalog.Npcs is not null)
            {
                foreach (var npc in catalog.Npcs)
                {
                    this.NpcAttitudes.TryAdd(npc.Id, npc.DefaultAttitude);
                }
            }

            if (catalog.Regions is not null)
            {
                foreach (var region in catalog.Regions)
                {
                    this.RegionStates.TryAdd(region.Id, region.DefaultState);
                }
            }
        }

        if (includeStaticMerchants)
        {
            foreach (var merchant in content.Merchants.Values)
            {
                this.Merchants[merchant.Id] = CreateMerchantRuntimeState(merchant);
            }
        }
    }

    private static MerchantRuntimeState CreateMerchantRuntimeState(MerchantDefinition merchant)
    {
        var mState = new MerchantRuntimeState
        {
            MerchantId = merchant.Id,
            Copper = merchant.Wealth?.StartingCopper ?? 25000,
        };
        if (merchant.StockEntries is not null)
        {
            foreach (var entry in merchant.StockEntries)
            {
                var qty = Math.Max(1, (entry.MinQuantity + entry.MaxQuantity) / 2);
                mState.Stock[entry.ItemId] = mState.Stock.GetValueOrDefault(entry.ItemId) + qty;
            }
        }

        return mState;
    }

    /// <summary>Evaluates a typed ConditionExpression AST against current world, game, and actor state.</summary>
    /// <param name="condition">Optional condition AST (null returns true).</param>
    /// <param name="state">Authoritative game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <returns>True if the condition is satisfied.</returns>
    public bool EvaluateCondition(ConditionExpression? condition, GameState state, Character actor)
    {
        if (condition is null)
        {
            return true;
        }

        return condition.Kind switch
        {
            ConditionKind.And => condition.Children is null || condition.Children.All(c => this.EvaluateCondition(c, state, actor)),
            ConditionKind.Or => condition.Children is not null && condition.Children.Any(c => this.EvaluateCondition(c, state, actor)),
            ConditionKind.Not => !this.EvaluateCondition(condition.Child, state, actor),
            ConditionKind.Flag => (state.WorldState?.Flags.TryGetValue(condition.Key ?? string.Empty, out var fVal) ?? false ? fVal : false) == (condition.BoolValue ?? true),
            ConditionKind.Counter => CompareInt(
                state.WorldState?.Counters.TryGetValue(condition.Key ?? string.Empty, out var cVal) ?? false ? cVal : 0,
                condition.Operator,
                condition.IntValue ?? 0),
            ConditionKind.Variable => string.Equals(
                this.Variables.GetValueOrDefault(condition.Key ?? string.Empty) ?? string.Empty,
                condition.StringValue ?? string.Empty,
                StringComparison.OrdinalIgnoreCase),
            ConditionKind.QuestStatus => string.Equals(
                this.GetQuestStatus(condition.TargetId ?? string.Empty),
                condition.StringValue ?? "Available",
                StringComparison.OrdinalIgnoreCase),
            ConditionKind.QuestStage => this.Quests.TryGetValue(condition.TargetId ?? string.Empty, out var q) &&
                string.Equals(q.StageId, condition.StringValue ?? condition.SecondaryId ?? string.Empty, StringComparison.OrdinalIgnoreCase),
            ConditionKind.ObjectiveComplete => this.IsObjectiveComplete(condition.TargetId ?? string.Empty, condition.SecondaryId ?? string.Empty),
            ConditionKind.FactionReputation => CompareInt(
                this.FactionReputations.GetValueOrDefault(condition.TargetId ?? string.Empty),
                condition.Operator,
                condition.IntValue ?? 0),
            ConditionKind.NpcAttitude => string.Equals(
                this.NpcAttitudes.GetValueOrDefault(condition.TargetId ?? string.Empty, NpcAttitude.Indifferent).ToString(),
                condition.StringValue ?? string.Empty,
                StringComparison.OrdinalIgnoreCase),
            ConditionKind.ActorLevel => CompareInt(actor.Level, condition.Operator, condition.IntValue ?? 1),
            ConditionKind.ActorClass => string.Equals(actor.ClassId, condition.TargetId ?? condition.StringValue, StringComparison.OrdinalIgnoreCase),
            ConditionKind.ActorSpecies => string.Equals(actor.SpeciesId, condition.TargetId ?? condition.StringValue, StringComparison.OrdinalIgnoreCase),
            ConditionKind.HasItem => actor.Inventory.Items.Where(i => string.Equals(i.ItemId, condition.TargetId, StringComparison.OrdinalIgnoreCase)).Sum(i => i.Quantity) >= (condition.IntValue ?? 1),
            ConditionKind.Discovery => this.Discoveries.Contains(condition.TargetId ?? string.Empty),
            ConditionKind.RegionState => string.Equals(
                this.RegionStates.GetValueOrDefault(condition.TargetId ?? string.Empty) ?? string.Empty,
                condition.StringValue ?? string.Empty,
                StringComparison.OrdinalIgnoreCase),
            ConditionKind.ClockElapsed => CompareInt((int)state.Clock.ElapsedSeconds, condition.Operator, condition.IntValue ?? 0),
            _ => true,
        };
    }

    private GameState RecordAcceptanceReputationDeltas(
        GameState state,
        string questId,
        Dictionary<string, int> reputationBefore)
    {
        var counters = new Dictionary<string, int>(
            state.WorldState?.Counters ?? new Dictionary<string, int>(),
            StringComparer.OrdinalIgnoreCase);
        var prefix = $"{AcceptanceReputationCounterPrefix}{questId}|";
        foreach (var pair in this.FactionReputations)
        {
            var delta = pair.Value - reputationBefore.GetValueOrDefault(pair.Key);
            if (delta == 0)
            {
                continue;
            }

            counters[prefix + pair.Key] = delta;
        }

        return state with { WorldState = (state.WorldState ?? new WorldState()) with { Counters = counters } };
    }

    /// <summary>Voluntarily abandons an active radiant quest and revokes acceptance-time reputation grants.</summary>
    /// <param name="state">Current game state.</param>
    /// <param name="questId">Quest id.</param>
    /// <param name="content">Composed content.</param>
    /// <returns>Updated state, success flag, and result message.</returns>
    public (GameState State, bool Success, string Message) AbandonRadiantQuest(
        GameState state,
        string questId,
        GameContent content)
    {
        if (!this.radiantQuests.TryGetValue(questId, out var quest))
        {
            return (state, false, $"Quest '{questId}' was not found.");
        }

        if (quest.Status != RadiantQuestStatus.Active && quest.Status != RadiantQuestStatus.ReadyToTurnIn)
        {
            return (state, false, "Only active quests can be abandoned.");
        }

        this.radiantQuests[questId] = QuestRules.Abandon(quest);
        var counters = new Dictionary<string, int>(
            state.WorldState?.Counters ?? new Dictionary<string, int>(),
            StringComparer.OrdinalIgnoreCase);
        var prefix = $"{AcceptanceReputationCounterPrefix}{questId}|";
        var revoked = new List<string>();
        foreach (var key in counters.Keys.Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            var factionId = key[prefix.Length..];
            var delta = counters[key];
            var current = this.FactionReputations.GetValueOrDefault(factionId);
            var next = Math.Clamp(current - delta, -100, 100);
            this.FactionReputations[factionId] = next;
            counters.Remove(key);
            var factionName = this.FindFaction(factionId, content)?.Name ?? factionId;
            revoked.Add($"{factionName} {delta:+0;-0} (now {next})");
        }

        var updated = state with
        {
            WorldState = (state.WorldState ?? new WorldState()) with { Counters = counters },
            TrackedQuestId = string.Equals(state.TrackedQuestId, questId, StringComparison.OrdinalIgnoreCase)
                ? null
                : state.TrackedQuestId,
        };
        var message = revoked.Count == 0
            ? $"Abandoned quest '{quest.Title}'."
            : $"Abandoned quest '{quest.Title}'. Revoked acceptance reputation: {string.Join(", ", revoked)}.";
        return (updated, true, message);
    }

    /// <summary>Applies a sequence of typed EffectActions to game state, character, and world runtime.</summary>
    /// <param name="effects">Effects to apply.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed session content.</param>
    /// <param name="feedback">Feedback message sink.</param>
    /// <returns>Updated game state and actor.</returns>
    public (GameState State, Character Actor) ApplyEffects(
        IReadOnlyList<EffectAction>? effects,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        if (effects is null || effects.Count == 0)
        {
            return (state, actor);
        }

        var currentState = state;
        var currentActor = actor;
        if (effects.Any(effect => effect.Kind == EffectKind.StartRadiantQuest))
        {
            // Quest acceptance is atomic: start the quest first and grant no other choice effects
            // (reputation, flags, future cargo) if the giver already has an active quest or none is available.
            var acceptedQuests = new List<RadiantQuestInstance>();
            foreach (var questEffect in effects.Where(effect => effect.Kind == EffectKind.StartRadiantQuest))
            {
                var giver = this.ResolveRadiantQuestGiver(questEffect);
                if (string.IsNullOrWhiteSpace(giver))
                {
                    return (currentState, currentActor);
                }

                (currentState, var accepted) = this.AcceptRadiantOffer(currentState, currentActor, content, giver!, feedback);
                if (accepted is null)
                {
                    return (currentState, currentActor);
                }

                acceptedQuests.Add(accepted);
            }

            var reputationBeforeAcceptance = new Dictionary<string, int>(this.FactionReputations, StringComparer.OrdinalIgnoreCase);
            foreach (var effect in effects.Where(effect => effect.Kind != EffectKind.StartRadiantQuest))
            {
                (currentState, currentActor) = this.ApplySingleEffect(effect, currentState, currentActor, content, feedback);
            }

            if (acceptedQuests.Count > 0)
            {
                currentState = this.RecordAcceptanceReputationDeltas(currentState, acceptedQuests[0].QuestId, reputationBeforeAcceptance);
            }
        }
        else
        {
            foreach (var effect in effects)
            {
                (currentState, currentActor) = this.ApplySingleEffect(effect, currentState, currentActor, content, feedback);
            }
        }

        (currentState, currentActor) = this.EvaluateAllQuestTransitions(currentState, currentActor, content, feedback);
        currentState = this.ClearTrackedIfTerminal(currentState);
        return (currentState, currentActor);
    }

    /// <summary>Records a defeated monster id and progresses matching Kill objectives across active quests.</summary>
    /// <param name="monsterId">Defeated monster content id.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated game state and actor.</returns>
    public (GameState State, Character Actor) RecordMonsterKill(
        string monsterId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        if (monsterId.Contains("goblin", StringComparison.OrdinalIgnoreCase) &&
            state.WorldState?.Counters.ContainsKey("watchtower.goblins_defeated") == true)
        {
            var counters = new Dictionary<string, int>(state.WorldState.Counters, StringComparer.OrdinalIgnoreCase);
            counters["watchtower.goblins_defeated"] = counters.GetValueOrDefault("watchtower.goblins_defeated") + 1;
            state = state with { WorldState = state.WorldState with { Counters = counters } };
        }

        var changed = false;
        foreach (var entry in this.Quests.Values.Where(q => q.Status == "Active"))
        {
            if (!content.Quests.TryGetValue(entry.QuestId, out var questDef))
            {
                continue;
            }

            var stage = questDef.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
            if (stage?.Objectives is null)
            {
                continue;
            }

            foreach (var obj in stage.Objectives.Where(o =>
                o.Kind == QuestObjectiveKind.Kill &&
                (string.Equals(o.TargetId, monsterId, StringComparison.OrdinalIgnoreCase) ||
                 (string.Equals(o.TargetId, "goblin-warrior", StringComparison.OrdinalIgnoreCase) &&
                  monsterId.StartsWith("goblin", StringComparison.OrdinalIgnoreCase)))))
            {
                var next = Math.Min(obj.RequiredCount, entry.ObjectiveCounts.GetValueOrDefault(obj.Id) + 1);
                entry.ObjectiveCounts[obj.Id] = next;
                feedback.Add($"Quest Updated [{questDef.Name}]: {obj.Description} ({next}/{obj.RequiredCount})");
                changed = true;
            }
        }

        if (changed)
        {
            (state, actor) = this.EvaluateAllQuestTransitions(state, actor, content, feedback);
        }

        (state, actor) = this.ApplyRadiantEvent(new RadiantQuestEvent(RadiantQuestEventKind.MonsterKilled, monsterId), state, actor, content, feedback);
        return this.GrantHuntDeliveryCargo(monsterId, state, actor, content, feedback);
    }

    private (GameState State, Character Actor) GrantHuntDeliveryCargo(
        string monsterId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        foreach (var quest in this.radiantQuests.Values
            .Where(candidate => candidate.Status is RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn)
            .OrderBy(candidate => candidate.QuestId, StringComparer.Ordinal)
            .ToArray())
        {
            var huntDeliveries = quest.Objectives.Where(objective =>
                !objective.Completed &&
                objective.ObjectiveType == QuestTemplateObjectiveType.Deliver &&
                !string.IsNullOrWhiteSpace(objective.DeliveryItemId) &&
                string.Equals(objective.DeliverySource, "hunt", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (huntDeliveries.Length == 0)
            {
                continue;
            }

            var matchesKillTarget = quest.Objectives.Any(objective =>
            {
                if (objective.ObjectiveType != QuestTemplateObjectiveType.Kill)
                {
                    return false;
                }

                var target = quest.FindTarget(objective.TargetSlotId);
                return target is not null &&
                       (string.Equals(target.TargetId, monsterId, StringComparison.OrdinalIgnoreCase) ||
                        target.EntityIds.Any(id => string.Equals(id, monsterId, StringComparison.OrdinalIgnoreCase)));
            });
            if (!matchesKillTarget)
            {
                continue;
            }

            foreach (var delivery in huntDeliveries)
            {
                var itemId = delivery.DeliveryItemId!;
                if (!content.Items.TryGetValue(itemId, out var itemDefinition))
                {
                    continue;
                }

                var required = Math.Max(1, delivery.DeliveryQuantity);
                var carried = BuildPartyItemCounts(state, actor).GetValueOrDefault(itemId);
                if (carried >= required)
                {
                    continue;
                }

                var missing = required - carried;
                actor = actor with { Inventory = InventoryRules.AddItem(actor.Inventory, content.Items, itemId, missing).Inventory };
                state = UpdateActor(state, actor);
                feedback.Add($"Quest Item Recovered: {itemDefinition.Name} x{missing}.");
            }
        }

        return (state, actor);
    }

    /// <summary>Records a chosen dialogue option id and progresses matching DialogueChoice objectives.</summary>
    /// <param name="choiceId">Dialogue choice id.</param>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated game state and actor.</returns>
    public (GameState State, Character Actor) RecordDialogueChoice(
        string choiceId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        var changed = false;
        foreach (var entry in this.Quests.Values.Where(q => q.Status == "Active"))
        {
            if (!content.Quests.TryGetValue(entry.QuestId, out var questDef))
            {
                continue;
            }

            var stage = questDef.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
            if (stage?.Objectives is null)
            {
                continue;
            }

            foreach (var obj in stage.Objectives.Where(o => o.Kind == QuestObjectiveKind.DialogueChoice && string.Equals(o.TargetId, choiceId, StringComparison.OrdinalIgnoreCase)))
            {
                var next = Math.Min(obj.RequiredCount, entry.ObjectiveCounts.GetValueOrDefault(obj.Id) + 1);
                entry.ObjectiveCounts[obj.Id] = next;
                changed = true;
            }
        }

        if (changed)
        {
            (state, actor) = this.EvaluateAllQuestTransitions(state, actor, content, feedback);
        }

        return this.ApplyRadiantEvent(new RadiantQuestEvent(RadiantQuestEventKind.DialogueChoice, choiceId), state, actor, content, feedback);
    }

    /// <summary>Interpolates template tokens like {speaker.name}, {speaker.class}, and {counter.key}.</summary>
    /// <param name="template">Raw text.</param>
    /// <param name="actor">Active speaker.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="state">Optional game state for counter/flag token interpolation.</param>
    /// <returns>Interpolated text.</returns>
    public static string InterpolateText(string template, Character actor, GameContent content, GameState? state = null)
    {
        if (string.IsNullOrEmpty(template))
        {
            return string.Empty;
        }

        var className = content.Classes.TryGetValue(actor.ClassId, out var cls) ? cls.Name : actor.ClassId;
        var speciesName = content.Species.TryGetValue(actor.SpeciesId, out var sp) ? sp.Name : actor.SpeciesId;
        var text = template
            .Replace("{speaker.name}", actor.Name, StringComparison.OrdinalIgnoreCase)
            .Replace("{speaker.class}", className, StringComparison.OrdinalIgnoreCase)
            .Replace("{speaker.species}", speciesName, StringComparison.OrdinalIgnoreCase);

        if (state?.WorldState?.Counters is not null)
        {
            foreach (var (key, val) in state.WorldState.Counters)
            {
                text = text.Replace($"{{counter.{key}}}", val.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
            }
        }

        return text;
    }

    private string GetQuestStatus(string questId)
        => this.Quests.TryGetValue(questId, out var entry) ? entry.Status : "Available";

    private bool IsObjectiveComplete(string questId, string objectiveId)
    {
        if (!this.Quests.TryGetValue(questId, out var entry))
        {
            return false;
        }

        return entry.ObjectiveCounts.GetValueOrDefault(objectiveId) >= 1;
    }

    private static bool CompareInt(int actual, string? op, int expected)
        => (op ?? "==").Trim() switch
        {
            "==" or "=" => actual == expected,
            "!=" => actual != expected,
            ">" => actual > expected,
            ">=" => actual >= expected,
            "<" => actual < expected,
            "<=" => actual <= expected,
            _ => actual == expected,
        };

    private string? ResolveRadiantQuestGiver(EffectAction effect)
    {
        var giver = !string.IsNullOrWhiteSpace(effect.TargetId) ? effect.TargetId : null;
        if (giver is null || (!this.pendingRadiantOffers.ContainsKey(giver) && this.FindGeneratedNpc(giver) is null))
        {
            giver = this.pendingRadiantOffers.Values
                .FirstOrDefault(o => string.Equals(o.TemplateId, effect.TargetId, StringComparison.OrdinalIgnoreCase))?.GiverNpcId
                ?? this.pendingRadiantOffers.Keys.FirstOrDefault()
                ?? giver;
        }

        return giver;
    }

    private (GameState State, Character Actor) ApplySingleEffect(
        EffectAction effect,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        switch (effect.Kind)
        {
            case EffectKind.SetFlag when !string.IsNullOrWhiteSpace(effect.Key):
                {
                    var flags = new Dictionary<string, bool>(state.WorldState?.Flags ?? new Dictionary<string, bool>(), StringComparer.OrdinalIgnoreCase)
                    {
                        [effect.Key] = effect.BoolValue ?? true,
                    };
                    state = state with { WorldState = (state.WorldState ?? new WorldState()) with { Flags = flags } };
                    break;
                }

            case EffectKind.ToggleFlag when !string.IsNullOrWhiteSpace(effect.Key):
                {
                    var flags = new Dictionary<string, bool>(state.WorldState?.Flags ?? new Dictionary<string, bool>(), StringComparer.OrdinalIgnoreCase);
                    flags[effect.Key] = !flags.GetValueOrDefault(effect.Key);
                    state = state with { WorldState = (state.WorldState ?? new WorldState()) with { Flags = flags } };
                    break;
                }

            case EffectKind.SetCounter when !string.IsNullOrWhiteSpace(effect.Key):
                {
                    var counters = new Dictionary<string, int>(state.WorldState?.Counters ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase)
                    {
                        [effect.Key] = effect.IntValue ?? 0,
                    };
                    state = state with { WorldState = (state.WorldState ?? new WorldState()) with { Counters = counters } };
                    break;
                }

            case EffectKind.AddCounter when !string.IsNullOrWhiteSpace(effect.Key):
                {
                    var counters = new Dictionary<string, int>(state.WorldState?.Counters ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
                    counters[effect.Key] = counters.GetValueOrDefault(effect.Key) + (effect.IntValue ?? 1);
                    state = state with { WorldState = (state.WorldState ?? new WorldState()) with { Counters = counters } };
                    break;
                }

            case EffectKind.SetVariable when !string.IsNullOrWhiteSpace(effect.Key):
                this.Variables[effect.Key] = effect.StringValue ?? string.Empty;
                break;

            case EffectKind.ModifyFactionReputation when !string.IsNullOrWhiteSpace(effect.TargetId):
                {
                    var delta = effect.IntValue ?? 0;
                    var next = Math.Clamp(this.FactionReputations.GetValueOrDefault(effect.TargetId) + delta, -100, 100);
                    this.FactionReputations[effect.TargetId] = next;
                    var fname = this.FindFaction(effect.TargetId, content)?.Name ?? effect.TargetId;
                    feedback.Add($"Reputation with {fname} {(delta >= 0 ? "+" : string.Empty)}{delta} (now {next}).");
                    break;
                }

            case EffectKind.SetNpcAttitude when !string.IsNullOrWhiteSpace(effect.TargetId) && Enum.TryParse<NpcAttitude>(effect.StringValue, true, out var attitude):
                this.NpcAttitudes[effect.TargetId] = attitude;
                break;

            case EffectKind.StartRadiantQuest:
                {
                    var giver = this.ResolveRadiantQuestGiver(effect);
                    if (!string.IsNullOrWhiteSpace(giver))
                    {
                        (state, _) = this.AcceptRadiantOffer(state, actor, content, giver!, feedback);
                    }

                    break;
                }

            case EffectKind.TurnInRadiantQuest:
                {
                    RadiantQuestInstance? ready = null;
                    if (!string.IsNullOrWhiteSpace(effect.TargetId) && this.radiantQuests.TryGetValue(effect.TargetId, out var byId))
                    {
                        ready = byId;
                    }
                    else if (!string.IsNullOrWhiteSpace(effect.TargetId))
                    {
                        ready = this.GetReadyRadiantQuestForGiver(effect.TargetId);
                    }

                    ready ??= this.radiantQuests.Values.FirstOrDefault(q => q.Status == RadiantQuestStatus.ReadyToTurnIn);
                    if (ready is not null)
                    {
                        (state, actor, _) = this.CompleteRadiantQuestTurnIn(ready, state, actor, content, feedback);
                    }

                    break;
                }

            case EffectKind.StartQuest when !string.IsNullOrWhiteSpace(effect.TargetId) && content.Quests.TryGetValue(effect.TargetId, out var qDef):
                if (!this.Quests.ContainsKey(qDef.Id))
                {
                    this.Quests[qDef.Id] = new QuestRuntimeEntry
                    {
                        QuestId = qDef.Id,
                        Status = "Active",
                        StageId = qDef.EntryStageId,
                    };
                    if (string.IsNullOrWhiteSpace(state.TrackedQuestId))
                    {
                        state = state with { TrackedQuestId = qDef.Id };
                    }

                    foreach (var stage in qDef.Stages)
                    {
                        state = this.RevealQuestTargetScene(state, stage.LocationSceneId);
                    }

                    feedback.Add($"Quest Started: {qDef.Name}");
                }

                break;

            case EffectKind.AdvanceQuest when !string.IsNullOrWhiteSpace(effect.TargetId) && !string.IsNullOrWhiteSpace(effect.SecondaryId):
                (state, actor) = this.TransitionQuestStage(effect.TargetId, effect.SecondaryId, state, actor, content, feedback);
                break;

            case EffectKind.ProgressObjective when !string.IsNullOrWhiteSpace(effect.TargetId) && this.radiantQuests.ContainsKey(effect.TargetId):
                (state, actor) = this.ApplyRadiantEvent(
                    new RadiantQuestEvent(
                        RadiantQuestEventKind.ExplicitProgress,
                        ObjectiveId: effect.SecondaryId,
                        Amount: effect.IntValue ?? 1,
                        SecondaryId: effect.TargetId),
                    state,
                    actor,
                    content,
                    feedback);
                break;

            case EffectKind.CompleteQuest when !string.IsNullOrWhiteSpace(effect.TargetId):
                if (this.Quests.TryGetValue(effect.TargetId, out var cEntry))
                {
                    cEntry.Status = "Completed";
                }

                state = this.ClearTrackedIfTerminal(state);
                break;

            case EffectKind.FailQuest when !string.IsNullOrWhiteSpace(effect.TargetId):
                if (this.Quests.TryGetValue(effect.TargetId, out var fEntry))
                {
                    fEntry.Status = "Failed";
                }

                state = this.ClearTrackedIfTerminal(state);
                break;

            case EffectKind.GrantXp when (effect.IntValue ?? 0) > 0:
                actor = actor with
                {
                    Progression = actor.Progression with { ExperiencePoints = actor.Progression.ExperiencePoints + effect.IntValue!.Value },
                };
                state = UpdateActor(state, actor);
                feedback.Add($"Gained {effect.IntValue.Value} XP.");
                break;

            case EffectKind.GrantCurrency when (effect.IntValue ?? 0) > 0:
                actor = actor with { Inventory = InventoryRules.AddCurrency(actor.Inventory, Currency.FromCopper(effect.IntValue!.Value)) };
                state = UpdateActor(state, actor);
                feedback.Add($"Received {FormatCopper(effect.IntValue.Value)}.");
                break;

            case EffectKind.AddItem when !string.IsNullOrWhiteSpace(effect.TargetId) && content.Items.ContainsKey(effect.TargetId):
                {
                    var qty = Math.Max(1, effect.IntValue ?? 1);
                    actor = actor with { Inventory = InventoryRules.AddItem(actor.Inventory, content.Items, effect.TargetId, qty).Inventory };
                    state = UpdateActor(state, actor);
                    feedback.Add($"Received {qty}x {content.Items[effect.TargetId].Name}.");
                    break;
                }

            case EffectKind.SetRegionState when !string.IsNullOrWhiteSpace(effect.TargetId):
                this.RegionStates[effect.TargetId] = effect.StringValue ?? string.Empty;
                break;

            case EffectKind.MarkDiscovery when !string.IsNullOrWhiteSpace(effect.TargetId):
                this.Discoveries.Add(effect.TargetId);
                break;

            case EffectKind.EmitMessage when !string.IsNullOrWhiteSpace(effect.StringValue):
                feedback.Add(effect.StringValue);
                break;

            case EffectKind.Conditional:
                var branch = this.EvaluateCondition(effect.Condition, state, actor) ? effect.ThenEffects : effect.ElseEffects;
                return this.ApplyEffects(branch, state, actor, content, feedback);
        }

        return (state, actor);
    }

    /// <summary>Synchronizes authored world-flag objectives and evaluates quest stage transitions.</summary>
    /// <param name="state">Current game state.</param>
    /// <param name="actor">Acting character.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="feedback">Feedback sink.</param>
    /// <returns>Updated state and actor.</returns>
    public (GameState State, Character Actor) SyncQuestProgress(
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
        => this.EvaluateAllQuestTransitions(state, actor, content, feedback);

    private (GameState State, Character Actor) ProgressAuthoredObjectives(
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback,
        QuestObjectiveKind kind,
        string targetId)
    {
        var changed = false;
        foreach (var entry in this.Quests.Values.Where(q => string.Equals(q.Status, "Active", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            if (!content.Quests.TryGetValue(entry.QuestId, out var questDef))
            {
                continue;
            }

            var stage = questDef.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
            if (stage?.Objectives is null)
            {
                continue;
            }

            foreach (var obj in stage.Objectives.Where(o =>
                o.Kind == kind && string.Equals(o.TargetId, targetId, StringComparison.OrdinalIgnoreCase)))
            {
                var current = entry.ObjectiveCounts.GetValueOrDefault(obj.Id);
                var next = Math.Min(obj.RequiredCount, current + 1);
                if (next > current)
                {
                    entry.ObjectiveCounts[obj.Id] = next;
                    feedback.Add($"Quest Updated [{questDef.Name}]: {obj.Description} ({next}/{obj.RequiredCount})");
                    changed = true;
                }
            }
        }

        if (changed)
        {
            (state, actor) = this.EvaluateAllQuestTransitions(state, actor, content, feedback);
        }

        return (state, actor);
    }

    /// <summary>Syncs all WorldFlag quest objectives against current GameState.WorldState.Flags.</summary>
    /// <param name="state">Current game state.</param>
    /// <param name="content">Composed content.</param>
    public void SyncWorldFlagObjectives(GameState state, GameContent content)
    {
        if (state.WorldState is null)
        {
            return;
        }

        foreach (var entry in this.Quests.Values.Where(q => q.Status == "Active"))
        {
            if (!content.Quests.TryGetValue(entry.QuestId, out var questDef))
            {
                continue;
            }

            var stage = questDef.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
            if (stage?.Objectives is null)
            {
                continue;
            }

            foreach (var obj in stage.Objectives.Where(o => o.Kind == QuestObjectiveKind.WorldFlag && !string.IsNullOrWhiteSpace(o.TargetId)))
            {
                if (state.WorldState.Flags.TryGetValue(obj.TargetId!, out var flagVal) && flagVal)
                {
                    entry.ObjectiveCounts[obj.Id] = obj.RequiredCount;
                }
            }
        }
    }

    private (GameState State, Character Actor) EvaluateAllQuestTransitions(
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        this.SyncWorldFlagObjectives(state, content);
        for (var pass = 0; pass < 4; pass++)
        {
            var transitioned = false;
            foreach (var entry in this.Quests.Values.Where(q => q.Status == "Active").ToArray())
            {
                if (!content.Quests.TryGetValue(entry.QuestId, out var questDef))
                {
                    continue;
                }

                var stage = questDef.Stages.FirstOrDefault(s => string.Equals(s.Id, entry.StageId, StringComparison.OrdinalIgnoreCase));
                if (stage?.Transitions is null)
                {
                    continue;
                }

                foreach (var transition in stage.Transitions)
                {
                    if (this.EvaluateCondition(transition.Condition, state, actor))
                    {
                        if (transition.Effects is not null)
                        {
                            foreach (var eff in transition.Effects)
                            {
                                (state, actor) = this.ApplySingleEffect(eff, state, actor, content, feedback);
                            }
                        }

                        (state, actor) = this.TransitionQuestStage(entry.QuestId, transition.ToStageId, state, actor, content, feedback);
                        transitioned = true;
                        break;
                    }
                }
            }

            if (!transitioned)
            {
                break;
            }
        }

        return (state, actor);
    }

    private (GameState State, Character Actor) TransitionQuestStage(
        string questId,
        string toStageId,
        GameState state,
        Character actor,
        GameContent content,
        List<string> feedback)
    {
        if (!this.Quests.TryGetValue(questId, out var entry) || !content.Quests.TryGetValue(questId, out var questDef))
        {
            return (state, actor);
        }

        var nextStage = questDef.Stages.FirstOrDefault(s => string.Equals(s.Id, toStageId, StringComparison.OrdinalIgnoreCase));
        if (nextStage is null)
        {
            return (state, actor);
        }

        entry.StageId = nextStage.Id;
        if (nextStage.IsTerminal)
        {
            entry.Status = nextStage.Outcome?.ToString() ?? "Completed";
            feedback.Add($"Quest {entry.Status}: {questDef.Name} - {nextStage.Name}");
            state = this.ClearTrackedIfTerminal(state);
        }
        else
        {
            feedback.Add($"Quest Stage [{questDef.Name}]: {nextStage.Name}");
            state = this.RevealQuestTargetScene(state, nextStage.LocationSceneId);
        }

        if (nextStage.OnEnterEffects is not null)
        {
            foreach (var eff in nextStage.OnEnterEffects)
            {
                (state, actor) = this.ApplySingleEffect(eff, state, actor, content, feedback);
            }
        }

        if (nextStage.Rewards is { } rewards)
        {
            if (rewards.Xp > 0)
            {
                actor = actor with
                {
                    Progression = actor.Progression with { ExperiencePoints = actor.Progression.ExperiencePoints + rewards.Xp },
                };
                state = UpdateActor(state, actor);
                feedback.Add($"Quest Reward: +{rewards.Xp} XP");
            }

            var totalCopper = (rewards.Gold * 100) + (rewards.Silver * 10) + rewards.Copper;
            if (totalCopper > 0)
            {
                actor = actor with { Inventory = InventoryRules.AddCurrency(actor.Inventory, Currency.FromCopper(totalCopper)) };
                state = UpdateActor(state, actor);
                feedback.Add($"Quest Reward: {FormatCopper(totalCopper)}");
            }

            if (rewards.ItemIds is not null)
            {
                foreach (var itemId in rewards.ItemIds)
                {
                    if (content.Items.TryGetValue(itemId, out var itemDef))
                    {
                        actor = actor with { Inventory = InventoryRules.AddItem(actor.Inventory, content.Items, itemId, 1).Inventory };
                        state = UpdateActor(state, actor);
                        feedback.Add($"Quest Reward: {itemDef.Name}");
                    }
                }
            }

            if (rewards.FactionReputation is not null)
            {
                foreach (var (factionId, delta) in rewards.FactionReputation)
                {
                    var nextRep = Math.Clamp(this.FactionReputations.GetValueOrDefault(factionId) + delta, -100, 100);
                    this.FactionReputations[factionId] = nextRep;
                    var fname = this.FindFaction(factionId, content)?.Name ?? factionId;
                    feedback.Add($"Quest Reward: {fname} reputation {(delta >= 0 ? "+" : string.Empty)}{delta} (now {nextRep})");
                }
            }
        }

        return (state, actor);
    }

    private GameState ApplyRadiantExpiry(GameState state, List<string>? feedback)
    {
        if (this.GeneratedCivics is null)
        {
            return state;
        }

        var now = state.Clock.ElapsedSeconds;
        foreach (var existing in this.radiantQuests.Values.ToArray())
        {
            if (existing.Status != RadiantQuestStatus.Active && existing.Status != RadiantQuestStatus.ReadyToTurnIn)
            {
                continue;
            }

            var (expired, changed) = QuestRules.ApplyExpiry(existing, now);
            if (changed)
            {
                this.radiantQuests[expired.QuestId] = expired;
                var outcome = expired.Status switch
                {
                    RadiantQuestStatus.Reassigned => "expired and returned to the job pool",
                    RadiantQuestStatus.Expired => "expired",
                    RadiantQuestStatus.Failed => "failed",
                    _ => expired.Status.ToString(),
                };
                var cooldown = expired.CooldownUntilSeconds is { } until && until > now
                    ? $" A fresh posting may be offered again in {Math.Ceiling((until - now) / 3600.0):0.#}h."
                    : expired.Repeatable ? " It can be offered again as a new quest." : string.Empty;
                feedback?.Add($"Quest {outcome}: {expired.Title}. This instance can no longer be completed.{cooldown}");
            }
        }

        return this.ClearTrackedIfTerminal(state);
    }

    private GameState ClearTrackedIfTerminal(GameState state)
    {
        if (string.IsNullOrWhiteSpace(state.TrackedQuestId))
        {
            return state;
        }

        var trackedId = state.TrackedQuestId;
        if (this.radiantQuests.TryGetValue(trackedId, out var radiant))
        {
            return radiant.Status is RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn
                ? state
                : state with { TrackedQuestId = null };
        }

        if (this.Quests.TryGetValue(trackedId, out var authored))
        {
            return string.Equals(authored.Status, "Active", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(authored.Status, "ReadyToTurnIn", StringComparison.OrdinalIgnoreCase)
                ? state
                : state with { TrackedQuestId = null };
        }

        return state with { TrackedQuestId = null };
    }

    private RadiantQuestWorldView? BuildRadiantWorldView(
        GameState state,
        Character actor,
        GameContent content,
        GeneratedNpc giverNpc)
    {
        if (this.GeneratedCivics is null || this.overlandMap is null)
        {
            return null;
        }

        var map = this.overlandMap;
        var giverSite = map.Sites.Values.FirstOrDefault(site =>
                string.Equals($"scene-{site.SiteId}", giverNpc.SceneId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(site.SiteId, giverNpc.SceneId, StringComparison.OrdinalIgnoreCase))
            ?? map.Sites.Values.FirstOrDefault(site => site.IsStartingSite);
        if (giverSite is not null && !this.populaceBySite.ContainsKey(giverSite.SiteId))
        {
            _ = this.GetOrGenerateSettlementPopulace(giverSite, map, content, giverSite.IsStartingSite);
        }

        var activeLevels = state.Party.Active
            .Where(m => state.Characters.ContainsKey(m.CharacterId))
            .Select(m => state.Characters[m.CharacterId].Level)
            .ToArray();
        var partyLevel = activeLevels.Length == 0
            ? Math.Max(1, actor.Level)
            : Math.Max(1, (int)Math.Round(activeLevels.Average(), MidpointRounding.AwayFromZero));
        var partySize = Math.Max(1, state.Party.Active.Count);
        var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (state.ProceduralWorld is { } pw)
        {
            foreach (var site in pw.RealizedSites.Values.Where(s => s.Discovered))
            {
                discovered.Add(site.SiteId);
            }

            var visitedTiles = pw.VisitedTiles.ToHashSet();
            foreach (var site in map.Sites.Values.Where(s => visitedTiles.Contains(new OverlandCoordinate(s.X, s.Y))))
            {
                visited.Add(site.SiteId);
            }
        }

        return new RadiantQuestWorldView(
            Map: map,
            Civics: this.GeneratedCivics,
            ThemeId: this.GeneratedCivics.ThemeId,
            GiverNpcId: giverNpc.NpcId,
            GiverTemplateId: giverNpc.TemplateId,
            GiverSiteId: giverSite?.SiteId,
            GiverSceneId: giverNpc.SceneId,
            GiverFactionId: giverNpc.FactionId,
            PartyLevel: partyLevel,
            PartySize: partySize,
            GiverName: giverNpc.Name,
            GiverSettlementName: giverSite?.Name ?? giverNpc.SceneId,
            Populaces: this.populaceBySite.Values.OrderBy(p => p.SiteId, StringComparer.Ordinal).ToList(),
            DiscoveredSiteIds: discovered,
            VisitedSiteIds: visited,
            ConditionEvaluator: condition => this.EvaluateCondition(condition, state, actor));
    }

    private RadiantQuestHistory BuildRadiantHistory(GameState state, GameContent content)
    {
        var activeTemplateIds = this.radiantQuests.Values
            .Where(q => q.Status == RadiantQuestStatus.Active || q.Status == RadiantQuestStatus.ReadyToTurnIn)
            .Select(q => q.TemplateId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var completedTemplateIds = this.radiantQuests.Values
            .Where(q => q.Status == RadiantQuestStatus.Completed)
            .Select(q => q.TemplateId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var cooldowns = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var quest in this.radiantQuests.Values)
        {
            if (!quest.CooldownUntilSeconds.HasValue)
            {
                continue;
            }

            var existing = cooldowns.GetValueOrDefault(quest.TemplateId);
            cooldowns[quest.TemplateId] = Math.Max(existing, quest.CooldownUntilSeconds.Value);
        }

        var completedAuthored = this.Quests.Values
            .Where(q => string.Equals(q.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            .Select(q => q.QuestId)
            .ToList();
        _ = state;
        _ = content;
        return new RadiantQuestHistory(
            activeTemplateIds,
            completedTemplateIds,
            cooldowns,
            this.unlockedRadiantTemplates.ToList(),
            completedAuthored);
    }

    private GameState RevealRadiantQuestSites(GameState state, RadiantQuestInstance quest)
    {
        if (state.ProceduralWorld is not { } pw || this.overlandMap is null)
        {
            return state;
        }

        var map = this.overlandMap;
        var realized = new Dictionary<string, RealizedSiteRecord>(pw.RealizedSites, StringComparer.OrdinalIgnoreCase);
        var revealed = new HashSet<OverlandCoordinate>(pw.RevealedTiles);
        var changed = false;
        foreach (var target in quest.Targets.Where(t => t.Resolution == RadiantTargetResolution.Bound))
        {
            var siteId = target.TargetKind is QuestTargetKind.Site or QuestTargetKind.Poi
                ? target.TargetId
                : !string.IsNullOrWhiteSpace(target.SceneId)
                    ? target.SceneId.StartsWith("scene-", StringComparison.OrdinalIgnoreCase)
                        ? target.SceneId["scene-".Length..]
                        : target.SceneId
                    : null;
            if (string.IsNullOrWhiteSpace(siteId) || !map.Sites.TryGetValue(siteId, out var site))
            {
                continue;
            }

            realized[site.SiteId] = realized.TryGetValue(site.SiteId, out var existing)
                ? existing with { Discovered = true }
                : new RealizedSiteRecord(site.SiteId, site.TemplateId, Discovered: true, Mutated: false, RealizedAtSeconds: state.Clock.ElapsedSeconds);
            revealed.Add(new OverlandCoordinate(site.X, site.Y));
            changed = true;
        }

        if (!changed)
        {
            return state;
        }

        var sorted = revealed.OrderBy(c => c.Y).ThenBy(c => c.X).ToList();
        return state with
        {
            ProceduralWorld = pw with
            {
                RealizedSites = realized,
                RevealedTiles = sorted,
            },
        };
    }

    private static IReadOnlyDictionary<string, int> BuildPartyItemCounts(GameState state, Character actor)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var character in state.Characters.Values.Append(actor).DistinctBy(c => c.Id))
        {
            AddEntryCounts(counts, character.Inventory.Items);
        }

        return counts;
    }

    private static void AddEntryCounts(Dictionary<string, int> counts, IEnumerable<ItemEntry> entries)
    {
        foreach (var entry in entries)
        {
            counts[entry.ItemId] = counts.GetValueOrDefault(entry.ItemId) + entry.Quantity;
            if (entry.Contents is { Count: > 0 })
            {
                AddEntryCounts(counts, entry.Contents);
            }
        }
    }

    private static Character RemoveInventoryItems(Character actor, string itemId, int quantity)
    {
        var items = actor.Inventory.Items.ToList();
        var remaining = Math.Max(1, quantity);
        for (var i = 0; i < items.Count && remaining > 0; i++)
        {
            var entry = items[i];
            if (!string.Equals(entry.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (entry.Quantity > remaining)
            {
                items[i] = entry with { Quantity = entry.Quantity - remaining };
                remaining = 0;
            }
            else
            {
                remaining -= entry.Quantity;
                items.RemoveAt(i);
                i--;
            }
        }

        return actor with { Inventory = actor.Inventory with { Items = items } };
    }

    private static GameState UpdateActor(GameState state, Character actor)
    {
        var updatedChars = new Dictionary<Guid, Character>(state.Characters) { [actor.Id] = actor };
        return state with { Characters = updatedChars };
    }

    private static string FormatCopper(int copper)
    {
        if (copper >= 100 && copper % 100 == 0)
        {
            return $"{copper / 100} gp";
        }

        if (copper >= 10 && copper % 10 == 0)
        {
            return $"{copper / 10} sp";
        }

        return $"{copper} cp";
    }
}

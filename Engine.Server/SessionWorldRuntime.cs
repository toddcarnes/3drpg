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
}

/// <summary>
/// Per-session runtime state and evaluators for world variables, NPC attitudes, faction reputations,
/// quests, dialogues, merchants, and jurisdiction law status.
/// </summary>
public sealed class SessionWorldRuntime
{
    private readonly Dictionary<string, FactionDefinition> activeFactions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, JurisdictionDefinition> activeJurisdictions = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SettlementCivics> settlementCivicsBySite = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SettlementPopulace> populaceBySite = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GeneratedNpc> generatedNpcs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GeneratedDialogue> generatedDialogues = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GeneratedMerchant> generatedMerchants = new(StringComparer.OrdinalIgnoreCase);
    private GameContent? contentReference;

    /// <summary>Gets generated world civic roster when this runtime belongs to a procedural world.</summary>
    public WorldCivics? GeneratedCivics { get; private set; }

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
    /// <returns>Initialized runtime state.</returns>
    public static SessionWorldRuntime Create(GameContent content)
    {
        var runtime = new SessionWorldRuntime { contentReference = content };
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
    /// <returns>Initialized procedural-world runtime state.</returns>
    public static SessionWorldRuntime CreateForProceduralWorld(GameContent content, WorldCivics worldCivics)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(worldCivics);
        var runtime = new SessionWorldRuntime { contentReference = content, GeneratedCivics = worldCivics };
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

        var civics = this.GetOrGenerateSettlementCivics(site, content, isStartingSite);
        settlement ??= SettlementGenerator.GenerateForSite(map, site, content).Value;
        var populace = PopulaceGenerator.GenerateSettlementPopulace(
            this.GeneratedCivics.WorldSeed,
            map,
            site,
            settlement,
            content,
            this.GeneratedCivics,
            civics);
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
        foreach (var effect in effects)
        {
            (currentState, currentActor) = this.ApplySingleEffect(effect, currentState, currentActor, content, feedback);
        }

        (currentState, currentActor) = this.EvaluateAllQuestTransitions(currentState, currentActor, content, feedback);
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

        return changed
            ? this.EvaluateAllQuestTransitions(state, actor, content, feedback)
            : (state, actor);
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

        return changed
            ? this.EvaluateAllQuestTransitions(state, actor, content, feedback)
            : (state, actor);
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

            case EffectKind.StartQuest when !string.IsNullOrWhiteSpace(effect.TargetId) && content.Quests.TryGetValue(effect.TargetId, out var qDef):
                if (!this.Quests.ContainsKey(qDef.Id))
                {
                    this.Quests[qDef.Id] = new QuestRuntimeEntry
                    {
                        QuestId = qDef.Id,
                        Status = "Active",
                        StageId = qDef.EntryStageId,
                    };
                    feedback.Add($"Quest Started: {qDef.Name}");
                }

                break;

            case EffectKind.AdvanceQuest when !string.IsNullOrWhiteSpace(effect.TargetId) && !string.IsNullOrWhiteSpace(effect.SecondaryId):
                (state, actor) = this.TransitionQuestStage(effect.TargetId, effect.SecondaryId, state, actor, content, feedback);
                break;

            case EffectKind.CompleteQuest when !string.IsNullOrWhiteSpace(effect.TargetId):
                if (this.Quests.TryGetValue(effect.TargetId, out var cEntry))
                {
                    cEntry.Status = "Completed";
                }

                break;

            case EffectKind.FailQuest when !string.IsNullOrWhiteSpace(effect.TargetId):
                if (this.Quests.TryGetValue(effect.TargetId, out var fEntry))
                {
                    fEntry.Status = "Failed";
                }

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
            feedback.Add($"Quest {entry.Status}: {questDef.Name} — {nextStage.Name}");
        }
        else
        {
            feedback.Add($"Quest Stage [{questDef.Name}]: {nextStage.Name}");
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

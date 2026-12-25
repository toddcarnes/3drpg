// <copyright file="DialogueQuestContentValidator.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Content;

/// <summary>
/// Pure content validator for WorldState catalogs, Dialogue graphs, Quest graphs,
/// Condition ASTs, Typed Effects, dynamic text tokens, and localization tables.
/// Shared by Engine.Core tests, ContentPipeline, and ModTool.
/// </summary>
public static partial class DialogueQuestContentValidator
{
    private static readonly HashSet<string> StaticAllowedTokens = new(StringComparer.Ordinal)
    {
        "speaker.name",
        "speaker.class",
        "speaker.species",
        "speaker.level",
        "npc.name",
        "npc.title",
        "quest.name",
        "scene.name",
        "region.name",
    };

    private static readonly HashSet<string> AllowedQuestStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Available",
        "Active",
        "Completed",
        "Failed",
        "Expired",
    };

    private static readonly HashSet<string> AllowedAttitudes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Friendly",
        "Indifferent",
        "Hostile",
    };

    private static readonly HashSet<string> NumericOperators = new(StringComparer.Ordinal)
    {
        "==",
        "!=",
        "<",
        "<=",
        ">",
        ">=",
    };

    private static readonly Regex TokenRegex = new(@"\{([^{}]+)\}", RegexOptions.Compiled);
    private static readonly Regex DisallowedMarkupRegex = new(@"<\s*/?\s*(script|iframe|object|embed|style|html|body)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Validates all WorldState catalogs, Dialogue graphs, Quest graphs, and Localization tables
    /// in <paramref name="content"/> and returns a list of human-readable validation errors.
    /// </summary>
    /// <param name="content">Loaded game content.</param>
    /// <returns>Empty list when valid; otherwise all discovered validation errors.</returns>
    public static IReadOnlyList<string> Validate(GameContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var errors = new List<string>();
        var index = BuildWorldIndex(content, errors);

        ValidateLocalizations(content, index, errors);
        ValidateDialogues(content, index, errors);
        ValidateQuests(content, index, errors);

        return errors;
    }

    /// <summary>
    /// Resolves a possibly legacy world-state key through declared catalog migration remaps.
    /// </summary>
    /// <param name="key">Original or current key.</param>
    /// <param name="catalogs">Loaded world-state catalogs.</param>
    /// <returns>Canonical remapped key.</returns>
    public static string ResolveMigratedKey(string key, IEnumerable<WorldStateCatalogDefinition> catalogs)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(catalogs);

        var remaps = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var catalog in catalogs)
        {
            if (catalog.Migrations is null)
            {
                continue;
            }

            foreach (var migration in catalog.Migrations.OrderBy(m => m.FromVersion))
            {
                foreach (var kvp in migration.KeyRemaps)
                {
                    remaps[kvp.Key] = kvp.Value;
                }
            }
        }

        var current = key;
        var visited = new HashSet<string>(StringComparer.Ordinal) { current };
        while (remaps.TryGetValue(current, out var next))
        {
            if (!visited.Add(next))
            {
                break;
            }

            current = next;
        }

        return current;
    }

    private static WorldIndex BuildWorldIndex(GameContent content, List<string> errors)
    {
        var flags = new Dictionary<string, WorldFlagDefinition>(StringComparer.Ordinal);
        var counters = new Dictionary<string, WorldCounterDefinition>(StringComparer.Ordinal);
        var variables = new Dictionary<string, WorldVariableDefinition>(StringComparer.Ordinal);
        var factions = new Dictionary<string, WorldFactionDefinition>(StringComparer.Ordinal);
        var npcs = new Dictionary<string, WorldNpcDefinition>(StringComparer.Ordinal);
        var regions = new Dictionary<string, WorldRegionDefinition>(StringComparer.Ordinal);
        var discoveries = new HashSet<string>(StringComparer.Ordinal);
        var localizationKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var table in content.Localizations.Values)
        {
            foreach (var key in table.Entries.Keys)
            {
                localizationKeys.Add(key);
            }
        }

        foreach (var catalog in content.WorldStates.Values)
        {
            var prefix = $"WorldStates/{catalog.Id}";

            foreach (var flag in catalog.Flags)
            {
                if (!flags.TryAdd(flag.Key, flag))
                {
                    errors.Add($"{prefix}: duplicate flag key '{flag.Key}'.");
                }
            }

            foreach (var counter in catalog.Counters)
            {
                if (!counters.TryAdd(counter.Key, counter))
                {
                    errors.Add($"{prefix}: duplicate counter key '{counter.Key}'.");
                }

                if (counter.MinValue is { } min && counter.DefaultValue < min)
                {
                    errors.Add($"{prefix}: counter '{counter.Key}' defaultValue {counter.DefaultValue} is below minValue {min}.");
                }

                if (counter.MaxValue is { } max && counter.DefaultValue > max)
                {
                    errors.Add($"{prefix}: counter '{counter.Key}' defaultValue {counter.DefaultValue} exceeds maxValue {max}.");
                }
            }

            foreach (var variable in catalog.Variables)
            {
                if (!variables.TryAdd(variable.Key, variable))
                {
                    errors.Add($"{prefix}: duplicate variable key '{variable.Key}'.");
                }

                if (variable.AllowedValues is { Count: > 0 } allowed && !allowed.Contains(variable.DefaultValue, StringComparer.Ordinal))
                {
                    errors.Add($"{prefix}: variable '{variable.Key}' defaultValue '{variable.DefaultValue}' is not in allowedValues.");
                }
            }

            foreach (var faction in catalog.Factions)
            {
                if (!factions.TryAdd(faction.Id, faction))
                {
                    errors.Add($"{prefix}: duplicate faction id '{faction.Id}'.");
                }

                if (faction.MinReputation is { } min && faction.DefaultReputation < min)
                {
                    errors.Add($"{prefix}: faction '{faction.Id}' defaultReputation {faction.DefaultReputation} is below minReputation {min}.");
                }

                if (faction.MaxReputation is { } max && faction.DefaultReputation > max)
                {
                    errors.Add($"{prefix}: faction '{faction.Id}' defaultReputation {faction.DefaultReputation} exceeds maxReputation {max}.");
                }
            }

            foreach (var npc in catalog.Npcs)
            {
                if (!npcs.TryAdd(npc.Id, npc))
                {
                    errors.Add($"{prefix}: duplicate NPC id '{npc.Id}'.");
                }
            }

            foreach (var region in catalog.Regions)
            {
                if (!regions.TryAdd(region.Id, region))
                {
                    errors.Add($"{prefix}: duplicate region id '{region.Id}'.");
                }

                if (region.AllowedStates is { Count: > 0 } allowed && !allowed.Contains(region.DefaultState, StringComparer.Ordinal))
                {
                    errors.Add($"{prefix}: region '{region.Id}' defaultState '{region.DefaultState}' is not in allowedStates.");
                }

                if (region.SceneIds is not null)
                {
                    foreach (var sceneId in region.SceneIds)
                    {
                        if (!content.Scenes.ContainsKey(sceneId))
                        {
                            errors.Add($"{prefix}: region '{region.Id}' references unknown scene '{sceneId}'.");
                        }
                    }
                }
            }

            if (catalog.Discoveries is not null)
            {
                foreach (var discovery in catalog.Discoveries)
                {
                    if (!discoveries.Add(discovery.Id))
                    {
                        errors.Add($"{prefix}: duplicate discovery id '{discovery.Id}'.");
                    }
                }
            }
        }

        // Cross-check NPC references after all catalogs are indexed
        foreach (var catalog in content.WorldStates.Values)
        {
            var prefix = $"WorldStates/{catalog.Id}";
            foreach (var npc in catalog.Npcs)
            {
                if (!string.IsNullOrWhiteSpace(npc.FactionId) && !factions.ContainsKey(npc.FactionId))
                {
                    errors.Add($"{prefix}: NPC '{npc.Id}' references unknown faction '{npc.FactionId}'.");
                }

                if (!string.IsNullOrWhiteSpace(npc.SceneId) && !content.Scenes.ContainsKey(npc.SceneId))
                {
                    errors.Add($"{prefix}: NPC '{npc.Id}' references unknown scene '{npc.SceneId}'.");
                }

                if (!string.IsNullOrWhiteSpace(npc.DefaultDialogueId) && !content.Dialogues.ContainsKey(npc.DefaultDialogueId))
                {
                    errors.Add($"{prefix}: NPC '{npc.Id}' references unknown defaultDialogueId '{npc.DefaultDialogueId}'.");
                }
            }

            if (catalog.Migrations is not null)
            {
                var allRemaps = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var migration in catalog.Migrations)
                {
                    if (migration.ToVersion <= migration.FromVersion)
                    {
                        errors.Add($"{prefix}: migration toVersion ({migration.ToVersion}) must be greater than fromVersion ({migration.FromVersion}).");
                    }

                    foreach (var kvp in migration.KeyRemaps)
                    {
                        allRemaps[kvp.Key] = kvp.Value;
                        if (!flags.ContainsKey(kvp.Value) && !counters.ContainsKey(kvp.Value) && !variables.ContainsKey(kvp.Value))
                        {
                            errors.Add($"{prefix}: migration remap '{kvp.Key}' -> '{kvp.Value}' targets undeclared world-state key '{kvp.Value}'.");
                        }
                    }
                }

                foreach (var start in allRemaps.Keys)
                {
                    var visited = new HashSet<string>(StringComparer.Ordinal) { start };
                    var current = start;
                    while (allRemaps.TryGetValue(current, out var next))
                    {
                        if (!visited.Add(next))
                        {
                            errors.Add($"{prefix}: circular migration remap detected involving key '{start}'.");
                            break;
                        }

                        current = next;
                    }
                }
            }
        }

        // Ensure no key is declared across multiple world-state types
        foreach (var flagKey in flags.Keys)
        {
            if (counters.ContainsKey(flagKey) || variables.ContainsKey(flagKey))
            {
                errors.Add($"WorldStates: key '{flagKey}' is declared in multiple world-state types (flags/counters/variables).");
            }
        }

        foreach (var counterKey in counters.Keys)
        {
            if (variables.ContainsKey(counterKey))
            {
                errors.Add($"WorldStates: key '{counterKey}' is declared as both counter and variable.");
            }
        }

        foreach (var faction in content.Factions.Values)
        {
            factions.TryAdd(
                faction.Id,
                new WorldFactionDefinition(
                    faction.Id,
                    faction.Name,
                    faction.ReputationScale.DefaultValue,
                    faction.Description,
                    faction.ReputationScale.MinValue,
                    faction.ReputationScale.MaxValue));
        }

        return new WorldIndex(flags, counters, variables, factions, npcs, regions, discoveries, localizationKeys);
    }

    private static void ValidateLocalizations(GameContent content, WorldIndex index, List<string> errors)
    {
        foreach (var table in content.Localizations.Values)
        {
            var prefix = $"Localizations/{table.Id}";
            foreach (var kvp in table.Entries)
            {
                ValidateTextTokens(kvp.Value, $"{prefix}[{kvp.Key}]", index, errors);
            }
        }
    }

    private static void ValidateDialogues(GameContent content, WorldIndex index, List<string> errors)
    {
        foreach (var dialogue in content.Dialogues.Values)
        {
            var prefix = $"Dialogues/{dialogue.Id}";

            if (!index.Npcs.ContainsKey(dialogue.NpcId))
            {
                errors.Add($"{prefix}: references unknown npcId '{dialogue.NpcId}'.");
            }

            if (dialogue.EntryConditions is not null)
            {
                ValidateCondition(dialogue.EntryConditions, $"{prefix}.entryConditions", content, index, errors);
            }

            ValidateEffects(dialogue.OnEnterEffects, $"{prefix}.onEnterEffects", content, index, dialogue, errors);
            ValidateEffects(dialogue.OnExitEffects, $"{prefix}.onExitEffects", content, index, dialogue, errors);

            var nodesById = new Dictionary<string, DialogueNodeDefinition>(StringComparer.Ordinal);
            foreach (var node in dialogue.Nodes)
            {
                if (!nodesById.TryAdd(node.Id, node))
                {
                    errors.Add($"{prefix}: duplicate node id '{node.Id}'.");
                }
            }

            if (!nodesById.ContainsKey(dialogue.EntryNodeId))
            {
                errors.Add($"{prefix}: entryNodeId '{dialogue.EntryNodeId}' does not exist in nodes.");
                continue;
            }

            // Build adjacency + validate each node
            var outgoing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var canExitDirectly = new HashSet<string>(StringComparer.Ordinal);

            foreach (var node in dialogue.Nodes)
            {
                var nodePrefix = $"{prefix}/node[{node.Id}]";
                var targets = new List<string>();
                outgoing[node.Id] = targets;

                ValidateTextTokens(node.Text, $"{nodePrefix}.text", index, errors);
                ValidateLocalizationKey(node.LocalizationKey, $"{nodePrefix}.localizationKey", index, errors);
                ValidateEffects(node.OnEnterEffects, $"{nodePrefix}.onEnterEffects", content, index, dialogue, errors);

                if (node.EndsDialogue)
                {
                    canExitDirectly.Add(node.Id);
                }

                if (!string.IsNullOrWhiteSpace(node.AutoNextNodeId))
                {
                    if (!nodesById.ContainsKey(node.AutoNextNodeId))
                    {
                        errors.Add($"{nodePrefix}: autoNextNodeId '{node.AutoNextNodeId}' does not exist.");
                    }
                    else
                    {
                        targets.Add(node.AutoNextNodeId);
                    }
                }

                var choices = node.Choices ?? Array.Empty<DialogueChoiceDefinition>();
                if (!node.EndsDialogue && string.IsNullOrWhiteSpace(node.AutoNextNodeId) && choices.Count == 0)
                {
                    errors.Add($"{nodePrefix}: unintended dead end (no choices, no autoNextNodeId, and endsDialogue is false).");
                }

                var choiceIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var choice in choices)
                {
                    var choicePrefix = $"{nodePrefix}/choice[{choice.Id}]";
                    if (!choiceIds.Add(choice.Id))
                    {
                        errors.Add($"{nodePrefix}: duplicate choice id '{choice.Id}'.");
                    }

                    ValidateTextTokens(choice.Text, $"{choicePrefix}.text", index, errors);
                    ValidateLocalizationKey(choice.LocalizationKey, $"{choicePrefix}.localizationKey", index, errors);
                    if (!string.IsNullOrWhiteSpace(choice.DisabledReason))
                    {
                        ValidateTextTokens(choice.DisabledReason, $"{choicePrefix}.disabledReason", index, errors);
                    }

                    if (choice.Condition is not null)
                    {
                        ValidateCondition(choice.Condition, $"{choicePrefix}.condition", content, index, errors);
                    }

                    ValidateEffects(choice.Effects, $"{choicePrefix}.effects", content, index, dialogue, errors);

                    if (choice.EndsDialogue)
                    {
                        canExitDirectly.Add(node.Id);
                    }

                    if (!string.IsNullOrWhiteSpace(choice.NextNodeId))
                    {
                        if (!nodesById.ContainsKey(choice.NextNodeId))
                        {
                            errors.Add($"{choicePrefix}: nextNodeId '{choice.NextNodeId}' does not exist.");
                        }
                        else
                        {
                            targets.Add(choice.NextNodeId);
                        }
                    }

                    if (choice.SkillCheck is { } check)
                    {
                        if (!string.IsNullOrWhiteSpace(check.SkillId) && !content.Skills.ContainsKey(check.SkillId))
                        {
                            errors.Add($"{choicePrefix}: skillCheck references unknown skillId '{check.SkillId}'.");
                        }

                        if (!string.IsNullOrWhiteSpace(check.ToolId) && !content.Items.ContainsKey(check.ToolId))
                        {
                            errors.Add($"{choicePrefix}: skillCheck references unknown toolId '{check.ToolId}'.");
                        }

                        if (!nodesById.ContainsKey(check.SuccessNodeId))
                        {
                            errors.Add($"{choicePrefix}: skillCheck successNodeId '{check.SuccessNodeId}' does not exist.");
                        }
                        else
                        {
                            targets.Add(check.SuccessNodeId);
                        }

                        if (!nodesById.ContainsKey(check.FailureNodeId))
                        {
                            errors.Add($"{choicePrefix}: skillCheck failureNodeId '{check.FailureNodeId}' does not exist.");
                        }
                        else
                        {
                            targets.Add(check.FailureNodeId);
                        }

                        ValidateEffects(check.SuccessEffects, $"{choicePrefix}.skillCheck.successEffects", content, index, dialogue, errors);
                        ValidateEffects(check.FailureEffects, $"{choicePrefix}.skillCheck.failureEffects", content, index, dialogue, errors);
                    }
                    else if (!choice.EndsDialogue && string.IsNullOrWhiteSpace(choice.NextNodeId))
                    {
                        errors.Add($"{choicePrefix}: choice must specify nextNodeId, skillCheck, or endsDialogue: true.");
                    }
                }
            }

            // Reachability from entryNodeId
            var reachable = ComputeReachable(dialogue.EntryNodeId, outgoing);
            foreach (var node in dialogue.Nodes)
            {
                if (!reachable.Contains(node.Id))
                {
                    errors.Add($"{prefix}: node '{node.Id}' is unreachable from entryNodeId '{dialogue.EntryNodeId}'.");
                }
            }

            // Reverse reachability to ensure no inescapable loop
            var canReachExit = ComputeCanReachAny(nodesById.Keys, outgoing, canExitDirectly);
            foreach (var nodeId in reachable)
            {
                if (!canReachExit.Contains(nodeId))
                {
                    errors.Add($"{prefix}: node '{nodeId}' cannot reach any dialogue exit (inescapable loop or dead end).");
                }
            }
        }
    }

    private static void ValidateQuests(GameContent content, WorldIndex index, List<string> errors)
    {
        foreach (var quest in content.Quests.Values)
        {
            var prefix = $"Quests/{quest.Id}";

            ValidateTextTokens(quest.Description, $"{prefix}.description", index, errors);
            ValidateLocalizationKey(quest.LocalizationKey, $"{prefix}.localizationKey", index, errors);

            if (quest.EntryConditions is not null)
            {
                ValidateCondition(quest.EntryConditions, $"{prefix}.entryConditions", content, index, errors);
            }

            if (!string.IsNullOrWhiteSpace(quest.ChainNextQuestId))
            {
                if (string.Equals(quest.ChainNextQuestId, quest.Id, StringComparison.Ordinal))
                {
                    errors.Add($"{prefix}: chainNextQuestId cannot reference itself.");
                }
                else if (!content.Quests.ContainsKey(quest.ChainNextQuestId))
                {
                    errors.Add($"{prefix}: chainNextQuestId '{quest.ChainNextQuestId}' does not exist.");
                }
            }

            var stagesById = new Dictionary<string, QuestStageDefinition>(StringComparer.Ordinal);
            foreach (var stage in quest.Stages)
            {
                if (!stagesById.TryAdd(stage.Id, stage))
                {
                    errors.Add($"{prefix}: duplicate stage id '{stage.Id}'.");
                }
            }

            if (!stagesById.ContainsKey(quest.EntryStageId))
            {
                errors.Add($"{prefix}: entryStageId '{quest.EntryStageId}' does not exist in stages.");
                continue;
            }

            var outgoing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var terminalStages = new HashSet<string>(StringComparer.Ordinal);

            foreach (var stage in quest.Stages)
            {
                var stagePrefix = $"{prefix}/stage[{stage.Id}]";
                var targets = new List<string>();
                outgoing[stage.Id] = targets;

                ValidateTextTokens(stage.Description, $"{stagePrefix}.description", index, errors);
                ValidateLocalizationKey(stage.LocalizationKey, $"{stagePrefix}.localizationKey", index, errors);
                if (!string.IsNullOrWhiteSpace(stage.LocationSceneId) &&
                    !content.Scenes.ContainsKey(stage.LocationSceneId))
                {
                    errors.Add($"{stagePrefix}: locationSceneId references unknown scene '{stage.LocationSceneId}'.");
                }

                ValidateEffects(stage.OnEnterEffects, $"{stagePrefix}.onEnterEffects", content, index, dialogueContext: null, errors);

                if (stage.IsTerminal)
                {
                    terminalStages.Add(stage.Id);
                    if (stage.Outcome is null)
                    {
                        errors.Add($"{stagePrefix}: terminal stage must specify an outcome (Completed, Failed, or Expired).");
                    }
                }

                var objectiveIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var obj in stage.Objectives ?? Array.Empty<QuestObjectiveDefinition>())
                {
                    var objPrefix = $"{stagePrefix}/objective[{obj.Id}]";
                    if (!objectiveIds.Add(obj.Id))
                    {
                        errors.Add($"{stagePrefix}: duplicate objective id '{obj.Id}'.");
                    }

                    ValidateTextTokens(obj.Description, $"{objPrefix}.description", index, errors);
                    ValidateLocalizationKey(obj.LocalizationKey, $"{objPrefix}.localizationKey", index, errors);

                    if (!string.IsNullOrWhiteSpace(obj.TargetId))
                    {
                        switch (obj.Kind)
                        {
                            case QuestObjectiveKind.Kill when !content.Monsters.ContainsKey(obj.TargetId):
                                errors.Add($"{objPrefix}: Kill objective references unknown monster '{obj.TargetId}'.");
                                break;
                            case QuestObjectiveKind.Visit when !content.Scenes.ContainsKey(obj.TargetId):
                                errors.Add($"{objPrefix}: Visit objective references unknown scene '{obj.TargetId}'.");
                                break;
                            case QuestObjectiveKind.Collect or QuestObjectiveKind.Deliver when !content.Items.ContainsKey(obj.TargetId):
                                errors.Add($"{objPrefix}: {obj.Kind} objective references unknown item '{obj.TargetId}'.");
                                break;
                            case QuestObjectiveKind.WorldFlag when !index.Flags.ContainsKey(obj.TargetId):
                                errors.Add($"{objPrefix}: WorldFlag objective references undeclared world flag '{obj.TargetId}'.");
                                break;
                        }
                    }
                }

                var transitions = stage.Transitions ?? Array.Empty<QuestTransitionDefinition>();
                if (!stage.IsTerminal && transitions.Count == 0)
                {
                    errors.Add($"{stagePrefix}: non-terminal stage has no outgoing transitions (unintended dead end).");
                }

                if (stage.IsTerminal && !quest.Repeatable && transitions.Count > 0)
                {
                    errors.Add($"{stagePrefix}: terminal stage in non-repeatable quest cannot have outgoing transitions.");
                }

                foreach (var transition in transitions)
                {
                    if (!stagesById.ContainsKey(transition.ToStageId))
                    {
                        errors.Add($"{stagePrefix}: transition references unknown toStageId '{transition.ToStageId}'.");
                    }
                    else
                    {
                        targets.Add(transition.ToStageId);
                    }

                    if (transition.Condition is not null)
                    {
                        ValidateCondition(transition.Condition, $"{stagePrefix}.transition[{transition.ToStageId}].condition", content, index, errors);
                    }

                    ValidateEffects(transition.Effects, $"{stagePrefix}.transition[{transition.ToStageId}].effects", content, index, dialogueContext: null, errors);
                }

                if (stage.Rewards is { } rewards)
                {
                    if (rewards.ItemIds is not null)
                    {
                        foreach (var itemId in rewards.ItemIds)
                        {
                            if (!content.Items.ContainsKey(itemId))
                            {
                                errors.Add($"{stagePrefix}: reward references unknown item '{itemId}'.");
                            }
                        }
                    }

                    if (rewards.FactionReputation is not null)
                    {
                        foreach (var factionId in rewards.FactionReputation.Keys)
                        {
                            if (!index.Factions.ContainsKey(factionId))
                            {
                                errors.Add($"{stagePrefix}: reward references unknown faction '{factionId}'.");
                            }
                        }
                    }
                }
            }

            if (terminalStages.Count == 0)
            {
                errors.Add($"{prefix}: quest must define at least one terminal outcome stage.");
            }

            var reachable = ComputeReachable(quest.EntryStageId, outgoing);
            foreach (var stage in quest.Stages)
            {
                if (!reachable.Contains(stage.Id))
                {
                    errors.Add($"{prefix}: stage '{stage.Id}' is unreachable from entryStageId '{quest.EntryStageId}'.");
                }
            }

            var canReachTerminal = ComputeCanReachAny(stagesById.Keys, outgoing, terminalStages);
            foreach (var stageId in reachable)
            {
                if (!canReachTerminal.Contains(stageId))
                {
                    errors.Add($"{prefix}: stage '{stageId}' cannot reach any terminal outcome stage.");
                }
            }

            if (!quest.Repeatable && HasCycle(quest.EntryStageId, outgoing))
            {
                errors.Add($"{prefix}: non-repeatable quest graph contains a cycle.");
            }
        }
    }

    private static void ValidateCondition(
        ConditionExpression condition,
        string path,
        GameContent content,
        WorldIndex index,
        List<string> errors)
    {
        switch (condition.Kind)
        {
            case ConditionKind.And or ConditionKind.Or:
                if (condition.Children is null || condition.Children.Count == 0)
                {
                    errors.Add($"{path}: {condition.Kind} condition requires at least one child.");
                }
                else
                {
                    for (var i = 0; i < condition.Children.Count; i++)
                    {
                        ValidateCondition(condition.Children[i], $"{path}.children[{i}]", content, index, errors);
                    }
                }

                break;

            case ConditionKind.Not:
                if (condition.Child is null)
                {
                    errors.Add($"{path}: Not condition requires a child.");
                }
                else
                {
                    ValidateCondition(condition.Child, $"{path}.child", content, index, errors);
                }

                break;

            case ConditionKind.Flag:
                if (string.IsNullOrWhiteSpace(condition.Key) || !index.Flags.ContainsKey(condition.Key))
                {
                    errors.Add($"{path}: Flag condition references undeclared world flag '{condition.Key}'.");
                }

                break;

            case ConditionKind.Counter:
                if (string.IsNullOrWhiteSpace(condition.Key) || !index.Counters.ContainsKey(condition.Key))
                {
                    errors.Add($"{path}: Counter condition references undeclared world counter '{condition.Key}'.");
                }

                if (condition.Operator is not null && !NumericOperators.Contains(condition.Operator))
                {
                    errors.Add($"{path}: Counter condition has invalid operator '{condition.Operator}'.");
                }

                if (condition.IntValue is null)
                {
                    errors.Add($"{path}: Counter condition requires intValue.");
                }

                break;

            case ConditionKind.Variable:
                if (string.IsNullOrWhiteSpace(condition.Key) || !index.Variables.TryGetValue(condition.Key, out var varDef))
                {
                    errors.Add($"{path}: Variable condition references undeclared world variable '{condition.Key}'.");
                }
                else if (varDef.AllowedValues is { Count: > 0 } allowed &&
                         !string.IsNullOrWhiteSpace(condition.StringValue) &&
                         !allowed.Contains(condition.StringValue, StringComparer.Ordinal))
                {
                    errors.Add($"{path}: Variable condition value '{condition.StringValue}' is not in allowedValues for '{condition.Key}'.");
                }

                break;

            case ConditionKind.QuestStatus:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Quests.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: QuestStatus condition references unknown quest '{condition.TargetId}'.");
                }

                if (string.IsNullOrWhiteSpace(condition.StringValue) || !AllowedQuestStatuses.Contains(condition.StringValue))
                {
                    errors.Add($"{path}: QuestStatus condition has invalid status '{condition.StringValue}'.");
                }

                break;

            case ConditionKind.QuestStage:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Quests.TryGetValue(condition.TargetId, out var quest))
                {
                    errors.Add($"{path}: QuestStage condition references unknown quest '{condition.TargetId}'.");
                }
                else if (string.IsNullOrWhiteSpace(condition.SecondaryId) || !quest.Stages.Any(s => string.Equals(s.Id, condition.SecondaryId, StringComparison.Ordinal)))
                {
                    errors.Add($"{path}: QuestStage condition references unknown stage '{condition.SecondaryId}' on quest '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.ObjectiveComplete:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Quests.TryGetValue(condition.TargetId, out var objQuest))
                {
                    errors.Add($"{path}: ObjectiveComplete condition references unknown quest '{condition.TargetId}'.");
                }
                else if (string.IsNullOrWhiteSpace(condition.SecondaryId) ||
                         !objQuest.Stages.SelectMany(s => s.Objectives ?? Array.Empty<QuestObjectiveDefinition>()).Any(o => string.Equals(o.Id, condition.SecondaryId, StringComparison.Ordinal)))
                {
                    errors.Add($"{path}: ObjectiveComplete condition references unknown objective '{condition.SecondaryId}' on quest '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.FactionReputation:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !index.Factions.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: FactionReputation condition references unknown faction '{condition.TargetId}'.");
                }

                if (condition.IntValue is null)
                {
                    errors.Add($"{path}: FactionReputation condition requires intValue.");
                }

                break;

            case ConditionKind.NpcAttitude:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !index.Npcs.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: NpcAttitude condition references unknown NPC '{condition.TargetId}'.");
                }

                if (string.IsNullOrWhiteSpace(condition.StringValue) || !AllowedAttitudes.Contains(condition.StringValue))
                {
                    errors.Add($"{path}: NpcAttitude condition has invalid attitude '{condition.StringValue}'.");
                }

                break;

            case ConditionKind.ActorClass:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Classes.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: ActorClass condition references unknown class '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.ActorSpecies:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Species.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: ActorSpecies condition references unknown species '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.ActorSkillProficiency:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Skills.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: ActorSkillProficiency condition references unknown skill '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.HasItem:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Items.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: HasItem condition references unknown item '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.KnowsSpell:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !content.Spells.ContainsKey(condition.TargetId))
                {
                    errors.Add($"{path}: KnowsSpell condition references unknown spell '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.Discovery:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !index.Discoveries.Contains(condition.TargetId))
                {
                    errors.Add($"{path}: Discovery condition references undeclared discovery '{condition.TargetId}'.");
                }

                break;

            case ConditionKind.RegionState:
                if (string.IsNullOrWhiteSpace(condition.TargetId) || !index.Regions.TryGetValue(condition.TargetId, out var regionDef))
                {
                    errors.Add($"{path}: RegionState condition references unknown region '{condition.TargetId}'.");
                }
                else if (regionDef.AllowedStates is { Count: > 0 } allowed &&
                         !string.IsNullOrWhiteSpace(condition.StringValue) &&
                         !allowed.Contains(condition.StringValue, StringComparer.Ordinal))
                {
                    errors.Add($"{path}: RegionState condition state '{condition.StringValue}' is not in allowedStates for region '{condition.TargetId}'.");
                }

                break;
        }
    }

    private static void ValidateEffects(
        IReadOnlyList<EffectAction>? effects,
        string path,
        GameContent content,
        WorldIndex index,
        DialogueDefinition? dialogueContext,
        List<string> errors)
    {
        if (effects is null)
        {
            return;
        }

        for (var i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            var itemPath = $"{path}[{i}]";

            switch (effect.Kind)
            {
                case EffectKind.SetFlag or EffectKind.ToggleFlag:
                    if (string.IsNullOrWhiteSpace(effect.Key) || !index.Flags.ContainsKey(effect.Key))
                    {
                        errors.Add($"{itemPath}: {effect.Kind} targets undeclared world flag '{effect.Key}'.");
                    }

                    if (effect.Kind == EffectKind.SetFlag && effect.BoolValue is null)
                    {
                        errors.Add($"{itemPath}: SetFlag requires boolValue.");
                    }

                    break;

                case EffectKind.SetCounter or EffectKind.AddCounter:
                    if (string.IsNullOrWhiteSpace(effect.Key) || !index.Counters.ContainsKey(effect.Key))
                    {
                        errors.Add($"{itemPath}: {effect.Kind} targets undeclared world counter '{effect.Key}'.");
                    }

                    if (effect.IntValue is null)
                    {
                        errors.Add($"{itemPath}: {effect.Kind} requires intValue.");
                    }

                    break;

                case EffectKind.SetVariable:
                    if (string.IsNullOrWhiteSpace(effect.Key) || !index.Variables.TryGetValue(effect.Key, out var varDef))
                    {
                        errors.Add($"{itemPath}: SetVariable targets undeclared world variable '{effect.Key}'.");
                    }
                    else if (effect.StringValue is null)
                    {
                        errors.Add($"{itemPath}: SetVariable requires stringValue.");
                    }
                    else if (varDef.AllowedValues is { Count: > 0 } allowed && !allowed.Contains(effect.StringValue, StringComparer.Ordinal))
                    {
                        errors.Add($"{itemPath}: SetVariable value '{effect.StringValue}' is not in allowedValues for '{effect.Key}'.");
                    }

                    break;

                case EffectKind.ModifyFactionReputation:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !index.Factions.ContainsKey(effect.TargetId))
                    {
                        errors.Add($"{itemPath}: ModifyFactionReputation references unknown faction '{effect.TargetId}'.");
                    }

                    if (effect.IntValue is null)
                    {
                        errors.Add($"{itemPath}: ModifyFactionReputation requires intValue.");
                    }

                    break;

                case EffectKind.SetNpcAttitude:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !index.Npcs.ContainsKey(effect.TargetId))
                    {
                        errors.Add($"{itemPath}: SetNpcAttitude references unknown NPC '{effect.TargetId}'.");
                    }

                    if (string.IsNullOrWhiteSpace(effect.StringValue) || !AllowedAttitudes.Contains(effect.StringValue))
                    {
                        errors.Add($"{itemPath}: SetNpcAttitude has invalid attitude '{effect.StringValue}'.");
                    }

                    break;

                case EffectKind.StartQuest or EffectKind.CompleteQuest or EffectKind.FailQuest:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !content.Quests.ContainsKey(effect.TargetId))
                    {
                        errors.Add($"{itemPath}: {effect.Kind} references unknown quest '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.AdvanceQuest:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !content.Quests.TryGetValue(effect.TargetId, out var advQuest))
                    {
                        errors.Add($"{itemPath}: AdvanceQuest references unknown quest '{effect.TargetId}'.");
                    }
                    else if (string.IsNullOrWhiteSpace(effect.SecondaryId) || !advQuest.Stages.Any(s => string.Equals(s.Id, effect.SecondaryId, StringComparison.Ordinal)))
                    {
                        errors.Add($"{itemPath}: AdvanceQuest references unknown stage '{effect.SecondaryId}' on quest '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.ProgressObjective:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !content.Quests.TryGetValue(effect.TargetId, out var progQuest))
                    {
                        errors.Add($"{itemPath}: ProgressObjective references unknown quest '{effect.TargetId}'.");
                    }
                    else if (string.IsNullOrWhiteSpace(effect.SecondaryId) ||
                             !progQuest.Stages.SelectMany(s => s.Objectives ?? Array.Empty<QuestObjectiveDefinition>()).Any(o => string.Equals(o.Id, effect.SecondaryId, StringComparison.Ordinal)))
                    {
                        errors.Add($"{itemPath}: ProgressObjective references unknown objective '{effect.SecondaryId}' on quest '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.AddItem or EffectKind.RemoveItem:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !content.Items.ContainsKey(effect.TargetId))
                    {
                        errors.Add($"{itemPath}: {effect.Kind} references unknown item '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.SetRegionState:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !index.Regions.TryGetValue(effect.TargetId, out var regionDef))
                    {
                        errors.Add($"{itemPath}: SetRegionState references unknown region '{effect.TargetId}'.");
                    }
                    else if (regionDef.AllowedStates is { Count: > 0 } allowed &&
                             (string.IsNullOrWhiteSpace(effect.StringValue) || !allowed.Contains(effect.StringValue, StringComparer.Ordinal)))
                    {
                        errors.Add($"{itemPath}: SetRegionState state '{effect.StringValue}' is not in allowedStates for region '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.MarkDiscovery:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) || !index.Discoveries.Contains(effect.TargetId))
                    {
                        errors.Add($"{itemPath}: MarkDiscovery references undeclared discovery '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.EmitMessage:
                    if (!string.IsNullOrWhiteSpace(effect.StringValue))
                    {
                        ValidateTextTokens(effect.StringValue, $"{itemPath}.stringValue", index, errors);
                    }

                    break;

                case EffectKind.StartCombat:
                    if (string.IsNullOrWhiteSpace(effect.TargetId) ||
                        (!content.EncounterTables.ContainsKey(effect.TargetId) && !content.Monsters.ContainsKey(effect.TargetId)))
                    {
                        errors.Add($"{itemPath}: StartCombat references unknown encounter table or monster '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.OpenDialogueNode:
                    if (dialogueContext is not null &&
                        (string.IsNullOrWhiteSpace(effect.TargetId) || !dialogueContext.Nodes.Any(n => string.Equals(n.Id, effect.TargetId, StringComparison.Ordinal))))
                    {
                        errors.Add($"{itemPath}: OpenDialogueNode references unknown node '{effect.TargetId}' in dialogue '{dialogueContext.Id}'.");
                    }

                    break;

                case EffectKind.StartRadiantQuest or EffectKind.TurnInRadiantQuest:
                    if (!string.IsNullOrWhiteSpace(effect.TargetId) &&
                        !effect.TargetId.Contains('{', StringComparison.Ordinal) &&
                        !content.QuestTemplates.ContainsKey(effect.TargetId) &&
                        !content.Quests.ContainsKey(effect.TargetId) &&
                        !index.Npcs.ContainsKey(effect.TargetId))
                    {
                        errors.Add($"{itemPath}: {effect.Kind} targets unknown quest template, quest, or NPC '{effect.TargetId}'.");
                    }

                    break;

                case EffectKind.Conditional:
                    if (effect.Condition is null)
                    {
                        errors.Add($"{itemPath}: Conditional effect requires condition.");
                    }
                    else
                    {
                        ValidateCondition(effect.Condition, $"{itemPath}.condition", content, index, errors);
                    }

                    ValidateEffects(effect.ThenEffects, $"{itemPath}.thenEffects", content, index, dialogueContext, errors);
                    ValidateEffects(effect.ElseEffects, $"{itemPath}.elseEffects", content, index, dialogueContext, errors);
                    break;
            }
        }
    }

    private static void ValidateLocalizationKey(string? localizationKey, string path, WorldIndex index, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(localizationKey))
        {
            return;
        }

        if (!index.LocalizationKeys.Contains(localizationKey))
        {
            errors.Add($"{path}: localizationKey '{localizationKey}' was not found in any localization table.");
        }
    }

    private static void ValidateTextTokens(string text, string path, WorldIndex index, List<string> errors)
    {
        if (DisallowedMarkupRegex.IsMatch(text))
        {
            errors.Add($"{path}: text contains disallowed HTML/script markup.");
        }

        foreach (Match match in TokenRegex.Matches(text))
        {
            var token = match.Groups[1].Value.Trim();
            if (StaticAllowedTokens.Contains(token))
            {
                continue;
            }

            if (token.StartsWith("counter.", StringComparison.Ordinal))
            {
                var key = token["counter.".Length..];
                if (!index.Counters.ContainsKey(key))
                {
                    errors.Add($"{path}: text token '{{{token}}}' references undeclared world counter '{key}'.");
                }

                continue;
            }

            if (token.StartsWith("variable.", StringComparison.Ordinal))
            {
                var key = token["variable.".Length..];
                if (!index.Variables.ContainsKey(key))
                {
                    errors.Add($"{path}: text token '{{{token}}}' references undeclared world variable '{key}'.");
                }

                continue;
            }

            if (token.StartsWith("faction.", StringComparison.Ordinal) && token.EndsWith(".reputation", StringComparison.Ordinal))
            {
                var factionId = token["faction.".Length..^".reputation".Length];
                if (!index.Factions.ContainsKey(factionId))
                {
                    errors.Add($"{path}: text token '{{{token}}}' references unknown faction '{factionId}'.");
                }

                continue;
            }

            errors.Add($"{path}: unknown or unsupported dynamic text token '{{{token}}}'.");
        }
    }

    private static HashSet<string> ComputeReachable(string start, Dictionary<string, List<string>> outgoing)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        visited.Add(start);
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!outgoing.TryGetValue(current, out var nexts))
            {
                continue;
            }

            foreach (var next in nexts)
            {
                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }

    private static HashSet<string> ComputeCanReachAny(
        IEnumerable<string> allNodes,
        Dictionary<string, List<string>> outgoing,
        HashSet<string> goals)
    {
        var reverse = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var node in allNodes)
        {
            reverse[node] = new List<string>();
        }

        foreach (var kvp in outgoing)
        {
            foreach (var target in kvp.Value)
            {
                if (reverse.TryGetValue(target, out var list))
                {
                    list.Add(kvp.Key);
                }
            }
        }

        var canReach = new HashSet<string>(goals, StringComparer.Ordinal);
        var queue = new Queue<string>(goals);
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (!reverse.TryGetValue(current, out var parents))
            {
                continue;
            }

            foreach (var parent in parents)
            {
                if (canReach.Add(parent))
                {
                    queue.Enqueue(parent);
                }
            }
        }

        return canReach;
    }

    private static bool HasCycle(string start, Dictionary<string, List<string>> outgoing)
    {
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);

        bool Dfs(string node)
        {
            if (visiting.Contains(node))
            {
                return true;
            }

            if (!visited.Add(node))
            {
                return false;
            }

            visiting.Add(node);
            if (outgoing.TryGetValue(node, out var nexts))
            {
                foreach (var next in nexts)
                {
                    if (Dfs(next))
                    {
                        return true;
                    }
                }
            }

            visiting.Remove(node);
            return false;
        }

        return Dfs(start);
    }

    internal static WorldIndex CreateWorldIndexForExternalValidation(GameContent content)
    {
        var ignoredErrors = new List<string>();
        return BuildWorldIndex(content, ignoredErrors);
    }

    internal static void ValidateEmbeddedCondition(
        ConditionExpression? condition,
        string path,
        GameContent content,
        WorldIndex index,
        List<string> errors)
    {
        if (condition is null)
        {
            return;
        }

        ValidateCondition(condition, path, content, index, errors);
    }

    internal static void ValidateEmbeddedEffects(
        IReadOnlyList<EffectAction>? effects,
        string path,
        GameContent content,
        WorldIndex index,
        List<string> errors)
    {
        ValidateEffects(effects, path, content, index, null, errors);
    }

    internal sealed record WorldIndex(
        Dictionary<string, WorldFlagDefinition> Flags,
        Dictionary<string, WorldCounterDefinition> Counters,
        Dictionary<string, WorldVariableDefinition> Variables,
        Dictionary<string, WorldFactionDefinition> Factions,
        Dictionary<string, WorldNpcDefinition> Npcs,
        Dictionary<string, WorldRegionDefinition> Regions,
        HashSet<string> Discoveries,
        HashSet<string> LocalizationKeys);
}

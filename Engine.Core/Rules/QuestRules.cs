// <copyright file="QuestRules.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using System.Globalization;
using System.Text.RegularExpressions;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Pure deterministic radiant quest rules: offer eligibility selection, target binding, text resolution,
/// reward rolling, event-driven objective progression, expiry, and turn-in state transitions.
/// </summary>
public static class QuestRules
{
    private const double MaxRadiantTargetDistanceTiles = 48; // legacy fallback cap (see GetLocalTargetRadiusTiles)

    private static readonly Regex TokenRegex = new(@"\{([A-Za-z0-9._-]+)\}", RegexOptions.Compiled);

    /// <summary>Builds the deterministic quest instance id for a giver/template/offer sequence.</summary>
    /// <param name="templateId">Quest template id.</param>
    /// <param name="giverNpcId">Generated giver NPC id.</param>
    /// <param name="offerSequence">Per-giver offer sequence.</param>
    /// <returns>Deterministic quest instance id.</returns>
    public static string BuildQuestId(string templateId, string giverNpcId, int offerSequence)
        => $"radiant-{templateId}-{giverNpcId}-{offerSequence.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>Gets candidate quest template ids for a giver NPC including unlocked templates.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="world">World view.</param>
    /// <param name="history">Quest history.</param>
    /// <returns>Distinct ordered candidate template ids.</returns>
    public static IReadOnlyList<string> GetCandidateTemplateIds(
        GameContent content,
        RadiantQuestWorldView world,
        RadiantQuestHistory history)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(history);
        var ids = new List<string>();
        if (!string.IsNullOrWhiteSpace(world.GiverTemplateId) &&
            content.NpcTemplates.TryGetValue(world.GiverTemplateId, out var npcTemplate) &&
            npcTemplate.QuestTemplateIds is { Count: > 0 })
        {
            foreach (var id in npcTemplate.QuestTemplateIds)
            {
                if (!ids.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    ids.Add(id);
                }
            }
        }

        if (ids.Count > 0)
        {
            foreach (var id in history.UnlockedTemplateIds)
            {
                if (!ids.Contains(id, StringComparer.OrdinalIgnoreCase))
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }

    /// <summary>Evaluates whether a template can currently be offered to the giver.</summary>
    /// <param name="template">Quest template.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="world">World view.</param>
    /// <param name="history">Quest history.</param>
    /// <param name="nowSeconds">Current game clock seconds.</param>
    /// <returns>True when the template is eligible for offer.</returns>
    public static bool IsEligibleForOffer(
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        RadiantQuestHistory history,
        long nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(history);
        if (template.Weight <= 0)
        {
            return false;
        }

        if (world.PartyLevel < template.MinLevel || world.PartyLevel > template.MaxLevel)
        {
            return false;
        }

        if (template.WorldgenThemeIds is { Count: > 0 } &&
            !template.WorldgenThemeIds.Contains(world.ThemeId, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (template.ThemeTags is { Count: > 0 } &&
            content.WorldgenThemes.TryGetValue(world.ThemeId, out var theme) &&
            theme.ThemeTags is { Count: > 0 } &&
            !template.ThemeTags.Any(tag => theme.ThemeTags.Contains(tag, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (history.ActiveTemplateIds.Contains(template.Id, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!template.Repeatable && history.CompletedTemplateIds.Contains(template.Id, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        if (history.CooldownUntilByTemplate.TryGetValue(template.Id, out var cooldownUntil) && nowSeconds < cooldownUntil)
        {
            return false;
        }

        if (template.PrerequisiteTemplateIds is { Count: > 0 } &&
            template.PrerequisiteTemplateIds.Any(id => !history.CompletedTemplateIds.Contains(id, StringComparer.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (template.PrerequisiteQuestIds is { Count: > 0 } &&
            template.PrerequisiteQuestIds.Any(id => !(history.CompletedAuthoredQuestIds?.Contains(id, StringComparer.OrdinalIgnoreCase) ?? false)))
        {
            return false;
        }

        if (template.Preconditions is { Count: > 0 } && world.ConditionEvaluator is not null &&
            !template.Preconditions.All(world.ConditionEvaluator))
        {
            return false;
        }

        return true;
    }

    /// <summary>Gets all currently eligible quest templates for the giver's candidate pool.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="world">World view.</param>
    /// <param name="history">Quest history.</param>
    /// <param name="nowSeconds">Current game clock seconds.</param>
    /// <returns>Eligible templates ordered by id.</returns>
    public static IReadOnlyList<QuestTemplateDefinition> GetEligibleOfferTemplates(
        GameContent content,
        RadiantQuestWorldView world,
        RadiantQuestHistory history,
        long nowSeconds)
    {
        var result = new List<QuestTemplateDefinition>();
        foreach (var id in GetCandidateTemplateIds(content, world, history))
        {
            if (content.QuestTemplates.TryGetValue(id, out var template) &&
                IsEligibleForOffer(template, content, world, history, nowSeconds))
            {
                result.Add(template);
            }
        }

        return result.OrderBy(t => t.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>Selects an eligible quest template deterministically weighted by offer sequence.</summary>
    /// <param name="content">Composed content.</param>
    /// <param name="world">World view.</param>
    /// <param name="history">Quest history.</param>
    /// <param name="nowSeconds">Current game clock seconds.</param>
    /// <param name="worldSeed">World seed.</param>
    /// <param name="offerSequence">Per-giver offer sequence.</param>
    /// <param name="excludedTemplateIds">Optional templates already rejected during offer construction.</param>
    /// <returns>Selected template or null when none eligible.</returns>
    public static QuestTemplateDefinition? SelectOfferTemplate(
        GameContent content,
        RadiantQuestWorldView world,
        RadiantQuestHistory history,
        long nowSeconds,
        ulong worldSeed,
        int offerSequence,
        IReadOnlySet<string>? excludedTemplateIds = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        var eligible = GetEligibleOfferTemplates(content, world, history, nowSeconds);
        if (excludedTemplateIds is { Count: > 0 })
        {
            eligible = eligible.Where(template => !excludedTemplateIds.Contains(template.Id)).ToArray();
        }

        if (eligible.Count == 0)
        {
            return null;
        }

        var rng = SeedDerivation.DeriveRng(worldSeed, $"world/quest/offer/{world.GiverNpcId}/{offerSequence.ToString(CultureInfo.InvariantCulture)}");
        var total = eligible.Sum(t => Math.Max(1, t.Weight));
        var (roll, _) = rng.NextInt(0, Math.Max(0, total - 1));
        var cumulative = 0;
        foreach (var template in eligible)
        {
            cumulative += Math.Max(1, template.Weight);
            if (roll < cumulative)
            {
                return template;
            }
        }

        return eligible[0];
    }

    /// <summary>
    /// Instantiates a quest template into a fully bound pending offer with resolved text, rolled objectives,
    /// and a pre-rolled reward bundle.
    /// </summary>
    /// <param name="template">Quest template.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="world">World view.</param>
    /// <param name="questId">Deterministic quest instance id.</param>
    /// <param name="offerSequence">Per-giver offer sequence.</param>
    /// <param name="nowSeconds">Current game clock seconds.</param>
    /// <param name="worldSeed">World seed.</param>
    /// <param name="naming">Optional shared procedural naming context.</param>
    /// <returns>Build result with instance or diagnostics.</returns>
    public static RadiantQuestBuildResult BuildQuestInstance(
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        string questId,
        int offerSequence,
        long nowSeconds,
        ulong worldSeed,
        NameGenerationContext? naming = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(world);
        naming ??= new NameGenerationContext(
            worldSeed,
            content,
            NameGenerator.SelectWorldCultures(worldSeed, content, world.Map),
            registry: null,
            map: world.Map);
        var issues = new List<string>();
        var rng = SeedDerivation.DeriveRng(worldSeed, $"world/quest/instance/{questId}");
        var targetList = new List<BoundQuestTarget>();
        var targetsBySlot = new Dictionary<string, BoundQuestTarget>(StringComparer.OrdinalIgnoreCase);
        foreach (var selector in template.TargetSelectors ?? Array.Empty<QuestTargetSelector>())
        {
            var resolved = ResolveTarget(selector, template, content, world, questId, ref rng, issues, naming);
            if (resolved is null)
            {
                issues.Add($"Quest template '{template.Id}' selector '{selector.SlotId}' could not be resolved.");
                continue;
            }

            targetList.Add(resolved);
            targetsBySlot[selector.SlotId] = resolved;
        }

        if (issues.Count > 0)
        {
            return new RadiantQuestBuildResult(false, null, issues);
        }

        var slotLabels = targetsBySlot.ToDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.DisplayName,
            StringComparer.OrdinalIgnoreCase);
        var objectives = new List<RadiantQuestObjectiveState>();
        foreach (var obj in template.Objectives ?? Array.Empty<QuestTemplateObjective>())
        {
            var required = RollRange(obj.CountMin, obj.CountMax, ref rng);
            var count = required;
            var descriptionTemplate = string.IsNullOrWhiteSpace(obj.DescriptionTemplate) ? obj.TextTemplate : obj.DescriptionTemplate;
            var description = ResolveText(descriptionTemplate, slotLabels, count, targetsBySlot);
            var boundTarget = targetsBySlot.GetValueOrDefault(obj.TargetSlotId);
            if (boundTarget is not null &&
                obj.ObjectiveType is QuestTemplateObjectiveType.Deliver or QuestTemplateObjectiveType.Talk or QuestTemplateObjectiveType.Escort &&
                !string.IsNullOrWhiteSpace(boundTarget.DisplayName) &&
                !description.Contains(boundTarget.DisplayName, StringComparison.OrdinalIgnoreCase))
            {
                description = $"{description.TrimEnd('.')}. Recipient: {boundTarget.DisplayName}.";
            }

            if (boundTarget is not null &&
                obj.ObjectiveType is QuestTemplateObjectiveType.Kill or QuestTemplateObjectiveType.Clear or QuestTemplateObjectiveType.Visit &&
                !string.IsNullOrWhiteSpace(boundTarget.SceneId))
            {
                var siteId = boundTarget.SceneId.StartsWith("scene-", StringComparison.OrdinalIgnoreCase)
                    ? boundTarget.SceneId["scene-".Length..]
                    : boundTarget.SceneId;
                if (world.Map.Sites.TryGetValue(siteId, out var targetSite) &&
                    !description.Contains(targetSite.Name, StringComparison.OrdinalIgnoreCase))
                {
                    description = $"{description.TrimEnd('.')} (Area: {targetSite.Name}).";
                }
            }

            objectives.Add(new RadiantQuestObjectiveState(
                obj.Id,
                obj.ObjectiveType,
                obj.TargetSlotId,
                description,
                required,
                0,
                obj.Optional,
                obj.CraftingRecipeId,
                obj.DeliveryItemId,
                Math.Max(1, obj.DeliveryQuantity),
                obj.DeliveryGrantOnAccept,
                obj.DeliverySource));
        }

        var primaryCount = objectives.FirstOrDefault()?.RequiredCount ?? 1;
        var giverSite = !string.IsNullOrWhiteSpace(world.GiverSiteId) && world.Map.Sites.TryGetValue(world.GiverSiteId, out var foundSite)
            ? foundSite
            : world.Map.Sites.TryGetValue(world.Map.StartingSiteId, out var startingSite) ? startingSite : null;
        var title = !string.IsNullOrWhiteSpace(template.TitleTemplate)
            ? ResolveText(template.TitleTemplate, slotLabels, primaryCount, targetsBySlot)
            : naming.Generate(new NameGenerationRequest(
                EntityKey: $"quest/{questId}/title",
                Category: NameTableCategory.Quest,
                ExplicitNameTableId: template.NameTableId,
                FallbackName: template.Name,
                RegionKey: giverSite is null ? null : NameGenerationContext.ResolveRegionKey(giverSite.X, giverSite.Y),
                DominantCultureId: naming.ResolveDominantCulture(giverSite?.X ?? 0, giverSite?.Y ?? 0)));
        var summary = ResolveText(template.SummaryTemplate ?? template.Description, slotLabels, primaryCount, targetsBySlot);
        var offer = ResolveText(template.OfferDialogueTemplate ?? template.Description, slotLabels, primaryCount, targetsBySlot);
        var completion = ResolveText(template.CompletionDialogueTemplate ?? "Thank you for your help.", slotLabels, primaryCount, targetsBySlot);
        var dangerTier = Math.Clamp(giverSite?.DangerTier ?? 1, 1, 4);
        var rewards = BuildRewardBundle(template, content, world, questId, worldSeed, dangerTier, issues);

        var instance = new RadiantQuestInstance(
            QuestId: questId,
            TemplateId: template.Id,
            Title: title,
            Summary: summary,
            OfferText: offer,
            CompletionText: completion,
            Category: template.Category,
            Status: RadiantQuestStatus.Available,
            GiverNpcId: world.GiverNpcId,
            GiverTemplateId: world.GiverTemplateId,
            GiverSiteId: giverSite?.SiteId ?? world.GiverSiteId,
            GiverSceneId: world.GiverSceneId,
            GiverFactionId: world.GiverFactionId,
            GiverName: world.GiverName,
            GiverSettlementName: world.GiverSettlementName,
            Targets: targetList,
            Objectives: objectives,
            Rewards: rewards,
            Repeatable: template.Repeatable,
            CooldownHours: Math.Max(0, template.CooldownHours),
            TimeLimitHours: template.TimeLimitHours,
            ExpiryBehavior: template.ExpiryBehavior,
            OfferSequence: offerSequence,
            CreatedAtSeconds: nowSeconds,
            StartedAtSeconds: null,
            CompletedAtSeconds: null,
            ExpiresAtSeconds: null,
            CooldownUntilSeconds: null,
            Seed: rng.Seed,
            Level: Math.Clamp(world.PartyLevel, 1, 20),
            DangerTier: dangerTier);
        return new RadiantQuestBuildResult(true, instance, issues);
    }

    /// <summary>Accepts a pending quest offer, moving it to active and computing its expiry timestamp.</summary>
    /// <param name="offer">Pending offer instance.</param>
    /// <param name="nowSeconds">Current game clock seconds.</param>
    /// <returns>Active quest instance.</returns>
    public static RadiantQuestInstance AcceptOffer(RadiantQuestInstance offer, long nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (offer.Status != RadiantQuestStatus.Available)
        {
            return offer;
        }

        var expires = offer.TimeLimitHours.HasValue
            ? nowSeconds + (offer.TimeLimitHours.Value * 3600L)
            : (long?)null;
        return offer with
        {
            Status = RadiantQuestStatus.Active,
            StartedAtSeconds = nowSeconds,
            ExpiresAtSeconds = expires,
        };
    }

    /// <summary>Applies expiry rules against the current game clock.</summary>
    /// <param name="instance">Quest instance.</param>
    /// <param name="nowSeconds">Current game clock seconds.</param>
    /// <returns>Updated instance and whether it changed status.</returns>
    public static (RadiantQuestInstance Instance, bool Changed) ApplyExpiry(RadiantQuestInstance instance, long nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (instance.Status != RadiantQuestStatus.Active && instance.Status != RadiantQuestStatus.ReadyToTurnIn)
        {
            return (instance, false);
        }

        if (!instance.ExpiresAtSeconds.HasValue || nowSeconds < instance.ExpiresAtSeconds.Value)
        {
            return (instance, false);
        }

        if (instance.ExpiryBehavior == QuestExpiryBehavior.None)
        {
            return (instance, false);
        }

        var nextStatus = instance.ExpiryBehavior switch
        {
            QuestExpiryBehavior.Fail => RadiantQuestStatus.Failed,
            QuestExpiryBehavior.Expire => RadiantQuestStatus.Expired,
            QuestExpiryBehavior.Reassign => RadiantQuestStatus.Reassigned,
            _ => instance.Status,
        };
        if (nextStatus == instance.Status)
        {
            return (instance, false);
        }

        var cooldownUntil = instance.Repeatable && instance.CooldownHours > 0
            ? nowSeconds + (instance.CooldownHours * 3600L)
            : (long?)null;
        return (instance with { Status = nextStatus, CooldownUntilSeconds = cooldownUntil }, true);
    }

    /// <summary>Voluntarily abandons an active or ready-to-turn-in quest.</summary>
    /// <param name="instance">Quest instance.</param>
    /// <returns>Abandoned instance, or the original instance when not active/ready.</returns>
    public static RadiantQuestInstance Abandon(RadiantQuestInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return instance.Status is RadiantQuestStatus.Active or RadiantQuestStatus.ReadyToTurnIn
            ? instance with { Status = RadiantQuestStatus.Abandoned, ExpiresAtSeconds = null, CooldownUntilSeconds = null }
            : instance;
    }

    /// <summary>Transitions a ready-to-turn-in quest to completed and starts repeat cooldown.</summary>
    /// <param name="instance">Quest instance.</param>
    /// <param name="nowSeconds">Current game clock seconds.</param>
    /// <returns>Completed instance (or original when not ready).</returns>
    public static RadiantQuestInstance TurnIn(RadiantQuestInstance instance, long nowSeconds)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (instance.Status != RadiantQuestStatus.ReadyToTurnIn)
        {
            return instance;
        }

        var cooldownUntil = instance.Repeatable && instance.CooldownHours > 0
            ? nowSeconds + (instance.CooldownHours * 3600L)
            : (long?)null;
        return instance with
        {
            Status = RadiantQuestStatus.Completed,
            CompletedAtSeconds = nowSeconds,
            CooldownUntilSeconds = cooldownUntil,
        };
    }

    /// <summary>Applies a typed gameplay progress event to a radiant quest instance.</summary>
    /// <param name="instance">Quest instance.</param>
    /// <param name="ev">Progress event.</param>
    /// <param name="content">Composed content.</param>
    /// <param name="itemCounts">Optional party inventory counts for collect/deliver checks.</param>
    /// <returns>Progress result with updated instance, feedback, and optional consumed item.</returns>
    public static RadiantQuestProgressResult ApplyEvent(
        RadiantQuestInstance instance,
        RadiantQuestEvent ev,
        GameContent content,
        IReadOnlyDictionary<string, int>? itemCounts = null)
    {
        ArgumentNullException.ThrowIfNull(instance);
        ArgumentNullException.ThrowIfNull(ev);
        ArgumentNullException.ThrowIfNull(content);
        if (instance.Status != RadiantQuestStatus.Active && instance.Status != RadiantQuestStatus.ReadyToTurnIn)
        {
            return new RadiantQuestProgressResult(instance, false, Array.Empty<string>());
        }

        var feedback = new List<string>();
        var changed = false;
        var consumedItemId = (string?)null;
        var consumedQuantity = 1;
        var updatedObjectives = new List<RadiantQuestObjectiveState>(instance.Objectives.Count);
        foreach (var obj in instance.Objectives)
        {
            var target = instance.FindTarget(obj.TargetSlotId);
            var nextCount = obj.CurrentCount;
            if (!obj.Completed && target is not null)
            {
                var (progressed, overrideCount, consumed) = EvaluateObjectiveProgress(instance, obj, target, ev, content, itemCounts);
                if (progressed)
                {
                    nextCount = Math.Min(obj.RequiredCount, overrideCount ?? (obj.CurrentCount + Math.Max(1, ev.Amount)));
                    if (nextCount != obj.CurrentCount)
                    {
                        changed = true;
                        feedback.Add($"Quest Updated [{instance.Title}]: {obj.Description} ({nextCount}/{obj.RequiredCount})");
                    }

                    if (consumed is not null)
                    {
                        consumedItemId = consumed;
                        consumedQuantity = obj.ObjectiveType == QuestTemplateObjectiveType.Deliver
                            ? Math.Max(1, obj.DeliveryQuantity)
                            : 1;
                    }
                }
            }

            updatedObjectives.Add(obj with { CurrentCount = nextCount });
        }

        if (!changed)
        {
            return new RadiantQuestProgressResult(instance, false, feedback, consumedItemId, consumedQuantity);
        }

        var updated = instance with { Objectives = updatedObjectives };
        if (updated.Status == RadiantQuestStatus.Active && updated.RequiredObjectivesComplete)
        {
            updated = updated with { Status = RadiantQuestStatus.ReadyToTurnIn };
            feedback.Add($"Quest Ready to Turn In: {updated.Title}");
        }

        return new RadiantQuestProgressResult(updated, true, feedback, consumedItemId, consumedQuantity);
    }

    /// <summary>
    /// Resolves talk-time quest/site/target tokens in a generated dialogue using the currently selected
    /// radiant quest offer (or safe generic fallbacks when no quest is available).
    /// </summary>
    /// <param name="generated">Generated dialogue with preserved talk-time tokens.</param>
    /// <param name="quest">Pending or active radiant quest selected for the talk interaction.</param>
    /// <param name="fallbackSettlementName">Fallback settlement label when no quest site is bound.</param>
    /// <returns>Dialogue definition with talk-time tokens resolved.</returns>
    public static DialogueDefinition ResolveGeneratedDialogue(
        GeneratedDialogue generated,
        RadiantQuestInstance? quest,
        string fallbackSettlementName)
    {
        ArgumentNullException.ThrowIfNull(generated);
        var tokens = BuildTalkTimeTokens(quest, fallbackSettlementName);
        var def = generated.Definition;
        return def with
        {
            Nodes = def.Nodes.Select(n => n with
            {
                Speaker = ResolveTalkTimeText(n.Speaker, tokens),
                Text = ResolveTalkTimeText(n.Text, tokens),
                OnEnterEffects = TransformTalkTimeEffects(n.OnEnterEffects, tokens),
                Choices = n.Choices?.Select(c => c with
                {
                    Text = ResolveTalkTimeText(c.Text, tokens),
                    DisabledReason = c.DisabledReason is null ? null : ResolveTalkTimeText(c.DisabledReason, tokens),
                    Condition = c.Condition is null ? null : TransformTalkTimeCondition(c.Condition, tokens),
                    Effects = TransformTalkTimeEffects(c.Effects, tokens),
                    SkillCheck = c.SkillCheck is null ? null : c.SkillCheck with
                    {
                        SuccessEffects = TransformTalkTimeEffects(c.SkillCheck.SuccessEffects, tokens),
                        FailureEffects = TransformTalkTimeEffects(c.SkillCheck.FailureEffects, tokens),
                    },
                }).ToArray(),
            }).ToArray(),
            EntryConditions = def.EntryConditions is null ? null : TransformTalkTimeCondition(def.EntryConditions, tokens),
            OnEnterEffects = TransformTalkTimeEffects(def.OnEnterEffects, tokens),
            OnExitEffects = TransformTalkTimeEffects(def.OnExitEffects, tokens),
        };
    }

    private static Dictionary<string, string> BuildTalkTimeTokens(RadiantQuestInstance? quest, string fallbackSettlementName)
    {
        var settlement = string.IsNullOrWhiteSpace(fallbackSettlementName) ? "the frontier" : fallbackSettlementName;
        var regionName = quest?.Targets.FirstOrDefault(t => t.TargetKind == QuestTargetKind.Region)?.DisplayName ?? "the frontier";
        var siteTarget = quest?.Targets.FirstOrDefault(t => t.TargetKind is QuestTargetKind.Site or QuestTargetKind.Poi);
        var siteName = siteTarget?.DisplayName ?? regionName;
        var tokens = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["quest.templateId"] = quest?.TemplateId ?? string.Empty,
            ["quest.title"] = quest?.Title ?? "No work available right now",
            ["quest.summary"] = quest?.Summary ?? "There are no contracts available at the moment.",
            ["quest.offer"] = quest?.OfferText ?? "The frontier is quiet for now. Check back later.",
            ["quest.completion"] = quest?.CompletionText ?? "Thank you for your help.",
            ["quest.target"] = quest?.Targets.FirstOrDefault()?.DisplayName ?? settlement,
            ["site.name"] = siteName,
            ["site.id"] = siteTarget?.TargetId ?? string.Empty,
            ["target.name"] = quest?.Targets.FirstOrDefault(t => t.TargetKind is QuestTargetKind.Merchant or QuestTargetKind.NpcTemplate or QuestTargetKind.Item)?.DisplayName ??
                             siteTarget?.DisplayName ??
                             regionName,
            ["target.id"] = quest?.Targets.FirstOrDefault(t => t.TargetKind is QuestTargetKind.Merchant or QuestTargetKind.NpcTemplate or QuestTargetKind.Item)?.TargetId ??
                            siteTarget?.TargetId ?? string.Empty,
            ["region.name"] = regionName,
            ["merchant.name"] = quest?.Targets.FirstOrDefault(t => t.TargetKind == QuestTargetKind.Merchant)?.DisplayName ?? "local merchants",
        };
        return tokens;
    }

    private static string ResolveTalkTimeText(string text, Dictionary<string, string> tokens)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{', StringComparison.Ordinal))
        {
            return text;
        }

        return TokenRegex.Replace(text, match =>
        {
            var token = match.Groups[1].Value;
            return tokens.TryGetValue(token, out var value) ? value : match.Value;
        });
    }

    private static ConditionExpression TransformTalkTimeCondition(ConditionExpression condition, Dictionary<string, string> tokens)
        => condition with
        {
            Key = condition.Key is null ? null : ResolveTalkTimeText(condition.Key, tokens),
            TargetId = condition.TargetId is null ? null : ResolveTalkTimeText(condition.TargetId, tokens),
            SecondaryId = condition.SecondaryId is null ? null : ResolveTalkTimeText(condition.SecondaryId, tokens),
            StringValue = condition.StringValue is null ? null : ResolveTalkTimeText(condition.StringValue, tokens),
            Children = condition.Children?.Select(c => TransformTalkTimeCondition(c, tokens)).ToArray(),
            Child = condition.Child is null ? null : TransformTalkTimeCondition(condition.Child, tokens),
        };

    private static IReadOnlyList<EffectAction>? TransformTalkTimeEffects(
        IReadOnlyList<EffectAction>? effects,
        Dictionary<string, string> tokens)
        => effects?.Select(e => e with
        {
            Key = e.Key is null ? null : ResolveTalkTimeText(e.Key, tokens),
            TargetId = e.TargetId is null ? null : ResolveTalkTimeText(e.TargetId, tokens),
            SecondaryId = e.SecondaryId is null ? null : ResolveTalkTimeText(e.SecondaryId, tokens),
            StringValue = e.StringValue is null ? null : ResolveTalkTimeText(e.StringValue, tokens),
            Condition = e.Condition is null ? null : TransformTalkTimeCondition(e.Condition, tokens),
            ThenEffects = TransformTalkTimeEffects(e.ThenEffects, tokens),
            ElseEffects = TransformTalkTimeEffects(e.ElseEffects, tokens),
        }).ToArray();

    private static (bool Progressed, int? OverrideCount, string? ConsumedItemId) EvaluateObjectiveProgress(
        RadiantQuestInstance instance,
        RadiantQuestObjectiveState objective,
        BoundQuestTarget target,
        RadiantQuestEvent ev,
        GameContent content,
        IReadOnlyDictionary<string, int>? itemCounts)
    {
        if (ev.Kind == RadiantQuestEventKind.ExplicitProgress &&
            string.Equals(ev.ObjectiveId, objective.ObjectiveId, StringComparison.OrdinalIgnoreCase))
        {
            return (true, null, null);
        }

        switch (objective.ObjectiveType)
        {
            case QuestTemplateObjectiveType.Kill:
                return (ev.Kind == RadiantQuestEventKind.MonsterKilled && TargetMatches(target, ev.TargetId), null, null);

            case QuestTemplateObjectiveType.Clear:
                return (ev.Kind == RadiantQuestEventKind.SiteCleared && TargetMatches(target, ev.TargetId), null, null);

            case QuestTemplateObjectiveType.Visit:
                return (ev.Kind == RadiantQuestEventKind.SiteVisited && TargetMatches(target, ev.TargetId), null, null);

            case QuestTemplateObjectiveType.Investigate:
                return ((ev.Kind == RadiantQuestEventKind.Investigated || ev.Kind == RadiantQuestEventKind.SiteVisited) &&
                        TargetMatches(target, ev.TargetId), null, null);

            case QuestTemplateObjectiveType.Collect:
                {
                    if (ev.Kind != RadiantQuestEventKind.InventorySynced || itemCounts is null)
                    {
                        return (false, null, null);
                    }

                    var total = target.EntityIds.Sum(id => itemCounts.GetValueOrDefault(id));
                    var targetCount = Math.Min(objective.RequiredCount, total);
                    return targetCount > objective.CurrentCount ? (true, targetCount, null) : (false, null, null);
                }

            case QuestTemplateObjectiveType.Deliver:
                {
                    if (ev.Kind != RadiantQuestEventKind.NpcInteracted || !TargetMatches(target, ev.TargetId))
                    {
                        return (false, null, null);
                    }

                    var itemTarget = instance.Targets.FirstOrDefault(t => t.TargetKind == QuestTargetKind.Item);
                    var cargoId = objective.DeliveryItemId ?? itemTarget?.TargetId;
                    if (string.IsNullOrWhiteSpace(cargoId))
                    {
                        return (false, null, null);
                    }

                    var requiredQuantity = Math.Max(1, objective.DeliveryQuantity);
                    var available = itemCounts?.GetValueOrDefault(cargoId) ?? 0;
                    return available < requiredQuantity ? (false, null, null) : (true, null, cargoId);
                }

            case QuestTemplateObjectiveType.Talk:
                return (ev.Kind == RadiantQuestEventKind.NpcInteracted && TargetMatches(target, ev.TargetId), null, null);

            case QuestTemplateObjectiveType.Craft:
                {
                    var matchesRecipe = !string.IsNullOrWhiteSpace(objective.CraftingRecipeId) &&
                                        string.Equals(objective.CraftingRecipeId, ev.TargetId, StringComparison.OrdinalIgnoreCase);
                    var matchesTarget = TargetMatches(target, ev.TargetId) &&
                                        (string.IsNullOrWhiteSpace(ev.SecondaryId) ||
                                         string.Equals(ev.SecondaryId, objective.CraftingRecipeId, StringComparison.OrdinalIgnoreCase));
                    return (ev.Kind == RadiantQuestEventKind.CraftCompleted && (matchesRecipe || matchesTarget), null, null);
                }

            case QuestTemplateObjectiveType.Escort:
                return (ev.Kind == RadiantQuestEventKind.EscortProgress && (ev.TargetId is null || TargetMatches(target, ev.TargetId)), null, null);

            case QuestTemplateObjectiveType.Defend:
                return (ev.Kind == RadiantQuestEventKind.DefendProgress && (ev.TargetId is null || TargetMatches(target, ev.TargetId)), null, null);

            case QuestTemplateObjectiveType.Survive:
                return (ev.Kind == RadiantQuestEventKind.SurviveProgress && (ev.TargetId is null || TargetMatches(target, ev.TargetId)), null, null);

            default:
                return (false, null, null);
        }
    }

    private static bool TargetMatches(BoundQuestTarget target, string? targetId)
    {
        if (string.IsNullOrWhiteSpace(targetId))
        {
            return false;
        }

        if (string.Equals(target.TargetId, targetId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(target.SceneId, targetId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals($"scene-{target.TargetId}", targetId, StringComparison.OrdinalIgnoreCase) ||
            target.EntityIds.Contains(targetId, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        if (targetId.StartsWith("scene-", StringComparison.OrdinalIgnoreCase))
        {
            var siteId = targetId["scene-".Length..];
            if (string.Equals(target.TargetId, siteId, StringComparison.OrdinalIgnoreCase) ||
                target.EntityIds.Contains(siteId, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static BoundQuestTarget? ResolveTarget(
        QuestTargetSelector selector,
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        string questId,
        ref RngState rng,
        List<string> issues,
        NameGenerationContext naming)
    {
        _ = template;
        switch (selector.TargetKind)
        {
            case QuestTargetKind.Site:
            case QuestTargetKind.Poi:
                return ResolveSiteTarget(selector, template, content, world, questId, ref rng, naming);

            case QuestTargetKind.Monster:
            case QuestTargetKind.MonsterType:
                return ResolveMonsterTarget(selector, template, content, world, ref rng, issues);

            case QuestTargetKind.Item:
                return ResolveItemTarget(selector, content, ref rng);

            case QuestTargetKind.Merchant:
                return ResolveMerchantTarget(selector, template, content, world, ref rng);

            case QuestTargetKind.NpcTemplate:
                return ResolveNpcTemplateTarget(selector, template, content, world, ref rng);

            case QuestTargetKind.Npc:
                return ResolveNpcTarget(selector, content, world);

            case QuestTargetKind.Faction:
                return ResolveFactionTarget(selector, content, world);

            case QuestTargetKind.Region:
                return ResolveRegionTarget(selector, content, world);

            default:
                return null;
        }
    }

    private static double GetLocalTargetRadiusTiles(QuestTemplateDefinition template, RadiantQuestWorldView world)
    {
        var tileMiles = Math.Max(1.0, world.Map.TileMiles);
        var localMiles = 24.0; // one normal-pace travel day
        if (template.TimeLimitHours is { } hours && hours > 0)
        {
            // One-way normal pace (3 mph) must fit in at most half the time limit.
            localMiles = Math.Min(localMiles, hours * 3.0 * 0.5);
        }

        return Math.Max(2.0, localMiles / tileMiles);
    }

    private static double GetSiteDistanceTiles(OverlandSite a, OverlandSite b)
        => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static BoundQuestTarget? ResolveSiteTarget(
        QuestTargetSelector selector,
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        string questId,
        ref RngState rng,
        NameGenerationContext naming)
    {
        _ = content;
        var giverSite = !string.IsNullOrWhiteSpace(world.GiverSiteId) && world.Map.Sites.TryGetValue(world.GiverSiteId, out var foundGiver)
            ? foundGiver
            : world.Map.Sites.TryGetValue(world.Map.StartingSiteId, out var start) ? start : null;
        var giverDanger = Math.Clamp(giverSite?.DangerTier ?? 1, 1, 4);
        var kinds = selector.SiteKinds;
        var localRadiusTiles = GetLocalTargetRadiusTiles(template, world);
        var candidates = world.Map.Sites.Values
            .Where(site => !string.Equals(site.SiteId, world.GiverSiteId, StringComparison.OrdinalIgnoreCase))
            .Where(site =>
            {
                if (kinds is { Count: > 0 })
                {
                    return kinds.Contains(site.SiteKind);
                }

                return !site.IsSettlement;
            })
            .Where(site => giverSite is null || GetSiteDistanceTiles(site, giverSite) <= localRadiusTiles)
            .OrderBy(site => giverSite is null ? 0 : GetSiteDistanceTiles(site, giverSite))
            .ThenBy(site => Math.Abs(site.DangerTier - giverDanger))
            .ThenBy(site => world.VisitedSiteIds?.Contains(site.SiteId) == true ? 1 : 0)
            .ThenBy(site => world.DiscoveredSiteIds?.Contains(site.SiteId) == true ? 1 : 0)
            .ThenBy(site => site.SiteId, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count > 0)
        {
            var poolSize = Math.Min(5, candidates.Count);
            var (pick, next) = rng.NextInt(0, poolSize - 1);
            rng = next;
            var site = candidates[pick];
            var sceneId = site.IsSettlement ? $"scene-{site.SiteId}" : site.SiteId;
            return new BoundQuestTarget(
                SlotId: selector.SlotId,
                TargetKind: selector.TargetKind,
                Resolution: RadiantTargetResolution.Bound,
                TargetId: site.SiteId,
                DisplayName: site.Name,
                EntityIds: new[] { site.SiteId, sceneId },
                SceneId: sceneId,
                RegionId: selector.RegionIds?.FirstOrDefault(),
                ThemeId: site.ThemeId,
                BiomeId: site.BiomeId,
                DangerTier: Math.Clamp(site.DangerTier, 1, 4));
        }

        if (selector.CanGenerateIfMissing)
        {
            var kind = kinds is { Count: > 0 } ? kinds[0] : ProceduralSiteKind.Ruin;
            var targetId = $"quest-site-{questId}-{selector.SlotId}";
            var displayName = naming.Generate(new NameGenerationRequest(
                EntityKey: $"quest/{questId}/site/{selector.SlotId}/name",
                Category: kind == ProceduralSiteKind.Landmark ? NameTableCategory.Place : NameTableCategory.Dungeon,
                FallbackName: $"Uncharted {kind}",
                RegionKey: giverSite is null ? null : NameGenerationContext.ResolveRegionKey(giverSite.X, giverSite.Y),
                DominantCultureId: naming.ResolveDominantCulture(giverSite?.X ?? 0, giverSite?.Y ?? 0)));
            return new BoundQuestTarget(
                SlotId: selector.SlotId,
                TargetKind: selector.TargetKind,
                Resolution: RadiantTargetResolution.GeneratedOnDemand,
                TargetId: targetId,
                DisplayName: displayName,
                EntityIds: new[] { targetId },
                RegionId: selector.RegionIds?.FirstOrDefault(),
                NeedsGeneration: true,
                RequestedSiteKind: kind,
                ThemeId: giverSite?.ThemeId ?? world.ThemeId,
                BiomeId: giverSite?.BiomeId ?? world.Map.Tiles.FirstOrDefault(t => !t.IsWater)?.BiomeId,
                DangerTier: giverDanger,
                FallbackSceneId: selector.FallbackSceneId);
        }

        if (!string.IsNullOrWhiteSpace(selector.FallbackSceneId) &&
            content.Scenes.TryGetValue(selector.FallbackSceneId, out var fallbackScene))
        {
            return new BoundQuestTarget(
                SlotId: selector.SlotId,
                TargetKind: selector.TargetKind,
                Resolution: RadiantTargetResolution.FallbackScene,
                TargetId: fallbackScene.Id,
                DisplayName: fallbackScene.Name,
                EntityIds: new[] { fallbackScene.Id },
                SceneId: fallbackScene.Id,
                DangerTier: giverDanger,
                FallbackSceneId: fallbackScene.Id);
        }

        return null;
    }

    private static BoundQuestTarget? ResolveMonsterTarget(
        QuestTargetSelector selector,
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        ref RngState rng,
        List<string> issues)
    {
        var baseIds = selector.MonsterIds is { Count: > 0 }
            ? selector.MonsterIds.Where(id => content.Monsters.ContainsKey(id)).ToList()
            : content.Monsters.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        var types = selector.MonsterTypes?
            .Select(t => Enum.TryParse<CreatureType>(t, ignoreCase: true, out var parsed) ? (CreatureType?)parsed : null)
            .Where(t => t.HasValue)
            .Select(t => t!.Value)
            .ToHashSet();
        var candidates = baseIds
            .Where(id =>
            {
                var monster = content.Monsters[id];
                if (types is { Count: > 0 } && !types.Contains(monster.Type))
                {
                    return false;
                }

                if (!EncounterRules.TryParseChallengeRating(monster.ChallengeRating, out var cr))
                {
                    return false;
                }

                if (selector.MinCr.HasValue && cr < selector.MinCr.Value)
                {
                    return false;
                }

                if (selector.MaxCr.HasValue && cr > selector.MaxCr.Value)
                {
                    return false;
                }

                return true;
            })
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            candidates = baseIds.OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        if (candidates.Count == 0)
        {
            issues.Add($"Selector '{selector.SlotId}' references no valid monsters.");
            return null;
        }

        var (pick, next) = rng.NextInt(0, candidates.Count - 1);
        rng = next;
        var monsterId = candidates[pick];
        var chosen = content.Monsters[monsterId];
        var giverSite = !string.IsNullOrWhiteSpace(world.GiverSiteId) && world.Map.Sites.TryGetValue(world.GiverSiteId, out var giverFound)
            ? giverFound
            : null;
        var localRadius = Math.Max(2.0, GetLocalTargetRadiusTiles(template, world) * 2.0);
        var huntSite = world.Map.Sites.Values
            .Where(site => !site.IsSettlement && !string.Equals(site.SiteId, world.GiverSiteId, StringComparison.OrdinalIgnoreCase))
            .Where(site => giverSite is null || GetSiteDistanceTiles(site, giverSite) <= localRadius)
            .OrderBy(site => giverSite is null ? 0 : GetSiteDistanceTiles(site, giverSite))
            .ThenBy(site => site.SiteId, StringComparer.Ordinal)
            .FirstOrDefault();
        return new BoundQuestTarget(
            SlotId: selector.SlotId,
            TargetKind: selector.TargetKind,
            Resolution: RadiantTargetResolution.Bound,
            TargetId: chosen.Id,
            DisplayName: chosen.Name,
            EntityIds: new[] { chosen.Id },
            SceneId: huntSite?.SiteId,
            RegionId: selector.RegionIds?.FirstOrDefault());
    }

    private static BoundQuestTarget? ResolveItemTarget(
        QuestTargetSelector selector,
        GameContent content,
        ref RngState rng)
    {
        var candidates = (selector.ItemIds ?? Array.Empty<string>())
            .Where(id => content.Items.ContainsKey(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count == 0)
        {
            return null;
        }

        var (pick, next) = rng.NextInt(0, candidates.Count - 1);
        rng = next;
        var itemId = candidates[pick];
        var item = content.Items[itemId];
        return new BoundQuestTarget(
            SlotId: selector.SlotId,
            TargetKind: selector.TargetKind,
            Resolution: RadiantTargetResolution.Bound,
            TargetId: item.Id,
            DisplayName: item.Name,
            EntityIds: new[] { item.Id });
    }

    private static BoundQuestTarget? ResolveMerchantTarget(
        QuestTargetSelector selector,
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        ref RngState rng)
    {
        var entries = (world.Populaces ?? Array.Empty<SettlementPopulace>())
            .SelectMany(populace => populace.Merchants.Select(merchant => (Populace: populace, Merchant: merchant)))
            .Where(entry =>
                !string.Equals(entry.Merchant.NpcId, world.GiverNpcId, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(entry.Merchant.MerchantId, world.GiverNpcId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var allowed = selector.MerchantIds ?? Array.Empty<string>();
        var matches = entries
            .Where(entry => allowed.Count == 0 ||
                            allowed.Contains(entry.Merchant.ArchetypeId, StringComparer.OrdinalIgnoreCase) ||
                            allowed.Contains(entry.Merchant.MerchantId, StringComparer.OrdinalIgnoreCase) ||
                            allowed.Contains(entry.Merchant.Definition.MerchantType.ToString(), StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (matches.Count == 0)
        {
            // Requested archetype/building does not exist locally: skip the template instead of falling back to the giver or an unrelated merchant.
            return null;
        }

        var nearby = FilterNearbyTargets(matches, entry => entry.Populace.SiteId, world, GetLocalTargetRadiusTiles(template, world));
        if (!string.IsNullOrWhiteSpace(world.GiverSiteId))
        {
            var otherSites = nearby
                .Where(entry => !string.Equals(entry.Populace.SiteId, world.GiverSiteId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (otherSites.Count > 0)
            {
                nearby = otherSites;
            }
        }

        if (nearby.Count == 0)
        {
            return null;
        }

        var (pick, next) = rng.NextInt(0, nearby.Count - 1);
        rng = next;
        var merchant = nearby[pick].Merchant;
        return new BoundQuestTarget(
            SlotId: selector.SlotId,
            TargetKind: selector.TargetKind,
            Resolution: RadiantTargetResolution.Bound,
            TargetId: merchant.MerchantId,
            DisplayName: merchant.Definition.Name,
            EntityIds: new[] { merchant.MerchantId },
            SceneId: merchant.SceneId,
            FactionId: merchant.Definition.FactionId);
    }

    private static List<T> FilterNearbyTargets<T>(
        IReadOnlyList<T> candidates,
        Func<T, string?> siteIdSelector,
        RadiantQuestWorldView world,
        double maxDistanceTiles)
    {
        if (candidates.Count == 0)
        {
            return new List<T>();
        }

        if (string.IsNullOrWhiteSpace(world.GiverSiteId) ||
            !world.Map.Sites.TryGetValue(world.GiverSiteId, out var giverSite))
        {
            return candidates
                .OrderBy(candidate => candidate is null ? string.Empty : candidate.ToString(), StringComparer.Ordinal)
                .Take(Math.Min(3, candidates.Count))
                .ToList();
        }

        var giverScene = world.GiverSceneId;
        var scored = candidates
            .Select(candidate =>
            {
                var siteId = siteIdSelector(candidate);
                double distance = double.MaxValue;
                if (!string.IsNullOrWhiteSpace(siteId) && world.Map.Sites.TryGetValue(siteId, out var site))
                {
                    var dx = site.X - giverSite.X;
                    var dy = site.Y - giverSite.Y;
                    distance = Math.Sqrt((dx * dx) + (dy * dy));
                }
                else if (candidate?.ToString() is { } label && !string.IsNullOrWhiteSpace(giverScene) &&
                         label.Contains(giverScene, StringComparison.OrdinalIgnoreCase))
                {
                    distance = 0;
                }

                return (Candidate: candidate, Distance: distance);
            })
            .Where(scored => scored.Distance <= maxDistanceTiles)
            .OrderBy(scored => scored.Distance)
            .ThenBy(scored => scored.Candidate?.ToString() ?? string.Empty, StringComparer.Ordinal)
            .ToList();
        if (scored.Count == 0)
        {
            return new List<T>();
        }

        // Randomize only among the closest few valid targets so deterministic generation stays local
        // without always picking the exact same vendor (#133 proximity guarantee).
        var nearestDistance = scored[0].Distance;
        var poolLimit = Math.Min(3, scored.Count(scored => scored.Distance <= nearestDistance + 4));
        return scored.Take(Math.Max(1, poolLimit)).Select(scored => scored.Candidate).ToList();
    }

    private static BoundQuestTarget? ResolveNpcTemplateTarget(
        QuestTargetSelector selector,
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        ref RngState rng)
    {
        _ = content;
        var npcs = (world.Populaces ?? Array.Empty<SettlementPopulace>())
            .SelectMany(populace => populace.Npcs
                .Where(npc => !string.Equals(npc.NpcId, world.GiverNpcId, StringComparison.OrdinalIgnoreCase))
                .Select(npc => (Populace: populace, Npc: npc)))
            .ToList();
        var allowed = selector.NpcTemplateIds ?? Array.Empty<string>();
        var matches = npcs
            .Where(entry => allowed.Count == 0 || allowed.Contains(entry.Npc.TemplateId, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (matches.Count == 0)
        {
            matches = npcs;
        }

        var nearby = FilterNearbyTargets(matches, entry => entry.Populace.SiteId, world, GetLocalTargetRadiusTiles(template, world));
        if (nearby.Count == 0)
        {
            return null;
        }

        var (pick, next) = rng.NextInt(0, nearby.Count - 1);
        rng = next;
        var npc = nearby[pick].Npc;
        return new BoundQuestTarget(
            SlotId: selector.SlotId,
            TargetKind: selector.TargetKind,
            Resolution: RadiantTargetResolution.Bound,
            TargetId: npc.NpcId,
            DisplayName: npc.Name,
            EntityIds: new[] { npc.NpcId },
            SceneId: npc.SceneId,
            FactionId: npc.FactionId);
    }

    private static BoundQuestTarget? ResolveNpcTarget(
        QuestTargetSelector selector,
        GameContent content,
        RadiantQuestWorldView world)
    {
        var npcId = selector.NpcIds?.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(npcId))
        {
            return null;
        }

        var generated = (world.Populaces ?? Array.Empty<SettlementPopulace>())
            .SelectMany(p => p.Npcs)
            .FirstOrDefault(n => string.Equals(n.NpcId, npcId, StringComparison.OrdinalIgnoreCase));
        if (generated is not null)
        {
            return new BoundQuestTarget(
                selector.SlotId,
                selector.TargetKind,
                RadiantTargetResolution.Bound,
                generated.NpcId,
                generated.Name,
                new[] { generated.NpcId },
                SceneId: generated.SceneId,
                FactionId: generated.FactionId);
        }

        var staticNpc = content.WorldStates.Values
            .SelectMany(ws => ws.Npcs ?? Array.Empty<WorldNpcDefinition>())
            .FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.OrdinalIgnoreCase));
        if (staticNpc is not null)
        {
            return new BoundQuestTarget(
                selector.SlotId,
                selector.TargetKind,
                RadiantTargetResolution.Bound,
                staticNpc.Id,
                staticNpc.Name,
                new[] { staticNpc.Id },
                SceneId: staticNpc.SceneId,
                FactionId: staticNpc.FactionId);
        }

        return new BoundQuestTarget(
            selector.SlotId,
            selector.TargetKind,
            RadiantTargetResolution.Bound,
            npcId,
            npcId,
            new[] { npcId });
    }

    private static BoundQuestTarget? ResolveFactionTarget(
        QuestTargetSelector selector,
        GameContent content,
        RadiantQuestWorldView world)
    {
        var generated = world.Civics.Factions.ToList();
        if (generated.Count == 0)
        {
            return null;
        }

        var allowed = selector.FactionIds ?? Array.Empty<string>();
        var matches = generated
            .Where(f => allowed.Count == 0 ||
                        allowed.Contains(f.Id, StringComparer.OrdinalIgnoreCase) ||
                        allowed.Contains(f.ArchetypeId, StringComparer.OrdinalIgnoreCase) ||
                        allowed.Any(id =>
                            string.Equals(f.Id, $"civic-faction-{id}", StringComparison.OrdinalIgnoreCase) ||
                            (content.Factions.TryGetValue(id, out var staticFaction) &&
                             string.Equals(staticFaction.Category.ToString(), f.Definition.Category.ToString(), StringComparison.OrdinalIgnoreCase) &&
                             staticFaction.Tags is not null && f.Definition.Tags is not null &&
                             staticFaction.Tags.Any(t => f.Definition.Tags.Contains(t, StringComparer.OrdinalIgnoreCase)))))
            .OrderBy(f => f.Id, StringComparer.Ordinal)
            .ToList();
        var chosen = matches.FirstOrDefault();
        if (chosen is null && !string.IsNullOrWhiteSpace(world.GiverFactionId))
        {
            chosen = generated.FirstOrDefault(f => string.Equals(f.Id, world.GiverFactionId, StringComparison.OrdinalIgnoreCase));
        }

        chosen ??= generated[0];
        return new BoundQuestTarget(
            SlotId: selector.SlotId,
            TargetKind: selector.TargetKind,
            Resolution: RadiantTargetResolution.Bound,
            TargetId: chosen.Id,
            DisplayName: chosen.Name,
            EntityIds: new[] { chosen.Id },
            FactionId: chosen.Id);
    }

    private static BoundQuestTarget? ResolveRegionTarget(
        QuestTargetSelector selector,
        GameContent content,
        RadiantQuestWorldView world)
    {
        var regionId = selector.RegionIds?.FirstOrDefault() ?? world.ThemeId;
        var regionName = content.WorldStates.Values
            .SelectMany(ws => ws.Regions ?? Array.Empty<WorldRegionDefinition>())
            .FirstOrDefault(r => string.Equals(r.Id, regionId, StringComparison.OrdinalIgnoreCase))?.Name;
        if (string.IsNullOrWhiteSpace(regionName) &&
            content.WorldgenThemes.TryGetValue(world.ThemeId, out var theme))
        {
            regionName = theme.Name;
        }

        regionName ??= regionId;
        return new BoundQuestTarget(
            SlotId: selector.SlotId,
            TargetKind: selector.TargetKind,
            Resolution: RadiantTargetResolution.Bound,
            TargetId: regionId,
            DisplayName: regionName,
            EntityIds: new[] { regionId },
            RegionId: regionId);
    }

    private static RadiantQuestRewardBundle BuildRewardBundle(
        QuestTemplateDefinition template,
        GameContent content,
        RadiantQuestWorldView world,
        string questId,
        ulong worldSeed,
        int dangerTier,
        List<string> issues)
    {
        _ = issues;
        var rng = SeedDerivation.DeriveRng(worldSeed, $"world/quest/{questId}/rewards");
        var xp = RollRange(template.Rewards.XpMin, template.Rewards.XpMax, ref rng);
        var currency = RollRange(template.Rewards.CurrencyCpMin, template.Rewards.CurrencyCpMax, ref rng);
        var items = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var itemId in template.Rewards.GuaranteedItemIds ?? Array.Empty<string>())
        {
            if (content.Items.ContainsKey(itemId))
            {
                items[itemId] = items.GetValueOrDefault(itemId) + 1;
            }
        }

        var lootRolls = new List<RolledLoot>();
        foreach (var lootTableId in template.Rewards.LootTableIds ?? Array.Empty<string>())
        {
            if (!content.LootTables.ContainsKey(lootTableId))
            {
                continue;
            }

            var context = new LootRollContext(
                Level: Math.Clamp(world.PartyLevel, 1, 20),
                DangerTier: Math.Clamp(dangerTier, 1, 4),
                ConditionEvaluator: world.ConditionEvaluator);
            var rolled = LootRules.RollDeterministic(
                content,
                lootTableId,
                context,
                worldSeed,
                $"world/quest/{questId}/reward/{lootTableId}");
            lootRolls.Add(rolled);
            currency += rolled.TotalCopperEquivalent;
            foreach (var item in rolled.Items)
            {
                items[item.ItemId] = items.GetValueOrDefault(item.ItemId) + item.Quantity;
            }
        }

        var reputation = new List<RadiantFactionReputationGrant>();
        var fallbackFaction = !string.IsNullOrWhiteSpace(world.GiverFactionId)
            ? world.GiverFactionId
            : world.Civics.Factions.OrderBy(f => f.Id, StringComparer.Ordinal).FirstOrDefault()?.Id;
        foreach (var delta in template.Rewards.FactionReputationChanges ?? Array.Empty<QuestTemplateFactionReputationDelta>())
        {
            var mapped = MapFactionId(delta.FactionId, world.Civics, fallbackFaction);
            if (!string.IsNullOrWhiteSpace(mapped) && delta.Delta != 0)
            {
                reputation.Add(new RadiantFactionReputationGrant(mapped!, delta.FactionId, delta.Delta));
            }
        }

        return new RadiantQuestRewardBundle(
            Xp: Math.Max(0, xp),
            CurrencyCp: Math.Max(0, currency),
            Items: items.Select(kvp => new RadiantItemGrant(kvp.Key, kvp.Value)).OrderBy(i => i.ItemId, StringComparer.Ordinal).ToArray(),
            Reputation: reputation,
            LootRolls: lootRolls,
            UnlockedTemplateIds: (template.Rewards.UnlockQuestTemplateIds ?? Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            FollowUpTemplateIds: (template.FollowUpTemplateIds ?? Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            Effects: template.Rewards.Effects?.ToArray() ?? Array.Empty<EffectAction>());
    }

    private static string PluralizeLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return label;
        }

        var trimmed = label.TrimEnd();
        if (trimmed.EndsWith("fe", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed[..^2] + "ves";
        }

        if (trimmed.EndsWith('f'))
        {
            return trimmed[..^1] + "ves";
        }

        if (trimmed.EndsWith('y') && trimmed.Length > 1 && !"aeiouAEIOU".Contains(trimmed[^2]))
        {
            return trimmed[..^1] + "ies";
        }

        if (trimmed.EndsWith('s') || trimmed.EndsWith('x') || trimmed.EndsWith('z') ||
            trimmed.EndsWith("ch", StringComparison.OrdinalIgnoreCase) || trimmed.EndsWith("sh", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed + "es";
        }

        return trimmed + "s";
    }

    private static string? MapFactionId(string sourceFactionId, WorldCivics civics, string? fallbackFactionId)
    {
        var direct = civics.Factions.FirstOrDefault(f =>
            string.Equals(f.Id, sourceFactionId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(f.Id, $"civic-faction-{sourceFactionId}", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(f.ArchetypeId, sourceFactionId, StringComparison.OrdinalIgnoreCase));
        if (direct is not null)
        {
            return direct.Id;
        }

        return fallbackFactionId;
    }

    private static string ResolveText(
        string? template,
        IReadOnlyDictionary<string, string> slotLabels,
        int count,
        IReadOnlyDictionary<string, BoundQuestTarget> targets)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return string.Empty;
        }

        return TokenRegex.Replace(template, match =>
        {
            var token = match.Groups[1].Value;
            if (slotLabels.TryGetValue(token, out var label))
            {
                var countable = targets.TryGetValue(token, out var matchedTarget) &&
                                matchedTarget.TargetKind is QuestTargetKind.Monster or QuestTargetKind.MonsterType or QuestTargetKind.Item;
                return count > 1 && countable ? PluralizeLabel(label) : label;
            }

            if (string.Equals(token, "count", StringComparison.OrdinalIgnoreCase))
            {
                return count.ToString(CultureInfo.InvariantCulture);
            }

            return token.ToLowerInvariant() switch
            {
                "target.name" => PrimaryTarget(targets, QuestTargetKind.Merchant, QuestTargetKind.NpcTemplate, QuestTargetKind.Item)?.DisplayName ?? PrimaryTarget(targets, QuestTargetKind.Site, QuestTargetKind.Poi)?.DisplayName ?? PrimaryTarget(targets, QuestTargetKind.Region)?.DisplayName ?? "the target",
                "target.id" => PrimaryTarget(targets, QuestTargetKind.Merchant, QuestTargetKind.NpcTemplate, QuestTargetKind.Item)?.TargetId ?? PrimaryTarget(targets, QuestTargetKind.Site, QuestTargetKind.Poi)?.TargetId ?? string.Empty,
                "site.name" => PrimaryTarget(targets, QuestTargetKind.Site, QuestTargetKind.Poi)?.DisplayName ?? PrimaryTarget(targets, QuestTargetKind.Region)?.DisplayName ?? "the frontier",
                "site.id" => PrimaryTarget(targets, QuestTargetKind.Site, QuestTargetKind.Poi)?.TargetId ?? string.Empty,
                "region.name" => PrimaryTarget(targets, QuestTargetKind.Region)?.DisplayName ?? PrimaryTarget(targets, QuestTargetKind.Site, QuestTargetKind.Poi)?.DisplayName ?? "the frontier",
                "faction.name" => PrimaryTarget(targets, QuestTargetKind.Faction)?.DisplayName ?? "the local factions",
                "faction.id" => PrimaryTarget(targets, QuestTargetKind.Faction)?.FactionId ?? string.Empty,
                "merchant.name" => PrimaryTarget(targets, QuestTargetKind.Merchant)?.DisplayName ?? "local merchants",
                _ => match.Value,
            };
        });
    }

    private static BoundQuestTarget? PrimaryTarget(
        IReadOnlyDictionary<string, BoundQuestTarget> targets,
        params QuestTargetKind[] kinds)
        => targets.Values.FirstOrDefault(t => kinds.Contains(t.TargetKind));

    private static BoundQuestTarget? FirstTarget(IReadOnlyDictionary<string, BoundQuestTarget> targets)
        => targets.Values.FirstOrDefault();

    private static int RollRange(int min, int max, ref RngState rng)
    {
        if (max <= min)
        {
            return min;
        }

        var (value, next) = rng.NextInt(min, max);
        rng = next;
        return value;
    }
}

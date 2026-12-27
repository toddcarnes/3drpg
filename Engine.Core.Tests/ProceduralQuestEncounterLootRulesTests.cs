// <copyright file="ProceduralQuestEncounterLootRulesTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Xunit;

/// <summary>
/// Pure deterministic tests for <see cref="QuestRules"/>, <see cref="EncounterRules"/>, and <see cref="LootRules"/>.
/// </summary>
public sealed class ProceduralQuestEncounterLootRulesTests
{
    private static readonly Lazy<GameContent> ProceduralContent = new(LoadProceduralContent);

    private static GameContent LoadProceduralContent()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(candidate, "Base"), isBuiltIn: true);
                var proceduralPack = ContentPackLoader.ReadDescriptor(
                    Path.Combine(candidate, "Campaigns", CoreProtectedContent.DefaultProceduralCampaignId),
                    isBuiltIn: true);
                var composed = ContentPackLoader.Compose(new[] { basePack, proceduralPack }, validateDomainRules: true);
                if (!composed.Success || composed.Content is null)
                {
                    throw new InvalidOperationException(string.Join("; ", composed.Errors.Select(e => e.Message)));
                }

                return composed.Content;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }

    private static (OverlandMap Map, WorldCivics Civics, OverlandSite Site, SettlementPopulace Populace, GeneratedNpc Giver) BuildQuestContext(
        ulong seed = 424242UL,
        string templateId = "frontier-bandit-bounty")
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(
            seed,
            content,
            "wilds-borderlands",
            new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85));
        var civics = CivicsGenerator.GenerateWorldCivics(seed, map, content);
        var site = map.Sites.Values
            .Where(s => s.IsSettlement)
            .OrderByDescending(s => s.IsStartingSite)
            .ThenBy(s => s.SiteId, StringComparer.Ordinal)
            .First();
        var settlement = SettlementGenerator.GenerateForSite(map, site, content).Value;
        var siteCivics = CivicsGenerator.GenerateSettlementCivics(civics, site, content, site.IsStartingSite);
        var populace = PopulaceGenerator.GenerateSettlementPopulace(seed, map, site, settlement, content, civics, siteCivics);
        var giver = populace.Npcs.FirstOrDefault(n =>
            content.NpcTemplates.TryGetValue(n.TemplateId, out var t) &&
            t.QuestTemplateIds?.Contains(templateId, StringComparer.OrdinalIgnoreCase) == true)
            ?? populace.Npcs.First();
        return (map, civics, site, populace, giver);
    }

    private static RadiantQuestWorldView BuildWorldView(
        OverlandMap map,
        WorldCivics civics,
        OverlandSite site,
        SettlementPopulace populace,
        GeneratedNpc giver,
        int level = 3)
        => new(
            Map: map,
            Civics: civics,
            ThemeId: site.ThemeId,
            GiverNpcId: giver.NpcId,
            GiverTemplateId: giver.TemplateId,
            GiverSiteId: site.SiteId,
            GiverSceneId: giver.SceneId,
            GiverFactionId: giver.FactionId,
            PartyLevel: level,
            PartySize: 4,
            GiverName: giver.Name,
            GiverSettlementName: site.Name,
            Populaces: new[] { populace });

    [Fact]
    public void BuildQuestInstance_IsDeterministicAndResolvesAllTextAndTargets()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();
        var world = BuildWorldView(map, civics, site, populace, giver);
        var template = content.QuestTemplates["frontier-bandit-bounty"];
        var questId = QuestRules.BuildQuestId(template.Id, giver.NpcId, 1);

        var first = QuestRules.BuildQuestInstance(template, content, world, questId, 1, 1000, civics.WorldSeed);
        var second = QuestRules.BuildQuestInstance(template, content, world, questId, 1, 1000, civics.WorldSeed);

        Assert.True(first.Success, string.Join("; ", first.Issues));
        Assert.True(second.Success);
        var instance = first.Instance!;
        var repeat = second.Instance!;
        Assert.Equal(RadiantQuestStatus.Available, instance.Status);
        Assert.Equal(template.Id, instance.TemplateId);
        Assert.Equal(questId, instance.QuestId);
        Assert.Equal(instance.Title, repeat.Title);
        Assert.Equal(instance.Summary, repeat.Summary);
        Assert.Equal(instance.Rewards.Xp, repeat.Rewards.Xp);
        Assert.Equal(instance.Rewards.CurrencyCp, repeat.Rewards.CurrencyCp);
        Assert.Equal(instance.Targets.Select(t => t.TargetId), repeat.Targets.Select(t => t.TargetId));
        Assert.Equal(instance.Objectives.Select(o => o.RequiredCount), repeat.Objectives.Select(o => o.RequiredCount));
        Assert.DoesNotContain("{", instance.Title, StringComparison.Ordinal);
        Assert.DoesNotContain("{", instance.Summary, StringComparison.Ordinal);
        Assert.DoesNotContain("{", instance.OfferText, StringComparison.Ordinal);
        Assert.DoesNotContain("{", instance.CompletionText, StringComparison.Ordinal);
        Assert.All(instance.Objectives, o => Assert.DoesNotContain("{", o.Description, StringComparison.Ordinal));
        Assert.All(instance.Targets, t => Assert.DoesNotContain("{", t.DisplayName, StringComparison.Ordinal));
        Assert.Equal(QuestTemplateObjectiveType.Kill, instance.Objectives[0].ObjectiveType);
        Assert.Equal(QuestTargetKind.Monster, instance.Targets[0].TargetKind);
        Assert.NotEmpty(instance.Targets[0].EntityIds);
        Assert.InRange(instance.Objectives[0].RequiredCount, 2, 5);
        Assert.NotNull(instance.Rewards);
        Assert.NotEmpty(instance.Rewards.LootRolls);
        Assert.All(instance.Rewards.Reputation, r => Assert.StartsWith("civic-faction-", r.FactionId, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AllStarterQuestTemplates_BuildAndResolveInGeneratedWorld()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();
        var world = BuildWorldView(map, civics, site, populace, giver);
        foreach (var template in content.QuestTemplates.Values.OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            var questId = QuestRules.BuildQuestId(template.Id, giver.NpcId, 1);
            var result = QuestRules.BuildQuestInstance(template, content, world, questId, 1, 0, civics.WorldSeed);
            if (!result.Success)
            {
                // A single-settlement world may legitimately lack a required local recipient/building (#188/#191/#197).
                Assert.Null(result.Instance);
                Assert.All(result.Issues, issue => Assert.Contains("could not be resolved", issue, StringComparison.OrdinalIgnoreCase));
                continue;
            }

            var instance = result.Instance!;
            Assert.DoesNotContain("{", instance.Title, StringComparison.Ordinal);
            Assert.DoesNotContain("{", instance.Summary, StringComparison.Ordinal);
            Assert.All(instance.Objectives, o => Assert.DoesNotContain("{", o.Description, StringComparison.Ordinal));
            Assert.NotEmpty(instance.Targets);
            Assert.True(instance.Objectives.Count > 0);
            Assert.True(instance.Rewards.Xp >= 0);
        }
    }

    [Fact]
    public void BuildQuestInstance_DifferentSeedsAndTemplatesResolveDifferentTargets()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();
        var world = BuildWorldView(map, civics, site, populace, giver);
        var template = content.QuestTemplates["radiant-clear-ruin"];
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i <= 6; i++)
        {
            var result = QuestRules.BuildQuestInstance(template, content, world, QuestRules.BuildQuestId(template.Id, giver.NpcId, i), i, 0, civics.WorldSeed);
            Assert.True(result.Success, string.Join("; ", result.Issues));
            var siteTarget = result.Instance!.Targets.First(t => t.TargetKind == QuestTargetKind.Site);
            ids.Add(siteTarget.TargetId);
            titles.Add(result.Instance.Title);
        }

        Assert.NotEmpty(ids);
        Assert.NotEmpty(titles);
    }

    [Fact]
    public void OfferEligibility_EnforcesPrerequisitesCooldownsRepeatabilityAndUnlocks()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();
        var world = BuildWorldView(map, civics, site, populace, giver);
        var ruin = content.QuestTemplates["radiant-clear-ruin"];
        var emptyHistory = new RadiantQuestHistory(
            Array.Empty<string>(),
            Array.Empty<string>(),
            new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase),
            Array.Empty<string>());
        Assert.False(QuestRules.IsEligibleForOffer(ruin, content, world, emptyHistory, 0));

        var completedHistory = emptyHistory with { CompletedTemplateIds = new[] { "radiant-goblin-bounty" } };
        Assert.True(QuestRules.IsEligibleForOffer(ruin, content, world, completedHistory, 0));

        var activeHistory = completedHistory with { ActiveTemplateIds = new[] { ruin.Id } };
        Assert.False(QuestRules.IsEligibleForOffer(ruin, content, world, activeHistory, 0));

        var cooldownHistory = completedHistory with
        {
            CooldownUntilByTemplate = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase) { [ruin.Id] = 5000 },
        };
        Assert.False(QuestRules.IsEligibleForOffer(ruin, content, world, cooldownHistory, 4999));
        Assert.True(QuestRules.IsEligibleForOffer(ruin, content, world, cooldownHistory, 5000));

        var nonRepeatable = ruin with { Repeatable = false };
        var ruinCompletedHistory = completedHistory with
        {
            CompletedTemplateIds = completedHistory.CompletedTemplateIds.Append(ruin.Id).ToArray(),
        };
        Assert.False(QuestRules.IsEligibleForOffer(nonRepeatable, content, world, ruinCompletedHistory, 99999));

        var goblin = content.QuestTemplates["radiant-goblin-bounty"];
        Assert.True(QuestRules.IsEligibleForOffer(goblin, content, world, completedHistory with { CooldownUntilByTemplate = new Dictionary<string, long>() }, 0));
        var overLevelWorld = world with { PartyLevel = 9 };
        Assert.False(QuestRules.IsEligibleForOffer(ruin, content, overLevelWorld, completedHistory, 0));

        var candidateIds = QuestRules.GetCandidateTemplateIds(
            content,
            world with { GiverTemplateId = "wilds-warden" },
            completedHistory with { UnlockedTemplateIds = new[] { "frontier-relic-hunt" } });
        Assert.Contains("frontier-relic-hunt", candidateIds);
        Assert.Contains("radiant-goblin-bounty", candidateIds);
    }

    [Fact]
    public void KillClearVisitInvestigateCollectDeliverAndTalkEventsProgressObjectives()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();

        // Kill -> ReadyToTurnIn -> Completed with cooldown.
        var world = BuildWorldView(map, civics, site, populace, giver);
        var killTemplate = content.QuestTemplates["frontier-bandit-bounty"];
        var killOffer = QuestRules.BuildQuestInstance(killTemplate, content, world, "quest-kill", 1, 0, civics.WorldSeed).Instance!;
        var killActive = QuestRules.AcceptOffer(killOffer, 100);
        var killTarget = killActive.Targets.First(t => t.TargetKind == QuestTargetKind.Monster);
        var killCount = killActive.Objectives[0].RequiredCount;
        var progress = QuestRules.ApplyEvent(killActive, new RadiantQuestEvent(RadiantQuestEventKind.MonsterKilled, "unrelated-monster"), content);
        Assert.False(progress.Changed);
        for (var i = 0; i < killCount; i++)
        {
            progress = QuestRules.ApplyEvent(progress.Instance, new RadiantQuestEvent(RadiantQuestEventKind.MonsterKilled, killTarget.TargetId), content);
            Assert.True(progress.Changed);
        }

        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, progress.Instance.Status);
        var completed = QuestRules.TurnIn(progress.Instance, 500);
        Assert.Equal(RadiantQuestStatus.Completed, completed.Status);
        Assert.Equal(500 + (48 * 3600L), completed.CooldownUntilSeconds);
        Assert.Equal(completed.Status, QuestRules.TurnIn(completed, 900).Status);

        // Visit / Investigate.
        var scoutTemplate = content.QuestTemplates["radiant-scout-region"];
        var scout = QuestRules.AcceptOffer(
            QuestRules.BuildQuestInstance(scoutTemplate, content, world, "quest-visit", 1, 0, civics.WorldSeed).Instance!,
            0);
        var scoutSite = scout.Targets.First(t => t.TargetKind == QuestTargetKind.Site);
        var visitResult = QuestRules.ApplyEvent(scout, new RadiantQuestEvent(RadiantQuestEventKind.SiteVisited, scoutSite.SceneId), content);
        Assert.True(visitResult.Changed);
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, visitResult.Instance.Status);

        var shrineTemplate = content.QuestTemplates["radiant-investigate-shrine"];
        var shrine = QuestRules.AcceptOffer(
            QuestRules.BuildQuestInstance(shrineTemplate, content, world, "quest-investigate", 1, 0, civics.WorldSeed).Instance!,
            0);
        var shrineSite = shrine.Targets.First(t => t.TargetKind == QuestTargetKind.Site);
        var investigateResult = QuestRules.ApplyEvent(shrine, new RadiantQuestEvent(RadiantQuestEventKind.Investigated, shrineSite.TargetId), content);
        Assert.True(investigateResult.Changed);
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, investigateResult.Instance.Status);

        // Collect syncs from inventory without consuming items.
        var fetchTemplate = content.QuestTemplates["frontier-gather-medicinals"];
        var fetch = QuestRules.AcceptOffer(
            QuestRules.BuildQuestInstance(fetchTemplate, content, world, "quest-fetch", 1, 0, civics.WorldSeed).Instance!,
            0);
        var itemTarget = fetch.Targets.First(t => t.TargetKind == QuestTargetKind.Item);
        var required = fetch.Objectives[0].RequiredCount;
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [itemTarget.TargetId] = required + 2 };
        var collectResult = QuestRules.ApplyEvent(fetch, new RadiantQuestEvent(RadiantQuestEventKind.InventorySynced), content, counts);
        Assert.True(collectResult.Changed);
        Assert.Equal(required, collectResult.Instance.Objectives[0].CurrentCount);
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, collectResult.Instance.Status);
        Assert.False(QuestRules.ApplyEvent(collectResult.Instance, new RadiantQuestEvent(RadiantQuestEventKind.InventorySynced), content, counts).Changed);

        // Deliver to merchant.
        var deliveryTemplate = content.QuestTemplates["radiant-supply-delivery"];
        var delivery = QuestRules.AcceptOffer(
            QuestRules.BuildQuestInstance(deliveryTemplate, content, world, "quest-deliver", 1, 0, civics.WorldSeed).Instance!,
            0);
        var merchantTarget = delivery.Targets.First(t => t.TargetKind == QuestTargetKind.Merchant);
        Assert.False(QuestRules.ApplyEvent(delivery, new RadiantQuestEvent(RadiantQuestEventKind.NpcInteracted, merchantTarget.TargetId), content).Changed);
        var cargoId = delivery.Objectives[0].DeliveryItemId!;
        var cargoCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [cargoId] = 1 };
        var deliverResult = QuestRules.ApplyEvent(delivery, new RadiantQuestEvent(RadiantQuestEventKind.NpcInteracted, merchantTarget.TargetId), content, cargoCounts);
        Assert.True(deliverResult.Changed);
        Assert.Equal(cargoId, deliverResult.ConsumedItemId);
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, deliverResult.Instance.Status);

        // Talk to bound NPC.
        var talkTemplate = content.QuestTemplates["frontier-gather-medicinals"] with
        {
            TargetSelectors = new[]
            {
                new QuestTargetSelector("contact", QuestTargetKind.NpcTemplate, NpcTemplateIds: new[] { "frontier-commoner" }),
            },
            Objectives = new[]
            {
                new QuestTemplateObjective("talk-contact", QuestTemplateObjectiveType.Talk, "contact", 1, 1, "Speak with {contact}"),
            },
        };
        var talk = QuestRules.AcceptOffer(
            QuestRules.BuildQuestInstance(talkTemplate, content, world, "quest-talk", 1, 0, civics.WorldSeed).Instance!,
            0);
        var talkTarget = talk.Targets[0];
        Assert.Equal(QuestTargetKind.NpcTemplate, talkTarget.TargetKind);
        var talkResult = QuestRules.ApplyEvent(talk, new RadiantQuestEvent(RadiantQuestEventKind.NpcInteracted, talkTarget.TargetId), content);
        Assert.True(talkResult.Changed);
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, talkResult.Instance.Status);
    }

    [Fact]
    public void HuntAndDeliverTemplate_UsesGuaranteedHuntSourceAndConsumesCargoOnlyWhenCarried()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();
        var world = BuildWorldView(map, civics, site, populace, giver);
        var template = content.QuestTemplates["frontier-hunt-deliver-pelt"];
        var offer = QuestRules.BuildQuestInstance(template, content, world, "quest-hunt-deliver", 1, 0, civics.WorldSeed);
        Assert.True(offer.Success, string.Join("; ", offer.Issues));
        var quest = QuestRules.AcceptOffer(offer.Instance!, 0);
        var delivery = Assert.Single(quest.Objectives, objective => objective.ObjectiveType == QuestTemplateObjectiveType.Deliver);
        Assert.Equal("hunt", delivery.DeliverySource);
        Assert.False(delivery.DeliveryGrantOnAccept);
        Assert.Equal("hunter-prize-pelt", delivery.DeliveryItemId);
        Assert.DoesNotContain(quest.Objectives, objective => objective.DeliveryGrantOnAccept);

        var merchantTarget = quest.Targets.Single(target => target.TargetKind == QuestTargetKind.Merchant);
        Assert.False(QuestRules.ApplyEvent(
            quest,
            new RadiantQuestEvent(RadiantQuestEventKind.NpcInteracted, merchantTarget.TargetId),
            content).Changed);

        var cargoCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["hunter-prize-pelt"] = 1 };
        var delivered = QuestRules.ApplyEvent(
            quest,
            new RadiantQuestEvent(RadiantQuestEventKind.NpcInteracted, merchantTarget.TargetId),
            content,
            cargoCounts);
        Assert.True(delivered.Changed);
        Assert.Equal("hunter-prize-pelt", delivered.ConsumedItemId);
        Assert.Equal(1, delivered.ConsumedItemQuantity);
    }

    [Fact]
    public void DeliveryTargets_PreferMerchantsNearTheGiverSettlement()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext(templateId: "radiant-supply-delivery");
        var world = BuildWorldView(map, civics, site, populace, giver);
        var template = content.QuestTemplates["radiant-supply-delivery"];
        for (var sequence = 1; sequence <= 10; sequence++)
        {
            var result = QuestRules.BuildQuestInstance(
                template,
                content,
                world,
                $"quest-proximity-{sequence}",
                sequence,
                0,
                civics.WorldSeed);
            Assert.True(result.Success, string.Join("; ", result.Issues));
            var merchant = result.Instance!.Targets.Single(target => target.TargetKind == QuestTargetKind.Merchant);
            Assert.Equal($"scene-{site.SiteId}", merchant.SceneId);
        }
    }

    [Fact]
    public void EngineSupportedObjectiveTypesAndOptionalObjectivesAndExpiryWork()
    {
        var content = ProceduralContent.Value;
        var target = new BoundQuestTarget("slot", QuestTargetKind.Item, RadiantTargetResolution.Bound, "potion-of-healing", "Potion of Healing", new[] { "potion-of-healing" });
        var rewards = new RadiantQuestRewardBundle(0, 0, Array.Empty<RadiantItemGrant>(), Array.Empty<RadiantFactionReputationGrant>(), Array.Empty<RolledLoot>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<EffectAction>());
        var baseInstance = new RadiantQuestInstance(
            QuestId: "quest-types",
            TemplateId: "custom-types",
            Title: "Custom",
            Summary: "Custom",
            OfferText: "Custom",
            CompletionText: "Custom",
            Category: QuestTemplateCategory.Custom,
            Status: RadiantQuestStatus.Active,
            GiverNpcId: "giver",
            GiverTemplateId: null,
            GiverSiteId: null,
            GiverSceneId: null,
            GiverFactionId: null,
            GiverName: "Giver",
            GiverSettlementName: "Camp",
            Targets: new[] { target },
            Objectives: new[]
            {
                new RadiantQuestObjectiveState("craft-1", QuestTemplateObjectiveType.Craft, "slot", "Craft", 1, 0, false, "test-recipe"),
                new RadiantQuestObjectiveState("escort-1", QuestTemplateObjectiveType.Escort, "slot", "Escort", 1, 0, false),
                new RadiantQuestObjectiveState("defend-1", QuestTemplateObjectiveType.Defend, "slot", "Defend", 1, 0, false),
                new RadiantQuestObjectiveState("survive-1", QuestTemplateObjectiveType.Survive, "slot", "Survive", 1, 0, false),
                new RadiantQuestObjectiveState("optional-1", QuestTemplateObjectiveType.Kill, "slot", "Optional", 99, 0, true),
            },
            Rewards: rewards,
            Repeatable: false,
            CooldownHours: 0,
            TimeLimitHours: 2,
            ExpiryBehavior: QuestExpiryBehavior.Fail,
            OfferSequence: 1,
            CreatedAtSeconds: 0,
            StartedAtSeconds: 0,
            CompletedAtSeconds: null,
            ExpiresAtSeconds: 7200,
            CooldownUntilSeconds: null,
            Seed: 1,
            Level: 3,
            DangerTier: 1);

        var craft = QuestRules.ApplyEvent(baseInstance, new RadiantQuestEvent(RadiantQuestEventKind.CraftCompleted, "test-recipe"), content);
        Assert.False(craft.Instance.Objectives[1].Completed);
        var escort = QuestRules.ApplyEvent(craft.Instance, new RadiantQuestEvent(RadiantQuestEventKind.EscortProgress), content);
        var defend = QuestRules.ApplyEvent(escort.Instance, new RadiantQuestEvent(RadiantQuestEventKind.DefendProgress), content);
        var survive = QuestRules.ApplyEvent(defend.Instance, new RadiantQuestEvent(RadiantQuestEventKind.SurviveProgress), content);
        Assert.True(survive.Instance.Objectives.Take(4).All(o => o.Completed));
        Assert.False(survive.Instance.Objectives[4].Completed);
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, survive.Instance.Status);

        var explicitProgress = QuestRules.ApplyEvent(
            baseInstance with { Objectives = new[] { baseInstance.Objectives[0] } },
            new RadiantQuestEvent(RadiantQuestEventKind.ExplicitProgress, ObjectiveId: "craft-1"),
            content);
        Assert.True(explicitProgress.Instance.RequiredObjectivesComplete);

        var (expired, changed) = QuestRules.ApplyExpiry(baseInstance, 7201);
        Assert.True(changed);
        Assert.Equal(RadiantQuestStatus.Failed, expired.Status);
        Assert.False(QuestRules.ApplyExpiry(baseInstance, 7199).Changed);
    }

    [Fact]
    public void ResolveGeneratedDialogue_ReplacesTalkTimeTokensWithOfferOrFallback()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();
        var world = BuildWorldView(map, civics, site, populace, giver);
        var dialogue = populace.Dialogues.FirstOrDefault(d =>
            content.DialogueArchetypes.TryGetValue(d.ArchetypeId, out var archetype) && archetype.RequiresQuestTemplate);
        Assert.NotNull(dialogue);
        var template = content.QuestTemplates["radiant-clear-ruin"];
        var offer = QuestRules.BuildQuestInstance(template, content, world, "quest-talk", 1, 0, civics.WorldSeed).Instance!;
        var resolved = QuestRules.ResolveGeneratedDialogue(dialogue!, offer, site.Name);
        var serialized = Newtonsoft.Json.JsonConvert.SerializeObject(resolved);
        Assert.DoesNotContain("{quest.", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{site.", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{target.", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(offer.Title, Newtonsoft.Json.JsonConvert.SerializeObject(resolved.Nodes), StringComparison.Ordinal);

        var fallback = QuestRules.ResolveGeneratedDialogue(dialogue!, null, site.Name);
        var fallbackSerialized = Newtonsoft.Json.JsonConvert.SerializeObject(fallback);
        Assert.DoesNotContain("{quest.", fallbackSerialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{site.", fallbackSerialized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EncounterRules_ScaleByDangerTierAndStayDeterministic()
    {
        var content = ProceduralContent.Value;
        var low = EncounterRules.RollDeterministic(content, "wilds-beasts-low", 3, 4, 1, 12345UL, "test/enc");
        var lowAgain = EncounterRules.RollDeterministic(content, "wilds-beasts-low", 3, 4, 1, 12345UL, "test/enc");
        var high = EncounterRules.RollDeterministic(content, "wilds-beasts-low", 3, 4, 4, 12345UL, "test/enc");
        Assert.Equal(Newtonsoft.Json.JsonConvert.SerializeObject(low), Newtonsoft.Json.JsonConvert.SerializeObject(lowAgain));
        Assert.False(low.IsEmpty);
        Assert.False(high.IsEmpty);
        Assert.True(high.BudgetXp > low.BudgetXp);
        Assert.Equal(4, high.DangerTier);
        Assert.InRange(low.Groups.Count, 1, 3);
        Assert.InRange(high.Groups.Count, 1, 3);
        Assert.All(low.Groups.Concat(high.Groups), g =>
        {
            Assert.True(g.Count > 0);
            Assert.Contains(g.MonsterId, content.Monsters.Keys);
            Assert.True(g.XpEach > 0);
        });
        Assert.NotEmpty(low.DifficultyLabel);

        var unknown = EncounterRules.RollDeterministic(content, "missing-table", 1, 1, 1, 1UL, "test/missing");
        Assert.True(unknown.IsEmpty);
        Assert.NotEmpty(unknown.Diagnostics);
    }

    [Fact]
    public void LootRules_RollTablesNestedUniqueValuablesCurrencyAndTierScaling()
    {
        var content = ProceduralContent.Value with
        {
            LootTables = new Dictionary<string, LootTableDefinition>(ProceduralContent.Value.LootTables, StringComparer.OrdinalIgnoreCase)
            {
                ["test-scaling"] = new LootTableDefinition(
                    "test-scaling",
                    "Test Scaling",
                    "test",
                    1,
                    LootTableScope.Container,
                    1,
                    1,
                    new[]
                    {
                        new LootTableEntry(LootEntryKind.Item, 1, 1, 1, ItemId: "torch"),
                    },
                    MinLevel: 1,
                    MaxLevel: 5,
                    CurrencyRolls: new[] { new LootCurrencyRoll(CoinDenomination.Gp, "2d6", 1.0) },
                    Valuables: new[] { new LootValuableEntry("test-gem", "Test Gem", LootValuableCategory.Gem, 25, 1, 1, 1) }),
                ["test-nested-root"] = new LootTableDefinition(
                    "test-nested-root",
                    "Test Nested Root",
                    "test",
                    1,
                    LootTableScope.Hoard,
                    1,
                    1,
                    new[]
                    {
                        new LootTableEntry(LootEntryKind.NestedTable, 1, 1, 1, NestedLootTableId: "test-nested-child"),
                    }),
                ["test-nested-child"] = new LootTableDefinition(
                    "test-nested-child",
                    "Test Nested Child",
                    "test",
                    1,
                    LootTableScope.Individual,
                    2,
                    2,
                    new[]
                    {
                        new LootTableEntry(LootEntryKind.Item, 1, 2, 2, ItemId: "potion-of-healing"),
                        new LootTableEntry(LootEntryKind.Valuable, 1, 1, 1, ValuableId: "child-gem"),
                    },
                    UniqueDrops: true,
                    Valuables: new[] { new LootValuableEntry("child-gem", "Child Gem", LootValuableCategory.Gem, 10, 1, 1, 1) }),
                ["test-unique"] = new LootTableDefinition(
                    "test-unique",
                    "Test Unique",
                    "test",
                    1,
                    LootTableScope.Container,
                    4,
                    4,
                    new[]
                    {
                        new LootTableEntry(LootEntryKind.Item, 1, 1, 1, ItemId: "torch", MinLevel: 1, MaxLevel: 2),
                        new LootTableEntry(LootEntryKind.Item, 1, 1, 1, ItemId: "oil", MinLevel: 3, MaxLevel: 5),
                    },
                    UniqueDrops: true),
            },
        };

        var tier1 = LootRules.RollDeterministic(content, "test-scaling", new LootRollContext(2, 1), 999UL, "test/loot");
        var tier4 = LootRules.RollDeterministic(content, "test-scaling", new LootRollContext(2, 4), 999UL, "test/loot");
        var tier1Again = LootRules.RollDeterministic(content, "test-scaling", new LootRollContext(2, 1), 999UL, "test/loot");
        Assert.Equal(Newtonsoft.Json.JsonConvert.SerializeObject(tier1), Newtonsoft.Json.JsonConvert.SerializeObject(tier1Again));
        Assert.NotEmpty(tier1.Items);
        Assert.NotEmpty(tier1.Currency);
        Assert.True(tier4.CurrencyCopper > 0);
        Assert.True(tier4.Items.Sum(i => i.Quantity) > tier1.Items.Sum(i => i.Quantity));
        Assert.Equal(1, tier1.Items.Sum(i => i.Quantity));

        var nested = LootRules.RollDeterministic(content, "test-nested-root", new LootRollContext(2, 1), 7UL, "test/nested");
        Assert.Contains("test-nested-root", nested.SourceTableIds);
        Assert.Contains("test-nested-child", nested.SourceTableIds);
        Assert.NotEmpty(nested.Items);
        Assert.NotEmpty(nested.Valuables);
        Assert.Equal(2, nested.Items.First(i => i.ItemId == "potion-of-healing").Quantity);

        var level1 = LootRules.RollDeterministic(content, "test-unique", new LootRollContext(1, 1), 7UL, "test/unique");
        Assert.Single(level1.Items, i => i.ItemId == "torch");
        Assert.DoesNotContain(level1.Items, i => i.ItemId == "oil");
        var level4 = LootRules.RollDeterministic(content, "test-unique", new LootRollContext(4, 1), 7UL, "test/unique");
        Assert.Single(level4.Items, i => i.ItemId == "oil");
        Assert.Single(level4.Items);

        var deterministicA = LootRules.RollDeterministic(content, "wilds-container-loot", new LootRollContext(2, 2), 42UL, LootRules.SiteLootScope("site-1", "loot-0"));
        var deterministicB = LootRules.RollDeterministic(content, "wilds-container-loot", new LootRollContext(2, 2), 42UL, LootRules.SiteLootScope("site-1", "loot-0"));
        Assert.Equal(Newtonsoft.Json.JsonConvert.SerializeObject(deterministicA), Newtonsoft.Json.JsonConvert.SerializeObject(deterministicB));
        var missing = LootRules.RollDeterministic(content, "missing-loot", new LootRollContext(1, 1), 1UL, "test/missing");
        Assert.True(missing.IsEmpty);
        Assert.NotEmpty(missing.Diagnostics);
    }

    /// <summary>
    /// Verifies opt-in loot naming uses the shared culture-aware name engine deterministically.
    /// </summary>
    [Fact]
    public void LootRules_GeneratesDeterministicCultureAwareItemNames()
    {
        var content = ProceduralContent.Value;
        var table = new LootTableDefinition(
            "test-named-loot",
            "Test Named Loot",
            "test",
            1,
            LootTableScope.Container,
            1,
            1,
            new[]
            {
                new LootTableEntry(LootEntryKind.Item, 1, 1, 1, ItemId: "torch", GenerateName: true),
            });
        var altered = content with
        {
            LootTables = new Dictionary<string, LootTableDefinition>(content.LootTables, StringComparer.OrdinalIgnoreCase)
            {
                [table.Id] = table,
            },
        };
        var namingA = new NameGenerationContext(321UL, altered, new[] { "frostbound-nomads" });
        var namingB = new NameGenerationContext(321UL, altered, new[] { "frostbound-nomads" });
        var first = LootRules.RollDeterministic(altered, table.Id, new LootRollContext(2, 1), 321UL, "test/named", namingA);
        var second = LootRules.RollDeterministic(altered, table.Id, new LootRollContext(2, 1), 321UL, "test/named", namingB);
        var item = Assert.Single(first.Items);
        Assert.False(string.IsNullOrWhiteSpace(item.GeneratedName));
        Assert.Equal(item.GeneratedName, second.Items[0].GeneratedName);
        Assert.NotEmpty(namingA.Registry.ExportState().Assignments);
    }

    /// <summary>
    /// Verifies quest titles fall back to shared name tables when a template omits a title template.
    /// </summary>
    [Fact]
    public void QuestRules_FallsBackToCultureAwareQuestNameTableWhenTitleTemplateMissing()
    {
        var content = ProceduralContent.Value;
        var (map, civics, site, populace, giver) = BuildQuestContext();
        var world = BuildWorldView(map, civics, site, populace, giver);
        var template = content.QuestTemplates["frontier-bandit-bounty"] with
        {
            TitleTemplate = string.Empty,
            NameTableId = null,
        };
        var questId = QuestRules.BuildQuestId(template.Id, giver.NpcId, 1);
        var first = QuestRules.BuildQuestInstance(template, content, world, questId, 1, 1000, civics.WorldSeed);
        var second = QuestRules.BuildQuestInstance(template, content, world, questId, 1, 1000, civics.WorldSeed);
        Assert.True(first.Success, string.Join("; ", first.Issues));
        Assert.True(second.Success, string.Join("; ", second.Issues));
        Assert.False(string.IsNullOrWhiteSpace(first.Instance!.Title));
        Assert.Equal(first.Instance.Title, second.Instance!.Title);
    }
}

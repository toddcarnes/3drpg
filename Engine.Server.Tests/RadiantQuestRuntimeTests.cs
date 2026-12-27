// <copyright file="RadiantQuestRuntimeTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Xunit;

/// <summary>
/// Verifies procedural radiant quest runtime wiring: dynamic offers, dialogue accept/turn-in,
/// event progression, journal entries, and lazy rolled container loot caching.
/// </summary>
public sealed class RadiantQuestRuntimeTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), $"3drpg-radiant-tests-{Guid.NewGuid():N}");

    public RadiantQuestRuntimeTests()
    {
        Directory.CreateDirectory(this.tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(this.tempDir))
        {
            try
            {
                Directory.Delete(this.tempDir, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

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

    private static string FindContentRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }

    [Fact]
    public async Task GameServerRuntime_OffersAcceptsProgressesTurnsInAndJournalsRadiantQuest()
    {
        var content = ProceduralContent.Value;
        const ulong seed = 424242UL;
        var map = OverlandGenerator.Generate(
            seed,
            content,
            "wilds-borderlands",
            new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85));
        var worldCivics = CivicsGenerator.GenerateWorldCivics(seed, map, content);
        var site = map.Sites.Values
            .Where(s => s.IsSettlement)
            .OrderByDescending(s => s.IsStartingSite)
            .ThenBy(s => s.SiteId, StringComparer.Ordinal)
            .First();
        var settlement = SettlementGenerator.GenerateForSite(map, site, content).Value;
        var proceduralRuntime = SessionWorldRuntime.CreateForProceduralWorld(content, worldCivics);
        var populace = proceduralRuntime.GetOrGenerateSettlementPopulace(site, map, content, isStartingSite: true, settlement: settlement);
        var contentWithScene = content with
        {
            Scenes = new Dictionary<string, SceneDefinition>(content.Scenes, StringComparer.Ordinal)
            {
                [settlement.Scene.Id] = settlement.Scene,
            },
        };

        var storage = new ServerStoragePaths(
            this.tempDir,
            Path.Combine(this.tempDir, "saves"),
            Path.Combine(this.tempDir, "packs"),
            Path.Combine(this.tempDir, "profiles.db"),
            Path.Combine(this.tempDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);

        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "radiantuser",
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Kael");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Radiant Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldgenThemeId = "wilds-borderlands",
                    WorldSeed = seed,
                },
            },
        }));
        await runtime.HandleAsync(new AssignLobbyCharacterRequest { LobbyId = lobby.Lobby.LobbyId, PlayerId = profile.PlayerId, TargetPlayerId = profile.PlayerId, CharacterId = character.Id });
        await runtime.HandleAsync(new SetLobbyReadyRequest { LobbyId = lobby.Lobby.LobbyId, PlayerId = profile.PlayerId, Ready = true });
        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
        }));

        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        session.EffectiveContent = contentWithScene;
        runtime.AttachSessionWorldRuntime(started.GameId, proceduralRuntime);
        var actorId = session.State.Party.Active[0].CharacterId;

        GeneratedNpc? giver = null;
        RadiantQuestInstance? offer = null;
        foreach (var candidate in populace.Npcs)
        {
            var dialogue = proceduralRuntime.FindGeneratedDialogue(candidate.NpcId);
            if (dialogue is null ||
                !content.DialogueArchetypes.TryGetValue(dialogue.ArchetypeId, out var archetype) ||
                !archetype.RequiresQuestTemplate)
            {
                continue;
            }

            var candidateOffer = proceduralRuntime.PrepareRadiantOffer(
                session.State,
                session.State.Characters[actorId],
                content,
                candidate.NpcId);
            if (candidateOffer is not null)
            {
                giver = candidate;
                offer = candidateOffer;
                break;
            }
        }

        Assert.NotNull(giver);
        Assert.NotNull(offer);
        Assert.Same(offer, proceduralRuntime.PrepareRadiantOffer(session.State, session.State.Characters[actorId], content, giver!.NpcId));

        var entered = ExplorationRules.EnterScene(
            session.State,
            contentWithScene,
            settlement.Scene.Id,
            new Dictionary<Guid, GridPosition> { [actorId] = giver.Position });
        Assert.True(entered.Success);
        session.SetState(entered.State, markDirty: false);

        var dialogueResponse = Assert.IsType<DialogueStateResponse>(await runtime.HandleAsync(new StartDialogueRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            NpcId = giver.NpcId,
        }));
        Assert.DoesNotContain("{quest.", dialogueResponse.Text, StringComparison.OrdinalIgnoreCase);
        var detailChoice = dialogueResponse.Choices.FirstOrDefault(c => !c.EndsDialogue && c.ChoiceId != "radiant-turn-in");
        Assert.NotNull(detailChoice);
        var details = Assert.IsType<DialogueStateResponse>(await runtime.HandleAsync(new ChooseDialogueOptionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            DialogueId = dialogueResponse.DialogueId,
            ChoiceId = detailChoice!.ChoiceId,
        }));
        Assert.DoesNotContain("{quest.", details.Text, StringComparison.OrdinalIgnoreCase);
        var acceptChoice = details.Choices.FirstOrDefault(c => string.Equals(c.ChoiceId, "accept", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(acceptChoice);
        _ = Assert.IsType<DialogueStateResponse>(await runtime.HandleAsync(new ChooseDialogueOptionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            DialogueId = details.DialogueId,
            ChoiceId = acceptChoice!.ChoiceId,
        }));

        Assert.Empty(proceduralRuntime.PendingRadiantOffers);
        var quest = Assert.Single(proceduralRuntime.RadiantQuests.Values, q => q.Status == RadiantQuestStatus.Active);
        Assert.StartsWith("radiant-", quest.QuestId, StringComparison.Ordinal);
        Assert.Equal(giver.NpcId, quest.GiverNpcId);

        var journal = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new GetQuestJournalRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        var journalEntry = Assert.Single(journal.Quests, q => string.Equals(q.QuestId, quest.QuestId, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(quest.Title, journalEntry.Name);
        Assert.NotEmpty(journalEntry.Objectives);
        Assert.Equal(quest.QuestId, journal.TrackedQuestId);
        Assert.True(journalEntry.IsTracked);
        Assert.NotNull(journalEntry.Location);
        Assert.True(journalEntry.Location!.IsKnown);
        var trackedSnapshot = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.NotNull(trackedSnapshot.TrackedQuest);
        Assert.Equal(quest.Title, trackedSnapshot.TrackedQuest!.Name);
        Assert.NotNull(trackedSnapshot.TrackedQuest.Location);
        var untracked = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new SetTrackedQuestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            QuestId = null,
        }));
        Assert.Null(untracked.TrackedQuestId);
        Assert.Null(untracked.Snapshot!.TrackedQuest);
        var trackedAgain = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new SetTrackedQuestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            QuestId = quest.QuestId,
        }));
        Assert.Equal(quest.QuestId, trackedAgain.TrackedQuestId);
        Assert.Equal(quest.QuestId, trackedAgain.Snapshot!.TrackedQuest!.QuestId);

        // Progress every required objective via runtime events / inventory sync.
        var state = session.State;
        var actor = state.Characters[actorId];
        var progressFeedback = new List<string>();
        foreach (var objective in quest.Objectives.Where(o => !o.Optional))
        {
            var target = quest.FindTarget(objective.TargetSlotId)!;
            switch (objective.ObjectiveType)
            {
                case QuestTemplateObjectiveType.Kill:
                    for (var i = 0; i < objective.RequiredCount; i++)
                    {
                        (state, actor) = proceduralRuntime.ApplyRadiantEvent(
                            new RadiantQuestEvent(RadiantQuestEventKind.MonsterKilled, target.TargetId),
                            state,
                            actor,
                            content,
                            progressFeedback);
                    }

                    break;
                case QuestTemplateObjectiveType.Clear:
                    (state, actor) = proceduralRuntime.RecordSiteCleared(target.SceneId ?? target.TargetId, state, actor, content, progressFeedback);
                    break;
                case QuestTemplateObjectiveType.Visit:
                    (state, actor) = proceduralRuntime.RecordSceneVisited(target.SceneId ?? target.TargetId, state, actor, content, progressFeedback);
                    break;
                case QuestTemplateObjectiveType.Investigate:
                    (state, actor) = proceduralRuntime.RecordInvestigation(target.SceneId ?? target.TargetId, state, actor, content, progressFeedback);
                    break;
                case QuestTemplateObjectiveType.Collect:
                    actor = actor with
                    {
                        Inventory = InventoryRules.AddItem(actor.Inventory, content.Items, target.TargetId, objective.RequiredCount).Inventory,
                    };
                    state = state with { Characters = new Dictionary<Guid, Character>(state.Characters) { [actorId] = actor } };
                    (state, actor) = proceduralRuntime.SyncRadiantInventory(state, actor, content, progressFeedback);
                    break;
                case QuestTemplateObjectiveType.Deliver:
                case QuestTemplateObjectiveType.Talk:
                    (state, actor) = proceduralRuntime.RecordNpcInteracted(target.TargetId, state, actor, content, progressFeedback);
                    break;
                default:
                    (state, actor) = proceduralRuntime.ApplyRadiantEvent(
                        new RadiantQuestEvent(RadiantQuestEventKind.ExplicitProgress, ObjectiveId: objective.ObjectiveId),
                        state,
                        actor,
                        content,
                        progressFeedback);
                    break;
            }
        }

        session.SetState(state, markDirty: false);
        var readyQuest = proceduralRuntime.RadiantQuests[quest.QuestId];
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, readyQuest.Status);

        var beforeXp = actor.Progression.ExperiencePoints;
        var beforeCopper = actor.Inventory.Currency.TotalCopper;
        var turnInDialogue = Assert.IsType<DialogueStateResponse>(await runtime.HandleAsync(new StartDialogueRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            NpcId = giver.NpcId,
        }));
        Assert.Contains(turnInDialogue.Choices, c => c.ChoiceId == "radiant-turn-in");
        var turnedIn = Assert.IsType<DialogueStateResponse>(await runtime.HandleAsync(new ChooseDialogueOptionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            DialogueId = turnInDialogue.DialogueId,
            ChoiceId = "radiant-turn-in",
        }));
        Assert.True(turnedIn.Ended);
        Assert.Contains(turnedIn.Feedback, line => line.Contains("Quest Reward", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(RadiantQuestStatus.Completed, proceduralRuntime.RadiantQuests[quest.QuestId].Status);
        var afterActor = session.State.Characters[actorId];
        Assert.True(afterActor.Progression.ExperiencePoints >= beforeXp + readyQuest.Rewards.Xp);
        Assert.True(afterActor.Inventory.Currency.TotalCopper >= beforeCopper + readyQuest.Rewards.CurrencyCp);

        var finalJournal = Assert.IsType<QuestJournalResponse>(await runtime.HandleAsync(new GetQuestJournalRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(finalJournal.Quests, q => q.QuestId == quest.QuestId && q.Status == "Completed");

        // Lazy container loot cache determinism.
        var adventureSite = map.Sites.Values.FirstOrDefault(s => !s.IsSettlement);
        Assert.NotNull(adventureSite);
        var generated = DungeonGenerator.GenerateForSite(map, adventureSite!, content).Value;
        Assert.NotEmpty(generated.LootPlacements);
        var placement = generated.LootPlacements[0];
        var lootA = proceduralRuntime.GetOrRollSiteLoot(content, generated, placement, 3);
        var lootB = proceduralRuntime.GetOrRollSiteLoot(content, generated, placement, 3);
        Assert.Same(lootA, lootB);
        Assert.Equal(placement.LootTableId, lootA.PrimaryTableId);
        Assert.True(proceduralRuntime.RolledContainerLoot.ContainsKey($"{generated.SiteId}|{placement.LootId}"));
        if (generated.EncounterZones.Count > 0)
        {
            var zone = generated.EncounterZones[0];
            var encounterA = proceduralRuntime.GetOrRollSiteEncounter(content, generated, zone, 3, 4);
            var encounterB = proceduralRuntime.GetOrRollSiteEncounter(content, generated, zone, 3, 4);
            Assert.Same(encounterA, encounterB);
            Assert.Equal(zone.EncounterTableId, encounterA.TableId);
            Assert.False(encounterA.IsEmpty);
            Assert.True(proceduralRuntime.RolledSiteEncounters.ContainsKey($"{generated.SiteId}|{zone.ZoneId}"));
        }
    }

    [Fact]
    public void HuntAndDeliverQuest_GrantsGuaranteedCargoOnKillAndConsumesItOnDelivery()
    {
        var content = ProceduralContent.Value;
        const ulong seed = 424242UL;
        var map = OverlandGenerator.Generate(
            seed,
            content,
            "wilds-borderlands",
            new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85));
        var worldCivics = CivicsGenerator.GenerateWorldCivics(seed, map, content);
        var site = map.Sites.Values
            .Where(s => s.IsSettlement)
            .OrderByDescending(s => s.IsStartingSite)
            .ThenBy(s => s.SiteId, StringComparer.Ordinal)
            .First();
        var settlement = SettlementGenerator.GenerateForSite(map, site, content).Value;
        var world = SessionWorldRuntime.CreateForProceduralWorld(content, worldCivics);
        var populace = world.GetOrGenerateSettlementPopulace(site, map, content, isStartingSite: true, settlement: settlement);
        var giver = populace.Npcs.First();
        var giverTemplate = content.NpcTemplates[giver.TemplateId];
        var forcedContent = content with
        {
            NpcTemplates = new Dictionary<string, NpcTemplateDefinition>(content.NpcTemplates, StringComparer.Ordinal)
            {
                [giver.TemplateId] = giverTemplate with { QuestTemplateIds = new[] { "frontier-hunt-deliver-pelt" } },
            },
        };

        var actor = new Character
        {
            Id = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            Name = "Hunter",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = AbilityScores.StandardArray,
            Progression = new ProgressionInputs
            {
                ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["fighter"] = 1 },
                HitPointGains = new[] { 10 },
            },
            CurrentHp = 12,
            MaxHp = 12,
            Inventory = InventoryState.Empty,
            Spellcasting = SpellcastingState.Empty,
        };
        var member = new PartyMember(actor.Id, actor.OwnerId);
        var state = new GameState(
            Guid.NewGuid(),
            new Party(new[] { member }, new[] { member }),
            new Dictionary<Guid, Character> { [actor.Id] = actor },
            GameClock.Zero,
            RngState.Create(seed),
            Exploration: new ExplorationState());
        var feedback = new List<string>();

        var offer = world.PrepareRadiantOffer(state, actor, forcedContent, giver.NpcId, feedback);
        Assert.NotNull(offer);
        Assert.Equal("frontier-hunt-deliver-pelt", offer!.TemplateId);
        (state, var active) = world.AcceptRadiantOffer(state, actor, forcedContent, giver.NpcId, feedback);
        Assert.NotNull(active);
        actor = state.Characters[actor.Id];
        Assert.DoesNotContain(actor.Inventory.Items, item => item.ItemId == "hunter-prize-pelt");

        var killObjective = active!.Objectives.Single(objective => objective.ObjectiveType == QuestTemplateObjectiveType.Kill);
        var prey = active.FindTarget(killObjective.TargetSlotId)!;
        (state, actor) = world.RecordMonsterKill(prey.TargetId, state, actor, forcedContent, feedback);
        Assert.Contains(actor.Inventory.Items, item => item.ItemId == "hunter-prize-pelt" && item.Quantity >= 1);
        Assert.Contains(feedback, line => line.Contains("Quest Item Recovered", StringComparison.OrdinalIgnoreCase));

        var deliverObjective = active.Objectives.Single(objective => objective.ObjectiveType == QuestTemplateObjectiveType.Deliver);
        var recipient = active.FindTarget(deliverObjective.TargetSlotId)!;
        (state, actor) = world.RecordNpcInteracted(recipient.TargetId, state, actor, forcedContent, feedback);
        Assert.DoesNotContain(actor.Inventory.Items, item => item.ItemId == "hunter-prize-pelt");
        Assert.Equal(RadiantQuestStatus.ReadyToTurnIn, world.RadiantQuests[active.QuestId].Status);
    }

    private static async Task<Character> CreateSimpleVaultCharacterAsync(GameServerRuntime runtime, Guid ownerId, string name)
    {
        var service = new CharacterCreationService(
            runtime.ContentLoader,
            new GameState(Guid.NewGuid(), new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()), new Dictionary<Guid, Character>(), GameClock.Zero, RngState.Create(42), null, WorldState: new WorldState(), Timestamp: DateTime.UtcNow));
        await service.StartCreationAsync(ownerId);
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"));
        await service.SubmitChoiceAsync(
            ownerId,
            new CreationChoice(
                CreationChoiceKind.SetAbilityScores,
                AbilityScoreMethod: AbilityScoreMethod.StandardArray,
                AbilityScores: new Dictionary<Ability, int>
                {
                    [Ability.Strength] = 15,
                    [Ability.Dexterity] = 14,
                    [Ability.Constitution] = 13,
                    [Ability.Intelligence] = 12,
                    [Ability.Wisdom] = 10,
                    [Ability.Charisma] = 8,
                },
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }));
        await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }));
        var review = await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetName, Id: name, SecondaryId: "LawfulGood"));
        Assert.True(review.Success, review.Error?.Message);
        var final = await service.FinalizeAsync(ownerId);
        Assert.True(final.Success, final.Error?.Message);
        var built = service.State.Characters.Values.Single();
        var created = await runtime.Vault.CreateAsync(ownerId, built);
        Assert.True(created.Success, created.Error);
        return created.Character!;
    }
}

// <copyright file="PopulaceRuntimeTests.cs" company="toddcarnes">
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
/// Verifies procedural-world populace runtime wiring: generated-only seeding, lazy settlement populace
/// caching, and generated-aware server snapshot/dialogue/merchant handling.
/// </summary>
public sealed class PopulaceRuntimeTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), $"3drpg-populace-tests-{Guid.NewGuid():N}");

    public PopulaceRuntimeTests()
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

    private static (OverlandMap Map, WorldCivics WorldCivics, OverlandSite Site) BuildWorld(ulong seed = 424242UL)
    {
        var content = ProceduralContent.Value;
        var map = OverlandGenerator.Generate(
            seed,
            content,
            "wilds-borderlands",
            new WorldGenerationOptions(Size: WorldSize.Small, SettlementDensity: 0.85));
        var civics = CivicsGenerator.GenerateWorldCivics(seed, map, content);
        var site = map.Sites.Values.Where(s => s.IsSettlement).OrderByDescending(s => s.IsStartingSite).ThenBy(s => s.SiteId, StringComparer.Ordinal).First();
        return (map, civics, site);
    }

    [Fact]
    public void CreateForProceduralWorld_SeedsGeneratedOnlyNpcsAndMerchants()
    {
        var content = ProceduralContent.Value;
        var (map, worldCivics, site) = BuildWorld();
        var runtime = SessionWorldRuntime.CreateForProceduralWorld(content, worldCivics);

        Assert.Null(runtime.FindGeneratedNpc("camp-quartermaster"));
        Assert.Null(runtime.FindGeneratedMerchant("frontier-camp-quartermaster"));
        Assert.DoesNotContain("camp-quartermaster", runtime.NpcAttitudes.Keys);
        Assert.DoesNotContain("frontier-camp-quartermaster", runtime.Merchants.Keys);
        Assert.DoesNotContain("settlement-blacksmith", runtime.Merchants.Keys);
        Assert.False(runtime.TryGetSettlementPopulace(site.SiteId, out _));
        Assert.NotEmpty(runtime.RegionStates);

        var first = runtime.GetOrGenerateSettlementPopulace(site, map, content, isStartingSite: true);
        var second = runtime.GetOrGenerateSettlementPopulace(site, map, content, isStartingSite: true);
        Assert.Same(first, second);
        Assert.True(runtime.TryGetSettlementPopulace(site.SiteId, out var cached));
        Assert.Same(first, cached);
        Assert.NotEmpty(first.Npcs);
        Assert.NotEmpty(first.Merchants);
        Assert.NotEmpty(first.Dialogues);

        foreach (var npc in first.Npcs)
        {
            Assert.Same(npc, runtime.FindGeneratedNpc(npc.NpcId));
            Assert.True(runtime.NpcAttitudes.ContainsKey(npc.NpcId));
            Assert.Equal(npc.Attitude, runtime.NpcAttitudes[npc.NpcId]);
        }

        foreach (var dialogue in first.Dialogues)
        {
            Assert.Same(dialogue, runtime.FindGeneratedDialogue(dialogue.DialogueId));
            Assert.Same(dialogue, runtime.FindGeneratedDialogue(dialogue.NpcId));
        }

        foreach (var merchant in first.Merchants)
        {
            Assert.Same(merchant, runtime.FindGeneratedMerchant(merchant.MerchantId));
            Assert.True(runtime.Merchants.TryGetValue(merchant.MerchantId, out var state));
            Assert.Equal(merchant.Definition.Wealth.StartingCopper, state!.Copper);
            foreach (var entry in merchant.Definition.StockEntries!)
            {
                Assert.Equal(entry.MinQuantity, state.Stock[entry.ItemId]);
            }
        }

        Assert.Equal(first.Npcs.Count(n => string.Equals(n.SceneId, first.SceneId, StringComparison.OrdinalIgnoreCase)), runtime.GetGeneratedNpcsForScene(first.SceneId).Count());
        Assert.Equal(first.Merchants.Count, runtime.GetGeneratedMerchantsForScene(first.SceneId).Count());
        Assert.DoesNotContain("camp-quartermaster", runtime.NpcAttitudes.Keys);
        Assert.DoesNotContain("frontier-camp-quartermaster", runtime.Merchants.Keys);

        // Static fallback content remains resolvable without being active/seeded.
        Assert.Contains("frontier-camp-quartermaster", content.Merchants.Keys);
        Assert.Contains("captain-bren", LoadWatchtowerContent().WorldStates.Values.SelectMany(ws => ws.Npcs ?? Array.Empty<WorldNpcDefinition>()).Select(n => n.Id));
    }

    private static GameContent LoadWatchtowerContent()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                var basePack = ContentPackLoader.ReadDescriptor(Path.Combine(candidate, "Base"), isBuiltIn: true);
                var authoredPack = ContentPackLoader.ReadDescriptor(
                    Path.Combine(candidate, "Campaigns", CoreProtectedContent.DefaultStarterCampaignId),
                    isBuiltIn: true);
                var composed = ContentPackLoader.Compose(new[] { basePack, authoredPack }, validateDomainRules: true);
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

    [Fact]
    public async Task GameServerRuntime_ServesGeneratedSnapshotsDialogueAndMerchantTrade()
    {
        var content = ProceduralContent.Value;
        var (map, worldCivics, site) = BuildWorld();
        var civics = CivicsGenerator.GenerateSettlementCivics(worldCivics, site, content, site.IsStartingSite);
        var settlement = SettlementGenerator.GenerateForSite(map, site, content).Value;
        var proceduralRuntime = SessionWorldRuntime.CreateForProceduralWorld(content, worldCivics);
        var populace = proceduralRuntime.GetOrGenerateSettlementPopulace(site, map, content, isStartingSite: true, settlement: settlement);
        Assert.Equal(civics.ControllingFactionId, proceduralRuntime.GetOrGenerateSettlementCivics(site, content, isStartingSite: site.IsStartingSite).ControllingFactionId);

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
            Username = "populaceuser",
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Kael");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Populace Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldgenThemeId = "wilds-borderlands",
                    WorldSeed = 424242UL,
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
        var speakerNpc = populace.Npcs.First(n => n.DialogueIds.Count > 0 && proceduralRuntime.FindGeneratedDialogue(n.NpcId) is not null);
        var generatedDialogue = proceduralRuntime.FindGeneratedDialogue(speakerNpc.NpcId)!;
        var entered = ExplorationRules.EnterScene(
            session.State,
            contentWithScene,
            settlement.Scene.Id,
            new Dictionary<Guid, GridPosition> { [actorId] = speakerNpc.Position });
        Assert.True(entered.Success);
        session.SetState(entered.State, markDirty: false);

        var snapshot = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(settlement.Scene.Id, snapshot.SceneId);
        Assert.Equal(populace.Npcs.Count, snapshot.Npcs.Length);
        Assert.Equal(populace.Merchants.Count, snapshot.Merchants.Length);
        Assert.All(snapshot.Npcs, n => Assert.StartsWith("civic-npc-", n.NpcId, StringComparison.Ordinal));
        Assert.All(snapshot.Merchants, m => Assert.StartsWith("civic-merchant-", m.MerchantId, StringComparison.Ordinal));
        Assert.DoesNotContain(snapshot.Npcs, n => string.Equals(n.NpcId, "camp-quartermaster", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(snapshot.Merchants, m => string.Equals(m.MerchantId, "frontier-camp-quartermaster", StringComparison.OrdinalIgnoreCase));
        var speakerSnapshot = snapshot.Npcs.Single(n => string.Equals(n.NpcId, speakerNpc.NpcId, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(speakerNpc.Name, speakerSnapshot.Name);
        Assert.Equal(generatedDialogue.DialogueId, speakerSnapshot.DialogueId);
        Assert.Equal(speakerNpc.Position.X, speakerSnapshot.X);

        var dialogueResponse = Assert.IsType<DialogueStateResponse>(await runtime.HandleAsync(new StartDialogueRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            NpcId = speakerNpc.NpcId,
        }));
        Assert.Equal(generatedDialogue.DialogueId, dialogueResponse.DialogueId);
        Assert.Equal(speakerNpc.Name, dialogueResponse.Speaker);
        Assert.DoesNotContain("{npc.", dialogueResponse.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{settlement.", dialogueResponse.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("{quest.", dialogueResponse.Text, StringComparison.OrdinalIgnoreCase);
        Assert.NotEmpty(dialogueResponse.Choices);
        var endingChoice = dialogueResponse.Choices.FirstOrDefault(c => c.EndsDialogue) ?? dialogueResponse.Choices[0];
        var followUp = Assert.IsType<DialogueStateResponse>(await runtime.HandleAsync(new ChooseDialogueOptionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            DialogueId = dialogueResponse.DialogueId,
            ChoiceId = endingChoice.ChoiceId,
        }));
        Assert.Equal(generatedDialogue.DialogueId, followUp.DialogueId);
        Assert.True(followUp.Ended || followUp.Choices.Length > 0);

        var merchant = populace.Merchants[0];
        var merchantEntry = merchant.Definition.StockEntries!.First();
        var currentActor = session.State.Characters[actorId];
        var fundedActor = currentActor with
        {
            Inventory = InventoryRules.AddCurrency(currentActor.Inventory, Currency.FromCopper(5000)),
        };
        var fundedState = session.State with
        {
            Characters = new Dictionary<Guid, Character>(session.State.Characters) { [actorId] = fundedActor },
        };
        var merchantEntered = ExplorationRules.EnterScene(
            fundedState,
            contentWithScene,
            settlement.Scene.Id,
            new Dictionary<Guid, GridPosition> { [actorId] = merchant.Position });
        Assert.True(merchantEntered.Success);
        session.SetState(merchantEntered.State, markDirty: false);

        var inventory = Assert.IsType<MerchantInventoryResponse>(await runtime.HandleAsync(new GetMerchantInventoryRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            MerchantId = merchant.MerchantId,
        }));
        Assert.Equal(merchant.MerchantId, inventory.MerchantId);
        Assert.Equal(merchant.Definition.Name, inventory.MerchantName);
        Assert.Equal(merchant.Definition.Wealth.StartingCopper, inventory.MerchantCopper);
        Assert.Contains(inventory.Stock, s => string.Equals(s.ItemId, merchantEntry.ItemId, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(inventory.Stock, s => s.PriceCopper > 0);
        Assert.Equal(merchant.Definition.ServiceIds?.Count ?? 0, inventory.Services.Length);
        Assert.Equal(fundedActor.Inventory.Currency.TotalCopper, inventory.PlayerCopper);

        var merchantState = proceduralRuntime.Merchants[merchant.MerchantId];
        var beforeStock = merchantState.Stock.GetValueOrDefault(merchantEntry.ItemId);
        var beforeCopper = merchantState.Copper;
        var trade = Assert.IsType<GameActionResponse>(await runtime.HandleAsync(new MerchantTradeRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            MerchantId = merchant.MerchantId,
            Action = "buy",
            TargetId = merchantEntry.ItemId,
            Quantity = 1,
        }));
        Assert.True(trade.Success, trade.Message);
        Assert.Contains("Bought", trade.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(beforeStock - 1, merchantState.Stock.GetValueOrDefault(merchantEntry.ItemId));
        Assert.True(merchantState.Copper > beforeCopper);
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

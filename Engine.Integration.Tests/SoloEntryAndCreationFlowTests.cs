// <copyright file="SoloEntryAndCreationFlowTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class SoloEntryAndCreationFlowTests : IDisposable
{
    private readonly string tempDirectory;

    public SoloEntryAndCreationFlowTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-solo-flow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(this.tempDirectory))
            {
                Directory.Delete(this.tempDirectory, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task TuiCreationController_GuidedFlowWithPreviewRollsSuggestionsAndReviewWorksThroughTcp()
    {
        var runtime = this.CreateRuntime("creation-flow");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "soloflow",
            Password = "secret",
        }));

        var controller = new CreationFlowController(profile.PlayerId, new ClientCreationTransport(client));
        Assert.True(await controller.StartAsync());
        await AdvanceFighterToAbilityScoresAsync(controller);

        Assert.Equal("AbilityScores", controller.CurrentStep!.StepName);
        var partialPreview = await controller.PreviewCurrentAsync();
        Assert.True(partialPreview.Success);
        Assert.NotNull(partialPreview.Preview);
        Assert.Equal("fighter", partialPreview.Preview!.ClassId);
        Assert.False(partialPreview.Preview.HasAbilityScores);
        var initialNames = await controller.SuggestNamesAsync();
        Assert.True(initialNames.Success);
        Assert.Equal(6, initialNames.Names.Length);
        Assert.Equal(6, initialNames.Names.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var rollOne = await controller.RollScoresAsync();
        var rollTwo = await controller.RollScoresAsync();
        Assert.True(rollOne.Success);
        Assert.True(rollTwo.Success);
        Assert.Equal(6, rollOne.Scores.Count);
        Assert.All(rollOne.Scores.Values, score => Assert.InRange(score, 3, 18));
        Assert.NotEqual(
            string.Join(",", rollOne.Scores.OrderBy(kvp => kvp.Key).Select(kvp => kvp.Value)),
            string.Join(",", rollTwo.Scores.OrderBy(kvp => kvp.Key).Select(kvp => kvp.Value)));
        Assert.Equal("AbilityScores", controller.CurrentStep.StepName);
        Assert.False((await controller.PreviewCurrentAsync()).Preview!.HasAbilityScores);

        var increases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 };
        var candidate = new CreationChoiceRequest
        {
            Kind = 5,
            AbilityScoreMethod = 2,
            AbilityScores = rollTwo.Scores,
            BackgroundIncreases = increases,
        };
        var candidatePreview = await controller.PreviewChoiceAsync(candidate);
        Assert.True(candidatePreview.Success);
        Assert.NotNull(candidatePreview.Preview);
        Assert.True(candidatePreview.Preview!.HasAbilityScores);
        Assert.NotNull(candidatePreview.Preview.MaxHp);
        Assert.Null(candidatePreview.Preview.ArmorClass);
        Assert.Equal("AbilityScores", controller.CurrentStep.StepName);

        Assert.True(await controller.SubmitAsync(candidate));
        Assert.Equal("Equipment", controller.CurrentStep!.StepName);
        await SubmitFighterRemainingChoicesAsync(controller);

        var detailNames = await controller.SuggestNamesAsync();
        Assert.True(detailNames.Success);
        Assert.Equal(6, detailNames.Names.Length);
        var chosenName = detailNames.Names[0];
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest
        {
            Kind = 0,
            CharacterName = chosenName,
            Id = chosenName,
            SecondaryId = "Neutral",
        }));
        Assert.True(controller.IsReview);
        Assert.True(controller.CurrentStep!.IsComplete);
        var reviewPreview = controller.Preview!;
        Assert.True(reviewPreview.IsComplete);
        Assert.Equal(chosenName, reviewPreview.Name);
        Assert.NotNull(reviewPreview.MaxHp);
        Assert.NotNull(reviewPreview.ArmorClass);
        Assert.NotEmpty(reviewPreview.WeaponAttacks);

        Assert.True(await controller.NavigateBackAsync());
        Assert.Equal("Details", controller.CurrentStep!.StepName);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest
        {
            Kind = 0,
            CharacterName = "Aria",
            Id = "Aria",
            SecondaryId = "LawfulGood",
        }));
        Assert.True(controller.IsReview);
        Assert.Equal("Aria", controller.Preview!.Name);
        var finalPreview = controller.Preview!;
        Assert.True(await controller.FinalizeAsync(), controller.ErrorMessage);
        Assert.NotNull(controller.Created);
        Assert.Equal("Aria", controller.Created!.Name);
        Assert.Equal(finalPreview.MaxHp, controller.Created.MaxHp);
        Assert.Equal(finalPreview.ArmorClass, controller.Created.ArmorClass);

        var vault = Assert.IsType<VaultListResponse>(await client.SendAsync(new ListVaultCharactersRequest { PlayerId = profile.PlayerId }));
        Assert.Contains(vault.Characters, character => character.VaultCharacterId == controller.Created.CharacterId);
    }

    [Fact]
    public async Task StreamlinedSoloEntry_UsesGeneratedDefaultCampaignAndStartsDirectlyThroughTcp()
    {
        var runtime = this.CreateRuntime("solo-entry");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "soloentry",
            Password = "secret",
        }));

        var packList = Assert.IsType<ListContentPacksResponse>(await client.SendAsync(new ListContentPacksRequest { PlayerId = profile.PlayerId }));
        var campaigns = packList.Packs.Where(pack => string.Equals(pack.Kind, "campaign", StringComparison.OrdinalIgnoreCase)).ToArray();
        var watchtower = Assert.Single(campaigns, campaign => campaign.Id == "watchtower-frontier");
        Assert.Contains("tutorial", watchtower.Tags, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("starter", watchtower.Tags, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("Tutorial", SoloEntryDefaults.FormatCampaignLabel(watchtower), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Tutorial [Tutorial]", SoloEntryDefaults.FormatCampaignLabel(watchtower), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Watchtower Frontier Tutorial", watchtower.Name);
        var briefingLines = TuiOnboardingText.BuildTutorialBriefingLines(
            new KeyBindingSet(),
            new GameTrackedQuestMessage { QuestId = "watchtower-tutorial", StageName = "Meet Captain Bren", ObjectiveText = "Talk to Captain Bren at the watchpost. (0/1)" });
        var briefingText = string.Join('\n', briefingLines);
        Assert.Contains("Tutorial Campaign", briefingText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Meet Captain Bren", briefingText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Talk to Captain Bren", briefingText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Talk:", briefingText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Journal:", briefingText, StringComparison.OrdinalIgnoreCase);

        var defaultCampaign = SoloEntryDefaults.PickDefaultCampaign(campaigns);
        Assert.NotNull(defaultCampaign);
        Assert.Equal("endless-frontier", defaultCampaign!.Id);
        var draft = SoloEntryDefaults.CreateDefaultDraft(defaultCampaign);
        Assert.Equal("endless-frontier", draft.CampaignId);
        Assert.Equal(ProceduralWorldSizes.DefaultValue, draft.WorldSize);
        Assert.Null(draft.WorldSeed);
        Assert.Null(draft.ModPackIds);
        Assert.False(string.IsNullOrWhiteSpace(draft.WorldgenThemeId));
        var worldSettings = draft.ToWorldCreationMessage();

        var controller = new CreationFlowController(profile.PlayerId, new ClientCreationTransport(client));
        Assert.True(await controller.StartAsync());
        await AdvanceFighterToAbilityScoresAsync(controller);
        var character = await FinishFighterCreationAsync(controller, "Rowan");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = TuiApplication.CreateSoloLobbySettings(profile.DisplayName, worldSettings),
        }));
        Assert.Equal(2, lobby.Lobby.Settings.Visibility);
        Assert.Equal(1, lobby.Lobby.Settings.MaxPlayers);
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.CharacterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { character.CharacterId },
        }));
        var snapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal("Rowan", Assert.Single(snapshot.ActiveParty).Name);
    }

    private static async Task AdvanceFighterToAbilityScoresAsync(CreationFlowController controller)
    {
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 1, Id = "fighter" }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 4, Id = "soldier" }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 3, Id = "human" }));
    }

    private static async Task SubmitFighterRemainingChoicesAsync(CreationFlowController controller)
    {
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest { Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        Assert.Equal("Details", controller.CurrentStep!.StepName);
    }

    private static async Task<CharacterCreatedMessage> FinishFighterCreationAsync(CreationFlowController controller, string name)
    {
        var scores = new Dictionary<string, int>
        {
            ["Strength"] = 15,
            ["Dexterity"] = 14,
            ["Constitution"] = 13,
            ["Intelligence"] = 12,
            ["Wisdom"] = 10,
            ["Charisma"] = 8,
        };
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest
        {
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = scores,
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        await SubmitFighterRemainingChoicesAsync(controller);
        Assert.True(await controller.SubmitAsync(new CreationChoiceRequest
        {
            Kind = 0,
            CharacterName = name,
            Id = name,
            SecondaryId = "LawfulGood",
        }));
        Assert.True(await controller.FinalizeAsync(), controller.ErrorMessage);
        return controller.Created!;
    }

    private GameServerRuntime CreateRuntime(string folder)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        var baseDir = Path.Combine(this.tempDirectory, folder);
        var storage = new ServerStoragePaths(
            baseDir,
            Path.Combine(baseDir, "saves"),
            Path.Combine(baseDir, "packs"),
            Path.Combine(baseDir, "profiles.db"),
            Path.Combine(baseDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        return new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            rng: RngState.Create(8181),
            storagePaths: storage);
    }
}

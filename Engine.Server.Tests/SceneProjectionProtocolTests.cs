// <copyright file="SceneProjectionProtocolTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class SceneProjectionProtocolTests : IDisposable
{
    private readonly string tempDir;

    public SceneProjectionProtocolTests()
    {
        this.tempDir = Path.Combine(Path.GetTempPath(), $"3drpg-proj-tests-{Guid.NewGuid():N}");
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

    [Fact]
    public void ProjectionMessages_RoundTripThroughMessagePack()
    {
        var req = new GetGameSnapshotRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            ProjectionMode = SceneProjectionMode.Full3D,
            ActiveZ = 1,
        };
        var reqCopy = MessagePackSerializer.Deserialize<GetGameSnapshotRequest>(MessagePackSerializer.Serialize(req));
        Assert.Equal(SceneProjectionMode.Full3D, reqCopy.ProjectionMode);
        Assert.Equal(1, reqCopy.ActiveZ);

        var move = new ExplorationMoveRequest { PlayerId = req.PlayerId, GameId = req.GameId, Dx = 0, Dy = 0, Dz = 1 };
        var moveCopy = MessagePackSerializer.Deserialize<ExplorationMoveRequest>(MessagePackSerializer.Serialize(move));
        Assert.Equal(1, moveCopy.Dz);

        var snap = new GameSnapshotResponse
        {
            GameId = req.GameId,
            ProjectionMode = SceneProjectionMode.Full3D,
            ActiveZ = 1,
            ElevationFeet = 10,
            CeilingHeightFeet = 12,
            Layers = new[]
            {
                new SceneLayerSnapshotMessage { Z = 0, ElevationFeet = 0, CeilingHeightFeet = 10, TerrainRows = new[] { "###", "#.#", "###" } },
                new SceneLayerSnapshotMessage { Z = 1, ElevationFeet = 10, CeilingHeightFeet = 12, TerrainRows = new[] { "###", "# #", "###" } },
            },
            VerticalConnectors = new[]
            {
                new SceneVerticalConnectorSnapshotMessage
                {
                    ConnectorId = "stairs-1",
                    Kind = "Stairs",
                    FromX = 1,
                    FromY = 1,
                    FromZ = 0,
                    ToX = 1,
                    ToY = 1,
                    ToZ = 1,
                    Bidirectional = true,
                    Glyph = "<",
                },
            },
            DepthHints = new[]
            {
                new SceneDepthHintSnapshotMessage { X = 1, Y = 1, BelowZ = 0, DropFeet = 10, BelowGlyph = "." },
            },
        };
        var snapCopy = MessagePackSerializer.Deserialize<GameSnapshotResponse>(MessagePackSerializer.Serialize(snap));
        Assert.Equal(SceneProjectionMode.Full3D, snapCopy.ProjectionMode);
        Assert.Equal(1, snapCopy.ActiveZ);
        Assert.Equal(10, snapCopy.ElevationFeet);
        Assert.Equal(12, snapCopy.CeilingHeightFeet);
        Assert.Equal(2, snapCopy.Layers.Length);
        Assert.Single(snapCopy.VerticalConnectors);
        Assert.Single(snapCopy.DepthHints);
    }

    [Fact]
    public async Task GameServerRuntime_GetGameSnapshot_RespectsRequestedProjectionMode()
    {
        var contentRoot = FindContentRoot();
        var storage = new ServerStoragePaths(
            this.tempDir,
            Path.Combine(this.tempDir, "saves"),
            Path.Combine(this.tempDir, "packs"),
            Path.Combine(this.tempDir, "profiles.db"),
            Path.Combine(this.tempDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);

        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "projtester",
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Kael");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Projection Test",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = "watchtower-frontier",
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

        var slice2d = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            ProjectionMode = SceneProjectionMode.LayerSlice2D,
        }));
        Assert.Equal(SceneProjectionMode.LayerSlice2D, slice2d.ProjectionMode);
        Assert.Empty(slice2d.Layers);
        Assert.NotEmpty(slice2d.TerrainRows);
        Assert.Equal(0, slice2d.ActiveZ);
        Assert.Equal(0, slice2d.ElevationFeet);
        Assert.Equal(10, slice2d.CeilingHeightFeet);

        var topDown = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            ProjectionMode = SceneProjectionMode.TopDown2D,
        }));
        Assert.Equal(SceneProjectionMode.TopDown2D, topDown.ProjectionMode);
        Assert.Empty(topDown.Layers);
        Assert.NotEmpty(topDown.TerrainRows);

        var full3d = Assert.IsType<GameSnapshotResponse>(await runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            ProjectionMode = SceneProjectionMode.Full3D,
        }));
        Assert.Equal(SceneProjectionMode.Full3D, full3d.ProjectionMode);
        Assert.Single(full3d.Layers);
        Assert.Equal(0, full3d.Layers[0].Z);
        Assert.Equal(0, full3d.Layers[0].ElevationFeet);
        Assert.Equal(10, full3d.Layers[0].CeilingHeightFeet);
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
}

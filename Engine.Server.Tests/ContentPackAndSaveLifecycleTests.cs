// <copyright file="ContentPackAndSaveLifecycleTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Xunit;

/// <summary>Tests for PackRegistry, ServerStoragePaths, campaign startup in Starter Village, procedural world creation, save/resume lifecycle, and Vault pack validation.</summary>
public sealed class ContentPackAndSaveLifecycleTests : IDisposable
{
    private readonly string tempDir;

    /// <summary>Initializes a new instance of the <see cref="ContentPackAndSaveLifecycleTests"/> class.</summary>
    public ContentPackAndSaveLifecycleTests()
    {
        this.tempDir = Path.Combine(Path.GetTempPath(), $"3drpg-server-pack-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(this.tempDir);
    }

    /// <inheritdoc/>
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
    public void ServerStoragePaths_RespectsPersistedSettingsAndCliOverrides()
    {
        var settingsFile = Path.Combine(this.tempDir, "settings.json");
        var customData = Path.Combine(this.tempDir, "custom-data");
        var customSaves = Path.Combine(this.tempDir, "custom-saves");
        ServerStoragePaths.SaveSettings(
            new StoragePathSettings { DataDirectory = customData, SavesDirectory = customSaves },
            settingsFile);

        var resolved = ServerStoragePaths.Resolve(settingsFilePath: settingsFile);
        Assert.Equal(Path.GetFullPath(customData), resolved.DataDirectory);
        Assert.Equal(Path.GetFullPath(customSaves), resolved.SavesDirectory);
        Assert.Equal(Path.Combine(Path.GetFullPath(customData), "packs"), resolved.PacksDirectory);

        var cliSaves = Path.Combine(this.tempDir, "cli-saves");
        var cliResolved = ServerStoragePaths.Resolve(cliSavesDir: cliSaves, settingsFilePath: settingsFile);
        Assert.Equal(Path.GetFullPath(cliSaves), cliResolved.SavesDirectory);
    }

    [Fact]
    public async Task WatchtowerFrontier_StartsInStarterVillageWithSeededWorldStateAndResumesCleanly()
    {
        var runtime = this.CreateRuntime();
        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "hero",
            Password = "password123",
        }));

        // List built-in packs
        var packsResp = Assert.IsType<ListContentPacksResponse>(await runtime.HandleAsync(new ListContentPacksRequest { PlayerId = profile.PlayerId }));
        Assert.Contains(packsResp.Packs, p => p.Id == "watchtower-frontier" && p.StartingSceneId == "watchtower-village");
        Assert.Contains(packsResp.Packs, p => p.Id == "endless-frontier" && p.WorldMode == "procedural");

        // Create character in Vault
        var character = await this.CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Alden");

        // Create Solo lobby for watchtower-frontier (no hardcoded SceneId!)
        var created = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Hero",
            Settings = new LobbySettingsMessage
            {
                Name = "Starter Village Run",
                Visibility = 2,
                MaxPlayers = 1,
                CampaignId = "watchtower-frontier",
            },
        }));

        await runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            LobbyId = created.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.Id,
        });
        await runtime.HandleAsync(new SetLobbyReadyRequest
        {
            LobbyId = created.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            Ready = true,
        });

        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest
        {
            LobbyId = created.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
        }));

        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        Assert.Equal("watchtower-village", session.State.CurrentSceneId);
        Assert.Equal("watchtower-frontier", session.CampaignId);
        Assert.True(session.State.WorldState!.Flags.ContainsKey("watchtower.met_captain_bren"));
        Assert.True(session.State.WorldState.Counters.ContainsKey("watchtower.goblins_defeated"));

        // Save, list saves, and resume solo + Co-op Resume Lobby
        var saved = Assert.IsType<SaveCompletedEvent>(await runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            SaveId = "village-slot-1",
            DisplayName = "Village Checkpoint",
        }));
        Assert.Equal("village-slot-1", saved.SaveId);

        var saves = Assert.IsType<SaveListResponse>(await runtime.HandleAsync(new ListSavesRequest { PlayerId = profile.PlayerId }));
        var slot = Assert.Single(saves.Saves, s => s.SaveId == "village-slot-1");
        Assert.Equal("watchtower-frontier", slot.CampaignId);
        Assert.Equal("watchtower-village", slot.SceneId);

        var soloResume = Assert.IsType<GameRestoredEvent>(await runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "village-slot-1",
            ResumeAsLobby = false,
        }));
        Assert.Equal("watchtower-village", soloResume.SceneId);

        var coopResume = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "village-slot-1",
            ResumeAsLobby = true,
        }));
        Assert.Equal("village-slot-1", coopResume.Lobby.Settings.ResumeSaveId);
        Assert.Equal("watchtower-frontier", coopResume.Lobby.Settings.CampaignId);
    }

    [Fact]
    public async Task ImportUninstallPack_AndModChangeConfirmationWorkEndToEnd()
    {
        var runtime = this.CreateRuntime();
        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "modder",
            Password = "password123",
        }));

        // Build a valid .3drpgpack mod
        var modDir = Path.Combine(this.tempDir, "lantern-mod");
        Directory.CreateDirectory(Path.Combine(modDir, "LightSources"));
        File.WriteAllText(Path.Combine(modDir, "pack.json"), """
            { "id": "lantern-mod", "name": "Lantern Mod", "description": "Adds a bright lantern", "kind": "mod", "version": "1.0.0" }
            """);
        File.WriteAllText(Path.Combine(modDir, "LightSources", "star-lantern.json"), """
            { "id": "star-lantern", "name": "Star Lantern", "description": "Shines like starlight", "brightRadiusFeet": 45, "dimRadiusFeet": 45 }
            """);
        var archivePath = Path.Combine(this.tempDir, "lantern-mod.3drpgpack");
        ContentPackLoader.CreateArchiveFromDirectory(modDir, archivePath);

        var importResp = Assert.IsType<ImportContentPackResponse>(await runtime.HandleAsync(new ImportContentPackRequest
        {
            PlayerId = profile.PlayerId,
            FileName = "lantern-mod.3drpgpack",
            ArchiveBytes = await File.ReadAllBytesAsync(archivePath),
        }));
        Assert.True(importResp.Success, importResp.Message);
        Assert.Equal("lantern-mod", importResp.Pack!.Id);

        // Start a game using watchtower-frontier + lantern-mod
        var character = await this.CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Lyra");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Modder",
            Settings = new LobbySettingsMessage
            {
                Name = "Modded Run",
                Visibility = 2,
                MaxPlayers = 1,
                CampaignId = "watchtower-frontier",
                ModPackIds = new[] { "lantern-mod" },
            },
        }));
        await runtime.HandleAsync(new AssignLobbyCharacterRequest { LobbyId = lobby.Lobby.LobbyId, PlayerId = profile.PlayerId, TargetPlayerId = profile.PlayerId, CharacterId = character.Id });
        await runtime.HandleAsync(new SetLobbyReadyRequest { LobbyId = lobby.Lobby.LobbyId, PlayerId = profile.PlayerId, Ready = true });
        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest { LobbyId = lobby.Lobby.LobbyId, PlayerId = profile.PlayerId }));
        await runtime.HandleAsync(new SaveGameRequest { PlayerId = profile.PlayerId, GameId = started.GameId, SaveId = "modded-save", DisplayName = "Modded Save" });

        // Removing unreferenced mod requires explicit host confirmation
        var blocked = Assert.IsType<SaveFailedEvent>(await runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "modded-save",
            OverrideModPackIds = Array.Empty<string>(),
            ConfirmModChanges = false,
        }));
        Assert.Equal("mod_changes_confirmation_required", blocked.Code);

        // With confirmation, automatic backup is created and load succeeds
        var confirmed = Assert.IsType<GameRestoredEvent>(await runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = "modded-save",
            OverrideModPackIds = Array.Empty<string>(),
            ConfirmModChanges = true,
        }));
        Assert.Contains(confirmed.Warnings, w => w.Contains("backup", StringComparison.OrdinalIgnoreCase));

        // Uninstall warning when save references pack (save again with mod, then uninstall)
        await runtime.HandleAsync(new SaveGameRequest { PlayerId = profile.PlayerId, GameId = started.GameId, SaveId = "modded-save-2", DisplayName = "Still Modded" });
        var warnUninstall = Assert.IsType<UninstallContentPackResponse>(await runtime.HandleAsync(new UninstallContentPackRequest
        {
            PlayerId = profile.PlayerId,
            PackId = "lantern-mod",
            Force = false,
        }));
        Assert.False(warnUninstall.Success);
        Assert.Equal("pack_referenced_by_saves", warnUninstall.Code);
        Assert.Contains("modded-save-2", warnUninstall.ReferencingSaveIds);

        var forcedUninstall = Assert.IsType<UninstallContentPackResponse>(await runtime.HandleAsync(new UninstallContentPackRequest
        {
            PlayerId = profile.PlayerId,
            PackId = "lantern-mod",
            Force = true,
        }));
        Assert.True(forcedUninstall.Success);
    }

    [Fact]
    public async Task VaultValidation_BlocksCharacterWithMissingRequiredPack()
    {
        var runtime = this.CreateRuntime();
        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "vaultuser",
            Password = "password123",
        }));
        var character = await this.CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Kael");
        await runtime.Vault.SetRequiredPackIdsAsync(character.Id, new[] { "some-missing-mod" });

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "VaultUser",
            Settings = new LobbySettingsMessage
            {
                Name = "Vanilla Lobby",
                Visibility = 2,
                MaxPlayers = 1,
                CampaignId = "watchtower-frontier",
            },
        }));

        var assignResp = Assert.IsType<LobbyErrorEvent>(await runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.Id,
        }));
        Assert.Equal("vault_character_incompatible", assignResp.Code);
        Assert.Contains("some-missing-mod", assignResp.Message);
    }

    private GameServerRuntime CreateRuntime()
    {
        var contentRoot = ResolveContentRoot();
        var storage = new ServerStoragePaths(
            this.tempDir,
            Path.Combine(this.tempDir, "saves"),
            Path.Combine(this.tempDir, "packs"),
            Path.Combine(this.tempDir, "profiles.db"),
            Path.Combine(this.tempDir, "settings.json"));
        storage.EnsureDirectoriesExist();
        return new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);
    }

    private async Task<Character> CreateSimpleVaultCharacterAsync(GameServerRuntime runtime, Guid ownerId, string name)
    {
        var service = new CharacterCreationService(runtime.ContentLoader, new GameState(Guid.NewGuid(), new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()), new Dictionary<Guid, Character>(), GameClock.Zero, RngState.Create(42), null, WorldState: new WorldState(), Timestamp: DateTime.UtcNow));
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
        var final = await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetName, Id: name, SecondaryId: "LawfulGood"));
        Assert.True(final.Success, final.Error?.Message);
        var built = service.State.Characters.Values.Single();
        var created = await runtime.Vault.CreateAsync(ownerId, built);
        Assert.True(created.Success, created.Error);
        return created.Character!;
    }

    private static string ResolveContentRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }
}

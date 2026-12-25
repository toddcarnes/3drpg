// <copyright file="ProceduralWorldExportTests.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server.Tests;

using System.Security.Cryptography;
using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Xunit;

/// <summary>
/// Tests for the procedural world export protocol handler, safe output policy, overwrite/install behavior,
/// read-only save-backed export, and host-only authorization.
/// </summary>
public sealed class ProceduralWorldExportTests : IDisposable
{
    private readonly string tempDir = Path.Combine(Path.GetTempPath(), $"3drpg-world-export-tests-{Guid.NewGuid():N}");

    public ProceduralWorldExportTests()
    {
        Directory.CreateDirectory(this.tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(this.tempDir))
            {
                Directory.Delete(this.tempDir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task ExportActiveProceduralWorld_WritesDeterministicArchiveAndReturnsMetadata()
    {
        var runtime = this.CreateRuntime("active-export");
        var started = await StartProceduralSessionAsync(runtime, "worldexporter", "Exportable World", 424242UL);

        var response = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
            }));

        Assert.True(response.Success, response.Message);
        Assert.Null(response.Code);
        Assert.Equal("active", response.SourceKind);
        Assert.Equal(started.GameId, response.GameId);
        Assert.Null(response.SaveId);
        Assert.Equal("Exportable World", response.WorldName);
        Assert.StartsWith("generated-exportable-world-424242", response.PackId, StringComparison.Ordinal);
        Assert.Equal("1.0.0", response.PackVersion);
        Assert.Equal(
            Path.GetFullPath(runtime.StoragePaths.ExportsDirectory),
            Path.GetFullPath(Path.GetDirectoryName(response.ArchivePath)!));
        Assert.Equal(response.PackId + ".3drpgpack", response.ArchiveFileName);
        Assert.True(File.Exists(response.ArchivePath));
        Assert.Equal(response.ArchiveBytes, await File.ReadAllBytesAsync(response.ArchivePath));
        Assert.Equal(response.ArchiveBytes.LongLength, response.ArchiveSizeBytes);
        Assert.Equal(
            Convert.ToHexString(SHA256.HashData(response.ArchiveBytes)).ToLowerInvariant(),
            response.ArchiveHash);
        Assert.NotEmpty(response.ArchiveBytes);
        Assert.True(response.SceneCount > 0);
        Assert.True(response.FactionCount > 0);
        Assert.True(response.JurisdictionCount > 0);
        Assert.True(response.EconomyPolicyCount > 0);
        Assert.True(response.MerchantCount > 0);
        Assert.True(response.DialogueCount > 0);
        Assert.True(response.WorldNpcCount > 0);
        Assert.True(response.EncounterTableCount >= 0);
        Assert.False(response.Installed);
        Assert.Contains("Exportable World", response.ManifestName, StringComparison.Ordinal);
        Assert.NotEmpty(response.ManifestDescription);
        Assert.Empty(response.Errors);

        var descriptor = ContentPackLoader.ReadDescriptor(response.ArchivePath);
        Assert.Equal(response.PackId, descriptor.Id);
        Assert.Equal(PackKind.Campaign, descriptor.Kind);
        Assert.Equal(WorldMode.Authored, descriptor.Manifest.Campaign!.WorldMode);
        Assert.Empty(ContentPackLoader.ValidateArchiveSafety(response.ArchivePath));

        var second = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
                FileName = "second-copy.3drpgpack",
            }));
        Assert.True(second.Success, second.Message);
        Assert.Equal(response.ArchiveHash, second.ArchiveHash);
        Assert.Equal(response.ArchiveBytes, second.ArchiveBytes);
        Assert.NotEqual(response.ArchivePath, second.ArchivePath);
        Assert.Equal("second-copy.3drpgpack", second.ArchiveFileName);

        var implicitSource = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                FileName = "implicit-session-copy.3drpgpack",
            }));
        Assert.True(implicitSource.Success, implicitSource.Message);
        Assert.Equal("active", implicitSource.SourceKind);
        Assert.Equal(started.GameId, implicitSource.GameId);
        Assert.Equal(response.ArchiveHash, implicitSource.ArchiveHash);

        var packs = Assert.IsType<ListContentPacksResponse>(await runtime.HandleAsync(
            new ListContentPacksRequest { PlayerId = started.Profile.PlayerId }));
        Assert.Equal(runtime.StoragePaths.ExportsDirectory, packs.ExportsDirectory);
        Assert.Equal(Path.Combine(runtime.StoragePaths.DataDirectory, "exports"), packs.ExportsDirectory);
    }

    [Fact]
    public async Task ExportSavedWorld_ReadsWithoutMutatingSessionsOrSavesAndRejectsNonProcedural()
    {
        var runtime = this.CreateRuntime("saved-export");
        var started = await StartProceduralSessionAsync(runtime, "saveexporter", "Saved Export World", 777UL);
        var observer = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "saveobserver",
            Password = "password123",
        }));

        var active = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
                FileName = "active-for-compare.3drpgpack",
            }));
        Assert.True(active.Success, active.Message);

        var sessionsBefore = runtime.Sessions.Count;
        var savesBefore = (await runtime.SaveManager.ListSavesAsync()).Count;
        var saved = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = observer.PlayerId,
                SaveId = started.SaveId,
                FileName = "from-save.3drpgpack",
            }));

        Assert.True(saved.Success, saved.Message);
        Assert.Equal("save", saved.SourceKind);
        Assert.Equal(started.SaveId, saved.SaveId);
        Assert.Equal(started.GameId, saved.GameId);
        Assert.Equal("Saved Export World", saved.WorldName);
        Assert.Equal(active.ArchiveHash, saved.ArchiveHash);
        Assert.Equal(active.ArchiveBytes, saved.ArchiveBytes);
        Assert.Equal(sessionsBefore, runtime.Sessions.Count);
        Assert.Equal(savesBefore, (await runtime.SaveManager.ListSavesAsync()).Count);

        var authored = await StartAuthoredSessionAsync(runtime, "authoredplayer", "Watchtower Player");
        var notProcedural = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = authored.Profile.PlayerId,
                GameId = authored.GameId,
            }));
        Assert.False(notProcedural.Success);
        Assert.Equal("not_procedural_world", notProcedural.Code);

        var authoredSave = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = authored.Profile.PlayerId,
                SaveId = authored.SaveId,
            }));
        Assert.False(authoredSave.Success);
        Assert.Equal("not_procedural_world", authoredSave.Code);
    }

    [Fact]
    public async Task Export_SupportsOverridesOverwriteAndOptionalPackRegistryInstall()
    {
        var runtime = this.CreateRuntime("override-export");
        var started = await StartProceduralSessionAsync(runtime, "overrideexporter", "Override World", 42UL);

        var first = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
                PackId = "my-custom-export",
                PackVersion = "2.3.4",
                FileName = "custom-name",
            }));
        Assert.True(first.Success, first.Message);
        Assert.Equal("my-custom-export", first.PackId);
        Assert.Equal("2.3.4", first.PackVersion);
        Assert.Equal("custom-name.3drpgpack", first.ArchiveFileName);
        var exportedPackPath = Path.Combine(runtime.StoragePaths.ExportsDirectory, "custom-name.3drpgpack");
        Assert.Equal(Path.GetFullPath(exportedPackPath), Path.GetFullPath(first.ArchivePath));
        var descriptor = ContentPackLoader.ReadDescriptor(exportedPackPath);
        Assert.Equal("my-custom-export", descriptor.Id);
        Assert.Equal("2.3.4", descriptor.Version);

        var blocked = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
                PackId = "my-custom-export",
                PackVersion = "2.3.4",
                FileName = "custom-name.3drpgpack",
            }));
        Assert.False(blocked.Success);
        Assert.Equal("already_exists", blocked.Code);
        Assert.True(File.Exists(exportedPackPath));

        var installed = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
                PackId = "my-custom-export",
                PackVersion = "2.3.4",
                FileName = "custom-name",
                Overwrite = true,
                InstallInPackRegistry = true,
            }));
        Assert.True(installed.Success, installed.Message);
        Assert.True(installed.Installed);
        Assert.Null(installed.InstallCode);
        Assert.NotNull(installed.InstalledPack);
        Assert.Equal("my-custom-export", installed.InstalledPack!.Id);
        Assert.Equal("2.3.4", installed.InstalledPack.Version);
        Assert.False(installed.InstalledPack.IsBuiltIn);

        var packs = Assert.IsType<ListContentPacksResponse>(await runtime.HandleAsync(
            new ListContentPacksRequest { PlayerId = started.Profile.PlayerId }));
        Assert.Contains(packs.Packs, pack => pack.Id == "my-custom-export" && pack.Version == "2.3.4");
    }

    [Fact]
    public async Task Export_WhenInstallFails_ReturnsPartialSuccessWithInstallDetails()
    {
        var storage = CreateStorage("partial-install");
        var contentRoot = FindContentRoot();
        var registry = new PackRegistry(contentRoot, userPacksRoot: null);
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            packRegistry: registry,
            storagePaths: storage);
        var started = await StartProceduralSessionAsync(runtime, "partialexporter", "Partial Install World", 99UL);

        var response = Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(
            new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
                InstallInPackRegistry = true,
            }));

        Assert.True(response.Success, response.Message);
        Assert.False(response.Installed);
        Assert.Equal("packs_dir_unconfigured", response.InstallCode);
        Assert.NotEmpty(response.InstallMessage);
        Assert.True(File.Exists(response.ArchivePath));
        Assert.Contains(response.Warnings, warning => warning.Contains("Install failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Export_ValidatesAuthorizationSourcesOverridesAndPaths()
    {
        var runtime = this.CreateRuntime("validation-export");
        var started = await StartProceduralSessionAsync(runtime, "validationhost", "Validation World", 123UL);
        var other = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "validationother",
            Password = "password123",
        }));

        var unauthorized = await ExportAsync(runtime, new ExportProceduralWorldRequest
        {
            PlayerId = Guid.Empty,
            GameId = started.GameId,
        });
        Assert.False(unauthorized.Success);
        Assert.Equal("unauthorized", unauthorized.Code);

        var ambiguous = await ExportAsync(runtime, new ExportProceduralWorldRequest
        {
            PlayerId = started.Profile.PlayerId,
            GameId = started.GameId,
            SaveId = started.SaveId,
        });
        Assert.False(ambiguous.Success);
        Assert.Equal("ambiguous_source", ambiguous.Code);

        var forbidden = await ExportAsync(runtime, new ExportProceduralWorldRequest
        {
            PlayerId = other.PlayerId,
            GameId = started.GameId,
        });
        Assert.False(forbidden.Success);
        Assert.Equal("forbidden", forbidden.Code);

        var missingSession = await ExportAsync(runtime, new ExportProceduralWorldRequest
        {
            PlayerId = other.PlayerId,
            GameId = Guid.NewGuid(),
        });
        Assert.False(missingSession.Success);
        Assert.Equal("session_not_found", missingSession.Code);

        var missingSave = await ExportAsync(runtime, new ExportProceduralWorldRequest
        {
            PlayerId = started.Profile.PlayerId,
            SaveId = "does-not-exist",
        });
        Assert.False(missingSave.Success);
        Assert.Equal("save_not_found", missingSave.Code);

        var invalidPackId = await ExportAsync(runtime, new ExportProceduralWorldRequest
        {
            PlayerId = started.Profile.PlayerId,
            GameId = started.GameId,
            PackId = "Not_Valid_Id",
        });
        Assert.False(invalidPackId.Success);
        Assert.Equal("invalid_pack_id", invalidPackId.Code);

        var invalidVersion = await ExportAsync(runtime, new ExportProceduralWorldRequest
        {
            PlayerId = started.Profile.PlayerId,
            GameId = started.GameId,
            PackVersion = "not-semver",
        });
        Assert.False(invalidVersion.Success);
        Assert.Equal("invalid_version", invalidVersion.Code);

        foreach (var badName in new[] { "../escape.3drpgpack", "sub/dir.3drpgpack", "sub\\dir.3drpgpack", "bad..name.3drpgpack" })
        {
            var invalidName = await ExportAsync(runtime, new ExportProceduralWorldRequest
            {
                PlayerId = started.Profile.PlayerId,
                GameId = started.GameId,
                FileName = badName,
            });
            Assert.False(invalidName.Success);
            Assert.Equal("invalid_file_name", invalidName.Code);
        }

        Assert.False(File.Exists(Path.Combine(runtime.StoragePaths.DataDirectory, "escape.3drpgpack")));
    }

    private ServerStoragePaths CreateStorage(string name)
    {
        var root = Path.Combine(this.tempDir, name);
        var storage = new ServerStoragePaths(
            root,
            Path.Combine(root, "saves"),
            Path.Combine(root, "packs"),
            Path.Combine(root, "profiles.db"),
            Path.Combine(root, "settings.json"));
        storage.EnsureDirectoriesExist();
        return storage;
    }

    private static async Task<ExportProceduralWorldResponse> ExportAsync(
        GameServerRuntime runtime,
        ExportProceduralWorldRequest request)
        => Assert.IsType<ExportProceduralWorldResponse>(await runtime.HandleAsync(request));

    private static async Task<(GameServerRuntime Runtime, CreateProfileResponse Profile, Guid GameId, string SaveId)>
        StartProceduralSessionAsync(
            GameServerRuntime runtime,
            string username,
            string worldName,
            ulong seed)
    {
        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = username,
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, "Kael");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = $"{worldName} Lobby",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
                    WorldName = worldName,
                    WorldgenThemeId = "wilds-borderlands",
                    WorldSeed = seed,
                    WorldSize = (int)WorldSize.Small,
                    Options = new WorldGenerationOptionsMessage
                    {
                        SettlementDensity = 0.85,
                        SiteDensity = 0.7,
                    },
                },
            },
        }));
        await runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.Id,
        });
        await runtime.HandleAsync(new SetLobbyReadyRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            Ready = true,
        });
        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
        }));
        return (runtime, profile, started.GameId, started.SaveId);
    }

    private static async Task<(CreateProfileResponse Profile, Guid GameId, string SaveId)> StartAuthoredSessionAsync(
        GameServerRuntime runtime,
        string username,
        string characterName)
    {
        var profile = Assert.IsType<CreateProfileResponse>(await runtime.HandleAsync(new CreateProfileRequest
        {
            Username = username,
            Password = "password123",
        }));
        var character = await CreateSimpleVaultCharacterAsync(runtime, profile.PlayerId, characterName);
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = "Tester",
            Settings = new LobbySettingsMessage
            {
                Name = "Authored Lobby",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = "watchtower-frontier",
                },
            },
        }));
        await runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = character.Id,
        });
        await runtime.HandleAsync(new SetLobbyReadyRequest
        {
            LobbyId = lobby.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            Ready = true,
        });
        var started = Assert.IsType<LobbyStartedEvent>(await runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
        }));
        return (profile, started.GameId, started.SaveId);
    }

    private static async Task<Character> CreateSimpleVaultCharacterAsync(
        GameServerRuntime runtime,
        Guid ownerId,
        string name)
    {
        var service = new CharacterCreationService(
            runtime.ContentLoader,
            new GameState(
                Guid.NewGuid(),
                new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()),
                new Dictionary<Guid, Character>(),
                GameClock.Zero,
                RngState.Create(42),
                null,
                WorldState: new WorldState(),
                Timestamp: DateTime.UtcNow));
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

    private GameServerRuntime CreateRuntime(string name)
    {
        var storage = CreateStorage(name);
        return new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);
    }
}

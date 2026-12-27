namespace Engine.Server.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class SaveExperienceServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public SaveExperienceServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-save-experience-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        var root = FindContentRoot();
        var storage = new ServerStoragePaths(
            this.tempDirectory,
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "packs"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            Path.Combine(this.tempDirectory, "settings.json"));
        storage.EnsureDirectoriesExist();
        this.runtime = new GameServerRuntime(
            new JsonContentLoader(root),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            rng: RngState.Create(808),
            storagePaths: storage);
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
    public async Task SaveMetadata_MarksAutosaveManualInUse_AndSupportsRenameTagDuplicate()
    {
        var owner = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "saveowner",
            Password = "secret",
        }));
        var other = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "otherplayer",
            Password = "secret",
        }));
        var character = await this.CreateCharacterAsync(owner.PlayerId, "Aria");
        var started = await this.StartSoloSessionAsync(owner, character.Id);
        var session = this.runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);

        // Triggered autosave persists the autosave marker and the live slot reports InUse.
        await session.TriggerAutosaveAsync();
        var afterAuto = Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new ListSavesRequest { PlayerId = owner.PlayerId }));
        var autoSlot = Assert.Single(afterAuto.Saves, slot => slot.SaveId == started.SaveId);
        Assert.True(autoSlot.LastSaveWasAutosave);
        Assert.True(autoSlot.InUse);
        Assert.Null(autoSlot.Tag);

        // Manual Save As writes a manual-marked slot with a tag and ownership.
        var manual = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
            SaveId = "manual-slot",
            DisplayName = "Manual Run",
            Tag = "weekly",
        }));
        Assert.Equal("manual-slot", manual.SaveId);
        var afterManual = Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new ListSavesRequest { PlayerId = owner.PlayerId }));
        var manualSlot = Assert.Single(afterManual.Saves, slot => slot.SaveId == "manual-slot");
        Assert.False(manualSlot.LastSaveWasAutosave);
        Assert.Equal("weekly", manualSlot.Tag);
        Assert.False(manualSlot.InUse);
        var autoSlotAfterManual = Assert.Single(afterManual.Saves, slot => slot.SaveId == started.SaveId);
        Assert.True(autoSlotAfterManual.InUse);
        var autoUpdatedBefore = autoSlotAfterManual.UpdatedAtTicks;
        var manualUpdatedBefore = manualSlot.UpdatedAtTicks;

        // Rename/Tag are metadata-only and preserve UpdatedAt; active session display name stays in sync.
        var renamedActive = Assert.IsType<SaveSlotOperationResponse>(await this.runtime.HandleAsync(new RenameSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "manual-slot",
            DisplayName = "Active Manual Run",
        }));
        Assert.True(renamedActive.Success);
        Assert.Equal("Active Manual Run", renamedActive.Slot!.DisplayName);
        Assert.Equal(manualUpdatedBefore, renamedActive.Slot.UpdatedAtTicks);
        Assert.NotEqual("Active Manual Run", session.DisplayName);

        var renamedAuto = Assert.IsType<SaveSlotOperationResponse>(await this.runtime.HandleAsync(new RenameSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
            DisplayName = "Autosaved Run",
        }));
        Assert.True(renamedAuto.Success);
        Assert.Equal("Autosaved Run", renamedAuto.Slot!.DisplayName);
        Assert.Equal(autoUpdatedBefore, renamedAuto.Slot.UpdatedAtTicks);

        var tagged = Assert.IsType<SaveSlotOperationResponse>(await this.runtime.HandleAsync(new TagSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
            Tag = "  checkpoint  ",
        }));
        Assert.True(tagged.Success);
        Assert.Equal("checkpoint", tagged.Slot!.Tag);
        Assert.Equal(autoUpdatedBefore, tagged.Slot.UpdatedAtTicks);

        var clearedTag = Assert.IsType<SaveSlotOperationResponse>(await this.runtime.HandleAsync(new TagSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
            Tag = "   ",
        }));
        Assert.True(clearedTag.Success);
        Assert.Null(clearedTag.Slot!.Tag);
        Assert.Equal(autoUpdatedBefore, clearedTag.Slot.UpdatedAtTicks);

        // Validation errors are structured.
        Assert.Equal("invalid_display_name", Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new RenameSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
            DisplayName = "   ",
        })).Code);
        Assert.Equal("invalid_tag", Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new TagSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
            Tag = new string('x', 33),
        })).Code);

        // Ownership is enforced on all new operations.
        var otherList = Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new ListSavesRequest { PlayerId = other.PlayerId }));
        Assert.Empty(otherList.Saves);
        Assert.Equal("not_owner", Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new RenameSaveRequest
        {
            PlayerId = other.PlayerId,
            SaveId = "manual-slot",
            DisplayName = "Stolen",
        })).Code);
        Assert.Equal("not_owner", Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new TagSaveRequest
        {
            PlayerId = other.PlayerId,
            SaveId = "manual-slot",
            Tag = "stolen",
        })).Code);
        Assert.Equal("not_owner", Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new DuplicateSaveRequest
        {
            PlayerId = other.PlayerId,
            SaveId = "manual-slot",
        })).Code);

        // Active slots cannot be duplicated while bound to a live session.
        Assert.Equal("save_in_use", Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new DuplicateSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
        })).Code);

        var left = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(left.SessionEnded);

        // Duplicate copies metadata, defaults the copy name, marks it Manual, and is loadable.
        var duplicatedManual = Assert.IsType<SaveSlotOperationResponse>(await this.runtime.HandleAsync(new DuplicateSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "manual-slot",
        }));
        Assert.True(duplicatedManual.Success);
        Assert.NotNull(duplicatedManual.Slot);
        Assert.NotEqual("manual-slot", duplicatedManual.Slot!.SaveId);
        Assert.Equal("Copy of Active Manual Run", duplicatedManual.Slot.DisplayName);
        Assert.Equal("weekly", duplicatedManual.Slot.Tag);
        Assert.False(duplicatedManual.Slot.LastSaveWasAutosave);
        Assert.Equal("watchtower-frontier", duplicatedManual.Slot.CampaignId);
        Assert.Equal("watchtower-village", duplicatedManual.Slot.SceneId);
        Assert.Equal(3, duplicatedManual.Saves.Length);

        var duplicatedAuto = Assert.IsType<SaveSlotOperationResponse>(await this.runtime.HandleAsync(new DuplicateSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
        }));
        Assert.True(duplicatedAuto.Success);
        Assert.Equal("Copy of Autosaved Run", duplicatedAuto.Slot!.DisplayName);
        Assert.False(duplicatedAuto.Slot.LastSaveWasAutosave);
        Assert.Null(duplicatedAuto.Slot.Tag);

        var restored = Assert.IsType<GameRestoredEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = duplicatedManual.Slot.SaveId,
        }));
        Assert.Equal(duplicatedManual.Slot.SaveId, restored.SaveId);
        var restoredSnapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = owner.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Single(restoredSnapshot.ActiveParty);
        Assert.Equal("Aria", restoredSnapshot.ActiveParty[0].Name);
        Assert.Equal("not_found", Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new DuplicateSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "missing-slot",
        })).Code);
    }

    [Fact]
    public async Task LeaveWithoutSaving_DiscardsPendingAutosave_ButNormalLeaveFlushes()
    {
        var owner = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "skipsaveowner",
            Password = "secret",
        }));
        var character = await this.CreateCharacterAsync(owner.PlayerId, "Bran");
        var started = await this.StartSoloSessionAsync(owner, character.Id);
        var session = this.runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);

        await session.TriggerAutosaveAsync();
        var baseline = await this.runtime.SaveManager.LoadAsync(started.SaveId);
        Assert.True(baseline.Success, baseline.Error);
        var baselineSeconds = baseline.State!.Clock.ElapsedSeconds;
        session.SetState(session.State with { Clock = new GameClock(baselineSeconds + 3600) });
        Assert.True(session.Autosave.HasPending);

        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
            SkipSave = true,
        }));
        Assert.True(leave.Success);
        Assert.True(leave.SessionEnded);
        Assert.DoesNotContain(this.runtime.Sessions.Values, candidate => candidate.State.GameId == started.GameId);

        var afterSkip = await this.runtime.SaveManager.LoadAsync(started.SaveId);
        Assert.True(afterSkip.Success, afterSkip.Error);
        Assert.Equal(baselineSeconds, afterSkip.State!.Clock.ElapsedSeconds);

        var owner2 = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "saveonleaveowner",
            Password = "secret",
        }));
        var character2 = await this.CreateCharacterAsync(owner2.PlayerId, "Cora");
        var started2 = await this.StartSoloSessionAsync(owner2, character2.Id);
        var session2 = this.runtime.Sessions.Values.Single(s => s.State.GameId == started2.GameId);
        await session2.TriggerAutosaveAsync();
        var baseline2 = await this.runtime.SaveManager.LoadAsync(started2.SaveId);
        Assert.True(baseline2.Success, baseline2.Error);
        var baseline2Seconds = baseline2.State!.Clock.ElapsedSeconds;
        session2.SetState(session2.State with { Clock = new GameClock(baseline2Seconds + 1800) });
        var normalLeave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = owner2.PlayerId,
            GameId = started2.GameId,
        }));
        Assert.True(normalLeave.SessionEnded);
        var afterNormal = await this.runtime.SaveManager.LoadAsync(started2.SaveId);
        Assert.True(afterNormal.Success, afterNormal.Error);
        Assert.Equal(baseline2Seconds + 1800, afterNormal.State!.Clock.ElapsedSeconds);
    }

    private async Task<Character> CreateCharacterAsync(Guid ownerId, string name)
    {
        var service = new CharacterCreationService(this.runtime.ContentLoader, new GameState(Guid.NewGuid(), new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()), new Dictionary<Guid, Character>(), GameClock.Zero, RngState.Create(42), null, WorldState: new WorldState(), Timestamp: DateTime.UtcNow));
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
        var created = await this.runtime.Vault.CreateAsync(ownerId, built);
        Assert.True(created.Success, created.Error);
        return created.Character!;
    }

    private async Task<LobbyStartedEvent> StartSoloSessionAsync(CreateProfileResponse profile, Guid characterId)
    {
        var created = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "Save Experience",
                Visibility = 2,
                MaxPlayers = 1,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = "watchtower-frontier",
                },
            },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            LobbyId = created.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = characterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest
        {
            LobbyId = created.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
            Ready = true,
        }));
        return Assert.IsType<LobbyStartedEvent>(await this.runtime.HandleAsync(new StartLobbyRequest
        {
            LobbyId = created.Lobby.LobbyId,
            PlayerId = profile.PlayerId,
        }));
    }

    private static string FindContentRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            var candidate = Path.Combine(directory.FullName, "Content");
            if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "Schemas")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Content directory.");
    }
}

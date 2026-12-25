namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class LevelUpServiceTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public LevelUpServiceTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-levelup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        this.runtime = new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"));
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
    public async Task ServerLevelUpHandlers_PreviewIsNonMutatingAndCommitIsAtomic()
    {
        var profile = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "levelupwizard",
            Password = "secret",
        }));
        var wizard = await this.CreateVaultWizardAsync(profile.PlayerId, "Elara");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Level Up Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village" },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = wizard.Id,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await this.runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { wizard.Id },
        }));
        var session = this.runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var actorId = session.State.Party.Active[0].CharacterId;
        var actor = session.State.Characters[actorId];
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters)
                {
                    [actorId] = actor with { Progression = actor.Progression with { ExperiencePoints = 300 } },
                },
                Rng = RngState.Create(777),
            },
            markDirty: false);
        var rngCounter = session.State.Rng.Counter;
        var preparedBefore = actor.Spellcasting.PreparedSpells.ToArray();
        var slotsBefore = new Dictionary<int, int>(actor.Spellcasting.SlotsRemaining);

        var optionsResponse = await this.runtime.HandleAsync(new GetLevelUpOptionsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        });
        Assert.True(optionsResponse is LevelUpOptionsResponse, (optionsResponse as LobbyErrorEvent)?.Message ?? optionsResponse?.GetType().Name);
        var options = (LevelUpOptionsResponse)optionsResponse!;
        Assert.Equal("Elara", options.CharacterName);
        Assert.Equal("wizard", options.ClassId);
        Assert.Equal(1, options.CurrentLevel);
        Assert.Equal(2, options.NextLevel);
        var scholar = Assert.Single(options.PendingGroups, g => g.Key == "class:wizard:scholar-2");
        Assert.Equal((int)Engine.Protocol.LevelUpChoiceKind.FeatureChoice, scholar.Kind);
        Assert.All(scholar.Options, option => Assert.Contains(option.Id, new[] { "arcana", "history" }));
        var spellbook = Assert.Single(options.PendingGroups, g => g.Key == "spellbook");
        Assert.Equal(2, spellbook.MinPicks);
        Assert.Contains(options.PendingGroups, g => g.Key == "prepared-spells");

        var partial = Assert.IsType<LevelUpPreviewResponse>(await this.runtime.HandleAsync(new PreviewLevelUpRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = new LevelUpSelectionMessage { HitPointGainMode = 0 },
        }));
        Assert.False(partial.CanCommit);
        Assert.Empty(partial.Errors);
        Assert.Contains(partial.PendingGroups, g => g.Key == "class:wizard:scholar-2");
        Assert.Equal(actor.MaxHp, partial.Preview.MaxHpBefore);
        Assert.True(partial.Preview.MaxHpAfterMin > actor.MaxHp);
        Assert.Empty(partial.Preview.ChosenFeatures);

        var invalidScholar = Assert.IsType<LevelUpPreviewResponse>(await this.runtime.HandleAsync(new PreviewLevelUpRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = new LevelUpSelectionMessage
            {
                HitPointGainMode = 0,
                FeatureChoices = new Dictionary<string, string[]> { [scholar.Key] = new[] { "athletics" } },
            },
        }));
        Assert.False(invalidScholar.CanCommit);
        Assert.Contains(invalidScholar.Errors, e => e.Code == "invalid_choice_option" && e.GroupKey == scholar.Key);

        var existingBook = actor.Spellcasting.Spellbook.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var bookPicks = spellbook.Options
            .Where(o => !existingBook.Contains(o.Id))
            .Take(2)
            .Select(o => o.Id)
            .ToArray();
        var scholarPick = scholar.Options[0].Id;
        var afterBook = Assert.IsType<LevelUpPreviewResponse>(await this.runtime.HandleAsync(new PreviewLevelUpRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = new LevelUpSelectionMessage
            {
                HitPointGainMode = 0,
                FeatureChoices = new Dictionary<string, string[]> { [scholar.Key] = new[] { scholarPick } },
                SpellbookChoices = bookPicks,
            },
        }));
        Assert.False(afterBook.CanCommit);
        Assert.Empty(afterBook.Errors);
        var prepared = Assert.Single(afterBook.PendingGroups);
        Assert.Equal("prepared-spells", prepared.Key);
        var preparedPick = prepared.Options[0].Id;
        var completeSelection = new LevelUpSelectionMessage
        {
            HitPointGainMode = 0,
            FeatureChoices = new Dictionary<string, string[]> { [scholar.Key] = new[] { scholarPick } },
            SpellbookChoices = bookPicks,
            PreparedSpellChoices = new[] { preparedPick },
        };
        var complete = Assert.IsType<LevelUpPreviewResponse>(await this.runtime.HandleAsync(new PreviewLevelUpRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = completeSelection,
        }));
        Assert.True(complete.CanCommit, string.Join("; ", complete.Errors.Select(e => e.Message)));
        Assert.Empty(complete.PendingGroups);
        Assert.Empty(complete.Errors);
        Assert.Single(complete.Preview.ChosenFeatures);
        Assert.True(complete.Preview.ChosenFeatures[0].GrantsExpertise);
        Assert.Equal(2, complete.Preview.NewSpellbookSpellNames.Length);
        Assert.Single(complete.Preview.NewPreparedSpellNames);
        Assert.True(complete.Preview.SpellSlotsAfter[1] > complete.Preview.SpellSlotsBefore.GetValueOrDefault(1));

        // Preview must not mutate state or RNG.
        Assert.Equal(1, session.State.Characters[actorId].Level);
        Assert.Equal(rngCounter, session.State.Rng.Counter);
        Assert.Equal(preparedBefore, session.State.Characters[actorId].Spellcasting.PreparedSpells);
        Assert.Equal(slotsBefore, session.State.Characters[actorId].Spellcasting.SlotsRemaining);

        var incompleteCommit = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new LevelUpCharacterRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = new LevelUpSelectionMessage { HitPointGainMode = 0 },
        }));
        Assert.False(incompleteCommit.Success);
        Assert.Equal(1, session.State.Characters[actorId].Level);
        Assert.Equal(1, ProgressionRules.GetPendingLevelUps(session.State.Characters[actorId].Progression));

        var unknownAbility = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new PreviewLevelUpRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = new LevelUpSelectionMessage
            {
                HitPointGainMode = 0,
                AbilityScoreIncreases = new Dictionary<string, int> { ["Luck"] = 2 },
            },
        }));
        Assert.Equal("invalid_level_up_selection", unknownAbility.Code);

        var committed = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new LevelUpCharacterRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Selection = completeSelection,
        }));
        Assert.True(committed.Success, committed.Message);
        Assert.Equal(2, committed.Snapshot.ActiveParty[0].Level);
        Assert.Contains("Spellbook:", committed.Message, StringComparison.Ordinal);
        var detail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            CharacterId = actorId,
        }));
        Assert.Equal(2, detail.Level);
        Assert.Contains(scholarPick, detail.ExpertiseSkills);
        Assert.Contains(detail.Features, f => f.Id == "scholar-2" && f.Description.Contains("(Expertise)", StringComparison.Ordinal));
        Assert.Equal(5, detail.PreparedSpells.Length);
        Assert.Equal(8, detail.Spellbook.Length);
        Assert.Equal(3, detail.SpellSlots[1]);
        Assert.Equal(0, detail.PendingLevelUps);

        var unavailable = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GetLevelUpOptionsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal("level_up_unavailable", unavailable.Code);
        await session.ShutdownAsync();
    }

    private async Task<Character> CreateVaultWizardAsync(Guid ownerId, string name)
    {
        var service = new CharacterCreationService(
            this.runtime.ContentLoader,
            new GameState(Guid.NewGuid(), new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()), new Dictionary<Guid, Character>(), GameClock.Zero, RngState.Create(42), null, WorldState: new WorldState(), Timestamp: DateTime.UtcNow));
        await service.StartCreationAsync(ownerId);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "wizard"))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { "arcana", "history" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"))).Success);
        Assert.True((await service.SubmitChoiceAsync(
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
                BackgroundIncreases: new Dictionary<Ability, int> { [Ability.Strength] = 2, [Ability.Constitution] = 1 }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { "survival" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }))).Success);
        var spells = await service.SubmitChoiceAsync(
            ownerId,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "acid-splash", "chill-touch", "dancing-lights" },
                PreparedSpells: new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
                Spellbook: new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" },
                Invocations: Array.Empty<string>()));
        Assert.True(spells.Success, spells.Error?.Message);
        var review = await service.SubmitChoiceAsync(ownerId, new CreationChoice(CreationChoiceKind.SetName, Id: name, SecondaryId: "LawfulGood"));
        Assert.True(review.Success, review.Error?.Message);
        var final = await service.FinalizeAsync(ownerId);
        Assert.True(final.Success, final.Error?.Message);
        var built = service.State.Characters.Values.Single();
        var created = await this.runtime.Vault.CreateAsync(ownerId, built);
        Assert.True(created.Success, created.Error);
        return created.Character!;
    }
}

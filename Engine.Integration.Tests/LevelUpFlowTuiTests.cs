namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using UI.TUI;
using Xunit;

public sealed class LevelUpFlowTuiTests : IDisposable
{
    private readonly string tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-leveluptui-" + Guid.NewGuid().ToString("N"));

    public LevelUpFlowTuiTests()
    {
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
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
    public async Task TuiLevelUpWizard_FighterSubclassAndAsiMilestonesThroughRealServer()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-fighter"),
            Path.Combine(this.tempDirectory, "profiles-fighter.db"),
            rng: RngState.Create(2024));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "levelfighter", Password = "secret" }));
        var created = await CreateCharacterAsync(client, profile.PlayerId, "fighter", "Bram");
        var started = await StartSoloSessionAsync(client, profile, created.CharacterId);
        var gameId = started.GameId;
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var actorId = session.State.Party.Active[0].CharacterId;
        BoostExperience(session, actorId, 2700);
        var transport = new ClientLevelUpTransport(client);

        // Cancel/back at Level 1->2 leaves the character unchanged.
        var cancelController = new LevelUpFlowController(profile.PlayerId, gameId, transport);
        Assert.True(await cancelController.StartAsync());
        Assert.Equal(LevelUpFlowPhase.Choosing, cancelController.Phase);
        Assert.Equal("hit-points", cancelController.CurrentGroup!.Key);
        Assert.True(await cancelController.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal(LevelUpFlowPhase.Confirm, cancelController.Phase);
        Assert.True(await cancelController.BackAsync());
        Assert.Equal(LevelUpFlowPhase.Choosing, cancelController.Phase);
        Assert.Equal("hit-points", cancelController.CurrentGroup!.Key);
        Assert.Null(cancelController.Draft.HitPointGainMode);
        cancelController.Cancel();
        Assert.Equal(LevelUpFlowPhase.Cancelled, cancelController.Phase);
        var stillLevelOne = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest { PlayerId = profile.PlayerId, GameId = gameId }));
        Assert.Equal(1, stillLevelOne.ActiveParty[0].Level);
        Assert.Equal(3, stillLevelOne.ActiveParty[0].PendingLevelUps);

        // Level 1 -> 2.
        var levelTwoController = new LevelUpFlowController(profile.PlayerId, gameId, transport);
        Assert.True(await levelTwoController.StartAsync());
        Assert.Equal(1, levelTwoController.Options!.CurrentLevel);
        Assert.Equal(2, levelTwoController.Options.NextLevel);
        Assert.Equal("hit-points", levelTwoController.CurrentGroup!.Key);
        Assert.True(await levelTwoController.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal(LevelUpFlowPhase.Confirm, levelTwoController.Phase);
        Assert.Equal(levelTwoController.Preview!.Preview.MaxHpAfterMin, levelTwoController.Preview.Preview.MaxHpAfterMax);
        Assert.True(await levelTwoController.ConfirmAsync(), levelTwoController.CommitFailureMessage);
        Assert.Equal(LevelUpFlowPhase.Completed, levelTwoController.Phase);
        Assert.Equal(2, levelTwoController.CommitSnapshot!.ActiveParty[0].Level);

        // Level 2 -> 3 requires subclass (subclass step -> back -> re-answer -> confirm).
        var levelThreeController = new LevelUpFlowController(profile.PlayerId, gameId, transport);
        Assert.True(await levelThreeController.StartAsync());
        Assert.Equal(2, levelThreeController.Options!.CurrentLevel);
        Assert.Equal("hit-points", levelThreeController.CurrentGroup!.Key);
        Assert.True(await levelThreeController.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal("subclass", levelThreeController.CurrentGroup!.Key);
        Assert.Contains(levelThreeController.CurrentGroup.Options, o => o.Id == "champion" && o.Label == "Champion");
        Assert.True(await levelThreeController.BackAsync());
        Assert.Equal("hit-points", levelThreeController.CurrentGroup!.Key);
        Assert.Null(levelThreeController.Draft.HitPointGainMode);
        Assert.True(await levelThreeController.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.True(await levelThreeController.ApplyCurrentGroupAsync(new LevelUpStepChoice(SubclassId: "champion")));
        Assert.Equal(LevelUpFlowPhase.Confirm, levelThreeController.Phase);
        Assert.Equal("Champion", levelThreeController.Preview!.Preview.SubclassName);
        Assert.Contains("Improved Critical", levelThreeController.Preview.Preview.NewFeatureNames);
        Assert.True(await levelThreeController.ConfirmAsync(), levelThreeController.CommitFailureMessage);
        Assert.Equal(3, levelThreeController.CommitSnapshot!.ActiveParty[0].Level);

        // Level 3 -> 4 requires ASI/feat; invalid ASI allocation returns structured errors and can be corrected.
        var levelFourController = new LevelUpFlowController(profile.PlayerId, gameId, transport);
        Assert.True(await levelFourController.StartAsync());
        Assert.Equal(3, levelFourController.Options!.CurrentLevel);
        Assert.True(await levelFourController.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal("asi-or-feat", levelFourController.CurrentGroup!.Key);
        Assert.Contains(levelFourController.CurrentGroup.Options, o => o.Id == "asi");
        Assert.Contains(levelFourController.CurrentGroup.Options, o => o.Id == "grappler");
        Assert.True(await levelFourController.ApplyCurrentGroupAsync(new LevelUpStepChoice(AbilityScoreIncreases: new Dictionary<string, int> { ["Strength"] = 1 })));
        Assert.Equal(LevelUpFlowPhase.Choosing, levelFourController.Phase);
        Assert.Equal("asi-or-feat", levelFourController.CurrentGroup!.Key);
        Assert.Contains(levelFourController.Errors, e => e.Code == "invalid_asi" && e.GroupKey == "asi-or-feat");
        var previewBeforeValid = await client.SendAsync(new PreviewLevelUpRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            Selection = new LevelUpSelectionMessage
            {
                HitPointGainMode = 0,
                AbilityScoreIncreases = new Dictionary<string, int> { ["Constitution"] = 2 },
            },
        });
        var validPreview = Assert.IsType<LevelUpPreviewResponse>(previewBeforeValid);
        Assert.True(validPreview.CanCommit);
        Assert.Equal(validPreview.Preview.AbilityScoresBefore["Constitution"] + 2, validPreview.Preview.AbilityScoresAfter["Constitution"]);
        Assert.True(await levelFourController.ApplyCurrentGroupAsync(new LevelUpStepChoice(AbilityScoreIncreases: new Dictionary<string, int> { ["Constitution"] = 2 })));
        Assert.Equal(LevelUpFlowPhase.Confirm, levelFourController.Phase);
        Assert.Equal("Champion", levelFourController.Preview!.Preview.SubclassName);
        Assert.Empty(levelFourController.Preview.Preview.ChosenFeatures);
        Assert.True(await levelFourController.ConfirmAsync(), levelFourController.CommitFailureMessage);
        Assert.Equal(4, levelFourController.CommitSnapshot!.ActiveParty[0].Level);

        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            CharacterId = actorId,
        }));
        Assert.Equal(4, detail.Level);
        Assert.Equal(16, detail.AbilityScores["Constitution"]);
        Assert.Equal(0, detail.PendingLevelUps);
        Assert.Contains(detail.Features, f => f.Id == "improved-critical" && f.Name == "Improved Critical");
        Assert.Contains(detail.Features, f => f.Id == "remarkable-athlete");
    }

    [Fact]
    public async Task TuiLevelUpWizard_WizardL2SpellAndExpertiseChoicesThroughRealServer()
    {
        var contentRoot = FindContentRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            Path.Combine(this.tempDirectory, "saves-wizard"),
            Path.Combine(this.tempDirectory, "profiles-wizard.db"),
            rng: RngState.Create(3033));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "levelwizard", Password = "secret" }));
        var created = await CreateCharacterAsync(client, profile.PlayerId, "wizard", "Elara");
        var started = await StartSoloSessionAsync(client, profile, created.CharacterId);
        var gameId = started.GameId;
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var actorId = session.State.Party.Active[0].CharacterId;
        BoostExperience(session, actorId, 300);
        var controller = new LevelUpFlowController(profile.PlayerId, gameId, new ClientLevelUpTransport(client));

        Assert.True(await controller.StartAsync());
        Assert.Equal(1, controller.Options!.CurrentLevel);
        Assert.Equal(2, controller.Options.NextLevel);
        Assert.Contains(controller.Options.PendingGroups, g => g.Key == "hit-points");
        Assert.DoesNotContain(controller.Options.PendingGroups, g => g.Key == "cantrips");

        Assert.Equal("hit-points", controller.CurrentGroup!.Key);
        Assert.True(await controller.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal("class:wizard:scholar-2", controller.CurrentGroup!.Key);
        var scholarOptions = controller.CurrentGroup.Options;
        Assert.All(scholarOptions, o => Assert.Contains(o.Id, new[] { "arcana", "history" }));
        var scholarPick = scholarOptions[0].Id;
        Assert.True(await controller.ApplyCurrentGroupAsync(new LevelUpStepChoice(FeatureChoices: new[] { scholarPick })));
        Assert.Equal("spellbook", controller.CurrentGroup!.Key);
        var spellbookGroup = controller.CurrentGroup;
        Assert.Equal(2, spellbookGroup.MinPicks);
        var bookPicks = spellbookGroup.Options.Take(2).Select(o => o.Id).ToArray();
        Assert.True(await controller.ApplyCurrentGroupAsync(new LevelUpStepChoice(Spellbook: bookPicks)));
        Assert.Equal("prepared-spells", controller.CurrentGroup!.Key);
        var preparedGroup = controller.CurrentGroup;
        Assert.True(preparedGroup.MinPicks >= 1);
        var preparedPick = preparedGroup.Options[0].Id;
        Assert.True(await controller.ApplyCurrentGroupAsync(new LevelUpStepChoice(PreparedSpells: new[] { preparedPick })));
        Assert.Equal(LevelUpFlowPhase.Confirm, controller.Phase);
        var preview = controller.Preview!.Preview;
        Assert.Single(preview.ChosenFeatures);
        Assert.True(preview.ChosenFeatures[0].GrantsExpertise);
        Assert.Equal(scholarPick, preview.ChosenFeatures[0].OptionId);
        Assert.Equal(2, preview.NewSpellbookSpellNames.Length);
        Assert.Single(preview.NewPreparedSpellNames);
        Assert.Equal(2, preview.MaxSpellSlotsBefore[1]);
        Assert.Equal(3, preview.MaxSpellSlotsAfter[1]);
        Assert.True(preview.SpellSlotsAfter[1] > preview.SpellSlotsBefore[1]);
        Assert.True(await controller.ConfirmAsync(), controller.CommitFailureMessage);
        Assert.Equal(LevelUpFlowPhase.Completed, controller.Phase);
        Assert.Equal(2, controller.CommitSnapshot!.ActiveParty[0].Level);
        Assert.Contains("Spellbook:", controller.CommitMessage, StringComparison.Ordinal);

        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            CharacterId = actorId,
        }));
        Assert.Equal(2, detail.Level);
        Assert.Contains(scholarPick, detail.ExpertiseSkills);
        Assert.Contains(detail.Features, f => f.Id == "scholar-2" && f.Description.Contains("(Expertise)", StringComparison.Ordinal));
        Assert.Equal(5, detail.PreparedSpells.Length);
        Assert.Equal(8, detail.Spellbook.Length);
        Assert.Equal(3, detail.SpellSlots[1]);
        Assert.Equal(0, detail.PendingLevelUps);
    }

    [Fact]
    public async Task LevelUpFlowController_CommitFailurePreservesDraftForRetryAndBack()
    {
        var transport = new FakeLevelUpTransport();
        var controller = new LevelUpFlowController(Guid.NewGuid(), Guid.NewGuid(), transport);
        Assert.True(await controller.StartAsync());
        Assert.Equal("hit-points", controller.CurrentGroup!.Key);
        Assert.True(await controller.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal(LevelUpFlowPhase.Confirm, controller.Phase);
        Assert.False(await controller.ConfirmAsync());
        Assert.Equal("simulated failure", controller.CommitFailureMessage);
        Assert.Equal(LevelUpFlowPhase.Confirm, controller.Phase);
        Assert.Equal(0, controller.Draft.HitPointGainMode);
        Assert.True(await controller.BackAsync());
        Assert.Equal(LevelUpFlowPhase.Choosing, controller.Phase);
        Assert.Equal("hit-points", controller.CurrentGroup!.Key);
        Assert.Null(controller.CommitFailureMessage);
        Assert.True(await controller.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.False(await controller.ConfirmAsync());
        Assert.True(await controller.ConfirmAsync());
        Assert.Equal(LevelUpFlowPhase.Completed, controller.Phase);
        Assert.Equal(3, transport.CommitCalls);
    }

    private static async Task<CharacterCreatedMessage> CreateCharacterAsync(GameServerClient client, Guid playerId, string classId, string name)
    {
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = playerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 1, Id = classId }));
        var skills = classId == "wizard" ? new[] { "arcana", "history" } : new[] { "athletics", "perception" };
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 2, Ids = skills }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 3, Id = "human" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int>
            {
                ["Strength"] = 15,
                ["Dexterity"] = 14,
                ["Constitution"] = 13,
                ["Intelligence"] = 12,
                ["Wisdom"] = 10,
                ["Charisma"] = 8,
            },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        var afterTool = await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } });
        Assert.IsType<CreationStepResponse>(afterTool);
        if (classId == "fighter")
        {
            Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
            Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        }
        else if (classId == "wizard")
        {
            var spells = await client.SendAsync(new CreationChoiceRequest
            {
                PlayerId = playerId,
                Kind = 7,
                Cantrips = new[] { "acid-splash", "chill-touch", "dancing-lights" },
                PreparedSpells = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
                Spellbook = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" },
            });
            Assert.IsType<CreationStepResponse>(spells);
        }

        return Assert.IsType<CharacterCreatedMessage>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 0,
            CharacterName = name,
            Id = name,
            SecondaryId = "LawfulGood",
        }));
    }

    private static async Task<LobbyStartedEvent> StartSoloSessionAsync(GameServerClient client, CreateProfileResponse profile, Guid characterId)
    {
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Level Up TUI", SceneId = "watchtower-village" },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = characterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        return Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { characterId },
        }));
    }

    private static void BoostExperience(GameSession session, Guid characterId, int amount)
    {
        var actor = session.State.Characters[characterId];
        var updated = actor with { Progression = ProgressionRules.AwardExperience(actor.Progression, amount).Progression };
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters) { [characterId] = updated },
            },
            markDirty: false);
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

    private sealed class FakeLevelUpTransport : ILevelUpTransport
    {
        private int failuresRemaining = 2;

        public int CommitCalls { get; private set; }

        public Task<object> GetOptionsAsync(Guid playerId, Guid gameId)
            => Task.FromResult<object>(new LevelUpOptionsResponse
            {
                CharacterId = Guid.NewGuid(),
                CharacterName = "Fake",
                ClassId = "fighter",
                ClassName = "Fighter",
                CurrentLevel = 1,
                NextLevel = 2,
                PendingLevelUps = 1,
                HitDie = 10,
                FixedAverageHpGain = 7,
                MinRolledHpGain = 2,
                MaxRolledHpGain = 11,
                AbilityOptions = new[] { new LevelUpAbilityOptionMessage { Ability = "Strength", CurrentScore = 15 } },
            });

        public Task<object> PreviewAsync(Guid playerId, Guid gameId, LevelUpSelectionMessage selection)
        {
            var hasHp = selection.HitPointGainMode is not null;
            return Task.FromResult<object>(new LevelUpPreviewResponse
            {
                CanCommit = hasHp,
                PendingGroups = hasHp
                    ? Array.Empty<LevelUpChoiceGroupMessage>()
                    : new[]
                    {
                        new LevelUpChoiceGroupMessage
                        {
                            Key = "hit-points",
                            Kind = (int)Engine.Protocol.LevelUpChoiceKind.HitPointGain,
                            Title = "Hit Point Gain Method",
                            Prompt = "Choose how to determine Hit Point gain.",
                            MinPicks = 1,
                            MaxPicks = 1,
                            Options = new[]
                            {
                                new LevelUpChoiceOptionMessage { Id = "fixed", Label = "Fixed Average HP", Description = "Fixed." },
                                new LevelUpChoiceOptionMessage { Id = "rolled", Label = "Roll Hit Die", Description = "Rolled." },
                            },
                        },
                    },
                Errors = Array.Empty<LevelUpValidationErrorMessage>(),
                Preview = new LevelUpPreviewMessage
                {
                    MaxHpBefore = 10,
                    MaxHpAfterMin = 17,
                    MaxHpAfterMax = 17,
                    HpGainMin = 7,
                    HpGainMax = 7,
                },
            });
        }

        public Task<object> CommitAsync(Guid playerId, Guid gameId, LevelUpSelectionMessage selection)
        {
            this.CommitCalls++;
            if (this.failuresRemaining > 0)
            {
                this.failuresRemaining--;
                return Task.FromResult<object>(new GameActionResponse { Success = false, Message = "simulated failure", Snapshot = new GameSnapshotResponse { GameId = gameId } });
            }

            return Task.FromResult<object>(new GameActionResponse { Success = true, Message = "Fake reached Level 2!", Snapshot = new GameSnapshotResponse { GameId = gameId } });
        }
    }
}

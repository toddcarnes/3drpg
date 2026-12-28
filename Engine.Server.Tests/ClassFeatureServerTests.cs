namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

/// <summary>Server/integration regression tests for class feature runtime and pickpocketing (#210).</summary>
public sealed class ClassFeatureServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public ClassFeatureServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-classfeature-server-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        this.runtime = new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            rng: RngState.Create(777));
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
    public async Task Pickpocketing_TransfersMerchantLoot_AndFailureCreatesCrimeConsequence()
    {
        var started = await this.StartSessionAsync("PickpocketHero");
        var content = await this.runtime.ContentLoader.LoadAsync();
        var session = started.Session;
        UpdateCharacter(session, started.CharacterId, character =>
        {
            var grants = character.ProficiencyGrants
                .Append(new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.SleightOfHand, "test"))
                .Append(new ProficiencyGrant(ProficiencyKind.Skill, SkillIds.SleightOfHand, "test-expertise", GrantsExpertise: true))
                .ToArray();
            return character with
            {
                ClassId = "rogue",
                AbilityScores = new AbilityScores(18, 20, 12, 10, 10, 12),
                ProficiencyGrants = grants,
                Inventory = InventoryState.Empty,
                Progression = character.Progression with
                {
                    ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["rogue"] = 20 },
                    SubclassByClass = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["rogue"] = "thief" },
                },
            };
        });
        MoveCharacter(session, started.CharacterId, 3, 3);

        var options = Assert.IsType<PickpocketOptionsResponse>(await this.runtime.HandleAsync(new GetPickpocketOptionsRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        var merchant = Assert.Single(options.Targets, target => target.TargetId == "watchtower-quartermaster");
        Assert.True(merchant.Copper > 0);
        Assert.NotEmpty(merchant.Items);

        var initialCopper = session.State.Characters[started.CharacterId].Inventory.Currency.TotalCopper;
        var pickpocket = Assert.IsType<PickpocketActionResponse>(await this.runtime.HandleAsync(new ExplorationPickpocketRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            TargetId = merchant.TargetId,
            CurrencyCopper = 10,
        }));
        Assert.True(pickpocket.Success, pickpocket.Message);
        Assert.False(pickpocket.Detected);
        Assert.Equal(10, pickpocket.TransferredCurrencyCopper);
        Assert.NotNull(pickpocket.Snapshot);
        Assert.Equal(initialCopper + 10, session.State.Characters[started.CharacterId].Inventory.Currency.TotalCopper);
        var afterOptions = Assert.IsType<PickpocketOptionsResponse>(await this.runtime.HandleAsync(new GetPickpocketOptionsRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(merchant.Copper - 10, Assert.Single(afterOptions.Targets, target => target.TargetId == merchant.TargetId).Copper);

        // Force a deterministic Sleight of Hand failure with a low-level unproficient character.
        var lowCharacter = session.State.Characters[started.CharacterId] with
        {
            AbilityScores = new AbilityScores(18, 8, 8, 8, 8, 8),
            ProficiencyGrants = Array.Empty<ProficiencyGrant>(),
            Inventory = InventoryState.Empty,
            Progression = session.State.Characters[started.CharacterId].Progression with
            {
                ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["rogue"] = 1 },
            },
        };
        ulong failureSeed = 1;
        for (; failureSeed < 500; failureSeed++)
        {
            var check = SkillRules.RollSkillCheck(
                ClassFeatureRules.CreateCheckContext(lowCharacter, content),
                SkillIds.SleightOfHand,
                12,
                CharacterEffectRules.GetCheckModifiers(lowCharacter, content, SkillIds.SleightOfHand, Ability.Dexterity),
                RngState.Create(failureSeed),
                Ability.Dexterity);
            if (!check.Success)
            {
                break;
            }
        }

        UpdateCharacter(session, started.CharacterId, _ => lowCharacter);
        session.SetState(session.State with { Rng = RngState.Create(failureSeed) }, markDirty: false);
        var failed = Assert.IsType<PickpocketActionResponse>(await this.runtime.HandleAsync(new ExplorationPickpocketRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            TargetId = merchant.TargetId,
            CurrencyCopper = 1,
        }));
        Assert.False(failed.Success);
        Assert.True(failed.Detected);
        Assert.Contains("Crime reported", failed.Message, StringComparison.OrdinalIgnoreCase);
        var bounty = Assert.IsType<FactionsAndBountyResponse>(await this.runtime.HandleAsync(new GetFactionsAndBountyRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(bounty.Jurisdictions, jurisdiction => jurisdiction.Heat > 0 && jurisdiction.BountyCopper > 0);
        await started.Session.ShutdownAsync();
    }

    [Fact]
    public async Task UseClassFeature_ExplorationHealsAndExposesClassFeatureActionsInCharacterDetail()
    {
        var started = await this.StartSessionAsync("FeatureHero");
        var session = started.Session;
        UpdateCharacter(session, started.CharacterId, character =>
        {
            var rogue = character with
            {
                ClassId = "rogue",
                CurrentHp = 5,
                Progression = character.Progression with
                {
                    ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["fighter"] = 2 },
                },
            };
            return rogue;
        });

        var detail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(detail.ClassFeatures, feature => feature.Id == "second-wind-1" && feature.RemainingUses == 2);

        var result = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseClassFeatureRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
            FeatureId = "second-wind-1",
        }));
        Assert.True(result.Success, result.Message);
        Assert.True(session.State.Characters[started.CharacterId].CurrentHp > 5);
        var updatedDetail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = started.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Contains(updatedDetail.ClassFeatures, feature => feature.Id == "second-wind-1" && feature.RemainingUses == 1);
        await started.Session.ShutdownAsync();
    }

    [Fact]
    public void NewClassFeatureAndPickpocketProtocolMessages_RoundTrip()
    {
        var request = RoundTrip(new UseClassFeatureRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            FeatureId = "wild-shape-2",
            TargetId = Guid.NewGuid(),
            TargetIds = new[] { Guid.NewGuid() },
            OptionId = "wolf",
            SpellId = "cure-wounds",
            ItemId = "staff-of-healing",
            DamageType = "force",
            Ability = "Wisdom",
            Amount = 7,
            SlotLevels = new[] { 1, 2 },
            SkillId = SkillIds.SleightOfHand,
            ObjectId = "door-1",
        });
        Assert.Equal("wild-shape-2", request.FeatureId);
        Assert.Equal(7, request.Amount);
        Assert.Equal(new[] { 1, 2 }, request.SlotLevels);

        var pickpocket = RoundTrip(new ExplorationPickpocketRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            TargetId = "watchtower-quartermaster",
            ItemId = "potion-of-healing",
            Quantity = 2,
            CurrencyCopper = 15,
        });
        Assert.Equal("watchtower-quartermaster", pickpocket.TargetId);
        Assert.Equal(2, pickpocket.Quantity);
        Assert.Equal(15, pickpocket.CurrencyCopper);

        var response = RoundTrip(new PickpocketActionResponse
        {
            Success = true,
            Message = "Pickpocket succeeded.",
            Detected = false,
            CheckTotal = 18,
            Dc = 12,
            TransferredItemId = "potion-of-healing",
            TransferredQuantity = 1,
            TransferredCurrencyCopper = 5,
            TargetId = "npc-1",
        });
        Assert.True(response.Success);
        Assert.Equal(18, response.CheckTotal);
    }

    private static T RoundTrip<T>(T message)
    {
        var bytes = MessagePack.MessagePackSerializer.Serialize(message);
        var result = MessagePack.MessagePackSerializer.Deserialize<T>(bytes);
        Assert.NotNull(result);
        return result;
    }

    private async Task<StartedSession> StartSessionAsync(string username)
    {
        var profile = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = username + Guid.NewGuid().ToString("N")[..4],
            Password = "secret",
        }));
        var service = new CharacterCreationService(
            this.runtime.ContentLoader,
            new GameState(
                Guid.NewGuid(),
                new Party(Array.Empty<PartyMember>(), Array.Empty<PartyMember>()),
                new Dictionary<Guid, Character>(),
                GameClock.Zero,
                RngState.Create(42),
                null,
                WorldState: new WorldState(),
                Timestamp: DateTime.UtcNow));
        await service.StartCreationAsync(profile.PlayerId);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "fighter"))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { SkillIds.Athletics, SkillIds.Perception }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectBackground, Id: "soldier"))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectSpecies, Id: "human"))).Success);
        Assert.True((await service.SubmitChoiceAsync(
            profile.PlayerId,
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
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SetEquipment, ClassEquipmentOptionId: "a", BackgroundEquipmentOptionId: "a"))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { SkillIds.Survival }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:fighting-style-1", Ids: new[] { "defense" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "class:fighter:weapon-mastery-1", Ids: new[] { "greatsword", "flail", "javelin" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SetName, Id: "Hero", SecondaryId: "NeutralGood"))).Success);
        var final = await service.FinalizeAsync(profile.PlayerId);
        Assert.True(final.Success, final.Error?.Message);
        var created = await this.runtime.Vault.CreateAsync(profile.PlayerId, service.State.Characters.Values.Single());
        Assert.True(created.Success, created.Error);
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "Feature Table",
                WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" },
                SceneId = "watchtower-village",
            },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = created.Character!.Id,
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
            ActivePartyCharacterIds = new[] { created.Character.Id },
        }));
        var session = this.runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        var activeCharacterId = session.State.Party.Active[0].CharacterId;
        MoveCharacter(session, activeCharacterId, 2, 3);
        return new StartedSession(profile.PlayerId, started.GameId, session, activeCharacterId);
    }

    private static void UpdateCharacter(GameSession session, Guid characterId, Func<Character, Character> update)
    {
        var state = session.State;
        var characters = new Dictionary<Guid, Character>(state.Characters)
        {
            [characterId] = update(state.Characters[characterId]),
        };
        session.SetState(state with { Characters = characters }, markDirty: false);
    }

    private static void MoveCharacter(GameSession session, Guid characterId, int x, int y)
    {
        var state = session.State;
        var exploration = (state.Exploration ?? new ExplorationState { SceneId = "watchtower-village" }) with
        {
            Positions = new Dictionary<Guid, GridPosition> { [characterId] = new GridPosition(x, y) },
        };
        session.SetState(state with { Exploration = exploration }, markDirty: false);
    }

    private sealed record StartedSession(Guid PlayerId, Guid GameId, GameSession Session, Guid CharacterId);
}

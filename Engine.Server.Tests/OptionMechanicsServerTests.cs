namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class OptionMechanicsServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public OptionMechanicsServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-options-" + Guid.NewGuid().ToString("N"));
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
    public async Task ServerHandlers_ResolveMetamagicCastAndFeatureFreeCastPaths()
    {
        var content = await this.runtime.ContentLoader.LoadAsync();
        var (profile, gameId, session, actorId) = await this.StartSoloSessionAsync();

        // Metamagic through the combat spell-cast handler: Quickened Fireball spends 2 Sorcery Points and Bonus Action.
        var sorcerer = this.BuildSorcerer(content, actorId, profile.PlayerId);
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters) { [actorId] = sorcerer },
            },
            markDirty: false);
        var combatState = this.StartPlayerCombat(session.State, content, actorId);
        session.SetState(combatState, markDirty: false);
        var cast = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new CombatCastSpellRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SpellId = "fireball",
            OriginX = 2,
            OriginY = 0,
            OriginZ = 0,
            MetamagicOptions = new[] { "quickened-spell" },
        }));
        Assert.True(cast.Success, cast.Message);
        var updatedSorcerer = session.State.Characters[actorId];
        var sorceryPoints = ProgressionRules.GetFeatureResourceStates(updatedSorcerer, content).Single(r => r.FeatureId == "sorcery-points");
        Assert.Equal(3, sorceryPoints.RemainingUses);
        var actorCombatant = session.State.ActiveCombat?.Combatants.GetValueOrDefault(actorId);
        if (actorCombatant is not null)
        {
            Assert.Equal(0, session.State.ActiveCombat!.Allowances[actorId].BonusActions);
            Assert.True(session.State.ActiveCombat.Allowances[actorId].Actions >= 0);
        }

        // Exploration feature cast: Fiendish Vigor False Life uses innate cast and maximizes temporary HP.
        var warlock = this.BuildWarlock(content, actorId, profile.PlayerId, level: 5);
        session.SetState(
            session.State with
            {
                ActiveCombat = null,
                Characters = new Dictionary<Guid, Character>(session.State.Characters) { [actorId] = warlock },
            },
            markDirty: false);
        var slotsBeforeFalseLife = session.State.Characters[actorId].Spellcasting.SlotsRemaining.Values.Sum();
        var falseLife = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new CombatCastSpellRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SpellId = "false-life",
            UseFeatureCast = true,
        }));
        Assert.True(falseLife.Success, falseLife.Message);
        Assert.Equal(12, session.State.Characters[actorId].TemporaryHp);
        Assert.Equal(slotsBeforeFalseLife, session.State.Characters[actorId].Spellcasting.SlotsRemaining.Values.Sum());

        // Pact of the Blade activation and detail metadata are exposed over protocol.
        var bond = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseCharacterOptionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            OptionId = "pact-of-the-blade",
            ItemId = "mace",
            DamageType = "radiant",
        }));
        Assert.True(bond.Success, bond.Message);
        Assert.Equal("mace", session.State.Characters[actorId].OptionState.PactWeaponItemId);
        Assert.Equal("radiant", session.State.Characters[actorId].OptionState.PactWeaponDamageType);
        var detail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.Contains(detail.OptionActions, action => action.Id == "pact-of-the-blade" && action.Activation == "bonus-action");
        Assert.Contains(detail.OptionActions, action => action.Id == "eldritch-smite" && action.Resource == "pact-slot");
        Assert.Equal("Mace (radiant)", detail.ExtraSheetRows["Pact Weapon"]);
    }

    [Fact]
    public async Task ServerHandlers_RestSwapAndGiftOfProtectorsUpdateCanonicalState()
    {
        var content = await this.runtime.ContentLoader.LoadAsync();
        var (profile, gameId, session, actorId) = await this.StartSoloSessionAsync();
        var warlock = this.BuildWarlock(content, actorId, profile.PlayerId, level: 10);
        warlock = warlock with
        {
            Progression = warlock.Progression with
            {
                SubclassByClass = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["warlock"] = "fiend-patron" },
                FeatureChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["class:warlock:fiendish-resilience"] = new[] { "fire" },
                },
            },
            Spellcasting = warlock.Spellcasting with
            {
                KnownInvocations = new[] { "pact-of-the-tome", "gift-of-the-protectors" },
            },
        };
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters) { [actorId] = warlock },
                Rng = RngState.Create(33),
            },
            markDirty: false);

        var named = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new UseCharacterOptionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            OptionId = "gift-of-the-protectors",
            TargetIds = new[] { actorId },
        }));
        Assert.True(named.Success, named.Message);
        Assert.Equal(new[] { actorId }, session.State.Characters[actorId].OptionState.ProtectorWardIds);

        var detailBefore = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var resilienceGroup = Assert.Single(detailBefore.LongRestSwapGroups, group => group.Key == "class:warlock:fiendish-resilience");
        Assert.Contains(resilienceGroup.Options, option => option.Id == "cold");

        var rest = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = 1,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = actorId,
                    ChoiceUpdates = new Dictionary<string, string[]>
                    {
                        ["class:warlock:fiendish-resilience"] = new[] { "cold" },
                    },
                },
            },
        }));
        Assert.True(rest.Success, rest.Message);
        Assert.Equal("cold", session.State.Characters[actorId].Progression.FeatureChoices["class:warlock:fiendish-resilience"][0]);
        Assert.Contains("cold", CharacterEffectRules.Derive(session.State.Characters[actorId], content).Resistances);
    }

    private static Character CreateBaseCharacter(Guid id, Guid ownerId, string name)
        => new()
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            ClassId = "wizard",
            SpeciesId = "human",
            BackgroundId = "soldier",
            AbilityScores = AbilityScores.StandardArray,
            Progression = new ProgressionInputs
            {
                ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["wizard"] = 1 },
                HitPointGains = new[] { 6 },
            },
            CurrentHp = 20,
            MaxHp = 20,
        };

    private Character BuildSorcerer(GameContent content, Guid id, Guid ownerId)
    {
        var character = CreateBaseCharacter(id, ownerId, "Sorcerer") with
        {
            ClassId = "sorcerer",
            AbilityScores = new AbilityScores(8, 14, 14, 10, 10, 18),
            Progression = new ProgressionInputs
            {
                ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["sorcerer"] = 5 },
                HitPointGains = new[] { 6, 5, 5, 5, 5 },
                FeatureChoices = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["class:sorcerer:metamagic-2"] = new[] { "quickened-spell", "careful-spell", "transmuted-spell" },
                },
            },
            MaxHp = 32,
            CurrentHp = 32,
        };
        character = SpellRules.InitializeSpellcasting(
            character,
            content,
            "sorcerer",
            new[] { "fire-bolt", "shocking-grasp" },
            new[] { "fireball", "web", "hold-person", "burning-hands" });
        return character with { Inventory = InventoryRules.AddItem(character.Inventory, content.Items, "component-pouch").Inventory };
    }

    private Character BuildWarlock(GameContent content, Guid id, Guid ownerId, int level)
    {
        var character = CreateBaseCharacter(id, ownerId, "Warlock") with
        {
            ClassId = "warlock",
            AbilityScores = new AbilityScores(8, 14, 14, 10, 10, 18),
            Progression = new ProgressionInputs
            {
                ClassLevels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["warlock"] = level },
                HitPointGains = Enumerable.Range(0, level).Select(_ => level == 1 ? 8 : 6).ToArray(),
            },
            MaxHp = 12 + ((level - 1) * 8),
            CurrentHp = 12 + ((level - 1) * 8),
        };
        character = SpellRules.InitializeSpellcasting(character, content, "warlock", new[] { "eldritch-blast" }, Array.Empty<string>());
        character = character with
        {
            Spellcasting = character.Spellcasting with
            {
                KnownInvocations = new[] { "fiendish-vigor", "pact-of-the-blade", "eldritch-smite", "thirsting-blade" },
            },
            Inventory = InventoryRules.Equip(
                InventoryRules.AddItem(
                    InventoryRules.AddItem(character.Inventory, content.Items, "component-pouch").Inventory,
                    content.Items,
                    "mace").Inventory,
                content.Items,
                "mace#1",
                EquipmentSlot.MainHand),
        };
        return character;
    }

    private GameState StartPlayerCombat(GameState state, GameContent content, Guid actorId)
    {
        var start = CombatRules.StartCombat(
            state,
            content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(2, 0), HpOverride: 100) });
        Assert.True(start.Success, start.Error);
        var combat = start.Combat;
        var monsterId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        combat = combat.WithCombatant(combat.Combatants[actorId] with { Position = new GridPosition(0, 0) });
        var allowances = new Dictionary<Guid, CombatantAllowances>
        {
            [actorId] = CombatantAllowances.ForTurn(30),
            [monsterId] = CombatantAllowances.None with { Reactions = 1 },
        };
        var combatWithTurn = combat with
        {
            InitiativeOrder = new[] { actorId, monsterId },
            CurrentTurnIndex = 0,
            Allowances = allowances,
            Phase = CombatPhase.Active,
        };
        return state with { ActiveCombat = combatWithTurn, Rng = RngState.Create(7) };
    }

    private async Task<(CreateProfileResponse Profile, Guid GameId, GameSession Session, Guid ActorId)> StartSoloSessionAsync()
    {
        var profile = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = "optionuser" + Guid.NewGuid().ToString("N")[..6],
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
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectClass, Id: "wizard"))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectSkills, Ids: new[] { "arcana", "history" }))).Success);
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
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:skillful", Ids: new[] { "survival" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "species:human:versatile", Ids: new[] { "skilled" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "standard-languages", Ids: new[] { "dwarvish", "elvish" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SelectFeatureChoice, Id: "background:soldier:tool:0", Ids: new[] { "dragonchess" }))).Success);
        Assert.True((await service.SubmitChoiceAsync(
            profile.PlayerId,
            new CreationChoice(
                CreationChoiceKind.SetSpells,
                Cantrips: new[] { "acid-splash", "chill-touch", "dancing-lights" },
                PreparedSpells: new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
                Spellbook: new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" },
                Invocations: Array.Empty<string>()))).Success);
        Assert.True((await service.SubmitChoiceAsync(profile.PlayerId, new CreationChoice(CreationChoiceKind.SetName, Id: "Option Tester", SecondaryId: "LawfulGood"))).Success);
        var final = await service.FinalizeAsync(profile.PlayerId);
        Assert.True(final.Success, final.Error?.Message);
        var built = service.State.Characters.Values.Single();
        var created = await this.runtime.Vault.CreateAsync(profile.PlayerId, built);
        Assert.True(created.Success, created.Error);
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "Options Table",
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
        var session = this.runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        return (profile, started.GameId, session, session.State.Party.Active[0].CharacterId);
    }
}

namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class CharacterManagementServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public CharacterManagementServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-management-" + Guid.NewGuid().ToString("N"));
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
            rng: RngState.Create(123));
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
    public async Task LongRestSpellPreparation_IsAtomicAndPostRestWindowIsOneShot()
    {
        var started = await this.StartWizardSessionAsync("SpellPrep", "watchtower-village");
        var profile = started.Profile;
        var gameId = started.GameId;
        var session = started.Session;
        var wizardId = session.State.Party.Active[0].CharacterId;

        var initialDetail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal(4, initialDetail.PreparedSpellLimit);
        Assert.False(initialDetail.CanPrepareSpells);
        Assert.Equal(6, initialDetail.PrepareSpellCandidates.Length);
        Assert.Contains(initialDetail.PrepareSpellCandidates, spell => spell.SpellId == "alarm" && spell.IsPrepared);
        Assert.Contains(initialDetail.PrepareSpellCandidates, spell => spell.SpellId == "color-spray" && !spell.IsPrepared);

        var beforeRest = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new PrepareSpellsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
        }));
        Assert.False(beforeRest.Success);
        Assert.Contains("Long Rest", beforeRest.Message, StringComparison.OrdinalIgnoreCase);

        var clockBefore = session.State.Clock.ElapsedSeconds;
        var invalidRest = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = wizardId,
                    PreparedSpellIds = new[] { "cure-wounds" },
                },
            },
        }));
        Assert.False(invalidRest.Success);
        Assert.Equal(clockBefore, session.State.Clock.ElapsedSeconds);
        Assert.Equal(new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" }, session.State.Characters[wizardId].Spellcasting.PreparedSpells);

        var changedRest = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = wizardId,
                    PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
                },
            },
        }));
        Assert.True(changedRest.Success, changedRest.Message);
        Assert.Equal(clockBefore + (8 * 3600), changedRest.Snapshot.ElapsedSeconds);
        Assert.Equal(new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" }, session.State.Characters[wizardId].Spellcasting.PreparedSpells);
        Assert.DoesNotContain(wizardId, session.State.Exploration!.SpellPreparationCharacters);

        var changedDetail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.False(changedDetail.CanPrepareSpells);
        Assert.Contains("Color Spray", changedDetail.PreparedSpells);
        Assert.DoesNotContain("Charm Person", changedDetail.PreparedSpells);

        // Wait out the 16-hour Long Rest cooldown, then rest without submitting a list: the one-shot window opens.
        session.SetState(session.State with { Clock = session.State.Clock.AdvanceSeconds(16 * 3600) }, markDirty: false);
        var openRest = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
        }));
        Assert.True(openRest.Success, openRest.Message);
        var openDetail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(openDetail.CanPrepareSpells);

        var unchanged = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new PrepareSpellsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            PreparedSpellIds = openDetail.PrepareSpellCandidates.Where(spell => spell.IsPrepared).Select(spell => spell.SpellId).ToArray(),
        }));
        Assert.True(unchanged.Success, unchanged.Message);
        Assert.Contains("unchanged", unchanged.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(unchanged.Detail.CanPrepareSpells);

        var prepared = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new PrepareSpellsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            PreparedSpellIds = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
        }));
        Assert.True(prepared.Success, prepared.Message);
        Assert.False(prepared.Detail.CanPrepareSpells);
        Assert.Equal(new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" }, session.State.Characters[wizardId].Spellcasting.PreparedSpells);

        var secondAttempt = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new PrepareSpellsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            PreparedSpellIds = new[] { "alarm", "burning-hands" },
        }));
        Assert.False(secondAttempt.Success);
        Assert.Contains("Long Rest", secondAttempt.Message, StringComparison.OrdinalIgnoreCase);
        await session.ShutdownAsync();
    }

    [Fact]
    public async Task AttunementAndDrop_CompleteFocusedShortRestRespectPrerequisitesCursesAndPersistGroundLoot()
    {
        var started = await this.StartWizardSessionAsync("Attunement", "watchtower-village");
        var profile = started.Profile;
        var gameId = started.GameId;
        var session = started.Session;
        var wizardId = session.State.Party.Active[0].CharacterId;
        var content = await this.runtime.ContentLoader.LoadAsync();

        this.UpdateCharacter(session, wizardId, character =>
        {
            var inventory = character.Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "ring-of-protection").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "dwarven-thrower").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "armor-of-vulnerability").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "shield-of-missile-attraction").Inventory;
            inventory = InventoryRules.AddItem(inventory, content.Items, "potion-of-healing", 3).Inventory;
            inventory = InventoryRules.Equip(inventory, content.Items, "ring-of-protection#1", EquipmentSlot.Ring1);
            return character with { Inventory = inventory };
        });

        var initialDetail = await this.GetDetailAsync(profile.PlayerId, gameId);
        var armorClassBefore = initialDetail.ArmorClass;
        Assert.Equal(0, initialDetail.AttunedCount);
        Assert.Equal(3, initialDetail.MaxAttuned);
        var ring = initialDetail.Inventory.Single(item => item.ItemId == "ring-of-protection");
        Assert.True(ring.RequiresAttunement);
        Assert.False(ring.IsCursed);
        var thrower = initialDetail.Inventory.Single(item => item.ItemId == "dwarven-thrower");
        Assert.Contains("Dwarf", thrower.AttunementPrerequisite!, StringComparison.OrdinalIgnoreCase);
        var cursedArmor = initialDetail.Inventory.Single(item => item.ItemId == "armor-of-vulnerability");
        Assert.True(cursedArmor.IsCursed);

        var clockBefore = session.State.Clock.ElapsedSeconds;
        var failedPrereq = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new AttuneInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = thrower.EntryId,
        }));
        Assert.False(failedPrereq.Success);
        Assert.Contains("Dwarf", failedPrereq.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(clockBefore, session.State.Clock.ElapsedSeconds);

        var attunedRing = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new AttuneInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(attunedRing.Success, attunedRing.Message);
        Assert.Equal(clockBefore + 3600, attunedRing.Snapshot.ElapsedSeconds);
        Assert.Equal(1, attunedRing.Detail.AttunedCount);
        Assert.True(attunedRing.Detail.Inventory.Single(item => item.ItemId == "ring-of-protection").Attuned);
        Assert.Equal(armorClassBefore + 1, attunedRing.Detail.ArmorClass);

        var endedRing = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new EndAttunementInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(endedRing.Success, endedRing.Message);
        Assert.Equal(0, endedRing.Detail.AttunedCount);
        Assert.Equal(armorClassBefore, endedRing.Detail.ArmorClass);
        Assert.Equal(clockBefore + 7200, endedRing.Snapshot.ElapsedSeconds);

        var attunedCurse = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new AttuneInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = cursedArmor.EntryId,
        }));
        Assert.True(attunedCurse.Success, attunedCurse.Message);
        Assert.Contains("curse", attunedCurse.Message, StringComparison.OrdinalIgnoreCase);
        var curseClock = session.State.Clock.ElapsedSeconds;

        var endCurse = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new EndAttunementInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = cursedArmor.EntryId,
        }));
        Assert.False(endCurse.Success);
        Assert.Contains("curse", endCurse.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(curseClock, session.State.Clock.ElapsedSeconds);

        var dropCurse = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new DropInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = cursedArmor.EntryId,
            Quantity = 1,
        }));
        Assert.False(dropCurse.Success);
        Assert.Contains("curse", dropCurse.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(session.State.Characters[wizardId].Inventory.Items, item => item.ItemId == "armor-of-vulnerability");

        // Re-attune the ring, then drop it: equipped/attuned references clear and the effect ends.
        var ringAgain = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new AttuneInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(ringAgain.Success, ringAgain.Message);
        var dropRing = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new DropInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(dropRing.Success, dropRing.Message);
        Assert.DoesNotContain(dropRing.Detail.Inventory, item => item.ItemId == "ring-of-protection");
        Assert.DoesNotContain(dropRing.Detail.Equipped, item => item.ItemId == "ring-of-protection");
        Assert.Equal(1, dropRing.Detail.AttunedCount);
        Assert.Equal(armorClassBefore, dropRing.Detail.ArmorClass);
        var ringLoot = Assert.Single(dropRing.Snapshot.Loot, loot => loot.ItemId == "ring-of-protection");
        Assert.Null(session.State.Characters[wizardId].Inventory.Items.Single(item => item.ItemId == "dwarven-thrower").AttunementKey);

        var dropCursedUnattuned = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new DropInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = initialDetail.Inventory.Single(item => item.ItemId == "shield-of-missile-attraction").EntryId,
        }));
        Assert.True(dropCursedUnattuned.Success, dropCursedUnattuned.Message);
        Assert.Contains(dropCursedUnattuned.Snapshot.Loot, loot => loot.ItemId == "shield-of-missile-attraction");

        var potion = dropCurse.Detail.Inventory.Single(item => item.ItemId == "potion-of-healing");
        var dropPotions = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new DropInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = potion.EntryId,
            Quantity = 2,
        }));
        Assert.True(dropPotions.Success, dropPotions.Message);
        Assert.Equal(1, dropPotions.Detail.Inventory.Single(item => item.ItemId == "potion-of-healing").Quantity);
        var potionLoot = Assert.Single(dropPotions.Snapshot.Loot, loot => loot.ItemId == "potion-of-healing" && loot.Quantity == 2);

        var pickupPotions = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new PickupLootRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            LootId = potionLoot.LootId,
        }));
        Assert.True(pickupPotions.Success, pickupPotions.Message);
        var afterPotionPickup = await this.GetDetailAsync(profile.PlayerId, gameId);
        Assert.Equal(3, afterPotionPickup.Inventory.Single(item => item.ItemId == "potion-of-healing").Quantity);
        Assert.DoesNotContain(pickupPotions.Snapshot.Loot, loot => loot.LootId == potionLoot.LootId);

        var pickupRing = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new PickupLootRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            LootId = ringLoot.LootId,
        }));
        Assert.True(pickupRing.Success, pickupRing.Message);
        var afterRingPickup = await this.GetDetailAsync(profile.PlayerId, gameId);
        var pickedUpRing = Assert.Single(afterRingPickup.Inventory, item => item.ItemId == "ring-of-protection");
        Assert.False(pickedUpRing.Attuned);
        Assert.DoesNotContain(session.State.GroundLootItems, loot => loot.LootId == ringLoot.LootId || loot.LootId == potionLoot.LootId);
        await session.ShutdownAsync();
    }

    [Fact]
    public async Task StatusSurfaces_ExposeConditionsEffectsExhaustionConcentrationAndCombatFlags()
    {
        var started = await this.StartWizardSessionAsync("StatusSurface", "watchtower-village");
        var profile = started.Profile;
        var gameId = started.GameId;
        var session = started.Session;
        var wizardId = session.State.Party.Active[0].CharacterId;
        var effects = new[]
        {
            new ActiveEffect
            {
                Id = "prone",
                SourceId = "combat",
                ConditionId = "prone",
                Duration = new EffectDuration(Engine.Core.Domain.DurationType.Rounds, 2, DurationBoundary.EndOfTurn),
            },
            new ActiveEffect
            {
                Id = "hidden-source-effect",
                SourceId = Guid.NewGuid().ToString(),
                Duration = new EffectDuration(Engine.Core.Domain.DurationType.Minutes, 5),
            },
        };
        this.UpdateCharacter(session, wizardId, character => character with
        {
            Exhaustion = 2,
            TemporaryHp = 5,
            ActiveEffects = effects,
            Spellcasting = character.Spellcasting with
            {
                ActiveConcentrationSpellId = "detect-magic",
                ActiveConcentrationDuration = new EffectDuration(Engine.Core.Domain.DurationType.Minutes, 10, DurationBoundary.ExplorationClock, true),
            },
        });

        var detail = await this.GetDetailAsync(profile.PlayerId, gameId);
        Assert.Equal(2, detail.Exhaustion);
        Assert.Equal(5, detail.TemporaryHp);
        Assert.Equal("detect-magic", detail.ConcentrationSpellId);
        Assert.Equal("Detect Magic", detail.ConcentrationSpellName);
        Assert.Equal("10 minutes", detail.ConcentrationDurationText);
        Assert.Equal(2, detail.ActiveEffects.Length);
        var prone = detail.ActiveEffects.Single(effect => effect.ConditionId == "prone");
        Assert.Equal("Prone", prone.Name);
        Assert.False(string.IsNullOrWhiteSpace(prone.Description));
        Assert.Equal("2 rounds", prone.DurationText);
        Assert.Equal("Environment", prone.SourceName);
        Assert.Null(detail.ActiveEffects.Single(effect => effect.Id == "hidden-source-effect").SourceName);

        var snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var party = Assert.Single(snapshot.ActiveParty);
        Assert.Equal(2, party.Exhaustion);
        Assert.Equal(5, party.TemporaryHp);
        Assert.Equal("Detect Magic", party.ConcentrationSpellName);
        Assert.Equal(2, party.ActiveEffects.Length);
        Assert.Contains(party.ActiveEffects, effect => effect.Name == "Prone" && effect.DurationText == "2 rounds");

        // Begin combat through scene entry and verify combatant snapshots carry statuses.
        var combatStarted = await this.StartWizardSessionAsync("StatusCombat", "collapsed-watchtower", "Status Hero");
        var combatSession = combatStarted.Session;
        var combatSnapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = combatStarted.Profile.PlayerId,
            GameId = combatStarted.GameId,
        }));
        Assert.True(combatSnapshot.InCombat);
        Assert.NotNull(combatSnapshot.Combat);
        var combat = combatSession.State.ActiveCombat!;
        var pc = combat.Combatants.Values.Single(c => c.IsPlayerCharacter);
        var enemy = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter);
        var combatEffects = new[]
        {
            new ActiveEffect
            {
                Id = "poisoned",
                SourceId = "combat",
                ConditionId = "poisoned",
                Duration = new EffectDuration(Engine.Core.Domain.DurationType.Rounds, 1, DurationBoundary.EndOfTurn),
            },
        };
        var updatedCombatants = new Dictionary<Guid, CombatantState>(combat.Combatants)
        {
            [pc.Id] = pc with
            {
                ActiveEffects = effects,
                Exhaustion = 1,
                TempHp = 4,
                IsStable = true,
                IsDisengaged = true,
                HasHelpAdvantage = true,
                DeathSaveSuccesses = 1,
                DeathSaveFailures = 2,
                Character = pc.Character! with
                {
                    Spellcasting = pc.Character!.Spellcasting with
                    {
                        ActiveConcentrationSpellId = "detect-magic",
                    },
                },
            },
            [enemy.Id] = enemy with { ActiveEffects = combatEffects },
        };
        combatSession.SetState(
            combatSession.State with
            {
                ActiveCombat = combat with { Combatants = updatedCombatants },
            },
            markDirty: false);
        var refreshed = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = combatStarted.Profile.PlayerId,
            GameId = combatStarted.GameId,
        }));
        var pcMessage = refreshed.Combat!.Combatants.Single(c => c.Id == pc.Id);
        Assert.Equal(2, pcMessage.ActiveEffects.Length);
        Assert.Contains(pcMessage.ActiveEffects, effect => effect.Name == "Prone");
        Assert.Equal(1, pcMessage.Exhaustion);
        Assert.Equal(4, pcMessage.TemporaryHp);
        Assert.Equal("Detect Magic", pcMessage.ConcentrationSpellName);
        Assert.True(pcMessage.IsStable);
        Assert.True(pcMessage.IsDisengaged);
        Assert.True(pcMessage.HasHelpAdvantage);
        Assert.Equal(1, pcMessage.DeathSaveSuccesses);
        Assert.Equal(2, pcMessage.DeathSaveFailures);
        var enemyMessage = refreshed.Combat.Combatants.Single(c => c.Id == enemy.Id);
        Assert.Contains(enemyMessage.ActiveEffects, effect => effect.Name == "Poisoned" && effect.DurationText == "1 round");
        await session.ShutdownAsync();
        await combatSession.ShutdownAsync();
    }

    private async Task<StartedWizardSession> StartWizardSessionAsync(string username, string sceneId, string characterName = "Elara")
    {
        var profile = Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = username,
            Password = "secret",
        }));
        var wizard = await this.CreateVaultWizardAsync(profile.PlayerId, characterName);
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = username + " Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = sceneId },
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
        return new StartedWizardSession(profile, started.GameId, session);
    }

    private async Task<GameCharacterDetailResponse> GetDetailAsync(Guid playerId, Guid gameId)
        => Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = playerId,
            GameId = gameId,
        }));

    private void UpdateCharacter(GameSession session, Guid characterId, Func<Character, Character> update)
    {
        var state = session.State;
        var characters = new Dictionary<Guid, Character>(state.Characters)
        {
            [characterId] = update(state.Characters[characterId]),
        };
        session.SetState(state with { Characters = characters }, markDirty: false);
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

    private sealed record StartedWizardSession(CreateProfileResponse Profile, Guid GameId, GameSession Session);
}

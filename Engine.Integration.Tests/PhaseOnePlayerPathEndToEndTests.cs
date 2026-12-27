namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

/// <summary>
/// Phase 1 player-path end-to-end verification gate (#79). One real TCP + TUI-seam scenario per Phase 1 ticket.
/// </summary>
public sealed class PhaseOnePlayerPathEndToEndTests : IDisposable
{
    private readonly string tempDirectory;

    public PhaseOnePlayerPathEndToEndTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-phase1-e2e-" + Guid.NewGuid().ToString("N"));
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
    public async Task PlayerPath_Persistence_AutosaveOnDisconnectExitAndReloadPreservesProgress()
    {
        var runtime = this.CreateRuntime("saves-p1-persistence");
        runtime.AutoSaveInterval = TimeSpan.FromHours(1);
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "phase1-persist",
            Password = "secret",
        }));
        var created = await CreateFighterOverTcpAsync(client, profile.PlayerId, "Tobin");
        var started = await StartSoloSessionAsync(client, profile, created.CharacterId, "Phase 1 Persistence");
        var gameId = started.GameId;

        // A solo Long Rest advances time and triggers an immediate autosave to the active slot.
        var rest = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
        }));
        Assert.True(rest.Success, rest.Message);
        Assert.Equal(8 * 3600, rest.Snapshot.ElapsedSeconds);

        var saveStatus = new SaveStatusTracker();
        var sawAutoSaveStarted = false;
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && saveStatus.Kind != SaveStatusKind.Saved)
        {
            while (client.TryDequeuePush(out var pushed))
            {
                switch (pushed)
                {
                    case AutoSaveStartedEvent autoStarted:
                        saveStatus.Apply(autoStarted);
                        sawAutoSaveStarted = true;
                        break;
                    case AutoSaveCompletedEvent autoCompleted:
                        saveStatus.Apply(autoCompleted);
                        break;
                    case SaveFailedEvent failed:
                        saveStatus.Apply(failed);
                        break;
                }
            }

            if (saveStatus.Kind != SaveStatusKind.Saved)
            {
                await Task.Delay(20);
            }
        }

        Assert.True(sawAutoSaveStarted);
        Assert.Equal(SaveStatusKind.Saved, saveStatus.Kind);
        Assert.Null(saveStatus.ErrorCode);
        Assert.Contains("Saved", saveStatus.BuildMarkup());

        // Make progress after the autosave, then lose the connection without an explicit save/leave.
        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var entry = detail.Inventory.First(item => item.Quantity > 0);
        var dropped = Assert.IsType<GameCharacterManagementResponse>(await client.SendAsync(new DropInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = entry.EntryId,
            Quantity = 1,
        }));
        Assert.True(dropped.Success, dropped.Message);
        Assert.Contains(dropped.Snapshot.Loot, loot => loot.ItemId == entry.ItemId);

        client.Disconnect();
        GameState? disconnectedSave = null;
        deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline && disconnectedSave is null)
        {
            var outcome = await runtime.SaveManager.LoadAsync(started.SaveId);
            if (outcome.Success &&
                outcome.State is not null &&
                outcome.State.Clock.ElapsedSeconds == 8 * 3600 &&
                outcome.State.GroundLootItems.Any(loot => loot.Item?.ItemId == entry.ItemId))
            {
                disconnectedSave = outcome.State;
                break;
            }

            await Task.Delay(50);
        }

        Assert.NotNull(disconnectedSave);

        // Reconnect through the TUI recovery seam and verify the session is still accessible.
        await using var reconnected = TestClient.Create();
        var reconnect = await TuiRecovery.ReconnectAndAuthenticateAsync(reconnected, "127.0.0.1", port, "phase1-persist", "secret");
        Assert.True(reconnect.Success);
        Assert.True(reconnect.Authenticated);
        Assert.Equal(profile.PlayerId, reconnect.PlayerId);
        var resumed = Assert.IsType<GameSnapshotResponse>(await reconnected.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal(8 * 3600, resumed.ElapsedSeconds);
        Assert.Contains(resumed.Loot, loot => loot.ItemId == entry.ItemId);

        // Save As uses the TUI input-validation seam for the display name and generated slot id.
        Assert.False(TuiInputValidation.TryValidateSaveDisplayName("   ", out _, out _));
        Assert.True(TuiInputValidation.TryValidateSaveDisplayName("  Phase 1 Exit Save  ", out var saveDisplayName, out _));
        var saveSlotId = TuiInputValidation.GenerateSaveSlotId(saveDisplayName, new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc), Guid.Parse("0a1b2c00-0000-0000-0000-000000000000"));
        var manualSave = Assert.IsType<SaveCompletedEvent>(await reconnected.SendAsync(new SaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            SaveId = saveSlotId,
            DisplayName = saveDisplayName,
        }));
        Assert.Equal(saveSlotId, manualSave.SaveId);
        Assert.Equal(saveDisplayName, manualSave.DisplayName);
        Assert.Equal(8 * 3600, manualSave.ElapsedSeconds);

        var saves = Assert.IsType<SaveListResponse>(await reconnected.SendAsync(new ListSavesRequest { PlayerId = profile.PlayerId }));
        Assert.Contains(saves.Saves, save => save.SaveId == saveSlotId && save.DisplayName == saveDisplayName);
        Assert.Contains(saves.Saves, save => save.SaveId == started.SaveId);

        // Save As wrote a snapshot copy without retargeting the active autosave slot; Save & Leave writes the active slot.
        var saveAndLeave = Assert.IsType<SaveCompletedEvent>(await reconnected.SendAsync(
            TuiApplication.BuildSaveAndLeaveRequest(profile.PlayerId, gameId)));
        Assert.Equal(started.SaveId, saveAndLeave.SaveId);
        var left = Assert.IsType<LeaveGameResponse>(await reconnected.SendAsync(new LeaveGameRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(left.Success);
        Assert.True(left.SessionEnded);
        Assert.DoesNotContain(runtime.Sessions.Values, session => session.State.GameId == gameId);

        var restored = Assert.IsType<GameRestoredEvent>(await reconnected.SendAsync(new LoadGameRequest
        {
            PlayerId = profile.PlayerId,
            SaveId = saveSlotId,
        }));
        var restoredSnapshot = Assert.IsType<GameSnapshotResponse>(await reconnected.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Equal(8 * 3600, restoredSnapshot.ElapsedSeconds);
        Assert.Contains(restoredSnapshot.Loot, loot => loot.ItemId == entry.ItemId);
    }

    [Fact]
    public async Task PlayerPath_LevelUp_SubclassAndAsiMilestonesThroughTuiWizard()
    {
        var runtime = this.CreateRuntime("saves-p1-levelup");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "phase1-levelup",
            Password = "secret",
        }));
        var created = await CreateFighterOverTcpAsync(client, profile.PlayerId, "Bram");
        var started = await StartSoloSessionAsync(client, profile, created.CharacterId, "Phase 1 Level Up");
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == started.GameId);
        var actorId = session.State.Party.Active[0].CharacterId;
        BoostExperience(session, actorId, 2700);
        var transport = new ClientLevelUpTransport(client);

        // 1 -> 2: hit-point choice and confirmation through the TUI controller.
        var levelTwo = new LevelUpFlowController(profile.PlayerId, started.GameId, transport);
        Assert.True(await levelTwo.StartAsync());
        Assert.Equal(1, levelTwo.Options!.CurrentLevel);
        Assert.Equal(2, levelTwo.Options.NextLevel);
        Assert.Equal("hit-points", levelTwo.CurrentGroup!.Key);
        Assert.True(await levelTwo.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal(LevelUpFlowPhase.Confirm, levelTwo.Phase);
        Assert.True(await levelTwo.ConfirmAsync(), levelTwo.CommitFailureMessage);
        Assert.Equal(LevelUpFlowPhase.Completed, levelTwo.Phase);
        Assert.Equal(2, levelTwo.CommitSnapshot!.ActiveParty[0].Level);

        // 2 -> 3: subclass milestone.
        var levelThree = new LevelUpFlowController(profile.PlayerId, started.GameId, transport);
        Assert.True(await levelThree.StartAsync());
        Assert.Equal(2, levelThree.Options!.CurrentLevel);
        Assert.True(await levelThree.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal("subclass", levelThree.CurrentGroup!.Key);
        Assert.Contains(levelThree.CurrentGroup.Options, option => option.Id == "champion" && option.Label == "Champion");
        Assert.True(await levelThree.ApplyCurrentGroupAsync(new LevelUpStepChoice(SubclassId: "champion")));
        Assert.Equal(LevelUpFlowPhase.Confirm, levelThree.Phase);
        Assert.Equal("Champion", levelThree.Preview!.Preview.SubclassName);
        Assert.Contains("Improved Critical", levelThree.Preview.Preview.NewFeatureNames);
        Assert.True(await levelThree.ConfirmAsync(), levelThree.CommitFailureMessage);
        Assert.Equal(3, levelThree.CommitSnapshot!.ActiveParty[0].Level);

        // 3 -> 4: ASI milestone; invalid partial allocation returns structured errors, valid +2 applies.
        var levelFour = new LevelUpFlowController(profile.PlayerId, started.GameId, transport);
        Assert.True(await levelFour.StartAsync());
        Assert.Equal(3, levelFour.Options!.CurrentLevel);
        Assert.True(await levelFour.ApplyCurrentGroupAsync(new LevelUpStepChoice(HitPointGainMode: 0)));
        Assert.Equal("asi-or-feat", levelFour.CurrentGroup!.Key);
        Assert.True(await levelFour.ApplyCurrentGroupAsync(new LevelUpStepChoice(AbilityScoreIncreases: new Dictionary<string, int> { ["Strength"] = 1 })));
        Assert.Equal(LevelUpFlowPhase.Choosing, levelFour.Phase);
        Assert.Contains(levelFour.Errors, error => error.Code == "invalid_asi" && error.GroupKey == "asi-or-feat");
        Assert.True(await levelFour.ApplyCurrentGroupAsync(new LevelUpStepChoice(AbilityScoreIncreases: new Dictionary<string, int> { ["Strength"] = 2 })));
        Assert.Equal(LevelUpFlowPhase.Confirm, levelFour.Phase);
        Assert.True(await levelFour.ConfirmAsync(), levelFour.CommitFailureMessage);
        Assert.Equal(4, levelFour.CommitSnapshot!.ActiveParty[0].Level);

        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            CharacterId = actorId,
        }));
        Assert.Equal(4, detail.Level);
        Assert.Equal(19, detail.AbilityScores["Strength"]);
        Assert.Equal(0, detail.PendingLevelUps);
        Assert.Contains(detail.Features, feature => feature.Id == "improved-critical" && feature.Name == "Improved Critical");
        Assert.Contains(detail.Features, feature => feature.Id == "remarkable-athlete");
    }

    [Fact]
    public async Task PlayerPath_CharacterManagement_PreparedSpellsAttunementDropAndStatusVisibility()
    {
        var runtime = this.CreateRuntime("saves-p1-management");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "phase1-management",
            Password = "secret",
        }));
        var created = await CreateWizardOverTcpAsync(client, profile.PlayerId, "Mira");
        var started = await StartSoloSessionAsync(client, profile, created.CharacterId, "Phase 1 Management");
        var gameId = started.GameId;

        // Long Rest opens the persisted post-rest prepared-spell window.
        var rest = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
        }));
        Assert.True(rest.Success, rest.Message);
        Assert.Equal(8 * 3600, rest.Snapshot.ElapsedSeconds);

        var afterRest = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.True(afterRest.CanPrepareSpells);
        Assert.Contains(afterRest.PrepareSpellCandidates, spell => spell.SpellId == "color-spray");
        Assert.Contains(afterRest.PrepareSpellCandidates, spell => spell.SpellId == "comprehend-languages");

        var prepared = Assert.IsType<GameCharacterManagementResponse>(await client.SendAsync(new PrepareSpellsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
        }));
        Assert.True(prepared.Success, prepared.Message);
        Assert.False(prepared.Detail.CanPrepareSpells);
        Assert.Contains("Color Spray", prepared.Detail.PreparedSpells);
        var secondPreparation = Assert.IsType<GameCharacterManagementResponse>(await client.SendAsync(new PrepareSpellsRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            PreparedSpellIds = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
        }));
        Assert.False(secondPreparation.Success);

        // Inject attunement and active-status state, then verify detail/snapshot and TUI status formatting.
        var session = runtime.Sessions.Values.Single(s => s.State.GameId == gameId);
        var content = await runtime.ContentLoader.LoadAsync();
        var characterId = session.State.Party.Active[0].CharacterId;
        var state = session.State;
        var character = state.Characters[characterId];
        var inventory = InventoryRules.AddItem(character.Inventory, content.Items, "ring-of-protection").Inventory;
        inventory = InventoryRules.Equip(inventory, content.Items, "ring-of-protection#1", EquipmentSlot.Ring1);
        character = character with
        {
            Inventory = inventory,
            Exhaustion = 1,
            TemporaryHp = 3,
            ActiveEffects = new[]
            {
                new ActiveEffect
                {
                    Id = "prone",
                    SourceId = "combat",
                    ConditionId = "prone",
                    Duration = new EffectDuration(Engine.Core.Domain.DurationType.Rounds, 2, DurationBoundary.EndOfTurn),
                },
            },
            Spellcasting = character.Spellcasting with
            {
                ActiveConcentrationSpellId = "detect-magic",
                ActiveConcentrationDuration = new EffectDuration(Engine.Core.Domain.DurationType.Minutes, 10, DurationBoundary.ExplorationClock, true),
            },
        };
        session.SetState(
            state with
            {
                Characters = new Dictionary<Guid, Character>(state.Characters) { [characterId] = character },
            },
            markDirty: false);

        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal(1, detail.Exhaustion);
        Assert.Equal(3, detail.TemporaryHp);
        Assert.Equal("Detect Magic", detail.ConcentrationSpellName);
        var prone = Assert.Single(detail.ActiveEffects);
        Assert.Equal("Prone", prone.Name);
        Assert.Equal("2 rounds", prone.DurationText);
        var ring = Assert.Single(detail.Inventory, item => item.ItemId == "ring-of-protection");
        Assert.True(ring.RequiresAttunement);
        Assert.False(ring.Attuned);
        var armorClassBefore = detail.ArmorClass;
        var snapshotBefore = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal("Prone, Exh 1, Conc: Detect Magic", TuiApplication.FormatPartyStatusSummary(snapshotBefore.ActiveParty[0]));
        var clockBefore = session.State.Clock.ElapsedSeconds;

        // Attunement takes a party Short Rest (solo auto-approves), raises AC, and advances the clock.
        var attuned = Assert.IsType<GameCharacterManagementResponse>(await client.SendAsync(new AttuneInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(attuned.Success, attuned.Message);
        Assert.Equal(clockBefore + 3600, attuned.Snapshot.ElapsedSeconds);
        Assert.Equal(armorClassBefore + 1, attuned.Detail.ArmorClass);
        Assert.Equal(1, attuned.Detail.AttunedCount);

        // Drop persists as ground loot; pickup restores the item to inventory unattuned.
        var dropped = Assert.IsType<GameCharacterManagementResponse>(await client.SendAsync(new DropInventoryItemRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(dropped.Success, dropped.Message);
        Assert.Equal(armorClassBefore, dropped.Detail.ArmorClass);
        var loot = Assert.Single(dropped.Snapshot.Loot, item => item.ItemId == "ring-of-protection");
        var pickup = Assert.IsType<GameActionResponse>(await client.SendAsync(new PickupLootRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
            LootId = loot.LootId,
        }));
        Assert.True(pickup.Success, pickup.Message);
        Assert.Empty(pickup.Snapshot.Loot);
        var afterPickup = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = gameId,
        }));
        var returnedRing = Assert.Single(afterPickup.Inventory, item => item.ItemId == "ring-of-protection");
        Assert.False(returnedRing.Attuned);
        Assert.Equal(1, afterPickup.Exhaustion);
        Assert.Equal(3, afterPickup.TemporaryHp);
        Assert.Contains(afterPickup.ActiveEffects, effect => effect.Name == "Prone");
    }

    [Fact]
    public async Task PlayerPath_SessionAuthority_OwnershipSpectatorAndSharedTimeVoting()
    {
        var runtime = this.CreateRuntime("saves-p1-authority");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var hostClient = TestClient.Create();
        await using var guestClient = TestClient.Create();
        await using var spectatorClient = TestClient.Create();
        await hostClient.ConnectAsync("127.0.0.1", port);
        await guestClient.ConnectAsync("127.0.0.1", port);
        await spectatorClient.ConnectAsync("127.0.0.1", port);

        var host = Assert.IsType<CreateProfileResponse>(await hostClient.SendAsync(new CreateProfileRequest { Username = "phase1-host", Password = "secret" }));
        var guest = Assert.IsType<CreateProfileResponse>(await guestClient.SendAsync(new CreateProfileRequest { Username = "phase1-guest", Password = "secret" }));
        var spectator = Assert.IsType<CreateProfileResponse>(await spectatorClient.SendAsync(new CreateProfileRequest { Username = "phase1-spectator", Password = "secret" }));
        var hostVault = await CreateWizardOverTcpAsync(hostClient, host.PlayerId, "HostWizard");
        var guestVault = await CreateWizardOverTcpAsync(guestClient, guest.PlayerId, "GuestWizard");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = host.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Phase 1 Authority", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village", Visibility = 0, MaxPlayers = 4 },
        }));
        var lobbyId = lobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            DisplayName = guest.DisplayName,
            JoinCode = lobby.Lobby.JoinCode,
            Role = 0,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await spectatorClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = spectator.PlayerId,
            DisplayName = spectator.DisplayName,
            JoinCode = lobby.Lobby.JoinCode,
            Role = 1,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, TargetPlayerId = host.PlayerId, CharacterId = hostVault.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, TargetPlayerId = guest.PlayerId, CharacterId = guestVault.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await hostClient.SendAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { hostVault.CharacterId, guestVault.CharacterId },
        }));
        var gameId = started.GameId;

        // Spectators are read-only observers.
        var spectatorSnapshot = Assert.IsType<GameSnapshotResponse>(await spectatorClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal(2, spectatorSnapshot.ActiveParty.Length);
        var spectatorMove = Assert.IsType<LobbyErrorEvent>(await spectatorClient.SendAsync(new ExplorationMoveRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
            Dx = 1,
        }));
        Assert.Equal("not_a_player", spectatorMove.Code);
        var spectatorDrop = Assert.IsType<LobbyErrorEvent>(await spectatorClient.SendAsync(new DropInventoryItemRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
            EntryId = "whatever",
        }));
        Assert.Equal("not_a_player", spectatorDrop.Code);

        // Rejected shared-time proposal changes nothing and clears the pending modal state.
        var hostCharacterId = spectatorSnapshot.ActiveParty.Single(member => member.OwnerId == host.PlayerId).CharacterId;
        var firstProposal = Assert.IsType<GameActionResponse>(await hostClient.SendAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = hostCharacterId,
                    PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
                },
            },
        }));
        Assert.True(firstProposal.Success, firstProposal.Message);
        var firstPending = Assert.IsType<GamePendingSharedTimeActionMessage>(firstProposal.Snapshot.PendingSharedTimeAction);
        Assert.Equal("long_rest", firstPending.Kind);
        Assert.Equal(2, firstPending.EligibleCount);
        Assert.Equal(1, firstPending.YesVotes);
        Assert.Equal(0, firstProposal.Snapshot.ElapsedSeconds);
        var hostPanel = TuiApplication.FormatPendingSharedTimeAction(firstPending, host.PlayerId, DateTime.UtcNow, includeControls: true);
        Assert.Contains("[C] Cancel", hostPanel);
        var guestPanel = TuiApplication.FormatPendingSharedTimeAction(firstPending, guest.PlayerId, DateTime.UtcNow, includeControls: true);
        Assert.Contains("1/2 yes", guestPanel);
        Assert.Contains("[Y] Approve", guestPanel);
        Assert.Contains("[N] Reject", guestPanel);
        Assert.DoesNotContain("[C] Cancel", guestPanel);
        var observerPanel = TuiApplication.FormatPendingSharedTimeAction(firstPending, guest.PlayerId, DateTime.UtcNow, includeControls: false);
        Assert.DoesNotContain("[Y]", observerPanel);

        var blockedMove = Assert.IsType<LobbyErrorEvent>(await guestClient.SendAsync(new ExplorationMoveRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
            Dx = 1,
        }));
        Assert.Equal("shared_time_pending", blockedMove.Code);
        var pendingSpectatorSnapshot = Assert.IsType<GameSnapshotResponse>(await spectatorClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
        }));
        Assert.NotNull(pendingSpectatorSnapshot.PendingSharedTimeAction);

        var rejected = Assert.IsType<GameActionResponse>(await guestClient.SendAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
            ActionId = firstPending.ActionId,
            Approve = false,
        }));
        Assert.True(rejected.Success, rejected.Message);
        Assert.Contains("rejected", rejected.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(rejected.Snapshot.PendingSharedTimeAction);
        Assert.Equal(0, rejected.Snapshot.ElapsedSeconds);
        var guestDetailAfterRejection = Assert.IsType<GameCharacterDetailResponse>(await guestClient.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
        }));
        Assert.False(guestDetailAfterRejection.CanPrepareSpells);

        // Approved shared-time proposal advances time and completes atomically.
        var secondProposal = Assert.IsType<GameActionResponse>(await hostClient.SendAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
            RestKind = (int)RestKind.LongRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = hostCharacterId,
                    PreparedSpellIds = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" },
                },
            },
        }));
        Assert.True(secondProposal.Success, secondProposal.Message);
        var secondPending = Assert.IsType<GamePendingSharedTimeActionMessage>(secondProposal.Snapshot.PendingSharedTimeAction);
        var approved = Assert.IsType<GameActionResponse>(await guestClient.SendAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
            ActionId = secondPending.ActionId,
            Approve = true,
        }));
        Assert.True(approved.Success, approved.Message);
        Assert.Null(approved.Snapshot.PendingSharedTimeAction);
        Assert.Equal(8 * 3600, approved.Snapshot.ElapsedSeconds);
        var hostPush = await WaitForSnapshotPushAsync(hostClient, gameId, snapshot => snapshot.PendingSharedTimeAction is null && snapshot.ElapsedSeconds == 8 * 3600);
        Assert.NotNull(hostPush);
        var hostDetail = Assert.IsType<GameCharacterDetailResponse>(await hostClient.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
        }));
        Assert.False(hostDetail.CanPrepareSpells);
        Assert.Contains("Color Spray", hostDetail.PreparedSpells);
        var guestDetailAfterApproval = Assert.IsType<GameCharacterDetailResponse>(await guestClient.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
        }));
        Assert.True(guestDetailAfterApproval.CanPrepareSpells);

        // Save ownership: only the host/owner can list, save, load, or delete owned saves.
        var saved = Assert.IsType<SaveCompletedEvent>(await hostClient.SendAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
            SaveId = "phase1-owned-slot",
            DisplayName = "Phase 1 Owned",
        }));
        Assert.Equal("phase1-owned-slot", saved.SaveId);
        var hostSaves = Assert.IsType<SaveListResponse>(await hostClient.SendAsync(new ListSavesRequest { PlayerId = host.PlayerId }));
        Assert.Contains(hostSaves.Saves, save => save.SaveId == "phase1-owned-slot");
        var guestSaves = Assert.IsType<SaveListResponse>(await guestClient.SendAsync(new ListSavesRequest { PlayerId = guest.PlayerId }));
        Assert.Empty(guestSaves.Saves);
        Assert.Equal("not_owner", Assert.IsType<SaveFailedEvent>(await guestClient.SendAsync(new LoadGameRequest
        {
            PlayerId = guest.PlayerId,
            SaveId = "phase1-owned-slot",
        })).Code);
        Assert.Equal("not_owner", Assert.IsType<SaveFailedEvent>(await guestClient.SendAsync(new DeleteSaveRequest
        {
            PlayerId = guest.PlayerId,
            SaveId = "phase1-owned-slot",
        })).Code);
        Assert.Equal("not_host", Assert.IsType<SaveFailedEvent>(await guestClient.SendAsync(new SaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
            SaveId = "phase1-owned-slot",
        })).Code);
        var hostCurrentSave = Assert.IsType<SaveCompletedEvent>(await hostClient.SendAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
        }));
        Assert.Equal("save_in_use", Assert.IsType<SaveFailedEvent>(await hostClient.SendAsync(new LoadGameRequest
        {
            PlayerId = host.PlayerId,
            SaveId = hostCurrentSave.SaveId,
        })).Code);

        // Leaving: session ends only when the last participant leaves, freeing the slot for reload.
        var spectatorLeave = Assert.IsType<LeaveGameResponse>(await spectatorClient.SendAsync(new LeaveGameRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = gameId,
        }));
        Assert.False(spectatorLeave.SessionEnded);
        var guestLeave = Assert.IsType<LeaveGameResponse>(await guestClient.SendAsync(new LeaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = gameId,
        }));
        Assert.False(guestLeave.SessionEnded);
        var hostLeave = Assert.IsType<LeaveGameResponse>(await hostClient.SendAsync(new LeaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = gameId,
        }));
        Assert.True(hostLeave.SessionEnded);
        Assert.DoesNotContain(runtime.Sessions.Values, session => session.State.GameId == gameId);

        var restored = Assert.IsType<GameRestoredEvent>(await hostClient.SendAsync(new LoadGameRequest
        {
            PlayerId = host.PlayerId,
            SaveId = "phase1-owned-slot",
        }));
        var restoredSnapshot = Assert.IsType<GameSnapshotResponse>(await hostClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.Null(restoredSnapshot.PendingSharedTimeAction);
        Assert.Equal(8 * 3600, restoredSnapshot.ElapsedSeconds);
    }

    [Fact]
    public async Task PlayerPath_RecoveryAndInputSafety_MalformedInputAndDisconnectRecoverThroughTuiSeams()
    {
        var runtime = this.CreateRuntime("saves-p1-recovery");
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        // Malformed input is rejected by the TUI validation seam before it can crash or be sent.
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(0, "15,14,13,12,10", out _, out var countError));
        Assert.False(string.IsNullOrWhiteSpace(countError));
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(0, "15,15,13,12,10,8", out _, out var arrayError));
        Assert.False(string.IsNullOrWhiteSpace(arrayError));
        Assert.False(TuiInputValidation.TryParseBaseAbilityScores(1, "15,15,15,15,8,8", out _, out var budgetError));
        Assert.Contains("27-point", budgetError);
        Assert.True(TuiInputValidation.TryParseBaseAbilityScores(0, "15,14,13,12,10,8", out var scores, out _));
        Assert.False(TuiInputValidation.TryParseBackgroundIncreases("Strength:3", new[] { "Strength", "Dexterity", "Constitution" }, out _, out var increaseError));
        Assert.Contains("+2/+1", increaseError);
        Assert.True(TuiInputValidation.TryParseBackgroundIncreases("Strength:2,Constitution:1", new[] { "Strength", "Dexterity", "Constitution" }, out var increases, out _));

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "phase1-recovery",
            Password = "secret",
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "human" }));

        // Even a malformed request that bypasses the client seam gets a structured error, not a server crash.
        var malformedAbility = Assert.IsType<CreationErrorResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int>
            {
                ["Strength"] = 15,
                ["Dexterity"] = 15,
                ["Constitution"] = 13,
                ["Intelligence"] = 12,
                ["Wisdom"] = 10,
                ["Charisma"] = 8,
            },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.False(string.IsNullOrWhiteSpace(malformedAbility.Code));
        Assert.False(string.IsNullOrWhiteSpace(malformedAbility.Message));

        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = scores,
            BackgroundIncreases = increases,
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Tori", "LawfulGood");
        var started = await StartSoloSessionAsync(client, profile, created.CharacterId, "Phase 1 Recovery");
        var rest = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            RestKind = (int)RestKind.LongRest,
        }));
        Assert.True(rest.Success, rest.Message);
        Assert.Equal(8 * 3600, rest.Snapshot.ElapsedSeconds);

        // Simulated connection loss is classified as recoverable and offers the recovery choices.
        client.Disconnect();
        var disconnectException = await Assert.ThrowsAnyAsync<Exception>(() => client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(TuiRecovery.IsConnectionException(disconnectException));
        Assert.Equal(new[] { "Reconnect & Resume", "Return to Main Menu" }, TuiRecovery.BuildRecoveryOptions(timedOut: false, inActiveGame: true));
        Assert.Contains("autosaves", TuiRecovery.DescribeConnectionFailure(disconnectException, inActiveGame: true), StringComparison.OrdinalIgnoreCase);

        await using var resumedClient = TestClient.Create();
        var reconnect = await TuiRecovery.ReconnectAndAuthenticateAsync(resumedClient, "127.0.0.1", port, "phase1-recovery", "secret");
        Assert.True(reconnect.Success);
        Assert.True(reconnect.Authenticated);
        Assert.Equal(profile.PlayerId, reconnect.PlayerId);
        Assert.Equal(profile.DisplayName, reconnect.DisplayName);
        Assert.Equal(profile.FriendTag, reconnect.FriendTag);
        var resumed = Assert.IsType<GameSnapshotResponse>(await resumedClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(started.GameId, resumed.GameId);
        Assert.Equal(8 * 3600, resumed.ElapsedSeconds);
        var party = Assert.Single(resumed.ActiveParty);
        Assert.Equal("Tori", party.Name);
    }

    private static async Task<GameSnapshotResponse?> WaitForSnapshotPushAsync(
        GameServerClient client,
        Guid gameId,
        Func<GameSnapshotResponse, bool> predicate)
    {
        for (var i = 0; i < 80; i++)
        {
            while (client.TryDequeuePush(out var pushed))
            {
                if (pushed is GameSnapshotResponse snapshot && snapshot.GameId == gameId && predicate(snapshot))
                {
                    return snapshot;
                }
            }

            await Task.Delay(25);
        }

        return null;
    }

    private static async Task<CharacterCreatedMessage> CreateFighterOverTcpAsync(GameServerClient client, Guid playerId, string name)
    {
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = playerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 3, Id = "human" }));
        var scores = new Dictionary<string, int>
        {
            ["Strength"] = 15,
            ["Dexterity"] = 14,
            ["Constitution"] = 13,
            ["Intelligence"] = 12,
            ["Wisdom"] = 10,
            ["Charisma"] = 8,
        };
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = scores,
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:fighting-style-1", Ids = new[] { "defense" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "class:fighter:weapon-mastery-1", Ids = new[] { "greatsword", "flail", "javelin" } }));
        return await client.CompleteCreationAsync(playerId, name, "LawfulGood");
    }

    private static async Task<CharacterCreatedMessage> CreateWizardOverTcpAsync(GameServerClient client, Guid playerId, string name)
    {
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = playerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 1, Id = "wizard" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 2, Ids = new[] { "arcana", "history" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 3, Id = "human" }));
        var scores = new Dictionary<string, int>
        {
            ["Strength"] = 15,
            ["Dexterity"] = 14,
            ["Constitution"] = 13,
            ["Intelligence"] = 12,
            ["Wisdom"] = 10,
            ["Charisma"] = 8,
        };
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = scores,
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 6,
            ClassEquipmentOptionId = "a",
            BackgroundEquipmentOptionId = "a",
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:skillful", Ids = new[] { "survival" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "species:human:versatile", Ids = new[] { "skilled" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "standard-languages", Ids = new[] { "dwarvish", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 10, Id = "background:soldier:tool:0", Ids = new[] { "dragonchess" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 7,
            Cantrips = new[] { "acid-splash", "chill-touch", "dancing-lights" },
            PreparedSpells = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb" },
            Spellbook = new[] { "alarm", "burning-hands", "charm-person", "chromatic-orb", "color-spray", "comprehend-languages" },
            Invocations = Array.Empty<string>(),
        }));
        return await client.CompleteCreationAsync(playerId, name, "LawfulGood");
    }

    private static async Task<LobbyStartedEvent> StartSoloSessionAsync(
        GameServerClient client,
        CreateProfileResponse profile,
        Guid characterId,
        string lobbyName)
    {
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = lobbyName, WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "watchtower-village", Visibility = 0, MaxPlayers = 1 },
        }));
        var lobbyId = lobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = characterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobbyId,
            Ready = true,
        }));
        return Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobbyId,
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

    private GameServerRuntime CreateRuntime(string saveFolder)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return new GameServerRuntime(
            new JsonContentLoader(Path.Combine(directory!.FullName, "Content")),
            Path.Combine(this.tempDirectory, saveFolder),
            Path.Combine(this.tempDirectory, saveFolder + ".db"),
            rng: RngState.Create(987));
    }
}

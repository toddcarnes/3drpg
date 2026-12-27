namespace Engine.Server.Tests;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Core.Save;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class SessionAuthorityServerTests : IDisposable
{
    private readonly string tempDirectory;
    private readonly GameServerRuntime runtime;

    public SessionAuthorityServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-authority-" + Guid.NewGuid().ToString("N"));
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
        foreach (var session in this.runtime.Sessions.Values.ToArray())
        {
            try
            {
                session.ShutdownAsync().GetAwaiter().GetResult();
            }
            catch (Exception)
            {
            }
        }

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
    public async Task SaveOwnership_EnforcesOwnerForListLoadDeleteAndSaveInUse()
    {
        var owner = await this.CreateProfileAsync("owner");
        var other = await this.CreateProfileAsync("other");
        var started = await this.StartSoloAsync(owner, "OwnerWizard", "watchtower-village");
        var session = this.FindSession(started.GameId);

        var saved = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
            SaveId = "owned-slot",
            DisplayName = "Owned Slot",
        }));
        Assert.Equal("owned-slot", saved.SaveId);

        var otherList = Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new ListSavesRequest { PlayerId = other.PlayerId }));
        Assert.Empty(otherList.Saves);
        var otherLoad = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = other.PlayerId,
            SaveId = "owned-slot",
        }));
        Assert.Equal("not_owner", otherLoad.Code);
        var otherDelete = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new DeleteSaveRequest
        {
            PlayerId = other.PlayerId,
            SaveId = "owned-slot",
        }));
        Assert.Equal("not_owner", otherDelete.Code);

        // Unowned and other-owned metadata is hidden and inaccessible.
        await this.runtime.SaveManager.SaveSlotAsync(
            session.State,
            new SaveMetadata(
                "unowned-slot",
                "Unowned",
                DateTime.UtcNow,
                DateTime.UtcNow,
                session.State.Clock.ElapsedSeconds,
                session.State.GameId,
                session.State.CurrentSceneId,
                "Party",
                string.Empty,
                SaveCodec.CurrentSchemaVersion));
        await this.runtime.SaveManager.SaveSlotAsync(
            session.State,
            new SaveMetadata(
                "other-slot",
                "Other",
                DateTime.UtcNow,
                DateTime.UtcNow,
                session.State.Clock.ElapsedSeconds,
                session.State.GameId,
                session.State.CurrentSceneId,
                "Party",
                string.Empty,
                SaveCodec.CurrentSchemaVersion,
                HostPlayerId: other.PlayerId));

        var ownerList = Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new ListSavesRequest { PlayerId = owner.PlayerId }));
        Assert.Contains(ownerList.Saves, slot => slot.SaveId == "owned-slot");
        Assert.DoesNotContain(ownerList.Saves, slot => slot.SaveId == "unowned-slot");
        Assert.DoesNotContain(ownerList.Saves, slot => slot.SaveId == "other-slot");
        var unownedLoad = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "unowned-slot",
        }));
        Assert.Equal("not_owner", unownedLoad.Code);
        var otherOwnedLoad = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "other-slot",
        }));
        Assert.Equal("not_owner", otherOwnedLoad.Code);

        // A live session blocks load/delete of its active slot (Save As kept the original active slot), but host manual save still works.
        var inUseLoad = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
        }));
        Assert.Equal("save_in_use", inUseLoad.Code);
        var inUseDelete = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new DeleteSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = started.SaveId,
        }));
        Assert.Equal("save_in_use", inUseDelete.Code);
        var resave = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
            SaveId = "owned-slot",
            DisplayName = "Owned Slot",
        }));
        Assert.Equal("owned-slot", resave.SaveId);

        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(leave.Success);
        Assert.True(leave.SessionEnded);
        Assert.DoesNotContain(this.runtime.Sessions.Values, candidate => candidate.State.GameId == started.GameId);

        var restored = Assert.IsType<GameRestoredEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "owned-slot",
        }));
        var restoredLeave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = restored.GameId,
        }));
        Assert.True(restoredLeave.SessionEnded);

        var deleted = Assert.IsType<SaveListResponse>(await this.runtime.HandleAsync(new DeleteSaveRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "owned-slot",
        }));
        Assert.DoesNotContain(deleted.Saves, slot => slot.SaveId == "owned-slot");
        var missingLoad = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = "owned-slot",
        }));
        Assert.Equal("not_found", missingLoad.Code);
    }

    [Fact]
    public async Task CoopSavingAndResumeLobby_AreHostOwnedAndResumeHostTransferIsLocked()
    {
        var coop = await this.StartCoopAsync("coop-save");
        var host = coop.Host;
        var guest = coop.Guest;

        var guestSave = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            SaveId = "guest-try",
            DisplayName = "Guest Try",
        }));
        Assert.Equal("not_host", guestSave.Code);

        var hostSave = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            SaveId = "coop-slot",
            DisplayName = "Co-op Slot",
        }));
        Assert.Equal("coop-slot", hostSave.SaveId);
        var hostSaveDefault = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        // Save As to coop-slot kept the original active autosave slot; default save still targets that original slot (#142).
        Assert.Equal(coop.Session.SaveId, hostSaveDefault.SaveId);
        Assert.NotEqual("coop-slot", hostSaveDefault.SaveId);

        var other = await this.CreateProfileAsync("other-owner");
        await this.runtime.SaveManager.SaveSlotAsync(
            coop.Session.State,
            new SaveMetadata(
                "other-owned-slot",
                "Other",
                DateTime.UtcNow,
                DateTime.UtcNow,
                coop.Session.State.Clock.ElapsedSeconds,
                coop.Session.State.GameId,
                coop.Session.State.CurrentSceneId,
                "Party",
                string.Empty,
                SaveCodec.CurrentSchemaVersion,
                HostPlayerId: other.PlayerId));
        var crossOwnerSave = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            SaveId = "other-owned-slot",
            DisplayName = "Hijack",
        }));
        Assert.Equal("not_owner", crossOwnerSave.Code);

        // Host leaving ends the session for everyone so the save slot unlocks and non-hosts return to the menu.
        var hostLeave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.True(hostLeave.SessionEnded);
        Assert.Contains("host ended", hostLeave.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(this.runtime.Sessions.Values, candidate => candidate.State.GameId == coop.GameId);
        var guestAfterHostLeave = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal("game_not_found", guestAfterHostLeave.Code);

        var resumeLobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = host.PlayerId,
            SaveId = "coop-slot",
            ResumeAsLobby = true,
        }));
        Assert.Equal(host.PlayerId, Assert.Single(resumeLobby.Lobby.Members, m => m.IsHost).PlayerId);
        var lobbyId = resumeLobby.Lobby.LobbyId;
        await this.runtime.HandleAsync(new InviteToLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            InviteeId = guest.PlayerId,
        });
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            LobbyId = lobbyId,
            DisplayName = guest.DisplayName,
            Role = 0,
        }));
        var transfer = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new TransferLobbyHostRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = guest.PlayerId,
        }));
        Assert.Contains("Resume Lobby", transfer.Message, StringComparison.OrdinalIgnoreCase);
        var refreshed = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new GetLobbyStateRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
        }));
        Assert.True(refreshed.Lobby.Members.Single(m => m.PlayerId == host.PlayerId).IsHost);

        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = host.PlayerId,
            CharacterId = coop.HostVault.Id,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = guest.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = guest.PlayerId,
            CharacterId = coop.GuestVault.Id,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));
        var resumed = Assert.IsType<LobbyStartedEvent>(await this.runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { coop.HostVault.Id, coop.GuestVault.Id },
        }));
        var resumedSession = this.FindSession(resumed.GameId);
        Assert.Equal(host.PlayerId, resumedSession.HostPlayerId);
        var resumedGuestSave = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = resumed.GameId,
            SaveId = "coop-resumed",
            DisplayName = "Resumed",
        }));
        Assert.Equal("not_host", resumedGuestSave.Code);
        var resumedHostSave = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = resumed.GameId,
            SaveId = "coop-resumed",
            DisplayName = "Resumed",
        }));
        Assert.Equal("coop-resumed", resumedHostSave.SaveId);
    }

    [Fact]
    public async Task SpectatorsAndLobbyOnly_AreReadOnlyAndStrictOwnershipBlocksFallback()
    {
        var coop = await this.StartCoopAsync("authority", withSpectator: true, withLobbyOnly: true);
        var host = coop.Host;
        var guest = coop.Guest;
        var spectator = coop.Spectator!;
        var lobbyOnly = coop.LobbyOnly!;

        var spectatorSnapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(2, spectatorSnapshot.ActiveParty.Length);

        var spectatorMove = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new ExplorationMoveRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
            Dx = 1,
        }));
        Assert.Equal("not_a_player", spectatorMove.Code);
        var spectatorDetail = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal("not_a_player", spectatorDetail.Code);
        var spectatorEquip = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new EquipInventoryItemRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
            EntryId = "anything",
        }));
        Assert.Equal("not_a_player", spectatorEquip.Code);

        var lobbyOnlySnapshot = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = lobbyOnly.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal("game_not_found", lobbyOnlySnapshot.Code);
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyRoleRequest
        {
            PlayerId = lobbyOnly.PlayerId,
            LobbyId = coop.LobbyId,
            TargetPlayerId = lobbyOnly.PlayerId,
            Role = 1,
        }));
        Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = lobbyOnly.PlayerId,
            GameId = coop.GameId,
        }));
        var switchedMove = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new ExplorationMoveRequest
        {
            PlayerId = lobbyOnly.PlayerId,
            GameId = coop.GameId,
            Dx = 1,
        }));
        Assert.Equal("not_a_player", switchedMove.Code);

        var hostActiveId = coop.Session.State.Party.Active.Single(m => m.OwnerId == host.PlayerId).CharacterId;
        var guestActiveId = coop.Session.State.Party.Active.Single(m => m.OwnerId == guest.PlayerId).CharacterId;
        var follow = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetFollowTargetRequest
        {
            PlayerId = spectator.PlayerId,
            LobbyId = coop.LobbyId,
            TargetPlayerId = spectator.PlayerId,
            FollowCharacterId = hostActiveId,
        }));
        Assert.Equal(hostActiveId, follow.Lobby.Members.Single(m => m.PlayerId == spectator.PlayerId).FollowCharacterId);
        var invalidFollow = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new SetFollowTargetRequest
        {
            PlayerId = spectator.PlayerId,
            LobbyId = coop.LobbyId,
            TargetPlayerId = spectator.PlayerId,
            FollowCharacterId = Guid.NewGuid(),
        }));
        Assert.NotEmpty(invalidFollow.Message);
        var overview = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetFollowTargetRequest
        {
            PlayerId = spectator.PlayerId,
            LobbyId = coop.LobbyId,
            TargetPlayerId = spectator.PlayerId,
            FollowCharacterId = null,
        }));
        Assert.Null(overview.Lobby.Members.Single(m => m.PlayerId == spectator.PlayerId).FollowCharacterId);

        // Explicit management/detail targeting another active character is rejected.
        var crossDetail = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            CharacterId = hostActiveId,
        }));
        Assert.Equal("character_not_found", crossDetail.Code);
        var crossEquip = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new EquipInventoryItemRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            CharacterId = hostActiveId,
            EntryId = "anything",
        }));
        Assert.Equal("character_not_found", crossEquip.Code);

        // If a Player loses their active party character, mutations reject instead of falling back to the first party member.
        var session = this.FindSession(coop.GameId);
        var hostMember = session.State.Party.Active.Single(m => m.CharacterId == hostActiveId);
        Assert.NotEqual(Guid.Empty, guestActiveId);
        session.SetState(
            session.State with { Party = new Party(new[] { hostMember }, session.State.Party.Roster) },
            markDirty: false);
        var noCharacterMove = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new ExplorationMoveRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            Dx = 1,
        }));
        Assert.Equal("no_controlled_character", noCharacterMove.Code);
        Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
    }

    [Fact]
    public async Task SharedTimeVoting_RequiresMajorityAndAppliesChangesAtomically()
    {
        var coop = await this.StartCoopAsync("vote");
        var host = coop.Host;
        var guest = coop.Guest;
        var session = coop.Session;
        var hostCharacterId = session.State.Party.Active.Single(m => m.OwnerId == host.PlayerId).CharacterId;
        var guestCharacterId = session.State.Party.Active.Single(m => m.OwnerId == guest.PlayerId).CharacterId;
        var hostCharacter = session.State.Characters[hostCharacterId];
        var oldPrepared = hostCharacter.Spellcasting.PreparedSpells.ToArray();
        var changedPrepared = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" };
        var clockBefore = session.State.Clock.ElapsedSeconds;

        var proposed = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.LongRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = hostCharacterId,
                    PreparedSpellIds = changedPrepared,
                },
            },
        }));
        Assert.True(proposed.Success, proposed.Message);
        var pending = Assert.IsType<GamePendingSharedTimeActionMessage>(proposed.Snapshot.PendingSharedTimeAction);
        Assert.Equal("long_rest", pending.Kind);
        Assert.Equal(2, pending.EligibleCount);
        Assert.Equal(1, pending.YesVotes);
        Assert.Equal(host.PlayerId, pending.InitiatorPlayerId);
        Assert.DoesNotContain(pending.Voters, voter => voter.PlayerId == coop.Host.PlayerId && voter.Status != 1);
        Assert.Equal(clockBefore, session.State.Clock.ElapsedSeconds);
        Assert.Equal(oldPrepared, session.State.Characters[hostCharacterId].Spellcasting.PreparedSpells);
        Assert.False(ExplorationRules.HasSpellPreparationWindow(session.State, hostCharacterId));

        var blockedMove = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new ExplorationMoveRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            Dx = 1,
        }));
        Assert.Equal("shared_time_pending", blockedMove.Code);
        var blockedPrepare = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new PrepareSpellsRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            PreparedSpellIds = changedPrepared,
        }));
        Assert.Equal("shared_time_pending", blockedPrepare.Code);
        var readOnly = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.NotNull(readOnly.PendingSharedTimeAction);
        var pendingSave = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            SaveId = "pending-save",
            DisplayName = "Pre-Rest",
        }));
        Assert.Equal("pending-save", pendingSave.SaveId);
        var savedBeforeAction = await this.runtime.SaveManager.LoadAsync("pending-save");
        Assert.True(savedBeforeAction.Success);
        Assert.Equal(clockBefore, savedBeforeAction.State!.Clock.ElapsedSeconds);
        Assert.Equal(oldPrepared, savedBeforeAction.State.Characters[hostCharacterId].Spellcasting.PreparedSpells);

        var approved = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            ActionId = pending.ActionId,
            Approve = true,
        }));
        Assert.True(approved.Success, approved.Message);
        Assert.Null(approved.Snapshot.PendingSharedTimeAction);
        Assert.Equal(clockBefore + (8 * 3600), session.State.Clock.ElapsedSeconds);
        Assert.Equal(changedPrepared, session.State.Characters[hostCharacterId].Spellcasting.PreparedSpells);
        Assert.False(ExplorationRules.HasSpellPreparationWindow(session.State, hostCharacterId));
        Assert.True(ExplorationRules.HasSpellPreparationWindow(session.State, guestCharacterId));

        // Rejection is atomic and needs no majority when impossible for a two-voter party.
        var clockBeforeReject = session.State.Clock.ElapsedSeconds;
        var rejectProposal = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.ShortRest,
        }));
        var rejectPending = Assert.IsType<GamePendingSharedTimeActionMessage>(rejectProposal.Snapshot.PendingSharedTimeAction);
        var rejected = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            ActionId = rejectPending.ActionId,
            Approve = false,
        }));
        Assert.True(rejected.Success, rejected.Message);
        Assert.Null(rejected.Snapshot.PendingSharedTimeAction);
        Assert.Equal(clockBeforeReject, session.State.Clock.ElapsedSeconds);
        Assert.Contains("rejected", rejected.Message, StringComparison.OrdinalIgnoreCase);

        // Initiator cancel and non-initiator denial.
        var cancelProposal = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.ShortRest,
        }));
        var cancelPending = Assert.IsType<GamePendingSharedTimeActionMessage>(cancelProposal.Snapshot.PendingSharedTimeAction);
        var notInitiator = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new CancelSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            ActionId = cancelPending.ActionId,
        }));
        Assert.Equal("not_initiator", notInitiator.Code);
        var cancelled = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new CancelSharedTimeActionRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            ActionId = cancelPending.ActionId,
        }));
        Assert.True(cancelled.Success, cancelled.Message);
        Assert.Null(cancelled.Snapshot.PendingSharedTimeAction);
        Assert.Equal(clockBeforeReject, session.State.Clock.ElapsedSeconds);

        // Timeout expires without effects.
        this.runtime.SharedTimeVoteTimeout = TimeSpan.FromMilliseconds(150);
        var timeoutProposal = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.ShortRest,
        }));
        Assert.NotNull(timeoutProposal.Snapshot.PendingSharedTimeAction);
        var expired = await this.WaitForNoPendingAsync(host.PlayerId, coop.GameId);
        Assert.Equal(clockBeforeReject, session.State.Clock.ElapsedSeconds);
        Assert.Contains(expired.RecentLog, line => line.Contains("expired", StringComparison.OrdinalIgnoreCase));
        this.runtime.SharedTimeVoteTimeout = TimeSpan.FromSeconds(60);
    }

    [Fact]
    public async Task SharedTimeAttunementAndDisconnectLeaveRules_WorkAtomically()
    {
        var coop = await this.StartCoopAsync("attune-vote");
        var host = coop.Host;
        var guest = coop.Guest;
        var session = coop.Session;
        var content = await this.runtime.ContentLoader.LoadAsync();
        var hostCharacterId = session.State.Party.Active.Single(m => m.OwnerId == host.PlayerId).CharacterId;
        var hostCharacter = session.State.Characters[hostCharacterId];
        var inventory = InventoryRules.AddItem(hostCharacter.Inventory, content.Items, "ring-of-protection").Inventory;
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters)
                {
                    [hostCharacterId] = hostCharacter with { Inventory = inventory },
                },
            },
            markDirty: false);
        var detail = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        var ring = Assert.Single(detail.Inventory, item => item.ItemId == "ring-of-protection");
        var clockBefore = session.State.Clock.ElapsedSeconds;

        var attuneProposal = Assert.IsType<GameCharacterManagementResponse>(await this.runtime.HandleAsync(new AttuneInventoryItemRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            EntryId = ring.EntryId,
        }));
        Assert.True(attuneProposal.Success, attuneProposal.Message);
        var pending = Assert.IsType<GamePendingSharedTimeActionMessage>(attuneProposal.Snapshot.PendingSharedTimeAction);
        Assert.Equal("attune", pending.Kind);
        Assert.Equal(0, attuneProposal.Detail.AttunedCount);
        Assert.Equal(clockBefore, session.State.Clock.ElapsedSeconds);
        var blockedDrop = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new DropInventoryItemRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            EntryId = "anything",
        }));
        Assert.Equal("shared_time_pending", blockedDrop.Code);

        var approved = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            ActionId = pending.ActionId,
            Approve = true,
        }));
        Assert.True(approved.Success, approved.Message);
        Assert.Equal(clockBefore + 3600, session.State.Clock.ElapsedSeconds);
        var after = Assert.IsType<GameCharacterDetailResponse>(await this.runtime.HandleAsync(new GetCharacterDetailRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(1, after.AttunedCount);
        Assert.True(Assert.Single(after.Inventory, item => item.ItemId == "ring-of-protection").Attuned);

        // Initiator disconnect cancels without effects.
        var clockBeforeCancel = session.State.Clock.ElapsedSeconds;
        var disconnectProposal = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.ShortRest,
        }));
        Assert.NotNull(disconnectProposal.Snapshot.PendingSharedTimeAction);
        this.runtime.NotifyPlayerDisconnected(host.PlayerId);
        var afterCancel = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Null(afterCancel.PendingSharedTimeAction);
        Assert.Equal(clockBeforeCancel, session.State.Clock.ElapsedSeconds);
        this.runtime.NotifyPlayerConnected(host.PlayerId);

        // Disconnecting the other voter shrinks the electorate and lets the initiator majority pass.
        var autoProposal = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.ShortRest,
        }));
        Assert.NotNull(autoProposal.Snapshot.PendingSharedTimeAction);
        this.runtime.NotifyPlayerDisconnected(guest.PlayerId);
        var afterAutoPass = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Null(afterAutoPass.PendingSharedTimeAction);
        Assert.Equal(clockBeforeCancel + 3600, session.State.Clock.ElapsedSeconds);
        this.runtime.NotifyPlayerConnected(guest.PlayerId);

        // A non-initiator voter leaving triggers the same re-evaluation; leaving last ends the session.
        var leaveProposal = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.ShortRest,
        }));
        Assert.NotNull(leaveProposal.Snapshot.PendingSharedTimeAction);
        var guestLeave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.True(guestLeave.Success);
        Assert.False(guestLeave.SessionEnded);
        Assert.Equal(clockBeforeCancel + (2 * 3600), session.State.Clock.ElapsedSeconds);
        var hostLeave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.True(hostLeave.SessionEnded);
        Assert.DoesNotContain(this.runtime.Sessions.Values, candidate => candidate.State.GameId == coop.GameId);
    }

    [Fact]
    public async Task GameChat_EnforcesChannelsPrivacySanitizationBlocksPresenceAndSystemNotices()
    {
        var coop = await this.StartCoopAsync("chat", withSpectator: true, withLobbyOnly: true);
        var host = coop.Host;
        var guest = coop.Guest;
        var spectator = coop.Spectator!;

        var party = Assert.IsType<GameChatMessageEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "  hello\u0007 world  ",
        }));
        Assert.Equal("hello world", party.Text);
        Assert.Equal(host.PlayerId, party.SenderId);
        Assert.Equal(host.DisplayName, party.SenderName);
        Assert.Equal(0, party.SenderRole);
        Assert.Equal(GameChatChannel.Party, party.Channel);
        Assert.False(party.IsSystem);

        var guestHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(guestHistory.Messages, message => message.MessageId == party.MessageId);
        var spectatorHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.DoesNotContain(spectatorHistory.Messages, message => message.MessageId == party.MessageId);

        var spectatorParty = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "not allowed",
        }));
        Assert.Equal("chat_rejected", spectatorParty.Code);

        var whisper = Assert.IsType<GameChatMessageEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Whisper,
            RecipientName = guest.DisplayName,
            Text = "psst",
        }));
        Assert.Equal(guest.PlayerId, whisper.RecipientId);
        Assert.Equal(guest.DisplayName, whisper.RecipientName);
        Assert.Equal(1, whisper.SenderRole);
        Assert.Equal(GameChatChannel.Whisper, whisper.Channel);

        var hostHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.DoesNotContain(hostHistory.Messages, message => message.MessageId == whisper.MessageId);
        guestHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(guestHistory.Messages, message => message.MessageId == whisper.MessageId);
        spectatorHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = spectator.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(spectatorHistory.Messages, message => message.MessageId == whisper.MessageId);

        var selfWhisper = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Whisper,
            RecipientName = host.DisplayName,
            Text = "me",
        }));
        Assert.Equal("whisper_self", selfWhisper.Code);
        var unknownWhisper = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Whisper,
            RecipientName = "Nobody",
            Text = "hi",
        }));
        Assert.Equal("whisper_target_not_found", unknownWhisper.Code);
        var systemChat = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.System,
            Text = "fake system",
        }));
        Assert.Equal("chat_rejected", systemChat.Code);
        var emptyChat = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "   ",
        }));
        Assert.Equal("chat_rejected", emptyChat.Code);
        var longChat = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = new string('x', 501),
        }));
        Assert.Equal("chat_rejected", longChat.Code);

        await this.runtime.HandleAsync(new BlockPlayerMessage
        {
            PlayerId = guest.PlayerId,
            TargetPlayerId = host.PlayerId,
        });
        var blocked = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Whisper,
            RecipientName = host.DisplayName,
            Text = "blocked attempt",
        }));
        Assert.Equal("whisper_blocked", blocked.Code);
        Assert.Equal("Cannot whisper that player.", blocked.Message);

        var snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(3, snapshot.SessionParticipants.Length);
        Assert.Contains(snapshot.SessionParticipants, participant =>
            participant.PlayerId == host.PlayerId &&
            participant.Role == 0 &&
            participant.IsHost &&
            participant.PresenceStatus == GamePresenceStatus.Online);
        Assert.Contains(snapshot.SessionParticipants, participant =>
            participant.PlayerId == spectator.PlayerId &&
            participant.Role == 1 &&
            participant.PresenceStatus == GamePresenceStatus.Online);

        var away = Assert.IsType<GamePresenceUpdatedEvent>(await this.runtime.HandleAsync(new SetPresenceRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Away = true,
        }));
        Assert.Equal(GamePresenceStatus.Away, away.PresenceStatus);
        var awaySnapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(GamePresenceStatus.Away, awaySnapshot.SessionParticipants.Single(participant => participant.PlayerId == host.PlayerId).PresenceStatus);
        var awayLobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new GetLobbyStateRequest
        {
            PlayerId = guest.PlayerId,
            LobbyId = coop.LobbyId,
        }));
        Assert.Equal(GamePresenceStatus.Away, awayLobby.Lobby.Members.Single(member => member.PlayerId == host.PlayerId).PresenceStatus);

        // Read-only requests do not clear Away; a real chat/gameplay action does.
        _ = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(GamePresenceStatus.Away, snapshot.SessionParticipants.Single(participant => participant.PlayerId == host.PlayerId).PresenceStatus);
        _ = Assert.IsType<GameChatMessageEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "back",
        }));
        snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(GamePresenceStatus.Online, snapshot.SessionParticipants.Single(participant => participant.PlayerId == host.PlayerId).PresenceStatus);

        // Auto-Away after idle threshold.
        this.runtime.PresenceAwayThreshold = TimeSpan.FromMilliseconds(20);
        await Task.Delay(80);
        Assert.True(this.runtime.RefreshPresenceStates() >= 1);
        snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(GamePresenceStatus.Away, snapshot.SessionParticipants.Single(participant => participant.PlayerId == host.PlayerId).PresenceStatus);
        this.runtime.PresenceAwayThreshold = TimeSpan.FromMinutes(5);
        _ = Assert.IsType<GameChatMessageEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "online again",
        }));

        // Disconnect/reconnect system notices and presence.
        this.runtime.NotifyPlayerDisconnected(guest.PlayerId);
        snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(GamePresenceStatus.Disconnected, snapshot.SessionParticipants.Single(participant => participant.PlayerId == guest.PlayerId).PresenceStatus);
        hostHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(hostHistory.Messages, message => message.IsSystem && message.Text.Contains("disconnected", StringComparison.OrdinalIgnoreCase));
        this.runtime.NotifyPlayerConnected(guest.PlayerId);
        snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Equal(GamePresenceStatus.Online, snapshot.SessionParticipants.Single(participant => participant.PlayerId == guest.PlayerId).PresenceStatus);
        hostHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(hostHistory.Messages, message => message.IsSystem && message.Text.Contains("reconnected", StringComparison.OrdinalIgnoreCase));

        // Late spectator join in InGame emits a system notice and registers presence.
        var late = await this.CreateProfileAsync("chat-late");
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new JoinLobbyRequest
        {
            PlayerId = late.PlayerId,
            LobbyId = coop.LobbyId,
            DisplayName = late.DisplayName,
            Role = 1,
        }));
        snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(snapshot.SessionParticipants, participant => participant.PlayerId == late.PlayerId && participant.Role == 1);
        hostHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(hostHistory.Messages, message => message.IsSystem && message.Text.Contains("joined the session as Spectator", StringComparison.OrdinalIgnoreCase));
        this.runtime.NotifyLobbyMemberExpired(coop.LobbyId, late.PlayerId);
        hostHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(hostHistory.Messages, message => message.IsSystem && message.Text.Contains("grace expired", StringComparison.OrdinalIgnoreCase));

        // Rate limit (20 per rolling minute).
        for (var i = 0; i < 20; i++)
        {
            Assert.IsType<GameChatMessageEvent>(await this.runtime.HandleAsync(new GameChatRequest
            {
                PlayerId = guest.PlayerId,
                GameId = coop.GameId,
                Channel = GameChatChannel.Party,
                Text = $"msg {i}",
            }));
        }

        var rateLimited = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "one too many",
        }));
        Assert.Equal("chat_rejected", rateLimited.Code);
        Assert.Contains("rate limit", rateLimited.Message, StringComparison.OrdinalIgnoreCase);

        // Leaving emits a system notice to remaining participants.
        var guestLeave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.True(guestLeave.Success);
        Assert.False(guestLeave.SessionEnded);
        hostHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.Contains(hostHistory.Messages, message => message.IsSystem && message.Text.Contains("left the session", StringComparison.OrdinalIgnoreCase));
        snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        Assert.DoesNotContain(snapshot.SessionParticipants, participant => participant.PlayerId == guest.PlayerId);
    }

    private async Task<GameSnapshotResponse> WaitForNoPendingAsync(Guid playerId, Guid gameId)
    {
        GameSnapshotResponse? snapshot = null;
        for (var i = 0; i < 80; i++)
        {
            snapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
            {
                PlayerId = playerId,
                GameId = gameId,
            }));
            if (snapshot.PendingSharedTimeAction is null)
            {
                return snapshot;
            }

            await Task.Delay(25);
        }

        return snapshot!;
    }

    [Fact]
    public async Task PartyWideShortRest_AppliesPerVoterHitDiceAtomicallyAndReturnsRollBreakdown()
    {
        var coop = await this.StartCoopAsync("partydice");
        var host = coop.Host;
        var guest = coop.Guest;
        var session = coop.Session;
        var hostCharacterId = session.State.Party.Active.Single(m => m.OwnerId == host.PlayerId).CharacterId;
        var guestCharacterId = session.State.Party.Active.Single(m => m.OwnerId == guest.PlayerId).CharacterId;
        var injuredCharacters = new Dictionary<Guid, Character>(session.State.Characters);
        foreach (var id in new[] { hostCharacterId, guestCharacterId })
        {
            injuredCharacters[id] = injuredCharacters[id] with { CurrentHp = 4 };
        }

        session.SetState(session.State with { Characters = injuredCharacters }, markDirty: false);
        var clockBefore = session.State.Clock.ElapsedSeconds;

        var proposed = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.ShortRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage { CharacterId = hostCharacterId, HitDiceToSpend = 1 },
            },
        }));
        Assert.True(proposed.Success, proposed.Message);
        var pending = Assert.IsType<GamePendingSharedTimeActionMessage>(proposed.Snapshot.PendingSharedTimeAction);
        Assert.Equal("short_rest", pending.Kind);
        Assert.Contains("HostWizard: 1 Hit Die", pending.Description);
        Assert.Equal(1, pending.Voters.Single(voter => voter.PlayerId == host.PlayerId).HitDiceToSpend);
        Assert.Contains("HostWizard: 1 Hit Die", pending.Voters.Single(voter => voter.PlayerId == host.PlayerId).ChoiceSummary);

        // Invalid voter allocation rejects without consuming the vote or changing state.
        var invalidVote = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            ActionId = pending.ActionId,
            Approve = true,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage { CharacterId = guestCharacterId, HitDiceToSpend = 2 },
            },
        }));
        Assert.Equal("invalid_rest_choice", invalidVote.Code);
        Assert.Equal(clockBefore, session.State.Clock.ElapsedSeconds);
        Assert.NotNull(Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        })).PendingSharedTimeAction);

        var approved = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            ActionId = pending.ActionId,
            Approve = true,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage { CharacterId = guestCharacterId, HitDiceToSpend = 1 },
            },
        }));
        Assert.True(approved.Success, approved.Message);
        Assert.Null(approved.Snapshot.PendingSharedTimeAction);
        Assert.Equal(clockBefore + 3600, session.State.Clock.ElapsedSeconds);
        Assert.True(session.State.Characters[hostCharacterId].CurrentHp > 4);
        Assert.True(session.State.Characters[guestCharacterId].CurrentHp > 4);
        Assert.Equal(0, session.State.Characters[hostCharacterId].Progression.TotalLevel - session.State.Characters[hostCharacterId].Progression.HitDiceSpent.Values.Sum());
        Assert.Equal(0, session.State.Characters[guestCharacterId].Progression.TotalLevel - session.State.Characters[guestCharacterId].Progression.HitDiceSpent.Values.Sum());
        Assert.Contains("HostWizard: 1 Hit Die", approved.Message);
        Assert.Contains("GuestWizard: 1 Hit Die", approved.Message);
        Assert.Contains("rolled", approved.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("HP 4/", approved.Message);
        Assert.NotNull(approved.Snapshot.Rest);
        Assert.False(approved.Snapshot.PartyDefeated);
        Assert.False(approved.Snapshot.PartyAllIncapacitated);
    }

    [Fact]
    public async Task CoopLongRest_AppliesEachVotersPersonalChoicesAndExposesRestCooldownMetadata()
    {
        var coop = await this.StartCoopAsync("partylong");
        var host = coop.Host;
        var guest = coop.Guest;
        var session = coop.Session;
        var hostCharacterId = session.State.Party.Active.Single(m => m.OwnerId == host.PlayerId).CharacterId;
        var guestCharacterId = session.State.Party.Active.Single(m => m.OwnerId == guest.PlayerId).CharacterId;
        var hostPrepared = new[] { "alarm", "burning-hands", "color-spray", "comprehend-languages" };
        var guestPrepared = new[] { "alarm", "burning-hands", "color-spray", "charm-person" };

        var proposed = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new ExplorationRestRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            RestKind = (int)RestKind.LongRest,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage { CharacterId = hostCharacterId, PreparedSpellIds = hostPrepared },
            },
        }));
        Assert.True(proposed.Success, proposed.Message);
        var pending = Assert.IsType<GamePendingSharedTimeActionMessage>(proposed.Snapshot.PendingSharedTimeAction);
        Assert.Contains("HostWizard: changes prepared spells", pending.Description);

        var approved = Assert.IsType<GameActionResponse>(await this.runtime.HandleAsync(new VoteSharedTimeActionRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            ActionId = pending.ActionId,
            Approve = true,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage { CharacterId = guestCharacterId, PreparedSpellIds = guestPrepared },
            },
        }));
        Assert.True(approved.Success, approved.Message);
        Assert.Equal(8 * 3600, session.State.Clock.ElapsedSeconds);
        Assert.Equal(hostPrepared, session.State.Characters[hostCharacterId].Spellcasting.PreparedSpells);
        Assert.Equal(guestPrepared, session.State.Characters[guestCharacterId].Spellcasting.PreparedSpells);
        Assert.False(ExplorationRules.HasSpellPreparationWindow(session.State, hostCharacterId));
        Assert.False(ExplorationRules.HasSpellPreparationWindow(session.State, guestCharacterId));
        Assert.NotNull(approved.Snapshot.Rest);
        Assert.Equal(8 * 3600, approved.Snapshot.Rest!.LastLongRestCompletedSeconds);
        Assert.Equal(24 * 3600, approved.Snapshot.Rest.NextLongRestAvailableSeconds);
        Assert.Equal(16 * 3600, approved.Snapshot.Rest.LongRestCooldownSeconds);
        Assert.Null(approved.Snapshot.Rest.ActiveRestKind);
    }

    [Fact]
    public async Task PartyDefeat_IsNeverSaved_CheckpointRetained_AndManualSaveRejected()
    {
        var owner = await this.CreateProfileAsync("defeated");
        var started = await this.StartSoloAsync(owner, "FallenWizard", "watchtower-village");
        var session = this.FindSession(started.GameId);
        var characterId = session.State.Party.Active[0].CharacterId;
        var injured = new Dictionary<Guid, Character>(session.State.Characters)
        {
            [characterId] = session.State.Characters[characterId] with { CurrentHp = 7 },
        };
        session.SetState(session.State with { Characters = injured }, markDirty: false);
        var checkpointSave = Assert.IsType<SaveCompletedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
            SaveId = "defeat-checkpoint",
            DisplayName = "Pre-Defeat Checkpoint",
        }));

        // Entering combat captures a checkpoint autosave; the active save now holds living party state.
        session.SetState(session.State with { ActiveCombat = new CombatState(Guid.NewGuid()) });
        var activeCheckpoint = await this.runtime.SaveManager.LoadAsync(session.SaveId);
        Assert.True(activeCheckpoint.Success, activeCheckpoint.Error);
        Assert.Equal(7, activeCheckpoint.State!.Characters[characterId].CurrentHp);
        Assert.False(activeCheckpoint.State.Characters[characterId].IsDead);

        // Defeat (all active party members dead) is never persisted.
        var dead = new Dictionary<Guid, Character>(session.State.Characters)
        {
            [characterId] = session.State.Characters[characterId] with { CurrentHp = 0, IsDead = true },
        };
        session.SetState(session.State with { ActiveCombat = null, Characters = dead });
        var defeatSnapshot = Assert.IsType<GameSnapshotResponse>(await this.runtime.HandleAsync(new GetGameSnapshotRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(defeatSnapshot.PartyDefeated);
        Assert.True(defeatSnapshot.PartyAllIncapacitated);
        Assert.True(defeatSnapshot.ActiveParty[0].IsDead);
        Assert.NotNull(defeatSnapshot.Rest);
        Assert.False(session.Autosave.HasPending);
        session.RequestAutosave();
        Assert.False(session.Autosave.HasPending);
        var flushed = await session.FlushAutosaveAsync();
        Assert.True(flushed.Success);
        Assert.False(session.Autosave.HasPending);

        var manualSave = Assert.IsType<SaveFailedEvent>(await this.runtime.HandleAsync(new SaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
            SaveId = "defeat-checkpoint",
            DisplayName = "Should Fail",
        }));
        Assert.Equal("party_defeated", manualSave.Code);

        var activeAfterDefeat = await this.runtime.SaveManager.LoadAsync(session.SaveId);
        Assert.True(activeAfterDefeat.Success, activeAfterDefeat.Error);
        Assert.False(ExplorationRules.IsPartyDefeated(activeAfterDefeat.State!));
        Assert.False(activeAfterDefeat.State!.Characters[characterId].IsDead);
        var manualAfterDefeat = await this.runtime.SaveManager.LoadAsync("defeat-checkpoint");
        Assert.True(manualAfterDefeat.Success, manualAfterDefeat.Error);
        Assert.Equal(7, manualAfterDefeat.State!.Characters[characterId].CurrentHp);

        // Host leaving ends the session, unlocks the slot, and still never writes the defeat.
        var leave = Assert.IsType<LeaveGameResponse>(await this.runtime.HandleAsync(new LeaveGameRequest
        {
            PlayerId = owner.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(leave.SessionEnded);
        var reloaded = await this.runtime.SaveManager.LoadAsync(session.SaveId);
        Assert.True(reloaded.Success, reloaded.Error);
        Assert.False(ExplorationRules.IsPartyDefeated(reloaded.State!));
        var loaded = Assert.IsType<GameRestoredEvent>(await this.runtime.HandleAsync(new LoadGameRequest
        {
            PlayerId = owner.PlayerId,
            SaveId = session.SaveId,
        }));
        Assert.NotEqual(Guid.Empty, loaded.GameId);
        _ = checkpointSave;
    }

    [Fact]
    public async Task GameChat_LanguageModeFiltersUnknownViewersAndValidatesKnowledge()
    {
        var coop = await this.StartCoopAsync("langchat");
        var host = coop.Host;
        var guest = coop.Guest;
        var session = coop.Session;
        var hostCharacterId = session.State.Party.Active.Single(member => member.OwnerId == host.PlayerId).CharacterId;
        var guestCharacterId = session.State.Party.Active.Single(member => member.OwnerId == guest.PlayerId).CharacterId;
        var hostCharacter = session.State.Characters[hostCharacterId] with { Languages = new[] { "common", "elvish" } };
        var guestCharacter = session.State.Characters[guestCharacterId] with { Languages = new[] { "common" } };
        session.SetState(
            session.State with
            {
                Characters = new Dictionary<Guid, Character>(session.State.Characters)
                {
                    [hostCharacterId] = hostCharacter,
                    [guestCharacterId] = guestCharacter,
                },
            },
            markDirty: false);

        var sent = Assert.IsType<GameChatMessageEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "the password is moonrise",
            LanguageId = "elvish",
        }));
        Assert.Equal("elvish", sent.LanguageId);
        Assert.Equal("Elvish", sent.LanguageName);
        Assert.Equal("the password is moonrise", sent.Text);

        var hostHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
        }));
        var hostCopy = Assert.Single(hostHistory.Messages, message => message.MessageId == sent.MessageId);
        Assert.Equal("the password is moonrise", hostCopy.Text);
        Assert.Equal("Elvish", hostCopy.LanguageName);

        var guestHistory = Assert.IsType<GameChatHistoryResponse>(await this.runtime.HandleAsync(new GetGameChatRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
        }));
        var guestCopy = Assert.Single(guestHistory.Messages, message => message.MessageId == sent.MessageId);
        Assert.DoesNotContain("moonrise", guestCopy.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("do not understand", guestCopy.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Elvish", guestCopy.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Elvish", guestCopy.LanguageName);

        var pushedCopy = this.runtime.TailorGameChatMessage(coop.GameId, guest.PlayerId, sent);
        Assert.DoesNotContain("moonrise", pushedCopy.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("the password is moonrise", this.runtime.TailorGameChatMessage(coop.GameId, host.PlayerId, sent).Text);

        var guestUnknown = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = guest.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "hello",
            LanguageId = "dwarvish",
        }));
        Assert.Equal("language_not_known", guestUnknown.Code);
        var badLanguage = Assert.IsType<LobbyErrorEvent>(await this.runtime.HandleAsync(new GameChatRequest
        {
            PlayerId = host.PlayerId,
            GameId = coop.GameId,
            Channel = GameChatChannel.Party,
            Text = "hello",
            LanguageId = "klingon",
        }));
        Assert.Equal("language_unknown", badLanguage.Code);
    }

    private async Task<CreateProfileResponse> CreateProfileAsync(string username)
        => Assert.IsType<CreateProfileResponse>(await this.runtime.HandleAsync(new CreateProfileRequest
        {
            Username = username,
            Password = "secret",
        }));

    private async Task<SoloStarted> StartSoloAsync(CreateProfileResponse profile, string characterName, string sceneId)
    {
        var vault = await this.CreateVaultWizardAsync(profile.PlayerId, characterName);
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = profile.Username + " Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = sceneId },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = vault.Id,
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
            ActivePartyCharacterIds = new[] { vault.Id },
        }));
        return new SoloStarted(profile, vault, started.GameId, started.SaveId);
    }

    private async Task<CoopStarted> StartCoopAsync(string prefix, bool withSpectator = false, bool withLobbyOnly = false)
    {
        var host = await this.CreateProfileAsync(prefix + "-host");
        var guest = await this.CreateProfileAsync(prefix + "-guest");
        var hostVault = await this.CreateVaultWizardAsync(host.PlayerId, "HostWizard");
        var guestVault = await this.CreateVaultWizardAsync(guest.PlayerId, "GuestWizard");
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = host.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = prefix + " Table",
                WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" },
                SceneId = "watchtower-village",
                Visibility = 0,
                MaxPlayers = 4,
            },
        }));
        var lobbyId = lobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            LobbyId = lobbyId,
            DisplayName = guest.DisplayName,
            Role = 0,
        }));
        CreateProfileResponse? spectator = null;
        if (withSpectator)
        {
            spectator = await this.CreateProfileAsync(prefix + "-spec");
            Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new JoinLobbyRequest
            {
                PlayerId = spectator.PlayerId,
                LobbyId = lobbyId,
                DisplayName = spectator.DisplayName,
                Role = 1,
            }));
        }

        CreateProfileResponse? lobbyOnly = null;
        if (withLobbyOnly)
        {
            lobbyOnly = await this.CreateProfileAsync(prefix + "-lobby");
            Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new JoinLobbyRequest
            {
                PlayerId = lobbyOnly.PlayerId,
                LobbyId = lobbyId,
                DisplayName = lobbyOnly.DisplayName,
                Role = 2,
            }));
        }

        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = host.PlayerId,
            CharacterId = hostVault.Id,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = guest.PlayerId,
            LobbyId = lobbyId,
            TargetPlayerId = guest.PlayerId,
            CharacterId = guestVault.Id,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await this.runtime.HandleAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await this.runtime.HandleAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { hostVault.Id, guestVault.Id },
        }));
        var session = this.FindSession(started.GameId);
        return new CoopStarted(host, guest, spectator, lobbyOnly, hostVault, guestVault, lobbyId, started.GameId, session);
    }

    private GameSession FindSession(Guid gameId)
        => this.runtime.Sessions.Values.Single(session => session.State.GameId == gameId);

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

    private sealed record SoloStarted(CreateProfileResponse Profile, Character Vault, Guid GameId, string SaveId);

    private sealed record CoopStarted(
        CreateProfileResponse Host,
        CreateProfileResponse Guest,
        CreateProfileResponse? Spectator,
        CreateProfileResponse? LobbyOnly,
        Character HostVault,
        Character GuestVault,
        Guid LobbyId,
        Guid GameId,
        GameSession Session);
}

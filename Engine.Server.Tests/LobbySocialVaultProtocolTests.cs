namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class LobbySocialVaultProtocolTests
{
    private static T RoundTrip<T>(T message)
    {
        var bytes = MessagePackSerializer.Serialize(message);
        var result = MessagePackSerializer.Deserialize<T>(bytes);
        Assert.NotNull(result);
        Assert.Equal(bytes, MessagePackSerializer.Serialize(result));
        return result;
    }

    [Fact]
    public void ProfileAndLobbyRequests_RoundTrip()
    {
        var createRequest = RoundTrip(new CreateProfileRequest { Username = "Aria", Password = "secret", Avatar = "a1", Color = "#fff" });
        Assert.Equal("Aria", createRequest.Username);
        Assert.Equal("secret", createRequest.Password);
        var created = RoundTrip(new CreateProfileResponse { PlayerId = Guid.NewGuid(), Username = "Aria", DisplayName = "Aria", FriendTag = "aria#1234" });
        Assert.Equal("aria#1234", created.FriendTag);
        Assert.Equal("Aria", created.Username);
        Assert.Equal("secret", RoundTrip(new AuthenticateProfileRequest { Username = "Aria", Password = "secret" }).Password);
        Assert.Equal("Aria", RoundTrip(new ProfileAuthenticatedResponse { PlayerId = created.PlayerId, Username = "Aria", DisplayName = "Aria", FriendTag = "aria#1234" }).Username);

        var settings = new LobbySettingsMessage
        {
            Name = "Table",
            Visibility = 1,
            MaxPlayers = 4,
            MaxSpectators = 8,
            Password = "pw",
            SceneId = "collapsed-watchtower",
            MulticlassingEnabled = true,
            MilestoneLeveling = true,
            EncumbranceVariant = true,
            WeightlessCoins = true,
            WorldCreation = new WorldCreationSettingsMessage
            {
                ModPackIds = new[] { "pack-1" },
            },
        };
        Assert.Equal("Table", RoundTrip(new CreateLobbyRequest { PlayerId = created.PlayerId, DisplayName = "Aria", Settings = settings }).Settings.Name);
        var join = RoundTrip(new JoinLobbyRequest { PlayerId = Guid.NewGuid(), LobbyId = Guid.NewGuid(), JoinCode = "ABC123", DisplayName = "Borin", Role = 0, Password = "pw" });
        Assert.Equal("ABC123", join.JoinCode);
        Assert.Equal("pw", join.Password);
        var lobbyId = Guid.NewGuid();
        var summary = new PublicLobbySummaryMessage
        {
            LobbyId = lobbyId,
            JoinCode = "ABC123",
            Name = "Open Table",
            Visibility = 0,
            Status = 0,
            PlayerCount = 1,
            MaxPlayers = 6,
            SpectatorCount = 0,
            MaxSpectators = 16,
        };
        var lobbies = RoundTrip(new PublicLobbyListResponse { PlayerId = created.PlayerId, Lobbies = new[] { summary } });
        Assert.Equal(lobbyId, lobbies.Lobbies[0].LobbyId);
        Assert.Equal("ABC123", lobbies.Lobbies[0].JoinCode);
        Assert.Equal(6, lobbies.Lobbies[0].MaxPlayers);
        Assert.Equal(created.PlayerId, RoundTrip(new ListPublicLobbiesRequest { PlayerId = created.PlayerId }).PlayerId);
        Assert.Equal(created.PlayerId, RoundTrip(new LeaveLobbyRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid() }).PlayerId);
        Assert.Equal("Table", RoundTrip(new UpdateLobbySettingsRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), Settings = settings }).Settings.Name);
        Assert.Equal(1, RoundTrip(new SetLobbyRoleRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), TargetPlayerId = Guid.NewGuid(), Role = 1 }).Role);
        Assert.True(RoundTrip(new SetLobbyReadyRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), Ready = true }).Ready);
        Assert.Null(RoundTrip(new SetFollowTargetRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), TargetPlayerId = Guid.NewGuid(), FollowCharacterId = null }).FollowCharacterId);
        Assert.Single(RoundTrip(new StartLobbyRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), ActivePartyCharacterIds = new[] { Guid.NewGuid() } }).ActivePartyCharacterIds!);
        var targetId = Guid.NewGuid();
        Assert.Equal(targetId, RoundTrip(new KickLobbyMemberRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), TargetPlayerId = targetId }).TargetPlayerId);
        Assert.Equal(targetId, RoundTrip(new TransferLobbyHostRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), TargetPlayerId = targetId }).TargetPlayerId);
        Assert.Equal(targetId, RoundTrip(new InviteToLobbyRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), InviteeId = targetId }).InviteeId);
        Assert.Equal("hi", RoundTrip(new LobbyChatRequest { PlayerId = created.PlayerId, LobbyId = Guid.NewGuid(), Channel = 2, Text = "hi" }).Text);
    }

    [Fact]
    public void LobbyStateAndEvents_RoundTrip()
    {
        var lobbyId = Guid.NewGuid();
        var member = new LobbyMemberMessage
        {
            PlayerId = Guid.NewGuid(),
            DisplayName = "Host",
            Role = 0,
            IsReady = true,
            IsHost = true,
            IsOnline = true,
            JoinOrder = 0,
            StagedCharacterId = Guid.NewGuid(),
            FollowCharacterId = Guid.NewGuid(),
        };
        var state = new LobbyStateMessage
        {
            LobbyId = lobbyId,
            JoinCode = "ABC123",
            Status = 1,
            Settings = new LobbySettingsMessage { Name = "Table" },
            Members = new[] { member },
        };
        var updated = RoundTrip(new LobbyStateUpdatedEvent { Lobby = state });
        Assert.Equal(lobbyId, updated.Lobby.LobbyId);
        Assert.Equal(0, updated.Lobby.Members[0].Role);
        var started = RoundTrip(new LobbyStartedEvent { Lobby = state, GameId = Guid.NewGuid(), SaveId = "slot" });
        Assert.Equal("slot", started.SaveId);
        Assert.Equal(lobbyId, RoundTrip(new LobbyClosedEvent { LobbyId = lobbyId }).LobbyId);

        var chat = RoundTrip(new LobbyChatMessageEvent
        {
            MessageId = Guid.NewGuid(),
            LobbyId = lobbyId,
            SenderId = member.PlayerId,
            SenderName = "Host",
            SenderRole = 0,
            Channel = 2,
            Text = "hello",
            GameElapsedSeconds = 60,
            TimestampUtcTicks = 123,
        });
        Assert.Equal("hello", chat.Text);
        Assert.Equal("rate_limit", RoundTrip(new LobbyErrorEvent { Code = "rate_limit", Message = "Slow down" }).Code);
    }

    [Fact]
    public void VaultMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var vaultId = Guid.NewGuid();
        var summary = RoundTrip(new VaultCharacterSummaryMessage
        {
            VaultCharacterId = vaultId,
            OwnerPlayerId = playerId,
            Name = "Aria",
            ClassId = "fighter",
            SpeciesId = "human",
            Level = 1,
            CurrentVersion = 2,
            CreatedAtTicks = 10,
            UpdatedAtTicks = 20,
            CampaignId = "watchtower-frontier",
            CampaignName = "Watchtower Frontier Tutorial",
            WorldName = "Test World",
            SourceSaveId = "save-a",
            SourceSaveName = "Save A",
            OriginVaultCharacterId = vaultId,
            IsBranch = true,
            IsOrphaned = false,
            IsLinked = true,
            IsCopy = false,
            IsOriginal = false,
            LinkedSaveNames = new[] { "Save A" },
        });
        Assert.Equal(vaultId, summary.VaultCharacterId);
        Assert.Equal("watchtower-frontier", summary.CampaignId);
        Assert.Equal("Watchtower Frontier Tutorial", summary.CampaignName);
        Assert.Equal("Test World", summary.WorldName);
        Assert.Equal("save-a", summary.SourceSaveId);
        Assert.Equal("Save A", summary.SourceSaveName);
        Assert.Equal(vaultId, summary.OriginVaultCharacterId);
        Assert.True(summary.IsBranch);
        Assert.False(summary.IsOrphaned);
        Assert.True(summary.IsLinked);
        Assert.False(summary.IsCopy);
        Assert.False(summary.IsOriginal);
        Assert.Equal(new[] { "Save A" }, summary.LinkedSaveNames);
        var copied = RoundTrip(new VaultCharacterCopiedEvent
        {
            PlayerId = playerId,
            SourceVaultCharacterId = vaultId,
            Character = summary,
        });
        Assert.Equal(vaultId, copied.SourceVaultCharacterId);
        var recoverable = RoundTrip(new ListRecoverableVaultCharactersResponse
        {
            PlayerId = playerId,
            Candidates = new[]
            {
                new RecoverableVaultCharacterMessage
                {
                    SourceKind = "save",
                    SourceId = "save-a",
                    SourceLabel = "Save A",
                    CampaignCharacterId = Guid.NewGuid(),
                    Name = "Aria",
                    ClassId = "fighter",
                    SpeciesId = "human",
                    Level = 4,
                },
            },
        });
        Assert.Single(recoverable.Candidates);
        Assert.Equal("save", RoundTrip(new RecoverVaultCharacterRequest { PlayerId = playerId, SourceKind = "save", SourceId = "save-a", CampaignCharacterId = Guid.NewGuid() }).SourceKind);
        Assert.Equal("save", RoundTrip(new VaultCharacterRecoveredEvent { PlayerId = playerId, SourceKind = "save", SourceId = "save-a", Character = summary }).SourceKind);
        var list = RoundTrip(new VaultListResponse { PlayerId = playerId, Characters = new[] { summary } });
        Assert.Single(list.Characters);
        Assert.Equal(playerId, RoundTrip(new ListVaultCharactersRequest { PlayerId = playerId }).PlayerId);
        Assert.Equal(2, RoundTrip(new GetVaultCharacterRequest { PlayerId = playerId, VaultCharacterId = vaultId, Version = 2 }).Version);
        var deleteRequest = RoundTrip(new DeleteVaultCharacterRequest { PlayerId = playerId, VaultCharacterId = vaultId, Unlink = true });
        Assert.Equal(vaultId, deleteRequest.VaultCharacterId);
        Assert.True(deleteRequest.Unlink);
        var imported = RoundTrip(new ImportVaultCharacterResponse
        {
            PlayerId = playerId,
            CampaignCharacterId = Guid.NewGuid(),
            VaultCharacterId = vaultId,
            BaseVersion = 2,
        });
        Assert.Equal(2, imported.BaseVersion);
        Assert.Equal(vaultId, RoundTrip(new ImportVaultCharacterRequest { PlayerId = playerId, VaultCharacterId = vaultId, CampaignCharacterId = imported.CampaignCharacterId, Version = 2 }).VaultCharacterId);
        Assert.Equal(2, RoundTrip(new SyncVaultCharacterRequest { PlayerId = playerId, VaultCharacterId = vaultId, BaseVersion = 2 }).BaseVersion);
        var synced = RoundTrip(new VaultCharacterSyncedEvent { VaultCharacterId = vaultId, ResultVaultCharacterId = Guid.NewGuid(), Version = 3, BranchCreated = true });
        Assert.True(synced.BranchCreated);
    }

    [Fact]
    public void GameSnapshotAndExplorationMessages_RoundTrip()
    {
        var gameId = Guid.NewGuid();
        var characterId = Guid.NewGuid();
        var playerId = Guid.NewGuid();
        var snapshot = new GameSnapshotResponse
        {
            GameId = gameId,
            SceneId = "collapsed-watchtower",
            SceneName = "Collapsed Watchtower",
            SceneDescription = "A sample dungeon.",
            Width = 6,
            Height = 4,
            TerrainRows = new[] { "######", "#....#", "#....#", "##.###" },
            ActiveParty = new[]
            {
                new GamePartyMemberSnapshotMessage
                {
                    CharacterId = characterId,
                    OwnerId = playerId,
                    Name = "Aria",
                    ClassId = "fighter",
                    Level = 1,
                    CurrentHp = 12,
                    MaxHp = 12,
                    ArmorClass = 16,
                    X = 1,
                    Y = 1,
                    Z = 5,
                },
            },
            ElapsedSeconds = 30,
            InCombat = false,
            Doors = new[]
            {
                new GameDoorSnapshotMessage
                {
                    DoorId = "entry-door",
                    X = 2,
                    Y = 3,
                    Locked = true,
                    Unlocked = false,
                    Open = false,
                    UnlockDC = 12,
                },
            },
            Traps = new[]
            {
                new GameTrapSnapshotMessage
                {
                    TrapId = "spike-trap",
                    Name = "Spike Trap",
                    Detected = true,
                    DisarmDC = 13,
                    DisarmSkill = "Dexterity (Sleight of Hand)",
                    X = 2,
                    Y = 2,
                },
            },
        };
        var response = RoundTrip(new GameActionResponse { Success = true, Message = "Moved.", Snapshot = snapshot });
        Assert.True(response.Success);
        Assert.Equal(gameId, response.Snapshot.GameId);
        Assert.Equal(characterId, response.Snapshot.ActiveParty[0].CharacterId);
        Assert.Equal(5, response.Snapshot.ActiveParty[0].Z);
        Assert.Equal(6, response.Snapshot.Width);
        Assert.Equal("entry-door", response.Snapshot.Doors[0].DoorId);
        Assert.Equal(12, response.Snapshot.Doors[0].UnlockDC);
        Assert.Equal("spike-trap", response.Snapshot.Traps[0].TrapId);
        Assert.Equal(13, response.Snapshot.Traps[0].DisarmDC);
        Assert.Equal(2, response.Snapshot.Traps[0].X);
        Assert.Equal(playerId, RoundTrip(new GetGameSnapshotRequest { PlayerId = playerId, GameId = gameId }).PlayerId);
        var move = RoundTrip(new ExplorationMoveRequest { PlayerId = playerId, GameId = gameId, Dx = 1, Dy = 0 });
        Assert.Equal(1, move.Dx);
        Assert.Equal(playerId, RoundTrip(new ExplorationSearchRequest { PlayerId = playerId, GameId = gameId }).PlayerId);
        var door = RoundTrip(new ExplorationDoorActionRequest { PlayerId = playerId, GameId = gameId, DoorId = "entry-door", Action = "pick" });
        Assert.Equal("pick", door.Action);
        var trap = RoundTrip(new ExplorationDisarmTrapRequest { PlayerId = playerId, GameId = gameId, TrapId = "spike-trap" });
        Assert.Equal("spike-trap", trap.TrapId);
        var combat = RoundTrip(new GameCombatSnapshotMessage
        {
            CombatId = Guid.NewGuid(),
            Round = 2,
            Phase = 0,
            CurrentActorId = characterId,
            Combatants = new[]
            {
                new GameCombatantSnapshotMessage
                {
                    Id = characterId,
                    Name = "Aria",
                    Team = "party",
                    IsPlayerCharacter = true,
                    Hp = 12,
                    MaxHp = 12,
                    ArmorClass = 16,
                    Initiative = 19,
                    X = 1,
                    Y = 1,
                    Z = 0,
                    IsCurrentTurn = true,
                    Actions = 1,
                    BonusActions = 1,
                    Reactions = 1,
                    MovementFeet = 30,
                },
            },
        });
        Assert.Equal(2, combat.Round);
        Assert.True(combat.Combatants[0].IsCurrentTurn);
        Assert.Equal(characterId, RoundTrip(new CombatAttackRequest { PlayerId = playerId, GameId = gameId, TargetId = characterId }).TargetId);
        Assert.Equal(1, RoundTrip(new CombatMoveRequest { PlayerId = playerId, GameId = gameId, Dx = 1, Dy = 0 }).Dx);
        Assert.Equal(playerId, RoundTrip(new CombatEndTurnRequest { PlayerId = playerId, GameId = gameId }).PlayerId);
        Assert.Equal("dash", RoundTrip(new CombatSpecialActionRequest { PlayerId = playerId, GameId = gameId, Action = "dash" }).Action);
        Assert.Equal("second-wind", RoundTrip(new CombatBonusActionRequest { PlayerId = playerId, GameId = gameId, Action = "second-wind" }).Action);
        var detail = new GameCharacterDetailResponse
        {
            CharacterId = characterId,
            Name = "Aria",
            ClassId = "fighter",
            ClassName = "Fighter",
            SpeciesId = "human",
            SpeciesName = "Human",
            BackgroundId = "soldier",
            BackgroundName = "Soldier",
            Level = 1,
            CurrentHp = 12,
            MaxHp = 12,
            ArmorClass = 16,
            Initiative = 2,
            Speed = 30,
            ProficiencyBonus = 2,
            HitDie = 10,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 15 },
            SavingThrows = new[] { "Strength", "Constitution" },
            Skills = new[] { "athletics" },
            Features = new[] { new GameFeatureSummaryMessage { Id = "second-wind-1", Name = "Second Wind", RemainingUses = 2, MaxUses = 2 } },
            Inventory = new[] { new GameInventoryEntryMessage { EntryId = "entry-0", ItemId = "longsword", Name = "Longsword", Quantity = 1, EquippedSlot = 1 } },
            Equipped = new[] { new GameEquippedItemMessage { Slot = 1, EntryId = "entry-0", ItemId = "longsword", Name = "Longsword" } },
            Currency = new Dictionary<string, int> { ["gp"] = 8 },
            TotalWeight = 3,
            CarryCapacity = 225,
        };
        var action = RoundTrip(new GameInventoryActionResponse { Success = true, Message = "Equipped", Detail = detail });
        Assert.Equal("Aria", action.Detail.Name);
        Assert.Equal("longsword", action.Detail.Inventory[0].ItemId);
        Assert.Equal(characterId, RoundTrip(new GetCharacterDetailRequest { PlayerId = playerId, GameId = gameId, CharacterId = characterId }).CharacterId);
        Assert.Equal("entry-0", RoundTrip(new EquipInventoryItemRequest { PlayerId = playerId, GameId = gameId, EntryId = "entry-0" }).EntryId);
        Assert.Equal("entry-0", RoundTrip(new UnequipInventoryItemRequest { PlayerId = playerId, GameId = gameId, EntryId = "entry-0", Slot = 1 }).EntryId);
        Assert.Equal("quiver", RoundTrip(new InsertIntoContainerRequest { PlayerId = playerId, GameId = gameId, ContainerEntryId = "quiver", ItemEntryId = "arrows", Quantity = 20 }).ContainerEntryId);
        Assert.Equal("arrows", RoundTrip(new ExtractFromContainerRequest { PlayerId = playerId, GameId = gameId, ContainerEntryId = "quiver", ContainedEntryId = "arrows", Quantity = 20 }).ContainedEntryId);
    }

    [Fact]
    public void SocialMessages_RoundTrip()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.Equal(b, RoundTrip(new SendFriendRequestMessage { PlayerId = a, TargetPlayerId = b }).TargetPlayerId);
        Assert.True(RoundTrip(new RespondFriendRequestMessage { PlayerId = b, FromPlayerId = a, Accept = true }).Accept);
        Assert.Equal(b, RoundTrip(new RemoveFriendMessage { PlayerId = a, FriendId = b }).FriendId);
        Assert.Equal(b, RoundTrip(new BlockPlayerMessage { PlayerId = a, TargetPlayerId = b }).TargetPlayerId);
        Assert.Equal(a, RoundTrip(new ListFriendsRequest { PlayerId = a }).PlayerId);
        var pending = RoundTrip(new PendingFriendRequestsResponse
        {
            PlayerId = b,
            Requests = new[]
            {
                new PendingFriendRequestMessage { FromPlayerId = a, DisplayName = "A", FriendTag = "a#1", CreatedAtTicks = 7 },
            },
        });
        Assert.Equal(a, pending.Requests[0].FromPlayerId);
        Assert.Equal("a#1", pending.Requests[0].FriendTag);
        Assert.Equal(b, RoundTrip(new ListPendingFriendRequestsRequest { PlayerId = b }).PlayerId);
        var list = RoundTrip(new FriendListUpdatedEvent
        {
            PlayerId = a,
            Friends = new[] { new FriendProfileMessage { PlayerId = b, DisplayName = "B", FriendTag = "b#1", Presence = 2 } },
        });
        Assert.Equal(2, list.Friends[0].Presence);
        Assert.Equal(a, RoundTrip(new FriendRequestReceivedEvent { FromPlayerId = a, ToPlayerId = b, CreatedAtTicks = 5 }).FromPlayerId);
        Assert.Equal(2, RoundTrip(new PresenceUpdatedEvent { PlayerId = a, Status = 2, UpdatedAtTicks = 9 }).Status);
    }

    [Fact]
    public void WorldPreviewAndStartingSiteSelection_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var request = RoundTrip(new PreviewProceduralWorldRequest
        {
            PlayerId = playerId,
            WorldCreation = new WorldCreationSettingsMessage
            {
                CampaignId = "endless-frontier",
                WorldSeed = 4242UL,
                WorldSize = 1,
                StartingSiteId = "site-settlement-2",
            },
        });
        Assert.Equal(playerId, request.PlayerId);
        Assert.Equal("site-settlement-2", request.WorldCreation.StartingSiteId);

        var response = RoundTrip(new PreviewProceduralWorldResponse
        {
            Success = true,
            Message = "World preview generated.",
            WorldSeed = 4242UL,
            WorldName = "Preview",
            ThemeId = "wilds-borderlands",
            Width = 40,
            Height = 40,
            Candidates = new[]
            {
                new StartingSiteOptionMessage
                {
                    SiteId = "site-settlement-2",
                    Name = "Oakwatch",
                    TemplateId = "crossroads-village",
                    SiteKind = "Settlement",
                    ThemeId = "wilds-borderlands",
                    BiomeId = "borderland-woods",
                    X = 12,
                    Y = 8,
                    SettlementTier = 2,
                    DangerTier = 1,
                    IsEligible = true,
                    DifficultyTier = "Comfortable",
                    DifficultyScore = -5,
                    Reasons = new[] { "crossroads village", "services: inn/tavern" },
                },
            },
        });
        Assert.True(response.Success);
        Assert.Equal(4242UL, response.WorldSeed);
        var candidate = Assert.Single(response.Candidates);
        Assert.Equal("site-settlement-2", candidate.SiteId);
        Assert.True(candidate.IsEligible);
        Assert.Equal("Comfortable", candidate.DifficultyTier);
        Assert.Equal(2, candidate.Reasons.Length);
    }
}

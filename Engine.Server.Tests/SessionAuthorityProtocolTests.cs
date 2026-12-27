namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class SessionAuthorityProtocolTests
{
    private static T RoundTrip<T>(T message)
    {
        var bytes = MessagePackSerializer.Serialize(message);
        var result = MessagePackSerializer.Deserialize<T>(bytes);
        Assert.NotNull(result);
        var bytesAgain = MessagePackSerializer.Serialize(result);
        Assert.Equal(bytes, bytesAgain);
        return result;
    }

    [Fact]
    public void SharedTimeVotingAndLeaveMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var actionId = Guid.NewGuid();
        var other = Guid.NewGuid();

        var vote = RoundTrip(new VoteSharedTimeActionRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            ActionId = actionId,
            Approve = true,
            CharacterChoices = new[]
            {
                new RestCharacterChoiceMessage
                {
                    CharacterId = Guid.NewGuid(),
                    HitDiceToSpend = 1,
                    PreparedSpellIds = new[] { "alarm" },
                    SwapOutWeaponMasteryId = "flail",
                    SwapInWeaponMasteryId = "longsword",
                },
            },
        });
        Assert.Equal(playerId, vote.PlayerId);
        Assert.Equal(gameId, vote.GameId);
        Assert.Equal(actionId, vote.ActionId);
        Assert.True(vote.Approve);
        Assert.Single(vote.CharacterChoices!);
        Assert.Equal(1, vote.CharacterChoices![0].HitDiceToSpend);
        Assert.Equal(new[] { "alarm" }, vote.CharacterChoices[0].PreparedSpellIds);
        Assert.Equal("flail", vote.CharacterChoices[0].SwapOutWeaponMasteryId);
        Assert.Equal("longsword", vote.CharacterChoices[0].SwapInWeaponMasteryId);

        var cancel = RoundTrip(new CancelSharedTimeActionRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            ActionId = actionId,
        });
        Assert.Equal(actionId, cancel.ActionId);

        var leave = RoundTrip(new LeaveGameRequest { PlayerId = playerId, GameId = gameId });
        Assert.Equal(playerId, leave.PlayerId);
        Assert.Equal(gameId, leave.GameId);
        Assert.False(leave.SkipSave);
        var skipSaveLeave = RoundTrip(new LeaveGameRequest { PlayerId = playerId, GameId = gameId, SkipSave = true });
        Assert.True(skipSaveLeave.SkipSave);

        var leaveResponse = RoundTrip(new LeaveGameResponse
        {
            GameId = gameId,
            Success = true,
            Message = "Left.",
            SessionEnded = true,
        });
        Assert.True(leaveResponse.SessionEnded);
        Assert.Equal("Left.", leaveResponse.Message);

        var snapshot = RoundTrip(new GameSnapshotResponse
        {
            GameId = gameId,
            PendingSharedTimeAction = new GamePendingSharedTimeActionMessage
            {
                ActionId = actionId,
                Kind = "long_rest",
                Description = "Mira proposes a Long Rest (8h).",
                InitiatorPlayerId = playerId,
                InitiatorCharacterId = Guid.NewGuid(),
                InitiatorName = "Mira",
                Voters = new[]
                {
                    new GamePendingSharedTimeVoterMessage
                    {
                        PlayerId = playerId,
                        DisplayName = "Host",
                        Status = 1,
                        HitDiceToSpend = 1,
                        ChoiceSummary = "Mira: 1 Hit Die",
                    },
                    new GamePendingSharedTimeVoterMessage { PlayerId = other, DisplayName = "Guest", Status = 0 },
                },
                EligibleCount = 2,
                YesVotes = 1,
                ExpiresAtUtcTicks = 123456789L,
            },
            Rest = new GameRestStatusMessage
            {
                ActiveRestKind = "LongRest",
                ActiveRestStartedSeconds = 50,
                ActiveRestInterruptions = 1,
                ActiveRestShortRestBenefitsApplied = true,
                LastLongRestCompletedSeconds = 20,
                NextLongRestAvailableSeconds = 57620,
                LongRestCooldownSeconds = 57600,
            },
            PartyDefeated = false,
            PartyAllIncapacitated = true,
            ActiveParty = new[]
            {
                new GamePartyMemberSnapshotMessage
                {
                    CharacterId = Guid.NewGuid(),
                    Name = "Mira",
                    CurrentHp = 0,
                    MaxHp = 12,
                    IsStable = true,
                    DeathSaveSuccesses = 1,
                    DeathSaveFailures = 2,
                },
            },
        });
        Assert.NotNull(snapshot.PendingSharedTimeAction);
        Assert.Equal("long_rest", snapshot.PendingSharedTimeAction!.Kind);
        Assert.Equal(2, snapshot.PendingSharedTimeAction.Voters.Length);
        Assert.Equal(2, snapshot.PendingSharedTimeAction.EligibleCount);
        Assert.Equal(1, snapshot.PendingSharedTimeAction.YesVotes);
        Assert.Equal(123456789L, snapshot.PendingSharedTimeAction.ExpiresAtUtcTicks);
        Assert.Equal(1, snapshot.PendingSharedTimeAction.Voters[0].HitDiceToSpend);
        Assert.Equal("Mira: 1 Hit Die", snapshot.PendingSharedTimeAction.Voters[0].ChoiceSummary);
        Assert.NotNull(snapshot.Rest);
        Assert.Equal("LongRest", snapshot.Rest!.ActiveRestKind);
        Assert.Equal(57620, snapshot.Rest.NextLongRestAvailableSeconds);
        Assert.False(snapshot.PartyDefeated);
        Assert.True(snapshot.PartyAllIncapacitated);
        Assert.True(snapshot.ActiveParty[0].IsStable);
        Assert.Equal(1, snapshot.ActiveParty[0].DeathSaveSuccesses);
        Assert.Equal(2, snapshot.ActiveParty[0].DeathSaveFailures);
    }

    [Fact]
    public void GameCommunicationMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();

        var request = RoundTrip(new GameChatRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            Channel = GameChatChannel.Whisper,
            RecipientName = "Mira",
            Text = "hello",
        });
        Assert.Equal(GameChatChannel.Whisper, request.Channel);
        Assert.Equal("Mira", request.RecipientName);
        Assert.Equal("hello", request.Text);

        var chat = RoundTrip(new GameChatMessageEvent
        {
            MessageId = Guid.NewGuid(),
            GameId = gameId,
            SenderId = playerId,
            SenderName = "Aria",
            SenderRole = 0,
            Channel = GameChatChannel.Whisper,
            RecipientId = recipientId,
            RecipientName = "Mira",
            Text = "psst",
            GameElapsedSeconds = 42,
            TimestampUtcTicks = 1234567,
        });
        Assert.Equal(recipientId, chat.RecipientId);
        Assert.Equal("Mira", chat.RecipientName);
        Assert.Equal(42, chat.GameElapsedSeconds);

        var history = RoundTrip(new GameChatHistoryResponse { Messages = new[] { chat } });
        Assert.Single(history.Messages);
        Assert.Equal(gameId, RoundTrip(new GetGameChatRequest { PlayerId = playerId, GameId = gameId }).GameId);

        var presence = RoundTrip(new SetPresenceRequest { PlayerId = playerId, GameId = gameId, Away = true });
        Assert.True(presence.Away);
        var presenceEvent = RoundTrip(new GamePresenceUpdatedEvent
        {
            PlayerId = playerId,
            GameId = gameId,
            DisplayName = "Aria",
            PresenceStatus = GamePresenceStatus.Away,
            UpdatedAtTicks = 99,
        });
        Assert.Equal(GamePresenceStatus.Away, presenceEvent.PresenceStatus);

        var ping = RoundTrip(new PingRequest { PlayerId = playerId, GameId = gameId, ClientUtcTicks = 111 });
        Assert.Equal(111, ping.ClientUtcTicks);
        var pong = RoundTrip(new PingResponse { PlayerId = playerId, ClientUtcTicks = 111, ServerUtcTicks = 222 });
        Assert.Equal(222, pong.ServerUtcTicks);

        var participant = RoundTrip(new GameSessionParticipantMessage
        {
            PlayerId = playerId,
            DisplayName = "Aria",
            Role = 1,
            PresenceStatus = GamePresenceStatus.Disconnected,
            IsHost = true,
        });
        Assert.Equal(GamePresenceStatus.Disconnected, participant.PresenceStatus);
        Assert.True(participant.IsHost);
        var snapshot = RoundTrip(new GameSnapshotResponse { SessionParticipants = new[] { participant } });
        Assert.Single(snapshot.SessionParticipants);

        var lobbyMember = RoundTrip(new LobbyMemberMessage
        {
            PlayerId = playerId,
            DisplayName = "Aria",
            PresenceStatus = GamePresenceStatus.Away,
        });
        Assert.Equal(GamePresenceStatus.Away, lobbyMember.PresenceStatus);
    }

    [Fact]
    public void QuestGuidanceAndTravelPreviewMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var setTracked = RoundTrip(new SetTrackedQuestRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            QuestId = "clear-the-watchtower",
        });
        Assert.Equal("clear-the-watchtower", setTracked.QuestId);

        var location = new QuestLocationMessage
        {
            SiteId = "site-ruin",
            SceneId = "site-ruin",
            Name = "Old Ruin",
            Kind = "OverlandSite",
            X = 4,
            Y = 7,
            IsKnown = true,
            IsVisited = true,
            IsCleared = false,
            IsHere = false,
            BearingLabel = "NE",
            BearingDegrees = 45,
            DistanceMiles = 18.5,
            EtaFastSeconds = 16650,
            EtaNormalSeconds = 22200,
            EtaSlowSeconds = 33300,
        };
        var journal = RoundTrip(new QuestJournalResponse
        {
            TrackedQuestId = "clear-the-watchtower",
            Quests = new[]
            {
                new QuestJournalEntryMessage
                {
                    QuestId = "clear-the-watchtower",
                    Name = "Clear the Watchtower",
                    Status = "Active",
                    IsTracked = true,
                    Location = location,
                    Objectives = new[]
                    {
                        new QuestObjectiveMessage
                        {
                            ObjectiveId = "defeat-goblin",
                            Description = "Defeat the goblins",
                            CurrentCount = 0,
                            RequiredCount = 1,
                            Location = location,
                        },
                    },
                },
            },
            Snapshot = new GameSnapshotResponse
            {
                GameId = gameId,
                TrackedQuest = new GameTrackedQuestMessage
                {
                    QuestId = "clear-the-watchtower",
                    Name = "Clear the Watchtower",
                    StageName = "Clear the Goblin Patrol",
                    ObjectiveText = "Defeat the goblins (0/1)",
                    Location = location,
                },
            },
        });
        Assert.Equal("clear-the-watchtower", journal.TrackedQuestId);
        Assert.True(journal.Quests[0].IsTracked);
        Assert.Equal(18.5, journal.Quests[0].Location!.DistanceMiles);
        Assert.Equal("Old Ruin", journal.Quests[0].Objectives[0].Location!.Name);
        Assert.Equal(22200, journal.Snapshot!.TrackedQuest!.Location!.EtaNormalSeconds);

        var overlandSite = RoundTrip(new OverlandSiteMessage
        {
            SiteId = "site-ruin",
            IsVisited = true,
            IsCleared = true,
            ActiveQuestIds = new[] { "clear-the-watchtower" },
            IsTrackedQuestTarget = true,
        });
        Assert.True(overlandSite.IsVisited);
        Assert.True(overlandSite.IsCleared);
        Assert.Equal(new[] { "clear-the-watchtower" }, overlandSite.ActiveQuestIds);
        Assert.True(overlandSite.IsTrackedQuestTarget);

        var previewRequest = RoundTrip(new OverlandTravelPreviewRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            TargetSiteId = "site-ruin",
            TravelPace = OverlandTravelPace.Fast,
        });
        Assert.Equal("site-ruin", previewRequest.TargetSiteId);
        Assert.Equal(OverlandTravelPace.Fast, previewRequest.TravelPace);

        var preview = RoundTrip(new OverlandTravelPreviewResponse
        {
            Success = true,
            TargetLabel = "Old Ruin",
            SelectedPace = OverlandTravelPace.Normal,
            DistanceMiles = 18.5,
            RouteSummary = "18.5 mi",
            MaxEncounterInterruptions = 1,
            Paces = new[]
            {
                new OverlandPacePreviewMessage
                {
                    Pace = OverlandTravelPace.Normal,
                    ElapsedSeconds = 22200,
                    ArrivalClockSeconds = 30000,
                    EncounterRiskChance = 0.22,
                    EncounterRiskLabel = "Moderate",
                    HazardRiskChance = 0.04,
                    HazardRiskLabel = "Low",
                    DifficultyLabel = "Low-Moderate",
                    EffectsSummary = "Perception Normal",
                },
            },
        });
        Assert.Single(preview.Paces);
        Assert.Equal(0.22, preview.Paces[0].EncounterRiskChance);
        Assert.Equal("Moderate", preview.Paces[0].EncounterRiskLabel);
        Assert.Equal(1, preview.MaxEncounterInterruptions);

        var abandon = RoundTrip(new OverlandAbandonTravelRequest { PlayerId = playerId, GameId = gameId });
        Assert.Equal(gameId, abandon.GameId);
    }

    [Fact]
    public void InspectionOverlayMessagesAndSnapshotSceneFields_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var request = RoundTrip(new GetRunDiagnosticsRequest { PlayerId = playerId, GameId = gameId });
        Assert.Equal(playerId, request.PlayerId);
        Assert.Equal(gameId, request.GameId);

        var diagnostics = RoundTrip(new RunDiagnosticsResponse
        {
            Success = true,
            Message = "Diagnostics ready.",
            IsHost = false,
            IsProceduralWorld = true,
            WorldName = "Frontier",
            ThemeId = "wilds-borderlands",
            PresetId = "raider-gauntlet",
            GeneratorVersion = "1.0.0",
            Width = 24,
            Height = 24,
            TileMiles = 6.0,
            PartyPosition = new OverlandCoordinateMessage { X = 3, Y = 4 },
            TileBiomeId = "plains",
            TileBiomeName = "Plains",
            TileDangerTier = 2,
            TileRoadKind = "Road",
            TileHasRiver = true,
            TileElevation = 0.4,
            RegionKey = "region-0-0",
            RegionCultureId = "borderlander",
            RegionCultureName = "Borderlander",
            RevealedTileCount = 4,
            VisitedTileCount = 2,
            DiscoveredSiteCount = 2,
            KnownRouteCount = 1,
            WorldSeed = null,
            TotalSiteCount = null,
            UndiscoveredSiteCount = null,
            RealizedSiteCount = null,
            CurrentSceneId = "dungeon-1",
            CurrentSceneName = "Dungeon",
            SceneWidth = 10,
            SceneHeight = 8,
            SceneLayerCount = 3,
            ActiveZ = 1,
            ActiveElevationFeet = 10,
            ActiveCeilingHeightFeet = 12,
            SceneDoorCount = 1,
            SceneTrapCount = 1,
            SceneDetectedTrapCount = 1,
            SceneLightCount = 1,
            SceneConnectorCount = 1,
            PendingTravelLabel = "Old Keep",
            PendingTravelEncounterSceneId = "clearing-1",
            PendingTravelPace = "Slow",
            InCombat = true,
            ViewMode = GameViewMode.LocalScene,
            FocusX = 2,
            FocusY = 3,
            FocusZ = 1,
        });
        Assert.False(diagnostics.IsHost);
        Assert.Null(diagnostics.WorldSeed);
        Assert.Null(diagnostics.TotalSiteCount);
        Assert.Equal("Borderlander", diagnostics.RegionCultureName);
        Assert.Equal("Old Keep", diagnostics.PendingTravelLabel);
        Assert.Equal(2, diagnostics.FocusX);

        var preview = RoundTrip(new OverlandTravelPreviewResponse
        {
            Success = true,
            TargetLabel = "Old Keep",
            RoutePath = new[]
            {
                new OverlandCoordinateMessage { X = 5, Y = 5 },
                new OverlandCoordinateMessage { X = 6, Y = 5 },
            },
        });
        Assert.Equal(2, preview.RoutePath.Length);
        Assert.Equal(6, preview.RoutePath[1].X);

        var snapshot = new GameSnapshotResponse
        {
            ViewMode = GameViewMode.LocalScene,
            ActiveZ = 1,
            LayerCount = 3,
            LowestZ = -1,
            HighestZ = 1,
            CurrentLightLevel = "Bright",
            Lights = new[]
            {
                new GameSceneLightMessage
                {
                    X = 2,
                    Y = 3,
                    Z = 1,
                    LightSourceId = "torch",
                    Name = "Torch",
                    IsLit = true,
                    BrightRadiusFeet = 20,
                    DimRadiusFeet = 20,
                },
            },
        };
        var snapshotRoundTrip = RoundTrip(snapshot);
        var light = Assert.Single(snapshotRoundTrip.Lights);
        Assert.Equal("Torch", light.Name);
        Assert.Equal(20, light.BrightRadiusFeet);
        Assert.Equal(3, snapshotRoundTrip.LayerCount);
        Assert.Equal(-1, snapshotRoundTrip.LowestZ);
        Assert.Equal(1, snapshotRoundTrip.HighestZ);
        Assert.Equal("Bright", snapshotRoundTrip.CurrentLightLevel);
    }
}

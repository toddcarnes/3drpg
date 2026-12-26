namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class StealthVisibilityExperienceTests : IDisposable
{
    private readonly string tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "3drpg-stealth-experience-" + Guid.NewGuid().ToString("N"));

    public StealthVisibilityExperienceTests()
    {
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
    public async Task ExplorationHide_IsOwnerScopedAndRevealsWhenSteppingOut()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves-hide"),
            Path.Combine(this.tempDirectory, "profiles-hide.db"),
            rng: RngState.Create(31337));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "HideHero", Password = "secret" }));
        var created = await CreateFighterAsync(client, profile.PlayerId, "Hide Hero");
        var started = await StartSoloGameAsync(client, profile, created.CharacterId, "watchtower-frontier", "watchtower-village");
        var session = runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        var heroId = session.State.Characters.Values.Single(character => character.OwnerId == profile.PlayerId).Id;
        var exploration = session.State.Exploration ?? new ExplorationState { SceneId = "watchtower-village" };
        var positions = new Dictionary<Guid, GridPosition>(exploration.Positions)
        {
            [heroId] = new GridPosition(1, 1),
        };
        session.SetState(
            session.State with
            {
                CurrentSceneId = "watchtower-village",
                Exploration = exploration with { SceneId = "watchtower-village", Positions = positions },
            },
            markDirty: false);

        GameActionResponse? hideSuccess = null;
        for (var attempt = 0; attempt < 80 && hideSuccess is null; attempt++)
        {
            var response = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationHideRequest
            {
                PlayerId = profile.PlayerId,
                GameId = started.GameId,
            }));
            Assert.True(response.Success, response.Message);
            if (response.Message.StartsWith("Hidden (Stealth", StringComparison.Ordinal))
            {
                hideSuccess = response;
            }
            else
            {
                Assert.Contains("Hide failed", response.Message, StringComparison.OrdinalIgnoreCase);
            }
        }

        Assert.NotNull(hideSuccess);
        var hiddenMember = Assert.Single(hideSuccess!.Snapshot.ActiveParty);
        Assert.True(hiddenMember.IsHidden);
        Assert.True(hiddenMember.HiddenCheckTotal >= StealthRules.HideDc);

        var alreadyHidden = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationHideRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.False(alreadyHidden.Success);
        Assert.Contains("already hidden", alreadyHidden.Message, StringComparison.OrdinalIgnoreCase);

        foreach (var (dx, dy) in new[] { (0, 1), (0, 1), (1, 0) })
        {
            var step = Assert.IsType<GameActionResponse>(await client.SendAsync(new ExplorationMoveRequest
            {
                PlayerId = profile.PlayerId,
                GameId = started.GameId,
                Dx = dx,
                Dy = dy,
            }));
            Assert.True(step.Success, step.Message);
        }

        var revealedSnapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        var revealedMember = Assert.Single(revealedSnapshot.ActiveParty);
        Assert.False(revealedMember.IsHidden);
        Assert.Null(revealedMember.HiddenCheckTotal);
    }

    [Fact]
    public async Task CoopPerObserverSnapshots_FilterUnseenEnemiesAndRejectUnseenTargets()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves-coop-vis"),
            Path.Combine(this.tempDirectory, "profiles-coop-vis.db"),
            rng: RngState.Create(4444));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var hostClient = new GameServerClient();
        await using var guestClient = new GameServerClient();
        await hostClient.ConnectAsync("127.0.0.1", port);
        await guestClient.ConnectAsync("127.0.0.1", port);

        var host = Assert.IsType<CreateProfileResponse>(await hostClient.SendAsync(new CreateProfileRequest { Username = "VisHost", Password = "secret" }));
        var guest = Assert.IsType<CreateProfileResponse>(await guestClient.SendAsync(new CreateProfileRequest { Username = "VisGuest", Password = "secret" }));
        var hostChar = await CreateFighterAsync(hostClient, host.PlayerId, "Left Hero");
        var guestChar = await CreateFighterAsync(guestClient, guest.PlayerId, "Right Hero");

        var createdLobby = Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new CreateLobbyRequest
        {
            PlayerId = host.PlayerId,
            DisplayName = host.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "Visibility Coop",
                WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" },
                SceneId = "watchtower-village",
                Visibility = 0,
                MaxPlayers = 4,
            },
        }));
        var lobbyId = createdLobby.Lobby.LobbyId;
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new JoinLobbyRequest
        {
            PlayerId = guest.PlayerId,
            DisplayName = guest.DisplayName,
            JoinCode = createdLobby.Lobby.JoinCode,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, TargetPlayerId = host.PlayerId, CharacterId = hostChar.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new AssignLobbyCharacterRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, TargetPlayerId = guest.PlayerId, CharacterId = guestChar.CharacterId }));
        Assert.IsType<LobbyStateUpdatedEvent>(await hostClient.SendAsync(new SetLobbyReadyRequest { PlayerId = host.PlayerId, LobbyId = lobbyId, Ready = true }));
        Assert.IsType<LobbyStateUpdatedEvent>(await guestClient.SendAsync(new SetLobbyReadyRequest { PlayerId = guest.PlayerId, LobbyId = lobbyId, Ready = true }));
        var started = Assert.IsType<LobbyStartedEvent>(await hostClient.SendAsync(new StartLobbyRequest
        {
            PlayerId = host.PlayerId,
            LobbyId = lobbyId,
            ActivePartyCharacterIds = new[] { hostChar.CharacterId, guestChar.CharacterId },
        }));

        var session = runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        var hostHeroId = session.State.Characters.Values.Single(character => character.OwnerId == host.PlayerId).Id;
        var guestHeroId = session.State.Characters.Values.Single(character => character.OwnerId == guest.PlayerId).Id;
        var baseExploration = session.State.Exploration ?? new ExplorationState { SceneId = "watchtower-village" };
        var positions = new Dictionary<Guid, GridPosition>
        {
            [hostHeroId] = new GridPosition(1, 1),
            [guestHeroId] = new GridPosition(12, 1),
        };
        var preCombat = session.State with
        {
            CurrentSceneId = "watchtower-village",
            Exploration = baseExploration with { SceneId = "watchtower-village", Positions = positions },
        };
        var combatStart = CombatRules.StartCombat(
            preCombat,
            runtime.Content,
            new[]
            {
                new MonsterSpawn("goblin-warrior", new GridPosition(3, 1), Name: "Left Goblin", Surprised: true),
                new MonsterSpawn("goblin-warrior", new GridPosition(11, 1), Name: "Right Goblin", Surprised: true),
            });
        Assert.True(combatStart.Success, combatStart.Error);
        var combat = combatStart.Combat;
        var leftGoblin = combat.Combatants.Values.Single(c => c.Name == "Left Goblin");
        var rightGoblin = combat.Combatants.Values.Single(c => c.Name == "Right Goblin");
        combat = combat.WithHiddenCreature(hostHeroId, 17)
            .WithCombatant(StealthRules.ApplyHiddenEffect(combat.Combatants[hostHeroId]));
        combat = combat with
        {
            InitiativeOrder = new[] { hostHeroId, guestHeroId, leftGoblin.Id, rightGoblin.Id },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [hostHeroId] = CombatantAllowances.ForTurn(30),
                [guestHeroId] = CombatantAllowances.None with { Reactions = 1 },
                [leftGoblin.Id] = CombatantAllowances.None with { Reactions = 1 },
                [rightGoblin.Id] = CombatantAllowances.None with { Reactions = 1 },
            },
            Phase = CombatPhase.Active,
        };
        session.SetState(preCombat with { ActiveCombat = combat }, markDirty: false);

        var hostSnapshot = Assert.IsType<GameSnapshotResponse>(await hostClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
        }));
        var guestSnapshot = Assert.IsType<GameSnapshotResponse>(await guestClient.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = guest.PlayerId,
            GameId = started.GameId,
        }));

        var hostEnemies = hostSnapshot.Combat!.Combatants.Where(c => !c.IsPlayerCharacter).ToArray();
        var guestEnemies = guestSnapshot.Combat!.Combatants.Where(c => !c.IsPlayerCharacter).ToArray();
        Assert.Contains(hostEnemies, c => c.Id == leftGoblin.Id);
        Assert.DoesNotContain(hostEnemies, c => c.Id == rightGoblin.Id);
        Assert.Contains(guestEnemies, c => c.Id == rightGoblin.Id);
        Assert.DoesNotContain(guestEnemies, c => c.Id == leftGoblin.Id);
        Assert.DoesNotContain(hostSnapshot.Combat.Combatants, c => c.Id == leftGoblin.Id && c.IsPlayerCharacter);
        Assert.DoesNotContain("Right Goblin", string.Join('\n', hostSnapshot.RecentLog), StringComparison.Ordinal);
        Assert.DoesNotContain("Left Goblin", string.Join('\n', guestSnapshot.RecentLog), StringComparison.Ordinal);
        Assert.Contains("Left Goblin is surprised.", string.Join('\n', hostSnapshot.RecentLog), StringComparison.Ordinal);
        Assert.Contains("Right Goblin is surprised.", string.Join('\n', guestSnapshot.RecentLog), StringComparison.Ordinal);

        var hostPartyMember = hostSnapshot.ActiveParty.Single(member => member.CharacterId == hostHeroId);
        var guestViewOfHost = guestSnapshot.ActiveParty.Single(member => member.CharacterId == hostHeroId);
        Assert.True(hostPartyMember.IsHidden);
        Assert.Equal(17, hostPartyMember.HiddenCheckTotal);
        Assert.True(guestViewOfHost.IsHidden);
        Assert.Null(guestViewOfHost.HiddenCheckTotal);
        Assert.Equal(17, hostSnapshot.Combat.Combatants.Single(c => c.Id == hostHeroId).HiddenCheckTotal);
        Assert.Null(guestSnapshot.Combat.Combatants.Single(c => c.Id == hostHeroId).HiddenCheckTotal);

        var rejected = Assert.IsType<GameActionResponse>(await hostClient.SendAsync(new CombatAttackRequest
        {
            PlayerId = host.PlayerId,
            GameId = started.GameId,
            TargetId = rightGoblin.Id,
        }));
        Assert.False(rejected.Success);
        Assert.Contains("not visible", rejected.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(rejected.Snapshot.Combat!.Combatants, c => c.Id == rightGoblin.Id);
    }

    [Fact]
    public async Task CombatHideAction_IsWiredAndReportsVisibilityFailure()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves-combat-hide"),
            Path.Combine(this.tempDirectory, "profiles-combat-hide.db"),
            rng: RngState.Create(5555));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "CombatHide", Password = "secret" }));
        var created = await CreateFighterAsync(client, profile.PlayerId, "Combat Hider");
        var started = await StartSoloGameAsync(client, profile, created.CharacterId, "watchtower-frontier", "watchtower-village");
        var session = runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        var heroId = session.State.Characters.Values.Single(character => character.OwnerId == profile.PlayerId).Id;
        var exploration = session.State.Exploration ?? new ExplorationState { SceneId = "watchtower-village" };
        var preCombat = session.State with
        {
            CurrentSceneId = "watchtower-village",
            Exploration = exploration with
            {
                SceneId = "watchtower-village",
                Positions = new Dictionary<Guid, GridPosition> { [heroId] = new GridPosition(3, 1) },
            },
        };
        var combatStart = CombatRules.StartCombat(
            preCombat,
            runtime.Content,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(4, 1), Name: "Watcher") });
        var combat = combatStart.Combat;
        var goblinId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        combat = combat with
        {
            InitiativeOrder = new[] { heroId, goblinId },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [heroId] = CombatantAllowances.ForTurn(30),
                [goblinId] = CombatantAllowances.None with { Reactions = 1 },
            },
            Phase = CombatPhase.Active,
        };
        session.SetState(preCombat with { ActiveCombat = combat }, markDirty: false);

        var hide = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatSpecialActionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Action = "hide",
        }));
        Assert.False(hide.Success);
        Assert.Contains("cannot hide while an enemy can see you", hide.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MonsterAi_RespectsHiddenTargetsAndSearchesInsteadOfAttacking()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves-ai"),
            Path.Combine(this.tempDirectory, "profiles-ai.db"),
            rng: RngState.Create(6161));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = new GameServerClient();
        await client.ConnectAsync("127.0.0.1", port);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "AiWatcher", Password = "secret" }));
        var created = await CreateFighterAsync(client, profile.PlayerId, "Shadow Hero");
        var started = await StartSoloGameAsync(client, profile, created.CharacterId, "watchtower-frontier", "watchtower-village");
        var session = runtime.Sessions.Values.Single(candidate => candidate.State.GameId == started.GameId);
        var heroId = session.State.Characters.Values.Single(character => character.OwnerId == profile.PlayerId).Id;
        var bushScene = new SceneDefinition(
            "ai-bush-yard",
            "AI Bush Yard",
            "AI stealth test",
            5,
            3,
            new[] { new SceneElevationLayer(0, 0, 10, new[] { "b....", ".....", "....." }) },
            new Dictionary<string, string> { ["."] = "floor", ["b"] = "bush" },
            new[] { new SceneLight("torch", 0, 0, 0, true) },
            Array.Empty<SceneDoor>(),
            Array.Empty<string>(),
            null,
            Array.Empty<SceneTrigger>(),
            TerrainRules: new Dictionary<string, TerrainRuleDefinition>
            {
                ["."] = new(false, false, false),
                ["b"] = new(false, false, true),
            });
        var customContent = runtime.Content with
        {
            Scenes = new Dictionary<string, SceneDefinition>(runtime.Content.Scenes)
            {
                [bushScene.Id] = bushScene,
            },
        };
        session.EffectiveContent = customContent;
        var exploration = new ExplorationState
        {
            SceneId = bushScene.Id,
            Positions = new Dictionary<Guid, GridPosition> { [heroId] = new GridPosition(0, 0) },
            HiddenCreatures = new Dictionary<Guid, HiddenCreatureState>
            {
                [heroId] = new HiddenCreatureState(heroId, 25),
            },
        };
        var preCombat = session.State with { CurrentSceneId = bushScene.Id, Exploration = exploration };
        var combatStart = CombatRules.StartCombat(
            preCombat,
            customContent,
            new[] { new MonsterSpawn("goblin-warrior", new GridPosition(1, 0), Name: "Confused Goblin") });
        Assert.True(combatStart.Success, combatStart.Error);
        var combat = combatStart.Combat;
        var goblinId = combat.Combatants.Values.Single(c => !c.IsPlayerCharacter).Id;
        combat = combat with
        {
            InitiativeOrder = new[] { heroId, goblinId },
            CurrentTurnIndex = 0,
            Allowances = new Dictionary<Guid, CombatantAllowances>
            {
                [heroId] = CombatantAllowances.ForTurn(30),
                [goblinId] = CombatantAllowances.None with { Reactions = 1 },
            },
            Phase = CombatPhase.Active,
        };
        session.SetState(preCombat with { ActiveCombat = combat }, markDirty: false);

        var endTurn = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatEndTurnRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(endTurn.Success, endTurn.Message);
        var hero = endTurn.Snapshot.ActiveParty.Single(member => member.CharacterId == heroId);
        Assert.Equal(hero.MaxHp, hero.CurrentHp);
        Assert.True(hero.IsHidden);
        Assert.Contains("searches", endTurn.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("attacks", endTurn.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<LobbyStartedEvent> StartSoloGameAsync(
        GameServerClient client,
        CreateProfileResponse profile,
        Guid characterId,
        string campaignId,
        string sceneId)
    {
        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage
            {
                Name = "Solo Visibility",
                WorldCreation = new WorldCreationSettingsMessage { CampaignId = campaignId },
                SceneId = sceneId,
            },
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

    private static async Task<CharacterCreatedMessage> CreateFighterAsync(GameServerClient client, Guid playerId, string name)
    {
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = playerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 1, Id = "fighter" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 2, Ids = new[] { "athletics", "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 4, Id = "soldier" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = playerId, Kind = 3, Id = "human" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 15, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 12, ["Wisdom"] = 10, ["Charisma"] = 8 },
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

    private static string FindContentRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, "Content");
    }
}

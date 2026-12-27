namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class CombatExperienceTests : IDisposable
{
    private readonly string tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "3drpg-combat-experience-" + Guid.NewGuid().ToString("N"));

    public CombatExperienceTests()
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
    public void PreviewHelpers_ComputeSlotsSpellRangesMovementAndDescriptions()
    {
        Assert.Equal(new[] { 2, 3 }, CombatTacticalPreview.GetAvailableSlotLevels(new Dictionary<int, int> { [1] = 0, [2] = 1, [3] = 2 }, 1));
        Assert.Empty(CombatTacticalPreview.GetAvailableSlotLevels(new Dictionary<int, int> { [1] = 2 }, 0));
        Assert.Empty(CombatTacticalPreview.GetAvailableSlotLevels(new Dictionary<int, int> { [1] = 2 }, 4));

        var feetSpell = new GameSpellOptionMessage { SpellId = "magic-missile", Name = "Magic Missile", RangeKind = "Feet", RangeFeet = 120, Range = "120 ft" };
        Assert.Equal(SpellRangeVerdict.InRange, CombatTacticalPreview.CheckSpellRange(feetSpell, 120, targetIsSelfOrAlly: false).Verdict);
        var outOfRange = CombatTacticalPreview.CheckSpellRange(feetSpell, 125, targetIsSelfOrAlly: false);
        Assert.Equal(SpellRangeVerdict.OutOfRange, outOfRange.Verdict);
        Assert.Contains("125 ft > 120 ft", outOfRange.Summary);

        var touchSpell = new GameSpellOptionMessage { RangeKind = "Touch", RangeFeet = 5, Range = "Touch" };
        Assert.Equal(SpellRangeVerdict.InRange, CombatTacticalPreview.CheckSpellRange(touchSpell, 5, targetIsSelfOrAlly: false).Verdict);
        Assert.Equal(SpellRangeVerdict.OutOfRange, CombatTacticalPreview.CheckSpellRange(touchSpell, 10, targetIsSelfOrAlly: false).Verdict);

        var selfSpell = new GameSpellOptionMessage { RangeKind = "Self", RangeFeet = 0, Range = "Self" };
        Assert.Equal(SpellRangeVerdict.InvalidTarget, CombatTacticalPreview.CheckSpellRange(selfSpell, 30, targetIsSelfOrAlly: false).Verdict);
        Assert.Equal(SpellRangeVerdict.InRange, CombatTacticalPreview.CheckSpellRange(selfSpell, 30, targetIsSelfOrAlly: true).Verdict);

        var sightSpell = new GameSpellOptionMessage { RangeKind = "Sight", Range = "Sight" };
        Assert.Equal(SpellRangeVerdict.Unrestricted, CombatTacticalPreview.CheckSpellRange(sightSpell, 500, targetIsSelfOrAlly: false).Verdict);

        var unsupported = new GameSpellOptionMessage { Unsupported = true, UnsupportedReason = "GM adjudication", RangeKind = "Feet", RangeFeet = 30 };
        var unsupportedCheck = CombatTacticalPreview.CheckSpellRange(unsupported, 5, targetIsSelfOrAlly: false);
        Assert.Equal(SpellRangeVerdict.Unsupported, unsupportedCheck.Verdict);
        Assert.Contains("GM adjudication", unsupportedCheck.Summary);

        Assert.Contains("in range", CombatTacticalPreview.DescribeAttackRange(30, 30), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("OUT OF RANGE", CombatTacticalPreview.DescribeAttackRange(35, 30), StringComparison.OrdinalIgnoreCase);

        var areaSpell = new GameSpellOptionMessage { TargetingKind = "Area", AreaShape = "Sphere", AreaSizeFeet = 20, Range = "150 ft", RangeKind = "Feet", RangeFeet = 150 };
        Assert.Equal("Targeting: Area Sphere 20 ft", CombatTacticalPreview.FormatSpellTargeting(areaSpell));
        Assert.Contains("vs target (60 ft)", CombatTacticalPreview.FormatSpellRangeDetail(areaSpell, 60, targetIsSelfOrAlly: false, inCombat: true));

        Assert.Contains("Opportunity Attacks", CombatUiText.DescribeSpecialAction("disengage"), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Dexterity saves", CombatUiText.DescribeSpecialAction("dodge"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Advantage", CombatUiText.DescribeSpecialAction("help"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Opportunity Attacks", CombatUiText.DescribeBonusAction("cunning-disengage"), StringComparison.OrdinalIgnoreCase);

        var actor = new GameCombatantSnapshotMessage
        {
            Id = Guid.NewGuid(),
            Name = "Hero",
            Team = "party",
            Hp = 12,
            MaxHp = 12,
            X = 0,
            Y = 0,
            Z = 0,
            Actions = 1,
            BonusActions = 1,
            Reactions = 1,
            MovementFeet = 15,
            AttackRangeFeet = 30,
            IsCurrentTurn = true,
        };
        var ally = new GameCombatantSnapshotMessage { Id = Guid.NewGuid(), Name = "Ally", Team = "party", Hp = 10, MaxHp = 10, X = 1, Y = 1, Z = 0 };
        var enemy = new GameCombatantSnapshotMessage { Id = Guid.NewGuid(), Name = "Enemy", Team = "monsters", Hp = 9, MaxHp = 9, X = 2, Y = 0, Z = 0 };
        var snapshot = new GameSnapshotResponse
        {
            Width = 5,
            Height = 5,
            TerrainRows = new[] { ".~...", ".....", ".....", ".....", "....." },
            TerrainCodes = new[] { ".~...", ".....", "#....", ".....", "....." },
            InCombat = true,
            ActiveParty = new[] { new GamePartyMemberSnapshotMessage { CharacterId = actor.Id, OwnerId = Guid.NewGuid(), Name = "Hero", X = 0, Y = 0 } },
            Combat = new GameCombatSnapshotMessage
            {
                CurrentActorId = actor.Id,
                Combatants = new[] { actor, ally, enemy },
            },
        };

        var movement = CombatTacticalPreview.BuildMovementPreview(snapshot, actor);
        var difficult = movement.Reachable.Single(cell => cell.X == 1 && cell.Y == 0);
        Assert.True(difficult.IsDifficult);
        Assert.Equal(5, difficult.DistanceFeet);
        Assert.Equal(10, difficult.CostFeet);
        var routeWarning = movement.Reachable.Single(cell => cell.X == 2 && cell.Y == 2);
        Assert.Contains("route crosses occupied cell (1,1)", routeWarning.RouteWarning);
        Assert.Contains(movement.Blocked, cell => cell.X == 2 && cell.Y == 0 && cell.IsOccupied && cell.OccupantName == "Enemy");
        Assert.Contains(movement.Blocked, cell => cell.X == 0 && cell.Y == 2 && cell.IsBlocked);

        var lines = string.Join('\n', CombatTacticalPreview.BuildPreviewLines(snapshot, actor.Id, enemy.Id));
        Assert.Contains("Actions 1 | Bonus 1 | Reaction 1 | Movement 15 ft", lines);
        Assert.Contains("Distance 10 ft", lines);
        Assert.Contains("attack range 30 ft: in range (10 ft <= 30 ft)", lines);
        Assert.Contains("difficult terrain (x2)", lines);
        Assert.Contains("WARNING: route crosses occupied cell (1,1)", lines);
        Assert.Contains("BLOCKED / OCCUPIED NEARBY", lines);
        Assert.Contains("occupied by Enemy", lines);
        Assert.Contains("blocked terrain", lines);
    }

    [Fact]
    public async Task CombatMetadata_HelpActionAndUpcastCastingWorkOverTcp()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves-combat"),
            Path.Combine(this.tempDirectory, "profiles-combat.db"),
            rng: RngState.Create(88));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "CombatMeta", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "wizard" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "arcana", "history" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "sage" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "elf", SecondaryId = "elf-highelf" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 8, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 15, ["Wisdom"] = 12, ["Charisma"] = 10 },
            BackgroundIncreases = new Dictionary<string, int> { ["Intelligence"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:elf:keen-senses", Ids = new[] { "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "draconic", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 7,
            Cantrips = new[] { "fire-bolt", "light", "minor-illusion" },
            PreparedSpells = new[] { "magic-missile", "shield", "mage-armor", "detect-magic" },
            Spellbook = new[] { "magic-missile", "shield", "mage-armor", "detect-magic", "find-familiar", "sleep" },
        }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Elara", "NeutralGood");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Combat Metadata Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = created.CharacterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { created.CharacterId },
        }));

        var detail = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        var magicMissile = detail.CastableSpells.Single(spell => spell.SpellId == "magic-missile");
        Assert.False(magicMissile.Unsupported);
        Assert.Equal("Feet", magicMissile.RangeKind);
        Assert.Equal(120, magicMissile.RangeFeet);
        Assert.False(string.IsNullOrWhiteSpace(magicMissile.TargetingKind));
        var unsupportedCantrip = detail.CastableSpells.Single(spell => spell.SpellId == "minor-illusion");
        Assert.True(unsupportedCantrip.Unsupported);
        Assert.Contains("GM adjudication", unsupportedCantrip.UnsupportedReason, StringComparison.OrdinalIgnoreCase);

        var initialSnapshot = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.NotEmpty(initialSnapshot.TerrainCodes);
        Assert.Equal(initialSnapshot.TerrainRows.Length, initialSnapshot.TerrainCodes.Length);

        var session = runtime.Sessions.Values.Single(state => state.State.GameId == started.GameId);
        var wizard = session.State.Characters.Values.Single();
        var slotsWithUpcast = new Dictionary<int, int>(wizard.Spellcasting.SlotsRemaining) { [2] = 1 };
        var wizardInventory = wizard.Inventory;
        var offhand = wizardInventory.Equipped.FirstOrDefault(equipment => equipment.Slot == EquipmentSlot.OffHand);
        if (offhand is not null)
        {
            wizardInventory = InventoryRules.Unequip(wizardInventory, offhand.EntryId);
        }

        // Entering collapsed-watchtower auto-starts its entry encounter and can damage or down the
        // wizard depending on random initiative/attack rolls; normalize the character before
        // installing the deterministic combat states this test drives.
        var wizardWithUpcast = wizard with
        {
            CurrentHp = wizard.MaxHp,
            TemporaryHp = 0,
            IsDead = false,
            ActiveEffects = Array.Empty<ActiveEffect>(),
            Inventory = wizardInventory,
            Spellcasting = wizard.Spellcasting with { SlotsRemaining = slotsWithUpcast },
        };
        var baseState = session.State with
        {
            Characters = new Dictionary<Guid, Character> { [wizardWithUpcast.Id] = wizardWithUpcast },
        };

        CombatState BuildCombat(GridPosition goblinPosition, out Guid goblinId, out Guid allyId)
        {
            var startedCombat = CombatRules.StartCombat(
                baseState,
                runtime.Content,
                new[] { new MonsterSpawn("goblin-warrior", goblinPosition, HpOverride: 50) });
            var combat = startedCombat.Combat;
            goblinId = combat.Combatants.Values.Single(combatant => !combatant.IsPlayerCharacter).Id;
            allyId = Guid.NewGuid();
            var ally = new CombatantState
            {
                Id = allyId,
                Name = "Ally",
                Team = "party",
                IsPlayerCharacter = true,
                Hp = 10,
                MaxHp = 10,
                ArmorClass = 12,
                Position = new GridPosition(0, 1),
            };
            combat = combat.WithCombatant(ally);
            var order = combat.InitiativeOrder.Append(allyId).ToArray();
            var wizardIndex = Array.IndexOf(order, wizardWithUpcast.Id);
            return combat with
            {
                InitiativeOrder = order,
                CurrentTurnIndex = wizardIndex,
                Allowances = new Dictionary<Guid, CombatantAllowances>(combat.Allowances)
                {
                    [wizardWithUpcast.Id] = CombatantAllowances.ForTurn(30),
                    [allyId] = CombatantAllowances.None,
                },
            };
        }

        var combatForHelp = BuildCombat(new GridPosition(2, 0), out _, out var allyId);
        session.SetState(baseState with { ActiveCombat = combatForHelp }, markDirty: false);

        var snapshotWithCombat = Assert.IsType<GameSnapshotResponse>(await client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.NotNull(snapshotWithCombat.Combat);
        var snapshotWizard = snapshotWithCombat.Combat!.Combatants.Single(combatant => combatant.Id == wizardWithUpcast.Id);
        Assert.True(snapshotWizard.AttackRangeFeet >= 5);
        Assert.Equal(1, snapshotWizard.Reactions);

        var selfHelp = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatSpecialActionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Action = "help",
            TargetId = wizardWithUpcast.Id,
        }));
        Assert.False(selfHelp.Success);
        Assert.Contains("ally other than yourself", selfHelp.Message, StringComparison.OrdinalIgnoreCase);

        var allyHelp = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatSpecialActionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Action = "help",
            TargetId = allyId,
        }));
        Assert.True(allyHelp.Success, allyHelp.Message);
        Assert.True(allyHelp.Snapshot.Combat!.Combatants.Single(combatant => combatant.Id == allyId).HasHelpAdvantage);

        var combatOutOfRange = BuildCombat(new GridPosition(26, 0), out var farGoblinId, out _);
        session.SetState(baseState with { ActiveCombat = combatOutOfRange }, markDirty: false);
        var outOfRangeCast = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatCastSpellRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            SpellId = "magic-missile",
            TargetId = farGoblinId,
            SlotLevel = 2,
        }));
        Assert.False(outOfRangeCast.Success);
        Assert.Contains("out of range", outOfRangeCast.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("> 120 ft", outOfRangeCast.Message);

        var combatForCast = BuildCombat(new GridPosition(2, 0), out var nearGoblinId, out _);
        session.SetState(baseState with { ActiveCombat = combatForCast }, markDirty: false);
        var upcast = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatCastSpellRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            SpellId = "magic-missile",
            TargetId = nearGoblinId,
            SlotLevel = 2,
        }));
        Assert.True(upcast.Success, upcast.Message);
        Assert.True(upcast.Snapshot.Combat!.Combatants.Single(combatant => combatant.Id == nearGoblinId).Hp < 50);
        var detailAfterUpcast = Assert.IsType<GameCharacterDetailResponse>(await client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.Equal(0, detailAfterUpcast.SpellSlots.GetValueOrDefault(2));
        Assert.Equal(2, detailAfterUpcast.SpellSlots.GetValueOrDefault(1));
        await server.StopAsync();
    }

    [Fact]
    public async Task CombatActionsReactionsAreaAndUtilityWorkOverTcp()
    {
        var runtime = new GameServerRuntime(
            new JsonContentLoader(FindContentRoot()),
            Path.Combine(this.tempDirectory, "saves-combat-actions"),
            Path.Combine(this.tempDirectory, "profiles-combat-actions.db"),
            rng: RngState.Create(91));
        await using var server = new TcpGameServer(runtime, new ServerOptions { BindAddress = "127.0.0.1", Port = 0 });
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest { Username = "CombatActions", Password = "secret" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationStartRequest { PlayerId = profile.PlayerId }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 1, Id = "wizard" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 2, Ids = new[] { "arcana", "history" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 4, Id = "sage" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 3, Id = "elf", SecondaryId = "elf-highelf" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 5,
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 8, ["Dexterity"] = 14, ["Constitution"] = 13, ["Intelligence"] = 15, ["Wisdom"] = 12, ["Charisma"] = 10 },
            BackgroundIncreases = new Dictionary<string, int> { ["Intelligence"] = 2, ["Constitution"] = 1 },
        }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 6, ClassEquipmentOptionId = "a", BackgroundEquipmentOptionId = "a" }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "species:elf:keen-senses", Ids = new[] { "perception" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest { PlayerId = profile.PlayerId, Kind = 10, Id = "standard-languages", Ids = new[] { "draconic", "elvish" } }));
        Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = profile.PlayerId,
            Kind = 7,
            Cantrips = new[] { "fire-bolt", "light", "minor-illusion" },
            PreparedSpells = new[] { "magic-missile", "shield", "mage-armor", "detect-magic" },
            Spellbook = new[] { "magic-missile", "shield", "mage-armor", "detect-magic", "find-familiar", "sleep" },
        }));
        var created = await client.CompleteCreationAsync(profile.PlayerId, "Elara", "NeutralGood");

        var lobby = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            // Use a scene without an enter-scene encounter trigger so starting the lobby cannot
            // damage or down the wizard before this test replaces the active combat state.
            Settings = new LobbySettingsMessage { Name = "Combat Actions Table", WorldCreation = new WorldCreationSettingsMessage { CampaignId = "watchtower-frontier" }, SceneId = "collapsed-watchtower" },
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            TargetPlayerId = profile.PlayerId,
            CharacterId = created.CharacterId,
        }));
        Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            Ready = true,
        }));
        var started = Assert.IsType<LobbyStartedEvent>(await client.SendAsync(new StartLobbyRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = lobby.Lobby.LobbyId,
            ActivePartyCharacterIds = new[] { created.CharacterId },
        }));

        var session = runtime.Sessions.Values.Single(state => state.State.GameId == started.GameId);
        var wizard = session.State.Characters.Values.Single();
        var wizardInventory = wizard.Inventory;
        var offhand = wizardInventory.Equipped.FirstOrDefault(equipment => equipment.Slot == EquipmentSlot.OffHand);
        if (offhand is not null)
        {
            wizardInventory = InventoryRules.Unequip(wizardInventory, offhand.EntryId);
        }

        if (!wizardInventory.Items.Any(item => string.Equals(item.ItemId, "component-pouch", StringComparison.OrdinalIgnoreCase)))
        {
            wizardInventory = InventoryRules.AddItem(wizardInventory, runtime.Content.Items, "component-pouch").Inventory;
        }

        var prepared = wizard.Spellcasting.PreparedSpells.Append("fireball").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var slots = new Dictionary<int, int>(wizard.Spellcasting.SlotsRemaining) { [3] = 1 };
        // Entering collapsed-watchtower auto-starts its entry encounter; clear any damage or
        // conditions it left on the wizard before installing this test's deterministic combats.
        var wizardWithFireball = wizard with
        {
            CurrentHp = 50,
            MaxHp = 50,
            TemporaryHp = 0,
            IsDead = false,
            ActiveEffects = Array.Empty<ActiveEffect>(),
            Inventory = wizardInventory,
            Spellcasting = wizard.Spellcasting with { PreparedSpells = prepared, SlotsRemaining = slots },
        };
        var baseState = session.State with
        {
            Characters = new Dictionary<Guid, Character> { [wizardWithFireball.Id] = wizardWithFireball },
        };

        CombatState BuildCombat(GridPosition[] monsterPositions, out Guid[] monsterIds)
        {
            var spawns = monsterPositions
                .Select(position => new MonsterSpawn("goblin-warrior", position, HpOverride: 50))
                .ToArray();
            var startedCombat = CombatRules.StartCombat(baseState, runtime.Content, spawns);
            var combat = startedCombat.Combat;
            monsterIds = combat.Combatants.Values.Where(combatant => !combatant.IsPlayerCharacter).Select(combatant => combatant.Id).ToArray();
            combat = combat.WithCombatant(combat.Combatants[wizardWithFireball.Id] with { Position = new GridPosition(1, 1) });
            var order = new[] { wizardWithFireball.Id }.Concat(monsterIds).ToArray();
            return combat with
            {
                InitiativeOrder = order,
                CurrentTurnIndex = 0,
                Allowances = new Dictionary<Guid, CombatantAllowances>(
                    order.Select((id, index) => new KeyValuePair<Guid, CombatantAllowances>(
                        id,
                        index == 0 ? CombatantAllowances.ForTurn(30) : CombatantAllowances.None with { Reactions = 1 }))),
                Phase = CombatPhase.Active,
            };
        }

        var oaCombat = BuildCombat(new[] { new GridPosition(1, 2) }, out _);
        oaCombat = oaCombat.WithCombatant(oaCombat.Combatants[wizardWithFireball.Id] with { Position = new GridPosition(2, 2) });
        session.SetState(baseState with { ActiveCombat = oaCombat }, markDirty: false);
        var moveResponse = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatMoveRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Dx = 1,
            Dy = -1,
        }));
        Assert.True(moveResponse.Success, moveResponse.Message);
        Assert.Null(moveResponse.Snapshot.Combat!.PendingReaction);
        var movedWizard = moveResponse.Snapshot.Combat.Combatants.Single(combatant => combatant.Id == wizardWithFireball.Id);
        Assert.Equal(3, movedWizard.X);
        Assert.Equal(1, movedWizard.Y);
        Assert.Contains("Opportunity", moveResponse.Message, StringComparison.OrdinalIgnoreCase);

        var readyCombat = BuildCombat(new[] { new GridPosition(2, 0) }, out var readyMonsterIds);
        session.SetState(baseState with { ActiveCombat = readyCombat }, markDirty: false);
        var readyResponse = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatReadyRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            TriggerKind = (int)CombatTriggerKind.TurnStarted,
            TriggerSubject = (int)CombatTriggerSubject.Hostile,
            PayloadKind = (int)CombatActionKind.Attack,
            TargetId = readyMonsterIds[0],
        }));
        Assert.True(readyResponse.Success, readyResponse.Message);
        Assert.NotNull(readyResponse.Snapshot.Combat!.Combatants.Single(combatant => combatant.Id == wizardWithFireball.Id).ReadiedAction);
        var endTurnResponse = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatEndTurnRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
        }));
        Assert.True(endTurnResponse.Success, endTurnResponse.Message);
        var pendingReaction = Assert.IsType<GamePendingReactionMessage>(endTurnResponse.Snapshot.Combat!.PendingReaction);
        Assert.Equal(wizardWithFireball.Id, pendingReaction.ReactorId);
        var reactionResponse = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatReactionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            PendingReactionId = pendingReaction.PendingReactionId,
            Accept = true,
        }));
        Assert.True(reactionResponse.Success, reactionResponse.Message);
        Assert.Null(reactionResponse.Snapshot.Combat!.PendingReaction);
        Assert.Null(reactionResponse.Snapshot.Combat.Combatants.Single(combatant => combatant.Id == wizardWithFireball.Id).ReadiedAction);

        var areaCombat = BuildCombat(new[] { new GridPosition(6, 0), new GridPosition(7, 0) }, out var areaMonsterIds);
        session.SetState(baseState with { ActiveCombat = areaCombat }, markDirty: false);
        var fireballResponse = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatCastSpellRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            SpellId = "fireball",
            SlotLevel = 3,
            OriginX = 6,
            OriginY = 0,
            OriginZ = 0,
        }));
        Assert.True(fireballResponse.Success, fireballResponse.Message);
        foreach (var monsterId in areaMonsterIds)
        {
            Assert.True(fireballResponse.Snapshot.Combat!.Combatants.Single(combatant => combatant.Id == monsterId).Hp < 50);
        }

        var studyCombat = BuildCombat(new[] { new GridPosition(1, 0) }, out var studyMonsterIds);
        session.SetState(baseState with { ActiveCombat = studyCombat }, markDirty: false);
        var studyResponse = Assert.IsType<GameActionResponse>(await client.SendAsync(new CombatSpecialActionRequest
        {
            PlayerId = profile.PlayerId,
            GameId = started.GameId,
            Action = "study",
            TargetId = studyMonsterIds[0],
            SkillId = "investigation",
        }));
        Assert.True(studyResponse.Success, studyResponse.Message);
        Assert.Contains("studies", studyResponse.Message, StringComparison.OrdinalIgnoreCase);
        await server.StopAsync();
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

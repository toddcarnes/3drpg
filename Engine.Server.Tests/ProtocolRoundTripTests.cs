namespace Engine.Server.Tests;

using Engine.Protocol;
using MessagePack;
using Xunit;

public sealed class ProtocolRoundTripTests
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
    public void CreationStartAndCancelRequests_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        Assert.Equal(playerId, RoundTrip(new CreationStartRequest { PlayerId = playerId }).PlayerId);
        Assert.Equal(playerId, RoundTrip(new CreationCancelRequest { PlayerId = playerId }).PlayerId);
    }

    [Fact]
    public void CreationChoiceRequest_RoundTripsAllFields()
    {
        var playerId = Guid.NewGuid();
        var message = new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 5,
            Id = "fighter",
            Ids = new[] { "athletics", "perception" },
            SecondaryId = "elf-highelf",
            AbilityScoreMethod = 0,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 15, ["Dexterity"] = 14 },
            BackgroundIncreases = new Dictionary<string, int> { ["Strength"] = 2, ["Constitution"] = 1 },
            ClassEquipmentOptionId = "a",
            BackgroundEquipmentOptionId = "b",
            Cantrips = new[] { "fire-bolt" },
            PreparedSpells = new[] { "magic-missile" },
            Spellbook = new[] { "magic-missile", "shield" },
            Invocations = new[] { "invocation-1" },
            CharacterName = "Aria",
            TargetStep = 2,
        };

        var result = RoundTrip(message);
        Assert.Equal(playerId, result.PlayerId);
        Assert.Equal(5, result.Kind);
        Assert.Equal("fighter", result.Id);
        Assert.Equal(new[] { "athletics", "perception" }, result.Ids);
        Assert.Equal("elf-highelf", result.SecondaryId);
        Assert.Equal(0, result.AbilityScoreMethod);
        Assert.Equal(15, result.AbilityScores!["Strength"]);
        Assert.Equal(2, result.BackgroundIncreases!["Strength"]);
        Assert.Equal("a", result.ClassEquipmentOptionId);
        Assert.Equal("b", result.BackgroundEquipmentOptionId);
        Assert.Equal("fire-bolt", result.Cantrips![0]);
        Assert.Equal("magic-missile", result.PreparedSpells![0]);
        Assert.Equal("shield", result.Spellbook![1]);
        Assert.Equal("invocation-1", result.Invocations![0]);
        Assert.Equal("Aria", result.CharacterName);
        Assert.Equal(2, result.TargetStep);
    }

    [Fact]
    public void CombatExperienceMessages_RoundTripNewMetadata()
    {
        var spell = new GameSpellOptionMessage
        {
            SpellId = "fireball",
            Name = "Fireball",
            Unsupported = true,
            UnsupportedReason = "Area damage requires GM adjudication.",
            RangeKind = "Feet",
            RangeFeet = 150,
            TargetingKind = "Area",
            AreaShape = "Sphere",
            AreaSizeFeet = 20,
            MaxTargets = 3,
        };
        var spellResult = RoundTrip(spell);
        Assert.True(spellResult.Unsupported);
        Assert.Equal("Area damage requires GM adjudication.", spellResult.UnsupportedReason);
        Assert.Equal("Feet", spellResult.RangeKind);
        Assert.Equal(150, spellResult.RangeFeet);
        Assert.Equal("Area", spellResult.TargetingKind);
        Assert.Equal("Sphere", spellResult.AreaShape);
        Assert.Equal(20, spellResult.AreaSizeFeet);
        Assert.Equal(3, spellResult.MaxTargets);

        var combatant = new GameCombatantSnapshotMessage
        {
            Id = Guid.NewGuid(),
            Name = "Archer",
            AttackRangeFeet = 30,
            ReadiedAction = new GameReadiedActionMessage
            {
                TriggerKind = 2,
                TriggerSummary = "hostile enters 5 ft",
                PayloadKind = 0,
                PayloadSummary = "Attack",
            },
        };
        var combatantResult = RoundTrip(combatant);
        Assert.Equal(30, combatantResult.AttackRangeFeet);
        Assert.NotNull(combatantResult.ReadiedAction);
        Assert.Equal("hostile enters 5 ft", combatantResult.ReadiedAction!.TriggerSummary);

        var combatSnapshot = new GameCombatSnapshotMessage
        {
            PendingReaction = new GamePendingReactionMessage
            {
                PendingReactionId = Guid.NewGuid(),
                Kind = 0,
                Summary = "Opportunity attack against Hero",
                TriggerSubjectId = Guid.NewGuid(),
                TriggerSubjectName = "Hero",
                ReactorId = Guid.NewGuid(),
                ReactorName = "Goblin",
            },
        };
        var combatSnapshotResult = RoundTrip(combatSnapshot);
        Assert.NotNull(combatSnapshotResult.PendingReaction);
        Assert.Equal("Opportunity attack against Hero", combatSnapshotResult.PendingReaction!.Summary);

        var snapshot = new GameSnapshotResponse { TerrainCodes = new[] { ".~#", "..." }, IsTutorialCampaign = true };
        var snapshotResult = RoundTrip(snapshot);
        Assert.Equal(new[] { ".~#", "..." }, snapshotResult.TerrainCodes);
        Assert.True(snapshotResult.IsTutorialCampaign);

        var action = new CombatSpecialActionRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            Action = "utilize",
            TargetId = Guid.NewGuid(),
            SkillId = "perception",
            ObjectId = "door:test-door",
            Operation = "open",
        };
        var actionResult = RoundTrip(action);
        Assert.Equal("utilize", actionResult.Action);
        Assert.Equal(action.TargetId, actionResult.TargetId);
        Assert.Equal("perception", actionResult.SkillId);
        Assert.Equal("door:test-door", actionResult.ObjectId);
        Assert.Equal("open", actionResult.Operation);

        var cast = new CombatCastSpellRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            SpellId = "fireball",
            SlotLevel = 3,
            TargetIds = new[] { Guid.NewGuid(), Guid.NewGuid() },
            OriginX = 3,
            OriginY = 4,
            OriginZ = 0,
        };
        var castResult = RoundTrip(cast);
        Assert.Equal(2, castResult.TargetIds!.Length);
        Assert.Equal(3, castResult.OriginX);
        Assert.Equal(4, castResult.OriginY);

        var ready = new CombatReadyRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            TriggerKind = 2,
            TriggerSubject = 2,
            TriggerRangeFeet = 5,
            PayloadKind = 0,
            TargetId = Guid.NewGuid(),
        };
        var readyResult = RoundTrip(ready);
        Assert.Equal(2, readyResult.TriggerKind);
        Assert.Equal(5, readyResult.TriggerRangeFeet);
        Assert.Equal(ready.TargetId, readyResult.TargetId);

        var reaction = new CombatReactionRequest
        {
            PlayerId = Guid.NewGuid(),
            GameId = Guid.NewGuid(),
            PendingReactionId = Guid.NewGuid(),
            Accept = true,
        };
        var reactionResult = RoundTrip(reaction);
        Assert.True(reactionResult.Accept);
        Assert.Equal(reaction.PendingReactionId, reactionResult.PendingReactionId);
    }

    [Fact]
    public void CreationStepResponseAndOptions_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var message = new CreationStepResponse
        {
            PlayerId = playerId,
            Step = 0,
            StepNumber = 1,
            StepName = "Class",
            Options = new[]
            {
                new CreationOptionMessage
                {
                    Id = "fighter",
                    Label = "Fighter",
                    Description = "Martial class",
                    Metadata = new Dictionary<string, string> { ["hitDie"] = "10" },
                },
            },
            CompletedSteps = new[] { 0, 1 },
            IsComplete = false,
            Prompt = "Choose a class.",
            MinSelections = 1,
            MaxSelections = 1,
            Metadata = new Dictionary<string, string> { ["source"] = "test" },
        };

        var result = RoundTrip(message);
        Assert.Equal(playerId, result.PlayerId);
        Assert.Equal(1, result.StepNumber);
        Assert.Equal("Class", result.StepName);
        Assert.Equal("fighter", result.Options[0].Id);
        Assert.Equal("10", result.Options[0].Metadata!["hitDie"]);
        Assert.Equal(new[] { 0, 1 }, result.CompletedSteps);
        Assert.Equal("Choose a class.", result.Prompt);
        Assert.Equal(1, result.MinSelections);
        Assert.Equal(1, result.MaxSelections);
        Assert.Equal("test", result.Metadata!["source"]);
    }

    [Fact]
    public void ConfirmationErrorCancelledAndPartyMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var confirmation = RoundTrip(new CreationSelectionConfirmed
        {
            PlayerId = playerId,
            Step = 1,
            StepNumber = 2,
            StepName = "Species",
            Advanced = true,
            IsComplete = false,
        });
        Assert.Equal("Species", confirmation.StepName);
        Assert.True(confirmation.Advanced);

        var error = RoundTrip(new CreationErrorResponse { Code = "invalid_step", Message = "Wrong step." });
        Assert.Equal("invalid_step", error.Code);
        Assert.Equal("Wrong step.", error.Message);

        var cancelled = RoundTrip(new CreationCancelledMessage { PlayerId = playerId });
        Assert.Equal(playerId, cancelled.PlayerId);

        var characterId = Guid.NewGuid();
        var party = RoundTrip(new PartyUpdatedMessage
        {
            ActiveCharacterIds = new[] { characterId },
            RosterCharacterIds = new[] { characterId, Guid.NewGuid() },
            UpdatedCharacterId = characterId,
        });
        Assert.Equal(characterId, party.ActiveCharacterIds[0]);
        Assert.Equal(2, party.RosterCharacterIds.Length);
        Assert.Equal(characterId, party.UpdatedCharacterId);
    }

    [Fact]
    public void CharacterCreatedMessage_RoundTripsFullSheet()
    {
        var characterId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var message = new CharacterCreatedMessage
        {
            CharacterId = characterId,
            OwnerId = ownerId,
            Name = "Elara",
            Level = 1,
            ClassId = "wizard",
            SpeciesId = "elf",
            LineageId = "elf-highelf",
            BackgroundId = "sage",
            AbilityScores = new Dictionary<string, int> { ["Intelligence"] = 17, ["Constitution"] = 14 },
            HitDie = 6,
            MaxHp = 8,
            CurrentHp = 8,
            ProficiencyBonus = 2,
            ArmorClass = 12,
            Initiative = 2,
            SpellSaveDC = 13,
            SpellAttackBonus = 5,
            SpellSlots = new Dictionary<int, int> { [1] = 2 },
            Cantrips = new[] { "fire-bolt", "light", "prestidigitation" },
            PreparedSpells = new[] { "magic-missile" },
            Spellbook = new[] { "magic-missile", "shield" },
            EquipmentItemIds = new[] { "dagger", "spellbook" },
            CurrencyCopper = 1000,
            FeatureIds = new[] { "spellcasting-1" },
            TraitIds = new[] { "keen-senses" },
            FeatIds = new[] { "magic-initiate" },
        };

        var result = RoundTrip(message);
        Assert.Equal(characterId, result.CharacterId);
        Assert.Equal(ownerId, result.OwnerId);
        Assert.Equal("Elara", result.Name);
        Assert.Equal("elf-highelf", result.LineageId);
        Assert.Equal(17, result.AbilityScores["Intelligence"]);
        Assert.Equal(2, result.SpellSlots![1]);
        Assert.Equal("fire-bolt", result.Cantrips![0]);
        Assert.Equal(1000, result.CurrencyCopper);
        Assert.Equal("magic-initiate", result.FeatIds[0]);
    }

    [Fact]
    public void ProceduralWorldExportMessagesAndExportsDirectory_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var gameId = Guid.NewGuid();
        var request = RoundTrip(new ExportProceduralWorldRequest
        {
            PlayerId = playerId,
            GameId = gameId,
            SaveId = "save-1",
            PackId = "my-export",
            PackVersion = "2.1.0",
            FileName = "custom-name",
            Overwrite = true,
            InstallInPackRegistry = true,
        });
        Assert.Equal(playerId, request.PlayerId);
        Assert.Equal(gameId, request.GameId);
        Assert.Equal("save-1", request.SaveId);
        Assert.Equal("my-export", request.PackId);
        Assert.Equal("2.1.0", request.PackVersion);
        Assert.Equal("custom-name", request.FileName);
        Assert.True(request.Overwrite);
        Assert.True(request.InstallInPackRegistry);

        var archiveBytes = new byte[] { 1, 2, 3, 4 };
        var response = RoundTrip(new ExportProceduralWorldResponse
        {
            Success = true,
            Code = null,
            Message = "Exported.",
            SourceKind = "save",
            GameId = gameId,
            SaveId = "save-1",
            WorldName = "Roundtrip World",
            PackId = "my-export",
            PackVersion = "2.1.0",
            ArchivePath = "C:/data/exports/my-export.3drpgpack",
            ArchiveFileName = "my-export.3drpgpack",
            ArchiveHash = "abc123",
            ArchiveSizeBytes = archiveBytes.LongLength,
            ArchiveBytes = archiveBytes,
            ManifestName = "Roundtrip World (Generated World)",
            ManifestDescription = "Description",
            SceneCount = 2,
            FactionCount = 3,
            JurisdictionCount = 4,
            EconomyPolicyCount = 5,
            MerchantCount = 6,
            DialogueCount = 7,
            WorldNpcCount = 8,
            EncounterTableCount = 9,
            Installed = false,
            InstalledPack = null,
            InstallCode = "packs_dir_unconfigured",
            InstallMessage = "Install failed.",
            Warnings = new[] { "warning-1" },
            Errors = new[] { new ExportProceduralWorldIssue { Code = "issue", Message = "Issue message" } },
        });
        Assert.True(response.Success);
        Assert.Equal("save", response.SourceKind);
        Assert.Equal("Roundtrip World", response.WorldName);
        Assert.Equal("my-export", response.PackId);
        Assert.Equal(archiveBytes, response.ArchiveBytes);
        Assert.Equal(9, response.EncounterTableCount);
        Assert.Equal("packs_dir_unconfigured", response.InstallCode);
        Assert.Equal("warning-1", Assert.Single(response.Warnings));
        Assert.Equal("issue", Assert.Single(response.Errors).Code);

        var packs = RoundTrip(new ListContentPacksResponse
        {
            Packs = new[] { new ContentPackSummaryMessage { Id = "p", Name = "Pack" } },
            DataDirectory = "data",
            SavesDirectory = "saves",
            PacksDirectory = "packs",
            ExportsDirectory = "exports",
        });
        Assert.Equal("exports", packs.ExportsDirectory);
        Assert.Equal("p", Assert.Single(packs.Packs).Id);
    }

    [Fact]
    public void WorldCreationAndUpdateLobbySettings_RoundTripAllWorldgenFields()
    {
        var playerId = Guid.NewGuid();
        var lobbyId = Guid.NewGuid();
        var request = RoundTrip(new UpdateLobbySettingsRequest
        {
            PlayerId = playerId,
            LobbyId = lobbyId,
            Settings = new LobbySettingsMessage
            {
                Name = "World Lobby",
                Visibility = 1,
                MaxPlayers = 4,
                MaxSpectators = 8,
                Password = "pw",
                MulticlassingEnabled = true,
                MilestoneLeveling = true,
                EncumbranceVariant = true,
                WeightlessCoins = true,
                WorldCreation = new WorldCreationSettingsMessage
                {
                    CampaignId = "endless-frontier",
                    ModPackIds = new[] { "universal-gear", "mod-two" },
                    WorldName = "Roundtrip World",
                    WorldgenThemeId = "frostbound-reaches",
                    WorldSeed = 123456789UL,
                    WorldgenPresetId = "frozen-frontier",
                    WorldSize = 3,
                    Options = new WorldGenerationOptionsMessage
                    {
                        WaterCoverage = 0.25,
                        TemperatureBias = -0.50,
                        MoistureBias = 0.30,
                        Ruggedness = 0.75,
                        RiverDensity = 0.65,
                        SettlementDensity = 0.85,
                        SiteDensity = 0.70,
                        RoadDensity = 0.55,
                        MonsterAbundance = 0.45,
                        WildlifeAbundance = 0.35,
                        HazardIntensity = 0.60,
                        MaxDangerTier = 12,
                        MultiClimateWorld = false,
                        FactionCount = 7,
                    },
                },
            },
        });
        Assert.Equal(playerId, request.PlayerId);
        Assert.Equal(lobbyId, request.LobbyId);
        Assert.True(request.Settings.EncumbranceVariant);
        Assert.True(request.Settings.WeightlessCoins);
        var world = request.Settings.WorldCreation;
        Assert.Equal("endless-frontier", world.CampaignId);
        Assert.Equal(new[] { "universal-gear", "mod-two" }, world.ModPackIds);
        Assert.Equal("Roundtrip World", world.WorldName);
        Assert.Equal("frostbound-reaches", world.WorldgenThemeId);
        Assert.Equal(123456789UL, world.WorldSeed);
        Assert.Equal("frozen-frontier", world.WorldgenPresetId);
        Assert.Equal(3, world.WorldSize);
        Assert.NotNull(world.Options);
        Assert.Equal(0.25, world.Options!.WaterCoverage);
        Assert.Equal(-0.50, world.Options.TemperatureBias);
        Assert.Equal(0.30, world.Options.MoistureBias);
        Assert.Equal(0.75, world.Options.Ruggedness);
        Assert.Equal(0.65, world.Options.RiverDensity);
        Assert.Equal(0.85, world.Options.SettlementDensity);
        Assert.Equal(0.70, world.Options.SiteDensity);
        Assert.Equal(0.55, world.Options.RoadDensity);
        Assert.Equal(0.45, world.Options.MonsterAbundance);
        Assert.Equal(0.35, world.Options.WildlifeAbundance);
        Assert.Equal(0.60, world.Options.HazardIntensity);
        Assert.Equal(12, world.Options.MaxDangerTier);
        Assert.False(world.Options.MultiClimateWorld);
        Assert.Equal(7, world.Options.FactionCount);
    }

    [Fact]
    public void GuidedCreationPreviewRollSuggestionAndFinalizeMessages_RoundTrip()
    {
        var playerId = Guid.NewGuid();
        var preview = new CreationPreviewMessage
        {
            Name = "Aria",
            Alignment = "Lawful Good",
            ClassId = "fighter",
            SpeciesId = "human",
            BackgroundId = "soldier",
            HasAbilityScores = true,
            AbilityScores = new Dictionary<string, int> { ["Strength"] = 17, ["Dexterity"] = 14 },
            AbilityModifiers = new Dictionary<string, int> { ["Strength"] = 3, ["Constitution"] = 1 },
            HitDie = 10,
            MaxHp = 12,
            ProficiencyBonus = 2,
            ArmorClass = 17,
            Initiative = 2,
            PassivePerception = 12,
            Skills = new[]
            {
                new CreationSkillPreviewMessage
                {
                    SkillId = "athletics",
                    Name = "Athletics",
                    Ability = "Strength",
                    Bonus = 5,
                    Proficient = true,
                },
            },
            WeaponAttacks = new[]
            {
                new CreationWeaponAttackMessage
                {
                    ItemId = "greatsword",
                    WeaponName = "Greatsword",
                    AttackBonus = 5,
                    DamageSummary = "2d6+3 Slashing",
                    Proficient = true,
                },
            },
            EquipmentItemIds = new[] { "greatsword", "shield" },
            CurrencyCopper = 400,
            Languages = new[] { "common", "dwarvish" },
            FeatureIds = new[] { "second-wind" },
            FeatIds = new[] { "savage-attacker" },
            TraitIds = new[] { "human-resourceful" },
            Cantrips = Array.Empty<string>(),
            PreparedSpells = Array.Empty<string>(),
            Spellbook = Array.Empty<string>(),
            WeaponMasteries = new[] { "greatsword" },
            IsComplete = true,
        };

        var previewRequest = RoundTrip(new PreviewCreationRequest
        {
            PlayerId = playerId,
            Choice = new CreationChoiceRequest { PlayerId = playerId, Kind = 5, AbilityScoreMethod = 0 },
        });
        Assert.Equal(playerId, previewRequest.PlayerId);
        Assert.Equal(5, previewRequest.Choice!.Kind);
        var previewResponse = RoundTrip(new PreviewCreationResponse { Success = true, Preview = preview });
        Assert.True(previewResponse.Success);
        Assert.Equal("Aria", previewResponse.Preview!.Name);
        Assert.Equal(5, previewResponse.Preview.Skills[0].Bonus);
        Assert.Equal("greatsword", previewResponse.Preview.WeaponAttacks[0].ItemId);
        Assert.True(previewResponse.Preview.IsComplete);

        var roll = RoundTrip(new CreationRollScoresResponse
        {
            Success = true,
            Scores = new Dictionary<string, int> { ["Strength"] = 16, ["Dexterity"] = 12 },
        });
        Assert.Equal(16, roll.Scores["Strength"]);
        var suggestions = RoundTrip(new CreationNameSuggestionsResponse
        {
            Success = true,
            Names = new[] { "Alder", "Briar" },
        });
        Assert.Equal(new[] { "Alder", "Briar" }, suggestions.Names);
        Assert.Equal(playerId, RoundTrip(new CreationFinalizeRequest { PlayerId = playerId }).PlayerId);

        var step = RoundTrip(new CreationStepResponse { StepName = "Review", IsComplete = true, Preview = preview });
        Assert.Equal("Aria", step.Preview!.Name);
    }

    [Fact]
    public void Messages_TolerateUnknownFields()
    {
        var playerId = Guid.NewGuid();
        var bytes = MessagePackSerializer.Serialize(new CreationStartRequestWithExtra
        {
            PlayerId = playerId,
            Extra = "future-field",
        });

        var message = MessagePackSerializer.Deserialize<CreationStartRequest>(bytes);
        Assert.NotNull(message);
        Assert.Equal(playerId, message!.PlayerId);
    }
}

[MessagePackObject]
public sealed class CreationStartRequestWithExtra
{
    [Key(0)]
    public Guid PlayerId { get; set; }

    [Key(1)]
    public string? Extra { get; set; }
}

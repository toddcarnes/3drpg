namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Protocol;
using Engine.Server;
using UI.TUI;
using Xunit;

public sealed class WorldCreationAndLobbySettingsTuiTests : IDisposable
{
    private readonly string tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "3drpg-world-creation-tui-" + Guid.NewGuid().ToString("N"));

    public WorldCreationAndLobbySettingsTuiTests()
    {
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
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
    public void WorldSizeMetadata_MatchesCoreGenerationDefaults()
    {
        Assert.Equal(5, ProceduralWorldSizes.All.Length);
        foreach (var size in ProceduralWorldSizes.All)
        {
            var coreSize = (WorldSize)size.Value;
            Assert.Equal(WorldGenerationOptions.GetDimensionForSize(coreSize), size.TilesPerSide);
            Assert.Equal(WorldGenerationOptions.GetDefaultFactionCount(coreSize), size.DefaultFactionCount);
            Assert.True(WorldGenerationOptions.Default.GetEffectiveFactionCount() > 0);
        }

        foreach (var size in ProceduralWorldSizes.All)
        {
            Assert.Equal(WorldGenerationOptions.GetTileMilesForSize((WorldSize)size.Value), size.TileMiles);
            Assert.Contains("sq mi", size.Describe(), StringComparison.Ordinal);
            Assert.Contains($"roughly {size.RealWorldComparison}", size.Describe(), StringComparison.Ordinal);
        }

        var ordered = ProceduralWorldSizes.OrderedWithCurrent(4);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, ordered.Select(size => size.Value).ToArray());
        Assert.Equal("Small", ordered[0].Label);
        Assert.Equal("Medium", ordered[1].Label);
        Assert.Equal(5, ordered.Length);
        Assert.Equal(96, ProceduralWorldSizes.Get(0).SideMiles);
        Assert.Equal(9216, ProceduralWorldSizes.Get(0).AreaSquareMiles);
        Assert.Equal(768, ProceduralWorldSizes.Get(4).SideMiles);
        Assert.Equal(589824, ProceduralWorldSizes.Get(4).AreaSquareMiles);
        Assert.Equal(ProceduralWorldSizes.DefaultValue, ProceduralWorldSizes.Get(99).Value);
    }

    [Fact]
    public void StartingSitePresentation_FormatsCandidatesAndRoundTripsDraftSelection()
    {
        var recommended = new StartingSiteOptionMessage
        {
            SiteId = "site-settlement-2",
            Name = "Oakwatch",
            SiteKind = "Settlement",
            SettlementTier = 2,
            DangerTier = 1,
            X = 12,
            Y = 8,
            IsEligible = true,
            DifficultyTier = "Comfortable",
            Reasons = new[] { "crossroads village", "services: inn/tavern, smithy", "at a road junction" },
        };
        var recommendedLabel = StartingSitePresentation.FormatChoice(1, recommended);
        Assert.Contains("1. Oakwatch", recommendedLabel, StringComparison.Ordinal);
        Assert.Contains("Recommended", recommendedLabel, StringComparison.Ordinal);
        Assert.Contains("Comfortable", recommendedLabel, StringComparison.Ordinal);
        Assert.Contains("services:", recommendedLabel, StringComparison.Ordinal);

        var lessIdeal = new StartingSiteOptionMessage
        {
            SiteId = "site-settlement-3",
            Name = "Bleak Camp",
            SiteKind = "Settlement",
            SettlementTier = 1,
            DangerTier = 1,
            X = 4,
            Y = 9,
            IsEligible = false,
            DifficultyTier = "Hard",
            Reasons = new[] { "minor camp/outpost", "isolated from roads" },
        };
        var lessIdealLabel = StartingSitePresentation.FormatChoice(2, lessIdeal);
        Assert.Contains("Less ideal", lessIdealLabel, StringComparison.Ordinal);
        Assert.Contains("Hard", lessIdealLabel, StringComparison.Ordinal);

        var source = new WorldCreationSettingsMessage
        {
            CampaignId = "endless-frontier",
            ModPackIds = new[] { "mod-a" },
            WorldName = "Preview World",
            WorldgenThemeId = "wilds-borderlands",
            WorldSeed = 42UL,
            WorldgenPresetId = "borderlands-standard",
            WorldSize = 2,
            Options = new WorldGenerationOptionsMessage { WaterCoverage = 0.3, SettlementDensity = 0.7 },
            StartingSiteId = "site-settlement-2",
        };
        var clone = StartingSitePresentation.Clone(source);
        Assert.Equal(source.StartingSiteId, clone.StartingSiteId);
        Assert.NotSame(source.Options, clone.Options);
        Assert.NotSame(source.ModPackIds, clone.ModPackIds);
        clone.WorldSeed = 99UL;
        clone.StartingSiteId = "site-settlement-3";
        clone.ModPackIds![0] = "mod-b";
        clone.Options!.WaterCoverage = 0.5;
        Assert.Equal(42UL, source.WorldSeed);
        Assert.Equal("site-settlement-2", source.StartingSiteId);
        Assert.Equal("mod-a", source.ModPackIds![0]);
        Assert.Equal(0.3, source.Options!.WaterCoverage);

        var draft = WorldSetupDraft.FromWorldCreation(source);
        Assert.Equal("site-settlement-2", draft.StartingSiteId);
        Assert.Equal("site-settlement-2", draft.ToWorldCreationMessage().StartingSiteId);
        Assert.True(draft.HasSameSetup(WorldSetupDraft.FromWorldCreation(StartingSitePresentation.Clone(source))));
    }

    [Fact]
    public void OptionsDraft_DefaultsValidationOverridesAndWireRepresentation()
    {
        var options = new WorldOptionsDraft();
        Assert.True(options.AllDefaults);
        Assert.Null(options.ToMessage());
        var full = options.ToFullMessage();
        Assert.Equal(WorldOptionsDraft.DefaultWaterCoverage, full.WaterCoverage);
        Assert.Equal(WorldOptionsDraft.DefaultRuggedness, full.Ruggedness);
        Assert.Equal(WorldOptionsDraft.DefaultMaxDangerTier, full.MaxDangerTier);
        Assert.True(full.MultiClimateWorld);
        Assert.Null(full.FactionCount);
        Assert.Equal("0.00-0.70", WorldOptionCatalog.Get(WorldOptionField.WaterCoverage).RangeLabel);
        Assert.Equal("Default (4 for Medium)", WorldOptionsDraft.FormatDefaultValue(WorldOptionField.FactionCount, 1));

        Assert.True(options.TryApplyRaw(WorldOptionField.WaterCoverage, "0.30", out var error));
        Assert.Null(error);
        Assert.False(options.AllDefaults);
        var message = options.ToMessage();
        Assert.NotNull(message);
        Assert.Equal(0.30, message!.WaterCoverage);
        Assert.Equal(WorldOptionsDraft.DefaultSettlementDensity, message.SettlementDensity);
        Assert.Null(message.FactionCount);

        Assert.False(options.TryApplyRaw(WorldOptionField.WaterCoverage, "0.71", out error));
        Assert.Contains("0.00-0.70", error);
        Assert.False(options.TryApplyRaw(WorldOptionField.WaterCoverage, "NaN", out error));
        Assert.NotNull(error);
        Assert.False(options.TryApplyRaw(WorldOptionField.TemperatureBias, "1.01", out error));
        Assert.False(options.TryApplyRaw(WorldOptionField.TemperatureBias, "not-a-number", out error));
        Assert.True(options.TryApplyRaw(WorldOptionField.TemperatureBias, "-1.0", out _));
        Assert.Equal(-1.0, options.TemperatureBias);
        Assert.False(options.TryApplyRaw(WorldOptionField.MaxDangerTier, "0", out error));
        Assert.False(options.TryApplyRaw(WorldOptionField.MaxDangerTier, "21", out error));
        Assert.False(options.TryApplyRaw(WorldOptionField.MaxDangerTier, "5.5", out error));
        Assert.True(options.TryApplyRaw(WorldOptionField.MaxDangerTier, "20", out _));
        Assert.Equal(20, options.MaxDangerTier);
        Assert.False(options.TryApplyRaw(WorldOptionField.FactionCount, "1", out error));
        Assert.False(options.TryApplyRaw(WorldOptionField.FactionCount, "13", out error));
        Assert.False(options.TryApplyRaw(WorldOptionField.FactionCount, "abc", out error));
        Assert.True(options.TryApplyRaw(WorldOptionField.FactionCount, "7", out _));
        Assert.Equal(7, options.FactionCount);
        Assert.True(options.TryApplyRaw(WorldOptionField.FactionCount, "default", out _));
        Assert.Null(options.FactionCount);
        Assert.True(options.TryApplyRaw(WorldOptionField.FactionCount, "", out _));
        Assert.Null(options.FactionCount);
        Assert.True(options.TryApplyRaw(WorldOptionField.MultiClimateWorld, "off", out _));
        Assert.False(options.MultiClimateWorld);

        var partial = WorldOptionsDraft.FromMessage(new WorldGenerationOptionsMessage
        {
            WaterCoverage = 0.3,
            MultiClimateWorld = false,
            FactionCount = 6,
        });
        Assert.Equal(0.3, partial.WaterCoverage);
        Assert.Equal(WorldOptionsDraft.DefaultRuggedness, partial.Ruggedness);
        Assert.False(partial.MultiClimateWorld);
        Assert.Equal(6, partial.FactionCount);
        Assert.Equal(
            new[] { WorldOptionField.WaterCoverage, WorldOptionField.MultiClimateWorld, WorldOptionField.FactionCount },
            partial.GetOverriddenFields());
        var overrides = partial.DescribeOverrides(1);
        Assert.Contains("Water Coverage=0.30", overrides);
        Assert.Contains("Multi-Climate World=Off", overrides);
        Assert.Contains("Faction Count=6", overrides);
        var partialMessage = partial.ToMessage();
        Assert.NotNull(partialMessage);
        Assert.Equal(0.3, partialMessage!.WaterCoverage);
        Assert.Equal(6, partialMessage.FactionCount);
        Assert.Equal(WorldOptionsDraft.DefaultHazardIntensity, partialMessage.HazardIntensity);
        Assert.Equal("6", partial.FormatValue(WorldOptionField.FactionCount, 1));
        Assert.Equal("Default (4)", new WorldOptionsDraft().FormatValue(WorldOptionField.FactionCount, 1));
        Assert.Equal("Defaults", new WorldOptionsDraft().DescribeOverrides(1));

        partial.ResetToDefaults();
        Assert.True(partial.AllDefaults);
        Assert.Null(partial.ToMessage());
        Assert.Null(partial.FactionCount);
    }

    [Fact]
    public void PresetAndValidationHelpers_PrefillThemeSeedAndAllowCustomization()
    {
        var pack = CreateProceduralPack();
        var draft = new WorldSetupDraft { CampaignId = pack.Id, WorldgenThemeId = "wilds-borderlands" };
        var raider = WorldCreationValidation.FindPreset(pack, "raider-gauntlet");
        var frozen = WorldCreationValidation.FindPreset(pack, "frozen-frontier");
        Assert.NotNull(raider);
        Assert.NotNull(frozen);
        Assert.Contains("Raider Gauntlet", WorldCreationValidation.FormatPresetChoice(raider!));
        Assert.Contains("424242", WorldCreationValidation.FormatPresetChoice(raider!));

        draft.ApplyPreset(raider, "wilds-borderlands");
        Assert.Equal("raider-gauntlet", draft.WorldgenPresetId);
        Assert.Equal("wilds-borderlands", draft.WorldgenThemeId);
        Assert.Equal(424242UL, draft.WorldSeed);
        Assert.True(draft.Options.AllDefaults);

        // Customizing theme, seed, and options keeps the chosen preset id.
        draft.WorldgenThemeId = "frostbound-reaches";
        draft.WorldSeed = 123UL;
        draft.Options.SettlementDensity = 0.85;
        Assert.Equal("raider-gauntlet", draft.WorldgenPresetId);
        Assert.Equal(123UL, draft.WorldSeed);

        draft.ApplyPreset(frozen, "wilds-borderlands");
        Assert.Equal("frozen-frontier", draft.WorldgenPresetId);
        Assert.Equal("frostbound-reaches", draft.WorldgenThemeId);
        Assert.Null(draft.WorldSeed);
        Assert.Equal(0.85, draft.Options.SettlementDensity);

        draft.ApplyPreset(null, "wilds-borderlands");
        Assert.Null(draft.WorldgenPresetId);
        Assert.Equal("wilds-borderlands", draft.WorldgenThemeId);
        Assert.Null(draft.WorldSeed);

        Assert.True(WorldCreationValidation.TryNormalizeWorldName("  My World  ", out var normalized, out var error));
        Assert.Null(error);
        Assert.Equal("My World", normalized);
        Assert.True(WorldCreationValidation.TryNormalizeWorldName("   ", out normalized, out _));
        Assert.Null(normalized);
        Assert.False(WorldCreationValidation.TryNormalizeWorldName(new string('x', 81), out _, out error));
        Assert.Contains("80", error);
        Assert.True(WorldCreationValidation.TryNormalizeWorldName(new string('x', 80), out normalized, out _));
        Assert.Equal(80, normalized!.Length);

        Assert.True(WorldCreationValidation.TryParseSeed("   ", out var seed, out error));
        Assert.Null(seed);
        Assert.Null(error);
        Assert.True(WorldCreationValidation.TryParseSeed("0", out seed, out _));
        Assert.Equal(0UL, seed);
        Assert.True(WorldCreationValidation.TryParseSeed(ulong.MaxValue.ToString(), out seed, out _));
        Assert.Equal(ulong.MaxValue, seed);
        Assert.False(WorldCreationValidation.TryParseSeed("-1", out _, out error));
        Assert.NotNull(error);
        Assert.False(WorldCreationValidation.TryParseSeed("abc", out _, out _));
        Assert.True(WorldCreationValidation.IsProceduralPack(pack));
        Assert.False(WorldCreationValidation.IsProceduralPack(new ContentPackSummaryMessage { Id = "authored", WorldMode = "authored" }));
    }

    [Fact]
    public void ModLoadOrderDraft_SupportsAddRemoveMoveAndDisplay()
    {
        var loadOrder = new ModLoadOrderDraft(new[] { "a", "a", " ", "b" });
        Assert.Equal(new[] { "a", "b" }, loadOrder.ModIds);
        Assert.False(loadOrder.Add("a"));
        Assert.True(loadOrder.Add("c"));
        Assert.Equal(new[] { "a", "b", "c" }, loadOrder.ModIds);
        Assert.True(loadOrder.MoveUp(2));
        Assert.Equal(new[] { "a", "c", "b" }, loadOrder.ModIds);
        Assert.False(loadOrder.MoveUp(0));
        Assert.True(loadOrder.MoveDown(0));
        Assert.Equal(new[] { "c", "a", "b" }, loadOrder.ModIds);
        Assert.False(loadOrder.MoveDown(2));
        Assert.True(loadOrder.RemoveAt(1));
        Assert.Equal(new[] { "c", "b" }, loadOrder.ModIds);
        Assert.False(loadOrder.RemoveAt(3));
        Assert.Equal("c -> b", loadOrder.Describe());
        Assert.Equal("None", new ModLoadOrderDraft().Describe());
        Assert.Equal(new[] { "c", "b" }, loadOrder.ToArray());
    }

    [Fact]
    public void WorldSetupDraftAndLobbySettingsBuilder_PreserveNonWorldSettings()
    {
        var defaultDraft = new WorldSetupDraft
        {
            CampaignId = "endless-frontier",
            ModPackIds = Array.Empty<string>(),
        };
        var defaultMessage = defaultDraft.ToWorldCreationMessage();
        Assert.Null(defaultMessage.Options);
        Assert.Null(defaultMessage.ModPackIds);
        Assert.Equal(1, defaultMessage.WorldSize);

        var draft = new WorldSetupDraft
        {
            CampaignId = "endless-frontier",
            ModPackIds = new[] { "mod-b", "mod-a" },
            WorldName = "  Draft World  ",
            WorldgenThemeId = "frostbound-reaches",
            WorldSeed = 99UL,
            WorldgenPresetId = "frozen-frontier",
            WorldSize = 3,
        };
        Assert.True(draft.Options.TryApplyRaw(WorldOptionField.SettlementDensity, "0.85", out _));
        Assert.True(draft.Options.TryApplyRaw(WorldOptionField.FactionCount, "7", out _));
        var worldMessage = draft.ToWorldCreationMessage();
        Assert.Equal("Draft World", worldMessage.WorldName);
        Assert.Equal(new[] { "mod-b", "mod-a" }, worldMessage.ModPackIds);
        Assert.Equal(3, worldMessage.WorldSize);
        Assert.NotNull(worldMessage.Options);
        Assert.Equal(0.85, worldMessage.Options!.SettlementDensity);
        Assert.Equal(7, worldMessage.Options.FactionCount);
        Assert.Equal(WorldOptionsDraft.DefaultWaterCoverage, worldMessage.Options.WaterCoverage);

        var original = new LobbySettingsMessage
        {
            Name = "Keep Me",
            Visibility = 1,
            MaxPlayers = 5,
            MaxSpectators = 12,
            Password = "secret",
            SceneId = "scene-1",
            MulticlassingEnabled = true,
            MilestoneLeveling = true,
            EncumbranceVariant = true,
            WeightlessCoins = true,
            ResumeSaveId = "save-1",
            WorldCreation = new WorldCreationSettingsMessage
            {
                CampaignId = "endless-frontier",
                WorldName = "Old",
            },
        };
        var applied = LobbySettingsBuilder.ApplyWorldSetup(original, draft);
        Assert.Equal(original.Name, applied.Name);
        Assert.Equal(original.Visibility, applied.Visibility);
        Assert.Equal(original.MaxPlayers, applied.MaxPlayers);
        Assert.Equal(original.MaxSpectators, applied.MaxSpectators);
        Assert.Equal(original.Password, applied.Password);
        Assert.Equal(original.SceneId, applied.SceneId);
        Assert.Equal(original.MulticlassingEnabled, applied.MulticlassingEnabled);
        Assert.Equal(original.MilestoneLeveling, applied.MilestoneLeveling);
        Assert.Equal(original.EncumbranceVariant, applied.EncumbranceVariant);
        Assert.Equal(original.WeightlessCoins, applied.WeightlessCoins);
        Assert.Equal(original.ResumeSaveId, applied.ResumeSaveId);
        Assert.Equal("Draft World", applied.WorldCreation.WorldName);
        Assert.Equal("Old", original.WorldCreation.WorldName);

        var playerId = Guid.NewGuid();
        var lobbyId = Guid.NewGuid();
        var request = LobbySettingsBuilder.CreateUpdateRequest(playerId, lobbyId, applied);
        Assert.Equal(playerId, request.PlayerId);
        Assert.Equal(lobbyId, request.LobbyId);
        Assert.Equal("Draft World", request.Settings.WorldCreation.WorldName);

        var solo = TuiApplication.CreateSoloLobbySettings("Todd", worldMessage);
        Assert.Equal("Draft World", solo.Name);
        Assert.Equal(2, solo.Visibility);
        Assert.Equal(1, solo.MaxPlayers);
        Assert.Equal(0, solo.MaxSpectators);
        Assert.Same(worldMessage, solo.WorldCreation);
    }

    [Fact]
    public void WorldSetupSummary_DescribesProceduralFieldsAndOmitsThemForAuthored()
    {
        var proceduralPack = CreateProceduralPack();
        var defaultWorld = new WorldCreationSettingsMessage
        {
            CampaignId = proceduralPack.Id,
            WorldgenPresetId = "raider-gauntlet",
            WorldSize = 0,
        };
        var lines = WorldSetupSummary.Describe(defaultWorld, proceduralPack).ToDictionary(line => line.Label, line => line.Value);
        Assert.Equal("Endless Frontier (endless-frontier v1.0.0)", lines["Pack"]);
        Assert.Equal("(auto-generated)", lines["World Name"]);
        Assert.Equal("Raider Gauntlet (raider-gauntlet)", lines["Preset"]);
        Assert.Equal("wilds-borderlands", lines["Theme"]);
        Assert.Equal("Random (rolled at start)", lines["Seed"]);
        Assert.Contains("Small (16x16 tiles", lines["World Size"], StringComparison.Ordinal);
        Assert.Contains("~9,216 sq mi", lines["World Size"], StringComparison.Ordinal);
        Assert.Contains("roughly New Hampshire", lines["World Size"], StringComparison.Ordinal);
        Assert.Equal("Default (3 for Small)", lines["Factions"]);
        Assert.Equal("On", lines["Multi-Climate"]);
        Assert.Equal("Defaults", lines["Generation Options"]);
        Assert.Equal("None", lines["Mods"]);

        var customWorld = new WorldCreationSettingsMessage
        {
            CampaignId = proceduralPack.Id,
            ModPackIds = new[] { "mod-a", "mod-b" },
            WorldName = "Ashen Test",
            WorldgenThemeId = "frostbound-reaches",
            WorldSeed = 999UL,
            WorldgenPresetId = "frozen-frontier",
            WorldSize = 1,
            Options = new WorldGenerationOptionsMessage
            {
                SettlementDensity = 0.85,
                MultiClimateWorld = false,
                FactionCount = 7,
            },
        };
        var customLines = WorldSetupSummary.Describe(customWorld, proceduralPack).ToDictionary(line => line.Label, line => line.Value);
        Assert.Equal("Ashen Test", customLines["World Name"]);
        Assert.Equal("Frozen Frontier (frozen-frontier)", customLines["Preset"]);
        Assert.Equal("frostbound-reaches", customLines["Theme"]);
        Assert.Equal("999", customLines["Seed"]);
        Assert.Contains("Medium (32x32 tiles", customLines["World Size"], StringComparison.Ordinal);
        Assert.Contains("~36,864 sq mi", customLines["World Size"], StringComparison.Ordinal);
        Assert.Contains("roughly Indiana", customLines["World Size"], StringComparison.Ordinal);
        Assert.Equal("7 (override)", customLines["Factions"]);
        Assert.Equal("Off", customLines["Multi-Climate"]);
        Assert.Contains("Settlement Density=0.85", customLines["Generation Options"]);
        Assert.Contains("Multi-Climate World=Off", customLines["Generation Options"]);
        Assert.Contains("Faction Count=7", customLines["Generation Options"]);
        Assert.Equal("mod-a -> mod-b", customLines["Mods"]);

        var authoredPack = new ContentPackSummaryMessage
        {
            Id = "watchtower-frontier",
            Name = "Watchtower Frontier",
            Version = "1.0.0",
            WorldMode = "authored",
        };
        var authoredLines = WorldSetupSummary.Describe(
            new WorldCreationSettingsMessage
            {
                CampaignId = authoredPack.Id,
                ModPackIds = new[] { "mod-a" },
                WorldgenThemeId = "should-not-leak",
                WorldSeed = 123UL,
                Options = new WorldGenerationOptionsMessage { SettlementDensity = 0.9 },
            },
            authoredPack);
        Assert.Equal(new[] { "Pack", "Mods" }, authoredLines.Select(line => line.Label).ToArray());
        Assert.Equal("Watchtower Frontier (watchtower-frontier v1.0.0)", authoredLines[0].Value);
        Assert.Equal("mod-a", authoredLines[1].Value);
    }

    [Fact]
    public async Task TuiWorldSetupDraft_BuildsAndUpdatesProceduralLobbyOverTcp()
    {
        var contentRoot = FindContentRoot();
        var storage = new ServerStoragePaths(
            this.tempDirectory,
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "packs"),
            Path.Combine(this.tempDirectory, "profiles.db"),
            Path.Combine(this.tempDirectory, "settings.json"));
        storage.EnsureDirectoriesExist();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(contentRoot),
            storage.SavesDirectory,
            storage.ProfileDatabasePath,
            storagePaths: storage);
        var options = new ServerOptions { BindAddress = "127.0.0.1", Port = 0 };
        await using var server = new TcpGameServer(runtime, options);
        var port = await server.StartAsync();
        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(new CreateProfileRequest
        {
            Username = "worldsettings",
            Password = "secret",
        }));
        var creationDraft = new WorldSetupDraft
        {
            CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
            WorldName = "TCP Draft World",
            WorldgenThemeId = "wilds-borderlands",
            WorldgenPresetId = "borderlands-standard",
            WorldSize = 0,
        };
        var created = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = TuiApplication.CreateSoloLobbySettings(profile.DisplayName, creationDraft.ToWorldCreationMessage()),
        }));
        Assert.Null(created.Lobby.Settings.WorldCreation.Options);
        Assert.Equal(0, created.Lobby.Settings.WorldCreation.WorldSize);
        Assert.Equal("borderlands-standard", created.Lobby.Settings.WorldCreation.WorldgenPresetId);

        var editDraft = WorldSetupDraft.FromWorldCreation(created.Lobby.Settings.WorldCreation);
        Assert.True(editDraft.Options.TryApplyRaw(WorldOptionField.SettlementDensity, "0.85", out _));
        Assert.True(editDraft.Options.TryApplyRaw(WorldOptionField.FactionCount, "7", out _));
        editDraft.WorldName = "TCP Updated World";
        editDraft.WorldSize = 2;
        editDraft.WorldSeed = 555UL;
        var updateSettings = LobbySettingsBuilder.ApplyWorldSetup(created.Lobby.Settings, editDraft);
        var updated = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(
            LobbySettingsBuilder.CreateUpdateRequest(profile.PlayerId, created.Lobby.LobbyId, updateSettings)));
        Assert.Equal("TCP Updated World", updated.Lobby.Settings.WorldCreation.WorldName);
        Assert.Equal(555UL, updated.Lobby.Settings.WorldCreation.WorldSeed);
        Assert.Equal(2, updated.Lobby.Settings.WorldCreation.WorldSize);
        Assert.Equal(0.85, updated.Lobby.Settings.WorldCreation.Options!.SettlementDensity);
        Assert.Equal(7, updated.Lobby.Settings.WorldCreation.Options.FactionCount);
        Assert.Equal(WorldOptionsDraft.DefaultWaterCoverage, updated.Lobby.Settings.WorldCreation.Options.WaterCoverage);

        var refreshed = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new GetLobbyStateRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = created.Lobby.LobbyId,
        }));
        Assert.Equal("TCP Updated World", refreshed.Lobby.Settings.WorldCreation.WorldName);
        Assert.Equal(7, refreshed.Lobby.Settings.WorldCreation.Options!.FactionCount);

        await server.StopAsync();
    }

    private static ContentPackSummaryMessage CreateProceduralPack()
        => new()
        {
            Id = "endless-frontier",
            Name = "Endless Frontier",
            Version = "1.0.0",
            Kind = "campaign",
            WorldMode = "procedural",
            WorldgenThemeIds = new[] { "wilds-borderlands", "frostbound-reaches" },
            WorldgenPresets = new[]
            {
                new WorldgenPresetMessage
                {
                    Id = "borderlands-standard",
                    Name = "Borderlands Standard",
                    Description = "Balanced frontier.",
                    ThemeId = "wilds-borderlands",
                },
                new WorldgenPresetMessage
                {
                    Id = "raider-gauntlet",
                    Name = "Raider Gauntlet",
                    Description = "Fixed seed frontier.",
                    ThemeId = "wilds-borderlands",
                    Seed = 424242UL,
                },
                new WorldgenPresetMessage
                {
                    Id = "frozen-frontier",
                    Name = "Frozen Frontier",
                    Description = "Cold frontier.",
                    ThemeId = "frostbound-reaches",
                },
            },
        };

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

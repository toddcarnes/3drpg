namespace Engine.Integration.Tests;

using Engine.Core.Content;
using Engine.Core.Domain;
using Engine.Protocol;
using Engine.Server;
using UI.TUI;
using Xunit;

public sealed class HelpSettingsAccessibilityTests : IDisposable
{
    private readonly string tempDirectory = Path.Combine(
        Path.GetTempPath(),
        "3drpg-help-settings-a11y-" + Guid.NewGuid().ToString("N"));

    public HelpSettingsAccessibilityTests()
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
    public void ClientSettingsStore_RoundTripsPreferencesAndFallsBackSafely()
    {
        var settingsPath = Path.Combine(this.tempDirectory, "nested", "settings.json");
        var store = new ClientSettingsStore(settingsPath);
        var defaults = store.Load();
        Assert.Equal(ClientSettings.CurrentVersion, defaults.Version);
        Assert.Equal(MapRenderMode.ClassicAscii, defaults.MapRenderMode);
        Assert.False(defaults.HighContrast);
        Assert.False(defaults.ColorBlindSafe);
        Assert.False(defaults.CompactLayout);
        Assert.Empty(defaults.KeyBindings);
        Assert.Empty(defaults.Hotbars);
        Assert.False(defaults.WelcomeSeen);
        Assert.False(defaults.SoloCreationHintSeen);
        Assert.False(defaults.GameplayHintSeen);
        Assert.False(defaults.TutorialBriefingSeen);

        var customized = new ClientSettings
        {
            DataDirectory = Path.Combine(this.tempDirectory, "data"),
            SavesDirectory = Path.Combine(this.tempDirectory, "saves"),
            PacksDirectory = Path.Combine(this.tempDirectory, "packs"),
            MapRenderMode = MapRenderMode.KenneyMicroNative8,
            HighContrast = true,
            ColorBlindSafe = true,
            CompactLayout = true,
            KeyBindings = new Dictionary<string, string> { [KeyActions.MoveUp] = "K", [KeyActions.Help] = "F2" },
            Hotbars = new Dictionary<string, HotbarSlotAssignment?[]>
            {
                [Guid.Parse("11111111-1111-1111-1111-111111111111").ToString("D")] = new HotbarSlotAssignment?[]
                {
                    new HotbarSlotAssignment
                    {
                        Kind = HotbarActionKind.Item,
                        ContentId = "potion-of-healing",
                        DisplayName = "Potion of Healing",
                    },
                    null,
                    new HotbarSlotAssignment
                    {
                        Kind = HotbarActionKind.Spell,
                        ContentId = "fireball",
                        DisplayName = "Fireball",
                    },
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                },
            },
            WelcomeSeen = true,
            SoloCreationHintSeen = true,
            GameplayHintSeen = true,
            TutorialBriefingSeen = true,
        };
        Assert.True(store.TrySave(customized, out var saveError), saveError);
        Assert.True(File.Exists(settingsPath));
        Assert.False(File.Exists(settingsPath + ".tmp"));

        var reloaded = new ClientSettingsStore(settingsPath).Load();
        Assert.Equal(customized.DataDirectory, reloaded.DataDirectory);
        Assert.Equal(customized.SavesDirectory, reloaded.SavesDirectory);
        Assert.Equal(customized.PacksDirectory, reloaded.PacksDirectory);
        Assert.Equal(MapRenderMode.KenneyMicroNative8, reloaded.MapRenderMode);
        Assert.True(reloaded.HighContrast);
        Assert.True(reloaded.ColorBlindSafe);
        Assert.True(reloaded.CompactLayout);
        Assert.Equal("K", reloaded.KeyBindings[KeyActions.MoveUp]);
        Assert.Equal("F2", reloaded.KeyBindings[KeyActions.Help]);
        var reloadedSlots = reloaded.Hotbars[Guid.Parse("11111111-1111-1111-1111-111111111111").ToString("D")];
        Assert.Equal(10, reloadedSlots.Length);
        Assert.Equal("potion-of-healing", reloadedSlots[0]!.ContentId);
        Assert.Equal(HotbarActionKind.Spell, reloadedSlots[2]!.Kind);
        Assert.True(reloaded.WelcomeSeen);
        Assert.True(reloaded.SoloCreationHintSeen);
        Assert.True(reloaded.GameplayHintSeen);
        Assert.True(reloaded.TutorialBriefingSeen);

        File.WriteAllText(settingsPath, "{ not valid json");
        var corrupt = store.Load();
        Assert.Equal(ClientSettings.CurrentVersion, corrupt.Version);
        Assert.Equal(MapRenderMode.ClassicAscii, corrupt.MapRenderMode);
        Assert.False(corrupt.HighContrast);

        File.WriteAllText(settingsPath, "{\"Version\":1,\"MapRenderMode\":\"NotARenderer\"}");
        var invalidEnum = store.Load();
        Assert.Equal(MapRenderMode.ClassicAscii, invalidEnum.MapRenderMode);
    }

    [Fact]
    public void TuiApplication_LoadsPersistedSettingsAndBindingsAtStartup()
    {
        var settingsPath = Path.Combine(this.tempDirectory, "app-settings.json");
        var store = new ClientSettingsStore(settingsPath);
        var characterId = Guid.NewGuid();
        var settings = new ClientSettings
        {
            MapRenderMode = MapRenderMode.DawnLikeZoom8,
            HighContrast = true,
            KeyBindings = new Dictionary<string, string> { [KeyActions.Inventory] = "1", [KeyActions.UseItem] = "F3" },
            Hotbars = new Dictionary<string, HotbarSlotAssignment?[]>
            {
                [characterId.ToString("D")] = new HotbarSlotAssignment?[]
                {
                    new HotbarSlotAssignment
                    {
                        Kind = HotbarActionKind.Item,
                        ContentId = "potion-of-healing",
                        DisplayName = "Potion of Healing",
                    },
                },
            },
            WelcomeSeen = true,
        };
        Assert.True(store.TrySave(settings, out _));

        var app = new TuiApplication(
            "127.0.0.1",
            7777,
            autoStartServer: false,
            settingsPath: settingsPath);
        // Legacy crushed 8x8 zoom setting migrates to readable 16x16 tiles (#116).
        Assert.Equal(MapRenderMode.DawnLikeNative16, app.Settings.MapRenderMode);
        Assert.True(app.Settings.HighContrast);
        Assert.True(app.Settings.WelcomeSeen);
        Assert.Equal("I", app.KeyBindings.FormatKey(KeyActions.Inventory));
        Assert.Equal("F3", app.KeyBindings.FormatKey(KeyActions.UseItem));
        Assert.Equal("W", app.KeyBindings.FormatKey(KeyActions.MoveUp));
        var loadedSlots = HotbarRules.GetSlots(app.Settings, characterId);
        Assert.Equal("potion-of-healing", loadedSlots[0]!.ContentId);
    }

    [Fact]
    public void KeyBindingSet_DefaultsResolveAcrossContextsAndRejectReservedKeys()
    {
        var bindings = new KeyBindingSet();
        Assert.Equal(KeyActions.Help, bindings.MatchAction(Key('?', ConsoleKey.Oem2, shift: true), KeyContext.LocalScene));
        Assert.Equal(KeyActions.Pause, bindings.MatchAction(Key('Q', ConsoleKey.Q), KeyContext.Overland));
        Assert.Equal(KeyActions.MoveUp, bindings.MatchAction(Key('W', ConsoleKey.W), KeyContext.Overland));
        Assert.Equal(KeyActions.CycleMapRenderer, bindings.MatchAction(Key('P', ConsoleKey.P), KeyContext.LocalScene));
        Assert.Equal(KeyActions.CycleMapRenderer, bindings.MatchAction(Key('P', ConsoleKey.P), KeyContext.Combat));
        Assert.Equal(KeyActions.CycleMapRenderer, bindings.MatchAction(Key('P', ConsoleKey.P), KeyContext.Overland));
        Assert.Equal(KeyActions.CyclePace, bindings.MatchAction(Key('G', ConsoleKey.G), KeyContext.Overland));
        Assert.Equal(KeyActions.Rest, bindings.MatchAction(Key('R', ConsoleKey.R), KeyContext.Overland));
        Assert.Equal(KeyActions.DoorInteraction, bindings.MatchAction(Key('E', ConsoleKey.E), KeyContext.LocalScene));
        Assert.Equal(KeyActions.EndTurn, bindings.MatchAction(Key('E', ConsoleKey.E), KeyContext.Combat));
        Assert.Equal(KeyActions.EnterSite, bindings.MatchAction(Key('E', ConsoleKey.E), KeyContext.Overland));
        Assert.Null(bindings.MatchAction(Key('B', ConsoleKey.B), KeyContext.LocalScene));
        Assert.Equal(KeyActions.Talk, bindings.MatchAction(Key('N', ConsoleKey.N), KeyContext.LocalScene));
        Assert.Equal(KeyActions.BonusAction, bindings.MatchAction(Key('B', ConsoleKey.B), KeyContext.Combat));
        Assert.Equal(KeyActions.CombatAction, bindings.MatchAction(Key('X', ConsoleKey.X), KeyContext.Combat));
        Assert.Equal(KeyActions.DropIn, bindings.MatchAction(Key('X', ConsoleKey.X), KeyContext.Overland));
        Assert.Equal(KeyActions.TrapInteraction, bindings.MatchAction(Key('T', ConsoleKey.T), KeyContext.LocalScene));
        Assert.Equal(KeyActions.ContinueTravel, bindings.MatchAction(Key('T', ConsoleKey.T), KeyContext.Overland));
        Assert.Null(bindings.MatchAction(Key('\r', ConsoleKey.Enter), KeyContext.LocalScene));
        Assert.Null(bindings.MatchAction(Key('\u001b', ConsoleKey.Escape), KeyContext.LocalScene));
        Assert.Null(bindings.MatchAction(Key('\0', ConsoleKey.F1), KeyContext.LocalScene));

        foreach (var reserved in new[]
        {
            Key('\u001b', ConsoleKey.Escape),
            Key('\r', ConsoleKey.Enter),
            Key('\0', ConsoleKey.F1),
            Key('\0', ConsoleKey.UpArrow),
        })
        {
            var result = bindings.Bind(KeyActions.MoveUp, reserved);
            Assert.False(result.Success);
            Assert.Contains("reserved", result.Error, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal("W", bindings.FormatKey(KeyActions.MoveUp));

        var digit = bindings.Bind(KeyActions.UseItem, Key('1', ConsoleKey.D1));
        Assert.False(digit.Success);
        Assert.Contains("hotbar", digit.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Null(bindings.MatchAction(Key('1', ConsoleKey.D1), KeyContext.LocalScene));
        Assert.Equal("U", bindings.FormatKey(KeyActions.UseItem));
    }

    [Fact]
    public void KeyBindingSet_RebindsSwapsDisjointConflictsAndResets()
    {
        var bindings = new KeyBindingSet();
        var rebound = bindings.Bind(KeyActions.MoveUp, Key('\0', ConsoleKey.F2));
        Assert.True(rebound.Success);
        Assert.Equal("F2", rebound.AssignedKey);
        Assert.Null(rebound.SwappedActionId);
        Assert.Equal(KeyActions.MoveUp, bindings.MatchAction(Key('\0', ConsoleKey.F2), KeyContext.LocalScene));
        Assert.NotEqual(KeyActions.MoveUp, bindings.MatchAction(Key('W', ConsoleKey.W), KeyContext.LocalScene));

        var swapped = bindings.Bind(KeyActions.Help, Key('Q', ConsoleKey.Q));
        Assert.True(swapped.Success);
        Assert.Equal(KeyActions.Pause, swapped.SwappedActionId);
        Assert.Equal("?", swapped.SwappedKey);
        Assert.Equal("Q", bindings.FormatKey(KeyActions.Help));
        Assert.Equal("?", bindings.FormatKey(KeyActions.Pause));
        Assert.Equal(KeyActions.Help, bindings.MatchAction(Key('Q', ConsoleKey.Q), KeyContext.Combat));
        Assert.Equal(KeyActions.Pause, bindings.MatchAction(Key('?', ConsoleKey.Oem2, shift: true), KeyContext.Combat));

        var disjoint = bindings.Bind(KeyActions.OverlandTravel, Key('N', ConsoleKey.N));
        Assert.True(disjoint.Success);
        Assert.Null(disjoint.SwappedActionId);
        Assert.Equal(KeyActions.Talk, bindings.MatchAction(Key('N', ConsoleKey.N), KeyContext.LocalScene));
        Assert.Equal(KeyActions.OverlandTravel, bindings.MatchAction(Key('N', ConsoleKey.N), KeyContext.Overland));

        var modified = bindings.Bind(KeyActions.Inventory, new ConsoleKeyInfo('\u000b', ConsoleKey.K, shift: false, alt: false, control: true));
        Assert.True(modified.Success);
        Assert.Equal("Ctrl+K", modified.AssignedKey);
        Assert.Equal(KeyActions.Inventory, bindings.MatchAction(new ConsoleKeyInfo('\u000b', ConsoleKey.K, shift: false, alt: false, control: true), KeyContext.Overland));

        var modifiedDigit = bindings.Bind(KeyActions.UseItem, new ConsoleKeyInfo('\u0001', ConsoleKey.D1, shift: false, alt: false, control: true));
        Assert.True(modifiedDigit.Success);
        Assert.Equal("Ctrl+1", modifiedDigit.AssignedKey);
        Assert.Equal(KeyActions.UseItem, bindings.MatchAction(new ConsoleKeyInfo('\u0001', ConsoleKey.D1, shift: false, alt: false, control: true), KeyContext.LocalScene));
        Assert.NotEqual(KeyActions.UseItem, bindings.MatchAction(Key('1', ConsoleKey.D1), KeyContext.LocalScene));

        var overrides = bindings.ToOverridesDictionary();
        Assert.Equal("F2", overrides[KeyActions.MoveUp]);
        Assert.Equal("Ctrl+K", overrides[KeyActions.Inventory]);
        var reloaded = new KeyBindingSet(overrides);
        Assert.Equal("Ctrl+K", reloaded.FormatKey(KeyActions.Inventory));

        var invalidOverrides = new KeyBindingSet(new Dictionary<string, string>
        {
            [KeyActions.MoveUp] = "Escape",
            [KeyActions.MoveDown] = "Q",
            [KeyActions.Help] = "Q",
            [KeyActions.Save] = "B",
            [KeyActions.UseItem] = "1",
            [KeyActions.Inventory] = "D2",
        });
        Assert.Equal("W", invalidOverrides.FormatKey(KeyActions.MoveUp));
        Assert.Equal("S", invalidOverrides.FormatKey(KeyActions.MoveDown));
        Assert.Equal("?", invalidOverrides.FormatKey(KeyActions.Help));
        Assert.Equal("V", invalidOverrides.FormatKey(KeyActions.Save));
        Assert.Equal("U", invalidOverrides.FormatKey(KeyActions.UseItem));
        Assert.Equal("I", invalidOverrides.FormatKey(KeyActions.Inventory));
        var persistedModifiedDigit = new KeyBindingSet(new Dictionary<string, string>
        {
            [KeyActions.Save] = "Ctrl+D1",
        });
        Assert.Equal("Ctrl+1", persistedModifiedDigit.FormatKey(KeyActions.Save));

        bindings.Reset(KeyActions.Help);
        Assert.Equal("?", bindings.FormatKey(KeyActions.Help));
        Assert.Equal("Q", bindings.FormatKey(KeyActions.Pause));
        bindings.ResetAll();
        Assert.Empty(bindings.ToOverridesDictionary());
        Assert.Equal("W", bindings.FormatKey(KeyActions.MoveUp));
        Assert.Equal("Space", bindings.FormatKey(KeyActions.Attack));
    }

    [Fact]
    public void HelpSurface_ReportsContextControlsUsingActiveBindings()
    {
        var bindings = new KeyBindingSet();
        bindings.Bind(KeyActions.MoveUp, Key(';', ConsoleKey.Oem1));
        bindings.Bind(KeyActions.Help, Key('\0', ConsoleKey.F2));

        var main = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.MainMenu, bindings));
        Assert.Contains("Help & Controls: F2 or F1", main);
        Assert.Contains("Pause / System Menu: Q or Esc", main);
        Assert.Contains("Play Solo", main);
        Assert.Contains("Settings", main);

        var local = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.LocalScene, bindings));
        Assert.Contains(";/A/S/D", local);
        Assert.Contains("Door: E", local);
        Assert.Contains("Cast: Z", local);
        Assert.Contains("Class Feature: F5", local);
        Assert.Contains("Pickpocket: F6", local);
        Assert.Contains("Hotbar: digits 0-9", local);
        Assert.Contains("Menu navigation (fixed)", local);
        Assert.Contains("modifier+digit bindings such as Ctrl+1 remain allowed", local);

        var combat = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.Combat, bindings));
        Assert.Contains("Attack: Space or Enter", combat);
        Assert.Contains("End Turn: E", combat);
        Assert.Contains("Class Feature: F5", combat);
        Assert.Contains("Hotbar: digits 0-9", combat);

        var overland = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.Overland, bindings));
        Assert.Contains("Continue Travel: T or Enter", overland);
        Assert.Contains("Travel Pace: G", overland);
        Assert.Contains("Rest: R", overland);

        var observer = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.Observer, bindings));
        Assert.Contains("F (fixed)", observer);
    }

    [Fact]
    public void KeyBindingSet_DefaultsExposeClassFeatureAndPickpocketWithoutConflicts()
    {
        var bindings = new KeyBindingSet();
        Assert.Equal("F5", bindings.FormatKey(KeyActions.ClassFeature));
        Assert.Equal("F6", bindings.FormatKey(KeyActions.Pickpocket));
        Assert.Equal(KeyActions.ClassFeature, bindings.MatchAction(Key('\0', ConsoleKey.F5), KeyContext.LocalScene));
        Assert.Equal(KeyActions.ClassFeature, bindings.MatchAction(Key('\0', ConsoleKey.F5), KeyContext.Combat));
        Assert.Equal(KeyActions.Pickpocket, bindings.MatchAction(Key('\0', ConsoleKey.F6), KeyContext.LocalScene));
        Assert.Null(bindings.MatchAction(Key('\0', ConsoleKey.F6), KeyContext.Combat));
    }

    [Fact]
    public void DisplayPolicy_AndTheme_HandleSmallTerminalsAndAccessibility()
    {
        Assert.True(TuiDisplayPolicy.IsTooSmall(59, 20));
        Assert.True(TuiDisplayPolicy.IsTooSmall(60, 19));
        Assert.False(TuiDisplayPolicy.IsTooSmall(60, 20));
        var notice = TuiDisplayPolicy.BuildTooSmallNotice(40, 12);
        Assert.Contains("40x12", notice);
        Assert.Contains("60x20", notice);

        var narrow = TuiDisplayPolicy.ComputeDashboard(80, 24, compact: false);
        Assert.True(narrow.IsNarrow);
        Assert.False(narrow.ShowSidePanels);
        Assert.Equal(6, narrow.LogVisibleLines);
        var narrowCompact = TuiDisplayPolicy.ComputeDashboard(80, 24, compact: true);
        Assert.Equal(4, narrowCompact.LogVisibleLines);
        var wide = TuiDisplayPolicy.ComputeDashboard(120, 30, compact: false);
        Assert.False(wide.IsNarrow);
        Assert.True(wide.ShowSidePanels);
        Assert.Equal(32, wide.PartyWidth);
        Assert.Equal(34, wide.ActionsWidth);
        Assert.Equal(8, wide.LogVisibleLines);
        var wideCompact = TuiDisplayPolicy.ComputeDashboard(120, 30, compact: true);
        Assert.Equal(28, wideCompact.PartyWidth);
        Assert.Equal(30, wideCompact.ActionsWidth);
        Assert.Equal(5, wideCompact.LogVisibleLines);
        Assert.Equal(5, TuiDisplayPolicy.GetLogVisibleLines(compact: true));
        Assert.Equal(8, TuiDisplayPolicy.GetLogVisibleLines(compact: false));

        Assert.Equal(
            "[white]quiet[/] [bold yellow]ok[/]",
            TuiTheme.ApplyHighContrast("[grey]quiet[/] [bold yellow]ok[/]", highContrast: true));
        Assert.Equal(
            "[grey]quiet[/] [bold yellow]ok[/]",
            TuiTheme.ApplyHighContrast("[grey]quiet[/] [bold yellow]ok[/]", highContrast: false));

        var normalOptions = new TuiDisplayOptions(false, false, false);
        var colorblindOptions = new TuiDisplayOptions(false, true, false);
        Assert.Equal("red", TuiTheme.HealthColor(0, 10, normalOptions));
        Assert.Equal("bold magenta", TuiTheme.HealthColor(0, 10, colorblindOptions));
        Assert.Equal("green", TuiTheme.HealthColor(8, 10, normalOptions));
        Assert.Equal("bold yellow", TuiTheme.HealthColor(4, 10, colorblindOptions));
        Assert.Equal("bold cyan", TuiTheme.HealthColor(9, 10, colorblindOptions));
        Assert.Equal(string.Empty, TuiTheme.HealthStateSuffix(4, 10, isDead: false, colorBlindSafe: false));
        Assert.Equal(" [HURT]", TuiTheme.HealthStateSuffix(4, 10, isDead: false, colorBlindSafe: true));
        Assert.Equal(" [OK]", TuiTheme.HealthStateSuffix(9, 10, isDead: false, colorBlindSafe: true));
        Assert.Equal(" [DOWN]", TuiTheme.HealthStateSuffix(0, 10, isDead: false, colorBlindSafe: true));
        Assert.Equal(" [DEAD]", TuiTheme.HealthStateSuffix(0, 10, isDead: true, colorBlindSafe: true));
    }

    [Fact]
    public void OnboardingAndLobbyRuleHelpers_ExposeExpectedContentAndRules()
    {
        var bindings = new KeyBindingSet();
        var welcome = string.Join('\n', TuiOnboardingText.BuildWelcomeLines());
        Assert.Contains("Continue", welcome);
        Assert.Contains("Play Solo", welcome);
        Assert.Contains("Settings", welcome);
        Assert.Contains("? or F1", welcome);
        Assert.Contains("Q or Esc", welcome);
        var creation = string.Join('\n', TuiOnboardingText.BuildCreationHintLines());
        Assert.Contains("Esc goes back", creation);
        Assert.Contains("confirm", creation);
        var gameplay = string.Join('\n', TuiOnboardingText.BuildGameplayHintLines(bindings));
        Assert.Contains("? or F1", gameplay);
        Assert.Contains("Q or Esc", gameplay);

        var rules = LobbyRuleOptions.Default;
        Assert.Equal("Multiclassing: Off | Milestone Leveling: Off | Encumbrance Variant: Off | Weightless Coins: Off", rules.Describe());
        rules = rules.ToggleMenuIndex(0).ToggleMenuIndex(2).ToggleMenuIndex(3);
        Assert.True(rules.MulticlassingEnabled);
        Assert.False(rules.MilestoneLeveling);
        Assert.True(rules.EncumbranceVariant);
        Assert.True(rules.WeightlessCoins);
        Assert.Equal("Milestone Leveling: Off", rules.BuildMenuLabels()[1]);
        Assert.Equal("Done", rules.BuildMenuLabels()[4]);
        Assert.Equal(rules, rules.ToggleMenuIndex(4));

        var message = new LobbySettingsMessage();
        rules.ApplyTo(message);
        Assert.True(message.MulticlassingEnabled);
        Assert.False(message.MilestoneLeveling);
        Assert.True(message.EncumbranceVariant);
        Assert.True(message.WeightlessCoins);
        Assert.Equal(rules, LobbyRuleOptions.FromSettings(message));

        var solo = TuiApplication.CreateSoloLobbySettings(
            "Todd",
            new WorldCreationSettingsMessage { CampaignId = CoreProtectedContent.DefaultProceduralCampaignId },
            rules);
        Assert.True(solo.MulticlassingEnabled);
        Assert.False(solo.MilestoneLeveling);
        Assert.True(solo.EncumbranceVariant);
        Assert.True(solo.WeightlessCoins);
        var defaultSolo = TuiApplication.CreateSoloLobbySettings("Todd", "watchtower-frontier");
        Assert.False(defaultSolo.MulticlassingEnabled);
        Assert.False(defaultSolo.MilestoneLeveling);
        Assert.False(defaultSolo.EncumbranceVariant);
        Assert.False(defaultSolo.WeightlessCoins);
    }

    [Fact]
    public async Task LobbyRules_CanBeSetInSoloSetupAndUpdatedByHostOverTcp()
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
            Username = "rulehost",
            Password = "secret",
        }));
        var creation = new WorldCreationSettingsMessage
        {
            CampaignId = CoreProtectedContent.DefaultProceduralCampaignId,
            WorldName = "Rule Variant World",
        };
        var soloRules = new LobbyRuleOptions(true, false, true, false);
        var created = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = TuiApplication.CreateSoloLobbySettings(profile.DisplayName, creation, soloRules),
        }));
        Assert.True(created.Lobby.Settings.MulticlassingEnabled);
        Assert.False(created.Lobby.Settings.MilestoneLeveling);
        Assert.True(created.Lobby.Settings.EncumbranceVariant);
        Assert.False(created.Lobby.Settings.WeightlessCoins);

        var updatedRules = new LobbyRuleOptions(false, true, false, true);
        var applyDraft = new WorldSetupDraft
        {
            CampaignId = created.Lobby.Settings.WorldCreation?.CampaignId ?? CoreProtectedContent.DefaultProceduralCampaignId,
            WorldName = "Rule Variant World Updated",
        };
        var updatedSettings = LobbySettingsBuilder.ApplyWorldSetup(created.Lobby.Settings, applyDraft);
        updatedRules.ApplyTo(updatedSettings);
        var updated = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(
            LobbySettingsBuilder.CreateUpdateRequest(profile.PlayerId, created.Lobby.LobbyId, updatedSettings)));
        Assert.False(updated.Lobby.Settings.MulticlassingEnabled);
        Assert.True(updated.Lobby.Settings.MilestoneLeveling);
        Assert.False(updated.Lobby.Settings.EncumbranceVariant);
        Assert.True(updated.Lobby.Settings.WeightlessCoins);
        Assert.Equal("Rule Variant World Updated", updated.Lobby.Settings.WorldCreation.WorldName);

        var refreshed = Assert.IsType<LobbyStateUpdatedEvent>(await client.SendAsync(new GetLobbyStateRequest
        {
            PlayerId = profile.PlayerId,
            LobbyId = created.Lobby.LobbyId,
        }));
        Assert.Equal(updatedRules, LobbyRuleOptions.FromSettings(refreshed.Lobby.Settings));
        await server.StopAsync();
    }

    private static ConsoleKeyInfo Key(char keyChar, ConsoleKey key, bool shift = false)
        => new(keyChar, key, shift, alt: false, control: false);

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

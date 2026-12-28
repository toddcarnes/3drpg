// <copyright file="Program.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Engine.Protocol;
using Spectre.Console;

/// <summary>
/// Entry point for the interactive Spectre.Console terminal client.
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var host = "127.0.0.1";
        var port = 7777;
        var prototype = false;
        var once = false;
        var autoStartServer = true;
        string? variant = null;
        string? mode = null;
        string? contentPath = null;
        string? savesPath = null;
        string? profilesPath = null;
        string? serverPath = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "-h" or "--help")
            {
                PrintUsage();
                return 0;
            }
            else if (args[i] == "--host" && i + 1 < args.Length)
            {
                host = args[++i];
            }
            else if (args[i] == "--port" && i + 1 < args.Length && int.TryParse(args[i + 1], out var parsedPort))
            {
                port = parsedPort;
                i++;
            }
            else if (args[i] == "--prototype")
            {
                prototype = true;
            }
            else if (args[i] == "--no-auto-server")
            {
                autoStartServer = false;
            }
            else if (args[i] == "--server-path" && i + 1 < args.Length)
            {
                serverPath = args[++i];
            }
            else if (args[i] == "--content" && i + 1 < args.Length)
            {
                contentPath = args[++i];
            }
            else if (args[i] == "--saves" && i + 1 < args.Length)
            {
                savesPath = args[++i];
            }
            else if (args[i] == "--profiles" && i + 1 < args.Length)
            {
                profilesPath = args[++i];
            }
            else if (args[i] == "--once")
            {
                once = true;
            }
            else if (args[i] == "--variant" && i + 1 < args.Length)
            {
                variant = args[++i];
            }
            else if (args[i] == "--mode" && i + 1 < args.Length)
            {
                mode = args[++i];
            }
        }

        try
        {
            if (prototype)
            {
                new PrototypeApp(variant, mode, once).Run();
                return 0;
            }

            var app = new TuiApplication(host, port, contentPath, savesPath, profilesPath, autoStartServer, serverPath: serverPath);
            await app.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Fatal: {Markup.Escape(ex.Message)}[/]");
            return 1;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("RPG Engine Terminal UI Client (UI.TUI)");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  UI.TUI [options]");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  -h, --help             Show this help message and exit.");
        Console.WriteLine("  --host <host>          Server hostname or IP address (default: 127.0.0.1).");
        Console.WriteLine("  --port <port>          Server TCP port (default: 7777).");
        Console.WriteLine("  --no-auto-server       Do not auto-start a local Engine.Server when none is listening.");
        Console.WriteLine("  --server-path <path>   Engine.Server executable, .dll, or containing directory for local auto-start");
        Console.WriteLine("                         (default: THREEDRPG_SERVER_PATH, then co-located next to UI.TUI).");
        Console.WriteLine("  --content <path>       Built-in Content/ directory forwarded to auto-started local server (default: server auto-detect).");
        Console.WriteLine("  --saves <path>         Saves directory forwarded to auto-started local server.");
        Console.WriteLine("  --profiles <path>      profiles.db path forwarded to auto-started local server.");
        Console.WriteLine("  --prototype            Run the offline UI layout prototype harness.");
        Console.WriteLine("  --variant <name>       Prototype layout variant (used with --prototype).");
        Console.WriteLine("  --mode <name>          Prototype preview mode (used with --prototype).");
        Console.WriteLine("  --once                 Render one prototype frame and exit (used with --prototype).");
    }
}

/// <summary>Interactive TUI application state machine.</summary>
internal sealed class TuiApplication
{
    private const int LobbyChatVisibleLines = 5;
    private static readonly string[] PartyColors =
    {
        "bold yellow",
        "bold cyan",
        "bold green",
        "bold magenta",
        "bold blue",
        "bold white",
    };

    private readonly Dictionary<MapRenderMode, PixelTileRenderer> tileRenderers;
    private readonly IReadOnlyList<MapRenderMode> availableMapRenderModes;
    private readonly GameServerClient client;
    private readonly LocalGameServerHost? localServer;
    private readonly string? contentPath;
    private readonly string? savesPath;
    private readonly string? profilesPath;
    private readonly OverlandPlayController overlandController = new();
    private readonly LocalSceneVisibilityMemory localVisibilityMemory = new();
    private readonly SaveStatusTracker saveStatus = new();
    private readonly List<GameChatMessageEvent> chatLog = new();
    private readonly HashSet<Guid> seenChatMessageIds = new();
    private readonly ClientSettingsStore settingsStore;
    private ClientSettings settings;
    private KeyBindingSet keyBindings;
    private InventoryViewState inventoryViewState = InventoryViewState.Default;
    private MapRenderMode mapRenderMode = MapRenderMode.ClassicAscii;
    private OverlandMapSnapshotMessage? overlandMap;
    private RunDiagnosticsResponse? runDiagnostics;
    private string? runDiagnosticsStamp;
    private bool showInspectorOverlay;
    private int lastConsoleWidth;
    private int lastConsoleHeight;
    private string? lastObservedSceneKey;
    private string? transitionNotice;
    private string host;
    private int port;
    private Guid? playerId;
    private string? displayName;
    private string? friendTag;
    private string? loginUsername;
    private string? loginPassword;
    private LobbyStateMessage? currentLobby;
    private Guid? activeGameId;
    private string? activeSaveId;
    private string? creationClassId;
    private IReadOnlyList<string> backgroundAbilities = Array.Empty<string>();
    private PendingFriendRequestMessage[] pendingFriendRequests = Array.Empty<PendingFriendRequestMessage>();
    private int unreadChatCount;
    private string? chatLanguageId;
    private int? lastLatencyMs;
    private bool latencyLost;
    private DateTime nextPingUtc = DateTime.MinValue;
    private string? pendingNotice;

    public TuiApplication(
        string host,
        int port,
        string? contentPath = null,
        string? savesPath = null,
        string? profilesPath = null,
        bool autoStartServer = true,
        int idleShutdownSeconds = 60,
        string? settingsPath = null,
        TimeSpan? requestTimeout = null,
        string? serverPath = null)
    {
        this.client = new GameServerClient(requestTimeout);
        this.host = host;
        this.port = port;
        this.contentPath = contentPath;
        this.savesPath = savesPath;
        this.profilesPath = profilesPath;
        this.localServer = autoStartServer ? new LocalGameServerHost(idleShutdownSeconds, serverPath) : null;
        this.tileRenderers = PixelTileRenderer.TryLoadAll();
        this.availableMapRenderModes = TileRendererCatalog.GetAvailableModes(this.tileRenderers.Keys);
        this.settingsStore = new ClientSettingsStore(settingsPath);
        this.settings = this.settingsStore.Load();
        this.keyBindings = new KeyBindingSet(this.settings.KeyBindings);
        // Retired 8x8 DawnLike zoom migrates to readable 16x16 (#116); unavailable tilesets fall back to ASCII.
        this.mapRenderMode = TileRendererCatalog.NormalizeMode(this.settings.MapRenderMode, this.availableMapRenderModes);
        this.settings.MapRenderMode = this.mapRenderMode;
        TuiTheme.HighContrastActive = this.settings.HighContrast;
    }

    internal GameServerClient Client => this.client;

    internal bool IsHostingLocalServer => this.localServer?.IsRunning == true;

    internal ClientSettings Settings => this.settings;

    internal KeyBindingSet KeyBindings => this.keyBindings;

    private int GameLogVisibleLines => TuiDisplayPolicy.GetLogVisibleLines(this.settings.CompactLayout);

    public async Task RunAsync()
    {
        try
        {
            while (true)
            {
                Exception? failure = null;
                try
                {
                    await this.MainMenuLoopAsync();
                    return;
                }
                catch (Exception ex) when (TuiRecovery.IsConnectionException(ex))
                {
                    failure = ex;
                }
                catch (Exception ex)
                {
                    await this.ShowUnexpectedErrorAndReturnToMenuAsync(ex);
                    continue;
                }

                while (failure is not null)
                {
                    var shouldResume = await this.HandleRecoveryAsync(failure);
                    if (!shouldResume)
                    {
                        this.ResetConnectionToMainMenu();
                        break;
                    }

                    try
                    {
                        await this.ResumeAfterRecoveryAsync();
                        failure = null;
                    }
                    catch (Exception ex) when (TuiRecovery.IsConnectionException(ex))
                    {
                        failure = ex;
                    }
                    catch (Exception ex)
                    {
                        await this.ShowUnexpectedErrorAndReturnToMenuAsync(ex);
                        failure = null;
                    }
                }
            }
        }
        finally
        {
            await this.ShutdownAsync();
        }
    }

    private async Task<bool> HandleRecoveryAsync(Exception initialException)
    {
        var failure = initialException;
        var hasCredentials = !string.IsNullOrWhiteSpace(this.loginUsername) && !string.IsNullOrWhiteSpace(this.loginPassword);
        if (TuiRecovery.ShouldAutoReconnect(this.activeGameId is not null, this.currentLobby is not null, hasCredentials))
        {
            for (var attempt = 1; attempt <= TuiRecovery.AutoReconnectAttempts; attempt++)
            {
                ClearScreen();
                AnsiConsole.Write(new Panel(
                    $"{Markup.Escape(TuiRecovery.DescribeAutoReconnect(attempt))}\n\n" +
                    $"[grey]{Markup.Escape(failure.Message)}[/]")
                {
                    Header = new PanelHeader("RECONNECTING"),
                    Border = BoxBorder.Rounded,
                    BorderStyle = new Style(Color.Yellow),
                    Expand = true,
                });
                await Task.Delay(TuiRecovery.GetAutoReconnectDelay(attempt));
                var result = await TuiRecovery.ReconnectAndAuthenticateAsync(
                    this.client,
                    this.host,
                    this.port,
                    this.loginUsername,
                    this.loginPassword);
                if (result.Success && result.Authenticated)
                {
                    this.playerId = result.PlayerId;
                    this.displayName = result.DisplayName;
                    this.friendTag = result.FriendTag;
                    this.latencyLost = false;
                    this.pendingNotice = "[green]Reconnected.[/]";
                    return true;
                }

                if (!result.ConnectionFailed)
                {
                    this.pendingNotice = $"[red]{Markup.Escape(result.ErrorMessage ?? "Could not log in again.")}[/]";
                    break;
                }

                failure = new IOException(result.ErrorMessage ?? "Could not reconnect to the server.");
            }
        }

        while (true)
        {
            var inActiveGame = this.activeGameId is not null;
            ClearScreen();
            AnsiConsole.Write(new Panel(
                $"{Markup.Escape(TuiRecovery.DescribeConnectionFailure(failure, inActiveGame))}\n\n" +
                $"[grey]{Markup.Escape(failure.Message)}[/]")
            {
                Header = new PanelHeader("CONNECTION PROBLEM"),
                Border = BoxBorder.Rounded,
                BorderStyle = new Style(Color.Yellow),
                Expand = true,
            });
            this.RenderPendingNotice();
            var options = TuiRecovery.BuildRecoveryOptions(failure is TimeoutException, inActiveGame);
            var choice = Choose("Connection Recovery", options);
            if (choice == "Return to Main Menu")
            {
                this.pendingNotice = "[yellow]Returned to the main menu disconnected. Choose a menu action to reconnect and log in.[/]";
                return false;
            }

            if (choice == "Retry")
            {
                try
                {
                    if (await this.TryRetryCurrentContextAsync())
                    {
                        this.pendingNotice = "[green]Connection recovered.[/]";
                        return true;
                    }

                    this.pendingNotice = "[yellow]The current session could not be refreshed. Returned to the main menu.[/]";
                    return false;
                }
                catch (Exception ex) when (TuiRecovery.IsConnectionException(ex))
                {
                    failure = ex;
                    continue;
                }
            }

            if (choice == "Reconnect & Resume")
            {
                var result = await TuiRecovery.ReconnectAndAuthenticateAsync(
                    this.client,
                    this.host,
                    this.port,
                    this.loginUsername,
                    this.loginPassword);
                if (result.Success)
                {
                    if (result.Authenticated)
                    {
                        this.playerId = result.PlayerId;
                        this.displayName = result.DisplayName;
                        this.friendTag = result.FriendTag;
                    }

                    this.pendingNotice = "[green]Reconnected.[/]";
                    return true;
                }

                if (!result.ConnectionFailed)
                {
                    this.pendingNotice = $"[red]{Markup.Escape(result.ErrorMessage ?? "Could not log in again.")}[/]";
                    return false;
                }

                failure = new IOException(result.ErrorMessage ?? "Could not reconnect to the server.");
            }
        }
    }

    private async Task<bool> TryRetryCurrentContextAsync()
    {
        if (this.playerId is not null && this.activeGameId is { } gameId)
        {
            var response = await this.client.SendAsync(
                new GetGameSnapshotRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                    ProjectionMode = SceneProjectionMode.LayerSlice2D,
                },
                timeout: TimeSpan.FromSeconds(5));
            return response is GameSnapshotResponse;
        }

        return this.client.IsConnected;
    }

    private async Task ResumeAfterRecoveryAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        if (this.currentLobby is not null)
        {
            var lobbyResponse = await this.client.SendAsync(
                new GetLobbyStateRequest
                {
                    PlayerId = this.playerId.Value,
                    LobbyId = this.currentLobby.LobbyId,
                },
                timeout: TimeSpan.FromSeconds(10));
            if (lobbyResponse is LobbyStateUpdatedEvent updated)
            {
                this.currentLobby = updated.Lobby;
                if (updated.Lobby.ActiveGameId is not null)
                {
                    this.activeGameId = updated.Lobby.ActiveGameId;
                }
                else if (updated.Lobby.Status != 1)
                {
                    this.activeGameId = null;
                }

                await this.LobbyMenuAsync();
                return;
            }

            var detail = lobbyResponse is LobbyErrorEvent error ? error.Message : "the lobby is no longer available";
            this.pendingNotice = $"[yellow]Could not resume the lobby: {Markup.Escape(detail)} Returned to the main menu.[/]";
            this.currentLobby = null;
            this.activeGameId = null;
            return;
        }

        if (this.activeGameId is { } gameId)
        {
            await this.RunGameAsync(gameId);
        }
    }

    private void ResetSessionCommunicationState()
    {
        this.chatLog.Clear();
        this.seenChatMessageIds.Clear();
        this.unreadChatCount = 0;
        this.chatLanguageId = null;
        this.lastLatencyMs = null;
        this.latencyLost = false;
        this.nextPingUtc = DateTime.MinValue;
    }

    private bool ApplyChatMessage(GameChatMessageEvent message, bool countUnread)
    {
        if (!this.seenChatMessageIds.Add(message.MessageId))
        {
            return false;
        }

        this.chatLog.Add(message);
        if (this.chatLog.Count > 200)
        {
            this.chatLog.RemoveRange(0, this.chatLog.Count - 200);
        }

        if (countUnread &&
            message.Channel != GameChatChannel.System &&
            message.SenderId != (this.playerId ?? Guid.Empty))
        {
            this.unreadChatCount++;
        }

        return true;
    }

    private void AppendLocalChatNotice(string text)
    {
        var message = new GameChatMessageEvent
        {
            MessageId = Guid.NewGuid(),
            GameId = this.activeGameId ?? Guid.Empty,
            SenderId = Guid.Empty,
            SenderName = "System",
            SenderRole = 2,
            Channel = GameChatChannel.System,
            Text = text,
            TimestampUtcTicks = DateTime.UtcNow.Ticks,
            IsSystem = true,
        };
        this.ApplyChatMessage(message, countUnread: false);
    }

    private async Task LoadChatHistoryAsync(Guid gameId)
    {
        if (this.playerId is null)
        {
            return;
        }

        try
        {
            var response = await this.client.SendAsync(
                new GetGameChatRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                },
                timeout: TimeSpan.FromSeconds(5));
            if (response is GameChatHistoryResponse history)
            {
                foreach (var message in history.Messages ?? Array.Empty<GameChatMessageEvent>())
                {
                    this.ApplyChatMessage(message, countUnread: false);
                }
            }
        }
        catch (Exception ex) when (TuiRecovery.IsConnectionException(ex))
        {
            throw;
        }
        catch (Exception)
        {
        }
    }

    private static string PromptGameChatInput(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var builder = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Escape)
            {
                Console.WriteLine();
                return string.Empty;
            }

            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return builder.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (builder.Length > 0)
                {
                    builder.Length--;
                    Console.Write("\b \b");
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                builder.Append(key.KeyChar);
                Console.Write(key.KeyChar);
            }
        }
    }

    private async Task OpenGameChatAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        _ = onUpdated;
        if (this.playerId is null)
        {
            return;
        }

        this.unreadChatCount = 0;
        var names = (snapshot.SessionParticipants ?? Array.Empty<GameSessionParticipantMessage>())
            .Select(participant => participant.DisplayName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();
        var languageMode = string.IsNullOrWhiteSpace(this.chatLanguageId) ? string.Empty : $", language={this.chatLanguageId}";
        var raw = PromptGameChatInput($"Chat (Party{languageMode}; /help): ");
        var command = CommunicationExperience.ParseChatInput(raw, names);
        switch (command.Kind)
        {
            case ChatInputKind.Cancel:
                return;
            case ChatInputKind.Help:
                foreach (var line in CommunicationExperience.BuildChatHelpLines())
                {
                    this.AppendLocalChatNotice(line);
                }

                return;
            case ChatInputKind.Error:
                this.AppendLocalChatNotice(command.Error ?? "Invalid chat input.");
                return;
            case ChatInputKind.SetLanguage:
                {
                    var requested = command.Text.Trim();
                    if (requested.Equals("off", StringComparison.OrdinalIgnoreCase) ||
                        requested.Equals("clear", StringComparison.OrdinalIgnoreCase) ||
                        requested.Equals("none", StringComparison.OrdinalIgnoreCase))
                    {
                        this.chatLanguageId = null;
                        this.AppendLocalChatNotice("Chat language mode cleared.");
                    }
                    else
                    {
                        this.chatLanguageId = requested;
                        this.AppendLocalChatNotice($"Chat language mode set to '{requested}'. Use /language off to clear.");
                    }

                    return;
                }
            case ChatInputKind.SetAway:
            case ChatInputKind.SetBack:
                {
                    var response = await this.client.SendAsync(new SetPresenceRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        Away = command.Kind == ChatInputKind.SetAway,
                    });
                    if (response is GamePresenceUpdatedEvent updated)
                    {
                        this.AppendLocalChatNotice($"Presence set to {CommunicationExperience.FormatPresence(updated.PresenceStatus)}.");
                    }
                    else
                    {
                        var error = FormatGameError(response);
                        log.Add(error);
                        this.AppendLocalChatNotice(error);
                    }

                    return;
                }
            case ChatInputKind.SendParty:
            case ChatInputKind.SendWhisper:
                {
                    var response = await this.client.SendAsync(new GameChatRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        Channel = command.Kind == ChatInputKind.SendWhisper ? GameChatChannel.Whisper : GameChatChannel.Party,
                        RecipientName = command.RecipientName,
                        Text = command.Text,
                        LanguageId = this.chatLanguageId,
                    });
                    if (response is GameChatMessageEvent sent)
                    {
                        this.ApplyChatMessage(sent, countUnread: false);
                    }
                    else
                    {
                        var error = FormatGameError(response);
                        log.Add(error);
                        this.AppendLocalChatNotice(error);
                    }

                    return;
                }
        }
    }

    private void RecordLatencySample(long startTimestamp)
    {
        var elapsed = Stopwatch.GetTimestamp() - startTimestamp;
        var milliseconds = (int)Math.Round(elapsed * 1000.0 / Stopwatch.Frequency, MidpointRounding.AwayFromZero);
        this.lastLatencyMs = milliseconds;
        this.latencyLost = false;
    }

    private async Task PingIfDueAsync(Guid gameId)
    {
        if (this.playerId is null || DateTime.UtcNow < this.nextPingUtc)
        {
            return;
        }

        this.nextPingUtc = DateTime.UtcNow.AddSeconds(5);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await this.client.SendAsync(
                new PingRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                    ClientUtcTicks = DateTime.UtcNow.Ticks,
                },
                timeout: TimeSpan.FromSeconds(3));
            if (response is PingResponse)
            {
                this.RecordLatencySample(started);
            }
            else
            {
                this.latencyLost = true;
            }
        }
        catch (TimeoutException)
        {
            this.latencyLost = true;
            this.lastLatencyMs = null;
        }
    }

    private void ResetConnectionToMainMenu()
    {
        this.client.Disconnect();
        this.playerId = null;
        this.displayName = null;
        this.friendTag = null;
        this.loginUsername = null;
        this.loginPassword = null;
        this.currentLobby = null;
        this.activeGameId = null;
        this.activeSaveId = null;
        this.pendingFriendRequests = Array.Empty<PendingFriendRequestMessage>();
        this.saveStatus.Reset();
        this.overlandController.Reset();
        this.overlandMap = null;
        this.creationClassId = null;
    }

    private async Task ShowUnexpectedErrorAndReturnToMenuAsync(Exception ex)
    {
        ClearScreen();
        AnsiConsole.Write(new Panel($"[red]{Markup.Escape(ex.Message)}[/]")
        {
            Header = new PanelHeader("UNEXPECTED ERROR - RETURNING TO MAIN MENU"),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(Color.Red),
            Expand = true,
        });
        Pause();
        if (this.activeGameId is { } activeGameId && this.playerId is { } playerId && this.client.IsConnected)
        {
            try
            {
                _ = await this.client.SendAsync(new LeaveGameRequest
                {
                    PlayerId = playerId,
                    GameId = activeGameId,
                });
            }
            catch (Exception)
            {
                // Best-effort cleanup: the live session will idle-timeout even if the connection is gone.
            }
        }

        this.ResetConnectionToMainMenu();
        this.pendingNotice = $"[red]Something went wrong: {Markup.Escape(ex.Message)}. Returned to the main menu and released the live session.[/]";
    }

    internal async Task EnsureConnectedAsync(bool allowAutoStartLocalServer = true)
    {
        try
        {
            await this.client.ConnectAsync(this.host, this.port);
        }
        catch (SocketException) when (allowAutoStartLocalServer && this.localServer is not null && IsLoopbackHost(this.host))
        {
            AnsiConsole.MarkupLine($"[yellow]No server listening at {this.host}:{this.port}. Starting standalone local server...[/]");
            this.port = await this.localServer.StartAsync(this.port, this.contentPath, this.savesPath, this.profilesPath);
            await this.client.ConnectAsync("127.0.0.1", this.port);
        }
    }

    private async Task<bool> EnsureConnectedAndAuthenticatedAsync(
        bool allowAutoStartLocalServer,
        string? targetHost = null,
        int? targetPort = null)
    {
        var desiredHost = string.IsNullOrWhiteSpace(targetHost) ? this.host : targetHost.Trim();
        var desiredPort = targetPort ?? this.port;
        if (this.client.IsConnected &&
            (!string.Equals(this.host, desiredHost, StringComparison.OrdinalIgnoreCase) || this.port != desiredPort))
        {
            this.client.Disconnect();
            this.playerId = null;
            this.displayName = null;
            this.friendTag = null;
            this.currentLobby = null;
            this.activeGameId = null;
            this.activeSaveId = null;
        }

        this.host = desiredHost;
        this.port = desiredPort;

        if (!this.client.IsConnected)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[yellow]RPG Engine TUI[/]").LeftJustified());
            AnsiConsole.MarkupLine($"Connecting to [green]{Markup.Escape(this.host)}:{this.port}[/]...");
            try
            {
                await this.EnsureConnectedAsync(allowAutoStartLocalServer);
            }
            catch (Exception ex) when (ex is SocketException or IOException or TimeoutException or ProtocolHandshakeException)
            {
                this.pendingNotice = $"[red]Could not connect to {Markup.Escape(this.host)}:{this.port} ({Markup.Escape(ex.Message)}).[/]";
                return false;
            }
        }

        if (this.playerId is null)
        {
            return await this.LoginLoopAsync();
        }

        return true;
    }

    internal async Task ShutdownAsync()
    {
        await this.client.DisposeAsync();
        if (this.localServer is not null)
        {
            await this.localServer.DisposeAsync();
        }
    }

    private static bool IsLoopbackHost(string host)
        => string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "[::1]", StringComparison.OrdinalIgnoreCase);

    private async Task<bool> LoginLoopAsync()
    {
        while (true)
        {
            this.RenderPendingNotice();
            var choice = Choose("Profile", new[] { "Create Account", "Login", "Back" });
            if (choice == "Back")
            {
                return false;
            }

            if (choice == "Create Account")
            {
                var username = AskText("Username:");
                var password = AskText("Password:", secret: true);
                var confirm = AskText("Confirm password:", secret: true);
                if (password != confirm)
                {
                    AnsiConsole.MarkupLine("[red]Passwords do not match.[/]");
                    continue;
                }

                var response = await this.client.SendAsync(new CreateProfileRequest { Username = username, Password = password });
                if (response is CreateProfileResponse created)
                {
                    this.playerId = created.PlayerId;
                    this.displayName = created.DisplayName;
                    this.friendTag = created.FriendTag;
                    this.loginUsername = username;
                    this.loginPassword = password;
                    this.ShowProfile(created);
                    return true;
                }

                this.ShowError(response);
            }
            else
            {
                var username = AskText("Username:");
                var password = AskText("Password:", secret: true);
                var response = await this.client.SendAsync(new AuthenticateProfileRequest { Username = username, Password = password });
                if (response is ProfileAuthenticatedResponse authenticated)
                {
                    this.playerId = authenticated.PlayerId;
                    this.displayName = authenticated.DisplayName;
                    this.friendTag = authenticated.FriendTag;
                    this.loginUsername = username;
                    this.loginPassword = password;
                    this.pendingNotice = $"[green]Welcome back, {Markup.Escape(authenticated.DisplayName)} ({Markup.Escape(authenticated.FriendTag)})[/]";
                    return true;
                }

                this.ShowError(response);
            }
        }
    }

    private async Task MainMenuLoopAsync()
    {
        while (true)
        {
            await this.RefreshPendingFriendRequestsAsync();
            ClearScreen();
            this.RenderHeader();
            this.RenderPendingNotice();
            if (this.playerId is not null && !this.settings.WelcomeSeen)
            {
                this.ShowOnboardingPanel("WELCOME", TuiOnboardingText.BuildWelcomeLines());
                this.settings.WelcomeSeen = true;
                this.PersistSettings();
            }

            var isConnectedAndSignedIn = this.client.IsConnected && this.playerId is not null;
            string? localServerError = null;
            var localServerAvailable = this.localServer is not null && this.localServer.CanLocateLocalServer(out localServerError);
            if (!isConnectedAndSignedIn && !localServerAvailable)
            {
                AnsiConsole.MarkupLine("[yellow]No local Engine.Server found. Join a LAN/Tailscale co-op server, or choose 'Set Server Path' to point at Engine.Server.[/]");
                if (!string.IsNullOrWhiteSpace(this.localServer?.ServerPath) && !string.IsNullOrWhiteSpace(localServerError))
                {
                    AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(localServerError)}[/]");
                }
            }

            var mainMenu = TuiMainMenuPolicy.BuildMainMenu(
                isConnectedAndSignedIn,
                localServerAvailable,
                this.currentLobby is not null,
                canSetServerPath: this.localServer is not null);
            HashSet<int>? disabledIndices = null;
            if (!isConnectedAndSignedIn)
            {
                disabledIndices = new HashSet<int>();
                for (var i = 0; i < mainMenu.Count; i++)
                {
                    if (mainMenu[i] is "Character Vault" or "Friends" or "Edit Display Name")
                    {
                        disabledIndices.Add(i);
                    }
                }
            }

            var choice = Choose("Main Menu", mainMenu, disabledIndices: disabledIndices);
            switch (choice)
            {
                case "Continue":
                    if (await this.EnsureConnectedAndAuthenticatedAsync(allowAutoStartLocalServer: true))
                    {
                        await this.ContinueLatestSaveAsync();
                    }

                    break;
                case "Play Solo":
                    if (await this.EnsureConnectedAndAuthenticatedAsync(allowAutoStartLocalServer: true))
                    {
                        await this.PlaySoloAsync();
                    }

                    break;
                case "Load / Resume Game Save":
                    if (await this.EnsureConnectedAndAuthenticatedAsync(allowAutoStartLocalServer: true))
                    {
                        await this.LoadGameMenuAsync();
                    }

                    break;
                case "Join Co-op Game":
                    ClearScreen();
                    AnsiConsole.Write(new Rule("[yellow]Join Co-op Game[/]").LeftJustified());
                    var joinHost = AskText("Server host (localhost or LAN/Tailscale IP)", this.host);
                    var joinPort = AskInt("Server port", this.port, 1, 65535);
                    if (await this.EnsureConnectedAndAuthenticatedAsync(allowAutoStartLocalServer: false, joinHost, joinPort))
                    {
                        await this.JoinLobbyAsync();
                    }

                    break;
                case "Set Server Path":
                    if (this.localServer is not null)
                    {
                        ClearScreen();
                        AnsiConsole.Write(new Rule("[yellow]Set Local Server Path[/]").LeftJustified());
                        AnsiConsole.MarkupLine("[grey]Enter the path to Engine.Server(.exe), Engine.Server.dll, or the directory containing it. Set THREEDRPG_SERVER_PATH to configure this for every launch.[/]");
                        var enteredPath = AskText("Server path (blank cancels):", this.localServer.ServerPath ?? string.Empty).Trim();
                        if (enteredPath.Length > 0)
                        {
                            if (this.localServer.TrySetServerPath(enteredPath, out var serverPathError))
                            {
                                this.pendingNotice = "[green]Local Engine.Server found. Local play options are now available.[/]";
                            }
                            else
                            {
                                this.pendingNotice = $"[red]{Markup.Escape(serverPathError ?? "Could not use that server path.")}[/]";
                            }
                        }
                    }

                    break;
                case "Host Co-op Game":
                    if (await this.EnsureConnectedAndAuthenticatedAsync(allowAutoStartLocalServer: true))
                    {
                        await this.CreateLobbyAsync();
                    }

                    break;
                case "Return to Current Lobby":
                    await this.LobbyMenuAsync();
                    break;
                case "Character Vault":
                    await this.VaultMenuAsync();
                    break;
                case "Campaigns & Mods":
                    if (await this.EnsureConnectedAndAuthenticatedAsync(allowAutoStartLocalServer: true))
                    {
                        await this.CampaignsAndModsMenuAsync();
                    }

                    break;
                case "Friends":
                    await this.FriendsMenuAsync();
                    break;
                case "Edit Display Name":
                    await this.EditDisplayNameAsync();
                    break;
                case "Help & Controls":
                    this.ShowHelpOverlay(TuiHelpContext.MainMenu);
                    break;
                case "Settings":
                    await this.SettingsMenuAsync();
                    break;
                case "Quit":
                    return;
            }
        }
    }

    private async Task EditDisplayNameAsync()
    {
        if (this.playerId is null || !await this.EnsureConnectedAndAuthenticatedAsync(allowAutoStartLocalServer: true))
        {
            return;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule("[yellow]Edit Display Name[/]").LeftJustified());
        AnsiConsole.MarkupLine($"[grey]Current display name: {Markup.Escape(this.displayName ?? "Player")}. Login username and friend tag will not change.[/]");
        var raw = AskText("New display name (1-32 characters, blank cancels):", this.displayName ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            return;
        }

        var response = await this.client.SendAsync(new UpdateDisplayNameRequest
        {
            PlayerId = this.playerId.Value,
            DisplayName = raw,
        });
        if (response is UpdateDisplayNameResponse updated && updated.Success)
        {
            this.displayName = updated.DisplayName;
            this.pendingNotice = $"[green]{Markup.Escape(updated.Message)}[/]";
            return;
        }

        this.pendingNotice = $"[red]{Markup.Escape(response is UpdateDisplayNameResponse failed ? failed.Message : FormatGameError(response))}[/]";
    }

    private async Task<CharacterCreatedMessage?> RunCreationWizardAsync()
    {
        if (this.playerId is null)
        {
            return null;
        }

        if (!this.settings.SoloCreationHintSeen)
        {
            this.ShowOnboardingPanel("CHARACTER CREATION", TuiOnboardingText.BuildCreationHintLines());
            this.settings.SoloCreationHintSeen = true;
            this.PersistSettings();
        }

        ClearScreen();
        this.creationClassId = null;
        this.backgroundAbilities = Array.Empty<string>();
        var controller = new CreationFlowController(this.playerId.Value, new ClientCreationTransport(this.client));
        if (!await controller.StartAsync())
        {
            this.pendingNotice = $"[red]{Markup.Escape(controller.ErrorMessage ?? "Could not start character creation.")}[/]";
            this.RenderPendingNotice();
            Pause();
            return null;
        }

        while (true)
        {
            if (controller.CurrentStep is not { } step)
            {
                this.pendingNotice = "[red]Character creation ended unexpectedly.[/]";
                return null;
            }

            ClearScreen();
            this.RenderPendingNotice();
            this.RenderCreationStep(step);
            this.RenderCreationPreview(controller.Preview, fullReview: controller.IsReview);
            if (controller.IsReview)
            {
                var reviewAction = Choose("Review Character", new[] { "Confirm & Create", "Back to Edit", "Cancel Creation" });
                if (reviewAction == "Confirm & Create")
                {
                    if (await controller.FinalizeAsync() && controller.Created is { } created)
                    {
                        this.ShowCreated(created);
                        Pause();
                        return created;
                    }

                    this.pendingNotice = $"[red]{Markup.Escape(controller.ErrorMessage ?? "Character creation failed.")}[/]";
                    continue;
                }

                if (reviewAction == "Back to Edit")
                {
                    var editSteps = new List<(string Label, int Value)>
                    {
                        ("Class", 0),
                        ("Background", 1),
                        ("Species", 2),
                        ("Ability Scores", 3),
                        ("Equipment", 4),
                        ("Features & Languages", 5),
                        ("Details", 7),
                    };
                    if (CreationSpellSelection.HasSpellcasting(controller.Preview))
                    {
                        editSteps.Insert(editSteps.Count - 1, ("Spells", 6));
                    }
                    var picked = Choose("Edit Creation Step", editSteps.Select(entry => entry.Label).Append("Back").ToList());
                    var target = editSteps.FirstOrDefault(entry => entry.Label == picked);
                    if (!string.IsNullOrEmpty(target.Label))
                    {
                        if (!await controller.NavigateToStepAsync(target.Value))
                        {
                            this.pendingNotice = $"[red]{Markup.Escape(controller.ErrorMessage ?? "Could not return to that step.")}[/]";
                        }
                    }

                    continue;
                }

                if (reviewAction == "Cancel Creation" && Confirm("Cancel character creation?"))
                {
                    await controller.CancelAsync();
                    this.pendingNotice = "[grey]Character creation cancelled.[/]";
                    return null;
                }

                continue;
            }

            var request = await this.BuildCreationChoiceRequestAsync(step, controller);
            if (request is null)
            {
                if (Confirm("Cancel character creation?"))
                {
                    await controller.CancelAsync();
                    this.pendingNotice = "[grey]Character creation cancelled.[/]";
                    return null;
                }

                continue;
            }

            if (!await controller.SubmitAsync(request))
            {
                this.pendingNotice = $"[red]{Markup.Escape(controller.ErrorMessage ?? "Creation choice was rejected.")}[/]";
                continue;
            }

            if (controller.Created is { } completed)
            {
                this.ShowCreated(completed);
                Pause();
                return completed;
            }
        }
    }

    private async Task<CreationChoiceRequest?> BuildCreationChoiceRequestAsync(CreationStepResponse step, CreationFlowController controller)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var backRequest = new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
        switch (step.StepName)
        {
            case "Class":
                if (step.Options.Length == 0)
                {
                    return null;
                }

                if (step.Options.Any(o => o.Metadata?.ContainsKey("hitDie") == true))
                {
                    var cls = this.PromptOption(step.Options, null, allowEscape: true);
                    if (cls is null)
                    {
                        return null;
                    }

                    this.creationClassId = cls.Id;
                    return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 1, Id = cls.Id };
                }
                else
                {
                    var skills = this.PromptMultiOptions(
                        step.Options,
                        null,
                        step.Prompt ?? "Choose class skills.",
                        step.MinSelections,
                        step.MinSelections,
                        step.MaxSelections,
                        allowEscape: true);
                    if (skills is null)
                    {
                        return null;
                    }

                    return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 2, Ids = skills.ToArray() };
                }

            case "Species":
                var species = this.PromptOption(step.Options, null, allowEscape: true);
                if (species is null)
                {
                    return backRequest;
                }

                string? lineage = null;
                if (species.Metadata is not null &&
                    species.Metadata.TryGetValue("hasLineages", out var has) && has == "true" &&
                    species.Metadata.TryGetValue("lineages", out var lineageList))
                {
                    var lineageIds = lineageList.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    var lineageLabels = lineageIds;
                    if (species.Metadata.TryGetValue("lineageLabels", out var encodedLineages))
                    {
                        var pairs = encodedLineages
                            .Split('|', StringSplitOptions.RemoveEmptyEntries)
                            .Select(entry => entry.Split('=', 2))
                            .Where(parts => parts.Length == 2)
                            .ToArray();
                        if (pairs.Length == lineageIds.Length)
                        {
                            lineageIds = pairs.Select(parts => parts[0]).ToArray();
                            lineageLabels = pairs.Select(parts => parts[1]).ToArray();
                        }
                    }

                    ClearScreen();
                    AnsiConsole.Write(new Rule($"[yellow]Step 3/9: Species — {Markup.Escape(species.Label)} Lineage[/]").LeftJustified());
                    AnsiConsole.MarkupLine($"[bold]Choose a {Markup.Escape(species.Label)} lineage.[/]");
                    var lineageIndex = ChooseIndex(string.Empty, lineageLabels, null, allowEscape: true);
                    if (lineageIndex < 0)
                    {
                        return backRequest;
                    }

                    lineage = lineageIds[lineageIndex];
                }

                return new CreationChoiceRequest
                {
                    PlayerId = this.playerId.Value,
                    Kind = 3,
                    Id = species.Id,
                    SecondaryId = lineage,
                };

            case "Background":
                var background = this.PromptOption(step.Options, null, allowEscape: true);
                if (background is null)
                {
                    return backRequest;
                }

                if (background.Metadata is not null && background.Metadata.TryGetValue("abilityScores", out var abilities))
                {
                    this.backgroundAbilities = abilities.Split(',', StringSplitOptions.RemoveEmptyEntries);
                }

                return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 4, Id = background.Id };

            case "FeaturesAndLanguages":
                var choiceKey = step.Metadata?.GetValueOrDefault("choiceKey");
                if (step.MinSelections == 1 && step.MaxSelections == 1)
                {
                    var selected = this.PromptOption(step.Options, null, allowEscape: true);
                    if (selected is null)
                    {
                        return backRequest;
                    }

                    return new CreationChoiceRequest
                    {
                        PlayerId = this.playerId.Value,
                        Kind = 10,
                        Id = choiceKey,
                        Ids = new[] { selected.Id },
                    };
                }
                else
                {
                    var selected = this.PromptMultiOptions(
                        step.Options,
                        null,
                        step.Prompt ?? $"Choose {step.MinSelections} option(s).",
                        step.MinSelections,
                        step.MinSelections,
                        step.MaxSelections,
                        allowEscape: true);
                    if (selected is null)
                    {
                        return backRequest;
                    }

                    return new CreationChoiceRequest
                    {
                        PlayerId = this.playerId.Value,
                        Kind = 10,
                        Id = choiceKey,
                        Ids = selected.ToArray(),
                    };
                }

            case "AbilityScores":
                return await this.BuildAbilityScoreRequestAsync(step, controller);

            case "Equipment":
                var classOption = this.PromptOption(step.Options.Where(o => o.Metadata?.GetValueOrDefault("source") == "class").ToArray(), "Class Equipment", allowEscape: true);
                if (classOption is null)
                {
                    return backRequest;
                }

                ClearScreen();
                this.RenderCreationStep(step);
                var backgroundOption = this.PromptOption(step.Options.Where(o => o.Metadata?.GetValueOrDefault("source") == "background").ToArray(), "Background Equipment", allowEscape: true);
                if (backgroundOption is null)
                {
                    return backRequest;
                }

                return new CreationChoiceRequest
                {
                    PlayerId = this.playerId.Value,
                    Kind = 6,
                    ClassEquipmentOptionId = classOption.Metadata?["optionId"] ?? classOption.Id,
                    BackgroundEquipmentOptionId = backgroundOption.Metadata?["optionId"] ?? backgroundOption.Id,
                };

            case "Spells":
                var cantrips = step.Options.Where(o => o.Metadata?.GetValueOrDefault("level") == "0").ToArray();
                var levelOne = step.Options.Where(o => o.Metadata?.GetValueOrDefault("level") == "1").ToArray();
                var cantripLimit = GetStepMetadataInt(step, "cantripChoices", Math.Min(3, cantrips.Length));
                var preparedLimit = GetStepMetadataInt(step, "preparedChoices", Math.Min(4, levelOne.Length));
                var spellbookMinimum = GetStepMetadataInt(step, "spellbookChoices", 0);
                var chosenCantrips = cantripLimit > 0
                    ? this.PromptMultiOptions(cantrips, $"Cantrips (up to {cantripLimit})", $"Choose up to {cantripLimit} cantrips.", Math.Min(cantripLimit, cantrips.Length), 0, cantripLimit, allowEscape: true)
                    : Array.Empty<string>();
                if (chosenCantrips is null)
                {
                    return backRequest;
                }

                IReadOnlyList<string>? spellbook = null;
                if (spellbookMinimum > 0)
                {
                    ClearScreen();
                    this.RenderCreationStep(step);
                    spellbook = this.PromptMultiOptions(
                        levelOne,
                        $"Spellbook (at least {spellbookMinimum} level-1 spells)",
                        $"Choose at least {spellbookMinimum} level-1 spells for your spellbook. You can only prepare spells that are in your spellbook.",
                        Math.Min(spellbookMinimum, levelOne.Length),
                        spellbookMinimum,
                        levelOne.Length,
                        allowEscape: true);
                    if (spellbook is null)
                    {
                        return backRequest;
                    }
                }

                var preparedOptions = CreationSpellSelection.GetPreparedOptions(levelOne, spellbook);
                if (preparedLimit > 0)
                {
                    ClearScreen();
                    this.RenderCreationStep(step);
                }

                var chosenPrepared = preparedLimit > 0
                    ? this.PromptMultiOptions(
                        preparedOptions,
                        $"Level-1 Prepared Spells (up to {preparedLimit})",
                        spellbook is null
                            ? $"Choose up to {preparedLimit} level-1 spells."
                            : $"Choose up to {preparedLimit} level-1 spells from your spellbook.",
                        Math.Min(preparedLimit, preparedOptions.Count),
                        0,
                        preparedLimit,
                        allowEscape: true)
                    : Array.Empty<string>();
                if (chosenPrepared is null)
                {
                    return backRequest;
                }

                return new CreationChoiceRequest
                {
                    PlayerId = this.playerId.Value,
                    Kind = 7,
                    Cantrips = chosenCantrips.ToArray(),
                    PreparedSpells = chosenPrepared.ToArray(),
                    Spellbook = spellbook?.ToArray(),
                };

            case "Details":
                return await this.BuildDetailsRequestAsync(step, controller);

            default:
                return null;
        }
    }

    private async Task<CreationChoiceRequest?> BuildDetailsRequestAsync(CreationStepResponse step, CreationFlowController controller)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var backRequest = new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
        var alignment = this.PromptOption(step.Options, "Alignment", allowEscape: true);
        if (alignment is null)
        {
            return backRequest;
        }

        var suggestions = await controller.SuggestNamesAsync();
        var names = suggestions.Success ? suggestions.Names : Array.Empty<string>();
        while (true)
        {
            ClearScreen();
            this.RenderCreationStep(step);
            this.RenderCreationPreview(controller.Preview, fullReview: false);
            if (names.Length > 0)
            {
                AnsiConsole.MarkupLine($"[cyan]Suggested names:[/] {Markup.Escape(string.Join(", ", names))}");
            }
            else if (!suggestions.Success)
            {
                AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(suggestions.Message ?? "No name suggestions available.")}[/]");
            }

            var nameOptions = new List<string>();
            nameOptions.AddRange(names.Select(name => $"Use {name}"));
            nameOptions.Add("Type Custom Name");
            nameOptions.Add("Suggest Another");
            nameOptions.Add("Back");
            var pick = Choose("Character Name", nameOptions);
            if (pick == "Back")
            {
                return backRequest;
            }

            if (pick == "Suggest Another")
            {
                suggestions = await controller.SuggestNamesAsync();
                names = suggestions.Success ? suggestions.Names : Array.Empty<string>();
                continue;
            }

            string characterName;
            if (pick == "Type Custom Name")
            {
                characterName = AskText("Character name (blank to go back):", names.FirstOrDefault() ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(characterName))
                {
                    return backRequest;
                }
            }
            else if (pick.StartsWith("Use ", StringComparison.Ordinal))
            {
                characterName = pick[4..].Trim();
            }
            else
            {
                continue;
            }

            return new CreationChoiceRequest
            {
                PlayerId = this.playerId.Value,
                Kind = 0,
                CharacterName = characterName,
                Id = characterName,
                SecondaryId = alignment.Id,
            };
        }
    }

    private async Task<CreationChoiceRequest?> BuildAbilityScoreRequestAsync(CreationStepResponse step, CreationFlowController controller)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var abilityOrder = GetAbilityOrder(step);
        var methodName = Choose("Ability score method (Esc to go back)", new[] { "Standard Array", "Point Buy", "Rolled 4d6", "Back to Previous Step", "Cancel Creation" }, allowEscape: true);
        if (string.IsNullOrEmpty(methodName) || methodName == "Back to Previous Step")
        {
            return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
        }

        if (methodName == "Cancel Creation")
        {
            return null;
        }

        var method = methodName == "Standard Array" ? 0 : methodName == "Point Buy" ? 1 : 2;
        var allowed = step.Metadata?.GetValueOrDefault("backgroundAbilities") is { Length: > 0 } encodedAllowed
            ? encodedAllowed.Split(',', StringSplitOptions.RemoveEmptyEntries)
            : this.backgroundAbilities.Count >= 2 ? this.backgroundAbilities : new[] { "Strength", "Dexterity", "Constitution" };
        var existingBase = ParseAbilityMetadata(step, "baseScores");
        var existingIncreases = ParseAbilityMetadata(step, "backgroundIncreases");
        var existingMethod = step.Metadata?.GetValueOrDefault("abilityScoreMethod") ?? string.Empty;
        var increases = PromptBackgroundIncreases(allowed, existingIncreases);
        if (increases is null)
        {
            return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
        }

        Dictionary<string, int>? baseScores;
        if (method == 2)
        {
            Dictionary<string, int> rolledScores;
            var useExistingRolled = string.Equals(existingMethod, "Rolled4d6", StringComparison.OrdinalIgnoreCase) &&
                TryValidateAbilityScores(2, existingBase);
            if (useExistingRolled)
            {
                rolledScores = new Dictionary<string, int>(existingBase, StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                var roll = await controller.RollScoresAsync();
                if (!roll.Success)
                {
                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(roll.Message ?? "Could not roll ability scores.")}[/]");
                    Pause();
                    return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
                }

                rolledScores = new Dictionary<string, int>(roll.Scores, StringComparer.OrdinalIgnoreCase);
            }

            while (true)
            {
                ClearScreen();
                this.RenderCreationStep(step);
                AnsiConsole.MarkupLine($"[yellow]Rolled 4d6:[/] {Markup.Escape(FormatAbilityScores(AbilityOrder, rolledScores))}");
                var candidate = new CreationChoiceRequest
                {
                    PlayerId = this.playerId.Value,
                    Kind = 5,
                    AbilityScoreMethod = 2,
                    AbilityScores = new Dictionary<string, int>(rolledScores, StringComparer.OrdinalIgnoreCase),
                    BackgroundIncreases = new Dictionary<string, int>(increases, StringComparer.OrdinalIgnoreCase),
                };
                var preview = await controller.PreviewChoiceAsync(candidate);
                this.RenderCreationPreview(preview.Success ? preview.Preview : null, fullReview: false);
                var action = Choose("Rolled 4d6", new[] { "Accept Scores", "Reroll", "Back to Method" });
                if (action == "Accept Scores")
                {
                    baseScores = new Dictionary<string, int>(rolledScores, StringComparer.OrdinalIgnoreCase);
                    break;
                }

                if (action == "Back to Method")
                {
                    return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
                }

                var roll = await controller.RollScoresAsync();
                if (!roll.Success)
                {
                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(roll.Message ?? "Could not roll ability scores.")}[/]");
                    Pause();
                    return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
                }

                rolledScores = new Dictionary<string, int>(roll.Scores, StringComparer.OrdinalIgnoreCase);
            }
        }
        else
        {
            var useExisting = string.Equals(existingMethod, method == 0 ? "StandardArray" : "PointBuy", StringComparison.OrdinalIgnoreCase) &&
                TryValidateAbilityScores(method, existingBase);
            baseScores = useExisting
                ? new Dictionary<string, int>(existingBase, StringComparer.OrdinalIgnoreCase)
                : method == 0
                    ? BuildDefaultStandardArray(step.Metadata?.GetValueOrDefault("primaryAbility"))
                    : BuildDefaultPointBuy(step.Metadata?.GetValueOrDefault("primaryAbility"));
            while (true)
            {
                ClearScreen();
                this.RenderCreationStep(step);
                if (method == 0)
                {
                    var remaining = StandardArrayValues.Except(baseScores.Values).ToArray();
                    AnsiConsole.MarkupLine($"[cyan]Standard Array remaining:[/] {(remaining.Length == 0 ? "none" : string.Join(", ", remaining))}");
                }
                else
                {
                    var cost = baseScores.Values.Sum(PointBuyCost);
                    AnsiConsole.MarkupLine($"[cyan]Point Buy:[/] {cost}/27 points spent, {27 - cost} remaining");
                }

                AnsiConsole.MarkupLine($"[cyan]Background increases:[/] {Markup.Escape(FormatAbilityIncreases(increases))}");
                var candidate = new CreationChoiceRequest
                {
                    PlayerId = this.playerId.Value,
                    Kind = 5,
                    AbilityScoreMethod = method,
                    AbilityScores = new Dictionary<string, int>(baseScores, StringComparer.OrdinalIgnoreCase),
                    BackgroundIncreases = new Dictionary<string, int>(increases, StringComparer.OrdinalIgnoreCase),
                };
                var preview = await controller.PreviewChoiceAsync(candidate);
                this.RenderCreationPreview(preview.Success ? preview.Preview : null, fullReview: false);
                var valid = TuiInputValidation.TryParseBaseAbilityScores(
                    method,
                    string.Join(",", AbilityOrder.Select(ability => baseScores[ability].ToString(CultureInfo.InvariantCulture))),
                    out _,
                    out var validationError);
                var actions = AbilityOrder.Select(ability => $"{ability}: {baseScores[ability]}").ToList();
                actions.Add("Confirm Ability Scores");
                actions.Add("Back to Method");
                actions.Add("Cancel Creation");
                var action = Choose("Edit Ability Scores", actions, disabledIndices: valid ? null : new HashSet<int> { AbilityOrder.Length });
                if (action == "Confirm Ability Scores")
                {
                    if (!valid)
                    {
                        AnsiConsole.MarkupLine($"[red]{Markup.Escape(validationError ?? "Ability scores are not valid yet.")}[/]");
                        Pause();
                        continue;
                    }

                    break;
                }

                if (action == "Back to Method")
                {
                    return new CreationChoiceRequest { PlayerId = this.playerId.Value, Kind = 8 };
                }

                if (action == "Cancel Creation")
                {
                    return null;
                }

                var abilityIndex = Array.IndexOf(AbilityOrder, action.Split(':', 2)[0]);
                if (abilityIndex < 0)
                {
                    continue;
                }

                var ability = AbilityOrder[abilityIndex];
                if (method == 0)
                {
                    var valueChoices = StandardArrayValues.Select(value => value.ToString(CultureInfo.InvariantCulture)).ToArray();
                    var valueIndex = ChooseIndex($"Standard Array value for {ability}", valueChoices, allowEscape: true);
                    if (valueIndex < 0)
                    {
                        continue;
                    }

                    var value = StandardArrayValues[valueIndex];
                    var other = baseScores.FirstOrDefault(kvp => kvp.Value == value && !string.Equals(kvp.Key, ability, StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrEmpty(other.Key))
                    {
                        baseScores[other.Key] = baseScores[ability];
                    }

                    baseScores[ability] = value;
                }
                else
                {
                    var valueLabels = Enumerable.Range(8, 8).Select(value =>
                    {
                        var nextCost = baseScores.Values.Sum(PointBuyCost) - PointBuyCost(baseScores[ability]) + PointBuyCost(value);
                        return $"{value} (cost {PointBuyCost(value)}, total {nextCost}/27)";
                    }).ToArray();
                    var disabled = new HashSet<int>();
                    for (var value = 8; value <= 15; value++)
                    {
                        var nextCost = baseScores.Values.Sum(PointBuyCost) - PointBuyCost(baseScores[ability]) + PointBuyCost(value);
                        if (nextCost > 27)
                        {
                            disabled.Add(value - 8);
                        }
                    }

                    var valueIndex = ChooseIndex($"Point Buy score for {ability}", valueLabels, allowEscape: true, disabledIndices: disabled);
                    if (valueIndex >= 0)
                    {
                        baseScores[ability] = 8 + valueIndex;
                    }
                }
            }
        }

        return new CreationChoiceRequest
        {
            PlayerId = this.playerId.Value,
            Kind = 5,
            AbilityScoreMethod = method,
            AbilityScores = baseScores,
            BackgroundIncreases = increases,
        };
    }

    private static readonly string[] AbilityOrder = { "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma" };

    private static readonly int[] StandardArrayValues = { 15, 14, 13, 12, 10, 8 };

    private static string[] GetAbilityOrder(CreationStepResponse step)
        => step.Metadata?.GetValueOrDefault("abilityOrder") is { Length: > 0 } encoded
            ? encoded.Split(',', StringSplitOptions.RemoveEmptyEntries)
            : AbilityOrder;

    private static Dictionary<string, int> ParseAbilityMetadata(CreationStepResponse step, string key)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (step.Metadata?.GetValueOrDefault(key) is not { Length: > 0 } encoded)
        {
            return result;
        }

        foreach (var token in encoded.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = token.Split(':', 2);
            if (parts.Length == 2 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                result[parts[0].Trim()] = value;
            }
        }

        return result;
    }

    private static bool TryValidateAbilityScores(int method, IReadOnlyDictionary<string, int> scores)
    {
        if (scores.Count != AbilityOrder.Length || AbilityOrder.Any(ability => !scores.ContainsKey(ability)))
        {
            return false;
        }

        return TuiInputValidation.TryParseBaseAbilityScores(
            method,
            string.Join(",", AbilityOrder.Select(ability => scores[ability].ToString(CultureInfo.InvariantCulture))),
            out _,
            out _);
    }

    private static Dictionary<string, int>? PromptBackgroundIncreases(IReadOnlyList<string> allowed, IReadOnlyDictionary<string, int>? initial = null)
    {
        Dictionary<string, int>? current = null;
        if (initial is { Count: > 0 })
        {
            var encoded = string.Join(",", initial.Select(kvp => $"{kvp.Key}:{kvp.Value}"));
            if (TuiInputValidation.TryParseBackgroundIncreases(encoded, allowed, out var parsed, out _))
            {
                current = parsed;
            }
        }

        while (true)
        {
            AnsiConsole.MarkupLine($"[cyan]Background ability increases:[/] eligible {Markup.Escape(string.Join(", ", allowed))}");
            var choices = new List<string>();
            if (current is not null)
            {
                choices.Add($"Keep current ({FormatAbilityIncreases(current)})");
            }

            choices.Add("+2 / +1");
            choices.Add("+1 / +1 / +1");
            choices.Add("Back");
            var pattern = Choose("Background Increase Pattern", choices, allowEscape: true);
            if (string.IsNullOrEmpty(pattern) || pattern == "Back")
            {
                return null;
            }

            if (pattern.StartsWith("Keep current", StringComparison.Ordinal) && current is not null)
            {
                return new Dictionary<string, int>(current, StringComparer.OrdinalIgnoreCase);
            }

            if (pattern == "+2 / +1")
            {
                var plusTwoIndex = ChooseIndex("Ability for +2", allowed, allowEscape: true);
                if (plusTwoIndex < 0)
                {
                    continue;
                }

                var plusTwo = allowed[plusTwoIndex];
                var remaining = allowed.Where(ability => !string.Equals(ability, plusTwo, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (remaining.Length == 0)
                {
                    AnsiConsole.MarkupLine("[red]No eligible ability remains for +1.[/]");
                    continue;
                }

                var plusOneIndex = ChooseIndex("Ability for +1", remaining, allowEscape: true);
                if (plusOneIndex < 0)
                {
                    continue;
                }

                return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    [plusTwo] = 2,
                    [remaining[plusOneIndex]] = 1,
                };
            }

            if (allowed.Count < 3)
            {
                AnsiConsole.MarkupLine("[red]This background does not have three eligible abilities for +1 / +1 / +1.[/]");
                continue;
            }

            var firstIndex = ChooseIndex("First ability for +1", allowed, allowEscape: true);
            if (firstIndex < 0)
            {
                continue;
            }

            var first = allowed[firstIndex];
            var secondChoices = allowed.Where(ability => !string.Equals(ability, first, StringComparison.OrdinalIgnoreCase)).ToArray();
            var secondIndex = ChooseIndex("Second ability for +1", secondChoices, allowEscape: true);
            if (secondIndex < 0)
            {
                continue;
            }

            var second = secondChoices[secondIndex];
            var thirdChoices = secondChoices.Where(ability => !string.Equals(ability, second, StringComparison.OrdinalIgnoreCase)).ToArray();
            var thirdIndex = ChooseIndex("Third ability for +1", thirdChoices, allowEscape: true);
            if (thirdIndex < 0)
            {
                continue;
            }

            return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                [first] = 1,
                [second] = 1,
                [thirdChoices[thirdIndex]] = 1,
            };
        }
    }

    private static Dictionary<string, int> BuildDefaultStandardArray(string? primaryAbility)
    {
        var priority = BuildAbilityPriority(primaryAbility);
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < priority.Count; i++)
        {
            result[priority[i]] = StandardArrayValues[i];
        }

        return result;
    }

    private static Dictionary<string, int> BuildDefaultPointBuy(string? primaryAbility)
    {
        var priority = BuildAbilityPriority(primaryAbility);
        var targets = new[] { 15, 14, 14, 12, 8, 8 };
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < priority.Count; i++)
        {
            result[priority[i]] = targets[i];
        }

        return result;
    }

    private static List<string> BuildAbilityPriority(string? primaryAbility)
    {
        var primary = AbilityOrder.FirstOrDefault(ability => string.Equals(ability, primaryAbility, StringComparison.OrdinalIgnoreCase)) ?? "Strength";
        var priority = new List<string> { primary };
        foreach (var fallback in new[] { "Dexterity", "Constitution", "Wisdom", "Intelligence", "Charisma" })
        {
            if (!priority.Contains(fallback, StringComparer.OrdinalIgnoreCase))
            {
                priority.Add(fallback);
            }
        }

        foreach (var ability in AbilityOrder)
        {
            if (!priority.Contains(ability, StringComparer.OrdinalIgnoreCase))
            {
                priority.Add(ability);
            }
        }

        return priority;
    }

    private static int PointBuyCost(int score) => score switch
    {
        8 => 0,
        9 => 1,
        10 => 2,
        11 => 3,
        12 => 4,
        13 => 5,
        14 => 7,
        15 => 9,
        _ => 0,
    };

    private static string FormatAbilityScores(IReadOnlyList<string> order, IReadOnlyDictionary<string, int> scores)
        => string.Join(", ", order.Where(scores.ContainsKey).Select(ability => $"{ability} {scores[ability]}"));

    private static string FormatAbilityIncreases(IReadOnlyDictionary<string, int> increases)
        => increases.Count == 0
            ? "none"
            : string.Join(", ", AbilityOrder.Where(increases.ContainsKey).Select(ability => $"{ability} +{increases[ability]}"));

    private void RenderCreationPreview(CreationPreviewMessage? preview, bool fullReview)
    {
        if (preview is null)
        {
            return;
        }

        if (fullReview)
        {
            var summary = new Table()
                .Title("[yellow]Final Review[/]")
                .AddColumn("Field")
                .AddColumn("Value");
            summary.AddRow("Name", Markup.Escape(preview.Name ?? "(not set)"));
            summary.AddRow("Alignment", Markup.Escape(preview.Alignment ?? "(not set)"));
            summary.AddRow("Class", Markup.Escape(preview.ClassId ?? "(not set)"));
            summary.AddRow("Species", Markup.Escape(preview.SpeciesId ?? "(not set)"));
            summary.AddRow("Lineage", Markup.Escape(preview.LineageId ?? "-"));
            summary.AddRow("Background", Markup.Escape(preview.BackgroundId ?? "(not set)"));
            AnsiConsole.Write(summary);
        }

        if (preview.HasAbilityScores)
        {
            var abilities = AbilityOrder
                .Where(preview.AbilityScores.ContainsKey)
                .Select(ability =>
                {
                    var modifier = preview.AbilityModifiers.GetValueOrDefault(ability);
                    return $"{FormatAbilityAbbreviation(ability)} {preview.AbilityScores[ability]} ({FormatSigned(modifier)})";
                });
            AnsiConsole.MarkupLine($"[cyan]Abilities:[/] {Markup.Escape(string.Join(", ", abilities))}");
        }
        else
        {
            AnsiConsole.MarkupLine("[cyan]Abilities:[/] [grey]not assigned yet[/]");
        }

        var derived = new List<string>();
        if (preview.MaxHp is { } maxHp)
        {
            derived.Add($"HP {maxHp}");
        }

        derived.Add($"AC {(preview.ArmorClass is { } ac ? ac.ToString(CultureInfo.InvariantCulture) : "— (after equipment)")}");
        if (preview.Initiative is { } initiative)
        {
            derived.Add($"Init {FormatSigned(initiative)}");
        }

        if (preview.ProficiencyBonus is { } proficiency)
        {
            derived.Add($"Prof {FormatSigned(proficiency)}");
        }

        if (preview.PassivePerception is { } passive)
        {
            derived.Add($"Passive Perception {passive}");
        }

        if (preview.SpellSaveDC is { } dc)
        {
            derived.Add($"Spell DC {dc}");
        }

        if (preview.SpellAttackBonus is { } spellAttack)
        {
            derived.Add($"Spell Attack {FormatSigned(spellAttack)}");
        }

        if (derived.Count > 0)
        {
            AnsiConsole.MarkupLine($"[cyan]Derived:[/] {Markup.Escape(string.Join(" | ", derived))}");
        }

        var proficientSkills = preview.Skills
            .Where(skill => skill.Proficient)
            .Select(skill => $"{skill.Name} {FormatSigned(skill.Bonus)}{(skill.Expertise ? " (expertise)" : string.Empty)}")
            .ToArray();
        if (proficientSkills.Length > 0)
        {
            AnsiConsole.MarkupLine($"[cyan]Proficient Skills:[/] {Markup.Escape(string.Join(", ", proficientSkills))}");
        }

        if (preview.WeaponAttacks.Length > 0)
        {
            var attacks = preview.WeaponAttacks.Select(attack => $"{attack.WeaponName} {FormatSigned(attack.AttackBonus)} ({attack.DamageSummary})");
            AnsiConsole.MarkupLine($"[cyan]Attacks:[/] {Markup.Escape(string.Join("; ", attacks))}");
        }

        if (preview.EquipmentItemIds.Length > 0 || preview.CurrencyCopper is not null)
        {
            var gear = preview.EquipmentItemIds.Length == 0 ? "none" : string.Join(", ", preview.EquipmentItemIds);
            var currency = preview.CurrencyCopper is { } copper ? $"; {copper} cp" : string.Empty;
            AnsiConsole.MarkupLine($"[cyan]Equipment:[/] {Markup.Escape(gear + currency)}");
        }

        if (fullReview)
        {
            if (preview.Languages.Length > 0)
            {
                AnsiConsole.MarkupLine($"[cyan]Languages:[/] {Markup.Escape(string.Join(", ", preview.Languages))}");
            }

            if (preview.FeatIds.Length > 0)
            {
                AnsiConsole.MarkupLine($"[cyan]Feats:[/] {Markup.Escape(string.Join(", ", preview.FeatIds))}");
            }

            if (preview.FeatureIds.Length > 0)
            {
                AnsiConsole.MarkupLine($"[cyan]Features:[/] {Markup.Escape(string.Join(", ", preview.FeatureIds))}");
            }

            if (preview.TraitIds.Length > 0)
            {
                AnsiConsole.MarkupLine($"[cyan]Traits:[/] {Markup.Escape(string.Join(", ", preview.TraitIds))}");
            }

            if (preview.WeaponMasteries.Length > 0)
            {
                AnsiConsole.MarkupLine($"[cyan]Weapon Masteries:[/] {Markup.Escape(string.Join(", ", preview.WeaponMasteries))}");
            }

            if (preview.Cantrips.Length > 0 || preview.PreparedSpells.Length > 0 || preview.Spellbook.Length > 0)
            {
                AnsiConsole.MarkupLine(
                    $"[cyan]Spells:[/] {Markup.Escape($"Cantrips: {(preview.Cantrips.Length == 0 ? "none" : string.Join(", ", preview.Cantrips))}; Prepared: {(preview.PreparedSpells.Length == 0 ? "none" : string.Join(", ", preview.PreparedSpells))}; Spellbook: {(preview.Spellbook.Length == 0 ? "none" : string.Join(", ", preview.Spellbook))}")}");
            }
        }
    }

    private static string FormatAbilityAbbreviation(string ability) => ability switch
    {
        "Strength" => "Str",
        "Dexterity" => "Dex",
        "Constitution" => "Con",
        "Intelligence" => "Int",
        "Wisdom" => "Wis",
        "Charisma" => "Cha",
        _ => ability,
    };

    private static string FormatSigned(int value) => value >= 0 ? $"+{value}" : value.ToString(CultureInfo.InvariantCulture);

    internal static LobbySettingsMessage CreateSoloLobbySettings(
        string? displayName,
        WorldCreationSettingsMessage worldCreation,
        LobbyRuleOptions? rules = null)
    {
        ArgumentNullException.ThrowIfNull(worldCreation);
        var worldName = worldCreation.WorldName;
        var settings = new LobbySettingsMessage
        {
            Name = !string.IsNullOrWhiteSpace(worldName)
                ? worldName
                : string.IsNullOrWhiteSpace(displayName) ? "Solo Campaign" : $"{displayName}'s Solo Campaign",
            Visibility = 2,
            MaxPlayers = 1,
            MaxSpectators = 0,
            WorldCreation = worldCreation,
        };
        (rules ?? LobbyRuleOptions.Default).ApplyTo(settings);
        return settings;
    }

    internal static LobbySettingsMessage CreateSoloLobbySettings(
        string? displayName,
        string? campaignId = null,
        string[]? modPackIds = null,
        string? worldgenThemeId = null,
        ulong? worldSeed = null,
        string? worldName = null)
        => CreateSoloLobbySettings(
            displayName,
            new WorldCreationSettingsMessage
            {
                CampaignId = campaignId,
                ModPackIds = modPackIds is { Length: > 0 } ? modPackIds : null,
                WorldgenThemeId = worldgenThemeId,
                WorldSeed = worldSeed,
                WorldName = string.IsNullOrWhiteSpace(worldName) ? null : worldName.Trim(),
            });

    private async Task<WorldCreationSettingsMessage?> SelectCampaignAndModsAsync()
    {
        if (this.playerId is null)
        {
            return null;
        }

        var packsResp = await this.client.SendAsync(new ListContentPacksRequest { PlayerId = this.playerId.Value });
        if (packsResp is not ListContentPacksResponse packList)
        {
            this.ShowError(packsResp);
            return null;
        }

        var campaigns = packList.Packs
            .Where(p => string.Equals(p.Kind, "campaign", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (campaigns.Length == 0)
        {
            this.pendingNotice = "[red]No campaigns are installed on the server.[/]";
            return null;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule("[yellow]Select Campaign[/]").LeftJustified());
        var campaignLabels = campaigns.Select(SoloEntryDefaults.FormatCampaignLabel).Append("Back").ToList();

        var pickedLabel = Choose("Choose a Campaign", campaignLabels);
        if (pickedLabel == "Back")
        {
            return null;
        }

        var selectedCampaign = campaigns[campaignLabels.IndexOf(pickedLabel)];
        var draft = new WorldSetupDraft
        {
            CampaignId = selectedCampaign.Id,
            WorldgenThemeId = selectedCampaign.WorldgenThemeIds.FirstOrDefault(),
        };
        var isProcedural = WorldCreationValidation.IsProceduralPack(selectedCampaign);
        var isHybrid = string.Equals(selectedCampaign.WorldMode, "hybrid", StringComparison.OrdinalIgnoreCase);

        var compatibleModsResp = await this.client.SendAsync(new ListContentPacksRequest
        {
            PlayerId = this.playerId.Value,
            KindFilter = "mod",
            CompatibleWithCampaignId = selectedCampaign.Id,
        });
        var availableMods = compatibleModsResp is ListContentPacksResponse compatList
            ? compatList.Packs
            : packList.Packs.Where(p => string.Equals(p.Kind, "mod", StringComparison.OrdinalIgnoreCase)).ToArray();

        if (isProcedural)
        {
            var steps = new List<Func<bool>>
            {
                () => PromptWorldName(draft),
                () => PromptPresetSelection(draft, selectedCampaign),
                () => PromptThemeSelection(draft, selectedCampaign),
                () => PromptSeed(draft),
                () => PromptWorldSize(draft),
                () => EditGenerationOptionsInteractive(draft.Options, draft.WorldSize, allowBack: true),
            };
            if (availableMods.Length > 0)
            {
                steps.Add(() =>
                {
                    var mods = PromptModLoadOrderEditor(availableMods, draft.ModPackIds, allowBack: true);
                    if (mods is null)
                    {
                        return false;
                    }

                    draft.ModPackIds = mods;
                    return true;
                });
            }

            var step = 0;
            while (step < steps.Count)
            {
                ClearScreen();
                RenderWorldCustomizeStepHeader(selectedCampaign, draft, step + 1, steps.Count);
                if (steps[step]())
                {
                    step++;
                }
                else if (step == 0)
                {
                    return null;
                }
                else
                {
                    step--;
                }
            }
        }
        else if (isHybrid)
        {
            var steps = new List<Func<bool>>
            {
                () => PromptThemeSelection(draft, selectedCampaign),
                () => PromptSeed(draft),
            };
            if (availableMods.Length > 0)
            {
                steps.Add(() =>
                {
                    var mods = PromptModLoadOrderEditor(availableMods, draft.ModPackIds, allowBack: true);
                    if (mods is null)
                    {
                        return false;
                    }

                    draft.ModPackIds = mods;
                    return true;
                });
            }

            var step = 0;
            while (step < steps.Count)
            {
                ClearScreen();
                RenderWorldCustomizeStepHeader(selectedCampaign, draft, step + 1, steps.Count);
                if (steps[step]())
                {
                    step++;
                }
                else if (step == 0)
                {
                    return null;
                }
                else
                {
                    step--;
                }
            }
        }
        else
        {
            var selectedModIds = new List<string>();
            var modsDone = false;
            while (!modsDone)
            {
                if (availableMods.Length == 0)
                {
                    break;
                }

                ClearScreen();
                RenderWorldCustomizeStepHeader(selectedCampaign, draft, 1, 1);
                var enableMods = Choose(
                    "Add Mods (optional, load order matters)?",
                    new[] { "No Mods", "Select Mods", "Back" },
                    allowEscape: true);
                if (string.IsNullOrEmpty(enableMods) || enableMods == "Back")
                {
                    return null;
                }

                if (enableMods == "No Mods")
                {
                    selectedModIds.Clear();
                    modsDone = true;
                    break;
                }

                while (true)
                {
                    var remaining = availableMods.Where(m => !selectedModIds.Contains(m.Id, StringComparer.Ordinal)).ToArray();
                    if (remaining.Length == 0)
                    {
                        modsDone = true;
                        break;
                    }

                    ClearScreen();
                    RenderWorldCustomizeStepHeader(selectedCampaign, draft, 1, 1);
                    var modOptions = remaining.Select(m => $"{m.Name} ({m.Id} v{m.Version})")
                        .Append("Done Selecting Mods")
                        .Append("Back")
                        .ToList();
                    var modPick = Choose(
                        $"Active Mods ({selectedModIds.Count}): {string.Join(" -> ", selectedModIds)}",
                        modOptions,
                        allowEscape: true);
                    if (string.IsNullOrEmpty(modPick) || modPick == "Back")
                    {
                        break;
                    }

                    if (modPick == "Done Selecting Mods")
                    {
                        modsDone = true;
                        break;
                    }

                    selectedModIds.Add(remaining[modOptions.IndexOf(modPick)].Id);
                }

                draft.ModPackIds = selectedModIds.Count > 0 ? selectedModIds.ToArray() : null;
            }

            draft.ModPackIds = selectedModIds.Count > 0 ? selectedModIds.ToArray() : null;
        }

        ClearScreen();
        if (!await this.ValidateSelectedLoadOrderAsync(selectedCampaign.Id, draft.ModPackIds ?? Array.Empty<string>()))
        {
            Pause();
            return null;
        }

        return draft.ToWorldCreationMessage();
    }

    private async Task<bool> ValidateSelectedLoadOrderAsync(string campaignId, string[] modPackIds)
    {
        if (this.playerId is null)
        {
            return false;
        }

        var validate = await this.client.SendAsync(new ValidateLoadOrderRequest
        {
            PlayerId = this.playerId.Value,
            CampaignId = campaignId,
            ModPackIds = modPackIds,
        });
        if (validate is ValidateLoadOrderResponse validation)
        {
            if (!validation.Valid)
            {
                AnsiConsole.MarkupLine("[red]Load order validation failed:[/]");
                foreach (var err in validation.Errors)
                {
                    AnsiConsole.MarkupLine($"  [red]- {Markup.Escape(err)}[/]");
                }

                return false;
            }

            if (validation.Warnings.Length > 0)
            {
                AnsiConsole.MarkupLine($"[yellow]Load-order notices ({validation.Warnings.Length}):[/]");
                foreach (var w in validation.Warnings.Take(5))
                {
                    AnsiConsole.MarkupLine($"  [yellow]- {Markup.Escape(w)}[/]");
                }
            }

            return true;
        }

        this.ShowError(validate);
        return false;
    }

    private static void RenderWorldCustomizeStepHeader(ContentPackSummaryMessage pack, WorldSetupDraft draft, int stepNumber, int totalSteps)
    {
        AnsiConsole.Write(new Rule($"[bold yellow]Customize World[/] - {Markup.Escape(pack.Name)}").LeftJustified());
        AnsiConsole.MarkupLine($"[grey]Step {stepNumber}/{totalSteps} | World: {Markup.Escape(draft.WorldName ?? "(default)")} | Preset: {Markup.Escape(draft.WorldgenPresetId ?? "custom")} | Theme: {Markup.Escape(draft.WorldgenThemeId ?? "default")}[/]");
        AnsiConsole.MarkupLine("[grey]Use Back / Esc or type 'back' at text prompts to return to the previous step.[/]");
        AnsiConsole.WriteLine();
    }

    private static bool PromptWorldName(WorldSetupDraft draft)
    {
        while (true)
        {
            ClearScreen();
            var prompt = string.IsNullOrWhiteSpace(draft.WorldName)
                ? "World name (optional, 'back' to go back)"
                : "World name (optional, '-' clears, 'back' to go back)";
            var raw = AskText(prompt, draft.WorldName ?? string.Empty);
            var trimmed = raw.Trim();
            if (string.Equals(trimmed, "back", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(trimmed, "-", StringComparison.Ordinal))
            {
                draft.WorldName = null;
                return true;
            }

            if (WorldCreationValidation.TryNormalizeWorldName(raw, out var normalized, out var error))
            {
                draft.WorldName = normalized;
                return true;
            }

            AnsiConsole.MarkupLine($"[red]{Markup.Escape(error!)}[/]");
        }
    }

    private static bool PromptPresetSelection(WorldSetupDraft draft, ContentPackSummaryMessage pack)
    {
        var presets = pack.WorldgenPresets ?? Array.Empty<WorldgenPresetMessage>();
        var options = new List<WorldgenPresetMessage?> { null };
        options.AddRange(presets);
        var currentPreset = WorldCreationValidation.FindPreset(pack, draft.WorldgenPresetId);
        if (currentPreset is not null)
        {
            options = options.Where(preset => !ReferenceEquals(preset, currentPreset)).Prepend(currentPreset).ToList();
        }

        var choices = options
            .Select(preset => preset is null ? WorldSetupDraft.CustomPresetLabel : WorldCreationValidation.FormatPresetChoice(preset))
            .Append("Back")
            .ToList();
        var pickedLabel = Choose("Select Worldgen Preset", choices, allowEscape: true);
        if (string.IsNullOrEmpty(pickedLabel) || pickedLabel == "Back")
        {
            return false;
        }

        var picked = options[choices.IndexOf(pickedLabel)];
        draft.ApplyPreset(picked, pack.WorldgenThemeIds.FirstOrDefault());
        return true;
    }

    private static bool PromptThemeSelection(WorldSetupDraft draft, ContentPackSummaryMessage pack)
    {
        var themes = pack.WorldgenThemeIds ?? Array.Empty<string>();
        if (themes.Length == 0)
        {
            return true;
        }

        if (themes.Length == 1)
        {
            draft.WorldgenThemeId = themes[0];
            return true;
        }

        var currentTheme = !string.IsNullOrWhiteSpace(draft.WorldgenThemeId)
            ? themes.FirstOrDefault(theme => string.Equals(theme, draft.WorldgenThemeId, StringComparison.OrdinalIgnoreCase))
            : null;
        var orderedThemes = currentTheme is not null
            ? themes.Where(theme => !string.Equals(theme, currentTheme, StringComparison.Ordinal)).Prepend(currentTheme).ToArray()
            : themes;
        var choices = orderedThemes.Append("Back").ToArray();
        var picked = Choose("Select Worldgen Theme", choices, allowEscape: true);
        if (string.IsNullOrEmpty(picked) || picked == "Back")
        {
            return false;
        }

        draft.WorldgenThemeId = picked;
        return true;
    }

    private static bool PromptSeed(WorldSetupDraft draft)
    {
        while (true)
        {
            ClearScreen();
            var currentLabel = draft.WorldSeed?.ToString(CultureInfo.InvariantCulture) ?? "random";
            var raw = AskText("World seed ('random' for random, 'back' to go back)", currentLabel);
            var trimmed = raw.Trim();
            if (string.Equals(trimmed, "back", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(trimmed, "random", StringComparison.OrdinalIgnoreCase))
            {
                draft.WorldSeed = null;
                return true;
            }

            if (WorldCreationValidation.TryParseSeed(raw, out var seed, out var error))
            {
                draft.WorldSeed = seed;
                return true;
            }

            AnsiConsole.MarkupLine($"[red]{Markup.Escape(error!)}[/]");
        }
    }

    private static bool PromptWorldSize(WorldSetupDraft draft)
    {
        var orderedSizes = ProceduralWorldSizes.OrderedWithCurrent(draft.WorldSize);
        var labels = orderedSizes.Select(size => size.Describe()).Append("Back").ToList();
        var picked = Choose("Select World Size", labels, allowEscape: true);
        if (string.IsNullOrEmpty(picked) || picked == "Back")
        {
            return false;
        }

        draft.WorldSize = orderedSizes[labels.IndexOf(picked)].Value;
        return true;
    }

    private static bool EditGenerationOptionsInteractive(WorldOptionsDraft options, int worldSize, bool allowBack = false)
    {
        while (true)
        {
            ClearScreen();
            var size = ProceduralWorldSizes.Get(worldSize);
            var table = new Table()
                .Title($"[yellow]Generation Options ({Markup.Escape(size.Label)} - default {size.DefaultFactionCount} factions)[/]")
                .AddColumn("Option")
                .AddColumn("Current")
                .AddColumn("Default")
                .AddColumn("Range");
            foreach (var descriptor in WorldOptionCatalog.Fields)
            {
                table.AddRow(
                    Markup.Escape(descriptor.Label),
                    Markup.Escape(options.FormatValue(descriptor.Field, worldSize)),
                    Markup.Escape(WorldOptionsDraft.FormatDefaultValue(descriptor.Field, worldSize)),
                    Markup.Escape(descriptor.RangeLabel));
            }

            AnsiConsole.Write(table);
            var actions = allowBack
                ? new[] { "Edit an Option", "Reset All to Defaults", "Done", "Back" }
                : new[] { "Edit an Option", "Reset All to Defaults", "Done" };
            var action = Choose("Generation Options", actions, allowEscape: true);
            if (string.IsNullOrEmpty(action) || action == "Back")
            {
                return !allowBack;
            }

            if (action == "Done")
            {
                return true;
            }

            if (action == "Reset All to Defaults")
            {
                options.ResetToDefaults();
                continue;
            }

            var fieldChoices = WorldOptionCatalog.Fields
                .Select(descriptor => $"{descriptor.Label}: {options.FormatValue(descriptor.Field, worldSize)}")
                .Append("Back")
                .ToList();
            var picked = Choose("Select Option to Edit", fieldChoices);
            if (picked == "Back")
            {
                continue;
            }

            var selectedDescriptor = WorldOptionCatalog.Fields[fieldChoices.IndexOf(picked)];
            if (selectedDescriptor.Kind == WorldOptionKind.Boolean)
            {
                var boolChoices = options.MultiClimateWorld ? new[] { "On", "Off" } : new[] { "Off", "On" };
                var boolPick = Choose(selectedDescriptor.Label, boolChoices);
                options.TryApplyRaw(selectedDescriptor.Field, boolPick == "On" ? "true" : "false", out _);
                continue;
            }

            while (true)
            {
                string raw;
                if (selectedDescriptor.Kind == WorldOptionKind.OptionalFactionCount)
                {
                    var defaultCount = ProceduralWorldSizes.Get(worldSize).DefaultFactionCount;
                    raw = AskText($"{selectedDescriptor.Label} (2-12, blank = default {defaultCount})", string.Empty);
                }
                else
                {
                    raw = AskText($"{selectedDescriptor.Label} ({selectedDescriptor.RangeLabel})", options.FormatValue(selectedDescriptor.Field, worldSize));
                }

                if (options.TryApplyRaw(selectedDescriptor.Field, raw, out var error))
                {
                    break;
                }

                AnsiConsole.MarkupLine($"[red]{Markup.Escape(error!)}[/]");
            }
        }
    }

    private static string[]? PromptModLoadOrderEditor(
        ContentPackSummaryMessage[] availableMods,
        string[]? initialModIds = null,
        bool allowBack = false)
    {
        var loadOrder = new ModLoadOrderDraft(initialModIds);
        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[yellow]Mod Load Order[/]").LeftJustified());
            AnsiConsole.MarkupLine($"Active Mods ({loadOrder.Count}): [cyan]{Markup.Escape(loadOrder.Describe())}[/]");
            var remaining = availableMods.Where(mod => !loadOrder.Contains(mod.Id)).ToArray();
            if (remaining.Length == 0 && loadOrder.Count == 0)
            {
                AnsiConsole.MarkupLine("[grey]No compatible mods installed.[/]");
                Pause();
                return loadOrder.ToArray();
            }

            var actions = new List<string>();
            if (remaining.Length > 0)
            {
                actions.Add("Add Mod");
            }

            if (loadOrder.Count > 0)
            {
                actions.Add("Remove Mod");
            }

            if (loadOrder.Count > 1)
            {
                actions.Add("Move Mod Up");
                actions.Add("Move Mod Down");
            }

            actions.Add("Done");
            if (allowBack)
            {
                actions.Add("Back");
            }

            var action = Choose("Mod Load Order Actions", actions, allowEscape: allowBack);
            if (string.IsNullOrEmpty(action) || action == "Back")
            {
                return allowBack ? null : Array.Empty<string>();
            }

            if (action == "Done")
            {
                return loadOrder.ToArray();
            }

            if (action == "Add Mod")
            {
                var addChoices = remaining
                    .Select(mod => $"{mod.Name} ({mod.Id} v{mod.Version})")
                    .Append("Back")
                    .ToList();
                var picked = Choose("Add Mod", addChoices);
                if (picked == "Back")
                {
                    continue;
                }

                loadOrder.Add(remaining[addChoices.IndexOf(picked)].Id);
            }
            else if (action is "Remove Mod" or "Move Mod Up" or "Move Mod Down")
            {
                var modChoices = loadOrder.ModIds
                    .Select((id, index) => $"{index + 1}. {FormatModOption(availableMods, id)}")
                    .Append("Back")
                    .ToList();
                var picked = Choose(action, modChoices);
                if (picked == "Back")
                {
                    continue;
                }

                var index = modChoices.IndexOf(picked);
                if (action == "Remove Mod")
                {
                    loadOrder.RemoveAt(index);
                }
                else if (action == "Move Mod Up" && !loadOrder.MoveUp(index))
                {
                    AnsiConsole.MarkupLine("[yellow]Already first in load order.[/]");
                }
                else if (action == "Move Mod Down" && !loadOrder.MoveDown(index))
                {
                    AnsiConsole.MarkupLine("[yellow]Already last in load order.[/]");
                }
            }
        }
    }

    private static string FormatModOption(IReadOnlyList<ContentPackSummaryMessage> availableMods, string modId)
    {
        var mod = availableMods.FirstOrDefault(candidate => string.Equals(candidate.Id, modId, StringComparison.OrdinalIgnoreCase));
        return mod is null ? modId : $"{mod.Name} ({mod.Id} v{mod.Version})";
    }

    private async Task PlaySoloAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        var characterId = await this.SelectOrCreateSoloCharacterAsync();
        if (characterId is null)
        {
            return;
        }

        var worldSelection = await this.PromptSoloWorldSetupAsync();
        if (worldSelection is null)
        {
            return;
        }

        await this.StartSoloGameAsync(characterId.Value, worldSelection);
    }

    private async Task<Guid?> SelectOrCreateSoloCharacterAsync()
    {
        if (this.playerId is null)
        {
            return null;
        }

        var list = await this.client.SendAsync(new ListVaultCharactersRequest { PlayerId = this.playerId.Value });
        if (list is not VaultListResponse vault)
        {
            this.ShowError(list);
            Pause();
            return null;
        }

        if (vault.Characters.Length == 0)
        {
            var created = await this.RunCreationWizardAsync();
            return created?.CharacterId;
        }

        var options = vault.Characters
            .Select(VaultPresentationExperience.BuildPromptLabel)
            .Append("Create New Character")
            .Append("Back")
            .ToList();
        var choice = Choose("Choose Character", options);
        if (choice == "Back" || string.IsNullOrEmpty(choice))
        {
            return null;
        }

        if (choice == "Create New Character")
        {
            var created = await this.RunCreationWizardAsync();
            return created?.CharacterId;
        }

        var index = options.IndexOf(choice);
        return index >= 0 && index < vault.Characters.Length
            ? await this.ResolveVaultUsageAsync(vault.Characters[index])
            : null;
    }

    private async Task<Guid?> ResolveVaultUsageAsync(VaultCharacterSummaryMessage selected)
    {
        if (this.playerId is null)
        {
            return null;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule($"[yellow]Use Vault Character: {Markup.Escape(selected.Name)}[/]").LeftJustified());
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(VaultPresentationExperience.BuildPromptLabel(selected))}[/]");
        var choices = VaultPresentationExperience.BuildStagingModeChoices();
        var details = VaultPresentationExperience.BuildStagingModeDetails(selected);
        var choiceIndex = ChooseIndex("How should this campaign use this character?", choices, details, allowEscape: true);
        if (choiceIndex < 0 || choiceIndex >= choices.Length)
        {
            return null;
        }

        var choice = choices[choiceIndex];
        if (choice == VaultPresentationExperience.StagingCancel)
        {
            return null;
        }

        var useFreshCopy = choice == VaultPresentationExperience.StartFromFreshCopy;
        if (!Confirm(VaultPresentationExperience.BuildStagingConfirmText(selected, useFreshCopy)))
        {
            return null;
        }

        if (!useFreshCopy)
        {
            return selected.VaultCharacterId;
        }

        var copiedResponse = await this.client.SendAsync(new CopyVaultCharacterRequest
        {
            PlayerId = this.playerId.Value,
            VaultCharacterId = selected.VaultCharacterId,
        });
        if (copiedResponse is VaultCharacterCopiedEvent copied)
        {
            this.pendingNotice = $"[green]Created Vault Copy '{Markup.Escape(copied.Character.Name)}' (L{copied.Character.Level}, v{copied.Character.CurrentVersion}). Original '{Markup.Escape(selected.Name)}' is untouched.[/]";
            return copied.Character.VaultCharacterId;
        }

        this.ShowError(copiedResponse);
        Pause();
        return null;
    }

    private async Task<SoloWorldSetupSelection?> PromptSoloWorldSetupAsync()
    {
        if (this.playerId is null)
        {
            return null;
        }

        var packsResponse = await this.client.SendAsync(new ListContentPacksRequest { PlayerId = this.playerId.Value });
        if (packsResponse is not ListContentPacksResponse packList)
        {
            this.ShowError(packsResponse);
            Pause();
            return null;
        }

        var campaigns = packList.Packs
            .Where(pack => string.Equals(pack.Kind, "campaign", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (campaigns.Length == 0)
        {
            this.pendingNotice = "[red]No campaigns are installed on the server.[/]";
            return null;
        }

        var selectedCampaign = SoloEntryDefaults.PickDefaultCampaign(campaigns)!;
        var draft = SoloEntryDefaults.CreateDefaultDraft(selectedCampaign);
        var rules = LobbyRuleOptions.Default;
        while (true)
        {
            ClearScreen();
            this.RenderPendingNotice();
            AnsiConsole.Write(new Rule("[bold yellow]World Setup[/]").LeftJustified());
            RenderWorldSetupSummary("Solo World", WorldSetupSummary.Describe(draft.ToWorldCreationMessage(), selectedCampaign));
            AnsiConsole.MarkupLine($"[grey]Rules: {Markup.Escape(rules.Describe())}[/]");
            var action = Choose("World Setup", new[] { "Start Game", "Change Campaign", "Customize World", "Rules & Variants", "Back" });
            switch (action)
            {
                case "Start Game":
                    if (!await this.ValidateSelectedLoadOrderAsync(selectedCampaign.Id, draft.ModPackIds ?? Array.Empty<string>()))
                    {
                        Pause();
                        continue;
                    }

                    var soloWorldCreation = draft.ToWorldCreationMessage();
                    if (WorldCreationValidation.IsProceduralPack(selectedCampaign))
                    {
                        var selectedWorld = await this.PromptStartingSiteSelectionAsync(soloWorldCreation);
                        if (selectedWorld is null)
                        {
                            continue;
                        }

                        draft = WorldSetupDraft.FromWorldCreation(selectedWorld);
                        soloWorldCreation = selectedWorld;
                    }

                    return new SoloWorldSetupSelection(soloWorldCreation, rules);
                case "Rules & Variants":
                    rules = this.PromptRuleVariants(rules);
                    continue;
                case "Change Campaign":
                    var campaignLabels = campaigns.Select(SoloEntryDefaults.FormatCampaignLabel).Append("Back").ToList();
                    var picked = Choose("Change Campaign", campaignLabels);
                    if (picked == "Back" || string.IsNullOrEmpty(picked))
                    {
                        continue;
                    }

                    var campaignIndex = campaignLabels.IndexOf(picked);
                    if (campaignIndex >= 0 && campaignIndex < campaigns.Length)
                    {
                        selectedCampaign = campaigns[campaignIndex];
                        draft = SoloEntryDefaults.CreateDefaultDraft(selectedCampaign);
                    }

                    continue;
                case "Customize World":
                    var custom = await this.SelectCampaignAndModsAsync();
                    if (custom is not null)
                    {
                        draft = WorldSetupDraft.FromWorldCreation(custom);
                        selectedCampaign = WorldCreationValidation.FindPack(campaigns, draft.CampaignId) ?? selectedCampaign;
                    }

                    continue;
                case "Back":
                    return null;
                default:
                    return null;
            }
        }
    }

    private async Task<WorldCreationSettingsMessage?> PromptStartingSiteSelectionAsync(WorldCreationSettingsMessage worldCreation)
    {
        if (this.playerId is null)
        {
            return null;
        }

        const string regenerateOption = "Regenerate with a new seed";
        const string backOption = "Back";
        const string hideLessIdealOption = "Hide less-ideal generated settlements";
        const string showLessIdealOption = "Show less-ideal generated settlements";
        var settings = StartingSitePresentation.Clone(worldCreation);
        var showAll = false;
        while (true)
        {
            var previewResponse = await this.client.SendAsync(new PreviewProceduralWorldRequest
            {
                PlayerId = this.playerId.Value,
                WorldCreation = StartingSitePresentation.Clone(settings),
            });
            if (previewResponse is not PreviewProceduralWorldResponse preview || !preview.Success)
            {
                this.ShowError(previewResponse);
                Pause();
                return null;
            }

            settings.WorldSeed = preview.WorldSeed;
            var allCandidates = preview.Candidates ?? Array.Empty<StartingSiteOptionMessage>();
            var recommended = allCandidates.Where(candidate => candidate.IsEligible).ToArray();
            var pool = recommended.Length > 0 && !showAll ? recommended : allCandidates;
            ClearScreen();
            AnsiConsole.Write(new Rule("[bold yellow]Choose Starting Location[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[grey]World: {Markup.Escape(preview.WorldName)} | Seed: {preview.WorldSeed} | Theme: {Markup.Escape(preview.ThemeId)} | Map: {preview.Width}x{preview.Height} tiles[/]");
            if (allCandidates.Length == 0)
            {
                AnsiConsole.MarkupLine("[red]This world generated no settlements. Regenerate with a new seed or go back and change world settings.[/]");
            }
            else if (recommended.Length == 0)
            {
                AnsiConsole.MarkupLine("[yellow]No generated settlement met the preferred starting criteria. Choose a less-ideal generated settlement or regenerate with a new seed.[/]");
            }
            else if (showAll)
            {
                AnsiConsole.MarkupLine($"[grey]Showing all {allCandidates.Length} generated settlements (recommended marked first).[/]");
            }
            else
            {
                AnsiConsole.MarkupLine($"[grey]Showing {recommended.Length} recommended generated starting {Pluralize(recommended.Length, "location")}. Rankings are advisory.[/]");
            }

            var choices = new List<string>();
            var indicesByChoice = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < pool.Length; i++)
            {
                var label = StartingSitePresentation.FormatChoice(i + 1, pool[i]);
                choices.Add(label);
                indicesByChoice[label] = i;
            }

            choices.Add(regenerateOption);
            var lessIdealCount = allCandidates.Length - recommended.Length;
            if (recommended.Length > 0 && lessIdealCount > 0)
            {
                choices.Add(showAll ? hideLessIdealOption : $"{showLessIdealOption} ({lessIdealCount})");
            }

            choices.Add(backOption);
            var choice = Choose("Starting Location", choices, allowEscape: true);
            if (string.IsNullOrEmpty(choice) || choice == backOption)
            {
                return null;
            }

            if (choice == regenerateOption)
            {
                settings.StartingSiteId = null;
                settings.WorldSeed = NextDistinctWorldSeed(preview.WorldSeed);
                showAll = false;
                continue;
            }

            if (choice == hideLessIdealOption)
            {
                showAll = false;
                continue;
            }

            if (choice.StartsWith(showLessIdealOption, StringComparison.Ordinal))
            {
                showAll = true;
                continue;
            }

            if (indicesByChoice.TryGetValue(choice, out var selectedIndex) &&
                selectedIndex >= 0 &&
                selectedIndex < pool.Length)
            {
                settings.StartingSiteId = pool[selectedIndex].SiteId;
                return settings;
            }
        }
    }

    private static ulong NextDistinctWorldSeed(ulong currentSeed)
    {
        ulong next;
        do
        {
            next = (ulong)Random.Shared.NextInt64(1, long.MaxValue);
        }
        while (next == currentSeed);
        return next;
    }

    private static string Pluralize(int count, string noun)
        => count == 1 ? noun : noun + "s";

    private async Task StartSoloGameAsync(Guid characterId, SoloWorldSetupSelection worldSelection)
    {
        if (this.playerId is null)
        {
            return;
        }

        ClearScreen();
        this.RenderPendingNotice();
        var response = await this.client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = this.playerId.Value,
            DisplayName = this.displayName ?? "Player",
            Settings = CreateSoloLobbySettings(this.displayName, worldSelection.WorldCreation, worldSelection.Rules),
        });
        if (response is not LobbyStateUpdatedEvent createdLobby)
        {
            this.ShowError(response);
            Pause();
            return;
        }

        this.currentLobby = createdLobby.Lobby;
        var assigned = await this.client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
            TargetPlayerId = this.playerId.Value,
            CharacterId = characterId,
        });
        if (assigned is LobbyErrorEvent assignmentError &&
            string.Equals(assignmentError.Code, "character_incomplete", StringComparison.Ordinal))
        {
            AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(assignmentError.Message)}[/]");
            if (Confirm("Repair this character now?"))
            {
                var repaired = await this.RepairVaultCharacterAsync(characterId);
                if (repaired)
                {
                    assigned = await this.client.SendAsync(new AssignLobbyCharacterRequest
                    {
                        PlayerId = this.playerId.Value,
                        LobbyId = this.currentLobby.LobbyId,
                        TargetPlayerId = this.playerId.Value,
                        CharacterId = characterId,
                    });
                }
            }
        }

        if (assigned is not LobbyStateUpdatedEvent stagedLobby)
        {
            this.ShowError(assigned);
            await this.CleanupSoloLobbyAsync();
            Pause();
            return;
        }

        this.currentLobby = stagedLobby.Lobby;
        var ready = await this.client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
            Ready = true,
        });
        if (ready is not LobbyStateUpdatedEvent readyLobby)
        {
            this.ShowError(ready);
            await this.CleanupSoloLobbyAsync();
            Pause();
            return;
        }

        this.currentLobby = readyLobby.Lobby;
        var started = await this.client.SendAsync(new StartLobbyRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
            ActivePartyCharacterIds = new[] { characterId },
        });
        if (started is LobbyStartedEvent startedEvent)
        {
            this.currentLobby = startedEvent.Lobby;
            this.activeGameId = startedEvent.GameId;
            this.activeSaveId = startedEvent.SaveId;
            await this.RunGameAsync(startedEvent.GameId);
            return;
        }

        this.ShowError(started);
        await this.CleanupSoloLobbyAsync();
        Pause();
    }

    private async Task CleanupSoloLobbyAsync()
    {
        if (this.playerId is not null && this.currentLobby is not null)
        {
            await this.client.SendAsync(new LeaveLobbyRequest
            {
                PlayerId = this.playerId.Value,
                LobbyId = this.currentLobby.LobbyId,
            });
        }

        this.currentLobby = null;
        this.activeGameId = null;
        this.activeSaveId = null;
    }

    private async Task CreateLobbyAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        var selection = await this.SelectCampaignAndModsAsync();
        if (selection is null)
        {
            return;
        }

        ClearScreen();
        this.RenderPendingNotice();
        var defaultName = !string.IsNullOrWhiteSpace(selection.WorldName) ? selection.WorldName! : $"{this.displayName}'s Campaign";
        var name = AskText("Lobby name", defaultName);
        var visibilityName = Choose("Visibility", new[] { "Public", "FriendsOrInvite", "Private" });
        var visibility = visibilityName switch { "Public" => 0, "FriendsOrInvite" => 1, _ => 2 };
        var maxPlayers = AskInt("Max players (1-6)", 6, 1, 6);
        var maxSpectators = AskInt("Max spectators (0-64)", 16, 0, 64);
        var password = AskText("Password (optional)", string.Empty);
        var response = await this.client.SendAsync(new CreateLobbyRequest
        {
            PlayerId = this.playerId.Value,
            DisplayName = this.displayName ?? "Player",
            Settings = new LobbySettingsMessage
            {
                Name = name,
                Visibility = visibility,
                MaxPlayers = Math.Clamp(maxPlayers, 1, 6),
                MaxSpectators = Math.Clamp(maxSpectators, 0, 64),
                Password = string.IsNullOrWhiteSpace(password) ? null : password,
                WorldCreation = selection,
            },
        });
        if (response is LobbyStateUpdatedEvent updated)
        {
            this.currentLobby = updated.Lobby;
            await this.LobbyMenuAsync();
        }
        else
        {
            this.ShowError(response);
        }
    }

    private async Task ContinueLatestSaveAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        var listResp = await this.client.SendAsync(new ListSavesRequest { PlayerId = this.playerId.Value });
        if (listResp is not SaveListResponse saveList)
        {
            this.ShowError(listResp);
            Pause();
            return;
        }

        var latest = TuiSaveSlots.PickContinueSlot(saveList.Saves);
        if (latest is null)
        {
            this.pendingNotice = "[yellow]No saved games are available to continue.[/]";
            return;
        }

        await this.ResumeOwnedSaveAsync(latest, resumeAsLobby: false);
    }

    private async Task<bool> ResumeOwnedSaveAsync(
        SaveSlotMessage selected,
        bool resumeAsLobby,
        string[]? overrideModPackIds = null,
        bool confirmModChanges = false,
        int generationIndex = 0)
    {
        if (this.playerId is null)
        {
            return false;
        }

        var loadResp = await this.client.SendAsync(TuiSaveSlots.BuildLoadRequest(
            this.playerId.Value,
            selected.SaveId,
            resumeAsLobby,
            overrideModPackIds,
            confirmModChanges,
            generationIndex));
        if (TuiSaveSlots.IsModChangeConfirmationRequired(loadResp) && !confirmModChanges)
        {
            var modPrompt = TuiSaveSlots.BuildModChangeConfirmationMessage(
                selected,
                overrideModPackIds ?? selected.ModPackIds ?? Array.Empty<string>());
            AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(modPrompt)}[/]");
            if (!Confirm("Confirm mod changes and create automatic backup?"))
            {
                return false;
            }

            loadResp = await this.client.SendAsync(TuiSaveSlots.BuildLoadRequest(
                this.playerId.Value,
                selected.SaveId,
                resumeAsLobby,
                overrideModPackIds,
                confirmModChanges: true,
                generationIndex));
        }

        if (loadResp is LobbyStateUpdatedEvent createdLobby)
        {
            this.currentLobby = createdLobby.Lobby;
            this.pendingNotice = $"[green]Co-op Resume Lobby opened for '{Markup.Escape(selected.DisplayName)}'.[/]";
            await this.LobbyMenuAsync();
            return true;
        }

        if (loadResp is GameRestoredEvent restored)
        {
            this.activeGameId = restored.GameId;
            this.activeSaveId = restored.SaveId;
            var warnings = TuiSaveSlots.FormatLoadWarnings(restored);
            if (warnings.Length > 0)
            {
                ClearScreen();
                AnsiConsole.Write(new Rule("[yellow]Load Notices[/]").LeftJustified());
                foreach (var warning in warnings)
                {
                    AnsiConsole.MarkupLine($"[yellow]- {Markup.Escape(warning)}[/]");
                }

                Pause();
            }

            this.pendingNotice = $"[green]Resumed '{Markup.Escape(selected.DisplayName)}' in scene '{Markup.Escape(restored.SceneId ?? "unknown")}'.[/]";
            await this.RunGameAsync(restored.GameId);
            return true;
        }

        if (loadResp is SaveFailedEvent loadFailed)
        {
            AnsiConsole.MarkupLine($"[red]Load failed ({Markup.Escape(loadFailed.Code)}): {Markup.Escape(loadFailed.Message)}[/]");
            if (string.Equals(loadFailed.Code, "save_in_use", StringComparison.OrdinalIgnoreCase))
            {
                AnsiConsole.MarkupLine("[yellow]A previous client session still owns this save. Return to the main menu, wait for the local server idle timeout (or close the leftover Engine.Server process), then try Continue again.[/]");
            }

            Pause();
            return false;
        }

        this.ShowError(loadResp);
        Pause();
        return false;
    }

    private async Task LoadGameMenuAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        var filter = SaveSlotFilter.All;
        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[yellow]Load / Resume Game Save[/]").LeftJustified());
            var listResp = await this.client.SendAsync(new ListSavesRequest { PlayerId = this.playerId.Value });
            if (listResp is not SaveListResponse saveList)
            {
                this.ShowError(listResp);
                Pause();
                return;
            }

            if (saveList.Saves.Length == 0)
            {
                AnsiConsole.MarkupLine("[grey]No saved games found (you can still clean up legacy/orphaned save files).[/]");
            }

            var slots = TuiSaveSlots.FilterAndSort(saveList.Saves, filter);
            AnsiConsole.MarkupLine($"[grey]Filter: {Markup.Escape(TuiSaveSlots.FormatFilterName(filter))} ({slots.Length} of {saveList.Saves.Length} saves)[/]");
            var entries = new List<(SaveSlotMessage Slot, int GenerationIndex, string Label)>();
            foreach (var slot in slots)
            {
                entries.Add((slot, 0, TuiSaveSlots.BuildSlotLabel(slot, this.IsCurrentSave(slot))));
                if (!slot.Corrupt && slot.Generations is { Length: > 1 })
                {
                    var maxOlder = Math.Min(slot.Generations.Length - 1, 9);
                    for (var generationIndex = 1; generationIndex <= maxOlder; generationIndex++)
                    {
                        var generation = slot.Generations[generationIndex];
                        entries.Add((slot, generationIndex, TuiSaveSlots.BuildGenerationLabel(slot, generation)));
                    }
                }
            }

            var labels = entries.Select(entry => entry.Label).ToList();
            var changeFilterIndex = labels.Count;
            labels.Add($"Change Filter (current: {TuiSaveSlots.FormatFilterName(filter)})");
            var cleanupIndex = labels.Count;
            labels.Add("Clean Up Legacy/Orphaned Save Files...");
            var backIndex = labels.Count;
            labels.Add("Back");
            var pickIndex = ChooseIndex("Select a Game Save", labels, allowEscape: true);
            if (pickIndex < 0 || pickIndex == backIndex)
            {
                return;
            }

            if (pickIndex == changeFilterIndex)
            {
                var filterLabels = TuiSaveSlots.Filters.Select(TuiSaveSlots.FormatFilterName).ToList();
                var pickedFilter = Choose("Filter Saves", filterLabels);
                var filterIndex = filterLabels.IndexOf(pickedFilter);
                if (filterIndex >= 0)
                {
                    filter = TuiSaveSlots.Filters[filterIndex];
                }

                continue;
            }

            if (pickIndex == cleanupIndex)
            {
                await this.CleanUpOrphanedSavesAsync();
                continue;
            }

            var selectedEntry = entries[pickIndex];
            var selected = selectedEntry.Slot;
            var selectedGenerationIndex = selectedEntry.GenerationIndex;
            var actions = selectedGenerationIndex > 0
                ? new[] { "Resume Solo (checkpoint)", "Back" }
                : new[]
                {
                    "Resume Solo",
                    "Host Co-op Resume Lobby",
                    "Load with Mod Changes...",
                    "Duplicate Save",
                    "Rename Save...",
                    "Edit Tag...",
                    "Delete Save",
                    "Back",
                };
            var action = Choose($"Save: {selected.DisplayName}" + (selectedGenerationIndex > 0 ? $" (checkpoint #{selectedGenerationIndex + 1})" : string.Empty), actions);
            if (action == "Back")
            {
                continue;
            }

            if (action is "Resume Solo" or "Resume Solo (checkpoint)")
            {
                if (await this.ResumeOwnedSaveAsync(selected, resumeAsLobby: false, generationIndex: selectedGenerationIndex))
                {
                    return;
                }

                continue;
            }

            if (action == "Host Co-op Resume Lobby")
            {
                if (await this.ResumeOwnedSaveAsync(selected, resumeAsLobby: true))
                {
                    return;
                }

                continue;
            }

            if (action == "Load with Mod Changes...")
            {
                var campaignId = selected.CampaignId ?? TuiSaveSlots.DefaultCampaignId;
                var packsResponse = await this.client.SendAsync(new ListContentPacksRequest
                {
                    PlayerId = this.playerId.Value,
                    CompatibleWithCampaignId = campaignId,
                });
                if (packsResponse is not ListContentPacksResponse packs)
                {
                    this.ShowError(packsResponse);
                    Pause();
                    continue;
                }

                var availableMods = packs.Packs
                    .Where(pack => string.Equals(pack.Kind, "mod", StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                var modIds = PromptModLoadOrderEditor(availableMods, selected.ModPackIds ?? Array.Empty<string>());
                if (modIds is null)
                {
                    continue;
                }

                if (!await this.ValidateSelectedLoadOrderAsync(campaignId, modIds))
                {
                    Pause();
                    continue;
                }

                var modPrompt = TuiSaveSlots.BuildModChangeConfirmationMessage(selected, modIds);
                AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(modPrompt)}[/]");
                if (!Confirm("Confirm mod changes and create automatic backup?"))
                {
                    continue;
                }

                if (await this.ResumeOwnedSaveAsync(selected, resumeAsLobby: false, modIds, confirmModChanges: true))
                {
                    return;
                }

                continue;
            }

            if (action == "Duplicate Save")
            {
                var defaultName = TuiSaveSlots.BuildDuplicateDisplayName(selected.DisplayName);
                string duplicateName;
                while (true)
                {
                    var rawName = AskText("Copy display name", defaultName);
                    if (TuiInputValidation.TryValidateSaveDisplayName(rawName, out duplicateName, out var nameError))
                    {
                        break;
                    }

                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(nameError!)}[/]");
                }

                var duplicateResp = await this.client.SendAsync(new DuplicateSaveRequest
                {
                    PlayerId = this.playerId.Value,
                    SaveId = selected.SaveId,
                    DisplayName = duplicateName,
                });
                this.ShowSaveSlotOperationResult(duplicateResp);
                continue;
            }

            if (action == "Rename Save...")
            {
                string newName;
                while (true)
                {
                    var rawName = AskText("New save display name", selected.DisplayName);
                    if (TuiInputValidation.TryValidateSaveDisplayName(rawName, out newName, out var nameError))
                    {
                        break;
                    }

                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(nameError!)}[/]");
                }

                var renameResp = await this.client.SendAsync(new RenameSaveRequest
                {
                    PlayerId = this.playerId.Value,
                    SaveId = selected.SaveId,
                    DisplayName = newName,
                });
                this.ShowSaveSlotOperationResult(renameResp);
                continue;
            }

            if (action == "Edit Tag...")
            {
                string normalizedTag;
                while (true)
                {
                    var rawTag = AskText("Save tag (max 32 chars, blank clears)", selected.Tag ?? string.Empty);
                    if (TuiInputValidation.TryValidateSaveTag(rawTag, out normalizedTag, out var tagError))
                    {
                        break;
                    }

                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(tagError!)}[/]");
                }

                var tagResp = await this.client.SendAsync(new TagSaveRequest
                {
                    PlayerId = this.playerId.Value,
                    SaveId = selected.SaveId,
                    Tag = normalizedTag,
                });
                this.ShowSaveSlotOperationResult(tagResp);
                continue;
            }

            if (action == "Delete Save")
            {
                var confirm = Choose($"Permanently delete '{selected.DisplayName}'?", new[] { "No", "Yes, Delete" });
                if (confirm == "Yes, Delete")
                {
                    var delResp = await this.client.SendAsync(new DeleteSaveRequest
                    {
                        PlayerId = this.playerId.Value,
                        SaveId = selected.SaveId,
                    });
                    if (delResp is SaveFailedEvent failed)
                    {
                        AnsiConsole.MarkupLine($"[red]{Markup.Escape(failed.Message)}[/]");
                        Pause();
                    }
                }

                continue;
            }
        }
    }

    private async Task CleanUpOrphanedSavesAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        ClearScreen();
        var listResp = await this.client.SendAsync(new ListOrphanedSavesRequest { PlayerId = this.playerId.Value });
        if (listResp is not OrphanedSavesResponse orphaned)
        {
            this.ShowError(listResp);
            Pause();
            return;
        }

        if (orphaned.Files.Length == 0)
        {
            AnsiConsole.MarkupLine("[green]No legacy/orphaned save files were found.[/]");
            Pause();
            return;
        }

        AnsiConsole.Write(new Rule("[yellow]Legacy / Orphaned Save Files[/]").LeftJustified());
        AnsiConsole.MarkupLine($"[grey]Directory: {Markup.Escape(orphaned.SavesDirectory)}[/]");
        AnsiConsole.MarkupLine($"[yellow]{orphaned.Files.Length} unowned/legacy save file(s), {orphaned.TotalBytes / 1024} KB. These are hidden from the owned save list and cannot be loaded by your profile.[/]");
        foreach (var file in orphaned.Files.Take(40))
        {
            AnsiConsole.MarkupLine($"  {Markup.Escape(file)}");
        }

        if (orphaned.Files.Length > 40)
        {
            AnsiConsole.MarkupLine($"[grey]  ...and {orphaned.Files.Length - 40} more.[/]");
        }

        if (!Confirm("Permanently delete all legacy/orphaned save files listed above?"))
        {
            return;
        }

        var deleteResp = await this.client.SendAsync(new DeleteOrphanedSavesRequest
        {
            PlayerId = this.playerId.Value,
            Confirm = true,
        });
        this.ShowSaveSlotOperationResult(deleteResp);
    }

    private bool IsCurrentSave(SaveSlotMessage slot)
        => !string.IsNullOrWhiteSpace(this.activeSaveId) &&
           string.Equals(this.activeSaveId, slot.SaveId, StringComparison.OrdinalIgnoreCase);

    private void ShowSaveSlotOperationResult(object response)
    {
        if (response is SaveSlotOperationResponse operation)
        {
            var color = operation.Success ? "green" : "red";
            AnsiConsole.MarkupLine($"[{color}]{Markup.Escape(operation.Message)}[/]");
        }
        else if (response is SaveFailedEvent failed)
        {
            AnsiConsole.MarkupLine($"[red]Save operation failed ({Markup.Escape(failed.Code)}): {Markup.Escape(failed.Message)}[/]");
        }
        else
        {
            this.ShowError(response);
        }

        Pause();
    }

    private async Task CampaignsAndModsMenuAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[yellow]Campaigns & Mods[/]").LeftJustified());
            var resp = await this.client.SendAsync(new ListContentPacksRequest { PlayerId = this.playerId.Value });
            if (resp is not ListContentPacksResponse list)
            {
                this.ShowError(resp);
                Pause();
                return;
            }

            var table = new Table().AddColumn("Kind").AddColumn("ID").AddColumn("Name").AddColumn("Version").AddColumn("Source");
            foreach (var pack in list.Packs)
            {
                table.AddRow(
                    Markup.Escape(pack.Kind),
                    Markup.Escape(pack.Id),
                    Markup.Escape(pack.Name),
                    Markup.Escape(pack.Version),
                    pack.IsBuiltIn ? "Built-in" : "User");
            }

            AnsiConsole.Write(table);
            AnsiConsole.MarkupLine($"[grey]Packs Dir: {Markup.Escape(list.PacksDirectory)} | Saves Dir: {Markup.Escape(list.SavesDirectory)}[/]");

            var action = Choose("Pack Manager", new[] { "Import .3drpgpack Archive", "Export Procedural World", "Uninstall User Pack", "Back" });
            if (action == "Back")
            {
                return;
            }

            if (action == "Export Procedural World")
            {
                await this.BrowseAndExportProceduralWorldAsync();
                continue;
            }

            if (action == "Import .3drpgpack Archive")
            {
                var path = AskText("Path to .3drpgpack file", string.Empty).Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    AnsiConsole.MarkupLine("[red]File not found.[/]");
                    Pause();
                    continue;
                }

                var bytes = await File.ReadAllBytesAsync(path);
                var importResp = await this.client.SendAsync(new ImportContentPackRequest
                {
                    PlayerId = this.playerId.Value,
                    FileName = Path.GetFileName(path),
                    ArchiveBytes = bytes,
                });
                if (importResp is ImportContentPackResponse imported)
                {
                    var color = imported.Success ? "green" : "red";
                    AnsiConsole.MarkupLine($"[{color}]{Markup.Escape(imported.Message)}[/]");
                    foreach (var w in imported.Warnings)
                    {
                        AnsiConsole.MarkupLine($"  [yellow]Warning: {Markup.Escape(w)}[/]");
                    }
                }
                else
                {
                    this.ShowError(importResp);
                }

                Pause();
                continue;
            }

            var userPacks = list.Packs.Where(p => !p.IsBuiltIn).ToArray();
            if (userPacks.Length == 0)
            {
                AnsiConsole.MarkupLine("[grey]No user-installed packs to uninstall.[/]");
                Pause();
                continue;
            }

            var packNames = userPacks.Select(p => $"{p.Name} ({p.Id} v{p.Version})").Append("Cancel").ToList();
            var pick = Choose("Select User Pack to Uninstall", packNames);
            if (pick == "Cancel")
            {
                continue;
            }

            var target = userPacks[packNames.IndexOf(pick)];
            var uninstallResp = await this.client.SendAsync(new UninstallContentPackRequest
            {
                PlayerId = this.playerId.Value,
                PackId = target.Id,
                Force = false,
            });
            if (uninstallResp is UninstallContentPackResponse uninstalled)
            {
                if (!uninstalled.Success && uninstalled.Code == "pack_referenced_by_saves")
                {
                    AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(uninstalled.Message)}[/]");
                    AnsiConsole.MarkupLine($"[yellow]Referencing saves: {Markup.Escape(string.Join(", ", uninstalled.ReferencingSaveIds))}[/]");
                    var force = Choose("Uninstall anyway?", new[] { "Cancel", "Force Uninstall" });
                    if (force == "Force Uninstall")
                    {
                        var forced = await this.client.SendAsync(new UninstallContentPackRequest
                        {
                            PlayerId = this.playerId.Value,
                            PackId = target.Id,
                            Force = true,
                        });
                        if (forced is UninstallContentPackResponse fResp)
                        {
                            AnsiConsole.MarkupLine($"[{(fResp.Success ? "green" : "red")}]{Markup.Escape(fResp.Message)}[/]");
                        }
                    }
                }
                else
                {
                    AnsiConsole.MarkupLine($"[{(uninstalled.Success ? "green" : "red")}]{Markup.Escape(uninstalled.Message)}[/]");
                }

                Pause();
            }
        }
    }

    private async Task JoinLobbyAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        ClearScreen();
        var code = AskText("Lobby join code (blank to browse public lobbies)", string.Empty);
        Guid? lobbyId = null;
        if (string.IsNullOrWhiteSpace(code))
        {
            var listResponse = await this.client.SendAsync(new ListPublicLobbiesRequest { PlayerId = this.playerId.Value });
            if (listResponse is not PublicLobbyListResponse publicLobbies)
            {
                this.ShowError(listResponse);
                return;
            }

            if (publicLobbies.Lobbies.Length == 0)
            {
                this.pendingNotice = "[yellow]No public lobbies available. Let's create one.[/]";
                await this.CreateLobbyAsync();
                return;
            }

            ClearScreen();
            var lobbyChoices = publicLobbies.Lobbies
                .Select(lobby => $"{lobby.Name} ({lobby.PlayerCount}/{lobby.MaxPlayers} players)")
                .ToList();
            var lobbyDetails = publicLobbies.Lobbies
                .Select(lobby =>
                    $"Join code: {lobby.JoinCode}\n" +
                    $"Status: {(lobby.Status == 0 ? "PreGame" : lobby.Status == 1 ? "InGame" : "Closed")}\n" +
                    $"Players: {lobby.PlayerCount}/{lobby.MaxPlayers}   Spectators: {lobby.SpectatorCount}/{lobby.MaxSpectators}")
                .ToList();
            lobbyChoices.Add("Create New Lobby...");
            lobbyDetails.Add("Start a new campaign lobby instead of joining an existing one.");
            var selectedIndex = ChooseIndex("Public Lobbies", lobbyChoices, lobbyDetails);
            if (selectedIndex == publicLobbies.Lobbies.Length)
            {
                this.pendingNotice = "[yellow]Creating a new lobby.[/]";
                await this.CreateLobbyAsync();
                return;
            }

            var selected = publicLobbies.Lobbies[selectedIndex];
            lobbyId = selected.LobbyId;
            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]Join Lobby: {Markup.Escape(selected.Name)} ({Markup.Escape(selected.JoinCode)})[/]").LeftJustified());
        }

        var roleName = Choose("Role", new[] { "Player", "Spectator", "LobbyOnly" });
        var role = roleName == "Player" ? 0 : roleName == "Spectator" ? 1 : 2;
        var password = AskText("Password (optional)", string.Empty);
        var response = await this.client.SendAsync(new JoinLobbyRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = lobbyId,
            JoinCode = lobbyId is null ? code.Trim() : null,
            DisplayName = this.displayName ?? "Player",
            Role = role,
            Password = string.IsNullOrWhiteSpace(password) ? null : password,
        });
        if (response is LobbyStateUpdatedEvent updated)
        {
            this.currentLobby = updated.Lobby;
            await this.LobbyMenuAsync();
        }
        else
        {
            this.ShowError(response);
        }
    }

    private async Task LobbyMenuAsync()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        Guid? lastAutoEnteredGameId = null;
        var installedPacks = await this.GetInstalledContentPacksAsync();
        while (this.currentLobby is not null)
        {
            var lobbyRequestStarted = Stopwatch.GetTimestamp();
            var latestLobby = await this.client.SendAsync(new GetLobbyStateRequest
            {
                PlayerId = this.playerId.Value,
                LobbyId = this.currentLobby.LobbyId,
            });
            if (latestLobby is LobbyStateUpdatedEvent refreshed)
            {
                this.RecordLatencySample(lobbyRequestStarted);
                this.currentLobby = refreshed.Lobby;
                if (refreshed.Lobby.ActiveGameId is not null)
                {
                    this.activeGameId = refreshed.Lobby.ActiveGameId;
                }
            }

            var me = this.currentLobby.Members.FirstOrDefault(m => m.PlayerId == this.playerId);
            var myRole = me?.Role ?? 0;
            if (this.currentLobby.Status == 1 &&
                myRole is 0 or 1 &&
                this.activeGameId is { } autoGameId &&
                lastAutoEnteredGameId != autoGameId)
            {
                lastAutoEnteredGameId = autoGameId;
                await this.RunGameAsync(autoGameId);
                continue;
            }

            await this.RefreshPendingFriendRequestsAsync();
            ClearScreen();
            this.RenderLobby(this.currentLobby, installedPacks);
            this.RenderPendingNotice();
            var isHost = this.currentLobby.Members.Any(m => m.PlayerId == this.playerId && m.IsHost);
            var selectedPack = WorldCreationValidation.FindPack(installedPacks, this.currentLobby.Settings.WorldCreation.CampaignId);
            var canEditWorldSettings = isHost &&
                this.currentLobby.Status == 0 &&
                WorldCreationValidation.IsProceduralPack(selectedPack) &&
                string.IsNullOrWhiteSpace(this.currentLobby.Settings.ResumeSaveId);
            var canEditRuleVariants = isHost &&
                this.currentLobby.Status == 0 &&
                string.IsNullOrWhiteSpace(this.currentLobby.Settings.ResumeSaveId);
            string[] lobbyOptions;
            if (this.currentLobby.Status == 1 && this.activeGameId is not null)
            {
                lobbyOptions = myRole switch
                {
                    0 => new[] { "Enter Game", "Send Chat", "Friends", "Refresh", "Leave Lobby", "Back to Main Menu" },
                    1 => new[] { "Watch Game", "Send Chat", "Friends", "Refresh", "Leave Lobby", "Back to Main Menu" },
                    _ => new[] { "Switch to Spectator", "Send Chat", "Friends", "Refresh", "Leave Lobby", "Back to Main Menu" },
                };
            }
            else if (myRole != 0)
            {
                lobbyOptions = new[] { "Send Chat", "Friends", "Refresh", "Leave Lobby", "Back to Main Menu" };
            }
            else if (isHost)
            {
                var hostOptions = new List<string> { "Stage Vault Character", "Toggle Ready" };
                if (canEditWorldSettings)
                {
                    hostOptions.Add("Edit World Settings");
                }

                if (canEditRuleVariants)
                {
                    hostOptions.Add("Edit Rules & Variants");
                }

                hostOptions.AddRange(new[] { "Send Chat", "Friends", "Refresh", "Start Game", "Leave Lobby", "Back to Main Menu" });
                lobbyOptions = hostOptions.ToArray();
            }
            else
            {
                lobbyOptions = new[] { "Stage Vault Character", "Toggle Ready", "Send Chat", "Friends", "Refresh", "Leave Lobby", "Back to Main Menu" };
            }

            var choice = await this.ChooseLobbyActionAsync(lobbyOptions);
            if (choice is null)
            {
                continue;
            }

            switch (choice)
            {
                case "Enter Game":
                case "Watch Game":
                    if (this.activeGameId is { } activeGameId)
                    {
                        await this.RunGameAsync(activeGameId);
                    }

                    break;
                case "Switch to Spectator":
                    var roleResp = await this.client.SendAsync(new SetLobbyRoleRequest
                    {
                        PlayerId = this.playerId.Value,
                        LobbyId = this.currentLobby.LobbyId,
                        TargetPlayerId = this.playerId.Value,
                        Role = 1,
                    });
                    if (roleResp is LobbyStateUpdatedEvent switched)
                    {
                        this.currentLobby = switched.Lobby;
                        this.pendingNotice = "[green]Now watching as a Spectator.[/]";
                    }
                    else
                    {
                        this.ShowError(roleResp);
                        Pause();
                    }

                    break;
                case "Stage Vault Character":
                    await this.StageVaultCharacterAsync();
                    break;
                case "Toggle Ready":
                    await this.ToggleReadyAsync();
                    break;
                case "Edit World Settings":
                    await this.EditLobbyWorldSettingsAsync(installedPacks);
                    break;
                case "Edit Rules & Variants":
                    await this.EditLobbyRulesAsync();
                    break;
                case "Send Chat":
                    await this.SendChatAsync();
                    break;
                case "Friends":
                    await this.FriendsMenuAsync();
                    break;
                case "Refresh":
                    this.pendingNotice = "[grey]Lobby refreshed.[/]";
                    break;
                case "Start Game":
                    await this.StartGameAsync(selectedPack);
                    break;
                case "Leave Lobby":
                    await this.LeaveLobbyAsync();
                    return;
                case "Back to Main Menu":
                    return;
            }
        }
    }

    private async Task<ContentPackSummaryMessage[]> GetInstalledContentPacksAsync()
    {
        if (this.playerId is null)
        {
            return Array.Empty<ContentPackSummaryMessage>();
        }

        var response = await this.client.SendAsync(new ListContentPacksRequest { PlayerId = this.playerId.Value });
        return response is ListContentPacksResponse list
            ? list.Packs
            : Array.Empty<ContentPackSummaryMessage>();
    }

    private async Task<ContentPackSummaryMessage[]> GetCompatibleModsAsync(string campaignId)
    {
        if (this.playerId is null)
        {
            return Array.Empty<ContentPackSummaryMessage>();
        }

        var response = await this.client.SendAsync(new ListContentPacksRequest
        {
            PlayerId = this.playerId.Value,
            KindFilter = "mod",
            CompatibleWithCampaignId = campaignId,
        });
        return response is ListContentPacksResponse list
            ? list.Packs
            : Array.Empty<ContentPackSummaryMessage>();
    }

    private async Task EditLobbyRulesAsync()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        var original = this.currentLobby.Settings;
        var currentRules = LobbyRuleOptions.FromSettings(original);
        var updatedRules = this.PromptRuleVariants(currentRules);
        if (updatedRules == currentRules)
        {
            this.pendingNotice = "[grey]No rule variants changed.[/]";
            return;
        }

        var updatedSettings = new LobbySettingsMessage
        {
            Name = original.Name,
            Visibility = original.Visibility,
            MaxPlayers = original.MaxPlayers,
            MaxSpectators = original.MaxSpectators,
            Password = original.Password,
            SceneId = original.SceneId,
            MulticlassingEnabled = original.MulticlassingEnabled,
            MilestoneLeveling = original.MilestoneLeveling,
            EncumbranceVariant = original.EncumbranceVariant,
            WeightlessCoins = original.WeightlessCoins,
            WorldCreation = original.WorldCreation,
            ResumeSaveId = original.ResumeSaveId,
        };
        updatedRules.ApplyTo(updatedSettings);
        var response = await this.client.SendAsync(
            LobbySettingsBuilder.CreateUpdateRequest(this.playerId.Value, this.currentLobby.LobbyId, updatedSettings));
        if (response is LobbyStateUpdatedEvent updated)
        {
            this.currentLobby = updated.Lobby;
            this.pendingNotice = "[green]Rule variants updated.[/]";
            return;
        }

        this.ShowError(response);
        Pause();
    }

    private async Task EditLobbyWorldSettingsAsync(IReadOnlyList<ContentPackSummaryMessage> installedPacks)
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        var originalSettings = this.currentLobby.Settings;
        var pack = WorldCreationValidation.FindPack(installedPacks, originalSettings.WorldCreation.CampaignId);
        if (pack is null || !WorldCreationValidation.IsProceduralPack(pack))
        {
            return;
        }

        var originalDraft = WorldSetupDraft.FromWorldCreation(originalSettings.WorldCreation);
        var draft = WorldSetupDraft.FromWorldCreation(originalSettings.WorldCreation);
        var originalRules = LobbyRuleOptions.FromSettings(originalSettings);
        var rules = originalRules;
        while (true)
        {
            ClearScreen();
            this.RenderPendingNotice();
            AnsiConsole.Write(new Rule("[bold yellow]Edit World Settings[/]").LeftJustified());
            RenderWorldSetupSummary("World Setup (Draft)", WorldSetupSummary.Describe(draft.ToWorldCreationMessage(), pack));
            AnsiConsole.MarkupLine($"[grey]Rules: {Markup.Escape(rules.Describe())}[/]");
            var action = Choose(
                "Edit World Settings",
                new[]
                {
                    "Edit Preset",
                    "Edit Theme",
                    "Edit Seed",
                    "Edit World Name",
                    "Edit World Size",
                    "Edit Generation Options",
                    "Edit Mods",
                    "Edit Rules & Variants",
                    "Save Changes",
                    "Cancel",
                });
            switch (action)
            {
                case "Edit Rules & Variants":
                    rules = this.PromptRuleVariants(rules);
                    continue;
                case "Edit Preset":
                    PromptPresetSelection(draft, pack);
                    break;
                case "Edit Theme":
                    PromptThemeSelection(draft, pack);
                    break;
                case "Edit Seed":
                    PromptSeed(draft);
                    break;
                case "Edit World Name":
                    PromptWorldName(draft);
                    break;
                case "Edit World Size":
                    PromptWorldSize(draft);
                    break;
                case "Edit Generation Options":
                    EditGenerationOptionsInteractive(draft.Options, draft.WorldSize);
                    break;
                case "Edit Mods":
                    var availableMods = await this.GetCompatibleModsAsync(pack.Id);
                    var editedModIds = PromptModLoadOrderEditor(availableMods, draft.ModPackIds);
                    if (editedModIds is not null)
                    {
                        draft.ModPackIds = editedModIds;
                    }

                    break;
                case "Save Changes":
                    if (draft.HasSameSetup(originalDraft) && rules == originalRules)
                    {
                        this.pendingNotice = "[grey]No world settings changed.[/]";
                        return;
                    }

                    if (!await this.ValidateSelectedLoadOrderAsync(pack.Id, draft.ModPackIds ?? Array.Empty<string>()))
                    {
                        Pause();
                        continue;
                    }

                    if (!draft.HasSameSetup(originalDraft))
                    {
                        draft.StartingSiteId = null;
                    }

                    var updatedSettings = LobbySettingsBuilder.ApplyWorldSetup(originalSettings, draft);
                    rules.ApplyTo(updatedSettings);
                    var request = LobbySettingsBuilder.CreateUpdateRequest(
                        this.playerId.Value,
                        this.currentLobby.LobbyId,
                        updatedSettings);
                    var response = await this.client.SendAsync(request);
                    if (response is LobbyStateUpdatedEvent updated)
                    {
                        this.currentLobby = updated.Lobby;
                        this.pendingNotice = "[green]World settings updated.[/]";
                        return;
                    }

                    if (response is LobbyErrorEvent)
                    {
                        this.ShowError(response);
                        Pause();
                        continue;
                    }

                    this.ShowError(response);
                    Pause();
                    break;
                case "Cancel":
                    return;
            }
        }
    }

    private static void RenderWorldSetupSummary(string title, IReadOnlyList<WorldSetupSummaryLine> lines)
    {
        var table = new Table()
            .Title($"[yellow]{Markup.Escape(title)}[/]")
            .AddColumn("Field")
            .AddColumn("Value");
        foreach (var line in lines)
        {
            table.AddRow(Markup.Escape(line.Label), Markup.Escape(line.Value));
        }

        AnsiConsole.Write(table);
    }

    private async Task StageVaultCharacterAsync()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        var list = await this.client.SendAsync(new ListVaultCharactersRequest { PlayerId = this.playerId.Value });
        if (list is not VaultListResponse vaultResponse)
        {
            this.ShowError(list);
            return;
        }

        if (vaultResponse.Characters.Length == 0)
        {
            this.pendingNotice = "[yellow]Vault is empty. Create a character first.[/]";
            return;
        }

        var selected = this.PromptVaultCharacter(vaultResponse.Characters, "Choose vault character to stage");
        var resolvedCharacterId = await this.ResolveVaultUsageAsync(selected);
        if (resolvedCharacterId is null)
        {
            return;
        }

        var response = await this.client.SendAsync(new AssignLobbyCharacterRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
            TargetPlayerId = this.playerId.Value,
            CharacterId = resolvedCharacterId.Value,
        });
        if (response is LobbyStateUpdatedEvent updated)
        {
            this.currentLobby = updated.Lobby;
        }
        else if (response is LobbyErrorEvent err && string.Equals(err.Code, "character_incomplete", StringComparison.Ordinal))
        {
            AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(err.Message)}[/]");
            if (Confirm($"Repair {selected.Name} now?"))
            {
                var repaired = await this.RepairVaultCharacterAsync(resolvedCharacterId.Value);
                if (repaired)
                {
                    var retry = await this.client.SendAsync(new AssignLobbyCharacterRequest
                    {
                        PlayerId = this.playerId.Value,
                        LobbyId = this.currentLobby.LobbyId,
                        TargetPlayerId = this.playerId.Value,
                        CharacterId = resolvedCharacterId.Value,
                    });
                    if (retry is LobbyStateUpdatedEvent retryUpdated)
                    {
                        this.currentLobby = retryUpdated.Lobby;
                    }
                    else
                    {
                        this.ShowError(retry);
                    }
                }
            }
        }
        else
        {
            this.ShowError(response);
        }
    }

    private async Task ToggleReadyAsync()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        var member = this.currentLobby.Members.FirstOrDefault(m => m.PlayerId == this.playerId);
        var response = await this.client.SendAsync(new SetLobbyReadyRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
            Ready = !(member?.IsReady ?? false),
        });
        if (response is LobbyStateUpdatedEvent updated)
        {
            this.currentLobby = updated.Lobby;
        }
        else
        {
            this.ShowError(response);
        }
    }

    private async Task SendChatAsync()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        var text = AskText("Chat message (blank to cancel):");
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var response = await this.client.SendAsync(new LobbyChatRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
            Channel = 0,
            Text = text.Trim(),
        });
        if (response is not LobbyChatMessageEvent)
        {
            this.ShowError(response);
        }
    }

    private async Task<string?> ChooseLobbyActionAsync(IReadOnlyList<string> options)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected || this.playerId is null || this.currentLobby is null)
        {
            if (this.currentLobby is not null)
            {
                RenderLobbyChatBox(this.currentLobby);
            }

            return Choose("Lobby", options);
        }

        AnsiConsole.MarkupLine("[cyan]Lobby Actions[/] [grey](live updates enabled)[/]");
        var listTop = Console.CursorTop;
        var windowHeight = GetConsoleWindowHeight();
        if (listTop + options.Count + 2 >= windowHeight)
        {
            AnsiConsole.Clear();
            AnsiConsole.MarkupLine("[cyan]Lobby Actions[/] [grey](live updates enabled)[/]");
            listTop = Console.CursorTop;
            windowHeight = GetConsoleWindowHeight();
        }

        var state = new ChoiceSelection(options.Count);
        var width = GetConsoleWidth();
        var hintTop = listTop + options.Count;
        var chatTop = hintTop + 1;
        var chatMaxBodyLines = Math.Min(LobbyChatVisibleLines, Math.Max(0, windowHeight - chatTop - 3));

        var hiddenCursor = false;
        try
        {
            Console.CursorVisible = false;
            hiddenCursor = true;
        }
        catch (IOException)
        {
        }

        try
        {
            while (true)
            {
                width = GetConsoleWidth();
                for (var row = 0; row < options.Count; row++)
                {
                    var selected = row == state.SelectedIndex;
                    var prefix = selected ? "> " : "  ";
                    var line = FitLine($"{prefix}{row + 1}. {options[row]}", width);
                    Console.SetCursorPosition(0, listTop + row);
                    if (selected)
                    {
                        Console.BackgroundColor = ConsoleColor.DarkYellow;
                        Console.ForegroundColor = ConsoleColor.Black;
                        Console.Write(line);
                        Console.ResetColor();
                    }
                    else
                    {
                        Console.Write(line);
                    }
                }

                Console.SetCursorPosition(0, hintTop);
                Console.Write(FitLine($"Select 1-{options.Count} (Up/Down then Enter, or type number): {state.DigitBuffer}", width));

                if (chatMaxBodyLines > 0)
                {
                    var innerWidth = Math.Max(10, width - 4);
                    var totalChat = this.currentLobby.RecentChat.Length;
                    var headerLabel = totalChat > chatMaxBodyLines
                        ? $" LOBBY CHAT (latest {chatMaxBodyLines} of {totalChat}) "
                        : " LOBBY CHAT ";
                    var topBarFill = Math.Max(0, width - 2 - headerLabel.Length);
                    var topBorder = $"┌{headerLabel}{new string('─', topBarFill)}┐";
                    var botBorder = $"└{new string('─', Math.Max(0, width - 2))}┘";
                    Console.SetCursorPosition(0, chatTop);
                    Console.ForegroundColor = TuiTheme.HighContrastActive ? ConsoleColor.White : ConsoleColor.DarkGray;
                    Console.Write(FitLine(topBorder, width));
                    Console.ResetColor();

                    var visibleMsgs = this.currentLobby.RecentChat.TakeLast(chatMaxBodyLines).ToArray();
                    for (var r = 0; r < chatMaxBodyLines; r++)
                    {
                        string content;
                        if (visibleMsgs.Length == 0 && r == 0)
                        {
                            content = "No chat messages yet. Choose \"Send Chat\" to message the lobby.";
                        }
                        else if (r < visibleMsgs.Length)
                        {
                            var msg = visibleMsgs[r];
                            var time = msg.TimestampUtcTicks > 0
                                ? new DateTime(msg.TimestampUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)
                                : "--:--";
                            var channelTag = msg.Channel switch
                            {
                                1 => "[Observer] ",
                                2 => "[Party] ",
                                _ => string.Empty,
                            };
                            content = $"{time} {channelTag}{msg.SenderName}: {msg.Text}";
                        }
                        else
                        {
                            content = string.Empty;
                        }

                        Console.SetCursorPosition(0, chatTop + 1 + r);
                        Console.Write(FitLine($"│ {FitCell(content, innerWidth)} │", width));
                    }

                    Console.SetCursorPosition(0, chatTop + 1 + chatMaxBodyLines);
                    Console.ForegroundColor = TuiTheme.HighContrastActive ? ConsoleColor.White : ConsoleColor.DarkGray;
                    Console.Write(FitLine(botBorder, width));
                    Console.ResetColor();
                }

                while (!Console.KeyAvailable)
                {
                    if (this.DrainLobbyPushUpdates())
                    {
                        return null;
                    }

                    await Task.Delay(50);
                }

                var key = Console.ReadKey(intercept: true);
                switch (key.Key)
                {
                    case ConsoleKey.UpArrow:
                        state.MovePrevious();
                        break;
                    case ConsoleKey.DownArrow:
                        state.MoveNext();
                        break;
                    case ConsoleKey.Home:
                        state.MoveFirst();
                        break;
                    case ConsoleKey.End:
                        state.MoveLast();
                        break;
                    case ConsoleKey.Backspace:
                        state.Backspace();
                        break;
                    case ConsoleKey.Enter:
                        var clearRow = chatMaxBodyLines > 0 ? chatTop + 2 + chatMaxBodyLines : hintTop;
                        if (clearRow < windowHeight)
                        {
                            Console.SetCursorPosition(0, clearRow);
                        }

                        return options[state.SelectedIndex];
                    default:
                        if (key.KeyChar is >= '0' and <= '9')
                        {
                            state.AppendDigit(key.KeyChar);
                        }

                        break;
                }
            }
        }
        finally
        {
            Console.ResetColor();
            if (hiddenCursor)
            {
                try
                {
                    Console.CursorVisible = true;
                }
                catch (IOException)
                {
                }
            }
        }
    }

    private static void RenderLobbyChatBox(LobbyStateMessage lobby)
    {
        var chatLines = new List<string>();
        if (lobby.RecentChat.Length == 0)
        {
            chatLines.Add("[grey]No chat messages yet. Select \"Send Chat\" to message the lobby.[/]");
        }
        else
        {
            foreach (var msg in lobby.RecentChat.TakeLast(LobbyChatVisibleLines))
            {
                var time = msg.TimestampUtcTicks > 0
                    ? new DateTime(msg.TimestampUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture)
                    : "--:--";
                var channelTag = msg.Channel switch
                {
                    1 => "[Observer] ",
                    2 => "[Party] ",
                    _ => string.Empty,
                };
                chatLines.Add($"[grey]{time}[/] [cyan]{Markup.Escape(channelTag)}{Markup.Escape(msg.SenderName)}:[/] {Markup.Escape(msg.Text)}");
            }
        }

        AnsiConsole.Write(new Panel(string.Join('\n', chatLines))
        {
            Header = new PanelHeader("LOBBY CHAT"),
            Border = BoxBorder.Rounded,
            Expand = true,
        });
    }

    private bool DrainLobbyPushUpdates()
    {
        var changed = false;
        while (this.client.TryDequeuePush(out var pushed))
        {
            switch (pushed)
            {
                case LobbyStartedEvent started when this.currentLobby is not null && started.Lobby.LobbyId == this.currentLobby.LobbyId:
                    this.currentLobby = started.Lobby;
                    this.activeGameId = started.GameId;
                    this.activeSaveId = started.SaveId;
                    changed = true;
                    break;
                case LobbyStateUpdatedEvent updated when this.currentLobby is not null && updated.Lobby.LobbyId == this.currentLobby.LobbyId:
                    this.currentLobby = updated.Lobby;
                    if (updated.Lobby.ActiveGameId is not null)
                    {
                        this.activeGameId = updated.Lobby.ActiveGameId;
                    }

                    changed = true;
                    break;
                case LobbyClosedEvent closed when this.currentLobby is not null && closed.LobbyId == this.currentLobby.LobbyId:
                    this.currentLobby = null;
                    this.activeGameId = null;
                    this.activeSaveId = null;
                    this.pendingNotice = "[yellow]Lobby was closed by the host.[/]";
                    changed = true;
                    break;
            }
        }

        return changed;
    }

    private async Task StartGameAsync(ContentPackSummaryMessage? selectedPack = null)
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        if (this.IsCurrentUserHost() &&
            this.currentLobby.Status == 0 &&
            string.IsNullOrWhiteSpace(this.currentLobby.Settings.ResumeSaveId) &&
            WorldCreationValidation.IsProceduralPack(selectedPack))
        {
            var existingWorld = this.currentLobby.Settings.WorldCreation;
            var selectedWorld = await this.PromptStartingSiteSelectionAsync(existingWorld);
            if (selectedWorld is null)
            {
                return;
            }

            if (!string.Equals(selectedWorld.StartingSiteId, existingWorld.StartingSiteId, StringComparison.OrdinalIgnoreCase) ||
                selectedWorld.WorldSeed != existingWorld.WorldSeed)
            {
                var updatedSettings = LobbySettingsBuilder.WithWorldCreation(this.currentLobby.Settings, selectedWorld);
                var updateResponse = await this.client.SendAsync(
                    LobbySettingsBuilder.CreateUpdateRequest(this.playerId.Value, this.currentLobby.LobbyId, updatedSettings));
                if (updateResponse is LobbyStateUpdatedEvent updated)
                {
                    this.currentLobby = updated.Lobby;
                }
                else
                {
                    this.ShowError(updateResponse);
                    Pause();
                    return;
                }
            }
        }

        var activeIds = this.currentLobby.Members
            .Where(m => m.Role == 0 && m.StagedCharacterId is not null)
            .Select(m => m.StagedCharacterId!.Value)
            .ToArray();
        var response = await this.client.SendAsync(new StartLobbyRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
            ActivePartyCharacterIds = activeIds,
        });
        if (response is LobbyStartedEvent started)
        {
            this.currentLobby = started.Lobby;
            this.activeGameId = started.GameId;
            this.activeSaveId = started.SaveId;
            await this.RunGameAsync(started.GameId);
        }
        else
        {
            this.ShowError(response);
        }
    }

    private async Task RunGameAsync(Guid gameId)
    {
        if (this.playerId is null)
        {
            return;
        }

        if (this.IsCurrentUserSpectator())
        {
            await this.RunObserverGameAsync(gameId);
            return;
        }

        this.overlandController.Reset();
        this.overlandMap = null;
        this.runDiagnostics = null;
        this.runDiagnosticsStamp = null;
        this.showInspectorOverlay = false;
        this.lastConsoleWidth = GetConsoleWidth();
        this.lastConsoleHeight = GetConsoleWindowHeight();
        this.lastObservedSceneKey = null;
        this.transitionNotice = null;
        this.saveStatus.Reset();
        this.ResetSessionCommunicationState();
        var initial = await this.client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            ProjectionMode = SceneProjectionMode.LayerSlice2D,
        });
        if (initial is not GameSnapshotResponse snapshot)
        {
            if (initial is LobbyErrorEvent initialError &&
                initialError.Code == "game_not_found" &&
                this.activeGameId == gameId)
            {
                this.activeGameId = null;
                this.activeSaveId = null;
            }

            this.ShowError(initial);
            return;
        }

        if (snapshot.ViewMode == GameViewMode.Overland)
        {
            await this.EnsureOverlandMapAsync(gameId);
        }

        await this.LoadChatHistoryAsync(gameId);
        if (!this.settings.GameplayHintSeen)
        {
            this.ShowOnboardingPanel("FIRST TIME IN GAME", TuiOnboardingText.BuildGameplayHintLines(this.keyBindings));
            this.settings.GameplayHintSeen = true;
            this.PersistSettings();
        }

        if (snapshot.IsTutorialCampaign && !this.settings.TutorialBriefingSeen)
        {
            this.ShowOnboardingPanel("TUTORIAL CAMPAIGN", TuiOnboardingText.BuildTutorialBriefingLines(this.keyBindings, snapshot.TrackedQuest));
            this.settings.TutorialBriefingSeen = true;
            this.PersistSettings();
        }

        var log = new List<string>();
        var syncedSharedCount = 0;
        SyncSharedLog(log, snapshot, ref syncedSharedCount);
        var logScroll = 0;
        Guid? combatTargetId = null;
        GameCharacterDetailResponse? hotbarDetail = null;
        while (true)
        {
            SyncSharedLog(log, snapshot, ref syncedSharedCount);
            if (TuiDisplayPolicy.IsTooSmall(GetConsoleWidth(), GetConsoleWindowHeight()))
            {
                ClearScreen();
                AnsiConsole.Write(new Panel(Markup.Escape(TuiDisplayPolicy.BuildTooSmallNotice(GetConsoleWidth(), GetConsoleWindowHeight())))
                {
                    Header = new PanelHeader("RESIZE TERMINAL"),
                    Border = BoxBorder.Rounded,
                    BorderStyle = TuiTheme.BorderStyle(this.settings.HighContrast, Color.Yellow),
                    Expand = true,
                });
                await Task.Delay(200);
                continue;
            }
            if (snapshot.ViewMode == GameViewMode.Overland && this.overlandMap is null)
            {
                await this.EnsureOverlandMapAsync(gameId);
            }

            if (snapshot.ViewMode == GameViewMode.LocalScene &&
                this.playerId is { } slicePlayerId &&
                LocalScenePresenter.GetFocusMember(snapshot, slicePlayerId) is { } sliceFocus &&
                sliceFocus.Z != snapshot.ActiveZ)
            {
                var slicedResponse = await this.client.SendAsync(new GetGameSnapshotRequest
                {
                    PlayerId = slicePlayerId,
                    GameId = gameId,
                    ProjectionMode = SceneProjectionMode.LayerSlice2D,
                    ActiveZ = sliceFocus.Z,
                });
                if (slicedResponse is GameSnapshotResponse sliced)
                {
                    snapshot = sliced;
                }
            }

            if (snapshot.ViewMode != GameViewMode.Overland && HotbarRules.HasAnyAssignments(this.settings))
            {
                var hotbarDetailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
                {
                    PlayerId = this.playerId!.Value,
                    GameId = gameId,
                });
                if (hotbarDetailResponse is GameCharacterDetailResponse refreshedHotbarDetail)
                {
                    hotbarDetail = refreshedHotbarDetail;
                }
            }
            else if (snapshot.ViewMode == GameViewMode.Overland)
            {
                hotbarDetail = null;
            }

            var inCombat = snapshot.InCombat && snapshot.Combat is not null;
            var enemies = snapshot.Combat?.Combatants
                .Where(c => !c.IsPlayerCharacter && !c.IsDead && c.Hp > 0)
                .ToArray() ?? Array.Empty<GameCombatantSnapshotMessage>();
            if (enemies.Length == 0)
            {
                combatTargetId = null;
            }
            else if (combatTargetId is null || enemies.All(enemy => enemy.Id != combatTargetId))
            {
                combatTargetId = enemies[0].Id;
            }

            this.UpdatePresentationFeedback(snapshot, log);
            await this.RefreshRunDiagnosticsIfNeededAsync(gameId, snapshot);
            ClearScreen();
            try
            {
                this.RenderGameDashboard(snapshot, log, logScroll, combatTargetId, hotbarDetail);
            }
            catch (Exception renderEx) when (renderEx is InvalidOperationException or ArgumentException or FormatException)
            {
                log.Add($"Display error: {renderEx.Message}");
                Console.Clear();
                AnsiConsole.WriteLine($"Display error: {renderEx.Message}");
                AnsiConsole.WriteLine("The game session is still active. Press Enter to retry rendering.");
                Console.ReadLine();
                continue;
            }

            if (await this.TryHandlePendingCombatReactionAsync(gameId, snapshot, next => snapshot = next, log))
            {
                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            if (!inCombat && snapshot.PartyAllIncapacitated)
            {
                if (snapshot.PartyDefeated)
                {
                    if (this.IsCurrentUserHost())
                    {
                        await this.HandleHostPartyDefeatAsync(gameId, snapshot, log);
                        return;
                    }

                    var nonHostResult = await this.HandleNonHostPartyDefeatAsync(gameId, snapshot, log);
                    if (nonHostResult.UpdatedSnapshot is not null)
                    {
                        snapshot = nonHostResult.UpdatedSnapshot;
                        continue;
                    }

                    return;
                }

                var stableResult = await this.HandleAllIncapacitatedStableAsync(gameId, snapshot, log);
                if (stableResult.Snapshot is not null)
                {
                    snapshot = stableResult.Snapshot;
                    continue;
                }

                if (stableResult.LeftGame)
                {
                    return;
                }

                continue;
            }

            var polled = await this.ReadGameKeyOrPollAsync(gameId, snapshot, log);
            if (polled.UpdatedSnapshot is not null)
            {
                snapshot = polled.UpdatedSnapshot;
                SyncSharedLog(log, snapshot, ref syncedSharedCount);
                logScroll = 0;
                continue;
            }

            if (polled.RefreshRequested || polled.Key is not { } key)
            {
                continue;
            }

            var keyContext = snapshot.ViewMode == GameViewMode.Overland
                ? KeyContext.Overland
                : inCombat ? KeyContext.Combat : KeyContext.LocalScene;
            var boundAction = this.keyBindings.MatchAction(key, keyContext);
            if (boundAction is null && TryResolveKeypadMoveAction(key.Key, out var keypadAction))
            {
                boundAction = keypadAction;
            }

            var helpContext = snapshot.ViewMode == GameViewMode.Overland
                ? TuiHelpContext.Overland
                : inCombat ? TuiHelpContext.Combat : TuiHelpContext.LocalScene;
            if (key.Key == ConsoleKey.F1 || boundAction == KeyActions.Help)
            {
                this.ShowHelpOverlay(helpContext);
                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            if (boundAction == KeyActions.ToggleInspector)
            {
                this.showInspectorOverlay = !this.showInspectorOverlay;
                if (this.showInspectorOverlay)
                {
                    this.runDiagnostics = null;
                    this.runDiagnosticsStamp = null;
                    await this.RefreshRunDiagnosticsIfNeededAsync(gameId, snapshot);
                    ClearScreen();
                    this.RenderInspectorOverlay(snapshot);
                    log.Add("Inspector overlay: on.");
                    var inspectorKey = Console.ReadKey(intercept: true);
                    if (inspectorKey.Key == ConsoleKey.F1)
                    {
                        this.ShowHelpOverlay(helpContext);
                    }

                    this.showInspectorOverlay = false;
                    log.Add("Inspector overlay: off.");
                }
                else
                {
                    log.Add("Inspector overlay: off.");
                }

                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            if (key.Key == ConsoleKey.Escape || boundAction == KeyActions.Pause)
            {
                var pauseResult = await this.PauseMenuAsync(gameId, log, helpContext, isObserver: false, snapshot.ActiveServices.Length);
                if (pauseResult == PauseMenuResult.Leave)
                {
                    return;
                }

                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            if (boundAction == KeyActions.OpenChat)
            {
                await this.OpenGameChatAsync(gameId, snapshot, next => snapshot = next, log);
                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            if (snapshot.PendingSharedTimeAction is { } pendingAction)
            {
                if (key.Key is ConsoleKey.Y or ConsoleKey.N)
                {
                    var eligible = pendingAction.Voters.Any(voter => voter.PlayerId == this.playerId.Value);
                    if (!eligible)
                    {
                        log.Add("You are not eligible to vote on this proposal.");
                    }
                    else
                    {
                        var approve = key.Key == ConsoleKey.Y;
                        RestCharacterChoiceMessage[]? voteChoices = null;
                        if (approve && pendingAction.Kind is "short_rest" or "long_rest")
                        {
                            var voterMembers = snapshot.ActiveParty
                                .Where(member => member.OwnerId == this.playerId.Value && !member.IsDead && member.CurrentHp > 0)
                                .ToArray();
                            if (voterMembers.Length > 0)
                            {
                                if (pendingAction.Kind == "short_rest")
                                {
                                    var selections = await this.PromptShortRestSelectionsAsync(
                                        gameId,
                                        snapshot,
                                        voterMembers,
                                        includeConfirmation: false,
                                        coopVote: false,
                                        log);
                                    if (selections is null)
                                    {
                                        log.Add("Vote cancelled.");
                                        logScroll = 0;
                                        TrimGameLog(log);
                                        continue;
                                    }

                                    voteChoices = selections
                                        .Select(selection => new RestCharacterChoiceMessage
                                        {
                                            CharacterId = selection.Member.CharacterId,
                                            HitDiceToSpend = selection.Dice,
                                        })
                                        .ToArray();
                                }
                                else
                                {
                                    var longChoices = await this.PromptLongRestPersonalChoicesAsync(
                                        gameId,
                                        snapshot,
                                        voterMembers,
                                        showFullConfirmation: false,
                                        coopVote: false,
                                        log);
                                    if (longChoices is null)
                                    {
                                        log.Add("Vote cancelled.");
                                        logScroll = 0;
                                        TrimGameLog(log);
                                        continue;
                                    }

                                    voteChoices = longChoices.ToArray();
                                }
                            }
                        }

                        var voteResponse = await this.client.SendAsync(new VoteSharedTimeActionRequest
                        {
                            PlayerId = this.playerId.Value,
                            GameId = gameId,
                            ActionId = pendingAction.ActionId,
                            Approve = approve,
                            CharacterChoices = voteChoices,
                        });
                        if (voteResponse is GameActionResponse voteAction)
                        {
                            snapshot = voteAction.Snapshot;
                            log.Add(voteAction.Message);
                        }
                        else
                        {
                            log.Add(FormatGameError(voteResponse));
                        }
                    }
                }
                else if (key.Key == ConsoleKey.C && pendingAction.InitiatorPlayerId == this.playerId.Value)
                {
                    var cancelResponse = await this.client.SendAsync(new CancelSharedTimeActionRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        ActionId = pendingAction.ActionId,
                    });
                    if (cancelResponse is GameActionResponse cancelAction)
                    {
                        snapshot = cancelAction.Snapshot;
                        log.Add(cancelAction.Message);
                    }
                    else
                    {
                        log.Add(FormatGameError(cancelResponse));
                    }
                }

                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            if (!inCombat && key.Key == ConsoleKey.Enter && snapshot.PendingTravel is not null && snapshot.ViewMode == GameViewMode.LocalScene)
            {
                snapshot = await this.ExecuteOverlandActionAsync(
                    this.overlandController.BuildContinueTravelRequest(this.playerId.Value, gameId),
                    snapshot,
                    log);
                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            if (snapshot.ViewMode == GameViewMode.Overland)
            {
                if (boundAction == KeyActions.Export)
                {
                    await this.PromptExportProceduralWorldAsync(
                        gameId,
                        null,
                        "Active Game Session",
                        $"Game {gameId}",
                        log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                }

                if (boundAction == KeyActions.Rest)
                {
                    var overlandRest = await this.HandleRestCommandAsync(gameId, snapshot, log);
                    if (overlandRest is not null)
                    {
                        snapshot = overlandRest;
                    }

                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                }

                var overlandAction = ResolveOverlandAction(boundAction, key);
                switch (overlandAction.Kind)
                {
                    case OverlandKeyActionKind.Explore:
                        snapshot = await this.ExecuteOverlandActionAsync(
                            this.overlandController.BuildExploreRequest(this.playerId.Value, gameId, overlandAction.Dx, overlandAction.Dy),
                            snapshot,
                            log);
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.Travel:
                        await this.PromptOverlandTravelAsync(gameId, snapshot, next => snapshot = next, log);
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.EnterSite:
                        await this.EnterOverlandSiteAsync(gameId, snapshot, next => snapshot = next, log);
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.DropIn:
                        await this.EnsureOverlandMapAsync(gameId);
                        snapshot = await this.ExecuteOverlandActionAsync(
                            this.overlandController.BuildDropInRequest(this.playerId.Value, gameId, this.overlandMap),
                            snapshot,
                            log);
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.Rest:
                        var overlandRestAction = await this.HandleRestCommandAsync(gameId, snapshot, log);
                        if (overlandRestAction is not null)
                        {
                            snapshot = overlandRestAction;
                        }

                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.CyclePace:
                        var pace = this.overlandController.CyclePace();
                        log.Add($"Travel pace: {OverlandPlayController.FormatPace(pace)}.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.CycleRenderer:
                        this.CycleMapRenderMode(log);
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.CycleView:
                        var viewMode = this.overlandController.CycleViewMode();
                        log.Add($"Overland map view: {OverlandPlayController.FormatViewMode(viewMode)}.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.ContinueTravel:
                        if (snapshot.PendingTravel is null && this.overlandMap?.PendingTravel is null)
                        {
                            log.Add("There is no interrupted travel to continue.");
                        }
                        else
                        {
                            snapshot = await this.ExecuteOverlandActionAsync(
                                this.overlandController.BuildContinueTravelRequest(this.playerId.Value, gameId),
                                snapshot,
                                log);
                        }

                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.Journal:
                        await this.ShowQuestJournalAsync(gameId, snapshot, next => snapshot = next, log);
                        continue;
                    case OverlandKeyActionKind.Factions:
                        await this.ShowFactionsAndLawAsync(gameId);
                        continue;
                    case OverlandKeyActionKind.Save:
                        await this.PromptSaveGameAsync(gameId, log);
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.CharacterSheet:
                        var overlandDetail = await this.client.SendAsync(new GetCharacterDetailRequest
                        {
                            PlayerId = this.playerId.Value,
                            GameId = gameId,
                        });
                        if (overlandDetail is GameCharacterDetailResponse overlandCharacter)
                        {
                            this.ShowCharacterSheet(overlandCharacter);
                            Pause();
                        }
                        else
                        {
                            log.Add(FormatGameError(overlandDetail));
                            logScroll = 0;
                        }

                        TrimGameLog(log);
                        continue;
                    case OverlandKeyActionKind.Inventory:
                        snapshot = await this.ShowInventoryAsync(gameId) ?? snapshot;
                        continue;
                }

                if (key.Key == ConsoleKey.PageUp)
                {
                    logScroll = Math.Min(Math.Max(0, log.Count - GameLogVisibleLines), logScroll + GameLogVisibleLines);
                    continue;
                }

                if (key.Key == ConsoleKey.PageDown)
                {
                    logScroll = Math.Max(0, logScroll - GameLogVisibleLines);
                    continue;
                }

                if (key.Key == ConsoleKey.Home)
                {
                    logScroll = Math.Max(0, log.Count - GameLogVisibleLines);
                    continue;
                }

                if (key.Key == ConsoleKey.End)
                {
                    logScroll = 0;
                }

                continue;
            }

            if (HotbarRules.TryGetDigitSlot(key, out var hotbarSlotIndex))
            {
                await this.TriggerHotbarSlotAsync(
                    gameId,
                    snapshot,
                    hotbarSlotIndex,
                    combatTargetId,
                    next => snapshot = next,
                    log);
                logScroll = 0;
                TrimGameLog(log);
                continue;
            }

            var dx = 0;
            var dy = 0;
            if (boundAction is null && key.Key == ConsoleKey.Enter && inCombat)
            {
                boundAction = KeyActions.Attack;
            }

            if (boundAction is null)
            {
                boundAction = key.Key switch
                {
                    ConsoleKey.UpArrow => KeyActions.MoveUp,
                    ConsoleKey.DownArrow => KeyActions.MoveDown,
                    ConsoleKey.LeftArrow => KeyActions.MoveLeft,
                    ConsoleKey.RightArrow => KeyActions.MoveRight,
                    _ => null,
                };
            }

            if (boundAction is null)
            {
                if (key.Key == ConsoleKey.PageUp)
                {
                    logScroll = Math.Min(Math.Max(0, log.Count - GameLogVisibleLines), logScroll + GameLogVisibleLines);
                    continue;
                }

                if (key.Key == ConsoleKey.PageDown)
                {
                    logScroll = Math.Max(0, logScroll - GameLogVisibleLines);
                    continue;
                }

                if (key.Key == ConsoleKey.Home)
                {
                    logScroll = Math.Max(0, log.Count - GameLogVisibleLines);
                    continue;
                }

                if (key.Key == ConsoleKey.End)
                {
                    logScroll = 0;
                    continue;
                }
            }

            switch (boundAction)
            {
                case KeyActions.Attack:
                    if (!inCombat || combatTargetId is null)
                    {
                        continue;
                    }

                    var attackOptions = await this.PromptAttackOptionsAsync(gameId);
                    var attack = await this.client.SendAsync(new CombatAttackRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        TargetId = combatTargetId.Value,
                        OnHitOptions = attackOptions.OnHitOptions,
                        OptionDamageType = attackOptions.OptionDamageType,
                    });
                    if (attack is GameActionResponse attackAction)
                    {
                        snapshot = attackAction.Snapshot;
                        log.Add(attackAction.Message);
                    }
                    else
                    {
                        log.Add(FormatGameError(attack));
                    }

                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.CycleTarget:
                    if (inCombat && enemies.Length > 0)
                    {
                        var currentIndex = Array.FindIndex(enemies, enemy => enemy.Id == combatTargetId);
                        var nextIndex = (currentIndex + 1) % enemies.Length;
                        combatTargetId = enemies[nextIndex].Id;
                        log.Add(enemies.Length == 1
                            ? $"Only one target available: {enemies[0].Name}."
                            : $"Target: {enemies[nextIndex].Name} ({nextIndex + 1}/{enemies.Length}).");
                        logScroll = 0;
                        TrimGameLog(log);
                    }

                    continue;
                case KeyActions.MoveUp:
                    dy = -1;
                    break;
                case KeyActions.MoveDown:
                    dy = 1;
                    break;
                case KeyActions.MoveLeft:
                    dx = -1;
                    break;
                case KeyActions.MoveRight:
                    dx = 1;
                    break;
                case KeyActions.MoveUpLeft:
                    dx = -1;
                    dy = -1;
                    break;
                case KeyActions.MoveUpRight:
                    dx = 1;
                    dy = -1;
                    break;
                case KeyActions.MoveDownLeft:
                    dx = -1;
                    dy = 1;
                    break;
                case KeyActions.MoveDownRight:
                    dx = 1;
                    dy = 1;
                    break;
                case KeyActions.CombatAction:
                    if (!inCombat)
                    {
                        continue;
                    }

                    await this.HandleCombatSpecialActionAsync(gameId, snapshot, combatTargetId, log, updated =>
                    {
                        snapshot = updated;
                        logScroll = 0;
                    });
                    TrimGameLog(log);
                    continue;
                case KeyActions.BonusAction:
                    if (!inCombat)
                    {
                        continue;
                    }

                    await this.HandleCombatBonusActionAsync(gameId, snapshot, combatTargetId, log, updated =>
                    {
                        snapshot = updated;
                        logScroll = 0;
                    });
                    TrimGameLog(log);
                    continue;
                case KeyActions.Shop:
                    if (inCombat)
                    {
                        continue;
                    }

                    await this.PromptMerchantMenuAsync(gameId, snapshot, next => snapshot = next, log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.Talk:
                    if (inCombat)
                    {
                        log.Add("Cannot talk to NPCs during combat.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    }

                    await this.PromptTalkToNpcAsync(gameId, snapshot, next => snapshot = next, log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.TravelExit:
                    if (inCombat)
                    {
                        ClearScreen();
                        if (!Confirm("You are in combat. Attempt to flee/withdraw using an Action?"))
                        {
                            continue;
                        }

                        await this.SendCombatSpecialActionAsync(gameId, "flee", null, null, null, null, log, updated => snapshot = updated);
                        logScroll = 0;
                        TrimGameLog(log);
                        if (!snapshot.InCombat && snapshot.Combat is null)
                        {
                            await this.PromptTravelExitAsync(gameId, snapshot, next => snapshot = next, log);
                            TrimGameLog(log);
                        }

                        continue;
                    }

                    await this.PromptTravelExitAsync(gameId, snapshot, next => snapshot = next, log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.Journal:
                    await this.ShowQuestJournalAsync(gameId, snapshot, next => snapshot = next, log);
                    continue;
                case KeyActions.Factions:
                    await this.ShowFactionsAndLawAsync(gameId);
                    continue;
                case KeyActions.Save:
                    await this.PromptSaveGameAsync(gameId, log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.Export:
                    if (inCombat)
                    {
                        log.Add("Cannot export a world during combat.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    }

                    await this.PromptExportProceduralWorldAsync(
                        gameId,
                        null,
                        "Active Game Session",
                        $"Game {gameId}",
                        log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.CycleMapRenderer:
                    this.CycleMapRenderMode(log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.EndTurn:
                    if (inCombat)
                    {
                        var endTurn = await this.client.SendAsync(new CombatEndTurnRequest { PlayerId = this.playerId.Value, GameId = gameId });
                        if (endTurn is GameActionResponse endTurnAction)
                        {
                            snapshot = endTurnAction.Snapshot;
                            log.Add(endTurnAction.Message);
                        }
                        else
                        {
                            log.Add(FormatGameError(endTurn));
                        }

                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    }

                    continue;
                case KeyActions.DoorInteraction:
                    if (inCombat)
                    {
                        continue;
                    }

                    await this.HandleDoorInteractionAsync(gameId, snapshot, log, updated =>
                    {
                        snapshot = updated;
                        logScroll = 0;
                    });
                    TrimGameLog(log);
                    continue;
                case KeyActions.TrapInteraction:
                    if (inCombat)
                    {
                        log.Add("Cannot disarm traps during combat.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    }

                    await this.HandleTrapInteractionAsync(gameId, snapshot, log, updated =>
                    {
                        snapshot = updated;
                        logScroll = 0;
                    });
                    TrimGameLog(log);
                    continue;
                case KeyActions.Search:
                    if (inCombat)
                    {
                        log.Add("Cannot search during combat.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    }

                    var search = await this.client.SendAsync(new ExplorationSearchRequest { PlayerId = this.playerId.Value, GameId = gameId });
                    if (search is GameActionResponse searchAction)
                    {
                        snapshot = searchAction.Snapshot;
                        log.Add(searchAction.Message);
                    }
                    else
                    {
                        log.Add(FormatGameError(search));
                    }

                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.Hide:
                    if (inCombat)
                    {
                        continue;
                    }

                    var hide = await this.client.SendAsync(new ExplorationHideRequest { PlayerId = this.playerId.Value, GameId = gameId });
                    if (hide is GameActionResponse hideAction)
                    {
                        snapshot = hideAction.Snapshot;
                        log.Add(hideAction.Message);
                    }
                    else
                    {
                        log.Add(FormatGameError(hide));
                    }

                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.CharacterSheet:
                    var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                    });
                    if (detailResponse is GameCharacterDetailResponse characterDetail)
                    {
                        this.ShowCharacterSheet(characterDetail);
                        Pause();
                    }
                    else
                    {
                        log.Add(FormatGameError(detailResponse));
                        logScroll = 0;
                    }

                    TrimGameLog(log);
                    continue;
                case KeyActions.CombatPreview:
                    this.ShowCombatPreview(snapshot, combatTargetId);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.Inventory:
                    snapshot = await this.ShowInventoryAsync(gameId) ?? snapshot;
                    continue;
                case KeyActions.Spellbook:
                    await this.ShowSpellbookAsync(gameId, log);
                    continue;
                case KeyActions.Loot:
                    await this.PromptAndPickupLootAsync(gameId, snapshot, next => snapshot = next, log);
                    continue;
                case KeyActions.LevelUp:
                    if (inCombat)
                    {
                        log.Add("Cannot level up during combat.");
                        continue;
                    }

                    await this.PromptAndLevelUpAsync(gameId, snapshot, next => snapshot = next, log);
                    continue;
                case KeyActions.CastSpell:
                    if (inCombat && !this.IsMyCombatTurn(snapshot, out var spellTurnActor))
                    {
                        log.Add($"It is currently {spellTurnActor}'s turn.");
                        continue;
                    }

                    await this.PromptAndCastSpellAsync(gameId, snapshot, combatTargetId, next => snapshot = next, log);
                    continue;
                case KeyActions.UseItem:
                    if (inCombat && !this.IsMyCombatTurn(snapshot, out var itemTurnActor))
                    {
                        log.Add($"It is currently {itemTurnActor}'s turn.");
                        continue;
                    }

                    await this.PromptAndUseItemAsync(gameId, snapshot, combatTargetId, next => snapshot = next, log);
                    continue;
                case KeyActions.ClassFeature:
                    if (inCombat && !this.IsMyCombatTurn(snapshot, out var featureTurnActor))
                    {
                        log.Add($"It is currently {featureTurnActor}'s turn.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    }

                    await this.PromptAndUseClassFeatureAsync(gameId, snapshot, combatTargetId, next => snapshot = next, log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.Pickpocket:
                    if (inCombat)
                    {
                        log.Add("Cannot pickpocket during combat.");
                        logScroll = 0;
                        TrimGameLog(log);
                        continue;
                    }

                    await this.PromptAndPickpocketAsync(gameId, snapshot, next => snapshot = next, log);
                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.ClimbUp:
                case KeyActions.ClimbDown:
                    if (!inCombat &&
                        snapshot.ViewMode == GameViewMode.LocalScene &&
                        LocalScenePresenter.BuildVerticalMoveRequest(snapshot, this.playerId, this.playerId.Value, gameId, boundAction == KeyActions.ClimbUp ? 1 : -1) is { } verticalRequest)
                    {
                        var verticalResponse = await this.client.SendAsync(verticalRequest);
                        if (verticalResponse is GameActionResponse verticalAction)
                        {
                            snapshot = verticalAction.Snapshot;
                            log.Add(verticalAction.Success ? verticalAction.Message : $"Blocked: {verticalAction.Message}");
                        }
                        else
                        {
                            log.Add(FormatGameError(verticalResponse));
                        }
                    }
                    else
                    {
                        log.Add(boundAction == KeyActions.ClimbUp ? "No upward connector here." : "No downward connector here.");
                    }

                    logScroll = 0;
                    TrimGameLog(log);
                    continue;
                case KeyActions.Rest:
                    var restUpdated = await this.HandleRestCommandAsync(gameId, snapshot, log);
                    if (restUpdated is not null)
                    {
                        snapshot = restUpdated;
                    }

                    continue;
                default:
                    continue;
            }

            var moveResponse = snapshot.InCombat && snapshot.Combat is not null
                ? await this.client.SendAsync(new CombatMoveRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                    Dx = dx,
                    Dy = dy,
                })
                : await this.client.SendAsync(new ExplorationMoveRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                    Dx = dx,
                    Dy = dy,
                });
            if (moveResponse is GameActionResponse moveAction)
            {
                snapshot = moveAction.Snapshot;
                if (!moveAction.Success)
                {
                    log.Add($"Blocked: {moveAction.Message}");
                    logScroll = 0;
                }
                else if (moveAction.Message.Contains("Triggered", StringComparison.OrdinalIgnoreCase))
                {
                    log.Add(moveAction.Message);
                    logScroll = 0;
                }
            }
            else
            {
                log.Add(FormatGameError(moveResponse));
                logScroll = 0;
            }

            TrimGameLog(log);
        }
    }

    private bool IsCoopSession()
        => this.currentLobby is not null &&
           this.currentLobby.Members.Any(member => member.PlayerId != this.playerId);

    private void RenderLinesPanel(string header, IEnumerable<string> lines, Color borderColor)
    {
        AnsiConsole.Write(new Panel(Markup.Escape(string.Join('\n', lines)))
        {
            Header = new PanelHeader(header),
            Border = BoxBorder.Rounded,
            BorderStyle = this.ThemeBorder(borderColor),
            Expand = true,
        });
    }

    private async Task<GameCharacterDetailResponse?> FetchCharacterDetailAsync(Guid gameId, Guid characterId, List<string> log)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var response = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            CharacterId = characterId,
        });
        if (response is GameCharacterDetailResponse detail)
        {
            return detail;
        }

        log.Add(FormatGameError(response));
        return null;
    }

    private readonly record struct HotbarMutationOutcome(bool Applied, string? Message = null)
    {
        public static HotbarMutationOutcome Cancelled => new(false);
    }

    private async Task TriggerHotbarSlotAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        int slotIndex,
        Guid? selectedEnemyId,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (detailResponse is not GameCharacterDetailResponse detail)
        {
            log.Add(FormatGameError(detailResponse));
            return;
        }

        var slots = HotbarRules.GetSlots(this.settings, detail.CharacterId);
        var inCombat = snapshot.InCombat && snapshot.Combat is not null;
        var evaluation = HotbarRules.EvaluateSlot(slots, slotIndex, detail, inCombat);
        if (evaluation.Assignment is null || evaluation.State == HotbarSlotState.Empty)
        {
            log.Add(evaluation.StatusMessage ?? $"Hotbar slot {slotIndex} is unassigned.");
            return;
        }

        if (evaluation.State == HotbarSlotState.Unavailable)
        {
            log.Add(evaluation.StatusMessage ?? $"Hotbar {slotIndex} ({evaluation.DisplayName}) is unavailable.");
            return;
        }

        if (inCombat && !this.IsMyCombatTurn(snapshot, out var turnActor))
        {
            log.Add($"It is currently {turnActor}'s turn.");
            return;
        }

        if (evaluation.Assignment.Kind == HotbarActionKind.Item)
        {
            await this.PromptAndUseItemAsync(
                gameId,
                snapshot,
                selectedEnemyId,
                onSnapshot,
                log,
                preselectedItemId: evaluation.Assignment.ContentId);
        }
        else
        {
            await this.PromptAndCastSpellAsync(
                gameId,
                snapshot,
                selectedEnemyId,
                onSnapshot,
                log,
                preselectedSpellId: evaluation.Assignment.ContentId);
        }
    }

    private HotbarMutationOutcome PromptAssignToHotbar(
        GameCharacterDetailResponse detail,
        HotbarSlotAssignment assignment)
    {
        var slots = HotbarRules.GetSlots(this.settings, detail.CharacterId);
        var slotIndex = this.PromptHotbarSlotPicker(slots, $"Assign {assignment.DisplayName} to hotbar slot");
        if (slotIndex < 0)
        {
            return HotbarMutationOutcome.Cancelled;
        }

        return this.AssignHotbarSlot(detail, slotIndex, assignment);
    }

    private int PromptHotbarSlotPicker(HotbarSlotAssignment?[] slots, string title)
    {
        var labels = new string[HotbarRules.SlotCount];
        for (var i = 0; i < HotbarRules.SlotCount; i++)
        {
            labels[i] = slots[i] is { } occupant
                ? $"Slot {i} — {occupant.DisplayName} ({HotbarRules.FormatKind(occupant.Kind)})"
                : $"Slot {i} — empty";
        }

        return ChooseIndex(title, labels, null, allowEscape: true);
    }

    private HotbarMutationOutcome AssignHotbarSlot(
        GameCharacterDetailResponse detail,
        int slotIndex,
        HotbarSlotAssignment assignment)
    {
        var slots = HotbarRules.GetSlots(this.settings, detail.CharacterId);
        var existingSlot = HotbarRules.FindExistingSlot(slots, assignment);
        if (existingSlot == slotIndex)
        {
            return new HotbarMutationOutcome(true, $"Hotbar slot {slotIndex} already has {assignment.DisplayName}.");
        }

        var occupant = slots[slotIndex];
        if (occupant is not null && !HotbarRules.SameAction(occupant, assignment))
        {
            if (!Confirm($"Replace {occupant.DisplayName} in hotbar slot {slotIndex} with {assignment.DisplayName}?"))
            {
                return HotbarMutationOutcome.Cancelled;
            }
        }

        var updated = HotbarRules.Assign(slots, slotIndex, assignment);
        HotbarRules.SetSlots(this.settings, detail.CharacterId, updated);
        this.PersistSettings();
        var message = $"Assigned {assignment.DisplayName} to hotbar slot {slotIndex}.";
        if (occupant is not null && !HotbarRules.SameAction(occupant, assignment))
        {
            message += $" Replaced {occupant.DisplayName}.";
        }

        if (existingSlot >= 0 && existingSlot != slotIndex)
        {
            message += $" Moved from slot {existingSlot}.";
        }

        return new HotbarMutationOutcome(true, message);
    }

    private HotbarMutationOutcome ClearHotbarSlot(GameCharacterDetailResponse detail, int slotIndex)
    {
        var slots = HotbarRules.GetSlots(this.settings, detail.CharacterId);
        var occupant = slots[slotIndex];
        if (occupant is null)
        {
            return new HotbarMutationOutcome(false, $"Hotbar slot {slotIndex} is already empty.");
        }

        if (!Confirm($"Clear hotbar slot {slotIndex} ({occupant.DisplayName})?"))
        {
            return HotbarMutationOutcome.Cancelled;
        }

        HotbarRules.SetSlots(this.settings, detail.CharacterId, HotbarRules.Clear(slots, slotIndex));
        this.PersistSettings();
        return new HotbarMutationOutcome(true, $"Cleared hotbar slot {slotIndex}.");
    }

    private HotbarMutationOutcome ClearAllHotbarSlots(GameCharacterDetailResponse detail)
    {
        var slots = HotbarRules.GetSlots(this.settings, detail.CharacterId);
        if (HotbarRules.IsEmpty(slots))
        {
            return new HotbarMutationOutcome(false, "All hotbar slots are already empty.");
        }

        if (!Confirm($"Clear all hotbar slots for {detail.Name}?"))
        {
            return HotbarMutationOutcome.Cancelled;
        }

        HotbarRules.SetSlots(this.settings, detail.CharacterId, HotbarRules.ClearAll());
        this.PersistSettings();
        return new HotbarMutationOutcome(true, "Cleared all hotbar slots.");
    }

    private HotbarMutationOutcome PromptHotbarSlotAction(GameCharacterDetailResponse detail, int slotIndex)
    {
        var slots = HotbarRules.GetSlots(this.settings, detail.CharacterId);
        var existing = slots[slotIndex];
        var labels = new List<string>
        {
            "Assign usable item…",
            "Assign castable spell…",
        };
        if (existing is not null)
        {
            labels.Add("Clear this slot");
        }

        labels.Add("Back");
        var actionIndex = ChooseIndex($"Hotbar slot {slotIndex}", labels.ToArray(), null, allowEscape: true);
        if (actionIndex < 0)
        {
            return HotbarMutationOutcome.Cancelled;
        }

        var action = labels[actionIndex];
        if (action == "Assign usable item…")
        {
            var assignment = this.PromptHotbarItemChoice(detail);
            return assignment is null ? HotbarMutationOutcome.Cancelled : this.AssignHotbarSlot(detail, slotIndex, assignment);
        }

        if (action == "Assign castable spell…")
        {
            var assignment = this.PromptHotbarSpellChoice(detail);
            return assignment is null ? HotbarMutationOutcome.Cancelled : this.AssignHotbarSlot(detail, slotIndex, assignment);
        }

        if (action == "Clear this slot")
        {
            return this.ClearHotbarSlot(detail, slotIndex);
        }

        return HotbarMutationOutcome.Cancelled;
    }

    private HotbarSlotAssignment? PromptHotbarItemChoice(GameCharacterDetailResponse detail)
    {
        var items = (detail.Inventory ?? Array.Empty<GameInventoryEntryMessage>())
            .Where(entry => entry.Quantity > 0 && entry.IsUsable)
            .GroupBy(entry => entry.ItemId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();
        if (items.Length == 0)
        {
            ClearScreen();
            AnsiConsole.MarkupLine("[yellow]No usable items in inventory.[/]");
            Pause();
            return null;
        }

        ClearScreen();
        var labels = items
            .Select(item => item.Charges > 0 ? $"{item.Name} ({item.Charges} chg)" : $"{item.Name} (x{item.Quantity})")
            .ToArray();
        var descriptions = items
            .Select(item => string.IsNullOrWhiteSpace(item.Description) ? "Usable item." : item.Description)
            .ToArray();
        var index = ChooseIndex("Assign Item to Hotbar", labels, descriptions, allowEscape: true);
        if (index < 0)
        {
            return null;
        }

        return new HotbarSlotAssignment
        {
            Kind = HotbarActionKind.Item,
            ContentId = items[index].ItemId,
            DisplayName = items[index].Name,
        };
    }

    private HotbarSlotAssignment? PromptHotbarSpellChoice(GameCharacterDetailResponse detail)
    {
        var spells = (detail.CastableSpells ?? Array.Empty<GameSpellOptionMessage>())
            .GroupBy(spell => spell.SpellId, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();
        if (spells.Length == 0)
        {
            ClearScreen();
            AnsiConsole.MarkupLine("[yellow]No castable spells available.[/]");
            Pause();
            return null;
        }

        ClearScreen();
        var labels = spells
            .Select(spell =>
            {
                var level = spell.Level == 0 ? "Cantrip" : $"Level {spell.Level}";
                var unsupported = spell.Unsupported ? " [Unsupported]" : string.Empty;
                return $"{spell.Name} ({level}){unsupported}";
            })
            .ToArray();
        var descriptions = spells
            .Select(spell => $"{spell.School} | {spell.CastingTime} | {spell.Range}")
            .ToArray();
        var index = ChooseIndex("Assign Spell to Hotbar", labels, descriptions, allowEscape: true);
        if (index < 0)
        {
            return null;
        }

        return new HotbarSlotAssignment
        {
            Kind = HotbarActionKind.Spell,
            ContentId = spells[index].SpellId,
            DisplayName = spells[index].Name,
        };
    }

    private async Task HotbarManagerAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (detailResponse is not GameCharacterDetailResponse detail)
        {
            log.Add(FormatGameError(detailResponse));
            this.ShowError(detailResponse);
            return;
        }

        var message = string.Empty;
        while (true)
        {
            var slots = HotbarRules.GetSlots(this.settings, detail.CharacterId);
            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]{Markup.Escape(detail.Name)} - Hotbar[/]").LeftJustified());
            AnsiConsole.MarkupLine("[grey]Press 0-9 in local exploration/combat to trigger bound items/spells. Assignments are stored in client settings for this character.[/]");
            var table = new Table().AddColumn("Slot").AddColumn("Binding").AddColumn("Status");
            for (var i = 0; i < HotbarRules.SlotCount; i++)
            {
                var evaluation = HotbarRules.EvaluateSlot(slots, i, detail, detail.InCombat);
                var binding = evaluation.Assignment is null
                    ? "—"
                    : $"{evaluation.DisplayName} ({HotbarRules.FormatKind(evaluation.Assignment.Kind)})";
                var status = evaluation.State switch
                {
                    HotbarSlotState.Empty => "empty",
                    HotbarSlotState.Available => string.IsNullOrWhiteSpace(evaluation.Summary)
                        ? "available"
                        : $"available ({evaluation.Summary})",
                    _ => $"unavailable: {evaluation.Reason}",
                };
                table.AddRow(
                    i.ToString(CultureInfo.InvariantCulture),
                    Markup.Escape(binding),
                    Markup.Escape(status));
            }

            AnsiConsole.Write(table);
            if (!string.IsNullOrWhiteSpace(message))
            {
                AnsiConsole.MarkupLine($"[green]{Markup.Escape(message)}[/]");
                message = string.Empty;
            }

            var labels = new List<string>();
            for (var i = 0; i < HotbarRules.SlotCount; i++)
            {
                var slot = slots[i];
                labels.Add(slot is null
                    ? $"Slot {i} — empty"
                    : $"Slot {i} — {slot.DisplayName} ({HotbarRules.FormatKind(slot.Kind)})");
            }

            labels.Add("Clear All Slots");
            labels.Add("Back");
            var choice = ChooseIndex("Hotbar - choose a slot to replace/clear", labels.ToArray(), null, allowEscape: true);
            if (choice < 0 || choice >= HotbarRules.SlotCount + 1)
            {
                return;
            }

            if (choice == HotbarRules.SlotCount)
            {
                var cleared = this.ClearAllHotbarSlots(detail);
                if (!string.IsNullOrWhiteSpace(cleared.Message))
                {
                    message = cleared.Message!;
                }

                continue;
            }

            var outcome = this.PromptHotbarSlotAction(detail, choice);
            if (!string.IsNullOrWhiteSpace(outcome.Message))
            {
                if (outcome.Applied)
                {
                    Pause();
                }

                message = outcome.Message!;
            }
        }
    }

    private async Task ViewCharacterSheetFromGameAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var response = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (response is GameCharacterDetailResponse detail)
        {
            this.ShowCharacterSheet(detail);
            Pause();
        }
        else
        {
            log.Add(FormatGameError(response));
            this.ShowError(response);
        }
    }

    private async Task<bool> LeaveSessionWithoutSavingAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return true;
        }

        var response = await this.client.SendAsync(new LeaveGameRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (response is LeaveGameResponse leave && leave.Success)
        {
            log.Add(leave.Message);
            this.ApplyLeaveResult(gameId, leave);
            return true;
        }

        log.Add(FormatGameError(response));
        this.ShowError(response);
        return false;
    }

    private async Task<GameSnapshotResponse?> HandleRestCommandAsync(Guid gameId, GameSnapshotResponse snapshot, List<string> log)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var controlled = RestRecoveryExperience.GetControlledMember(snapshot, this.playerId);
        var availability = RestRecoveryExperience.GetRestAvailability(snapshot, controlled);
        var labels = new List<string> { "Short Rest", "Long Rest" };
        var descriptions = new List<string>
        {
            "1 hour of light downtime. Spend Hit Dice to heal and recharge Short-Rest features.",
            "8 hours of rest. Restore HP, spent Hit Dice, spell slots, and Long-Rest features (16h cooldown).",
        };
        var disabledReasons = new Dictionary<int, string>();
        if (!availability.CanShortRest)
        {
            disabledReasons[0] = availability.ShortRestReason ?? "unavailable";
        }

        if (!availability.CanLongRest)
        {
            disabledReasons[1] = availability.LongRestReason ?? "unavailable";
        }

        var waitIndex = -1;
        if (availability.CanWaitForConsciousness)
        {
            waitIndex = labels.Count;
            labels.Add("Wait to Regain Consciousness (1d4h)");
            descriptions.Add("Stable at 0 HP out of combat: wait 1d4 hours to regain 1 HP.");
        }

        if (!availability.CanShortRest && !availability.CanLongRest && waitIndex < 0)
        {
            log.Add($"Rest unavailable: {availability.ShortRestReason ?? availability.LongRestReason ?? "unavailable"}.");
            return null;
        }

        ClearScreen();
        var restIndex = ChooseTableOptionIndex("Rest & Recovery", labels, descriptions, allowEscape: true, disabledReasons: disabledReasons);
        if (restIndex < 0)
        {
            return null;
        }

        if (restIndex == waitIndex && controlled is not null)
        {
            ClearScreen();
            this.RenderLinesPanel(
                "WAIT TO REGAIN CONSCIOUSNESS",
                RestRecoveryExperience.BuildWaitRecoveryConfirmationLines(snapshot, controlled),
                Color.Yellow);
            if (!Confirm("Wait 1d4 hours to regain consciousness?"))
            {
                log.Add("Wait cancelled.");
                return null;
            }

            var recoverResponse = await this.client.SendAsync(new ExplorationRecoverStableRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
            });
            if (recoverResponse is GameActionResponse recoverAction)
            {
                log.Add(recoverAction.Message);
                return recoverAction.Snapshot;
            }

            log.Add(FormatGameError(recoverResponse));
            this.ShowError(recoverResponse);
            return null;
        }

        var livingControlled = snapshot.ActiveParty
            .Where(member => member.OwnerId == this.playerId.Value && !member.IsDead && member.CurrentHp > 0)
            .ToArray();
        if (livingControlled.Length == 0 && controlled is not null && !controlled.IsDead && controlled.CurrentHp > 0)
        {
            livingControlled = new[] { controlled };
        }

        if (livingControlled.Length == 0)
        {
            log.Add("No living controlled character can rest.");
            return null;
        }

        return restIndex == 0
            ? await this.ExecuteShortRestAsync(gameId, snapshot, livingControlled, log)
            : await this.ExecuteLongRestAsync(gameId, snapshot, livingControlled, log);
    }

    private async Task<List<ShortRestSelection>?> PromptShortRestSelectionsAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        IReadOnlyList<GamePartyMemberSnapshotMessage> members,
        bool includeConfirmation,
        bool coopVote,
        List<string> log)
    {
        var selections = new List<ShortRestSelection>();
        foreach (var member in members)
        {
            var detail = await this.FetchCharacterDetailAsync(gameId, member.CharacterId, log);
            if (detail is null)
            {
                return null;
            }

            var available = Math.Max(0, member.HitDiceRemaining);
            var labels = Enumerable.Range(0, available + 1)
                .Select(count => count == 0 ? "0 Hit Dice" : $"{count} Hit {(count == 1 ? "Die" : "Dice")}")
                .ToArray();
            var descriptions = Enumerable.Range(0, available + 1)
                .Select(count => RestRecoveryExperience.BuildShortRestOptionDescription(member, detail, count))
                .ToArray();
            ClearScreen();
            var picked = ChooseIndex(
                $"Short Rest - {member.Name}: Spend Hit Dice ({available} remaining)",
                labels,
                descriptions,
                allowEscape: true);
            if (picked < 0)
            {
                return null;
            }

            selections.Add(new ShortRestSelection(member, detail, picked));
        }

        if (includeConfirmation)
        {
            ClearScreen();
            this.RenderLinesPanel(
                "SHORT REST CONFIRMATION",
                RestRecoveryExperience.BuildShortRestConfirmationLines(snapshot, selections, coopVote),
                Color.Yellow);
            if (!Confirm("Take this Short Rest?"))
            {
                return null;
            }
        }

        return selections;
    }

    private async Task<List<RestCharacterChoiceMessage>?> PromptLongRestPersonalChoicesAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        IReadOnlyList<GamePartyMemberSnapshotMessage> members,
        bool showFullConfirmation,
        bool coopVote,
        List<string> log)
    {
        var choices = new List<RestCharacterChoiceMessage>();
        var personalLines = new List<string>();
        foreach (var member in members)
        {
            var detail = await this.FetchCharacterDetailAsync(gameId, member.CharacterId, log);
            if (detail is null)
            {
                return null;
            }

            var choice = new RestCharacterChoiceMessage { CharacterId = member.CharacterId };
            if (detail.PreparedSpellLimit > 0 && detail.PrepareSpellCandidates.Length > 0)
            {
                ClearScreen();
                AnsiConsole.Write(new Rule($"[yellow]Long Rest - Prepare Spells ({Markup.Escape(member.Name)})[/]").LeftJustified());
                AnsiConsole.MarkupLine("[grey]Current prepared spells are preselected. Uncheck/check to change them before resting; Esc cancels the rest.[/]");
                var chosen = PromptPreparedSpells(detail, $"Prepared Spells for Long Rest - {member.Name}");
                if (chosen is null)
                {
                    return null;
                }

                var currentPrepared = detail.PrepareSpellCandidates
                    .Where(spell => spell.IsPrepared)
                    .Select(spell => spell.SpellId)
                    .ToArray();
                if (!RestRecoveryExperience.SameSpellSet(currentPrepared, chosen))
                {
                    choice.PreparedSpellIds = chosen;
                    personalLines.Add($"{member.Name}: prepared spells changed");
                }
            }

            if (detail.WeaponMasteryReplaceOptions.Length > 0 && detail.WeaponMasteryLearnOptions.Length > 0)
            {
                ClearScreen();
                var swapSelection = Choose(
                    $"Weapon Mastery for {member.Name}",
                    new[] { "Keep current Weapon Mastery", "Swap a Weapon Mastery" },
                    allowEscape: true);
                if (string.IsNullOrEmpty(swapSelection))
                {
                    return null;
                }

                if (swapSelection == "Swap a Weapon Mastery")
                {
                    var replaceLabels = detail.WeaponMasteryReplaceOptions.Select(FormatWeaponMasteryOption).ToArray();
                    var replaceIndex = ChooseIndex(
                        $"Weapon Mastery - {member.Name}: choose a mastered weapon to replace",
                        replaceLabels,
                        null,
                        allowEscape: true);
                    if (replaceIndex < 0)
                    {
                        return null;
                    }

                    var learnLabels = detail.WeaponMasteryLearnOptions.Select(FormatWeaponMasteryOption).ToArray();
                    var learnIndex = ChooseIndex(
                        $"Weapon Mastery - {member.Name}: choose a proficient weapon to learn",
                        learnLabels,
                        null,
                        allowEscape: true);
                    if (learnIndex < 0)
                    {
                        return null;
                    }

                    var oldOption = detail.WeaponMasteryReplaceOptions[replaceIndex];
                    var newOption = detail.WeaponMasteryLearnOptions[learnIndex];
                    choice.SwapOutWeaponMasteryId = oldOption.ItemId;
                    choice.SwapInWeaponMasteryId = newOption.ItemId;
                    personalLines.Add($"{member.Name}: Weapon Mastery {FormatWeaponMasteryOption(oldOption)} -> {FormatWeaponMasteryOption(newOption)}");
                }
            }

            if (detail.LongRestSwapGroups.Length > 0)
            {
                foreach (var group in detail.LongRestSwapGroups)
                {
                    if (group.MaxPicks <= 1)
                    {
                        ClearScreen();
                        var currentIndex = Array.FindIndex(group.Options, option => group.CurrentOptionIds.Contains(option.Id, StringComparer.OrdinalIgnoreCase));
                        var labels = group.Options.Select(option => option.Name).ToArray();
                        var descriptions = group.Options.Select(option => option.Description).ToArray();
                        var selectedIndex = ChooseIndex(
                            $"Long Rest - {group.Title} ({member.Name})",
                            labels,
                            descriptions,
                            allowEscape: true);
                        if (selectedIndex < 0)
                        {
                            return null;
                        }

                        var selectedId = group.Options[selectedIndex].Id;
                        var currentId = currentIndex >= 0 ? group.Options[currentIndex].Id : string.Empty;
                        if (!string.Equals(selectedId, currentId, StringComparison.OrdinalIgnoreCase))
                        {
                            choice.ChoiceUpdates ??= new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                            choice.ChoiceUpdates[group.Key] = new[] { selectedId };
                            personalLines.Add($"{member.Name}: {group.Title} -> {group.Options[selectedIndex].Name}");
                        }
                    }
                    else
                    {
                        var options = group.Options
                            .Select(option => new CreationOptionMessage
                            {
                                Id = option.Id,
                                Label = option.Name,
                                Description = option.Description,
                                Metadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                                {
                                    ["selected"] = group.CurrentOptionIds.Contains(option.Id, StringComparer.OrdinalIgnoreCase) ? "true" : "false",
                                },
                            })
                            .ToArray();
                        var picked = this.PromptMultiOptions(
                            options,
                            $"Long Rest - {group.Title} ({member.Name})",
                            group.Prompt,
                            defaultCount: Math.Min(group.CurrentOptionIds.Length, group.Options.Length),
                            minCount: group.MinPicks,
                            maxCount: group.MaxPicks,
                            allowEscape: true);
                        if (picked is null)
                        {
                            return null;
                        }

                        if (!picked.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(group.CurrentOptionIds))
                        {
                            choice.ChoiceUpdates ??= new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                            choice.ChoiceUpdates[group.Key] = picked.ToArray();
                            personalLines.Add($"{member.Name}: {group.Title} updated");
                        }
                    }
                }
            }

            choices.Add(choice);
        }

        if (showFullConfirmation)
        {
            ClearScreen();
            this.RenderLinesPanel(
                "LONG REST CONFIRMATION",
                RestRecoveryExperience.BuildLongRestConfirmationLines(snapshot, personalLines, coopVote),
                Color.Yellow);
            if (!Confirm("Take this Long Rest?"))
            {
                return null;
            }
        }
        else if (personalLines.Count > 0)
        {
            ClearScreen();
            this.RenderLinesPanel(
                "LONG REST CHOICES",
                new[] { "Personal Long-Rest choices:" }.Concat(personalLines),
                Color.Yellow);
            if (!Confirm("Submit these Long-Rest choices with your vote?"))
            {
                return null;
            }
        }

        return choices;
    }

    private async Task<GameSnapshotResponse?> ExecuteShortRestAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        IReadOnlyList<GamePartyMemberSnapshotMessage> members,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var coop = this.IsCoopSession();
        var selections = await this.PromptShortRestSelectionsAsync(gameId, snapshot, members, includeConfirmation: true, coopVote: coop, log);
        if (selections is null)
        {
            log.Add("Short Rest cancelled.");
            return null;
        }

        var response = await this.client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            RestKind = 0,
            CharacterChoices = selections
                .Select(selection => new RestCharacterChoiceMessage
                {
                    CharacterId = selection.Member.CharacterId,
                    HitDiceToSpend = selection.Dice,
                })
                .ToArray(),
        });
        if (response is GameActionResponse restAction)
        {
            log.Add(restAction.Message);
            return restAction.Snapshot;
        }

        log.Add(FormatGameError(response));
        this.ShowError(response);
        return null;
    }

    private async Task<GameSnapshotResponse?> ExecuteLongRestAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        IReadOnlyList<GamePartyMemberSnapshotMessage> members,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var coop = this.IsCoopSession();
        var choices = await this.PromptLongRestPersonalChoicesAsync(gameId, snapshot, members, showFullConfirmation: true, coopVote: coop, log);
        if (choices is null)
        {
            log.Add("Long Rest cancelled.");
            return null;
        }

        var response = await this.client.SendAsync(new ExplorationRestRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            RestKind = 1,
            CharacterChoices = choices.ToArray(),
        });
        if (response is GameActionResponse restAction)
        {
            log.Add(restAction.Message);
            return restAction.Snapshot;
        }

        log.Add(FormatGameError(response));
        this.ShowError(response);
        return null;
    }

    private async Task<RecoveryPanelResult> HandleAllIncapacitatedStableAsync(Guid gameId, GameSnapshotResponse snapshot, List<string> log)
    {
        if (this.playerId is null)
        {
            return new RecoveryPanelResult(null, false);
        }

        ClearScreen();
        var lines = new List<string> { "No active party member can act." };
        foreach (var member in snapshot.ActiveParty)
        {
            var status = RestRecoveryExperience.FormatPartyMemberLifeStatus(member, inCombat: false);
            lines.Add($"{member.Name}: HP {RestRecoveryExperience.FormatHp(member.CurrentHp, member.MaxHp)}" + (string.IsNullOrWhiteSpace(status) ? string.Empty : $" | {status}"));
        }

        this.RenderLinesPanel("NO PARTY MEMBER CAN ACT", lines, Color.Yellow);
        var controlled = RestRecoveryExperience.GetControlledMember(snapshot, this.playerId);
        var availability = RestRecoveryExperience.GetRestAvailability(snapshot, controlled);
        var labels = new List<string>();
        if (availability.CanWaitForConsciousness)
        {
            labels.Add("Wait to Regain Consciousness (1d4h)");
        }

        labels.Add("View Character Sheet");
        labels.Add("Leave Game");
        var choice = Choose("No Party Member Can Act", labels);
        if (choice == "Wait to Regain Consciousness (1d4h)" && controlled is not null)
        {
            ClearScreen();
            this.RenderLinesPanel(
                "WAIT TO REGAIN CONSCIOUSNESS",
                RestRecoveryExperience.BuildWaitRecoveryConfirmationLines(snapshot, controlled),
                Color.Yellow);
            if (!Confirm("Wait 1d4 hours to regain consciousness?"))
            {
                log.Add("Wait cancelled.");
                return new RecoveryPanelResult(null, false);
            }

            var recoverResponse = await this.client.SendAsync(new ExplorationRecoverStableRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
            });
            if (recoverResponse is GameActionResponse recoverAction)
            {
                log.Add(recoverAction.Message);
                return new RecoveryPanelResult(recoverAction.Snapshot, false);
            }

            log.Add(FormatGameError(recoverResponse));
            this.ShowError(recoverResponse);
            return new RecoveryPanelResult(null, false);
        }

        if (choice == "View Character Sheet")
        {
            await this.ViewCharacterSheetFromGameAsync(gameId, log);
            return new RecoveryPanelResult(null, false);
        }

        var left = choice == "Leave Game" && await this.TryLeaveGameAsync(gameId, log);
        return new RecoveryPanelResult(null, left);
    }

    private async Task HandleHostPartyDefeatAsync(Guid gameId, GameSnapshotResponse snapshot, List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var coop = this.IsCoopSession();
        var listResponse = await this.client.SendAsync(new ListSavesRequest { PlayerId = this.playerId.Value });
        var saves = listResponse is SaveListResponse saveList ? saveList.Saves : Array.Empty<SaveSlotMessage>();
        var latest = TuiSaveSlots.PickContinueSlot(saves);
        while (true)
        {
            ClearScreen();
            this.RenderLinesPanel(
                "PARTY DEFEATED",
                RestRecoveryExperience.BuildDefeatSummaryLines(snapshot, latest, isHost: true, isCoop: coop),
                Color.Red);
            var labels = new List<string>
            {
                "Retry from Last Save",
                "Load Other Save...",
                "View Character Sheet",
                "Return to Main Menu",
            };
            var descriptions = new List<string>
            {
                coop
                    ? "End this session cleanly for everyone and open a co-op Resume Lobby for the latest checkpoint."
                    : "End this session cleanly and reload the latest checkpoint.",
                "End this session without saving and open the save browser.",
                "View the controlled character's sheet.",
                "End the session for all players and return to the main menu. Defeat was not saved.",
            };
            var disabledReasons = new Dictionary<int, string>();
            if (latest is null)
            {
                disabledReasons[0] = "no checkpoint save found";
            }

            var index = ChooseIndex("Party Defeated", labels, descriptions, disabledReasons: disabledReasons);
            if (index == 0 && latest is not null)
            {
                if (!await this.LeaveSessionWithoutSavingAsync(gameId, log))
                {
                    continue;
                }

                _ = await this.ResumeOwnedSaveAsync(latest, resumeAsLobby: coop);
                return;
            }

            if (index == 1)
            {
                if (!await this.LeaveSessionWithoutSavingAsync(gameId, log))
                {
                    continue;
                }

                await this.LoadGameMenuAsync();
                return;
            }

            if (index == 2)
            {
                await this.ViewCharacterSheetFromGameAsync(gameId, log);
                continue;
            }

            if (index == 3)
            {
                if (!Confirm("Return to main menu? This ends the session for all players; defeat was not saved."))
                {
                    continue;
                }

                _ = await this.LeaveSessionWithoutSavingAsync(gameId, log);
                return;
            }

            return;
        }
    }

    private async Task<NonHostDefeatResult> HandleNonHostPartyDefeatAsync(Guid gameId, GameSnapshotResponse snapshot, List<string> log)
    {
        if (this.playerId is null)
        {
            return new NonHostDefeatResult(null);
        }

        var currentSnapshot = snapshot;
        while (true)
        {
            ClearScreen();
            this.RenderLinesPanel(
                "PARTY DEFEATED",
                RestRecoveryExperience.BuildDefeatSummaryLines(currentSnapshot, null, isHost: false, isCoop: this.IsCoopSession()),
                Color.Red);
            if (Console.IsInputRedirected)
            {
                var choice = Choose("Party Defeated (waiting for host)", new[] { "View Character Sheet", "Leave Session" });
                if (choice == "View Character Sheet")
                {
                    await this.ViewCharacterSheetFromGameAsync(gameId, log);
                    continue;
                }

                await this.LeaveSessionWithoutSavingAsync(gameId, log);
                return new NonHostDefeatResult(null);
            }

            AnsiConsole.MarkupLine("[bold]Waiting for the host to reload a save or end the session.[/]");
            AnsiConsole.MarkupLine("[bold][[V]][/] View Character Sheet   [bold][[L]][/] Leave Session");
            var poll = await this.client.SendAsync(new GetGameSnapshotRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
            });
            if (poll is LobbyErrorEvent error && error.Code == "game_not_found")
            {
                this.currentLobby = null;
                this.activeGameId = null;
                this.activeSaveId = null;
                this.pendingNotice = "[yellow]Session ended by the host. Party defeat was not saved.[/]";
                return new NonHostDefeatResult(null);
            }

            if (poll is GameSnapshotResponse refreshed)
            {
                if (!refreshed.PartyDefeated)
                {
                    return new NonHostDefeatResult(refreshed);
                }

                currentSnapshot = refreshed;
            }

            for (var wait = 0; wait < 10; wait++)
            {
                if (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(intercept: true);
                    if (key.Key == ConsoleKey.V)
                    {
                        await this.ViewCharacterSheetFromGameAsync(gameId, log);
                    }
                    else if (key.Key is ConsoleKey.L or ConsoleKey.Q or ConsoleKey.Escape)
                    {
                        await this.LeaveSessionWithoutSavingAsync(gameId, log);
                        return new NonHostDefeatResult(null);
                    }

                    break;
                }

                await Task.Delay(50);
            }
        }
    }

    private readonly record struct RecoveryPanelResult(GameSnapshotResponse? Snapshot, bool LeftGame);

    private readonly record struct NonHostDefeatResult(GameSnapshotResponse? UpdatedSnapshot);

    internal static string FormatPartyStatusSummary(GamePartyMemberSnapshotMessage member, bool inCombat = false)
    {
        var parts = new List<string>();
        var lifeStatus = RestRecoveryExperience.FormatPartyMemberLifeStatus(member, inCombat);
        if (!string.IsNullOrWhiteSpace(lifeStatus))
        {
            parts.Add(lifeStatus);
        }

        if (member.IsHidden)
        {
            parts.Add(member.HiddenCheckTotal is { } hiddenTotal ? $"Hidden (Stealth {hiddenTotal})" : "Hidden");
        }

        if (member.ActiveEffects is { Length: > 0 })
        {
            parts.AddRange(member.ActiveEffects
                .Where(effect => !member.IsHidden || !string.Equals(effect.Name, "Invisible", StringComparison.OrdinalIgnoreCase))
                .Select(effect => effect.Name));
        }

        if (member.Exhaustion > 0)
        {
            parts.Add($"Exh {member.Exhaustion}");
        }

        if (!string.IsNullOrWhiteSpace(member.ConcentrationSpellName))
        {
            parts.Add($"Conc: {member.ConcentrationSpellName}");
        }

        return string.Join(", ", parts);
    }

    internal static string FormatCombatantStatusSummary(GameCombatantSnapshotMessage combatant)
    {
        var parts = new List<string>();
        var lifeStatus = RestRecoveryExperience.FormatCombatantLifeStatus(combatant);
        if (!string.IsNullOrWhiteSpace(lifeStatus))
        {
            parts.Add(lifeStatus);
        }

        if (combatant.IsHidden)
        {
            parts.Add(combatant.HiddenCheckTotal is { } hiddenTotal ? $"Hidden (Stealth {hiddenTotal})" : "Hidden");
        }

        if (combatant.ActiveEffects is { Length: > 0 })
        {
            parts.AddRange(combatant.ActiveEffects
                .Where(effect => !combatant.IsHidden || !string.Equals(effect.Name, "Invisible", StringComparison.OrdinalIgnoreCase))
                .Select(effect => effect.Name));
        }

        if (!string.IsNullOrWhiteSpace(combatant.ConcentrationSpellName))
        {
            parts.Add($"Conc: {combatant.ConcentrationSpellName}");
        }

        if (combatant.Exhaustion > 0)
        {
            parts.Add($"Exh {combatant.Exhaustion}");
        }

        if (combatant.TemporaryHp > 0)
        {
            parts.Add($"Temp HP {combatant.TemporaryHp}");
        }

        if (combatant.IsDodging)
        {
            parts.Add("Dodging");
        }

        if (combatant.IsDisengaged)
        {
            parts.Add("Disengaged");
        }

        if (combatant.HasHelpAdvantage)
        {
            parts.Add("Help");
        }

        if (combatant.ReadiedAction is { } readiedAction)
        {
            parts.Add($"Readied: {readiedAction.TriggerSummary}");
        }

        return string.Join(", ", parts);
    }

    private void ShowCharacterSheet(GameCharacterDetailResponse detail)
    {
        ClearScreen();
        AnsiConsole.Write(new Rule($"[yellow]{Markup.Escape(detail.Name)} — {Markup.Escape(detail.ClassName)} {detail.Level}[/]").LeftJustified());
        var summary = new Table().AddColumn("Attribute").AddColumn("Value");
        summary.AddRow("Class", $"{Markup.Escape(detail.ClassName)} {detail.Level} (Hit Die d{detail.HitDie})");
        var xpDisplay = detail.Level >= 20
            ? $"{detail.ExperiencePoints} XP (Max Level)"
            : detail.PendingLevelUps > 0
                ? $"{detail.ExperiencePoints} / {detail.NextLevelXp} XP ([yellow]LEVEL UP READY![/])"
                : $"{detail.ExperiencePoints} / {detail.NextLevelXp} XP ({Math.Max(0, detail.NextLevelXp - detail.ExperiencePoints)} to Level {detail.Level + 1})";
        summary.AddRow("XP", xpDisplay);
        summary.AddRow("Species / Background", $"{Markup.Escape(detail.SpeciesName)} / {Markup.Escape(detail.BackgroundName)}");
        summary.AddRow("Alignment", Markup.Escape(string.IsNullOrWhiteSpace(detail.Alignment) ? "-" : detail.Alignment));
        summary.AddRow("HP", $"{detail.CurrentHp}/{detail.MaxHp}" + (detail.TemporaryHp > 0 ? $" (+{detail.TemporaryHp} temp)" : string.Empty));
        summary.AddRow("AC / Initiative / Speed", $"{detail.ArmorClass} / {detail.Initiative:+0;-0;0} / {detail.Speed} ft");
        summary.AddRow("Proficiency / Passive Perc.", $"{detail.ProficiencyBonus:+0;-0;0} / {detail.PassivePerception}");
        summary.AddRow("Saving Throws", Markup.Escape(detail.SavingThrows.Length == 0 ? "-" : string.Join(", ", detail.SavingThrows)));
        var expertiseSet = new HashSet<string>(detail.ExpertiseSkills ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        var skillLabels = detail.Skills
            .Select(s => expertiseSet.Contains(s) ? $"{s} (Expertise)" : s)
            .ToArray();
        summary.AddRow("Skills", Markup.Escape(skillLabels.Length == 0 ? "-" : string.Join(", ", skillLabels)));
        summary.AddRow("Armor Training", Markup.Escape(detail.ArmorTraining.Length == 0 ? "None" : string.Join(", ", detail.ArmorTraining)));
        summary.AddRow("Weapon Proficiencies", Markup.Escape(detail.WeaponProficiencies.Length == 0 ? "None" : string.Join(", ", detail.WeaponProficiencies)));
        summary.AddRow("Tool Proficiencies", Markup.Escape(detail.ToolProficiencies.Length == 0 ? "None" : string.Join(", ", detail.ToolProficiencies)));
        summary.AddRow("Languages", Markup.Escape(detail.Languages.Length == 0 ? "-" : string.Join(", ", detail.Languages)));
        if (detail.WeaponMasteries.Length > 0)
        {
            summary.AddRow("Weapon Masteries", Markup.Escape(string.Join(", ", detail.WeaponMasteries)));
        }
        if (detail.Feats.Length > 0)
        {
            summary.AddRow("Feats", Markup.Escape(string.Join(", ", detail.Feats)));
        }
        if (detail.Traits.Length > 0)
        {
            summary.AddRow("Species Traits", Markup.Escape(string.Join(", ", detail.Traits)));
        }
        if (detail.ExtraSheetRows is { Count: > 0 })
        {
            foreach (var row in detail.ExtraSheetRows.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
            {
                summary.AddRow(Markup.Escape(row.Key), Markup.Escape(row.Value));
            }
        }
        AnsiConsole.Write(summary);

        if (detail.WeaponAttacks.Length > 0)
        {
            var attackLines = detail.WeaponAttacks.Select(Markup.Escape);
            AnsiConsole.Write(new Panel(string.Join('\n', attackLines)) { Header = new PanelHeader("ATTACKS"), Expand = true });
        }

        var abilities = new Table().AddColumn("STR").AddColumn("DEX").AddColumn("CON").AddColumn("INT").AddColumn("WIS").AddColumn("CHA");
        var order = new[] { "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma" };
        abilities.AddRow(order.Select(ability => detail.AbilityScores.TryGetValue(ability, out var score) ? score.ToString(CultureInfo.InvariantCulture) : "-").ToArray());
        AnsiConsole.Write(new Panel(abilities) { Header = new PanelHeader("ABILITIES") });

        var sheetLifeStatus = RestRecoveryExperience.FormatLifeStatus(
            detail.IsDead,
            detail.CurrentHp,
            detail.IsStable,
            detail.DeathSaveSuccesses,
            detail.DeathSaveFailures,
            detail.InCombat);
        var statusLines = new List<string>
        {
            (string.IsNullOrWhiteSpace(sheetLifeStatus) ? string.Empty : $"Life: {sheetLifeStatus}   |   ") +
            $"Exhaustion: {detail.Exhaustion}" + (detail.IsDead ? "   |   [bold red]Dead[/]" : string.Empty) + (detail.TemporaryHp > 0 ? $"   |   Temp HP: {detail.TemporaryHp}" : string.Empty),
            string.IsNullOrWhiteSpace(detail.ConcentrationSpellName)
                ? "Concentration: -"
                : $"Concentration: {Markup.Escape(detail.ConcentrationSpellName)}" + (string.IsNullOrWhiteSpace(detail.ConcentrationDurationText) ? string.Empty : $" ({Markup.Escape(detail.ConcentrationDurationText)})"),
        };
        if (detail.ActiveEffects.Length == 0)
        {
            statusLines.Add("[grey]Active conditions/effects: none[/]");
            AnsiConsole.Write(new Panel(string.Join('\n', statusLines)) { Header = new PanelHeader("STATUS"), Expand = true });
        }
        else
        {
            var statusTable = new Table().AddColumn("Status").AddColumn("Duration").AddColumn("Source").AddColumn("Description");
            foreach (var effect in detail.ActiveEffects)
            {
                var duration = effect.DurationText + (effect.RequiresConcentration ? " (Concentration)" : string.Empty);
                statusTable.AddRow(
                    Markup.Escape(effect.Name),
                    Markup.Escape(duration),
                    Markup.Escape(string.IsNullOrWhiteSpace(effect.SourceName) ? "-" : effect.SourceName),
                    Markup.Escape(string.IsNullOrWhiteSpace(effect.Description) ? "-" : effect.Description));
            }

            AnsiConsole.Write(new Panel(statusTable) { Header = new PanelHeader("STATUS"), Expand = true });
            AnsiConsole.Write(new Panel(string.Join('\n', statusLines)) { Expand = true });
        }

        if (detail.Features.Length > 0)
        {
            var featureTable = new Table().AddColumn("Feature").AddColumn("Uses").AddColumn("Description");
            foreach (var feature in detail.Features)
            {
                var uses = feature.MaxUses is { } max ? $"{feature.RemainingUses ?? max}/{max}" : "-";
                featureTable.AddRow(Markup.Escape(feature.Name), uses, Markup.Escape(feature.Description));
            }

            AnsiConsole.Write(new Panel(featureTable) { Header = new PanelHeader("FEATURES"), Expand = true });
        }

        var classFeatures = detail.ClassFeatures ?? Array.Empty<GameClassFeatureMessage>();
        if (classFeatures.Length > 0)
        {
            var classFeatureTable = new Table().AddColumn("Feature").AddColumn("Action").AddColumn("Uses").AddColumn("Description");
            foreach (var feature in classFeatures.Where(item => !string.Equals(item.Activation, "on-hit", StringComparison.OrdinalIgnoreCase)))
            {
                var uses = feature.MaxUses is { } max ? $"{feature.RemainingUses ?? max}/{max}" : "-";
                classFeatureTable.AddRow(
                    Markup.Escape(feature.Name),
                    Markup.Escape(feature.Activation),
                    uses,
                    Markup.Escape(feature.Description));
            }

            AnsiConsole.Write(new Panel(classFeatureTable) { Header = new PanelHeader("CLASS FEATURES"), Expand = true });
        }

        if (detail.OptionActions.Length > 0)
        {
            var optionTable = new Table().AddColumn("Option").AddColumn("Action").AddColumn("Uses").AddColumn("Description");
            foreach (var option in detail.OptionActions)
            {
                var uses = option.MaxUses is { } max ? $"{option.RemainingUses ?? max}/{max}" : "-";
                var activation = string.Join(" ", new[] { option.Kind, option.Activation, option.Trigger }.Where(text => !string.IsNullOrWhiteSpace(text)));
                var cost = option.Cost is { } amount && !string.IsNullOrWhiteSpace(option.Resource)
                    ? $" ({amount} {option.Resource})"
                    : string.Empty;
                optionTable.AddRow(
                    Markup.Escape(option.Name),
                    Markup.Escape(activation + cost),
                    uses,
                    Markup.Escape(option.Description));
            }

            AnsiConsole.Write(new Panel(optionTable) { Header = new PanelHeader("OPTION ACTIONS"), Expand = true });
        }

        if (detail.SpellSaveDC is not null || detail.Cantrips.Length + detail.PreparedSpells.Length + detail.Spellbook.Length > 0)
        {
            var spellLines = new List<string>();
            if (detail.SpellSaveDC is { } dc && detail.SpellAttackBonus is { } atk)
            {
                spellLines.Add($"Spell Save DC: {dc}  |  Spell Attack Bonus: {atk:+0;-0;0}");
            }

            if (detail.Cantrips.Length > 0)
            {
                spellLines.Add($"Cantrips: {Markup.Escape(string.Join(", ", detail.Cantrips))}");
            }

            if (detail.PreparedSpells.Length > 0)
            {
                spellLines.Add($"Prepared: {Markup.Escape(string.Join(", ", detail.PreparedSpells))}");
            }

            if (detail.Spellbook.Length > 0)
            {
                spellLines.Add($"Spellbook: {Markup.Escape(string.Join(", ", detail.Spellbook))}");
            }

            AnsiConsole.Write(new Panel(string.Join('\n', spellLines)) { Header = new PanelHeader("SPELLS"), Expand = true });
        }
    }

    private async Task<(string[]? OnHitOptions, string? OptionDamageType)> PromptAttackOptionsAsync(Guid gameId)
    {
        if (this.playerId is null)
        {
            return (null, null);
        }

        var response = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (response is not GameCharacterDetailResponse detail)
        {
            return (null, null);
        }

        var onHitOptions = detail.OptionActions
            .Where(action =>
                !string.IsNullOrWhiteSpace(action.Trigger) &&
                action.Trigger!.Contains("hit-with-pact-weapon", StringComparison.OrdinalIgnoreCase) &&
                (action.RemainingUses is null || action.RemainingUses > 0))
            .Select(action => (Id: action.Id, Name: action.Name, Description: action.Description, Cost: action.Resource ?? "no resource"))
            .ToList();
        foreach (var feature in detail.ClassFeatures)
        {
            var isOnHit = string.Equals(feature.Activation, "on-hit", StringComparison.OrdinalIgnoreCase) ||
                feature.Id is "brutal-strike-9" or "quivering-palm";
            if (!isOnHit || feature.RemainingUses is 0)
            {
                continue;
            }

            onHitOptions.Add((feature.Id, feature.Name, feature.Description, feature.ResourceKey ?? "no resource"));
        }

        if (onHitOptions.Count == 0)
        {
            return (null, null);
        }

        ClearScreen();
        var labels = new List<string> { "Standard Attack" };
        var descriptions = new List<string> { "Attack without triggered on-hit options." };
        foreach (var option in onHitOptions)
        {
            var cost = option.Cost == "pact-slot"
                ? "1 Pact slot"
                : option.Cost == "hit-die"
                    ? "1 Hit Die"
                    : option.Cost;
            labels.Add(option.Name);
            descriptions.Add($"{cost} | {option.Description}");
        }

        var index = ChooseIndex("Attack Options", labels.ToArray(), descriptions.ToArray(), allowEscape: true);
        if (index < 0)
        {
            return (null, null);
        }

        if (index == 0)
        {
            return (null, null);
        }

        var selected = onHitOptions[index - 1];
        string? damageType = null;
        if (string.Equals(selected.Id, "lifedrinker", StringComparison.OrdinalIgnoreCase))
        {
            ClearScreen();
            var damageTypes = new[] { "Necrotic", "Psychic", "Radiant" };
            var damageIndex = ChooseIndex("Lifedrinker Damage Type", damageTypes, null, allowEscape: true);
            if (damageIndex < 0)
            {
                return (null, null);
            }

            damageType = damageTypes[damageIndex];
        }

        return (new[] { selected.Id }, damageType);
    }

    private async Task PromptAndUseClassFeatureAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Guid? combatTargetId,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (detailResponse is not GameCharacterDetailResponse detail)
        {
            log.Add(FormatGameError(detailResponse));
            return;
        }

        var features = detail.ClassFeatures
            .Where(feature => !string.Equals(feature.Activation, "on-hit", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (features.Length == 0)
        {
            log.Add("No activatable class features available.");
            return;
        }

        ClearScreen();
        var labels = features.Select(feature => feature.Name).ToArray();
        var descriptions = features.Select(feature =>
        {
            var uses = feature.MaxUses is { } max ? $"{feature.RemainingUses ?? max}/{max} uses" : "unlimited";
            return $"{feature.Activation} | {uses} | {feature.Description}";
        }).ToArray();
        var disabled = new Dictionary<int, string>();
        for (var i = 0; i < features.Length; i++)
        {
            if (features[i].RemainingUses is 0)
            {
                disabled[i] = "No uses remaining.";
            }
        }

        var featureIndex = ChooseTableOptionIndex("Class Features", labels, descriptions, descriptions, allowEscape: true, disabledReasons: disabled);
        if (featureIndex < 0)
        {
            return;
        }

        var selectedFeature = features[featureIndex];
        string? optionId = null;
        if (selectedFeature.OptionIds.Length > 0)
        {
            var optionLabels = selectedFeature.OptionIds.ToArray();
            var optionDescriptions = selectedFeature.OptionIds
                .Select(option => $"Use {selectedFeature.Name}: {option}")
                .ToArray();
            var optionIndex = ChooseTableOptionIndex($"{selectedFeature.Name} Option", optionLabels, optionDescriptions, optionDescriptions, allowEscape: true);
            if (optionIndex < 0)
            {
                return;
            }

            optionId = selectedFeature.OptionIds[optionIndex];
        }

        if (selectedFeature.Id == "fast-hands" && string.Equals(optionId, "pickpocket", StringComparison.OrdinalIgnoreCase))
        {
            await this.PromptAndPickpocketAsync(gameId, snapshot, onSnapshot, log);
            return;
        }

        string? objectId = null;
        if (selectedFeature.Id == "fast-hands" && optionId is "pick-lock" or "disarm-trap" && !snapshot.InCombat)
        {
            if (optionId == "pick-lock")
            {
                var doors = snapshot.Doors.Where(door => door.Locked && !door.Unlocked).ToArray();
                if (doors.Length == 0)
                {
                    log.Add("No locked doors nearby.");
                    return;
                }

                var doorLabels = doors.Select(door => $"Door {door.DoorId} at ({door.X},{door.Y},{door.Z})").ToArray();
                var doorIndex = ChooseTableOptionIndex("Pick Lock", doorLabels, doorLabels, doorLabels, allowEscape: true);
                if (doorIndex < 0)
                {
                    return;
                }

                objectId = doors[doorIndex].DoorId;
            }
            else
            {
                var traps = snapshot.Traps.Where(trap => trap.Detected && !trap.Disarmed).ToArray();
                if (traps.Length == 0)
                {
                    log.Add("No detected unarmed traps nearby.");
                    return;
                }

                var trapLabels = traps.Select(trap => $"{trap.Name} at ({trap.X},{trap.Y},{trap.Z})").ToArray();
                var trapIndex = ChooseTableOptionIndex("Disarm Trap", trapLabels, trapLabels, trapLabels, allowEscape: true);
                if (trapIndex < 0)
                {
                    return;
                }

                objectId = traps[trapIndex].TrapId;
            }
        }

        int[]? slotLevels = null;
        if (selectedFeature.Id == "font-of-magic-2" || selectedFeature.Id == "wild-resurgence-5")
        {
            var slotLevel = AskInt("Spell slot level (1-5)", 1, 1, 5);
            slotLevels = new[] { slotLevel };
            if (selectedFeature.Id == "wild-resurgence-5" && optionId is null)
            {
                optionId = "slot-to-wild-shape";
            }
        }

        int? amount = null;
        if (selectedFeature.Id == "lay-on-hands-1")
        {
            var max = Math.Max(1, selectedFeature.RemainingUses ?? 1);
            amount = AskInt("Hit Points to restore", Math.Min(5, max), 1, max);
        }

        Guid? targetId = null;
        var needsTarget = selectedFeature.RequiresTarget ||
            selectedFeature.Id is "lay-on-hands-1" or "bardic-inspiration-1" or "lands-aid" or "wholeness-of-body" or "intimidating-presence" or "favored-enemy-1" or "abjure-foes-9";
        if (needsTarget)
        {
            if (snapshot.InCombat && snapshot.Combat is not null)
            {
                var candidates = snapshot.Combat.Combatants.Where(c => !c.IsDead && c.Hp > 0).ToArray();
                if (candidates.Length == 0)
                {
                    log.Add("No valid target available.");
                    return;
                }

                var targetLabels = candidates.Select(c => $"{c.Name} ({c.Team}, {c.Hp}/{c.MaxHp} HP)").ToArray();
                var targetDescriptions = candidates.Select(c => $"HP {c.Hp}/{c.MaxHp}, AC {c.ArmorClass}, position ({c.X},{c.Y},{c.Z})").ToArray();
                var targetIndex = ChooseTableOptionIndex($"{selectedFeature.Name} Target", targetLabels, targetDescriptions, targetDescriptions, allowEscape: true);
                if (targetIndex < 0)
                {
                    return;
                }

                targetId = candidates[targetIndex].Id;
            }
            else
            {
                var candidates = snapshot.ActiveParty;
                if (candidates.Length == 0)
                {
                    log.Add("No party target available.");
                    return;
                }

                var targetLabels = candidates.Select(c => $"{c.Name} ({c.ClassId} {c.Level}, {c.CurrentHp}/{c.MaxHp} HP)").ToArray();
                var targetDescriptions = candidates.Select(c => $"HP {c.CurrentHp}/{c.MaxHp}").ToArray();
                var targetIndex = ChooseTableOptionIndex($"{selectedFeature.Name} Target", targetLabels, targetDescriptions, targetDescriptions, allowEscape: true);
                if (targetIndex < 0)
                {
                    return;
                }

                targetId = candidates[targetIndex].CharacterId;
            }
        }

        string? spellId = null;
        if (selectedFeature.Id == "divine-intervention-10")
        {
            spellId = AskText("Spell id to invoke (blank cancels)", "cure-wounds").Trim();
            if (string.IsNullOrWhiteSpace(spellId))
            {
                return;
            }
        }
        else if (selectedFeature.Id == "memorize-spell-5")
        {
            var oldSpell = AskText("Prepared spell id to replace (blank cancels)", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(oldSpell))
            {
                return;
            }

            var newSpell = AskText("Spellbook spell id to prepare (blank cancels)", string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(newSpell))
            {
                return;
            }

            optionId = oldSpell;
            spellId = newSpell;
        }

        var response = await this.client.SendAsync(new UseClassFeatureRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            FeatureId = selectedFeature.Id,
            TargetId = targetId ?? (selectedFeature.RequiresTarget ? combatTargetId : null),
            OptionId = optionId,
            SpellId = spellId,
            Amount = amount,
            SlotLevels = slotLevels,
            ObjectId = objectId,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private async Task PromptAndPickpocketAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var optionsResponse = await this.client.SendAsync(new GetPickpocketOptionsRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (optionsResponse is not PickpocketOptionsResponse options)
        {
            log.Add(FormatGameError(optionsResponse));
            return;
        }

        if (options.Targets.Length == 0)
        {
            log.Add("No nearby NPCs or merchants with anything to steal.");
            return;
        }

        ClearScreen();
        var targetLabels = options.Targets.Select(target => $"{target.Name} ({target.Kind})").ToArray();
        var targetDescriptions = options.Targets.Select(target =>
        {
            var items = target.Items.Length == 0
                ? "no items"
                : string.Join(", ", target.Items.Select(item => $"{item.Name} x{item.Quantity}"));
            return $"DC {target.Dc} | {target.Copper} cp | {items}";
        }).ToArray();
        var targetIndex = ChooseTableOptionIndex("Pickpocket Target", targetLabels, targetDescriptions, targetDescriptions, allowEscape: true);
        if (targetIndex < 0)
        {
            return;
        }

        var target = options.Targets[targetIndex];
        var choiceLabels = new List<string>();
        var choiceDescriptions = new List<string>();
        var choiceIds = new List<string>();
        foreach (var item in target.Items)
        {
            choiceLabels.Add($"Steal {item.Name} (x{item.Quantity})");
            choiceDescriptions.Add($"Sleight of Hand DC {target.Dc}");
            choiceIds.Add("item:" + item.ItemId);
        }

        if (target.Copper > 0)
        {
            choiceLabels.Add($"Steal coins ({target.Copper} cp available)");
            choiceDescriptions.Add($"Choose an amount up to {target.Copper} cp.");
            choiceIds.Add("currency");
        }

        var choiceIndex = ChooseTableOptionIndex("What to Steal", choiceLabels, choiceDescriptions, choiceDescriptions, allowEscape: true);
        if (choiceIndex < 0)
        {
            return;
        }

        string? itemId = null;
        var quantity = 0;
        var currencyCopper = 0;
        var chosenId = choiceIds[choiceIndex];
        if (chosenId.StartsWith("item:", StringComparison.Ordinal))
        {
            itemId = chosenId["item:".Length..];
            var available = target.Items.FirstOrDefault(item => string.Equals(item.ItemId, itemId, StringComparison.OrdinalIgnoreCase))?.Quantity ?? 1;
            quantity = available > 1
                ? AskInt($"Quantity (1-{available})", 1, 1, available)
                : 1;
        }
        else
        {
            currencyCopper = AskInt($"Copper to steal (1-{target.Copper})", Math.Min(10, target.Copper), 1, Math.Max(1, target.Copper));
        }

        var response = await this.client.SendAsync(new ExplorationPickpocketRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            TargetId = target.TargetId,
            ItemId = itemId,
            Quantity = quantity,
            CurrencyCopper = currencyCopper,
        });
        if (response is PickpocketActionResponse result)
        {
            if (result.Snapshot is not null)
            {
                onSnapshot(result.Snapshot);
            }

            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private async Task SendUseCharacterOptionAsync(
        Guid gameId,
        string optionId,
        Guid? targetId,
        Guid[]? targetIds,
        string? itemId,
        string? damageType,
        List<string> log,
        Action<GameSnapshotResponse> onSnapshot)
    {
        if (this.playerId is null)
        {
            return;
        }

        var response = await this.client.SendAsync(new UseCharacterOptionRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            OptionId = optionId,
            TargetId = targetId,
            TargetIds = targetIds,
            ItemId = itemId,
            DamageType = damageType,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private async Task HandleCombatOptionActionAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        GameCharacterDetailResponse? detail,
        string optionId,
        Guid? targetId,
        GameCombatantSnapshotMessage[] eligibleAllies,
        List<string> log,
        Action<GameSnapshotResponse> onSnapshot)
    {
        if (string.Equals(optionId, "pact-of-the-blade", StringComparison.OrdinalIgnoreCase))
        {
            var items = detail?.Inventory
                .Where(entry => entry.Quantity > 0)
                .GroupBy(entry => entry.ItemId, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToArray() ?? Array.Empty<GameInventoryEntryMessage>();
            if (items.Length == 0)
            {
                log.Add("No inventory weapons available to bond as a pact weapon.");
                return;
            }

            ClearScreen();
            var itemIndex = ChooseIndex("Pact of the Blade Weapon", items.Select(i => i.Name).ToArray(), items.Select(i => i.Description).ToArray(), allowEscape: true);
            if (itemIndex < 0)
            {
                return;
            }

            var damageChoices = new[] { "Keep weapon damage type", "Necrotic", "Psychic", "Radiant" };
            ClearScreen();
            var damageIndex = ChooseIndex("Pact Weapon Damage Type", damageChoices, null, allowEscape: true);
            if (damageIndex < 0)
            {
                return;
            }

            var damageType = damageIndex == 0 ? null : damageChoices[damageIndex].ToLowerInvariant();
            await this.SendUseCharacterOptionAsync(gameId, optionId, null, null, items[itemIndex].ItemId, damageType, log, onSnapshot);
            return;
        }

        if (string.Equals(optionId, "gaze-of-two-minds", StringComparison.OrdinalIgnoreCase))
        {
            if (eligibleAllies.Length == 0)
            {
                log.Add("No willing ally is within reach for Gaze of Two Minds.");
                return;
            }

            ClearScreen();
            var allyIndex = ChooseIndex("Gaze of Two Minds Target", eligibleAllies.Select(a => a.Name).ToArray(), eligibleAllies.Select(a => $"HP {a.Hp}/{a.MaxHp}").ToArray(), allowEscape: true);
            if (allyIndex < 0)
            {
                return;
            }

            await this.SendUseCharacterOptionAsync(gameId, optionId, eligibleAllies[allyIndex].Id, null, null, null, log, onSnapshot);
            return;
        }

        if (string.Equals(optionId, "gift-of-the-protectors", StringComparison.OrdinalIgnoreCase))
        {
            var partyOptions = snapshot.ActiveParty
                .Select(member => new CreationOptionMessage
                {
                    Id = member.CharacterId.ToString(),
                    Label = member.Name,
                    Description = $"HP {member.CurrentHp}/{member.MaxHp}",
                })
                .ToArray();
            if (partyOptions.Length == 0)
            {
                log.Add("No party members available to name on the Book of Shadows page.");
                return;
            }

            var picked = this.PromptMultiOptions(
                partyOptions,
                "Gift of the Protectors",
                "Choose creatures to name on the Book of Shadows page.",
                defaultCount: 1,
                minCount: 1,
                maxCount: partyOptions.Length,
                allowEscape: true);
            if (picked is null)
            {
                return;
            }

            var wardIds = picked.Select(Guid.Parse).ToArray();
            await this.SendUseCharacterOptionAsync(gameId, optionId, null, wardIds, null, null, log, onSnapshot);
            return;
        }

        if (string.Equals(optionId, "familiar-attack", StringComparison.OrdinalIgnoreCase))
        {
            var familiarTarget = targetId ?? this.PromptCombatTarget(snapshot, "Familiar Attack Target", includeDefaultTriggerSubject: false);
            if (familiarTarget is null)
            {
                return;
            }

            await this.SendUseCharacterOptionAsync(gameId, optionId, familiarTarget, null, null, null, log, onSnapshot);
            return;
        }

        if (string.Equals(optionId, "investment-resistance", StringComparison.OrdinalIgnoreCase))
        {
            var damageTypes = new[] { "Acid", "Bludgeoning", "Cold", "Fire", "Force", "Lightning", "Necrotic", "Piercing", "Poison", "Psychic", "Radiant", "Slashing", "Thunder" };
            ClearScreen();
            var damageIndex = ChooseIndex("Familiar Resistance Damage Type", damageTypes, null, allowEscape: true);
            if (damageIndex < 0)
            {
                return;
            }

            await this.SendUseCharacterOptionAsync(gameId, optionId, null, null, null, damageTypes[damageIndex].ToLowerInvariant(), log, onSnapshot);
            return;
        }

        await this.SendUseCharacterOptionAsync(gameId, optionId, targetId, null, null, null, log, onSnapshot);
    }

    private async Task<GameSnapshotResponse?> ShowInventoryAsync(Guid gameId)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var controller = new InventoryFlowController(
            this.playerId.Value,
            gameId,
            new ClientInventoryTransport(this.client),
            this.inventoryViewState);
        if (!await controller.LoadAsync())
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(controller.ErrorMessage ?? "Could not load inventory.")}[/]");
            Pause();
            return null;
        }

        var latestSnapshot = controller.LatestSnapshot;
        while (true)
        {
            this.inventoryViewState = controller.ViewState;
            var detail = controller.Detail!;
            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]{Markup.Escape(detail.Name)} - Inventory[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(controller.GetHeaderSummary())}[/]");
            var visible = controller.GetVisibleEntries();
            if (visible.Count == 0)
            {
                AnsiConsole.MarkupLine("[grey]No items match the current search/filter.[/]");
            }
            else
            {
                var table = new Table()
                    .AddColumn("Item")
                    .AddColumn("Qty")
                    .AddColumn("Type")
                    .AddColumn("Equipped")
                    .AddColumn("Attuned")
                    .AddColumn("Charges")
                    .AddColumn("Weight")
                    .AddColumn("Value");
                foreach (var entry in visible)
                {
                    table.AddRow(
                        Markup.Escape(entry.Name + (entry.IsContainer ? $" [container: {InventoryFlowController.FormatContainerContentsSummary(entry)}]" : string.Empty)),
                        entry.Quantity.ToString(CultureInfo.InvariantCulture),
                        Markup.Escape(entry.Detail?.Type ?? "-"),
                        entry.EquippedSlot is { } slot ? Markup.Escape(InventoryFlowController.FormatSlot(slot)) : "-",
                        entry.Attuned ? "Yes" : "No",
                        entry.Charges > 0 ? entry.Charges.ToString(CultureInfo.InvariantCulture) : "-",
                        $"{entry.Weight:0.##} lb",
                        Markup.Escape(entry.Detail is null ? "-" : ItemDetailFormatter.FormatCopper(entry.Detail.ValueCopper)));
                }

                AnsiConsole.Write(table);
            }

            if (detail.Equipped.Length > 0)
            {
                AnsiConsole.MarkupLine("[bold]Equipped:[/] " + Markup.Escape(string.Join(", ", detail.Equipped.Select(item => $"{InventoryFlowController.FormatSlot(item.Slot)}: {item.Name}"))));
            }

            var labels = new List<string>
            {
                $"Search… (current: \"{controller.Search}\")",
                $"Filter: {InventoryFlowController.GetFilterLabel(controller.Filter)} (change)",
                $"Sort… (current: {InventoryFlowController.GetSortLabel(controller.Sort)})",
            };
            labels.AddRange(visible.Select(FormatInventoryListLabel));
            labels.Add("Back");
            var choice = ChooseIndex("Inventory (Esc backs out)", labels, null, true);
            if (choice < 0)
            {
                this.inventoryViewState = controller.ViewState;
                return latestSnapshot;
            }

            if (choice == 0)
            {
                controller.SetSearch(AskText("Search items (blank clears):", controller.Search));
                continue;
            }

            if (choice == 1)
            {
                controller.CycleFilter();
                continue;
            }

            if (choice == 2)
            {
                PromptInventorySort(controller);
                continue;
            }

            if (choice == labels.Count - 1)
            {
                this.inventoryViewState = controller.ViewState;
                return latestSnapshot;
            }

            var selected = visible[choice - 3];
            await this.ShowInventoryItemDetailAsync(gameId, controller, selected.EntryId);
            if (controller.LatestSnapshot is not null)
            {
                latestSnapshot = controller.LatestSnapshot;
            }
        }
    }

    private static string FormatInventoryListLabel(GameInventoryEntryMessage entry)
    {
        var markers = new List<string>();
        if (entry.EquippedSlot is { } slot)
        {
            markers.Add($"equipped: {InventoryFlowController.FormatSlot(slot)}");
        }

        if (entry.Attuned)
        {
            markers.Add("attuned");
        }

        if (entry.IsContainer)
        {
            markers.Add($"container: {InventoryFlowController.FormatContainerContentsSummary(entry)}");
        }

        if (entry.Charges > 0)
        {
            markers.Add($"{entry.Charges} charges");
        }

        var suffix = markers.Count > 0 ? $" [{string.Join(", ", markers)}]" : string.Empty;
        return $"{entry.Name} x{entry.Quantity}{suffix}";
    }

    private static void PromptInventorySort(InventoryFlowController controller)
    {
        var values = Enum.GetValues<InventorySort>();
        var labels = values.Select(InventoryFlowController.GetSortLabel).ToArray();
        var idx = ChooseIndex("Sort inventory by", labels, null, true);
        if (idx >= 0)
        {
            controller.SetSort(values[idx]);
        }
    }

    private static void PrintInventoryResult(InventoryActionResult result)
    {
        AnsiConsole.MarkupLine($"[{(result.Success ? "green" : "red")}]{Markup.Escape(result.Message)}[/]");
    }

    private static void WriteItemDetailPanels(
        string? description,
        IReadOnlyList<string> detailLines,
        IReadOnlyList<string> comparisonLines)
    {
        if (!string.IsNullOrWhiteSpace(description))
        {
            AnsiConsole.Write(new Panel(Markup.Escape(description)) { Header = new PanelHeader("DESCRIPTION"), Expand = true });
        }

        AnsiConsole.Write(new Panel(Markup.Escape(string.Join('\n', detailLines))) { Header = new PanelHeader("DETAIL"), Expand = true });
        if (comparisonLines.Count > 0)
        {
            AnsiConsole.Write(new Panel(Markup.Escape(string.Join('\n', comparisonLines))) { Header = new PanelHeader("COMPARISON"), Expand = true });
        }
    }

    private async Task ShowInventoryItemDetailAsync(Guid gameId, InventoryFlowController controller, string entryId)
    {
        while (true)
        {
            var detail = controller.Detail;
            if (detail is null)
            {
                return;
            }

            var entry = detail.Inventory.FirstOrDefault(item => string.Equals(item.EntryId, entryId, StringComparison.Ordinal));
            if (entry is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]{Markup.Escape(entry.Name)}[/]").LeftJustified());
            var statusParts = new List<string> { $"Quantity: {entry.Quantity}" };
            if (entry.EquippedSlot is { } equippedSlot)
            {
                statusParts.Add($"Equipped: {InventoryFlowController.FormatSlot(equippedSlot)}");
            }

            if (entry.Attuned)
            {
                statusParts.Add("Attuned");
            }

            if (entry.RequiresAttunement)
            {
                statusParts.Add(string.IsNullOrWhiteSpace(entry.AttunementPrerequisite)
                    ? "Requires attunement"
                    : $"Requires attunement ({entry.AttunementPrerequisite})");
            }

            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(string.Join(" | ", statusParts))}[/]");
            var detailLines = ItemDetailFormatter.BuildDetailLines(entry.Detail, entry.Quantity, entry.Charges, entry.Attuned, entry.IsCursed, entry.IsUsable);
            var comparisonLines = ItemDetailFormatter.BuildComparisonLines(detail, entry);
            WriteItemDetailPanels(entry.Description, detailLines, comparisonLines);

            var actions = controller.GetItemActions(entry);
            var labels = actions
                .Select(action => action.Enabled
                    ? action.Label
                    : $"{action.Label} — unavailable: {action.DisabledReason}")
                .Append("Back")
                .ToList();
            var choice = ChooseIndex("Item Actions (Esc backs out)", labels, null, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            var selectedAction = actions[choice];
            if (!selectedAction.Enabled)
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(selectedAction.DisabledReason ?? "Action is unavailable.")}[/]");
                Pause();
                continue;
            }

            switch (selectedAction.Kind)
            {
                case "equip":
                {
                    var slotOptions = controller.GetEquipSlotOptions(entry);
                    var slotIndex = ChooseIndex(
                        $"Equip {entry.Name} — choose slot",
                        slotOptions.Select(option => option.Label).ToArray(),
                        null,
                        true);
                    if (slotIndex >= 0 && slotIndex < slotOptions.Count)
                    {
                        var result = await controller.EquipAsync(entry.EntryId, slotOptions[slotIndex].Slot);
                        PrintInventoryResult(result);
                        Pause();
                    }

                    break;
                }

                case "unequip":
                {
                    var result = await controller.UnequipAsync(entry.EntryId, entry.EquippedSlot);
                    PrintInventoryResult(result);
                    Pause();
                    break;
                }

                case "attune":
                {
                    var details = $"Attune to {entry.Name}? This completes a 1-hour Short Rest for the active party (shared time advances and living active party members gain Short Rest recovery). Only {detail.Name} becomes attuned.";
                    if (!string.IsNullOrWhiteSpace(entry.AttunementPrerequisite))
                    {
                        details += $" Requires {entry.AttunementPrerequisite}.";
                    }

                    if (Confirm(details))
                    {
                        var result = await controller.AttuneAsync(entry.EntryId);
                        PrintInventoryResult(result);
                        Pause();
                    }

                    break;
                }

                case "end-attune":
                {
                    var details = $"End attunement to {entry.Name}? This completes a 1-hour Short Rest for the active party (shared time advances and living active party members gain Short Rest recovery).";
                    if (Confirm(details))
                    {
                        var result = await controller.EndAttunementAsync(entry.EntryId);
                        PrintInventoryResult(result);
                        Pause();
                    }

                    break;
                }

                case "container":
                    await this.ShowContainerAsync(controller, entry.EntryId);
                    break;

                case "move-container":
                    await this.PromptMoveToContainerAsync(controller, entry);
                    break;

                case "use":
                    await this.PromptUseInventoryItemAsync(gameId, controller, entry);
                    break;

                case "use-tool":
                {
                    if (this.playerId is null)
                    {
                        break;
                    }

                    var toolResponse = await this.client.SendAsync(new UseToolRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        ItemId = entry.ItemId,
                        Dc = 15,
                    });
                    if (toolResponse is GameActionResponse toolAction)
                    {
                        AnsiConsole.MarkupLine($"[{(toolAction.Success ? "green" : "red")}]{Markup.Escape(toolAction.Message)}[/]");
                    }
                    else
                    {
                        var toolError = FormatGameError(toolResponse);
                        AnsiConsole.MarkupLine($"[red]{Markup.Escape(toolError)}[/]");
                    }

                    Pause();
                    break;
                }

                case "assign-hotbar":
                {
                    if (controller.Detail is { } inventoryDetail)
                    {
                        var assignment = new HotbarSlotAssignment
                        {
                            Kind = HotbarActionKind.Item,
                            ContentId = entry.ItemId,
                            DisplayName = entry.Name,
                        };
                        var outcome = this.PromptAssignToHotbar(inventoryDetail, assignment);
                        if (!string.IsNullOrWhiteSpace(outcome.Message))
                        {
                            AnsiConsole.MarkupLine($"[green]{Markup.Escape(outcome.Message)}[/]");
                            Pause();
                        }
                    }

                    break;
                }

                case "drop":
                {
                    var quantity = entry.Quantity > 1
                        ? AskInt($"Quantity to drop (1-{entry.Quantity})", 1, 1, entry.Quantity)
                        : 1;
                    var result = await controller.DropAsync(entry.EntryId, quantity);
                    PrintInventoryResult(result);
                    Pause();
                    break;
                }
            }
        }
    }

    private async Task PromptMoveToContainerAsync(InventoryFlowController controller, GameInventoryEntryMessage entry)
    {
        var containers = (controller.Detail?.Inventory ?? Array.Empty<GameInventoryEntryMessage>())
            .Where(candidate => candidate.IsContainer && !string.Equals(candidate.EntryId, entry.EntryId, StringComparison.Ordinal))
            .ToArray();
        if (containers.Length == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No containers available.[/]");
            Pause();
            return;
        }

        var labels = containers
            .Select(container => $"{container.Name} — {InventoryFlowController.GetContainerHeaderText(container)}")
            .Append("Back")
            .ToList();
        var idx = ChooseIndex($"Move {entry.Name} into container", labels, null, true);
        if (idx < 0 || idx >= containers.Length)
        {
            return;
        }

        var container = containers[idx];
        if (!entry.IsEligible(container.Detail))
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape($"{container.Name} does not accept {entry.Name}.")}[/]");
            Pause();
            return;
        }

        var max = InventoryFlowController.GetMaxMoveQuantity(container, entry);
        if (max <= 0)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape($"{container.Name} has no remaining capacity for {entry.Name}.")}[/]");
            Pause();
            return;
        }

        var quantity = AskInt($"Quantity to move (1-{max})", max, 1, max);
        var result = await controller.MoveIntoContainerAsync(container.EntryId, entry.EntryId, quantity);
        PrintInventoryResult(result);
        Pause();
    }

    private async Task PromptUseInventoryItemAsync(Guid gameId, InventoryFlowController controller, GameInventoryEntryMessage entry)
    {
        if (this.playerId is null)
        {
            return;
        }

        var snapshotResponse = await this.client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (snapshotResponse is not GameSnapshotResponse snapshot)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(FormatGameError(snapshotResponse))}[/]");
            Pause();
            return;
        }

        if (entry.TargetsEnemy && !snapshot.InCombat)
        {
            AnsiConsole.MarkupLine("[red]Offensive items can only be used in combat.[/]");
            Pause();
            return;
        }

        Guid? targetId;
        if (entry.TargetsEnemy)
        {
            var enemies = snapshot.Combat?.Combatants
                .Where(combatant => !combatant.IsPlayerCharacter && combatant.Hp > 0)
                .ToArray() ?? Array.Empty<GameCombatantSnapshotMessage>();
            if (enemies.Length == 0)
            {
                AnsiConsole.MarkupLine("[red]No enemy target is available.[/]");
                Pause();
                return;
            }

            if (enemies.Length == 1)
            {
                targetId = enemies[0].Id;
            }
            else
            {
                var targetIndex = ChooseIndex(
                    $"Use {entry.Name} on",
                    enemies.Select(enemy => $"{enemy.Name} (HP {enemy.Hp}/{enemy.MaxHp})").ToArray(),
                    null,
                    true);
                if (targetIndex < 0)
                {
                    return;
                }

                targetId = enemies[targetIndex].Id;
            }
        }
        else if (snapshot.ActiveParty.Length > 1 && !ItemUseText.IsConsumable(entry))
        {
            var partyLabels = snapshot.ActiveParty.Select(member => member.Name).ToArray();
            var partyDescriptions = snapshot.ActiveParty
                .Select(member => $"HP {member.CurrentHp}/{member.MaxHp} | AC {member.ArmorClass} | {member.ClassId} {member.Level}")
                .ToArray();
            var targetIndex = ChooseIndex($"Use {entry.Name} on", partyLabels, partyDescriptions, true);
            if (targetIndex < 0)
            {
                return;
            }

            targetId = snapshot.ActiveParty[targetIndex].CharacterId;
        }
        else
        {
            targetId = controller.Detail?.CharacterId ?? snapshot.ActiveParty.FirstOrDefault()?.CharacterId;
        }

        var result = await controller.UseItemAsync(entry.ItemId, targetId);
        PrintInventoryResult(result);
        Pause();
    }

    private async Task ShowContainerAsync(InventoryFlowController controller, string containerEntryId)
    {
        var search = string.Empty;
        while (true)
        {
            var container = controller.GetContainerEntry(containerEntryId);
            if (container is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]{Markup.Escape(controller.Detail?.Name ?? "Inventory")} - {Markup.Escape(container.Name)}[/]").LeftJustified());
            if (!string.IsNullOrWhiteSpace(container.Description))
            {
                AnsiConsole.MarkupLine($"[grey]{Markup.Escape(container.Description)}[/]");
            }

            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(InventoryFlowController.GetContainerHeaderText(container))}[/]");
            var contents = InventoryFlowController.GetVisibleContainerContents(container, search);
            if (contents.Count == 0)
            {
                AnsiConsole.MarkupLine("[grey]No container contents match.[/]");
            }
            else
            {
                var contentsTable = new Table()
                    .AddColumn("Contents")
                    .AddColumn("Qty")
                    .AddColumn("Type")
                    .AddColumn("Charges")
                    .AddColumn("Weight");
                foreach (var content in contents)
                {
                    contentsTable.AddRow(
                        Markup.Escape(content.Name),
                        content.Quantity.ToString(CultureInfo.InvariantCulture),
                        Markup.Escape(content.Detail?.Type ?? "-"),
                        content.Charges > 0 ? content.Charges.ToString(CultureInfo.InvariantCulture) : "-",
                        $"{content.Weight:0.##} lb");
                }

                AnsiConsole.Write(contentsTable);
            }

            var labels = new List<string>
            {
                $"Search contents… (current: \"{search}\")",
                controller.InCombat
                    ? "Put item into container… — unavailable: Cannot rearrange inventory during combat."
                    : "Put item into container…",
            };
            labels.AddRange(contents.Select(content => $"Inspect / take: {content.Name} x{content.Quantity}"));
            labels.Add("Back");
            var choice = ChooseIndex($"Container: {container.Name} (Esc backs out)", labels, null, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            if (choice == 0)
            {
                search = AskText("Search contents (blank clears):", search);
                continue;
            }

            if (choice == 1)
            {
                if (controller.InCombat)
                {
                    AnsiConsole.MarkupLine("[red]Cannot rearrange inventory during combat.[/]");
                    Pause();
                    continue;
                }

                await this.PromptPutItemIntoContainerAsync(controller, containerEntryId);
                continue;
            }

            var selected = contents[choice - 2];
            await this.ShowContainerItemAsync(controller, containerEntryId, selected.EntryId);
        }
    }

    private async Task ShowContainerItemAsync(InventoryFlowController controller, string containerEntryId, string containedEntryId)
    {
        while (true)
        {
            var container = controller.GetContainerEntry(containerEntryId);
            var content = container?.Contents.FirstOrDefault(item => string.Equals(item.EntryId, containedEntryId, StringComparison.Ordinal));
            if (container is null || content is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]{Markup.Escape(container.Name)} - {Markup.Escape(content.Name)}[/]").LeftJustified());
            var detailLines = ItemDetailFormatter.BuildDetailLines(content.Detail, content.Quantity, content.Charges, content.Attuned, content.IsCursed);
            var comparisonLines = ItemDetailFormatter.BuildComparisonLines(controller.Detail, content);
            WriteItemDetailPanels(content.Description, detailLines, comparisonLines);
            var takeEnabled = !controller.InCombat;
            var labels = new List<string>
            {
                takeEnabled ? "Take out…" : "Take out… — unavailable: Cannot rearrange inventory during combat.",
                "Back",
            };
            var choice = ChooseIndex("Container Item", labels, null, true);
            if (choice < 0 || choice == 1)
            {
                return;
            }

            if (!takeEnabled)
            {
                AnsiConsole.MarkupLine("[red]Cannot rearrange inventory during combat.[/]");
                Pause();
                continue;
            }

            var quantity = content.Quantity > 1
                ? AskInt($"Quantity to take out (1-{content.Quantity})", content.Quantity, 1, content.Quantity)
                : 1;
            var result = await controller.TakeFromContainerAsync(containerEntryId, containedEntryId, quantity);
            PrintInventoryResult(result);
            Pause();
            return;
        }
    }

    private async Task PromptPutItemIntoContainerAsync(InventoryFlowController controller, string containerEntryId)
    {
        var search = string.Empty;
        while (true)
        {
            var container = controller.GetContainerEntry(containerEntryId);
            if (container is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]Put item into {Markup.Escape(container.Name)}[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(InventoryFlowController.GetContainerHeaderText(container))}[/]");
            var eligible = controller.GetEligibleItemsForContainer(container, search);
            if (eligible.Count == 0)
            {
                AnsiConsole.MarkupLine("[grey]No eligible top-level items match.[/]");
            }

            var labels = new List<string> { $"Search items… (current: \"{search}\")" };
            labels.AddRange(eligible.Select(item => $"{item.Name} x{item.Quantity} ({item.Detail?.Type ?? "?"})"));
            labels.Add("Back");
            var choice = ChooseIndex("Choose item to put in container (Esc backs out)", labels, null, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            if (choice == 0)
            {
                search = AskText("Search items (blank clears):", search);
                continue;
            }

            var selected = eligible[choice - 1];
            var max = InventoryFlowController.GetMaxMoveQuantity(container, selected);
            if (max <= 0)
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape($"{container.Name} has no remaining capacity for {selected.Name}.")}[/]");
                Pause();
                continue;
            }

            var quantity = AskInt($"Quantity (1-{max})", max, 1, max);
            var result = await controller.MoveIntoContainerAsync(container.EntryId, selected.EntryId, quantity);
            PrintInventoryResult(result);
            Pause();
            return;
        }
    }

    private void CycleMapRenderMode(List<string> log)
    {
        this.mapRenderMode = TileRendererCatalog.NextMode(this.mapRenderMode, this.availableMapRenderModes);
        this.settings.MapRenderMode = this.mapRenderMode;
        this.PersistSettings();
        log.Add($"Map renderer: {this.FormatMapRenderMode()}.");
    }

    private string FormatMapRenderMode()
        => TileRendererCatalog.FormatDisplayName(this.mapRenderMode);

    private async Task<bool> TryHandlePendingCombatReactionAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log)
    {
        if (this.playerId is null || snapshot.Combat?.PendingReaction is not { } pending)
        {
            return false;
        }

        var ownsReactor = snapshot.ActiveParty.Any(member => member.CharacterId == pending.ReactorId && member.OwnerId == this.playerId.Value);
        if (!ownsReactor)
        {
            return false;
        }

        var title = pending.Kind == 0 ? "Opportunity Attack" : "Readied Action";
        var detail = string.IsNullOrWhiteSpace(pending.ReadiedPayloadSummary)
            ? pending.Summary
            : $"{pending.Summary} — {pending.ReadiedPayloadSummary}";
        var labels = new[]
        {
            pending.Kind == 0 ? "Make Opportunity Attack" : $"Use Readied Action ({pending.ReadiedPayloadSummary ?? "action"})",
            "Pass",
        };
        var descriptions = new[]
        {
            $"{detail} (target: {pending.TriggerSubjectName})",
            "Decline this reaction.",
        };
        ClearScreen();
        var idx = ChooseTableOptionIndex(title, labels, descriptions, allowEscape: true);
        if (idx < 0)
        {
            idx = 1;
        }

        var response = await this.client.SendAsync(new CombatReactionRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            PendingReactionId = pending.PendingReactionId,
            Accept = idx == 0,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }

        return true;
    }

    private async Task HandleCombatSpecialActionAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Guid? targetId,
        List<string> log,
        Action<GameSnapshotResponse> onSnapshot)
    {
        if (this.playerId is null)
        {
            return;
        }

        if (!this.IsMyCombatTurn(snapshot, out var currentActorName))
        {
            log.Add($"It is currently {currentActorName}'s turn.");
            return;
        }

        var actionSpecs = new List<(string Id, string Label, string Description)>
        {
            ("dash", "Dash", CombatUiText.DescribeSpecialAction("dash")),
            ("dodge", "Dodge", CombatUiText.DescribeSpecialAction("dodge")),
            ("disengage", "Disengage", CombatUiText.DescribeSpecialAction("disengage")),
            ("flee", "Flee / Withdraw", CombatUiText.DescribeSpecialAction("flee")),
            ("hide", "Hide", CombatUiText.DescribeSpecialAction("hide")),
        };
        var activeCombatant = snapshot.Combat?.Combatants.FirstOrDefault(combatant => combatant.IsCurrentTurn);
        if (activeCombatant?.ActiveEffects.Any(effect => string.Equals(effect.Name, "Prone", StringComparison.OrdinalIgnoreCase) || string.Equals(effect.ConditionId, "prone", StringComparison.OrdinalIgnoreCase)) == true)
        {
            actionSpecs.Add(("stand", "Stand Up", CombatUiText.DescribeSpecialAction("stand")));
        }

        var eligibleAllies = activeCombatant is null
            ? Array.Empty<GameCombatantSnapshotMessage>()
            : snapshot.Combat!.Combatants
                .Where(combatant =>
                    combatant.Id != activeCombatant.Id &&
                    string.Equals(combatant.Team, activeCombatant.Team, StringComparison.OrdinalIgnoreCase) &&
                    !combatant.IsDead &&
                    combatant.Hp > 0)
                .ToArray();
        var activeDetail = activeCombatant is null
            ? null
            : await this.FetchCharacterDetailAsync(gameId, activeCombatant.Id, log);
        var disabledReasons = new Dictionary<int, string>();
        var helpIndex = actionSpecs.Count;
        actionSpecs.Add(("help", "Help Ally", CombatUiText.DescribeSpecialAction("help")));
        if (eligibleAllies.Length == 0)
        {
            disabledReasons[helpIndex] = "no eligible ally";
        }

        if (targetId is not null)
        {
            actionSpecs.Add(("shove", "Shove Target", CombatUiText.DescribeSpecialAction("shove")));
            actionSpecs.Add(("grapple", "Grapple Target", CombatUiText.DescribeSpecialAction("grapple")));
        }

        actionSpecs.Add(("search", "Search Area", "Use a Wisdom skill (Insight/Medicine/Perception/Survival) to find hidden traps, secret doors, and hidden creatures."));
        actionSpecs.Add(("study", "Study Target", "Use an Intelligence skill (Arcana/History/Investigation/Nature/Religion) to analyze a target (DC 15)."));
        var utilizeOptions = BuildUtilizeObjectOptions(snapshot, activeCombatant);
        actionSpecs.Add(("utilize", "Utilize Object", "Use a nearby door, detected trap, or ground loot."));
        if (utilizeOptions.Count == 0)
        {
            disabledReasons[actionSpecs.Count - 1] = "no nearby objects";
        }

        actionSpecs.Add(("ready", "Ready Action", "Prepare an action or movement for a perceivable trigger using your Reaction."));
        if (activeCombatant?.ReadiedAction is not null)
        {
            disabledReasons[actionSpecs.Count - 1] = "already have a readied action";
        }

        var activatableOptionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "pact-of-the-blade", "gaze-of-two-minds", "gift-of-the-protectors", "familiar-attack", "investment-resistance",
        };
        foreach (var optionAction in activeDetail?.OptionActions.Where(action => activatableOptionIds.Contains(action.Id)) ?? Array.Empty<GameOptionActionMessage>())
        {
            var activation = string.IsNullOrWhiteSpace(optionAction.Activation) ? optionAction.Kind : optionAction.Activation;
            actionSpecs.Add(("option:" + optionAction.Id, optionAction.Name, $"{activation} | {optionAction.Description}"));
            if (optionAction.RemainingUses is { } remaining && remaining <= 0)
            {
                disabledReasons[actionSpecs.Count - 1] = "no uses remaining";
            }
        }

        ClearScreen();
        var idx = ChooseTableOptionIndex(
            "Combat Actions",
            actionSpecs.Select(a => a.Label).ToArray(),
            actionSpecs.Select(a => a.Description).ToArray(),
            allowEscape: true,
            disabledReasons: disabledReasons);
        if (idx < 0)
        {
            return;
        }

        var action = actionSpecs[idx].Id;
        if (action == "ready")
        {
            var readyRequest = await this.PromptReadyRequestAsync(gameId, snapshot, targetId, log);
            if (readyRequest is null)
            {
                return;
            }

            var readyResponse = await this.client.SendAsync(readyRequest);
            if (readyResponse is GameActionResponse readyResult)
            {
                onSnapshot(readyResult.Snapshot);
                log.Add(readyResult.Message);
            }
            else
            {
                log.Add(FormatGameError(readyResponse));
            }

            return;
        }

        if (action.StartsWith("option:", StringComparison.Ordinal))
        {
            await this.HandleCombatOptionActionAsync(
                gameId,
                snapshot,
                activeDetail,
                action["option:".Length..],
                targetId,
                eligibleAllies,
                log,
                onSnapshot);
            return;
        }

        if (action == "search")
        {
            var skillId = this.PromptSkillChoice("Search Skill", new[]
            {
                ("insight", "Insight (Wisdom)"),
                ("medicine", "Medicine (Wisdom)"),
                ("perception", "Perception (Wisdom)"),
                ("survival", "Survival (Wisdom)"),
            });
            if (skillId is null)
            {
                return;
            }

            await this.SendCombatSpecialActionAsync(gameId, "search", skillId, null, null, null, log, onSnapshot);
            return;
        }

        if (action == "study")
        {
            var skillId = this.PromptSkillChoice("Study Skill", new[]
            {
                ("arcana", "Arcana (Intelligence)"),
                ("history", "History (Intelligence)"),
                ("investigation", "Investigation (Intelligence)"),
                ("nature", "Nature (Intelligence)"),
                ("religion", "Religion (Intelligence)"),
            });
            if (skillId is null)
            {
                return;
            }

            var target = this.PromptCombatTarget(snapshot, "Study Target", includeDefaultTriggerSubject: false);
            if (target is null)
            {
                return;
            }

            await this.SendCombatSpecialActionAsync(gameId, "study", skillId, target.Value, null, null, log, onSnapshot);
            return;
        }

        if (action == "utilize")
        {
            if (utilizeOptions.Count == 0)
            {
                log.Add("No nearby objects to utilize.");
                return;
            }

            ClearScreen();
            var objectIndex = ChooseTableOptionIndex(
                "Utilize Object",
                utilizeOptions.Select(option => option.Label).ToArray(),
                utilizeOptions.Select(option => option.Description).ToArray(),
                allowEscape: true);
            if (objectIndex < 0)
            {
                return;
            }

            var selected = utilizeOptions[objectIndex];
            await this.SendCombatSpecialActionAsync(gameId, "utilize", null, null, selected.ObjectId, selected.Operation, log, onSnapshot);
            return;
        }

        Guid? requestTargetId = null;
        if (action == "help")
        {
            ClearScreen();
            var allyLabels = eligibleAllies.Select(ally => ally.Name).ToArray();
            var allyDescriptions = eligibleAllies
                .Select(ally =>
                {
                    var status = FormatCombatantStatusSummary(ally);
                    return $"HP {ally.Hp}/{ally.MaxHp} | AC {ally.ArmorClass}{(string.IsNullOrWhiteSpace(status) ? string.Empty : $" | {status}")}";
                })
                .ToArray();
            var allyIndex = ChooseTableOptionIndex("Help Ally", allyLabels, allyDescriptions, allowEscape: true);
            if (allyIndex < 0)
            {
                return;
            }

            requestTargetId = eligibleAllies[allyIndex].Id;
        }
        else if (action is "shove" or "grapple")
        {
            requestTargetId = targetId;
        }

        await this.SendCombatSpecialActionAsync(gameId, action, null, requestTargetId, null, null, log, onSnapshot);
    }

    private async Task SendCombatSpecialActionAsync(
        Guid gameId,
        string action,
        string? skillId,
        Guid? targetId,
        string? objectId,
        string? operation,
        List<string> log,
        Action<GameSnapshotResponse> onSnapshot)
    {
        if (this.playerId is null)
        {
            return;
        }

        var response = await this.client.SendAsync(new CombatSpecialActionRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            Action = action,
            TargetId = targetId,
            SkillId = skillId,
            ObjectId = objectId,
            Operation = operation,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private string? PromptSkillChoice(string title, IReadOnlyList<(string Id, string Label)> skills)
    {
        ClearScreen();
        var index = ChooseTableOptionIndex(
            title,
            skills.Select(skill => skill.Label).ToArray(),
            skills.Select(skill => $"Roll {skill.Label}.").ToArray(),
            allowEscape: true);
        return index < 0 ? null : skills[index].Id;
    }

    private Guid? PromptCombatTarget(
        GameSnapshotResponse snapshot,
        string title,
        bool includeDefaultTriggerSubject)
    {
        if (snapshot.Combat is null)
        {
            return null;
        }

        var targets = snapshot.Combat.Combatants.Where(c => !c.IsDead && c.Hp > 0).ToArray();
        if (targets.Length == 0)
        {
            return null;
        }

        var labels = new List<string>();
        var descriptions = new List<string>();
        var ids = new List<Guid?>();
        if (includeDefaultTriggerSubject)
        {
            labels.Add("Trigger subject (default)");
            descriptions.Add("Use the creature that triggered the readied action.");
            ids.Add(null);
        }

        foreach (var target in targets)
        {
            var status = FormatCombatantStatusSummary(target);
            labels.Add(target.Name);
            descriptions.Add($"HP {target.Hp}/{target.MaxHp} | AC {target.ArmorClass} | Team {target.Team}{(string.IsNullOrWhiteSpace(status) ? string.Empty : $" | {status}")}");
            ids.Add(target.Id);
        }

        ClearScreen();
        var index = ChooseTableOptionIndex(title, labels, descriptions, allowEscape: true);
        if (index < 0)
        {
            return null;
        }

        return ids[index];
    }

    private List<(string ObjectId, string Operation, string Label, string Description)> BuildUtilizeObjectOptions(
        GameSnapshotResponse snapshot,
        GameCombatantSnapshotMessage? actor)
    {
        var options = new List<(string ObjectId, string Operation, string Label, string Description)>();
        if (actor is null)
        {
            return options;
        }

        foreach (var door in snapshot.Doors)
        {
            if (door.Secret && !door.Discovered)
            {
                continue;
            }

            var distance = CombatTacticalPreview.ChebyshevTiles(actor.X, actor.Y, door.X, door.Y);
            var state = DoorInteractionExperience.FormatDoorState(door);
            if (door.Locked && !door.Unlocked)
            {
                options.Add(($"door:{door.DoorId}", "pick", $"Door {door.DoorId} ({door.X},{door.Y}) — pick lock", $"Pick lock (Sleight of Hand) | distance {distance * 5} ft | {state}"));
            }
            else
            {
                var operation = door.Open ? "close" : "open";
                options.Add(($"door:{door.DoorId}", operation, $"Door {door.DoorId} ({door.X},{door.Y}) — {operation}", $"{operation} door | distance {distance * 5} ft | {state}"));
            }
        }

        foreach (var trap in snapshot.Traps)
        {
            if (!trap.Detected || trap.Disarmed)
            {
                continue;
            }

            var distance = trap.X >= 0 && trap.Y >= 0 ? CombatTacticalPreview.ChebyshevTiles(actor.X, actor.Y, trap.X, trap.Y) : -1;
            var distanceText = distance >= 0 ? $"{distance * 5} ft" : "unknown";
            options.Add(($"trap:{trap.TrapId}", "disarm", $"Trap {trap.Name} ({trap.TrapId}) — disarm", $"Disarm trap (DC {trap.DisarmDC}) | distance {distanceText}"));
        }

        foreach (var loot in snapshot.Loot)
        {
            var distance = CombatTacticalPreview.ChebyshevTiles(actor.X, actor.Y, loot.X, loot.Y);
            options.Add(($"loot:{loot.LootId}", "pickup", $"Loot {loot.Label} ({loot.X},{loot.Y}) — pick up", $"Pick up {loot.Label} | distance {distance * 5} ft"));
        }

        return options
            .OrderBy(option => option.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<CombatReadyRequest?> PromptReadyRequestAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Guid? selectedEnemyId,
        List<string> log)
    {
        if (this.playerId is null || snapshot.Combat is null)
        {
            return null;
        }

        var triggerKinds = new[]
        {
            (Kind: 2, Label: "Creature enters range", Description: "Trigger when a creature enters the chosen range."),
            (Kind: 3, Label: "Creature leaves range", Description: "Trigger when a creature leaves the chosen range."),
            (Kind: 4, Label: "Creature is attacked", Description: "Trigger when a creature is attacked."),
            (Kind: 5, Label: "Creature takes damage", Description: "Trigger when a creature takes damage."),
            (Kind: 6, Label: "Creature casts a spell", Description: "Trigger when a creature casts or releases a spell."),
            (Kind: 7, Label: "Creature gains a condition", Description: "Trigger when a condition is applied to a creature."),
            (Kind: 8, Label: "Creature drops to 0 HP", Description: "Trigger when a creature drops to 0 HP or dies."),
            (Kind: 0, Label: "Turn starts", Description: "Trigger when a turn starts."),
            (Kind: 1, Label: "Turn ends", Description: "Trigger when a turn ends."),
        };
        ClearScreen();
        var triggerIndex = ChooseTableOptionIndex(
            "Ready Trigger",
            triggerKinds.Select(item => item.Label).ToArray(),
            triggerKinds.Select(item => item.Description).ToArray(),
            allowEscape: true);
        if (triggerIndex < 0)
        {
            return null;
        }

        var triggerKind = triggerKinds[triggerIndex].Kind;
        var subjects = new[]
        {
            (Subject: 2, Label: "Hostile creature"),
            (Subject: 1, Label: "Self"),
            (Subject: 3, Label: "Ally"),
            (Subject: 0, Label: "Any creature"),
            (Subject: 4, Label: "Specific combatant..."),
        };
        ClearScreen();
        var subjectIndex = ChooseTableOptionIndex(
            "Trigger Subject",
            subjects.Select(item => item.Label).ToArray(),
            subjects.Select(item => $"Trigger on {item.Label.ToLowerInvariant()}.").ToArray(),
            allowEscape: true);
        if (subjectIndex < 0)
        {
            return null;
        }

        var triggerSubject = subjects[subjectIndex].Subject;
        Guid? triggerSubjectId = null;
        if (triggerSubject == 4)
        {
            triggerSubjectId = this.PromptCombatTarget(snapshot, "Specific Trigger Subject", includeDefaultTriggerSubject: false);
            if (triggerSubjectId is null)
            {
                return null;
            }
        }

        int? triggerRangeFeet = null;
        if (triggerKind is 2 or 3)
        {
            var ranges = new[] { 5, 10, 15, 20, 30, 60, 120 };
            ClearScreen();
            var rangeIndex = ChooseTableOptionIndex(
                "Trigger Range",
                ranges.Select(range => $"{range} ft").ToArray(),
                ranges.Select(range => $"Trigger when range crosses {range} feet.").ToArray(),
                allowEscape: true);
            if (rangeIndex < 0)
            {
                return null;
            }

            triggerRangeFeet = ranges[rangeIndex];
        }

        var triggerAttackOutcome = 0;
        if (triggerKind == 4)
        {
            var outcomes = new[] { (Value: 0, Label: "Any outcome"), (Value: 1, Label: "Hit only"), (Value: 2, Label: "Miss only"), (Value: 3, Label: "Critical only") };
            ClearScreen();
            var outcomeIndex = ChooseTableOptionIndex(
                "Attack Outcome Filter",
                outcomes.Select(item => item.Label).ToArray(),
                outcomes.Select(item => item.Label).ToArray(),
                allowEscape: true);
            if (outcomeIndex < 0)
            {
                return null;
            }

            triggerAttackOutcome = outcomes[outcomeIndex].Value;
        }

        var payloadKinds = new[]
        {
            (Kind: 0, Label: "Attack", Description: "Make one weapon or unarmed attack."),
            (Kind: 1, Label: "Grapple", Description: "Attempt to grapple the target."),
            (Kind: 2, Label: "Shove", Description: "Attempt to shove the target Prone."),
            (Kind: 3, Label: "Help", Description: "Grant an ally Advantage on their next attack."),
            (Kind: 4, Label: "Cast Spell", Description: "Cast a spell with a casting time of one Action (held with Concentration)."),
            (Kind: 5, Label: "Move", Description: "Move up to your Speed to a chosen destination."),
            (Kind: 6, Label: "Search", Description: "Search the scene with a Wisdom skill."),
            (Kind: 7, Label: "Study", Description: "Study a target with an Intelligence skill."),
            (Kind: 8, Label: "Utilize", Description: "Use a nearby scene object."),
        };
        ClearScreen();
        var payloadIndex = ChooseTableOptionIndex(
            "Readied Payload",
            payloadKinds.Select(item => item.Label).ToArray(),
            payloadKinds.Select(item => item.Description).ToArray(),
            allowEscape: true);
        if (payloadIndex < 0)
        {
            return null;
        }

        var payloadKind = payloadKinds[payloadIndex].Kind;
        Guid? payloadTargetId = null;
        Guid[]? payloadTargetIds = null;
        int? originX = null;
        int? originY = null;
        int? originZ = null;
        int? destinationX = null;
        int? destinationY = null;
        int? destinationZ = null;
        string? spellId = null;
        int? slotLevel = null;
        string? skillId = null;
        string? objectId = null;
        if (payloadKind is 0 or 1 or 2 or 3)
        {
            payloadTargetId = this.PromptCombatTarget(snapshot, "Readied Target", includeDefaultTriggerSubject: true);
            if (payloadTargetId is null)
            {
                // Trigger subject default is represented by null target id; keep null.
                payloadTargetId = null;
            }
        }
        else if (payloadKind == 4)
        {
            var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
            });
            if (detailResponse is not GameCharacterDetailResponse detail)
            {
                log.Add(FormatGameError(detailResponse));
                return null;
            }

            var spells = detail.CastableSpells
                .Where(spell => string.Equals(spell.CastingTime, "Action", StringComparison.OrdinalIgnoreCase) && !spell.Unsupported)
                .ToArray();
            if (spells.Length == 0)
            {
                log.Add("No Action-casting-time spells available to ready.");
                return null;
            }

            ClearScreen();
            var spellIndex = ChooseTableOptionIndex(
                "Ready Spell",
                spells.Select(spell => spell.Name).ToArray(),
                spells.Select(spell => $"{spell.CastingTime} | {spell.Range} | {CombatTacticalPreview.FormatSpellTargeting(spell)}").ToArray(),
                spells.Select(spell => spell.Description).ToArray(),
                allowEscape: true);
            if (spellIndex < 0)
            {
                return null;
            }

            var spell = spells[spellIndex];
            spellId = spell.SpellId;
            if (spell.Level > 0)
            {
                var availableLevels = CombatTacticalPreview.GetAvailableSlotLevels(detail.SpellSlots, spell.Level);
                if (availableLevels.Count == 0)
                {
                    log.Add($"No level {spell.Level}+ spell slots remaining for {spell.Name}.");
                    return null;
                }

                ClearScreen();
                var slotIndex = ChooseTableOptionIndex(
                    "Ready Spell Slot",
                    availableLevels.Select(level => $"Level {level} slot ({detail.SpellSlots.GetValueOrDefault(level)} remaining)").ToArray(),
                    availableLevels.Select(level => $"Hold {spell.Name} at level {level}.").ToArray(),
                    allowEscape: true);
                if (slotIndex < 0)
                {
                    return null;
                }

                slotLevel = availableLevels[slotIndex];
            }

            var actor = snapshot.Combat.Combatants.FirstOrDefault(combatant => combatant.IsCurrentTurn);
            if (actor is null)
            {
                return null;
            }

            var targeting = await this.PromptSpellTargetingSelectionAsync(snapshot, actor, detail, spell, selectedEnemyId, log);
            if (targeting is not { } selectedTargeting)
            {
                return null;
            }

            payloadTargetId = selectedTargeting.TargetId;
            payloadTargetIds = selectedTargeting.TargetIds;
            originX = selectedTargeting.OriginX;
            originY = selectedTargeting.OriginY;
            originZ = selectedTargeting.OriginZ;
        }
        else if (payloadKind == 5)
        {
            var actor = snapshot.Combat.Combatants.FirstOrDefault(combatant => combatant.IsCurrentTurn);
            if (actor is null)
            {
                return null;
            }

            var movement = CombatTacticalPreview.BuildMovementPreview(snapshot, actor, maxReachable: 16, maxBlocked: 0);
            if (movement.Reachable.Count == 0)
            {
                log.Add("No reachable readied movement destinations.");
                return null;
            }

            ClearScreen();
            var destIndex = ChooseTableOptionIndex(
                "Readied Movement Destination",
                movement.Reachable.Select(cell => $"({cell.X},{cell.Y}) cost {cell.CostFeet} ft").ToArray(),
                movement.Reachable.Select(cell => $"Distance {cell.DistanceFeet} ft{(cell.IsDifficult ? " | difficult terrain" : string.Empty)} | route {cell.Route}").ToArray(),
                allowEscape: true);
            if (destIndex < 0)
            {
                return null;
            }

            destinationX = movement.Reachable[destIndex].X;
            destinationY = movement.Reachable[destIndex].Y;
            destinationZ = actor.Z;
        }
        else if (payloadKind == 6)
        {
            skillId = this.PromptSkillChoice("Readied Search Skill", new[]
            {
                ("perception", "Perception (Wisdom)"),
                ("insight", "Insight (Wisdom)"),
                ("medicine", "Medicine (Wisdom)"),
                ("survival", "Survival (Wisdom)"),
            });
            if (skillId is null)
            {
                return null;
            }
        }
        else if (payloadKind == 7)
        {
            skillId = this.PromptSkillChoice("Readied Study Skill", new[]
            {
                ("investigation", "Investigation (Intelligence)"),
                ("arcana", "Arcana (Intelligence)"),
                ("history", "History (Intelligence)"),
                ("nature", "Nature (Intelligence)"),
                ("religion", "Religion (Intelligence)"),
            });
            if (skillId is null)
            {
                return null;
            }

            payloadTargetId = this.PromptCombatTarget(snapshot, "Readied Study Target", includeDefaultTriggerSubject: true);
        }
        else if (payloadKind == 8)
        {
            var actor = snapshot.Combat.Combatants.FirstOrDefault(combatant => combatant.IsCurrentTurn);
            var options = this.BuildUtilizeObjectOptions(snapshot, actor);
            if (options.Count == 0)
            {
                log.Add("No nearby objects to utilize.");
                return null;
            }

            ClearScreen();
            var objectIndex = ChooseTableOptionIndex(
                "Readied Utilize Object",
                options.Select(option => option.Label).ToArray(),
                options.Select(option => option.Description).ToArray(),
                allowEscape: true);
            if (objectIndex < 0)
            {
                return null;
            }

            objectId = options[objectIndex].ObjectId;
        }

        return new CombatReadyRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            TriggerKind = triggerKind,
            TriggerSubject = triggerSubject,
            TriggerSubjectId = triggerSubjectId,
            TriggerRangeFeet = triggerRangeFeet,
            TriggerAttackOutcome = triggerAttackOutcome,
            PayloadKind = payloadKind,
            TargetId = payloadTargetId,
            TargetIds = payloadTargetIds,
            OriginX = originX,
            OriginY = originY,
            OriginZ = originZ,
            DestinationX = destinationX,
            DestinationY = destinationY,
            DestinationZ = destinationZ,
            SpellId = spellId,
            SlotLevel = slotLevel,
            SkillId = skillId,
            ObjectId = objectId,
        };
    }

    private async Task<(Guid? TargetId, Guid[]? TargetIds, int? OriginX, int? OriginY, int? OriginZ)?> PromptSpellTargetingSelectionAsync(
        GameSnapshotResponse snapshot,
        GameCombatantSnapshotMessage actor,
        GameCharacterDetailResponse detail,
        GameSpellOptionMessage spell,
        Guid? selectedEnemyId,
        List<string> log)
    {
        if (string.Equals(spell.TargetingKind, "MultipleCreatures", StringComparison.OrdinalIgnoreCase))
        {
            var eligible = snapshot.Combat!.Combatants
                .Where(combatant => !combatant.IsDead && combatant.Hp > 0)
                .Select(combatant =>
                {
                    var distance = CombatTacticalPreview.DistanceFeet(actor, combatant);
                    var isSelfOrAlly = string.Equals(combatant.Team, actor.Team, StringComparison.OrdinalIgnoreCase);
                    var check = CombatTacticalPreview.CheckSpellRange(spell, distance, isSelfOrAlly);
                    return (Combatant: combatant, Distance: distance, Check: check, IsSelfOrAlly: isSelfOrAlly);
                })
                .Where(item => item.Check.Verdict is SpellRangeVerdict.InRange or SpellRangeVerdict.Unrestricted)
                .ToArray();
            if (eligible.Length == 0)
            {
                log.Add($"{spell.Name} has no eligible targets in range.");
                return null;
            }

            var options = eligible.Select(item => new CreationOptionMessage
            {
                Id = item.Combatant.Id.ToString(),
                Label = $"{item.Combatant.Name} ({(item.IsSelfOrAlly ? "ally" : "hostile")})",
                Description = $"HP {item.Combatant.Hp}/{item.Combatant.MaxHp} | AC {item.Combatant.ArmorClass} | {item.Distance} ft",
            }).ToArray();
            var maxCount = spell.MaxTargets is { } cap ? Math.Min(cap, options.Length) : options.Length;
            ClearScreen();
            var picked = this.PromptMultiOptions(
                options,
                $"Targets for {spell.Name} (up to {maxCount})",
                $"Choose 1-{maxCount} targets for {spell.Name}.",
                defaultCount: 1,
                minCount: 1,
                maxCount: maxCount,
                allowEscape: true);
            if (picked is null)
            {
                return null;
            }

            var ids = picked.Select(Guid.Parse).ToArray();
            return (null, ids, null, null, null);
        }

        if (string.Equals(spell.TargetingKind, "Area", StringComparison.OrdinalIgnoreCase))
        {
            var originOptions = CombatTacticalPreview.BuildAreaOriginOptions(snapshot, actor, spell);
            if (originOptions.Count == 0)
            {
                log.Add($"{spell.Name} has no valid origin cells.");
                return null;
            }

            ClearScreen();
            var labels = originOptions
                .Select(option => $"{option.Label} — hit {option.HostileCount} hostile, {option.AllyCount} ally")
                .ToArray();
            var descriptions = originOptions
                .Select(option => $"Affected: {option.AffectedSummary}")
                .ToArray();
            var details = originOptions
                .Select(option => $"Affected: {option.AffectedSummary}{(option.AllyCount > 0 ? "\nWARNING: includes ally/self (friendly fire)." : string.Empty)}")
                .ToArray();
            var index = ChooseTableOptionIndex($"Area origin/direction for {spell.Name}", labels, descriptions, details, allowEscape: true);
            if (index < 0)
            {
                return null;
            }

            var selected = originOptions[index];
            return (null, null, selected.X, selected.Y, selected.Z);
        }

        if (spell.TargetsSelfOrAlly)
        {
            var targetId = detail.CharacterId;
            if (snapshot.ActiveParty.Length > 1)
            {
                ClearScreen();
                var partyLabels = snapshot.ActiveParty.Select(member => member.Name).ToArray();
                var partyDescriptions = snapshot.ActiveParty
                    .Select(member => $"HP {member.CurrentHp}/{member.MaxHp} | AC {member.ArmorClass} | {member.ClassId} {member.Level}")
                    .ToArray();
                var targetIndex = ChooseTableOptionIndex($"Target for {spell.Name}", partyLabels, partyDescriptions, allowEscape: true);
                if (targetIndex < 0)
                {
                    return null;
                }

                targetId = snapshot.ActiveParty[targetIndex].CharacterId;
            }

            return (targetId, null, null, null, null);
        }

        return (selectedEnemyId, null, null, null, null);
    }

    private void ShowCombatPreview(GameSnapshotResponse snapshot, Guid? selectedTargetId)
    {
        ClearScreen();
        if (snapshot.Combat is null)
        {
            AnsiConsole.MarkupLine("[yellow]No active combat to preview.[/]");
            Pause();
            return;
        }

        var controlled = snapshot.ActiveParty.FirstOrDefault(member => this.playerId is { } playerId && member.OwnerId == playerId)
            ?? snapshot.ActiveParty.FirstOrDefault();
        var actorId = controlled?.CharacterId
            ?? snapshot.Combat.CurrentActorId
            ?? snapshot.Combat.Combatants.FirstOrDefault()?.Id
            ?? Guid.Empty;
        var lines = CombatTacticalPreview.BuildPreviewLines(snapshot, actorId, selectedTargetId);
        var content = TuiTheme.ApplyHighContrast(Markup.Escape(string.Join('\n', lines)), this.settings.HighContrast);
        AnsiConsole.Write(new Panel(content)
        {
            Header = new PanelHeader("COMBAT TACTICAL PREVIEW"),
            Border = BoxBorder.Rounded,
            BorderStyle = this.ThemeBorder(Color.Cyan),
            Expand = true,
        });
        Pause();
    }

    private async Task HandleCombatBonusActionAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Guid? selectedTargetId,
        List<string> log,
        Action<GameSnapshotResponse> onSnapshot)
    {
        if (this.playerId is null)
        {
            return;
        }

        if (!this.IsMyCombatTurn(snapshot, out var currentActorName))
        {
            log.Add($"It is currently {currentActorName}'s turn.");
            return;
        }

        var available = snapshot.Combat?.AvailableBonusActions ?? Array.Empty<string>();
        if (available.Length == 0)
        {
            log.Add("No bonus actions available for this character right now (class/level features).");
            return;
        }

        var specs = available
            .Select(id => (Id: id, Info: (Label: CombatUiText.FormatBonusActionLabel(id), Description: CombatUiText.DescribeBonusAction(id))))
            .ToArray();
        ClearScreen();
        var idx = ChooseTableOptionIndex(
            "Bonus Actions",
            specs.Select(s => s.Info.Label).ToArray(),
            specs.Select(s => s.Info.Description).ToArray(),
            allowEscape: true);
        if (idx < 0)
        {
            return;
        }

        var actionId = specs[idx].Id;
        var response = await this.client.SendAsync(new CombatBonusActionRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            Action = actionId,
            TargetId = actionId == "offhand-attack" ? selectedTargetId : null,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private bool IsMyCombatTurn(GameSnapshotResponse snapshot, out string currentActorName)
    {
        currentActorName = "another combatant";
        if (snapshot.Combat is null || this.playerId is null)
        {
            return false;
        }

        var current = snapshot.Combat.Combatants.FirstOrDefault(c => c.Id == snapshot.Combat.CurrentActorId);
        if (current is not null)
        {
            currentActorName = current.Name;
        }

        var partyMember = snapshot.ActiveParty.FirstOrDefault(m => m.CharacterId == snapshot.Combat.CurrentActorId);
        return partyMember is not null && partyMember.OwnerId == this.playerId;
    }

    private async Task PromptAndCastSpellAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Guid? selectedEnemyId,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log,
        string? preselectedSpellId = null)
    {
        if (this.playerId is null)
        {
            return;
        }

        var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (detailResponse is not GameCharacterDetailResponse detail)
        {
            log.Add(FormatGameError(detailResponse));
            return;
        }

        var inCombat = snapshot.InCombat && snapshot.Combat is not null;
        var spellList = inCombat
            ? detail.CastableSpells
            : detail.CastableSpells.Where(s => s.TargetsSelfOrAlly).ToArray();
        if (spellList.Length == 0)
        {
            log.Add(inCombat ? "No castable spells prepared." : "No non-combat/healing/utility spells prepared.");
            return;
        }

        var actorCombatant = inCombat ? snapshot.Combat!.Combatants.FirstOrDefault(c => c.Id == detail.CharacterId) : null;
        var targetCombatant = inCombat && selectedEnemyId is { } targetIdValue
            ? snapshot.Combat!.Combatants.FirstOrDefault(c => c.Id == targetIdValue)
            : null;
        int? targetDistanceFeet = actorCombatant is not null && targetCombatant is not null
            ? CombatTacticalPreview.DistanceFeet(actorCombatant, targetCombatant)
            : null;
        GameSpellOptionMessage spell;
        if (!string.IsNullOrWhiteSpace(preselectedSpellId))
        {
            var preselected = spellList.FirstOrDefault(s =>
                string.Equals(s.SpellId, preselectedSpellId, StringComparison.OrdinalIgnoreCase));
            if (preselected is null)
            {
                log.Add($"Hotbar spell '{preselectedSpellId}' is not available in this mode.");
                return;
            }

            spell = preselected;
        }
        else
        {
            var disabledReasons = new Dictionary<int, string>();
            for (var i = 0; i < spellList.Length; i++)
            {
                if (spellList[i].Unsupported)
                {
                    disabledReasons[i] = spellList[i].UnsupportedReason ?? "not implemented in this engine";
                }
            }

            var labels = spellList
                .Select(s => s.Unsupported ? $"{s.Name} [Unsupported]" : s.Name)
                .ToArray();
            var descriptions = spellList
                .Select(s =>
                {
                    var lvl = s.Level == 0
                        ? "Cantrip"
                        : $"Level {s.Level} ({detail.SpellSlots.GetValueOrDefault(s.Level)} slots left)";
                    var target = s.TargetingKind is "Area" or "MultipleCreatures"
                        ? s.TargetingKind
                        : s.TargetsSelfOrAlly ? "Self/Ally" : "Enemy";
                    return $"{lvl} | {s.CastingTime} | {s.Range} | Target: {target} | {CombatTacticalPreview.FormatSpellTargeting(s)}";
                })
                .ToArray();
            var fullDetails = spellList
                .Select(s =>
                {
                    var lvl = s.Level == 0 ? "Cantrip" : $"Level {s.Level}";
                    var detailLines = new List<string>
                    {
                        $"{s.Name} ({lvl} {s.School}) - {s.CastingTime} | Components: {s.Components} | Duration: {s.Duration}",
                        CombatTacticalPreview.FormatSpellTargeting(s),
                        CombatTacticalPreview.FormatSpellRangeDetail(
                            s,
                            s.TargetsSelfOrAlly ? null : targetDistanceFeet,
                            s.TargetsSelfOrAlly,
                            inCombat),
                    };
                    if (s.Unsupported)
                    {
                        detailLines.Add($"UNSUPPORTED: {s.UnsupportedReason ?? "not implemented in this engine"}");
                    }
                    else if (s.TargetingKind == "MultipleCreatures")
                    {
                        detailLines.Add(s.MaxTargets is { } maxTargets
                            ? $"Multi-target: choose up to {maxTargets} creatures."
                            : "Multi-target: choose any number of eligible creatures.");
                    }
                    else if (s.TargetingKind == "Area")
                    {
                        detailLines.Add("Area: choose an origin/direction cell; affects all combatants in the area (friendly fire possible).");
                    }

                    detailLines.Add(s.Description);
                    return string.Join('\n', detailLines);
                })
                .ToArray();
            ClearScreen();
            var idx = ChooseTableOptionIndex("Cast Spell", labels, descriptions, fullDetails, allowEscape: true, disabledReasons: disabledReasons);
            if (idx < 0)
            {
                return;
            }

            spell = spellList[idx];
        }

        if (spell.Unsupported)
        {
            log.Add($"Cannot cast {spell.Name}: {spell.UnsupportedReason ?? "not implemented in this engine"}.");
            return;
        }

        int? selectedSlotLevel = null;
        var useFeatureCast = false;
        if (spell.Level > 0)
        {
            var availableLevels = CombatTacticalPreview.GetAvailableSlotLevels(detail.SpellSlots, spell.Level);
            var slotLabels = availableLevels
                .Select(level =>
                {
                    var suffix = level > spell.Level ? " - upcast" : string.Empty;
                    return $"Level {level} slot ({detail.SpellSlots.GetValueOrDefault(level)} remaining){suffix}";
                })
                .Concat(new[] { "Feature cast (Innate / Free / At-will) - no slot" })
                .ToArray();
            var slotDescriptions = availableLevels
                .Select(level => level == spell.Level
                    ? $"Cast {spell.Name} at its base level ({level})."
                    : $"Upcast {spell.Name} from level {spell.Level} to level {level}.")
                .Concat(new[] { $"Use an innate, at-will, or free-cast feature for {spell.Name} without expending a spell slot." })
                .ToArray();
            ClearScreen();
            var slotIndex = ChooseTableOptionIndex("Cast at slot level", slotLabels, slotDescriptions, allowEscape: true);
            if (slotIndex < 0)
            {
                return;
            }

            if (slotIndex == availableLevels.Count)
            {
                useFeatureCast = true;
            }
            else
            {
                selectedSlotLevel = availableLevels[slotIndex];
            }
        }

        Guid? targetId = null;
        Guid[]? targetIds = null;
        int? originX = null;
        int? originY = null;
        int? originZ = null;
        if (inCombat && actorCombatant is not null)
        {
            var targeting = await this.PromptSpellTargetingSelectionAsync(snapshot, actorCombatant, detail, spell, selectedEnemyId, log);
            if (targeting is not { } selectedTargeting)
            {
                return;
            }

            targetId = selectedTargeting.TargetId;
            targetIds = selectedTargeting.TargetIds;
            originX = selectedTargeting.OriginX;
            originY = selectedTargeting.OriginY;
            originZ = selectedTargeting.OriginZ;
        }
        else if (spell.TargetsSelfOrAlly)
        {
            targetId = detail.CharacterId;
            if (snapshot.ActiveParty.Length > 1)
            {
                ClearScreen();
                var partyLabels = snapshot.ActiveParty.Select(m => m.Name).ToArray();
                var partyDescs = snapshot.ActiveParty
                    .Select(m => $"HP {m.CurrentHp}/{m.MaxHp} | AC {m.ArmorClass} | {m.ClassId} {m.Level}")
                    .ToArray();
                var targetIdx = ChooseTableOptionIndex($"Target for {spell.Name}", partyLabels, partyDescs, allowEscape: true);
                if (targetIdx < 0)
                {
                    return;
                }

                targetId = snapshot.ActiveParty[targetIdx].CharacterId;
            }
        }
        else
        {
            targetId = selectedEnemyId;
        }

        string? summonFormId = null;
        if (string.Equals(spell.SpellId, "find-familiar", StringComparison.OrdinalIgnoreCase))
        {
            var forms = new[] { "raven", "bat", "cat", "frog", "hawk", "lizard", "octopus", "owl", "rat", "spider", "weasel", "imp", "pseudodragon", "quasit", "sprite" };
            ClearScreen();
            var formIndex = ChooseIndex("Find Familiar Form", forms, null, allowEscape: true);
            if (formIndex < 0)
            {
                return;
            }

            summonFormId = forms[formIndex];
        }

        string[]? metamagicOptions = null;
        string? metamagicDamageType = null;
        Guid? metamagicTargetId = null;
        var metamagicActions = detail.OptionActions
            .Where(action => string.Equals(action.Resource, "sorcery-points", StringComparison.OrdinalIgnoreCase) &&
                             (action.RemainingUses is null || action.RemainingUses > 0))
            .ToArray();
        if (metamagicActions.Length > 0)
        {
            ClearScreen();
            var metamagicLabels = new List<string> { "No Metamagic" };
            var metamagicDescriptions = new List<string> { "Cast the spell without applying a Metamagic option." };
            foreach (var action in metamagicActions)
            {
                var cost = action.Cost ?? 1;
                var remaining = action.RemainingUses is { } left && action.MaxUses is { } max ? $" ({left}/{max} SP)" : string.Empty;
                metamagicLabels.Add($"{action.Name} - {cost} SP{remaining}");
                metamagicDescriptions.Add(action.Description);
            }

            var metamagicIndex = ChooseTableOptionIndex("Metamagic", metamagicLabels.ToArray(), metamagicDescriptions.ToArray(), allowEscape: true);
            if (metamagicIndex < 0)
            {
                return;
            }

            if (metamagicIndex > 0)
            {
                var chosenMetamagic = metamagicActions[metamagicIndex - 1];
                metamagicOptions = new[] { chosenMetamagic.Id };
                if (string.Equals(chosenMetamagic.Id, "transmuted-spell", StringComparison.OrdinalIgnoreCase))
                {
                    var elements = new[] { "Acid", "Cold", "Fire", "Lightning", "Poison", "Thunder" };
                    ClearScreen();
                    var elementIndex = ChooseIndex("Transmuted Spell Damage Type", elements, null, allowEscape: true);
                    if (elementIndex < 0)
                    {
                        return;
                    }

                    metamagicDamageType = elements[elementIndex].ToLowerInvariant();
                }
                else if (string.Equals(chosenMetamagic.Id, "heightened-spell", StringComparison.OrdinalIgnoreCase))
                {
                    var candidateIds = targetIds is { Length: > 0 }
                        ? targetIds
                        : targetId is { } singleTarget ? new[] { singleTarget } : Array.Empty<Guid>();
                    var candidateNames = candidateIds
                        .Select(id => snapshot.Combat?.Combatants.FirstOrDefault(c => c.Id == id)?.Name ?? id.ToString())
                        .ToArray();
                    if (candidateNames.Length == 0)
                    {
                        log.Add("Heightened Spell requires a spell target.");
                        return;
                    }

                    if (candidateIds.Length == 1)
                    {
                        metamagicTargetId = candidateIds[0];
                    }
                    else
                    {
                        ClearScreen();
                        var targetIndex = ChooseIndex("Heightened Spell Target", candidateNames, null, allowEscape: true);
                        if (targetIndex < 0)
                        {
                            return;
                        }

                        metamagicTargetId = candidateIds[targetIndex];
                    }
                }
            }
        }

        var castResponse = await this.client.SendAsync(new CombatCastSpellRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            SpellId = spell.SpellId,
            TargetId = targetId,
            SlotLevel = selectedSlotLevel,
            TargetIds = targetIds,
            OriginX = originX,
            OriginY = originY,
            OriginZ = originZ,
            UseFeatureCast = useFeatureCast,
            SummonFormId = summonFormId,
            MetamagicOptions = metamagicOptions,
            MetamagicDamageType = metamagicDamageType,
            MetamagicTargetId = metamagicTargetId,
        });
        if (castResponse is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(castResponse));
        }
    }

    private async Task ShowSpellbookAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (detailResponse is not GameCharacterDetailResponse detail)
        {
            log.Add(FormatGameError(detailResponse));
            return;
        }

        while (true)
        {
            var spells = detail.KnownSpells.Length > 0 ? detail.KnownSpells : detail.CastableSpells;
            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]{Markup.Escape(detail.Name)} - Spellbook[/]").LeftJustified());
            var statsParts = new List<string>();
            if (detail.SpellSaveDC is { } dc)
            {
                statsParts.Add($"Spell Save DC: [cyan]{dc}[/]");
            }

            if (detail.SpellAttackBonus is { } atk)
            {
                statsParts.Add($"Spell Attack: [cyan]{atk:+0;-0;0}[/]");
            }

            var slotLevels = detail.MaxSpellSlots.Keys.Union(detail.SpellSlots.Keys).OrderBy(l => l).ToArray();
            if (slotLevels.Length > 0)
            {
                var slotSummary = string.Join(
                    ", ",
                    slotLevels.Select(lvl => $"L{lvl}: {detail.SpellSlots.GetValueOrDefault(lvl)}/{detail.MaxSpellSlots.GetValueOrDefault(lvl, detail.SpellSlots.GetValueOrDefault(lvl))}"));
                statsParts.Add($"Slots: [green]{slotSummary}[/]");
            }

            if (statsParts.Count > 0)
            {
                AnsiConsole.MarkupLine(string.Join("   ", statsParts));
            }

            if (detail.CanPrepareSpells)
            {
                AnsiConsole.MarkupLine($"[green]You can change prepared spells once now (after your Long Rest). Limit: {detail.PreparedSpellLimit}.[/]");
            }
            else if (detail.PreparedSpellLimit > 0)
            {
                AnsiConsole.MarkupLine("[grey]Prepared spells can only be changed when you finish a Long Rest.[/]");
            }

            if (spells.Length == 0 && !detail.CanPrepareSpells)
            {
                AnsiConsole.MarkupLine("[yellow]You do not know any spells.[/]");
                Pause();
                log.Add("You do not know any spells.");
                return;
            }

            var labels = spells
                .Select(s =>
                {
                    var status = s.Level == 0
                        ? "[Cantrip]"
                        : s.IsPrepared ? "[Readied]" : "[Not Readied]";
                    var unsupported = s.Unsupported ? " [Unsupported]" : string.Empty;
                    return $"{status} {s.Name}{unsupported}";
                })
                .ToList();
            var descriptions = spells
                .Select(s =>
                {
                    var lvl = s.Level == 0 ? "Cantrip" : $"Lvl {s.Level}";
                    return $"{lvl} {s.School} | {s.CastingTime} | {s.Range} | {s.Components}";
                })
                .ToList();
            var fullDetails = spells
                .Select(s =>
                {
                    var lvl = s.Level == 0 ? "Cantrip" : $"Level {s.Level}";
                    var readyLabel = s.Level == 0
                        ? "Always Ready (Cantrip)"
                        : s.IsPrepared ? "Readied (Prepared)" : "In Spellbook (Not Readied)";
                    var ritualTag = s.Ritual ? " | Ritual" : string.Empty;
                    var unsupportedLine = s.Unsupported
                        ? $"\nUNSUPPORTED: {s.UnsupportedReason ?? "not implemented in this engine"}"
                        : string.Empty;
                    return $"{s.Name} - {lvl} {s.School} [{readyLabel}]\nCasting Time: {s.CastingTime} | Range: {s.Range} | Components: {s.Components} | Duration: {s.Duration}{ritualTag}\n{CombatTacticalPreview.FormatSpellTargeting(s)}\n{CombatTacticalPreview.FormatSpellRangeDetail(s, null, targetIsSelfOrAlly: false, inCombat: false)}{unsupportedLine}\n{s.Description}";
                })
                .ToList();
            var prepareIndex = -1;
            if (detail.CanPrepareSpells)
            {
                prepareIndex = labels.Count;
                labels.Add("Prepare Spells (after Long Rest)");
                descriptions.Add($"Choose a new prepared spell list (up to {detail.PreparedSpellLimit}).");
                fullDetails.Add($"You may change your prepared spell list once after finishing a Long Rest. Select up to {detail.PreparedSpellLimit} spell(s). Leaving the list unchanged does not consume this opportunity.");
            }

            var picked = ChooseTableOptionIndex(
                "Press Up/Down to inspect spells, PgUp/PgDn to scroll description, Esc or Enter to close",
                labels,
                descriptions,
                fullDetails,
                allowEscape: true);
            if (prepareIndex >= 0 && picked == prepareIndex)
            {
                var chosen = PromptPreparedSpells(detail, "Prepare Spells");
                if (chosen is null)
                {
                    continue;
                }

                var response = await this.client.SendAsync(new PrepareSpellsRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                    PreparedSpellIds = chosen,
                });
                if (response is GameCharacterManagementResponse prepared)
                {
                    detail = prepared.Detail;
                    log.Add(prepared.Message);
                    AnsiConsole.MarkupLine(prepared.Success
                        ? $"[green]{Markup.Escape(prepared.Message)}[/]"
                        : $"[red]{Markup.Escape(prepared.Message)}[/]");
                    Pause();
                    continue;
                }

                log.Add(FormatGameError(response));
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(FormatGameError(response))}[/]");
                Pause();
                continue;
            }

            if (picked < 0 || picked >= spells.Length)
            {
                return;
            }

            var selectedSpell = spells[picked];
            var castable = detail.CastableSpells.FirstOrDefault(spell =>
                string.Equals(spell.SpellId, selectedSpell.SpellId, StringComparison.OrdinalIgnoreCase));
            var actionLabels = new List<string>();
            if (castable is not null)
            {
                actionLabels.Add("Assign to Hotbar…");
            }

            actionLabels.Add("Back");
            ClearScreen();
            var actionIndex = ChooseIndex($"{selectedSpell.Name} — Actions", actionLabels.ToArray(), null, allowEscape: true);
            if (actionIndex < 0 || castable is null || actionIndex != 0)
            {
                continue;
            }

            var assignment = new HotbarSlotAssignment
            {
                Kind = HotbarActionKind.Spell,
                ContentId = castable.SpellId,
                DisplayName = castable.Name,
            };
            var outcome = this.PromptAssignToHotbar(detail, assignment);
            if (!string.IsNullOrWhiteSpace(outcome.Message))
            {
                AnsiConsole.MarkupLine($"[green]{Markup.Escape(outcome.Message)}[/]");
                Pause();
            }
        }
    }

    private static string[]? PromptPreparedSpells(GameCharacterDetailResponse detail, string title)
    {
        var candidates = detail.PrepareSpellCandidates ?? Array.Empty<GameSpellOptionMessage>();
        var limit = Math.Max(0, detail.PreparedSpellLimit);
        if (limit <= 0 || candidates.Length == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No legal prepared-spell candidates are available.[/]");
            Pause();
            return null;
        }

        var labels = candidates
            .Select(spell => spell.Name)
            .ToArray();
        var descriptions = candidates
            .Select(spell =>
            {
                var lvl = spell.Level == 0 ? "Cantrip" : $"Lvl {spell.Level}";
                return $"{lvl} {spell.School} | {spell.CastingTime} | {spell.Range}";
            })
            .ToArray();
        var fullDetails = candidates
            .Select(spell =>
            {
                var lvl = spell.Level == 0 ? "Cantrip" : $"Level {spell.Level}";
                var preparedTag = spell.IsPrepared ? " | Currently Prepared" : string.Empty;
                return $"{spell.Name} - {lvl} {spell.School}{preparedTag}\n{spell.Description}";
            })
            .ToArray();
        var initialIndices = candidates
            .Select((spell, index) => (spell, index))
            .Where(item => item.spell.IsPrepared)
            .Select(item => item.index)
            .ToArray();
        if (!Console.IsInputRedirected && !Console.IsOutputRedirected)
        {
            var picked = ChooseMultiTableIndices(
                title,
                labels,
                descriptions,
                fullDetails,
                minCount: 0,
                maxCount: limit,
                allowEscape: true,
                initialSelection: initialIndices);
            return picked is null ? null : picked.Select(i => candidates[i].SpellId).ToArray();
        }

        var table = new Table().AddColumn("#").AddColumn("Spell").AddColumn("Description");
        for (var i = 0; i < candidates.Length; i++)
        {
            table.AddRow(
                (i + 1).ToString(CultureInfo.InvariantCulture),
                Markup.Escape(labels[i]),
                Markup.Escape(descriptions[i]));
        }

        AnsiConsole.Write(table);
        var defaultNumbers = string.Join(",", initialIndices.Select(i => i + 1));
        while (true)
        {
            var raw = AskText($"Select up to {limit} spell numbers (comma separated, blank for none)", defaultNumbers);
            var tokens = raw.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var picked = new List<string>();
            var invalid = false;
            foreach (var token in tokens)
            {
                if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) &&
                    number >= 1 &&
                    number <= candidates.Length)
                {
                    picked.Add(candidates[number - 1].SpellId);
                    continue;
                }

                var match = candidates.FirstOrDefault(spell => string.Equals(spell.SpellId, token, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                {
                    invalid = true;
                    break;
                }

                picked.Add(match.SpellId);
            }

            if (invalid)
            {
                AnsiConsole.MarkupLine("[red]Invalid spell number. Use the listed numbers.[/]");
                continue;
            }

            if (picked.Distinct(StringComparer.OrdinalIgnoreCase).Count() != picked.Count)
            {
                AnsiConsole.MarkupLine("[red]Do not choose the same spell twice.[/]");
                continue;
            }

            if (picked.Count > limit)
            {
                AnsiConsole.MarkupLine($"[red]Choose at most {limit} spell{(limit == 1 ? string.Empty : "s")}.[/]");
                continue;
            }

            return picked.ToArray();
        }
    }

    private async Task PromptAndPickupLootAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        if (snapshot.Loot.Length == 0)
        {
            log.Add("No unclaimed loot in this area.");
            return;
        }

        var labels = snapshot.Loot.Select(l => l.Label).ToArray();
        var descriptions = snapshot.Loot
            .Select(l => $"Location ({l.X}, {l.Y})" + (l.Quantity > 0 ? $" | Item x{l.Quantity}" : string.Empty) + (l.CurrencyCopper > 0 ? $" | {l.CurrencyCopper} cp" : string.Empty))
            .ToArray();
        ClearScreen();
        var idx = ChooseTableOptionIndex("Collect Loot", labels, descriptions, descriptions, allowEscape: true);
        if (idx < 0)
        {
            return;
        }

        var chosen = snapshot.Loot[idx];
        var response = await this.client.SendAsync(new PickupLootRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            LootId = chosen.LootId,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private async Task PromptAndLevelUpAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var currentSnapshot = snapshot;
        var loggedSkippedNotes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var firstPass = true;
        while (true)
        {
            var controlled = currentSnapshot.ActiveParty.FirstOrDefault(m => m.OwnerId == this.playerId) ?? currentSnapshot.ActiveParty.FirstOrDefault();
            if (controlled is null)
            {
                log.Add("No active character found.");
                return;
            }

            var milestoneCandidate = controlled.PendingLevelUps <= 0 &&
                                     controlled.Level < 20 &&
                                     this.IsCurrentUserHost() &&
                                     this.currentLobby?.Settings.MilestoneLeveling != false;
            if (controlled.PendingLevelUps <= 0 && !milestoneCandidate)
            {
                if (firstPass)
                {
                    log.Add($"{controlled.Name} needs {Math.Max(0, controlled.NextLevelXp - controlled.ExperiencePoints)} more XP to reach Level {controlled.Level + 1}.");
                }

                return;
            }

            firstPass = false;
            var controller = new LevelUpFlowController(this.playerId.Value, gameId, new ClientLevelUpTransport(this.client));
            if (!await controller.StartAsync())
            {
                log.Add(controller.ErrorMessage ?? "Unable to start level-up.");
                return;
            }

            if (milestoneCandidate && !Confirm($"Milestone Leveling: award {controlled.Name} a level-up without XP?"))
            {
                return;
            }

            var options = controller.Options!;
            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]Level Up: {Markup.Escape(options.CharacterName)} (Level {options.CurrentLevel} -> {options.NextLevel})[/]").LeftJustified());
            LogSkippedLevelUpNotes(controller, log, loggedSkippedNotes);
            var committedSnapshot = await this.RunLevelUpWizardAsync(controller, currentSnapshot, log, loggedSkippedNotes);
            if (committedSnapshot is null)
            {
                return;
            }

            currentSnapshot = committedSnapshot;
            onSnapshot(currentSnapshot);
            var updatedControlled = currentSnapshot.ActiveParty.FirstOrDefault(m => m.OwnerId == this.playerId) ?? currentSnapshot.ActiveParty.FirstOrDefault();
            if (updatedControlled is null || updatedControlled.PendingLevelUps <= 0)
            {
                return;
            }

            log.Add($"{updatedControlled.Name} still has a pending level-up to Level {updatedControlled.Level + 1}.");
        }
    }

    private async Task<GameSnapshotResponse?> RunLevelUpWizardAsync(
        LevelUpFlowController controller,
        GameSnapshotResponse fallbackSnapshot,
        List<string> log,
        HashSet<string> loggedSkippedNotes)
    {
        while (true)
        {
            if (controller.Phase == LevelUpFlowPhase.Choosing && controller.CurrentGroup is { } group)
            {
                var promptResult = await this.PromptLevelUpGroupAsync(controller, group);
                if (promptResult.Action == LevelUpWizardAction.Cancel)
                {
                    controller.Cancel();
                    log.Add("Level-up cancelled; no changes were made.");
                    return null;
                }

                if (promptResult.Action == LevelUpWizardAction.Back)
                {
                    if (!controller.CanGoBack)
                    {
                        controller.Cancel();
                        log.Add("Level-up cancelled; no changes were made.");
                        return null;
                    }

                    if (!await controller.BackAsync())
                    {
                        log.Add(controller.ErrorMessage ?? "Could not return to the previous step.");
                        return null;
                    }

                    continue;
                }

                if (promptResult.Choice is null)
                {
                    continue;
                }

                var applied = await controller.ApplyCurrentGroupAsync(promptResult.Choice);
                LogSkippedLevelUpNotes(controller, log, loggedSkippedNotes);
                if (!applied && controller.Phase == LevelUpFlowPhase.Error)
                {
                    log.Add(controller.ErrorMessage ?? "Level-up preview failed.");
                    return null;
                }

                continue;
            }

            if (controller.Phase == LevelUpFlowPhase.Confirm)
            {
                ClearScreen();
                AnsiConsole.Write(new Rule("[yellow]Level-Up Preview[/]").LeftJustified());
                if (controller.Preview?.Preview is { } preview)
                {
                    RenderLevelUpPreview(preview, controller.Errors);
                }

                if (!string.IsNullOrWhiteSpace(controller.CommitFailureMessage))
                {
                    AnsiConsole.MarkupLine($"[red]Level-up failed: {Markup.Escape(controller.CommitFailureMessage)}[/]");
                    log.Add($"Level-up failed: {controller.CommitFailureMessage}");
                }

                var confirmLabels = new List<string>();
                var confirmDescriptions = new List<string>();
                if (!string.IsNullOrWhiteSpace(controller.CommitFailureMessage))
                {
                    confirmLabels.Add("Retry Level Up");
                    confirmDescriptions.Add("Retry committing this level-up with the same choices.");
                }
                else
                {
                    confirmLabels.Add("Confirm Level Up");
                    confirmDescriptions.Add("Commit this level-up with the shown choices.");
                }

                if (controller.CanGoBack)
                {
                    confirmLabels.Add("← Back");
                    confirmDescriptions.Add("Return to the previous choice step and amend choices.");
                }

                confirmLabels.Add("Cancel Level Up");
                confirmDescriptions.Add("Abandon level-up without applying any changes.");
                var confirmIdx = ChooseTableOptionIndex("Confirm Level-Up", confirmLabels, confirmDescriptions, confirmDescriptions, allowEscape: true);
                if (confirmIdx < 0)
                {
                    if (controller.CanGoBack)
                    {
                        if (!await controller.BackAsync())
                        {
                            log.Add(controller.ErrorMessage ?? "Could not return to the previous step.");
                            return null;
                        }

                        continue;
                    }

                    controller.Cancel();
                    log.Add("Level-up cancelled; no changes were made.");
                    return null;
                }

                var selected = confirmLabels[confirmIdx];
                if (selected == "Cancel Level Up")
                {
                    controller.Cancel();
                    log.Add("Level-up cancelled; no changes were made.");
                    return null;
                }

                if (selected == "← Back")
                {
                    if (!await controller.BackAsync())
                    {
                        log.Add(controller.ErrorMessage ?? "Could not return to the previous step.");
                        return null;
                    }

                    continue;
                }

                if (await controller.ConfirmAsync())
                {
                    if (!string.IsNullOrWhiteSpace(controller.CommitMessage))
                    {
                        log.Add(controller.CommitMessage!);
                    }

                    return controller.CommitSnapshot ?? fallbackSnapshot;
                }

                continue;
            }

            log.Add(controller.ErrorMessage ?? "Level-up flow ended unexpectedly.");
            return null;
        }
    }

    private async Task<LevelUpGroupPromptResult> PromptLevelUpGroupAsync(LevelUpFlowController controller, LevelUpChoiceGroupMessage group)
    {
        ClearScreen();
        AnsiConsole.Write(new Rule($"[yellow]Level Up Step: {Markup.Escape(group.Title)}[/]").LeftJustified());
        RenderLevelUpErrors(controller.Errors);
        switch ((LevelUpChoiceKind)group.Kind)
        {
            case LevelUpChoiceKind.HitPointGain:
                {
                    var pick = PromptLevelUpSingleChoice(group, controller.CanGoBack);
                    if (pick.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (pick.Cancel || pick.Option is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    int? mode = pick.Option.Id switch
                    {
                        "fixed" => 0,
                        "rolled" => 1,
                        _ => int.TryParse(pick.Option.Id, out var parsed) ? parsed : null,
                    };
                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(HitPointGainMode: mode));
                }

            case LevelUpChoiceKind.Subclass:
                {
                    var pick = PromptLevelUpSingleChoice(group, controller.CanGoBack);
                    if (pick.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (pick.Cancel || pick.Option is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(SubclassId: pick.Option.Id));
                }

            case LevelUpChoiceKind.AbilityScoreIncreaseOrFeat:
                return this.PromptLevelUpAsiOrFeatAsync(controller, group);

            case LevelUpChoiceKind.FeatureChoice:
                {
                    var multi = PromptLevelUpMultiSelect(group, controller.CanGoBack);
                    if (multi.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (multi.Cancel || multi.Ids is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(FeatureChoices: multi.Ids));
                }

            case LevelUpChoiceKind.Cantrips:
                {
                    var multi = PromptLevelUpMultiSelect(group, controller.CanGoBack);
                    if (multi.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (multi.Cancel || multi.Ids is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(Cantrips: multi.Ids));
                }

            case LevelUpChoiceKind.Spellbook:
                {
                    var multi = PromptLevelUpMultiSelect(group, controller.CanGoBack);
                    if (multi.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (multi.Cancel || multi.Ids is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(Spellbook: multi.Ids));
                }

            case LevelUpChoiceKind.PreparedSpells:
                {
                    var multi = PromptLevelUpMultiSelect(group, controller.CanGoBack);
                    if (multi.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (multi.Cancel || multi.Ids is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(PreparedSpells: multi.Ids));
                }

            case LevelUpChoiceKind.Invocations:
                {
                    var multi = PromptLevelUpMultiSelect(group, controller.CanGoBack);
                    if (multi.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (multi.Cancel || multi.Ids is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(Invocations: multi.Ids));
                }

            case LevelUpChoiceKind.OptionSubChoice:
                {
                    var multi = PromptLevelUpMultiSelect(group, controller.CanGoBack);
                    if (multi.Back)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
                    }

                    if (multi.Cancel || multi.Ids is null)
                    {
                        return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                    }

                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(SubChoices: multi.Ids));
                }

            default:
                RenderLevelUpPreview(controller.Preview?.Preview ?? new LevelUpPreviewMessage(), controller.Errors);
                return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
        }
    }

    private LevelUpGroupPromptResult PromptLevelUpAsiOrFeatAsync(LevelUpFlowController controller, LevelUpChoiceGroupMessage group)
    {
        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]Level Up Step: {Markup.Escape(group.Title)}[/]").LeftJustified());
            RenderLevelUpErrors(controller.Errors);
            var pick = PromptLevelUpSingleChoice(group, controller.CanGoBack);
            if (pick.Back)
            {
                return new LevelUpGroupPromptResult(LevelUpWizardAction.Back);
            }

            if (pick.Cancel || pick.Option is null)
            {
                return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
            }

            var option = pick.Option;
            if (string.Equals(option.Id, "asi", StringComparison.OrdinalIgnoreCase))
            {
                var asi = PromptAsiAllocation(controller.Options!.AbilityOptions);
                if (asi.Cancel)
                {
                    return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
                }

                if (asi.Back)
                {
                    continue;
                }

                return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(AbilityScoreIncreases: asi.Increases));
            }

            var metadata = option.Metadata;
            var requiresAbilityIncrease = metadata is not null &&
                                          metadata.TryGetValue("requiresAbilityIncrease", out var requires) &&
                                          string.Equals(requires, "true", StringComparison.OrdinalIgnoreCase);
            if (!requiresAbilityIncrease)
            {
                return new LevelUpGroupPromptResult(LevelUpWizardAction.Applied, new LevelUpStepChoice(FeatId: option.Id));
            }

            var amount = GetMetadataInt(metadata, "abilityIncreaseAmount", 1);
            var cap = GetMetadataInt(metadata, "abilityIncreaseCap", 20);
            var allowedNames = metadata is not null && metadata.TryGetValue("abilityChoices", out var rawChoices)
                ? rawChoices.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : null;
            var candidates = controller.Options!.AbilityOptions
                .Where(a => allowedNames is null || allowedNames.Contains(a.Ability, StringComparer.OrdinalIgnoreCase))
                .Where(a => a.CurrentScore + amount <= cap)
                .ToArray();
            if (candidates.Length == 0)
            {
                AnsiConsole.MarkupLine("[red]No ability can be increased by this feat.[/]");
                continue;
            }

            var abilityPick = PromptLevelUpAbilityChoice(
                $"Feat Ability Increase: {option.Label}",
                $"Choose an ability to increase by {amount} (maximum {cap}).",
                candidates,
                allowBack: true);
            if (abilityPick.Cancel)
            {
                return new LevelUpGroupPromptResult(LevelUpWizardAction.Cancel);
            }

            if (abilityPick.Back || abilityPick.Ability is null)
            {
                continue;
            }

            return new LevelUpGroupPromptResult(
                LevelUpWizardAction.Applied,
                new LevelUpStepChoice(FeatId: option.Id, FeatAbilityIncrease: abilityPick.Ability.Ability));
        }
    }

    private static LevelUpAsiResult PromptAsiAllocation(IReadOnlyList<LevelUpAbilityOptionMessage> abilities)
    {
        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[yellow]Ability Score Improvement[/]").LeftJustified());
            var patternLabels = new[]
            {
                "Ability Score Improvement (+2 to one ability)",
                "Split Improvement (+1 to two abilities)",
                "Cancel Level Up",
            };
            var patternDescriptions = new[]
            {
                "Increase one ability score by 2 (maximum 20).",
                "Increase two different ability scores by 1 each (maximum 20).",
                "Abandon level-up without applying any changes.",
            };
            var patternIndex = ChooseTableOptionIndex("Choose Improvement Pattern", patternLabels, patternDescriptions, patternDescriptions, allowEscape: true);
            if (patternIndex < 0)
            {
                return new LevelUpAsiResult(null, Back: true, Cancel: false);
            }

            if (patternIndex == 2)
            {
                return new LevelUpAsiResult(null, Back: false, Cancel: true);
            }

            if (patternIndex == 0)
            {
                var candidates = abilities.Where(a => a.CurrentScore + 2 <= 20).ToArray();
                if (candidates.Length == 0)
                {
                    AnsiConsole.MarkupLine("[red]No ability can be increased by 2.[/]");
                    continue;
                }

                var pick = PromptLevelUpAbilityChoice(
                    "Ability Score Improvement (+2)",
                    "Choose one ability to increase by 2 (maximum 20).",
                    candidates,
                    allowBack: true);
                if (pick.Cancel)
                {
                    return new LevelUpAsiResult(null, Back: false, Cancel: true);
                }

                if (pick.Back || pick.Ability is null)
                {
                    continue;
                }

                return new LevelUpAsiResult(
                    new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [pick.Ability.Ability] = 2 },
                    Back: false,
                    Cancel: false);
            }

            var splitCandidates = abilities.Where(a => a.CurrentScore + 1 <= 20).ToArray();
            if (splitCandidates.Length < 2)
            {
                AnsiConsole.MarkupLine("[red]At least two abilities must be below the cap for a split improvement.[/]");
                continue;
            }

            var first = PromptLevelUpAbilityChoice(
                "Ability Score Improvement (+1/+1)",
                "Choose the first ability to increase by 1 (maximum 20).",
                splitCandidates,
                allowBack: true);
            if (first.Cancel)
            {
                return new LevelUpAsiResult(null, Back: false, Cancel: true);
            }

            if (first.Back || first.Ability is null)
            {
                continue;
            }

            var secondCandidates = splitCandidates
                .Where(a => !string.Equals(a.Ability, first.Ability.Ability, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            var second = PromptLevelUpAbilityChoice(
                "Ability Score Improvement (+1/+1)",
                $"Choose the second ability to increase by 1 (maximum 20; already chose {first.Ability.Ability}).",
                secondCandidates,
                allowBack: true);
            if (second.Cancel)
            {
                return new LevelUpAsiResult(null, Back: false, Cancel: true);
            }

            if (second.Back || second.Ability is null)
            {
                continue;
            }

            return new LevelUpAsiResult(
                new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
                {
                    [first.Ability.Ability] = 1,
                    [second.Ability.Ability] = 1,
                },
                Back: false,
                Cancel: false);
        }
    }

    private static LevelUpAbilityPickResult PromptLevelUpAbilityChoice(
        string title,
        string prompt,
        IReadOnlyList<LevelUpAbilityOptionMessage> abilities,
        bool allowBack)
    {
        while (true)
        {
            var labels = new List<string>();
            var descriptions = new List<string>();
            foreach (var ability in abilities)
            {
                labels.Add($"{ability.Ability} (current {ability.CurrentScore}, max {ability.Cap})");
                descriptions.Add($"{ability.Ability}: current {ability.CurrentScore}, maximum {ability.Cap}.");
            }

            var backIndex = -1;
            var cancelIndex = -1;
            if (allowBack)
            {
                backIndex = labels.Count;
                labels.Add("← Back");
                descriptions.Add("Return to the previous selection.");
            }

            cancelIndex = labels.Count;
            labels.Add("Cancel Level Up");
            descriptions.Add("Abandon level-up without applying any changes.");
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(prompt)}[/]");
            var index = ChooseTableOptionIndex(title, labels, descriptions, descriptions, allowEscape: true);
            if (index < 0)
            {
                return new LevelUpAbilityPickResult(null, Back: allowBack, Cancel: !allowBack);
            }

            if (index == backIndex)
            {
                return new LevelUpAbilityPickResult(null, Back: true, Cancel: false);
            }

            if (index == cancelIndex)
            {
                return new LevelUpAbilityPickResult(null, Back: false, Cancel: true);
            }

            return new LevelUpAbilityPickResult(abilities[index], Back: false, Cancel: false);
        }
    }

    private static (LevelUpChoiceOptionMessage? Option, bool Back, bool Cancel) PromptLevelUpSingleChoice(
        LevelUpChoiceGroupMessage group,
        bool allowBack)
    {
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(group.Prompt)}[/]");
        var labels = new List<string>();
        var descriptions = new List<string>();
        foreach (var option in group.Options)
        {
            labels.Add(option.Label);
            descriptions.Add(option.Description);
        }

        var backIndex = -1;
        var cancelIndex = -1;
        if (allowBack)
        {
            backIndex = labels.Count;
            labels.Add("← Back");
            descriptions.Add("Return to the previous step.");
        }

        cancelIndex = labels.Count;
        labels.Add("Cancel Level Up");
        descriptions.Add("Abandon level-up without applying any changes.");
        var index = ChooseTableOptionIndex(group.Title, labels, descriptions, descriptions, allowEscape: true);
        if (index < 0)
        {
            return allowBack ? (null, true, false) : (null, false, true);
        }

        if (index == backIndex)
        {
            return (null, true, false);
        }

        if (index == cancelIndex)
        {
            return (null, false, true);
        }

        return (group.Options[index], false, false);
    }

    private static LevelUpMultiSelectResult PromptLevelUpMultiSelect(LevelUpChoiceGroupMessage group, bool allowBack)
    {
        var labels = new List<string>();
        var descriptions = new List<string>();
        foreach (var option in group.Options)
        {
            labels.Add(option.Label);
            descriptions.Add(option.Description);
        }

        var optionCount = labels.Count;
        var backIndex = -1;
        var cancelIndex = -1;
        if (allowBack)
        {
            backIndex = labels.Count;
            labels.Add("← Back");
            descriptions.Add("Return to the previous step.");
        }

        cancelIndex = labels.Count;
        labels.Add("Cancel Level Up");
        descriptions.Add("Abandon level-up without applying any changes.");
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(group.Prompt)}[/]");
        if (!Console.IsInputRedirected && !Console.IsOutputRedirected)
        {
            while (true)
            {
                var commands = new List<string>();
                var indices = ChooseMultiTableIndices(
                    group.Title,
                    labels,
                    descriptions,
                    descriptions,
                    0,
                    group.MaxPicks,
                    allowEscape: true,
                    issuedCommands: commands);
                if (indices is null)
                {
                    if (commands.Contains("cancel", StringComparer.OrdinalIgnoreCase))
                    {
                        return new LevelUpMultiSelectResult(null, Back: false, Cancel: true);
                    }

                    return allowBack
                        ? new LevelUpMultiSelectResult(null, Back: true, Cancel: false)
                        : new LevelUpMultiSelectResult(null, Back: false, Cancel: true);
                }

                if (indices.Contains(cancelIndex))
                {
                    return new LevelUpMultiSelectResult(null, Back: false, Cancel: true);
                }

                if (backIndex >= 0 && indices.Contains(backIndex))
                {
                    return new LevelUpMultiSelectResult(null, Back: true, Cancel: false);
                }

                var chosen = indices
                    .Where(i => i < optionCount)
                    .Select(i => group.Options[i].Id)
                    .ToArray();
                if (chosen.Length < group.MinPicks || chosen.Length > group.MaxPicks)
                {
                    ClearScreen();
                    AnsiConsole.MarkupLine($"[red]Choose exactly {group.MinPicks} option{(group.MinPicks == 1 ? string.Empty : "s")}.[/]");
                    AnsiConsole.MarkupLine($"[grey]{Markup.Escape(group.Prompt)}[/]");
                    continue;
                }

                return new LevelUpMultiSelectResult(chosen, Back: false, Cancel: false);
            }
        }

        AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(group.Title)}[/]");
        for (var i = 0; i < labels.Count; i++)
        {
            AnsiConsole.MarkupLine($"  [yellow]{i + 1}[/]. {Markup.Escape(labels[i])}");
            if (!string.IsNullOrWhiteSpace(descriptions[i]))
            {
                foreach (var line in descriptions[i].Replace("\r\n", "\n").Split('\n'))
                {
                    AnsiConsole.MarkupLine($"     [grey]{Markup.Escape(line)}[/]");
                }
            }
        }

        while (true)
        {
            var raw = AskText($"Select {group.MinPicks}-{group.MaxPicks} option numbers (or /back, /cancel):");
            var trimmed = raw.Trim();
            if (string.Equals(trimmed, "/back", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "back", StringComparison.OrdinalIgnoreCase))
            {
                return allowBack
                    ? new LevelUpMultiSelectResult(null, Back: true, Cancel: false)
                    : new LevelUpMultiSelectResult(null, Back: false, Cancel: true);
            }

            if (string.Equals(trimmed, "/cancel", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "cancel", StringComparison.OrdinalIgnoreCase))
            {
                return new LevelUpMultiSelectResult(null, Back: false, Cancel: true);
            }

            var tokens = trimmed.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var picked = new List<string>();
            var invalid = false;
            var wantBack = false;
            var wantCancel = false;
            foreach (var token in tokens)
            {
                if (string.Equals(token, "/back", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "back", StringComparison.OrdinalIgnoreCase))
                {
                    wantBack = true;
                    continue;
                }

                if (string.Equals(token, "/cancel", StringComparison.OrdinalIgnoreCase) || string.Equals(token, "cancel", StringComparison.OrdinalIgnoreCase))
                {
                    wantCancel = true;
                    continue;
                }

                if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) &&
                    number >= 1 &&
                    number <= labels.Count)
                {
                    var row = number - 1;
                    if (row == cancelIndex)
                    {
                        wantCancel = true;
                    }
                    else if (row == backIndex)
                    {
                        wantBack = true;
                    }
                    else if (row < optionCount)
                    {
                        picked.Add(group.Options[row].Id);
                    }
                    else
                    {
                        invalid = true;
                        break;
                    }

                    continue;
                }

                var match = group.Options.FirstOrDefault(o => string.Equals(o.Id, token, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    picked.Add(match.Id);
                    continue;
                }

                invalid = true;
                break;
            }

            if (wantCancel)
            {
                return new LevelUpMultiSelectResult(null, Back: false, Cancel: true);
            }

            if (wantBack)
            {
                return allowBack
                    ? new LevelUpMultiSelectResult(null, Back: true, Cancel: false)
                    : new LevelUpMultiSelectResult(null, Back: false, Cancel: true);
            }

            if (invalid)
            {
                AnsiConsole.MarkupLine("[red]Invalid choice. Use the listed item numbers or option ids.[/]");
                continue;
            }

            if (picked.Distinct(StringComparer.OrdinalIgnoreCase).Count() != picked.Count)
            {
                AnsiConsole.MarkupLine("[red]Do not choose the same option twice.[/]");
                continue;
            }

            if (picked.Count < group.MinPicks || picked.Count > group.MaxPicks)
            {
                AnsiConsole.MarkupLine($"[red]Choose exactly {group.MinPicks} option{(group.MinPicks == 1 ? string.Empty : "s")}.[/]");
                continue;
            }

            return new LevelUpMultiSelectResult(picked.ToArray(), Back: false, Cancel: false);
        }
    }

    private static void RenderLevelUpErrors(IReadOnlyList<LevelUpValidationErrorMessage> errors)
    {
        foreach (var error in errors)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(error.Message)}[/]");
        }
    }

    private static void RenderLevelUpPreview(LevelUpPreviewMessage preview, IReadOnlyList<LevelUpValidationErrorMessage> errors)
    {
        var lines = new List<string>();
        if (preview.RolledHp)
        {
            lines.Add($"HP: Max HP {preview.MaxHpBefore} -> {preview.MaxHpAfterMin}-{preview.MaxHpAfterMax} (rolled gain +{preview.HpGainMin} to +{preview.HpGainMax}; rolled on Confirm)");
        }
        else if (preview.MaxHpAfterMin == preview.MaxHpAfterMax)
        {
            lines.Add($"HP: Max HP {preview.MaxHpBefore} -> {preview.MaxHpAfterMin} (+{preview.HpGainMin})");
        }
        else
        {
            lines.Add($"HP: Max HP {preview.MaxHpBefore} -> {preview.MaxHpAfterMin}-{preview.MaxHpAfterMax} (+{preview.HpGainMin} to +{preview.HpGainMax})");
        }

        foreach (var ability in preview.AbilityScoresAfter.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var before = preview.AbilityScoresBefore.GetValueOrDefault(ability);
            var after = preview.AbilityScoresAfter[ability];
            if (before != after)
            {
                lines.Add($"{ability}: {before} -> {after}");
            }
        }

        if (!string.IsNullOrWhiteSpace(preview.SubclassName))
        {
            lines.Add($"Subclass: {preview.SubclassName}");
        }

        if (!string.IsNullOrWhiteSpace(preview.FeatName))
        {
            var increase = string.IsNullOrWhiteSpace(preview.FeatAbilityIncrease) ? string.Empty : $" (+1 {preview.FeatAbilityIncrease})";
            lines.Add($"Feat: {preview.FeatName}{increase}");
        }

        foreach (var chosen in preview.ChosenFeatures)
        {
            var expertise = chosen.GrantsExpertise ? " (Expertise)" : string.Empty;
            lines.Add($"{chosen.FeatureName}: {chosen.OptionLabel}{expertise}");
        }

        if (preview.NewFeatureNames.Length > 0)
        {
            lines.Add($"New features: {string.Join(", ", preview.NewFeatureNames)}");
        }

        if (preview.NewCantripNames.Length > 0)
        {
            lines.Add($"Cantrips: {string.Join(", ", preview.NewCantripNames)}");
        }

        if (preview.NewPreparedSpellNames.Length > 0)
        {
            lines.Add($"Prepared spells: {string.Join(", ", preview.NewPreparedSpellNames)}");
        }

        if (preview.NewSpellbookSpellNames.Length > 0)
        {
            lines.Add($"Spellbook: {string.Join(", ", preview.NewSpellbookSpellNames)}");
        }

        if (preview.NewInvocationNames.Length > 0)
        {
            lines.Add($"Invocations: {string.Join(", ", preview.NewInvocationNames)}");
        }

        var slotLevels = preview.SpellSlotsBefore.Keys
            .Concat(preview.SpellSlotsAfter.Keys)
            .Concat(preview.MaxSpellSlotsBefore.Keys)
            .Concat(preview.MaxSpellSlotsAfter.Keys)
            .Distinct()
            .OrderBy(l => l);
        foreach (var level in slotLevels)
        {
            var beforeRem = preview.SpellSlotsBefore.GetValueOrDefault(level);
            var afterRem = preview.SpellSlotsAfter.GetValueOrDefault(level);
            var beforeMax = preview.MaxSpellSlotsBefore.GetValueOrDefault(level);
            var afterMax = preview.MaxSpellSlotsAfter.GetValueOrDefault(level);
            if (beforeRem != afterRem || beforeMax != afterMax)
            {
                lines.Add($"Spell slots L{level}: {beforeRem}/{beforeMax} -> {afterRem}/{afterMax}");
            }
        }

        if (lines.Count > 0)
        {
            foreach (var line in lines)
            {
                AnsiConsole.MarkupLine($"[grey]{Markup.Escape(line)}[/]");
            }
        }

        RenderLevelUpErrors(errors);
    }

    private static void LogSkippedLevelUpNotes(
        LevelUpFlowController controller,
        List<string> log,
        HashSet<string> loggedSkippedNotes)
    {
        foreach (var note in controller.SkippedChoiceNotes)
        {
            if (loggedSkippedNotes.Add(note))
            {
                log.Add(note);
                AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(note)}[/]");
            }
        }
    }

    private static int GetMetadataInt(IReadOnlyDictionary<string, string>? metadata, string key, int fallback)
    {
        if (metadata is not null &&
            metadata.TryGetValue(key, out var raw) &&
            int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        return fallback;
    }

    private enum LevelUpWizardAction
    {
        Applied,
        Back,
        Cancel,
    }

    private sealed record LevelUpGroupPromptResult(LevelUpWizardAction Action, LevelUpStepChoice? Choice = null);

    private sealed record LevelUpAbilityPickResult(LevelUpAbilityOptionMessage? Ability, bool Back, bool Cancel);

    private sealed record LevelUpAsiResult(Dictionary<string, int>? Increases, bool Back, bool Cancel);

    private sealed record LevelUpMultiSelectResult(string[]? Ids, bool Back, bool Cancel);

    private async Task PromptAndUseItemAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Guid? selectedEnemyId,
        Action<GameSnapshotResponse> onSnapshot,
        List<string> log,
        string? preselectedItemId = null)
    {
        if (this.playerId is null)
        {
            return;
        }

        var detailResponse = await this.client.SendAsync(new GetCharacterDetailRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (detailResponse is not GameCharacterDetailResponse detail)
        {
            log.Add(FormatGameError(detailResponse));
            return;
        }

        var inCombat = snapshot.InCombat && snapshot.Combat is not null;
        var usable = detail.Inventory
            .Where(i => i.Quantity > 0 && i.IsUsable && (inCombat || !i.TargetsEnemy))
            .ToArray();
        if (usable.Length == 0)
        {
            log.Add(string.IsNullOrWhiteSpace(preselectedItemId)
                ? "No usable items in inventory."
                : $"Hotbar item '{preselectedItemId}' is not available right now.");
            return;
        }

        GameInventoryEntryMessage chosen;
        if (!string.IsNullOrWhiteSpace(preselectedItemId))
        {
            var preselected = usable.FirstOrDefault(i =>
                string.Equals(i.ItemId, preselectedItemId, StringComparison.OrdinalIgnoreCase));
            if (preselected is null)
            {
                log.Add($"Hotbar item '{preselectedItemId}' is not available right now.");
                return;
            }

            chosen = preselected;
        }
        else
        {
            var labels = usable
                .Select(i => i.Charges > 0 ? $"{i.Name} ({i.Charges} chg)" : $"{i.Name} (x{i.Quantity})")
                .ToArray();
            var descriptions = usable
                .Select(ItemUseText.BuildChoiceDescription)
                .ToArray();
            ClearScreen();
            var idx = ChooseTableOptionIndex("Use Item", labels, descriptions, descriptions, allowEscape: true);
            if (idx < 0)
            {
                return;
            }

            chosen = usable[idx];
        }

        Guid? targetId;
        if (chosen.TargetsEnemy)
        {
            targetId = selectedEnemyId;
        }
        else if (snapshot.ActiveParty.Length > 1 && !ItemUseText.IsConsumable(chosen))
        {
            ClearScreen();
            var partyLabels = snapshot.ActiveParty.Select(m => m.Name).ToArray();
            var partyDescs = snapshot.ActiveParty
                .Select(m => $"HP {m.CurrentHp}/{m.MaxHp} | AC {m.ArmorClass} | {m.ClassId} {m.Level}")
                .ToArray();
            var targetIdx = ChooseTableOptionIndex($"Use {chosen.Name} on", partyLabels, partyDescs, allowEscape: true);
            if (targetIdx < 0)
            {
                return;
            }

            targetId = snapshot.ActiveParty[targetIdx].CharacterId;
        }
        else
        {
            targetId = detail.CharacterId;
        }

        var useResponse = await this.client.SendAsync(new UseItemRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            ItemId = chosen.ItemId,
            TargetId = targetId,
        });
        if (useResponse is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(useResponse));
        }
    }

    private async Task PromptTalkToNpcAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var talkable = snapshot.Npcs
            .Where(n => !string.IsNullOrWhiteSpace(n.DialogueId) ||
                        snapshot.Merchants.Any(m => m.X == n.X && m.Y == n.Y && m.Z == n.Z))
            .ToArray();
        if (talkable.Length == 0)
        {
            log.Add("There is no one here with a conversation available.");
            return;
        }

        var controlled = snapshot.ActiveParty.FirstOrDefault(m => m.OwnerId == this.playerId) ?? snapshot.ActiveParty.FirstOrDefault();
        if (controlled is not null)
        {
            var adjacent = talkable.Where(n =>
                n.X < 0 || n.Y < 0 ||
                (n.Z == controlled.Z && Math.Max(Math.Abs(controlled.X - n.X), Math.Abs(controlled.Y - n.Y)) <= 1)).ToArray();
            if (adjacent.Length == 0)
            {
                var nearest = talkable[0];
                log.Add($"Move next to {nearest.Name} ({nearest.X},{nearest.Y},{nearest.Z}) to talk.");
                return;
            }

            talkable = adjacent;
        }

        SceneNpcSnapshotMessage npc;
        if (talkable.Length == 1)
        {
            npc = talkable[0];
        }
        else
        {
            ClearScreen();
            var labels = talkable.Select(n => $"{n.Name} ({n.Attitude})").Append("Cancel").ToList();
            var pick = Choose("Talk to NPC", labels);
            if (pick == "Cancel")
            {
                return;
            }

            npc = talkable[labels.IndexOf(pick)];
        }

        var linkedMerchant = snapshot.Merchants.FirstOrDefault(m => m.X == npc.X && m.Y == npc.Y && m.Z == npc.Z);
        if (linkedMerchant is not null)
        {
            await this.PromptNpcMerchantContextAsync(gameId, snapshot, npc, linkedMerchant, onUpdated, log);
            return;
        }

        var startResp = await this.client.SendAsync(new StartDialogueRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            NpcId = npc.NpcId,
        });
        if (startResp is not DialogueStateResponse state)
        {
            log.Add(FormatGameError(startResp));
            return;
        }

        while (true)
        {
            if (state.Snapshot is not null)
            {
                onUpdated(state.Snapshot);
            }

            foreach (var fb in state.Feedback)
            {
                log.Add(fb);
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold cyan]{Markup.Escape(state.Speaker)}[/]").LeftJustified());
            AnsiConsole.Write(new Panel(Markup.Escape(state.Text)) { Border = BoxBorder.Rounded });
            if (state.Feedback.Length > 0)
            {
                foreach (var fb in state.Feedback)
                {
                    AnsiConsole.MarkupLine($"[yellow]• {Markup.Escape(fb)}[/]");
                }
            }

            if (state.Ended || state.Choices.Length == 0)
            {
                Pause();
                return;
            }

            var disabled = new HashSet<int>();
            var options = new List<string>();
            for (var i = 0; i < state.Choices.Length; i++)
            {
                var c = state.Choices[i];
                if (c.Available)
                {
                    options.Add(c.Text);
                }
                else
                {
                    disabled.Add(i);
                    options.Add($"{c.Text} [Unavailable: {c.DisabledReason ?? "Requirements not met"}]");
                }
            }

            var chosenIdx = ChooseIndex("Choose a response", options, disabledIndices: disabled);
            var chosen = state.Choices[chosenIdx];
            var nextResp = await this.client.SendAsync(new ChooseDialogueOptionRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
                DialogueId = state.DialogueId,
                ChoiceId = chosen.ChoiceId,
            });
            if (nextResp is not DialogueStateResponse nextState)
            {
                log.Add(FormatGameError(nextResp));
                return;
            }

            state = nextState;
        }
    }

    private async Task RunNpcDialogueAsync(
        Guid gameId,
        SceneNpcSnapshotMessage npc,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var startResp = await this.client.SendAsync(new StartDialogueRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            NpcId = npc.NpcId,
        });
        if (startResp is not DialogueStateResponse state)
        {
            log.Add(FormatGameError(startResp));
            return;
        }

        while (true)
        {
            if (state.Snapshot is not null)
            {
                onUpdated(state.Snapshot);
            }

            foreach (var fb in state.Feedback)
            {
                log.Add(fb);
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold cyan]{Markup.Escape(state.Speaker)}[/]").LeftJustified());
            AnsiConsole.Write(new Panel(Markup.Escape(state.Text)) { Border = BoxBorder.Rounded });
            if (state.Feedback.Length > 0)
            {
                foreach (var fb in state.Feedback)
                {
                    AnsiConsole.MarkupLine($"[yellow] {Markup.Escape(fb)}[/]");
                }
            }

            if (state.Ended || state.Choices.Length == 0)
            {
                Pause();
                return;
            }

            var disabled = new HashSet<int>();
            var options = new List<string>();
            for (var i = 0; i < state.Choices.Length; i++)
            {
                var c = state.Choices[i];
                if (c.Available)
                {
                    options.Add(c.Text);
                }
                else
                {
                    disabled.Add(i);
                    options.Add($"{c.Text} [Unavailable: {c.DisabledReason ?? "Requirements not met"}]");
                }
            }

            var chosenIdx = ChooseIndex("Choose a response", options, disabledIndices: disabled);
            var chosen = state.Choices[chosenIdx];
            var nextResp = await this.client.SendAsync(new ChooseDialogueOptionRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
                DialogueId = state.DialogueId,
                ChoiceId = chosen.ChoiceId,
            });
            if (nextResp is not DialogueStateResponse nextState)
            {
                log.Add(FormatGameError(nextResp));
                return;
            }

            state = nextState;
        }
    }

    private async Task PromptNpcMerchantContextAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        SceneNpcSnapshotMessage npc,
        SceneMerchantSnapshotMessage merchant,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var controller = new MerchantFlowController(this.playerId.Value, gameId, new ClientMerchantTransport(this.client));
        while (true)
        {
            if (!await controller.LoadAsync(merchant.MerchantId))
            {
                var error = controller.ErrorMessage ?? "Could not load merchant inventory.";
                log.Add(error);
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(error)}[/]");
                Pause();
                return;
            }

            var inv = controller.Inventory!;
            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold cyan]{Markup.Escape(npc.Name)}{(string.IsNullOrWhiteSpace(npc.Title) ? string.Empty : $" - {Markup.Escape(npc.Title)}")}[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(inv.MerchantName)} - {Markup.Escape(inv.Description)}[/]");
            AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}   [yellow]Merchant Coin:[/] {FormatCopperCoins(inv.MerchantCopper)}   [grey]Stock {inv.Stock.Length} | Services {inv.Services.Length} | Commissions {inv.Recipes.Length}[/]");
            AnsiConsole.WriteLine();

            var menuOptions = NpcMerchantContextMenu.BuildOptions(npc, inv);
            var options = new List<string>();
            var actions = new List<string>();
            var disabledIndices = new HashSet<int>();
            var disabledReasons = new Dictionary<int, string>();
            for (var i = 0; i < menuOptions.Count; i++)
            {
                var option = menuOptions[i];
                actions.Add(option.Action);
                if (option.DisabledReason is null)
                {
                    options.Add(option.Label);
                }
                else
                {
                    disabledIndices.Add(i);
                    disabledReasons[i] = option.DisabledReason;
                    options.Add($"{option.Label} [Unavailable: {option.DisabledReason}]");
                }
            }

            var choice = ChooseIndex($"Actions with {npc.Name}", options, details: null, allowEscape: false, disabledIndices: disabledIndices, disabledReasons: disabledReasons);
            if (choice < 0)
            {
                return;
            }

            switch (actions[choice])
            {
                case "talk":
                    await this.RunNpcDialogueAsync(gameId, npc, onUpdated, log);
                    continue;
                case "buy":
                    await this.PromptMerchantBuyAsync(controller, onUpdated, log);
                    continue;
                case "sell":
                    await this.PromptMerchantSellAsync(controller, onUpdated, log);
                    continue;
                case "buyback":
                    await this.PromptMerchantBuybackAsync(controller, onUpdated, log);
                    continue;
                case "services":
                    await this.PromptMerchantServicesAsync(controller, onUpdated, log);
                    continue;
                case "lodging":
                    var lodging = inv.Services.FirstOrDefault(s => s.ServiceId.Contains("lodging", StringComparison.OrdinalIgnoreCase));
                    if (lodging is not null)
                    {
                        await this.PromptMerchantServicePurchaseAsync(controller, lodging, onUpdated, log);
                    }

                    continue;
                case "food":
                    await this.PromptMerchantFoodAndDrinkAsync(controller, onUpdated, log);
                    continue;
                case "commission":
                    await this.PromptMerchantCommissionAsync(controller, onUpdated, log);
                    continue;
                default:
                    return;
            }
        }
    }

    private async Task PromptMerchantServicePurchaseAsync(
        MerchantFlowController controller,
        MerchantServiceMessage service,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        ClearScreen();
        AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(service.Name)}[/]").LeftJustified());
        AnsiConsole.MarkupLine($"[yellow]Cost:[/] {MerchantFlowController.FormatCopper(service.CostCopper)}   [yellow]Your Coin:[/] {FormatCopperCoins(controller.Inventory?.PlayerCopper ?? 0)}");
        AnsiConsole.Write(new Panel(Markup.Escape(controller.GetServicePreview(service))) { Header = new PanelHeader("EFFECT"), Expand = true });
        var unavailable = controller.GetServiceUnavailableReason(service);
        if (unavailable is not null)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(unavailable)}[/]");
            Pause();
            return;
        }

        var summary = $"Purchase service '{service.Name}' for {MerchantFlowController.FormatCopper(service.CostCopper)}? {service.Description}";
        if (!Confirm(summary))
        {
            return;
        }

        var outcome = await controller.PurchaseServiceAsync(service.ServiceId);
        ApplyMerchantOutcome(outcome, onUpdated, log);
    }

    private async Task PromptMerchantFoodAndDrinkAsync(
        MerchantFlowController controller,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        var inv = controller.Inventory;
        if (inv is null)
        {
            return;
        }

        var food = inv.Stock
            .Where(s => string.Equals(s.Detail?.Type, "Food", StringComparison.OrdinalIgnoreCase) || s.ItemId is "ale-mug" or "bread-loaf" or "rations")
            .ToArray();
        if (food.Length == 0)
        {
            log.Add("No food or drink is available here.");
            return;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(inv.MerchantName)} - Food & Drink[/]").LeftJustified());
        AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}");
        var labels = food.Select(item => $"{item.Name} (x{item.Quantity}) - {MerchantFlowController.FormatCopper(item.PriceCopper)}").Append("Back").ToList();
        var details = food.Select(item => controller.GetStockPreview(item)).Append(string.Empty).ToList();
        var choice = ChooseIndex("Buy Food & Drink (Esc backs out)", labels, details, true);
        if (choice < 0 || choice == labels.Count - 1)
        {
            return;
        }

        await this.ShowMerchantBuyItemAsync(controller, food[choice], onUpdated, log);
    }

    private async Task PromptMerchantCommissionAsync(
        MerchantFlowController controller,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        var inv = controller.Inventory;
        if (inv is null || inv.Recipes.Length == 0)
        {
            log.Add("This merchant has no commissions available.");
            return;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(inv.MerchantName)} - Commissions[/]").LeftJustified());
        AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}");
        var labels = new List<string>();
        var details = new List<string>();
        var disabled = new HashSet<int>();
        var disabledReasons = new Dictionary<int, string>();
        for (var i = 0; i < inv.Recipes.Length; i++)
        {
            var recipe = inv.Recipes[i];
            labels.Add($"{recipe.Name} - {MerchantFlowController.FormatCopper(recipe.TotalCostCopper)}");
            details.Add(controller.GetRecipePreview(recipe));
            var reason = controller.GetRecipeUnavailableReason(recipe);
            if (reason is not null)
            {
                disabled.Add(i);
                disabledReasons[i] = reason;
            }
        }

        labels.Add("Back");
        details.Add(string.Empty);
        var choice = ChooseIndex("Order Commission (Esc backs out)", labels, details, true, disabled, disabledReasons);
        if (choice < 0 || choice == labels.Count - 1)
        {
            return;
        }

        var selected = inv.Recipes[choice];
        ClearScreen();
        AnsiConsole.Write(new Rule($"[bold green]Commission: {Markup.Escape(selected.Name)}[/]").LeftJustified());
        AnsiConsole.Write(new Panel(Markup.Escape(controller.GetRecipePreview(selected))) { Header = new PanelHeader("COMMISSION"), Expand = true });
        if (!Confirm($"Order commission '{selected.Name}' for {MerchantFlowController.FormatCopper(selected.TotalCostCopper)}?"))
        {
            return;
        }

        var outcome = await controller.PurchaseCommissionAsync(selected.RecipeId);
        ApplyMerchantOutcome(outcome, onUpdated, log);
    }

    private async Task PromptMerchantMenuAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        if (snapshot.Merchants.Length == 0)
        {
            log.Add("There are no merchants in this area.");
            return;
        }

        var merchants = snapshot.Merchants;
        var controlled = snapshot.ActiveParty.FirstOrDefault(m => m.OwnerId == this.playerId) ?? snapshot.ActiveParty.FirstOrDefault();
        if (controlled is not null)
        {
            var adjacent = merchants.Where(m =>
                m.X < 0 || m.Y < 0 ||
                (m.Z == controlled.Z && Math.Max(Math.Abs(controlled.X - m.X), Math.Abs(controlled.Y - m.Y)) <= 1)).ToArray();
            if (adjacent.Length == 0)
            {
                var nearest = merchants[0];
                log.Add($"Move next to a merchant (e.g., {nearest.Name} at ({nearest.X},{nearest.Y},{nearest.Z})) to trade.");
                return;
            }

            merchants = adjacent;
        }

        SceneMerchantSnapshotMessage selected;
        if (merchants.Length == 1)
        {
            selected = merchants[0];
        }
        else
        {
            ClearScreen();
            var labels = merchants.Select(m => $"{m.Name} ({m.MerchantType})").Append("Back").ToList();
            var pick = Choose("Visit Merchant", labels);
            if (pick == "Back")
            {
                return;
            }

            selected = merchants[labels.IndexOf(pick)];
        }

        var linkedNpc = snapshot.Npcs.FirstOrDefault(n =>
            n.X == selected.X && n.Y == selected.Y && n.Z == selected.Z);
        if (linkedNpc is not null)
        {
            await this.PromptNpcMerchantContextAsync(gameId, snapshot, linkedNpc, selected, onUpdated, log);
            return;
        }

        var controller = new MerchantFlowController(this.playerId.Value, gameId, new ClientMerchantTransport(this.client));
        if (!await controller.LoadAsync(selected.MerchantId))
        {
            var error = controller.ErrorMessage ?? "Could not load merchant inventory.";
            log.Add(error);
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(error)}[/]");
            Pause();
            return;
        }

        while (true)
        {
            var inv = controller.Inventory;
            if (inv is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(inv.MerchantName)}[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(inv.Description)}[/]");
            AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}   [yellow]Merchant Coin:[/] {FormatCopperCoins(inv.MerchantCopper)}   [grey]Stock {inv.Stock.Length} | Sellable {inv.SellableItems.Length} | Buyback {inv.Buyback.Length}[/]");
            AnsiConsole.WriteLine();

            var mode = Choose("Merchant Actions", new[] { "Buy Items", "Sell Items", "Buy Back", "Services", "Leave Shop" });
            if (mode == "Leave Shop")
            {
                return;
            }

            if (mode == "Buy Items")
            {
                await this.PromptMerchantBuyAsync(controller, onUpdated, log);
            }
            else if (mode == "Sell Items")
            {
                await this.PromptMerchantSellAsync(controller, onUpdated, log);
            }
            else if (mode == "Buy Back")
            {
                await this.PromptMerchantBuybackAsync(controller, onUpdated, log);
            }
            else if (mode == "Services")
            {
                await this.PromptMerchantServicesAsync(controller, onUpdated, log);
            }
        }
    }

    private static MerchantSort NextMerchantSort(MerchantSort sort)
    {
        var values = Enum.GetValues<MerchantSort>();
        return values[(Array.IndexOf(values, sort) + 1) % values.Length];
    }

    private async Task PromptMerchantBuyAsync(
        MerchantFlowController controller,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        while (true)
        {
            var inv = controller.Inventory;
            if (inv is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(inv.MerchantName)} - Buy Items[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}   [bold]Search:[/] \"{Markup.Escape(controller.StockSearch)}\"   [bold]Sort:[/] {MerchantFlowController.GetSortLabel(controller.StockSort)}");
            var visible = controller.GetVisibleStock();
            if (visible.Count == 0)
            {
                AnsiConsole.MarkupLine("[grey]Nothing in stock matches.[/]");
            }

            var labels = new List<string>
            {
                $"Search stock… (current: \"{controller.StockSearch}\")",
                $"Sort: {MerchantFlowController.GetSortLabel(controller.StockSort)} →",
            };
            var details = new List<string> { string.Empty, string.Empty };
            foreach (var item in visible)
            {
                var range = controller.GetBuyRange(item);
                var suffix = range.MaxQuantity <= 0 ? $" — {range.UnavailableReason}" : string.Empty;
                labels.Add($"{item.Name} (x{item.Quantity}) — {MerchantFlowController.FormatCopper(item.PriceCopper)}{suffix}");
                details.Add(controller.GetStockPreview(item) + (range.MaxQuantity <= 0 ? $"\nUnavailable: {range.UnavailableReason}" : string.Empty));
            }

            labels.Add("Back");
            details.Add(string.Empty);
            var choice = ChooseIndex("Buy Items (Esc backs out) — highlight for details", labels, details, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            if (choice == 0)
            {
                controller.SetStockSearch(AskText("Search stock (blank clears):", controller.StockSearch));
                continue;
            }

            if (choice == 1)
            {
                controller.SetStockSort(NextMerchantSort(controller.StockSort));
                continue;
            }

            var selected = visible[choice - 2];
            await this.ShowMerchantBuyItemAsync(controller, selected, onUpdated, log);
        }
    }

    private async Task ShowMerchantBuyItemAsync(
        MerchantFlowController controller,
        MerchantStockItemMessage item,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        ClearScreen();
        AnsiConsole.Write(new Rule($"[bold green]Buy {Markup.Escape(item.Name)}[/]").LeftJustified());
        var detailLines = controller.GetStockDetailLines(item);
        var comparisonLines = controller.GetStockComparisonLines(item);
        WriteItemDetailPanels(item.Detail?.Description, detailLines, comparisonLines);
        var range = controller.GetBuyRange(item);
        AnsiConsole.MarkupLine($"[yellow]In stock:[/] x{item.Quantity}   [yellow]Unit price:[/] {MerchantFlowController.FormatCopper(item.PriceCopper)}   [yellow]Your Coin:[/] {FormatCopperCoins(controller.Inventory?.PlayerCopper ?? 0)}");
        if (range.MaxQuantity <= 0)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(range.UnavailableReason ?? "Not available.")}[/]");
            Pause();
            return;
        }

        AnsiConsole.MarkupLine($"[grey]You can buy up to {range.MaxQuantity}.[/]");
        var quantity = AskInt($"Quantity to buy (1-{range.MaxQuantity})", 1, 1, range.MaxQuantity);
        var total = (long)item.PriceCopper * quantity;
        var summary = controller.DescribeBuy(item, quantity);
        AnsiConsole.MarkupLine($"[bold]{Markup.Escape(summary)}[/]");
        if (MerchantFlowController.RequiresConfirmation("buy", quantity, total) && !Confirm(summary))
        {
            return;
        }

        var outcome = await controller.BuyAsync(item.ItemId, quantity);
        ApplyMerchantOutcome(outcome, onUpdated, log);
    }

    private async Task PromptMerchantSellAsync(
        MerchantFlowController controller,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        while (true)
        {
            var inv = controller.Inventory;
            if (inv is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(inv.MerchantName)} - Sell Items[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}   [yellow]Merchant Coin:[/] {FormatCopperCoins(inv.MerchantCopper)}   [bold]Search:[/] \"{Markup.Escape(controller.SellableSearch)}\"   [bold]Sort:[/] {MerchantFlowController.GetSortLabel(controller.SellableSort)}");
            var visible = controller.GetVisibleSellable();
            if (visible.Count == 0)
            {
                AnsiConsole.MarkupLine("[grey]No sellable items match.[/]");
            }

            var labels = new List<string>
            {
                $"Search items… (current: \"{controller.SellableSearch}\")",
                $"Sort: {MerchantFlowController.GetSortLabel(controller.SellableSort)} →",
            };
            var details = new List<string>();
            details.AddRange(labels.Select(_ => string.Empty));
            foreach (var item in visible)
            {
                var markers = new List<string>();
                if (item.IsEquipped)
                {
                    markers.Add("equipped");
                }

                if (item.IsAttuned)
                {
                    markers.Add("attuned");
                }

                if (!string.IsNullOrWhiteSpace(item.UnsellableReason))
                {
                    markers.Add($"unsellable: {item.UnsellableReason}");
                }

                var markerText = markers.Count > 0 ? $" [{string.Join(", ", markers)}]" : string.Empty;
                labels.Add($"{item.Name} (x{item.Quantity}) - {MerchantFlowController.FormatCopper(item.SellPriceCopper)}{markerText}");
                details.Add(controller.GetSellablePreview(item) + (string.IsNullOrWhiteSpace(item.UnsellableReason) ? string.Empty : $"\nUnsellable: {item.UnsellableReason}"));
            }

            labels.Add("Back");
            details.Add(string.Empty);
            var choice = ChooseIndex("Sell Items (Esc backs out) — highlight for details", labels, details, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            if (choice == 0)
            {
                controller.SetSellableSearch(AskText("Search items (blank clears):", controller.SellableSearch));
                continue;
            }

            if (choice == 1)
            {
                controller.SetSellableSort(NextMerchantSort(controller.SellableSort));
                continue;
            }

            var selected = visible[choice - 2];
            await this.ShowMerchantSellItemAsync(controller, selected, onUpdated, log);
        }
    }

    private async Task ShowMerchantSellItemAsync(
        MerchantFlowController controller,
        MerchantSellableItemMessage item,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        ClearScreen();
        AnsiConsole.Write(new Rule($"[bold green]Sell {Markup.Escape(item.Name)}[/]").LeftJustified());
        var detailLines = controller.GetSellableDetailLines(item);
        var comparisonLines = controller.GetSellableComparisonLines(item);
        WriteItemDetailPanels(item.Detail?.Description, detailLines, comparisonLines);
        var range = controller.GetSellRange(item);
        AnsiConsole.MarkupLine($"[yellow]Owned:[/] x{item.Quantity}   [yellow]Offer per unit:[/] {MerchantFlowController.FormatCopper(item.SellPriceCopper)}   [yellow]Merchant Coin:[/] {FormatCopperCoins(controller.Inventory?.MerchantCopper ?? 0)}");
        if (range.MaxQuantity <= 0)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(range.UnavailableReason ?? "This item cannot be sold.")}[/]");
            Pause();
            return;
        }

        AnsiConsole.MarkupLine($"[grey]You can sell up to {range.MaxQuantity}.[/]");
        var quantity = AskInt($"Quantity to sell (1-{range.MaxQuantity})", 1, 1, range.MaxQuantity);
        var total = (long)item.SellPriceCopper * quantity;
        var summary = controller.DescribeSell(item, quantity);
        AnsiConsole.MarkupLine($"[bold]{Markup.Escape(summary)}[/]");
        if (MerchantFlowController.RequiresConfirmation("sell", quantity, total, item.IsEquipped, item.IsAttuned) && !Confirm(summary))
        {
            return;
        }

        var outcome = await controller.SellAsync(item.EntryId, quantity);
        ApplyMerchantOutcome(outcome, onUpdated, log);
    }

    private async Task PromptMerchantBuybackAsync(
        MerchantFlowController controller,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        while (true)
        {
            var inv = controller.Inventory;
            if (inv is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(inv.MerchantName)} - Buy Back[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}   [bold]Search:[/] \"{Markup.Escape(controller.BuybackSearch)}\"   [bold]Sort:[/] {MerchantFlowController.GetSortLabel(controller.BuybackSort)}");
            var visible = controller.GetVisibleBuyback();
            if (visible.Count == 0)
            {
                AnsiConsole.MarkupLine("[grey]No previously sold items match.[/]");
            }

            var labels = new List<string>
            {
                $"Search buyback… (current: \"{controller.BuybackSearch}\")",
                $"Sort: {MerchantFlowController.GetSortLabel(controller.BuybackSort)} →",
            };
            var details = new List<string>();
            details.AddRange(labels.Select(_ => string.Empty));
            foreach (var item in visible)
            {
                var range = controller.GetBuybackRange(item);
                var suffix = range.MaxQuantity <= 0 ? $" - {range.UnavailableReason}" : string.Empty;
                labels.Add($"{item.Name} (x{item.Quantity}) - {MerchantFlowController.FormatCopper(item.UnitPriceCopper)} each{suffix}");
                details.Add(controller.GetBuybackPreview(item) + (range.MaxQuantity <= 0 ? $"\nUnavailable: {range.UnavailableReason}" : string.Empty));
            }

            labels.Add("Back");
            details.Add(string.Empty);
            var choice = ChooseIndex("Buy Back (Esc backs out) — highlight for details", labels, details, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            if (choice == 0)
            {
                controller.SetBuybackSearch(AskText("Search buyback (blank clears):", controller.BuybackSearch));
                continue;
            }

            if (choice == 1)
            {
                controller.SetBuybackSort(NextMerchantSort(controller.BuybackSort));
                continue;
            }

            var selected = visible[choice - 2];
            await this.ShowMerchantBuybackItemAsync(controller, selected, onUpdated, log);
        }
    }

    private async Task ShowMerchantBuybackItemAsync(
        MerchantFlowController controller,
        MerchantBuybackItemMessage item,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        ClearScreen();
        AnsiConsole.Write(new Rule($"[bold green]Buy Back {Markup.Escape(item.Name)}[/]").LeftJustified());
        var detailLines = controller.GetBuybackDetailLines(item);
        var comparisonLines = controller.GetBuybackComparisonLines(item);
        WriteItemDetailPanels(item.Detail?.Description, detailLines, comparisonLines);
        var range = controller.GetBuybackRange(item);
        AnsiConsole.MarkupLine($"[yellow]Available:[/] x{item.Quantity}   [yellow]Buyback price:[/] {MerchantFlowController.FormatCopper(item.UnitPriceCopper)} each   [yellow]Your Coin:[/] {FormatCopperCoins(controller.Inventory?.PlayerCopper ?? 0)}");
        if (range.MaxQuantity <= 0)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(range.UnavailableReason ?? "Not available.")}[/]");
            Pause();
            return;
        }

        AnsiConsole.MarkupLine($"[grey]You can buy back up to {range.MaxQuantity}.[/]");
        var quantity = AskInt($"Quantity to buy back (1-{range.MaxQuantity})", 1, 1, range.MaxQuantity);
        var total = (long)item.UnitPriceCopper * quantity;
        var summary = controller.DescribeBuyback(item, quantity);
        AnsiConsole.MarkupLine($"[bold]{Markup.Escape(summary)}[/]");
        if (MerchantFlowController.RequiresConfirmation("buyback", quantity, total) && !Confirm(summary))
        {
            return;
        }

        var outcome = await controller.BuybackAsync(item.BuybackId, quantity);
        ApplyMerchantOutcome(outcome, onUpdated, log);
    }

    private async Task PromptMerchantServicesAsync(
        MerchantFlowController controller,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        while (true)
        {
            var inv = controller.Inventory;
            if (inv is null)
            {
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold green]{Markup.Escape(inv.MerchantName)} - Services[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[yellow]Your Coin:[/] {FormatCopperCoins(inv.PlayerCopper)}");
            if (inv.Services.Length == 0)
            {
                AnsiConsole.MarkupLine("[grey]This merchant offers no services.[/]");
                Pause();
                return;
            }

            var labels = new List<string>();
            var details = new List<string>();
            foreach (var service in inv.Services)
            {
                var reason = controller.GetServiceUnavailableReason(service);
                labels.Add($"{service.Name} - {MerchantFlowController.FormatCopper(service.CostCopper)}" + (reason is null ? string.Empty : $" (unavailable: {reason})"));
                details.Add(controller.GetServicePreview(service) + (reason is null ? string.Empty : $"\nUnavailable: {reason}"));
            }

            labels.Add("Back");
            details.Add(string.Empty);
            var choice = ChooseIndex("Purchase Service (Esc backs out) — highlight for details", labels, details, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            var selected = inv.Services[choice];
            await this.PromptMerchantServicePurchaseAsync(controller, selected, onUpdated, log);
        }
    }

    private static void ApplyMerchantOutcome(
        MerchantTradeOutcome outcome,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (outcome.Snapshot is not null && outcome.Snapshot.GameId != Guid.Empty)
        {
            onUpdated(outcome.Snapshot);
        }

        log.Add(outcome.Message);
        AnsiConsole.MarkupLine($"[{(outcome.Success ? "green" : "red")}]{Markup.Escape(outcome.Message)}[/]");
        Pause();
    }

    private void UpdatePresentationFeedback(GameSnapshotResponse snapshot, List<string> log)
    {
        var (sceneKey, notice) = TuiPresentationFeedback.DetectTransition(this.lastObservedSceneKey, snapshot, this.overlandMap);
        this.lastObservedSceneKey = sceneKey;
        if (notice is not null)
        {
            this.transitionNotice = notice;
            log.Add(notice);
        }
    }

    private void RenderInspectorOverlay(GameSnapshotResponse snapshot)
    {
        var lines = TuiInspector.BuildLines(
            snapshot,
            this.overlandMap,
            this.runDiagnostics,
            this.overlandController.ViewMode,
            this.overlandController.Pace,
            this.playerId);
        var content = new List<string>(lines)
        {
            string.Empty,
            $"Press any key to close (Esc/F4). {this.KeyLabel(KeyActions.ToggleInspector)} toggles this playtest diagnostics overlay.",
        };
        AnsiConsole.Write(new Panel(this.ThemeMarkup(string.Join('\n', content.Select(line => Markup.Escape(line)))))
        {
            Header = new PanelHeader($"INSPECTOR ({this.KeyLabel(KeyActions.ToggleInspector)})"),
            Border = BoxBorder.Rounded,
            BorderStyle = TuiTheme.BorderStyle(this.settings.HighContrast, Color.Magenta),
            Expand = true,
        });
    }

    private async Task RefreshRunDiagnosticsIfNeededAsync(Guid gameId, GameSnapshotResponse snapshot)
    {
        if (!this.showInspectorOverlay || this.playerId is null)
        {
            return;
        }

        var stamp = string.Create(
            CultureInfo.InvariantCulture,
            $"{gameId}|{snapshot.ViewMode}|{snapshot.SceneId}|{snapshot.ActiveZ}|{snapshot.ActiveParty.Length}|{snapshot.OverlandPosition?.X},{snapshot.OverlandPosition?.Y}|{snapshot.ElapsedSeconds}|{snapshot.InCombat}|{this.overlandMap?.PartyPosition?.X},{this.overlandMap?.PartyPosition?.Y}");
        if (this.runDiagnostics is not null && string.Equals(this.runDiagnosticsStamp, stamp, StringComparison.Ordinal))
        {
            return;
        }

        var response = await this.client.SendAsync(new GetRunDiagnosticsRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (response is RunDiagnosticsResponse diagnostics)
        {
            this.runDiagnostics = diagnostics;
            this.runDiagnosticsStamp = stamp;
        }
    }

    private async Task<OverlandMapSnapshotMessage?> EnsureOverlandMapAsync(Guid gameId, bool force = false)
    {
        if (this.playerId is null)
        {
            return null;
        }

        if (!force && this.overlandMap is not null)
        {
            return this.overlandMap;
        }

        var response = await this.client.SendAsync(new GetOverlandMapRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (response is OverlandMapResponse mapResponse)
        {
            this.overlandMap = mapResponse.Overland;
        }

        return this.overlandMap;
    }

    private bool TryApplyOverlandActionResult(
        object response,
        GameSnapshotResponse current,
        out GameSnapshotResponse next,
        List<string> log)
    {
        next = current;
        if (response is not OverlandActionResponse action)
        {
            log.Add(FormatGameError(response));
            return false;
        }

        var previousTile = this.CurrentOverlandTile();
        if (action.Overland is not null)
        {
            this.overlandMap = action.Overland;
        }

        var nextTile = this.CurrentOverlandTile(action.Snapshot?.OverlandPosition);
        if (action.Success && previousTile is not null && nextTile is not null &&
            nextTile.DangerTier > previousTile.DangerTier && nextTile.DangerTier >= 2)
        {
            log.Add($"Warning: entered Danger Tier {nextTile.DangerTier} ({nextTile.BiomeName}) ({(nextTile.DangerTier >= 4 ? "deadly" : nextTile.DangerTier >= 3 ? "very dangerous" : "dangerous")}).");
        }

        if (action.Snapshot is not null)
        {
            next = action.Snapshot;
        }

        if (!string.IsNullOrWhiteSpace(action.Message))
        {
            log.Add(action.Success ? action.Message : $"Failed: {action.Message}");
        }

        if (action.Success)
        {
            foreach (var idea in action.Events.Where(ev => !string.IsNullOrWhiteSpace(ev.Message)))
            {
                var line = idea.Message!;
                if (!log.Contains(line))
                {
                    log.Add(line);
                }
            }
        }

        return action.Success;
    }

    private async Task<GameSnapshotResponse> ExecuteOverlandActionAsync(
        object request,
        GameSnapshotResponse snapshot,
        List<string> log)
    {
        var response = await this.client.SendAsync(request);
        this.TryApplyOverlandActionResult(response, snapshot, out var next, log);
        return next;
    }

    private async Task PromptOverlandTravelAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var map = await this.EnsureOverlandMapAsync(gameId, force: true);
        if (map is null)
        {
            log.Add("Overland map is unavailable.");
            return;
        }

        var destinations = OverlandMapView.GetTravelDestinations(map);
        if (destinations.Count == 0 && map.PendingTravel is null)
        {
            log.Add("No discovered sites to travel to yet. Explore the map first.");
            return;
        }

        ClearScreen();
        var labels = new List<string>();
        if (map.PendingTravel is not null)
        {
            labels.Add("Abandon Pending Travel");
        }

        var destinationLabels = destinations
            .Select(site =>
            {
                var badges = QuestGuidanceExperience.FormatSiteBadges(site);
                var badgeText = string.IsNullOrWhiteSpace(badges) ? string.Empty : $" {badges}";
                return $"{site.Name} ({site.SiteKind}) - {site.DistanceMiles:0.0} mi, danger {site.DangerTier}{badgeText}";
            })
            .ToList();
        labels.AddRange(destinationLabels);
        labels.Add("Cancel");
        var pick = Choose("Travel to...", labels);
        if (string.IsNullOrWhiteSpace(pick) || pick == "Cancel")
        {
            return;
        }

        if (pick == "Abandon Pending Travel")
        {
            var abandonResponse = await this.client.SendAsync(
                this.overlandController.BuildAbandonTravelRequest(this.playerId.Value, gameId));
            this.TryApplyOverlandActionResult(abandonResponse, snapshot, out var abandonedSnapshot, log);
            onUpdated(abandonedSnapshot);
            return;
        }

        var targetIndex = destinationLabels.IndexOf(pick);
        if (targetIndex < 0 || targetIndex >= destinations.Count)
        {
            return;
        }

        var target = destinations[targetIndex];
        await this.PromptTravelConfirmationAsync(gameId, snapshot, target.SiteId, target.Name, onUpdated, log);
    }

    private OverlandTileMessage? CurrentOverlandTile(OverlandCoordinateMessage? overridePosition = null)
    {
        if (this.overlandMap is null)
        {
            return null;
        }

        var x = overridePosition?.X ?? this.overlandMap.PartyPosition?.X;
        var y = overridePosition?.Y ?? this.overlandMap.PartyPosition?.Y;
        return x is null || y is null
            ? null
            : this.overlandMap.Tiles?.FirstOrDefault(tile => tile.X == x && tile.Y == y);
    }

    private async Task<bool> PromptTravelConfirmationAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        string targetSiteId,
        string targetLabel,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return false;
        }

        var currentSnapshot = snapshot;
        while (true)
        {
            var previewResponse = await this.client.SendAsync(new OverlandTravelPreviewRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
                TargetSiteId = targetSiteId,
                TravelPace = this.overlandController.Pace,
            });
            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold yellow]Travel Preview[/] - {Markup.Escape(targetLabel)}").LeftJustified());
            if (previewResponse is not OverlandTravelPreviewResponse preview)
            {
                var error = FormatGameError(previewResponse);
                log.Add(error);
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(error)}[/]");
                Pause();
                return false;
            }

            if (!preview.Success)
            {
                log.Add($"Failed: {preview.Message}");
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(preview.Message)}[/]");
                Pause();
                return false;
            }

            if (this.overlandMap is not null)
            {
                var routeCoordinates = preview.RoutePath
                    .Select(coordinate => (coordinate.X, coordinate.Y))
                    .ToArray();
                (int X, int Y)? routeCenter = null;
                if (preview.RoutePath.Length > 0)
                {
                    routeCenter = (
                        (preview.RoutePath[0].X + preview.RoutePath[^1].X) / 2,
                        (preview.RoutePath[0].Y + preview.RoutePath[^1].Y) / 2);
                }

                var previewCols = Math.Max(30, GetConsoleWidth() - 4);
                var previewRows = Math.Max(8, Math.Min(16, GetConsoleWindowHeight() / 3));
                var routeLines = OverlandMapView.RenderMarkupLines(
                    this.overlandMap,
                    previewCols,
                    previewRows,
                    OverlandViewMode.Local,
                    routeCoordinates,
                    routeCenter);
                AnsiConsole.Write(new Panel(new Markup(this.ThemeMarkup(string.Join('\n', routeLines))))
                {
                    Header = new PanelHeader("ROUTE PREVIEW"),
                    Border = BoxBorder.Rounded,
                    Expand = true,
                });
            }

            foreach (var line in QuestGuidanceExperience.BuildTravelPreviewLines(preview))
            {
                AnsiConsole.MarkupLine(Markup.Escape(line));
            }

            var choice = Choose("Confirm travel", new[] { "Travel", "Change Pace", "Cancel" });
            if (string.IsNullOrWhiteSpace(choice) || choice == "Cancel")
            {
                return false;
            }

            if (choice == "Change Pace")
            {
                var pacePick = Choose("Travel pace", new[] { "Fast", "Normal", "Slow", "Back" });
                var changed = pacePick switch
                {
                    "Fast" => OverlandTravelPace.Fast,
                    "Normal" => OverlandTravelPace.Normal,
                    "Slow" => OverlandTravelPace.Slow,
                    _ => (OverlandTravelPace?)null,
                };
                if (changed.HasValue)
                {
                    this.overlandController.SetPace(changed.Value);
                }

                continue;
            }

            if (choice == "Travel")
            {
                var response = await this.client.SendAsync(
                    this.overlandController.BuildTravelRequest(this.playerId.Value, gameId, targetSiteId));
                this.TryApplyOverlandActionResult(response, currentSnapshot, out var next, log);
                onUpdated(next);
                return true;
            }
        }
    }

    private async Task EnterOverlandSiteAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var map = await this.EnsureOverlandMapAsync(gameId);
        var site = OverlandPlayController.FindCurrentSite(map);
        if (site is null)
        {
            log.Add("No discovered site at your current location.");
            return;
        }

        var response = await this.client.SendAsync(
            this.overlandController.BuildEnterSiteRequest(this.playerId.Value, gameId, site.SiteId));
        this.TryApplyOverlandActionResult(response, snapshot, out var next, log);
        onUpdated(next);
    }

    private async Task PromptTravelExitAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var selectableExits = new List<SceneExitSnapshotMessage>();
        foreach (var candidate in snapshot.Exits)
        {
            var duplicateOverland = string.Equals(candidate.TargetSceneId, "overland", StringComparison.OrdinalIgnoreCase) &&
                                    selectableExits.Any(existing => string.Equals(existing.TargetSceneId, "overland", StringComparison.OrdinalIgnoreCase));
            var duplicate = selectableExits.Any(existing =>
                string.Equals(existing.TargetSceneId, candidate.TargetSceneId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(existing.TargetSceneName, candidate.TargetSceneName, StringComparison.OrdinalIgnoreCase) &&
                existing.X == candidate.X && existing.Y == candidate.Y && existing.Z == candidate.Z);
            if (duplicateOverland || duplicate)
            {
                continue;
            }

            selectableExits.Add(candidate);
        }

        if (selectableExits.Count == 0)
        {
            log.Add("There are no exits to travel through in this scene.");
            return;
        }

        ClearScreen();
        var labels = selectableExits
            .Select(e => string.Equals(e.TargetSceneId, "overland", StringComparison.OrdinalIgnoreCase)
                ? "Return to Overland Map"
                : $"Travel to {e.TargetSceneName} ({e.TargetSceneId})")
            .Append("Cancel")
            .ToList();
        var pick = Choose("Scene Exits", labels);
        if (pick == "Cancel")
        {
            return;
        }

        var exit = selectableExits[labels.IndexOf(pick)];
        var request = OverlandPlayController.BuildExitRequest(this.playerId.Value, gameId, exit);
        var resp = await this.client.SendAsync(request);
        if (resp is OverlandActionResponse overlandAction)
        {
            if (overlandAction.Overland is not null)
            {
                this.overlandMap = overlandAction.Overland;
            }

            if (overlandAction.Snapshot is not null)
            {
                onUpdated(overlandAction.Snapshot);
            }

            log.Add(overlandAction.Success ? overlandAction.Message : $"Failed: {overlandAction.Message}");
        }
        else if (resp is GameActionResponse act)
        {
            onUpdated(act.Snapshot);
            log.Add(act.Message);
        }
        else
        {
            log.Add(FormatGameError(resp));
        }
    }

    private async Task ShowQuestJournalAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        Action<GameSnapshotResponse> onUpdated,
        List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var currentSnapshot = snapshot;
        void ApplySnapshot(GameSnapshotResponse next)
        {
            currentSnapshot = next;
            onUpdated(next);
        }

        QuestJournalResponse? journal = null;
        var hideCompleted = false;
        while (true)
        {
            if (journal is null)
            {
                var resp = await this.client.SendAsync(new GetQuestJournalRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                });
                if (resp is not QuestJournalResponse loaded)
                {
                    ClearScreen();
                    this.ShowError(resp);
                    Pause();
                    return;
                }

                journal = loaded;
                if (journal.Snapshot is not null)
                {
                    ApplySnapshot(journal.Snapshot);
                }
            }

            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold yellow]Quest Journal{(hideCompleted ? " (Hide Completed)" : string.Empty)}[/]").LeftJustified());
            if (journal.Quests.Length == 0)
            {
                AnsiConsole.MarkupLine("[grey]No quests yet. Talk to NPCs (N) to discover quests.[/]");
                Pause();
                return;
            }

            var ordered = journal.Quests
                .Where(q => !hideCompleted || !string.Equals(q.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                .OrderBy(QuestStatusPriority)
                .ThenBy(q => q.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (ordered.Length == 0)
            {
                AnsiConsole.MarkupLine("[grey]No quests match the current filter. All quests are completed.[/]");
                var toggleOnly = Choose("Quest Journal", new[] { "Filter: Show All", "Close" });
                if (toggleOnly == "Filter: Show All")
                {
                    hideCompleted = false;
                    continue;
                }

                return;
            }
            var labels = ordered
                .Select((q, index) =>
                {
                    var trackedTag = q.IsTracked ? "[Tracked] " : string.Empty;
                    var targetTag = q.Location is null
                        ? string.Empty
                        : $" -> {QuestGuidanceExperience.FormatLocationBrief(q.Location, this.overlandController.Pace)}";
                    var stageTag = string.IsNullOrWhiteSpace(q.StageName) ||
                                   string.Equals(q.StageName, q.Status, StringComparison.OrdinalIgnoreCase)
                        ? string.Empty
                        : $" - {q.StageName}";
                    var timerTag = !QuestGuidanceExperience.IsTerminalStatus(q.Status) && q.RemainingSeconds is { } remaining
                        ? $" (expires in {QuestGuidanceExperience.FormatRemainingDuration(remaining)})"
                        : string.Empty;
                    return $"{trackedTag}{q.Name} [{QuestGuidanceExperience.FormatQuestStatus(q.Status)}]{timerTag}{stageTag}{targetTag}";
                })
                .ToList();
            var hasTerminal = ordered.Any(q => QuestGuidanceExperience.IsTerminalStatus(q.Status));
            if (hasTerminal)
            {
                labels.Add("Remove all inactive quests");
            }

            var filterLabel = hideCompleted ? "Filter: Show All" : "Filter: Hide Completed";
            labels.Add(filterLabel);
            labels.Add("Close");
            var pick = Choose("Select quest", labels);
            if (string.IsNullOrWhiteSpace(pick) || pick == "Close")
            {
                return;
            }

            if (pick == filterLabel)
            {
                hideCompleted = !hideCompleted;
                continue;
            }

            if (pick == "Remove all inactive quests")
            {
                var dismissAll = await this.client.SendAsync(new DismissQuestRequest
                {
                    PlayerId = this.playerId.Value,
                    GameId = gameId,
                    QuestId = "*",
                });
                if (dismissAll is QuestJournalResponse updatedJournal)
                {
                    journal = updatedJournal;
                    if (updatedJournal.Snapshot is not null)
                    {
                        ApplySnapshot(updatedJournal.Snapshot);
                    }

                    log.Add("Removed inactive quests from the journal.");
                    if (this.overlandMap is not null)
                    {
                        await this.EnsureOverlandMapAsync(gameId, force: true);
                    }

                    continue;
                }

                var dismissAllError = FormatGameError(dismissAll);
                log.Add(dismissAllError);
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(dismissAllError)}[/]");
                Pause();
                continue;
            }

            var selectedIndex = labels.IndexOf(pick);
            if (selectedIndex < 0 || selectedIndex >= ordered.Length)
            {
                continue;
            }

            var selected = ordered[selectedIndex];
            while (true)
            {
                ClearScreen();
                AnsiConsole.Write(new Rule("[bold yellow]Quest Journal[/]").LeftJustified());
                var availability = QuestGuidanceExperience.GetTravelAvailability(currentSnapshot, selected.Location);
                var isTerminal = QuestGuidanceExperience.IsTerminalStatus(selected.Status);
                var lines = new List<string>
                {
                    $"Status: {QuestGuidanceExperience.FormatQuestStatus(selected.Status)}  |  Stage: {selected.StageName}",
                    selected.StageDescription,
                };
                var statusExplanation = QuestGuidanceExperience.DescribeQuestStatus(selected.Status, isRadiant: selected.Status is "Expired" or "Reassigned");
                if (!string.IsNullOrWhiteSpace(statusExplanation))
                {
                    lines.Add(statusExplanation);
                }

                lines.AddRange(QuestGuidanceExperience.BuildQuestTimeLines(selected));

                lines.Add($"Tracking: {(selected.IsTracked ? "Tracked" : isTerminal ? "Not trackable (inactive)" : "Not tracked")}");
                lines.Add($"Location: {(selected.Location is null ? "No target location." : QuestGuidanceExperience.FormatLocationDetail(selected.Location, this.overlandController.Pace))}");
                lines.Add($"Travel to Target: {(availability.Allowed ? "available" : $"unavailable - {availability.Reason}")}");
                foreach (var obj in selected.Objectives)
                {
                    var mark = obj.Completed ? "[x]" : "[ ]";
                    var opt = obj.Optional ? " (Optional)" : string.Empty;
                    lines.Add($"  {mark} {obj.Description} ({obj.CurrentCount}/{obj.RequiredCount}){opt}");
                }

                AnsiConsole.Write(new Panel(string.Join('\n', lines.Select(Markup.Escape)))
                {
                    Header = new PanelHeader(Markup.Escape(selected.Name)),
                    Border = BoxBorder.Rounded,
                });
                var actions = new List<string>();
                actions.Add(isTerminal ? "Remove from Journal" : selected.IsTracked ? "Untrack Quest" : "Track Quest");
                actions.Add("Travel to Target");
                if (!isTerminal)
                {
                    actions.Add("Abandon Quest");
                }

                var backIndex = actions.Count;
                actions.Add("Back");
                var disabled = availability.Allowed && !isTerminal ? null : new HashSet<int> { 1 };
                var disabledReasons = disabled is null
                    ? null
                    : new Dictionary<int, string> { [1] = isTerminal ? "Inactive quest - cannot travel to target." : availability.Reason };
                var actionIndex = ChooseIndex(
                    "Quest actions",
                    actions,
                    allowEscape: true,
                    disabledIndices: disabled,
                    disabledReasons: disabledReasons);
                if (actionIndex < 0 || actionIndex == backIndex)
                {
                    break;
                }

                if (!isTerminal && actionIndex == 2)
                {
                    if (!Confirm($"Abandon quest '{selected.Name}'? Any reputation gained when accepting will be revoked."))
                    {
                        continue;
                    }

                    var abandonResponse = await this.client.SendAsync(new AbandonQuestRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        QuestId = selected.QuestId,
                    });
                    if (abandonResponse is QuestJournalResponse abandonedJournal)
                    {
                        journal = abandonedJournal;
                        if (abandonedJournal.Snapshot is not null)
                        {
                            ApplySnapshot(abandonedJournal.Snapshot);
                        }

                        log.Add($"Abandoned quest: {selected.Name}");
                        if (this.overlandMap is not null)
                        {
                            await this.EnsureOverlandMapAsync(gameId, force: true);
                        }

                        break;
                    }

                    var abandonError = FormatGameError(abandonResponse);
                    log.Add(abandonError);
                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(abandonError)}[/]");
                    Pause();
                    break;
                }

                if (actionIndex == 0 && isTerminal)
                {
                    var dismissResponse = await this.client.SendAsync(new DismissQuestRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        QuestId = selected.QuestId,
                    });
                    if (dismissResponse is QuestJournalResponse updatedDismissed)
                    {
                        journal = updatedDismissed;
                        if (updatedDismissed.Snapshot is not null)
                        {
                            ApplySnapshot(updatedDismissed.Snapshot);
                        }

                        log.Add($"Removed quest from journal: {selected.Name}");
                        if (this.overlandMap is not null)
                        {
                            await this.EnsureOverlandMapAsync(gameId, force: true);
                        }

                        break;
                    }

                    var dismissError = FormatGameError(dismissResponse);
                    log.Add(dismissError);
                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(dismissError)}[/]");
                    Pause();
                    break;
                }

                if (actionIndex == 0)
                {
                    var trackResponse = await this.client.SendAsync(new SetTrackedQuestRequest
                    {
                        PlayerId = this.playerId.Value,
                        GameId = gameId,
                        QuestId = selected.IsTracked ? null : selected.QuestId,
                    });
                    if (trackResponse is QuestJournalResponse updated)
                    {
                        journal = updated;
                        if (updated.Snapshot is not null)
                        {
                            ApplySnapshot(updated.Snapshot);
                        }

                        log.Add(selected.IsTracked
                            ? $"Untracked quest: {selected.Name}"
                            : $"Tracking quest: {selected.Name}");
                        if (this.overlandMap is not null)
                        {
                            await this.EnsureOverlandMapAsync(gameId, force: true);
                        }

                        break;
                    }

                    var error = FormatGameError(trackResponse);
                    log.Add(error);
                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(error)}[/]");
                    Pause();
                    break;
                }

                if (actionIndex == 1 && availability.Allowed && selected.Location?.SiteId is { Length: > 0 } siteId)
                {
                    var traveled = await this.PromptTravelConfirmationAsync(
                        gameId,
                        currentSnapshot,
                        siteId,
                        selected.Location.Name,
                        ApplySnapshot,
                        log);
                    if (traveled)
                    {
                        return;
                    }
                }
            }
        }
    }

    private static int QuestStatusPriority(QuestJournalEntryMessage quest) => quest.Status switch
    {
        "Active" => 0,
        "ReadyToTurnIn" => 1,
        _ => 2,
    };

    private async Task ShowFactionsAndLawAsync(Guid gameId)
    {
        if (this.playerId is null)
        {
            return;
        }

        var resp = await this.client.SendAsync(new GetFactionsAndBountyRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        ClearScreen();
        AnsiConsole.Write(new Rule("[bold yellow]Factions & Law[/]").LeftJustified());
        if (resp is not FactionsAndBountyResponse data)
        {
            this.ShowError(resp);
            Pause();
            return;
        }

        var fTable = new Table().AddColumn("Faction").AddColumn("Reputation").AddColumn("Tier").AddColumn("Guards");
        foreach (var f in data.Factions)
        {
            fTable.AddRow(Markup.Escape(f.Name), f.Reputation.ToString(CultureInfo.InvariantCulture), Markup.Escape(f.TierName), Markup.Escape(f.GuardResponse));
        }

        AnsiConsole.Write(fTable);

        if (data.Jurisdictions.Length > 0)
        {
            AnsiConsole.WriteLine();
            var jTable = new Table().AddColumn("Jurisdiction").AddColumn("Wanted Tier").AddColumn("Heat").AddColumn("Bounty");
            foreach (var j in data.Jurisdictions)
            {
                jTable.AddRow(Markup.Escape(j.Name), Markup.Escape(j.WantedTier), j.Heat.ToString(CultureInfo.InvariantCulture), FormatCopperCoins(j.BountyCopper));
            }

            AnsiConsole.Write(jTable);
        }

        Pause();
    }

    internal static bool IsProceduralSaveSlot(SaveSlotMessage slot)
        => slot.WorldSeed.HasValue ||
           !string.IsNullOrWhiteSpace(slot.WorldName) ||
           !string.IsNullOrWhiteSpace(slot.WorldgenThemeId);

    internal static ExportProceduralWorldRequest CreateExportRequest(
        Guid playerId,
        Guid? gameId,
        string? saveId,
        string? packId,
        string? packVersion,
        string? fileName,
        bool overwrite,
        bool installInPackRegistry)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId ?? Guid.Empty,
            SaveId = string.IsNullOrWhiteSpace(saveId) ? null : saveId,
            PackId = string.IsNullOrWhiteSpace(packId) ? null : packId,
            PackVersion = string.IsNullOrWhiteSpace(packVersion) ? null : packVersion,
            FileName = string.IsNullOrWhiteSpace(fileName) ? null : fileName,
            Overwrite = overwrite,
            InstallInPackRegistry = installInPackRegistry,
        };

    internal static string GetDefaultLocalExportPath(string archiveFileName)
        => Path.Combine(Environment.CurrentDirectory, archiveFileName);

    internal static async Task<string> SaveExportedArchiveLocallyAsync(
        byte[] archiveBytes,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(archiveBytes);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        var fullPath = Path.GetFullPath(destinationPath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await File.WriteAllBytesAsync(fullPath, archiveBytes, cancellationToken);
        return fullPath;
    }

    private async Task BrowseAndExportProceduralWorldAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule("[bold yellow]Export Procedural World[/]").LeftJustified());
        var savesResponse = await this.client.SendAsync(new ListSavesRequest { PlayerId = this.playerId.Value });
        if (savesResponse is not SaveListResponse saveList)
        {
            this.ShowError(savesResponse);
            Pause();
            return;
        }

        var proceduralSaves = saveList.Saves
            .Where(IsProceduralSaveSlot)
            .OrderByDescending(slot => slot.UpdatedAtTicks)
            .ToArray();
        var choices = new List<string>();
        var details = new List<string>();
        Guid? activeGameId = null;
        if (this.activeGameId is { } liveGameId)
        {
            var mapResponse = await this.client.SendAsync(new GetOverlandMapRequest
            {
                PlayerId = this.playerId.Value,
                GameId = liveGameId,
            });
            if (mapResponse is OverlandMapResponse liveMap)
            {
                activeGameId = liveGameId;
                choices.Add($"Active Game Session - {liveMap.Overland.WorldName}");
                details.Add(
                    $"Export the current live procedural session (game {liveGameId}) | Theme: {liveMap.Overland.ThemeId}" +
                    (string.IsNullOrWhiteSpace(liveMap.Overland.PresetId) ? string.Empty : $" | Preset: {liveMap.Overland.PresetId}") +
                    ".");
            }
        }

        foreach (var slot in proceduralSaves)
        {
            var worldName = string.IsNullOrWhiteSpace(slot.WorldName) ? slot.DisplayName : slot.WorldName;
            choices.Add($"{slot.DisplayName} - {worldName}");
            details.Add(
                $"Save: {slot.SaveId} | Seed: {slot.WorldSeed} | Theme: {slot.WorldgenThemeId ?? "unknown"} | " +
                $"Updated: {new DateTime(slot.UpdatedAtTicks, DateTimeKind.Utc):yyyy-MM-dd HH:mm} UTC" +
                (slot.Corrupt ? " | CORRUPT" : string.Empty));
        }

        if (choices.Count == 0)
        {
            AnsiConsole.MarkupLine("[grey]No active procedural session or procedural saves are available to export.[/]");
            Pause();
            return;
        }

        choices.Add("Back");
        details.Add("Return to Pack Manager.");
        var selectedIndex = ChooseIndex("Select Procedural World to Export", choices, details);
        if (selectedIndex < 0 || choices[selectedIndex] == "Back")
        {
            return;
        }

        if (activeGameId is not null && selectedIndex == 0)
        {
            await this.PromptExportProceduralWorldAsync(
                activeGameId,
                null,
                "Active Game Session",
                $"Game {activeGameId}");
            return;
        }

        var saveOffset = activeGameId is not null ? 1 : 0;
        var selected = proceduralSaves[selectedIndex - saveOffset];
        var selectedWorldName = string.IsNullOrWhiteSpace(selected.WorldName) ? selected.DisplayName : selected.WorldName;
        await this.PromptExportProceduralWorldAsync(
            null,
            selected.SaveId,
            selectedWorldName,
            $"Save: {selected.SaveId} | Seed: {selected.WorldSeed} | Theme: {selected.WorldgenThemeId ?? "unknown"}");
    }

    private async Task PromptExportProceduralWorldAsync(
        Guid? gameId,
        string? saveId,
        string sourceLabel,
        string? sourceDetail,
        List<string>? log = null)
    {
        if (this.playerId is null)
        {
            return;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule("[bold yellow]Export Procedural World[/]").LeftJustified());
        var summary = new Table().AddColumn("Field").AddColumn("Value");
        summary.AddRow("Source", Markup.Escape(sourceLabel));
        if (!string.IsNullOrWhiteSpace(sourceDetail))
        {
            summary.AddRow("Details", Markup.Escape(sourceDetail));
        }

        if (gameId is { } activeGameId)
        {
            var mapResponse = await this.client.SendAsync(new GetOverlandMapRequest
            {
                PlayerId = this.playerId.Value,
                GameId = activeGameId,
            });
            if (mapResponse is OverlandMapResponse overlandMap)
            {
                summary.AddRow("World", Markup.Escape(overlandMap.Overland.WorldName));
                summary.AddRow("Theme", Markup.Escape(overlandMap.Overland.ThemeId));
                if (!string.IsNullOrWhiteSpace(overlandMap.Overland.PresetId))
                {
                    summary.AddRow("Preset", Markup.Escape(overlandMap.Overland.PresetId));
                }
            }
        }

        var packsResponse = await this.client.SendAsync(new ListContentPacksRequest { PlayerId = this.playerId.Value });
        if (packsResponse is ListContentPacksResponse packList &&
            !string.IsNullOrWhiteSpace(packList.ExportsDirectory))
        {
            summary.AddRow("Server Exports Folder", Markup.Escape(packList.ExportsDirectory));
        }

        AnsiConsole.Write(summary);
        var mode = Choose(
            "Export Options",
            new[] { "Use Default Pack Metadata", "Customize Pack ID / Version / File Name", "Cancel" });
        if (mode == "Cancel")
        {
            return;
        }

        string? packId = null;
        string? packVersion = null;
        string? fileName = null;
        if (mode == "Customize Pack ID / Version / File Name")
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[bold yellow]Customize Export Metadata[/]").LeftJustified());
            packId = NullIfWhiteSpace(AskText("Pack ID (blank for generated default)", string.Empty));
            packVersion = NullIfWhiteSpace(AskText("Pack Version (SemVer)", "1.0.0"));
            fileName = NullIfWhiteSpace(AskText("Archive file name (blank for <pack-id>.3drpgpack)", string.Empty));
        }

        var installChoice = Choose(
            "Install into Content Packs?",
            new[] { "No - write export archive only", "Yes - also install into Pack Registry" });
        var installInPackRegistry = installChoice.StartsWith("Yes", StringComparison.OrdinalIgnoreCase);
        var overwrite = false;
        ExportProceduralWorldResponse? exported = null;
        while (exported is null)
        {
            var request = CreateExportRequest(
                this.playerId.Value,
                gameId,
                saveId,
                packId,
                packVersion,
                fileName,
                overwrite,
                installInPackRegistry);
            var response = await this.client.SendAsync(request, timeout: TimeSpan.FromSeconds(60));
            if (response is not ExportProceduralWorldResponse exportResponse)
            {
                this.ShowError(response);
                Pause();
                return;
            }

            if (!exportResponse.Success && exportResponse.Code == "already_exists" && !overwrite)
            {
                AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(exportResponse.Message)}[/]");
                var overwriteChoice = Choose("Archive Already Exists", new[] { "Cancel", "Overwrite Existing Archive" });
                if (overwriteChoice != "Overwrite Existing Archive")
                {
                    return;
                }

                overwrite = true;
                continue;
            }

            exported = exportResponse;
        }

        if (!exported.Success)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[bold red]Export Failed[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[red]({Markup.Escape(exported.Code ?? "export_failed")}): {Markup.Escape(exported.Message)}[/]");
            foreach (var error in exported.Errors)
            {
                AnsiConsole.MarkupLine($"  [red]{Markup.Escape(error.Code)}: {Markup.Escape(error.Message)}[/]");
            }

            foreach (var warning in exported.Warnings)
            {
                AnsiConsole.MarkupLine($"  [yellow]Warning: {Markup.Escape(warning)}[/]");
            }

            Pause();
            return;
        }

        await this.ShowExportResultAsync(exported);
        log?.Add($"Exported procedural world '{exported.WorldName}' to '{exported.ArchivePath}'.");
    }

    private async Task ShowExportResultAsync(ExportProceduralWorldResponse exported)
    {
        ClearScreen();
        AnsiConsole.Write(new Rule("[bold green]Export Complete[/]").LeftJustified());
        var table = new Table().AddColumn("Field").AddColumn("Value");
        table.AddRow("World", Markup.Escape(exported.WorldName));
        table.AddRow(
            "Source",
            Markup.Escape(exported.SourceKind == "save"
                ? $"Save {exported.SaveId}"
                : $"Active Session {exported.GameId}"));
        table.AddRow("Pack", Markup.Escape($"{exported.PackId} v{exported.PackVersion}"));
        table.AddRow("Manifest", Markup.Escape(exported.ManifestName));
        if (!string.IsNullOrWhiteSpace(exported.ManifestDescription))
        {
            table.AddRow("Description", Markup.Escape(exported.ManifestDescription));
        }

        table.AddRow("Server Archive", Markup.Escape(exported.ArchivePath));
        table.AddRow("File", Markup.Escape(exported.ArchiveFileName));
        table.AddRow("SHA-256", Markup.Escape(exported.ArchiveHash));
        table.AddRow("Size", $"{exported.ArchiveSizeBytes} bytes");
        table.AddRow(
            "Contents",
            Markup.Escape(
                $"{exported.SceneCount} scenes, {exported.FactionCount} factions, {exported.JurisdictionCount} jurisdictions, " +
                $"{exported.EconomyPolicyCount} economy policies, {exported.MerchantCount} merchants, {exported.DialogueCount} dialogues, " +
                $"{exported.WorldNpcCount} NPCs, {exported.EncounterTableCount} encounter tables"));
        var installSummary = exported.Installed
            ? exported.InstalledPack is null
                ? "Yes"
                : $"Yes - {exported.InstalledPack.Id} v{exported.InstalledPack.Version}"
            : !string.IsNullOrWhiteSpace(exported.InstallMessage)
                ? $"No - {exported.InstallMessage}"
                : "No";
        table.AddRow("Installed", Markup.Escape(installSummary));
        AnsiConsole.Write(table);
        foreach (var warning in exported.Warnings)
        {
            AnsiConsole.MarkupLine($"[yellow]Warning: {Markup.Escape(warning)}[/]");
        }

        var localChoice = Choose("Save a copy to this computer?", new[] { "Skip Local Copy", "Save Copy..." });
        if (localChoice == "Save Copy...")
        {
            var defaultPath = GetDefaultLocalExportPath(exported.ArchiveFileName);
            var destinationPath = AskText("Local file path", defaultPath).Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(destinationPath))
            {
                destinationPath = defaultPath;
            }

            try
            {
                var savedPath = await SaveExportedArchiveLocallyAsync(exported.ArchiveBytes, destinationPath);
                AnsiConsole.MarkupLine($"[green]Saved local copy to {Markup.Escape(savedPath)}.[/]");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                AnsiConsole.MarkupLine($"[red]Could not save local copy: {Markup.Escape(ex.Message)}[/]");
            }
        }

        Pause();
    }

    private static string? NullIfWhiteSpace(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static SaveGameRequest BuildSaveAndLeaveRequest(Guid playerId, Guid gameId)
        => new()
        {
            PlayerId = playerId,
            GameId = gameId,
        };

    private int GetCurrentLobbyRole()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return 0;
        }

        return this.currentLobby.Members.FirstOrDefault(m => m.PlayerId == this.playerId)?.Role ?? 0;
    }

    private bool IsCurrentUserSpectator() => this.GetCurrentLobbyRole() == 1;

    private bool IsCurrentUserHost()
        => this.currentLobby is null ||
           (this.playerId is { } playerId && this.currentLobby.Members.Any(m => m.PlayerId == playerId && m.IsHost));

    private Guid? GetCurrentFollowCharacterId()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return null;
        }

        return this.currentLobby.Members.FirstOrDefault(m => m.PlayerId == this.playerId)?.FollowCharacterId;
    }

    private async Task<bool> TryLeaveGameAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return true;
        }

        if (this.GetCurrentLobbyRole() == 0 && this.IsCurrentUserHost())
        {
            return await this.TryHostSaveAndLeaveAsync(gameId, log);
        }

        return await this.TryPlayerLeaveAsync(gameId, log, "Leave Session");
    }

    private async Task<bool> TryHostSaveAndLeaveAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return true;
        }

        ClearScreen();
        var choice = Choose("Leave Game", TuiLeaveFlow.HostLeaveChoices, allowEscape: true);
        if (choice == TuiLeaveFlow.LeaveWithoutSaving)
        {
            return await this.TryHostLeaveWithoutSavingAsync(gameId, log);
        }

        if (choice != TuiLeaveFlow.SaveAndLeave)
        {
            return false;
        }

        this.saveStatus.MarkStarted();
        var resp = await this.client.SendAsync(BuildSaveAndLeaveRequest(this.playerId.Value, gameId));
        if (resp is SaveCompletedEvent completed)
        {
            this.saveStatus.MarkCompleted(completed.UpdatedAtTicks);
            log.Add($"Saved game '{completed.DisplayName}' (slot: {completed.SaveId}).");
            var leaveResp = await this.client.SendAsync(TuiLeaveFlow.BuildLeaveRequest(this.playerId.Value, gameId, skipSave: false));
            if (leaveResp is LeaveGameResponse leave && leave.Success)
            {
                this.ApplyLeaveResult(gameId, leave);
                this.pendingNotice = $"[green]Saved '{Markup.Escape(completed.DisplayName)}' and left the session.[/]";
                return true;
            }

            log.Add(FormatGameError(leaveResp));
            this.ShowError(leaveResp);
            Pause();
            return false;
        }

        if (resp is SaveFailedEvent failed)
        {
            this.saveStatus.MarkFailed(failed.Code, failed.Message);
            log.Add($"Save failed ({failed.Code}): {failed.Message}");
            ClearScreen();
            AnsiConsole.Write(new Panel($"[bold red]Save failed[/] ({Markup.Escape(failed.Code)}): {Markup.Escape(failed.Message)}\nProgress was not saved; you are still in the game.")
            {
                Header = new PanelHeader("SAVE FAILED"),
                Border = BoxBorder.Rounded,
                BorderStyle = new Style(Color.Red),
            });
            Pause();
            return false;
        }

        log.Add(FormatGameError(resp));
        return false;
    }

    private async Task<bool> TryHostLeaveWithoutSavingAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return true;
        }

        ClearScreen();
        this.RenderLinesPanel("LEAVE WITHOUT SAVING", TuiLeaveFlow.BuildLeaveWithoutSavingWarningLines(), Color.Yellow);
        var confirm = Choose("Are you sure?", TuiLeaveFlow.LeaveWithoutSavingChoices, allowEscape: true);
        if (confirm != TuiLeaveFlow.ConfirmLeaveWithoutSaving)
        {
            return false;
        }

        var leaveResp = await this.client.SendAsync(TuiLeaveFlow.BuildLeaveRequest(this.playerId.Value, gameId, skipSave: true));
        if (leaveResp is LeaveGameResponse leave && leave.Success)
        {
            log.Add("Left without saving.");
            this.ApplyLeaveResult(gameId, leave);
            this.pendingNotice = "[yellow]Left without saving. Any progress since the last autosave or manual save was discarded.[/]";
            return true;
        }

        log.Add(FormatGameError(leaveResp));
        this.ShowError(leaveResp);
        Pause();
        return false;
    }

    private async Task<bool> TryPlayerLeaveAsync(Guid gameId, List<string> log, string leaveLabel)
    {
        if (this.playerId is null)
        {
            return true;
        }

        ClearScreen();
        var choice = Choose("Leave Game", new[] { leaveLabel, "Cancel" }, allowEscape: true);
        if (choice != leaveLabel)
        {
            return false;
        }

        var leaveResp = await this.client.SendAsync(new LeaveGameRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (leaveResp is LeaveGameResponse leave && leave.Success)
        {
            log.Add(leave.Message);
            this.ApplyLeaveResult(gameId, leave);
            this.pendingNotice = leave.SessionEnded
                ? "[yellow]Session ended.[/]"
                : "[green]Left the session; you can re-enter from the lobby.[/]";
            return true;
        }

        log.Add(FormatGameError(leaveResp));
        this.ShowError(leaveResp);
        Pause();
        return false;
    }

    private void ApplyLeaveResult(Guid gameId, LeaveGameResponse leave)
    {
        if (leave.SessionEnded)
        {
            this.currentLobby = null;
        }

        if (this.activeGameId == gameId)
        {
            this.activeGameId = null;
            this.activeSaveId = null;
        }
    }

    private enum PauseMenuResult
    {
        Resume,
        Leave,
    }

    private static bool TryResolveKeypadMoveAction(ConsoleKey key, out string? action)
    {
        action = key switch
        {
            ConsoleKey.NumPad8 => KeyActions.MoveUp,
            ConsoleKey.NumPad2 => KeyActions.MoveDown,
            ConsoleKey.NumPad4 => KeyActions.MoveLeft,
            ConsoleKey.NumPad6 => KeyActions.MoveRight,
            ConsoleKey.NumPad7 => KeyActions.MoveUpLeft,
            ConsoleKey.NumPad9 => KeyActions.MoveUpRight,
            ConsoleKey.NumPad1 => KeyActions.MoveDownLeft,
            ConsoleKey.NumPad3 => KeyActions.MoveDownRight,
            _ => null,
        };
        return action is not null;
    }

    private static OverlandKeyAction ResolveOverlandAction(string? boundAction, ConsoleKeyInfo key)
    {
        if (boundAction is null && TryResolveKeypadMoveAction(key.Key, out var keypadBound))
        {
            boundAction = keypadBound;
        }

        if (boundAction is not null)
        {
            OverlandKeyAction? resolved = boundAction switch
            {
                KeyActions.MoveUp => new OverlandKeyAction(OverlandKeyActionKind.Explore, 0, -1),
                KeyActions.MoveDown => new OverlandKeyAction(OverlandKeyActionKind.Explore, 0, 1),
                KeyActions.MoveLeft => new OverlandKeyAction(OverlandKeyActionKind.Explore, -1, 0),
                KeyActions.MoveRight => new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, 0),
                KeyActions.MoveUpLeft => new OverlandKeyAction(OverlandKeyActionKind.Explore, -1, -1),
                KeyActions.MoveUpRight => new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, -1),
                KeyActions.MoveDownLeft => new OverlandKeyAction(OverlandKeyActionKind.Explore, -1, 1),
                KeyActions.MoveDownRight => new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, 1),
                KeyActions.OverlandTravel => new OverlandKeyAction(OverlandKeyActionKind.Travel),
                KeyActions.EnterSite => new OverlandKeyAction(OverlandKeyActionKind.EnterSite),
                KeyActions.DropIn => new OverlandKeyAction(OverlandKeyActionKind.DropIn),
                KeyActions.Rest => new OverlandKeyAction(OverlandKeyActionKind.Rest),
                KeyActions.CyclePace => new OverlandKeyAction(OverlandKeyActionKind.CyclePace),
                KeyActions.CycleMapRenderer => new OverlandKeyAction(OverlandKeyActionKind.CycleRenderer),
                KeyActions.CycleOverlandView => new OverlandKeyAction(OverlandKeyActionKind.CycleView),
                KeyActions.ContinueTravel => new OverlandKeyAction(OverlandKeyActionKind.ContinueTravel),
                KeyActions.Journal => new OverlandKeyAction(OverlandKeyActionKind.Journal),
                KeyActions.Factions => new OverlandKeyAction(OverlandKeyActionKind.Factions),
                KeyActions.Save => new OverlandKeyAction(OverlandKeyActionKind.Save),
                KeyActions.CharacterSheet => new OverlandKeyAction(OverlandKeyActionKind.CharacterSheet),
                KeyActions.Inventory => new OverlandKeyAction(OverlandKeyActionKind.Inventory),
                _ => (OverlandKeyAction?)null,
            };
            if (resolved is not null)
            {
                return resolved.Value;
            }
        }

        return key.Key switch
        {
            ConsoleKey.UpArrow => new OverlandKeyAction(OverlandKeyActionKind.Explore, 0, -1),
            ConsoleKey.DownArrow => new OverlandKeyAction(OverlandKeyActionKind.Explore, 0, 1),
            ConsoleKey.LeftArrow => new OverlandKeyAction(OverlandKeyActionKind.Explore, -1, 0),
            ConsoleKey.RightArrow => new OverlandKeyAction(OverlandKeyActionKind.Explore, 1, 0),
            ConsoleKey.Enter => new OverlandKeyAction(OverlandKeyActionKind.ContinueTravel),
            _ => new OverlandKeyAction(OverlandKeyActionKind.None),
        };
    }

    private async Task<PauseMenuResult> PauseMenuAsync(
        Guid gameId,
        List<string> log,
        TuiHelpContext helpContext,
        bool isObserver,
        int activeServiceCount = 0)
    {
        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[bold yellow]PAUSED[/]").LeftJustified());
            AnsiConsole.MarkupLine("[grey]Game paused. Autosave remains active; resume when ready, or choose Leave Game to save or leave without saving.[/]");
            var optionList = isObserver
                ? new List<string> { "Resume", "Help & Controls", "Settings", "Stop Watching" }
                : new List<string> { "Resume", "Save Game", "World Map (Read-Only)" };
            if (!isObserver && activeServiceCount > 0)
            {
                optionList.Add($"Active Services ({activeServiceCount})");
            }

            if (!isObserver)
            {
                optionList.AddRange(new[] { "Hotbar", "Help & Controls", "Settings", "Leave Game" });
            }

            var choice = Choose("Paused", optionList.ToArray(), allowEscape: true);
            if (string.IsNullOrEmpty(choice) || choice == "Resume")
            {
                return PauseMenuResult.Resume;
            }

            if (choice == "Save Game")
            {
                await this.PromptSaveGameAsync(gameId, log);
                continue;
            }

            if (choice == "World Map (Read-Only)")
            {
                await this.ShowWorldMapOverlayAsync(gameId);
                continue;
            }

            if (choice.StartsWith("Active Services", StringComparison.Ordinal))
            {
                await this.PromptActiveServicesAsync(gameId, log);
                continue;
            }

            if (choice == "Hotbar")
            {
                await this.HotbarManagerAsync(gameId, log);
                continue;
            }

            if (choice == "Help & Controls")
            {
                this.ShowHelpOverlay(helpContext);
                continue;
            }

            if (choice == "Settings")
            {
                await this.SettingsMenuAsync();
                continue;
            }

            if (choice == "Leave Game")
            {
                if (await this.TryLeaveGameAsync(gameId, log))
                {
                    return PauseMenuResult.Leave;
                }

                continue;
            }

            if (choice == "Stop Watching")
            {
                if (await this.TryPlayerLeaveAsync(gameId, log, "Stop Watching"))
                {
                    return PauseMenuResult.Leave;
                }
            }
        }
    }

    private async Task PromptActiveServicesAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        while (true)
        {
            var snapshotResponse = await this.client.SendAsync(new GetGameSnapshotRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
                ProjectionMode = SceneProjectionMode.LayerSlice2D,
            });
            if (snapshotResponse is not GameSnapshotResponse snapshot)
            {
                log.Add(FormatGameError(snapshotResponse));
                return;
            }

            ClearScreen();
            AnsiConsole.Write(new Rule("[bold green]ACTIVE SERVICES[/]").LeftJustified());
            if (snapshot.ActiveServices.Length == 0)
            {
                AnsiConsole.MarkupLine("[grey]No active services. Hire a specialist or rent services from innkeepers/merchants.[/]");
                Pause();
                return;
            }

            var labels = snapshot.ActiveServices
                .Select(service =>
                {
                    var remaining = Math.Max(0, service.RemainingSeconds);
                    return $"{service.Name} - {remaining / 3600}h {(remaining % 3600) / 60}m remaining";
                })
                .Append("Back")
                .ToList();
            var details = snapshot.ActiveServices
                .Select(service => service.Description)
                .Append(string.Empty)
                .ToList();
            var choice = ChooseIndex("Active Services (Esc backs out)", labels, details, true);
            if (choice < 0 || choice == labels.Count - 1)
            {
                return;
            }

            var selected = snapshot.ActiveServices[choice];
            if (!Confirm($"Dismiss '{selected.Name}' now? Remaining time is forfeited."))
            {
                continue;
            }

            var dismissResponse = await this.client.SendAsync(new DismissActiveServiceRequest
            {
                PlayerId = this.playerId.Value,
                GameId = gameId,
                ServiceId = selected.ServiceId,
            });
            if (dismissResponse is GameActionResponse action)
            {
                log.Add(action.Message);
                AnsiConsole.MarkupLine($"[{(action.Success ? "green" : "red")}]{Markup.Escape(action.Message)}[/]");
            }
            else
            {
                log.Add(FormatGameError(dismissResponse));
            }

            Pause();
        }
    }

    private async Task ShowWorldMapOverlayAsync(Guid gameId)
    {
        if (this.playerId is null)
        {
            return;
        }

        ClearScreen();
        var response = await this.client.SendAsync(new GetOverlandMapRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
        });
        if (response is not OverlandMapResponse mapResponse)
        {
            AnsiConsole.MarkupLine("[yellow]Overland map is not available for this campaign/scene.[/]");
            Pause();
            return;
        }

        var map = mapResponse.Overland;
        AnsiConsole.Write(new Rule("[bold yellow]World Map - Read-Only[/]").LeftJustified());
        AnsiConsole.MarkupLine($"[bold]{Markup.Escape(string.IsNullOrWhiteSpace(map.WorldName) ? "Overland Map" : map.WorldName)}[/]  [grey]{map.Width}x{map.Height} | Party ({map.PartyPosition?.X ?? 0},{map.PartyPosition?.Y ?? 0}) | Read-only inspection; close to return to your local scene.[/]");
        var width = Math.Max(20, GetConsoleWidth() - 4);
        var height = Math.Max(6, GetConsoleWindowHeight() - 10);
        var lines = OverlandMapView.RenderMarkupLines(map, width, height, OverlandViewMode.Overview);
        AnsiConsole.Write(new Panel(this.ThemeMarkup(string.Join('\n', lines)))
        {
            Border = BoxBorder.Rounded,
            BorderStyle = this.ThemeBorder(Color.Grey),
            Expand = true,
        });
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(OverlandMapView.BuildLegend())}[/]");
        Pause();
    }

    private async Task RunObserverGameAsync(Guid gameId)
    {
        if (this.playerId is null)
        {
            return;
        }

        this.saveStatus.Reset();
        this.ResetSessionCommunicationState();
        var initial = await this.client.SendAsync(new GetGameSnapshotRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            ProjectionMode = SceneProjectionMode.LayerSlice2D,
        });
        if (initial is not GameSnapshotResponse snapshot)
        {
            if (initial is LobbyErrorEvent initialError &&
                initialError.Code == "game_not_found" &&
                this.activeGameId == gameId)
            {
                this.activeGameId = null;
                this.activeSaveId = null;
            }

            this.ShowError(initial);
            return;
        }

        await this.LoadChatHistoryAsync(gameId);
        var log = new List<string>();
        var syncedSharedCount = 0;
        SyncSharedLog(log, snapshot, ref syncedSharedCount);
        while (true)
        {
            SyncSharedLog(log, snapshot, ref syncedSharedCount);
            if (TuiDisplayPolicy.IsTooSmall(GetConsoleWidth(), GetConsoleWindowHeight()))
            {
                ClearScreen();
                AnsiConsole.Write(new Panel(Markup.Escape(TuiDisplayPolicy.BuildTooSmallNotice(GetConsoleWidth(), GetConsoleWindowHeight())))
                {
                    Header = new PanelHeader("RESIZE TERMINAL"),
                    Border = BoxBorder.Rounded,
                    BorderStyle = TuiTheme.BorderStyle(this.settings.HighContrast, Color.Yellow),
                    Expand = true,
                });
                await Task.Delay(200);
                continue;
            }

            ClearScreen();
            this.RenderObserverDashboard(snapshot, log);
            var polled = await this.ReadGameKeyOrPollAsync(gameId, snapshot, log);
            if (polled.UpdatedSnapshot is not null)
            {
                snapshot = polled.UpdatedSnapshot;
                continue;
            }

            if (polled.RefreshRequested || polled.Key is not { } key)
            {
                continue;
            }

            var observerContext = snapshot.ViewMode == GameViewMode.Overland ? KeyContext.Overland : KeyContext.LocalScene;
            var observerBoundAction = this.keyBindings.MatchAction(key, observerContext);
            if (key.Key == ConsoleKey.F1 || observerBoundAction == KeyActions.Help)
            {
                this.ShowHelpOverlay(TuiHelpContext.Observer);
                continue;
            }

            if (key.Key == ConsoleKey.Escape || observerBoundAction == KeyActions.Pause)
            {
                var observerPause = await this.PauseMenuAsync(gameId, log, TuiHelpContext.Observer, isObserver: true, snapshot.ActiveServices.Length);
                if (observerPause == PauseMenuResult.Leave)
                {
                    return;
                }

                continue;
            }

            if (observerBoundAction == KeyActions.OpenChat)
            {
                await this.OpenGameChatAsync(gameId, snapshot, next => snapshot = next, log);
                continue;
            }

            if (key.Key == ConsoleKey.F)
            {
                if (this.currentLobby is null)
                {
                    log.Add("Follow target selection requires an active lobby.");
                    continue;
                }

                var labels = new List<string> { "Party Overview" };
                labels.AddRange(snapshot.ActiveParty.Select(member => $"{member.Name} ({member.ClassId} {member.Level})"));
                var picked = ChooseIndex("Follow Target", labels, null, allowEscape: true);
                if (picked < 0)
                {
                    continue;
                }

                Guid? targetId = picked == 0 ? null : snapshot.ActiveParty[picked - 1].CharacterId;
                var followResp = await this.client.SendAsync(new SetFollowTargetRequest
                {
                    PlayerId = this.playerId.Value,
                    LobbyId = this.currentLobby.LobbyId,
                    TargetPlayerId = this.playerId.Value,
                    FollowCharacterId = targetId,
                });
                if (followResp is LobbyStateUpdatedEvent updated)
                {
                    this.currentLobby = updated.Lobby;
                    log.Add(targetId is null
                        ? "Following party overview."
                        : $"Following {snapshot.ActiveParty.FirstOrDefault(member => member.CharacterId == targetId.Value)?.Name ?? "character"}.");
                }
                else
                {
                    log.Add(FormatGameError(followResp));
                    this.ShowError(followResp);
                }

                continue;
            }
        }
    }

    private void RenderObserverDashboard(GameSnapshotResponse snapshot, IReadOnlyList<string> log)
    {
        var sceneTitle = snapshot.ViewMode == GameViewMode.Overland
            ? (string.IsNullOrWhiteSpace(snapshot.SceneName) ? "Overland Map" : snapshot.SceneName)
            : (string.IsNullOrWhiteSpace(snapshot.SceneName) ? "No Scene" : snapshot.SceneName);
        var clock = TimeSpan.FromSeconds(snapshot.ElapsedSeconds).ToString(@"hh\:mm\:ss");
        var netBadgeMarkup = CommunicationExperience.FormatNetMarkup(this.lastLatencyMs, reconnecting: false, lost: this.latencyLost);
        AnsiConsole.Write(new Rule($"[bold yellow]OBSERVER MODE[/] - {Markup.Escape(sceneTitle)} - Clock {clock} - {netBadgeMarkup}").LeftJustified());
        AnsiConsole.Write(new Panel("[bold yellow]You are watching as a Spectator.[/] Gameplay actions are disabled. Follow targets are presentation focus only.")
        {
            Header = new PanelHeader("OBSERVER"),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(Color.Yellow),
            Expand = true,
        });

        var followId = this.GetCurrentFollowCharacterId();
        var followed = snapshot.ActiveParty.FirstOrDefault(member => member.CharacterId == followId);
        var partyTable = new Table().AddColumn("Focus").AddColumn("Name").AddColumn("Level").AddColumn("HP").AddColumn("AC").AddColumn("Status").AddColumn("Position");
        foreach (var member in snapshot.ActiveParty)
        {
            var isFollowed = followed is not null && member.CharacterId == followed.CharacterId;
            var status = FormatPartyStatusSummary(member, snapshot.InCombat);
            partyTable.AddRow(
                isFollowed ? ">" : string.Empty,
                Markup.Escape(member.Name),
                $"{Markup.Escape(member.ClassId)} {member.Level}",
                $"{member.CurrentHp}/{member.MaxHp}",
                member.ArmorClass.ToString(),
                Markup.Escape(string.IsNullOrWhiteSpace(status) ? "-" : status),
                snapshot.ViewMode == GameViewMode.Overland
                    ? $"({snapshot.OverlandPosition?.X ?? 0},{snapshot.OverlandPosition?.Y ?? 0})"
                    : $"({member.X},{member.Y},{member.Z})");
        }

        var focusLabel = followed is null ? "Party Overview" : $"Following {followed.Name}";
        AnsiConsole.Write(new Panel(partyTable)
        {
            Header = new PanelHeader($"PARTY - {focusLabel}"),
            Border = BoxBorder.Rounded,
            Expand = true,
        });
        AnsiConsole.Write(new Panel(Markup.Escape(QuestGuidanceExperience.BuildHudLine(snapshot, OverlandTravelPace.Normal)))
        {
            Header = new PanelHeader("TRACKED QUEST"),
            Border = BoxBorder.Rounded,
            Expand = true,
        });
        var sessionRosterLines = CommunicationExperience.BuildSessionRosterLines(snapshot);
        if (sessionRosterLines.Count > 0)
        {
            AnsiConsole.Write(new Panel(string.Join('\n', sessionRosterLines.Select(Markup.Escape)))
            {
                Header = new PanelHeader("SESSION"),
                Border = BoxBorder.Rounded,
                Expand = true,
            });
        }

        if (snapshot.PendingSharedTimeAction is { } pending)
        {
            this.RenderPendingSharedTimePanel(pending, viewerPlayerId: null, observer: true);
        }

        var logLinesBuilder = new List<string>(log.TakeLast(10).Select(Markup.Escape));
        foreach (var chat in this.chatLog.TakeLast(10))
        {
            var color = CommunicationExperience.GetChatColor(chat);
            logLinesBuilder.Add($"[{color}]{Markup.Escape(CommunicationExperience.FormatChatLine(chat, this.playerId ?? Guid.Empty))}[/]");
        }

        var logLines = logLinesBuilder.Count == 0 ? "[grey]No shared log entries yet.[/]" : string.Join('\n', logLinesBuilder);
        AnsiConsole.Write(new Panel(logLines)
        {
            Header = new PanelHeader(CommunicationExperience.BuildLogHeader(this.unreadChatCount)),
            Border = BoxBorder.Rounded,
            Expand = true,
        });
        AnsiConsole.Write(new Panel($"[bold]F[/] Change follow target  |  [bold]{Markup.Escape(this.keyBindings.FormatKey(KeyActions.OpenChat))}[/] Chat/Whisper  |  [bold]Q / Esc[/] Stop watching")
        {
            Border = BoxBorder.Rounded,
            Expand = true,
        });
    }

    internal static string FormatPendingSharedTimeAction(
        GamePendingSharedTimeActionMessage pending,
        Guid? viewerPlayerId = null,
        DateTime? utcNow = null,
        bool includeControls = true)
    {
        var now = (utcNow ?? DateTime.UtcNow).ToUniversalTime();
        var deadline = new DateTime(pending.ExpiresAtUtcTicks, DateTimeKind.Utc);
        var remaining = Math.Max(0, (int)Math.Ceiling((deadline - now).TotalSeconds));
        var lines = new List<string>
        {
            $"{pending.Description} ({pending.YesVotes}/{pending.EligibleCount} yes, {remaining}s remaining)",
        };
        foreach (var voter in pending.Voters)
        {
            var status = voter.Status switch
            {
                1 => "approved",
                2 => "rejected",
                _ => "waiting",
            };
            var choiceSummary = string.IsNullOrWhiteSpace(voter.ChoiceSummary) ? string.Empty : $" - {voter.ChoiceSummary}";
            lines.Add($"  {voter.DisplayName}: {status}{choiceSummary}");
        }

        if (includeControls)
        {
            if (viewerPlayerId is { } viewer)
            {
                var eligible = pending.Voters.Any(voter => voter.PlayerId == viewer);
                if (!eligible)
                {
                    lines.Add("  You are not eligible to vote on this proposal.");
                }
                else
                {
                    var controls = "  [Y] Approve  [N] Reject";
                    if (pending.InitiatorPlayerId == viewer)
                    {
                        controls += "  [C] Cancel";
                    }

                    lines.Add(controls);
                }
            }
            else
            {
                lines.Add("  [Y] Approve  [N] Reject  [C] Cancel (initiator only)");
            }
        }

        return string.Join("\n", lines);
    }

    private void RenderPendingSharedTimePanel(GamePendingSharedTimeActionMessage pending, Guid? viewerPlayerId, bool observer)
    {
        AnsiConsole.Write(new Panel(Markup.Escape(FormatPendingSharedTimeAction(pending, viewerPlayerId, includeControls: !observer)))
        {
            Header = new PanelHeader("PENDING PARTY VOTE"),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(Color.Yellow),
            Expand = true,
        });
    }

    internal static string FormatWeaponMasteryOption(GameWeaponMasteryOptionMessage option)
        => string.IsNullOrWhiteSpace(option.MasteryProperty)
            ? option.Name
            : $"{option.Name} ({option.MasteryProperty})";

    private async Task PromptSaveGameAsync(Guid gameId, List<string> log)
    {
        if (this.playerId is null)
        {
            return;
        }

        var filter = SaveSlotFilter.All;
        var saveId = string.Empty;
        var displayName = string.Empty;
        string? tag = null;
        var selectionMade = false;
        var savesToActiveSlot = true;
        while (!selectionMade)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[bold yellow]Save Game[/]").LeftJustified());
            var savesResponse = await this.client.SendAsync(new ListSavesRequest { PlayerId = this.playerId.Value });
            if (savesResponse is not SaveListResponse saveList)
            {
                this.ShowError(savesResponse);
                Pause();
                return;
            }

            var slots = TuiSaveSlots.FilterAndSort(saveList.Saves, filter);
            AnsiConsole.MarkupLine($"[grey]Filter: {Markup.Escape(TuiSaveSlots.FormatFilterName(filter))} ({slots.Length} of {saveList.Saves.Length} saves)[/]");
            var choices = new List<string> { "Save to Current Slot (active autosave slot)" };
            choices.AddRange(slots.Select(slot => $"Save Snapshot Copy to Existing Slot: {TuiSaveSlots.BuildSlotLabel(slot, this.IsCurrentSave(slot))}"));
            var changeFilterIndex = choices.Count;
            choices.Add($"Change Filter (current: {TuiSaveSlots.FormatFilterName(filter)})");
            var createNewIndex = choices.Count;
            choices.Add("Create New Snapshot Slot...");
            var cancelIndex = choices.Count;
            choices.Add("Cancel");
            var disabledIndices = new HashSet<int>();
            for (var i = 0; i < slots.Length; i++)
            {
                if (slots[i].Corrupt)
                {
                    disabledIndices.Add(i + 1);
                }
            }

            var choiceIndex = ChooseIndex("Save Game", choices, null, allowEscape: true, disabledIndices: disabledIndices);
            if (choiceIndex < 0 || choiceIndex == cancelIndex)
            {
                return;
            }

            if (choiceIndex == 0)
            {
                saveId = string.Empty;
                displayName = string.Empty;
                tag = null;
                savesToActiveSlot = true;
                selectionMade = true;
                break;
            }

            if (choiceIndex <= slots.Length)
            {
                var selectedSlot = slots[choiceIndex - 1];
                if (selectedSlot.Corrupt)
                {
                    continue;
                }

                if (!Confirm(TuiSaveSlots.BuildOverwriteConfirmation(selectedSlot)))
                {
                    continue;
                }

                saveId = selectedSlot.SaveId;
                displayName = selectedSlot.DisplayName;
                tag = null;
                savesToActiveSlot = string.Equals(selectedSlot.SaveId, this.activeSaveId, StringComparison.OrdinalIgnoreCase);
                selectionMade = true;
                break;
            }

            if (choiceIndex == changeFilterIndex)
            {
                var filterLabels = TuiSaveSlots.Filters.Select(TuiSaveSlots.FormatFilterName).ToList();
                var pickedFilter = Choose("Filter Saves", filterLabels);
                var filterIndex = filterLabels.IndexOf(pickedFilter);
                if (filterIndex >= 0)
                {
                    filter = TuiSaveSlots.Filters[filterIndex];
                }

                continue;
            }

            if (choiceIndex == createNewIndex)
            {
                string validatedName;
                while (true)
                {
                    var rawName = AskText("New snapshot display name (blank to cancel; active autosave slot is unchanged):", string.Empty);
                    if (string.IsNullOrWhiteSpace(rawName))
                    {
                        return;
                    }

                    if (TuiInputValidation.TryValidateSaveDisplayName(rawName, out validatedName, out var nameError))
                    {
                        break;
                    }

                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(nameError!)}[/]");
                }

                string normalizedTag;
                while (true)
                {
                    var rawTag = AskText("Optional tag (max 32 chars, blank for none):", string.Empty);
                    if (TuiInputValidation.TryValidateSaveTag(rawTag, out normalizedTag, out var tagError))
                    {
                        break;
                    }

                    AnsiConsole.MarkupLine($"[red]{Markup.Escape(tagError!)}[/]");
                }

                displayName = validatedName;
                tag = normalizedTag.Length == 0 ? null : normalizedTag;
                var existingIds = saveList.Saves.Select(slot => slot.SaveId).ToHashSet(StringComparer.OrdinalIgnoreCase);
                saveId = TuiInputValidation.GenerateSaveSlotId(displayName, DateTime.UtcNow);
                for (var attempt = 0; attempt < 5 && existingIds.Contains(saveId); attempt++)
                {
                    saveId = TuiInputValidation.GenerateSaveSlotId(displayName, DateTime.UtcNow);
                }

                savesToActiveSlot = false;
                selectionMade = true;
                break;
            }
        }

        this.saveStatus.MarkStarted();
        var resp = await this.client.SendAsync(new SaveGameRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            SaveId = saveId,
            DisplayName = displayName,
            Tag = tag,
        });
        if (resp is SaveCompletedEvent completed)
        {
            this.saveStatus.MarkCompleted(completed.UpdatedAtTicks);
            if (savesToActiveSlot)
            {
                this.activeSaveId = completed.SaveId;
            }

            var msg = savesToActiveSlot
                ? $"Saved game '{completed.DisplayName}' (active slot: {completed.SaveId})."
                : $"Saved snapshot '{completed.DisplayName}' (frozen slot: {completed.SaveId}); autosaves continue in the active slot.";
            log.Add(msg);
            AnsiConsole.MarkupLine($"[green]{Markup.Escape(msg)}[/]");
        }
        else if (resp is SaveFailedEvent failed)
        {
            this.saveStatus.MarkFailed(failed.Code, failed.Message);
            log.Add($"Save failed ({failed.Code}): {failed.Message}");
            AnsiConsole.MarkupLine($"[red]Save failed ({Markup.Escape(failed.Code)}): {Markup.Escape(failed.Message)}[/]");
        }
        else
        {
            this.saveStatus.MarkFailed("unexpected_response", resp.GetType().Name);
            this.ShowError(resp);
            log.Add(FormatGameError(resp));
        }

        Pause();
    }

    private static string FormatCopperCoins(int copper)
    {
        if (copper >= 100 && copper % 100 == 0)
        {
            return $"{copper / 100} gp";
        }

        if (copper >= 10 && copper % 10 == 0)
        {
            return $"{copper / 10} sp";
        }

        return $"{copper} cp";
    }

    private async Task HandleDoorInteractionAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        List<string> log,
        Action<GameSnapshotResponse> onSnapshot)
    {
        if (this.playerId is null || snapshot.ActiveParty.Length == 0)
        {
            log.Add("No active character to interact with doors.");
            return;
        }

        var hero = snapshot.ActiveParty.FirstOrDefault(member => member.OwnerId == this.playerId.Value) ?? snapshot.ActiveParty[0];
        var adjacent = snapshot.Doors
            .Where(door => !(door.Secret && !door.Discovered) &&
                           door.Z == hero.Z &&
                           Math.Max(Math.Abs(door.X - hero.X), Math.Abs(door.Y - hero.Y)) <= 1)
            .ToArray();
        if (adjacent.Length == 0)
        {
            log.Add("No door adjacent. Move next to a door first.");
            return;
        }

        GameDoorSnapshotMessage door;
        if (adjacent.Length == 1)
        {
            door = adjacent[0];
        }
        else
        {
            var doorLabels = adjacent.Select(d => $"Door {d.DoorId} at ({d.X},{d.Y})").ToArray();
            var doorIndex = ChooseIndex("Adjacent doors", doorLabels);
            door = adjacent[doorIndex];
        }

        var action = DoorInteractionExperience.GetContextualAction(door);
        if (action is null)
        {
            var actionChoice = Choose("Door action", DoorInteractionExperience.BuildLockedActionChoices());
            action = DoorInteractionExperience.ResolveLockedActionChoice(actionChoice);
            if (action is null)
            {
                return;
            }
        }

        var response = await this.client.SendAsync(new ExplorationDoorActionRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            DoorId = door.DoorId,
            Action = action,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private async Task HandleTrapInteractionAsync(
        Guid gameId,
        GameSnapshotResponse snapshot,
        List<string> log,
        Action<GameSnapshotResponse> onSnapshot)
    {
        if (this.playerId is null)
        {
            return;
        }

        var candidates = snapshot.Traps.Where(trap => trap.Detected && !trap.Disarmed && !trap.Triggered).ToArray();
        if (candidates.Length == 0)
        {
            log.Add("No detected traps to disarm. Press F to search the room first.");
            return;
        }

        var trap = candidates.Length == 1
            ? candidates[0]
            : candidates[ChooseIndex(
                "Detected traps",
                candidates.Select(item => $"{item.Name} ({item.TrapId})").ToArray(),
                candidates.Select(item => $"Disarm DC: {item.DisarmDC}\nSkill: {item.DisarmSkill}").ToArray())];
        var response = await this.client.SendAsync(new ExplorationDisarmTrapRequest
        {
            PlayerId = this.playerId.Value,
            GameId = gameId,
            TrapId = trap.TrapId,
        });
        if (response is GameActionResponse result)
        {
            onSnapshot(result.Snapshot);
            log.Add(result.Message);
        }
        else
        {
            log.Add(FormatGameError(response));
        }
    }

    private static string FormatGameError(object response)
        => response is LobbyErrorEvent error
            ? $"Error ({error.Code}): {error.Message}"
            : $"Unexpected response: {response.GetType().Name}";

    private static string DescribePendingTravel(PendingTravelMessage pending)
    {
        if (!string.IsNullOrWhiteSpace(pending.DestinationLabel))
        {
            return pending.DestinationLabel!;
        }

        if (!string.IsNullOrWhiteSpace(pending.TargetSiteId))
        {
            return pending.TargetSiteId!;
        }

        if (pending.TargetX.HasValue && pending.TargetY.HasValue)
        {
            return $"({pending.TargetX},{pending.TargetY})";
        }

        return "destination";
    }

    private static void SyncSharedLog(List<string> log, GameSnapshotResponse snapshot, ref int syncedSharedCount)
    {
        if (snapshot.RecentLog.Length == 0)
        {
            if (log.Count == 0)
            {
                log.Add(string.IsNullOrWhiteSpace(snapshot.SceneDescription)
                    ? "Session started. No active scene."
                    : $"Entered {snapshot.SceneName}: {snapshot.SceneDescription}");
            }

            return;
        }

        if (snapshot.RecentLog.Length < syncedSharedCount)
        {
            syncedSharedCount = 0;
        }

        for (var i = syncedSharedCount; i < snapshot.RecentLog.Length; i++)
        {
            var line = snapshot.RecentLog[i];
            if (log.Count == 0 || !string.Equals(log[^1], line, StringComparison.Ordinal))
            {
                log.Add(line);
            }
        }

        syncedSharedCount = snapshot.RecentLog.Length;
        TrimGameLog(log);
    }

    private async Task<GamePollResult> ReadGameKeyOrPollAsync(Guid gameId, GameSnapshotResponse currentSnapshot, List<string> log)
    {
        if (Console.IsInputRedirected || this.playerId is null)
        {
            return new GamePollResult(Console.ReadKey(intercept: true), null, false);
        }

        _ = currentSnapshot;
        while (true)
        {
            GameSnapshotResponse? latestSnapshot = null;
            var refreshRequested = false;
            while (this.client.TryDequeuePush(out var pushed))
            {
                if (pushed is GameSnapshotResponse snapshot && snapshot.GameId == gameId)
                {
                    latestSnapshot = snapshot;
                }
                else if (pushed is GameChatMessageEvent chat && chat.GameId == gameId)
                {
                    if (this.ApplyChatMessage(chat, countUnread: true) &&
                        TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Chat))
                    {
                        refreshRequested = true;
                    }
                }
                else if (this.TryApplySavePush(pushed, log) is { } saveUpdate &&
                         TuiRedrawPolicy.RequiresFullRedraw(saveUpdate))
                {
                    refreshRequested = true;
                }
            }

            if (latestSnapshot is not null)
            {
                return new GamePollResult(null, latestSnapshot, refreshRequested);
            }

            if (refreshRequested)
            {
                return new GamePollResult(null, null, true);
            }

            if (Console.KeyAvailable)
            {
                return new GamePollResult(Console.ReadKey(intercept: true), null, false);
            }

            var width = GetConsoleWidth();
            var height = GetConsoleWindowHeight();
            if (width != this.lastConsoleWidth || height != this.lastConsoleHeight)
            {
                this.lastConsoleWidth = width;
                this.lastConsoleHeight = height;
                if (TuiRedrawPolicy.RequiresFullRedraw(TuiPollUpdateKind.Resize))
                {
                    return new GamePollResult(null, null, true);
                }
            }

            // Ping updates only the header latency badge; defer repainting until real input/push
            // so idle sessions do not clear and fully redraw the dashboard every few seconds (#108).
            await this.PingIfDueAsync(gameId);

            await Task.Delay(50);
        }
    }

    private TuiPollUpdateKind? TryApplySavePush(object pushed, List<string> log)
    {
        switch (pushed)
        {
            case AutoSaveStartedEvent started:
                this.saveStatus.Apply(started);
                return TuiPollUpdateKind.SaveStatus;
            case AutoSaveCompletedEvent completed:
                this.saveStatus.Apply(completed);
                return TuiPollUpdateKind.SaveStatus;
            case SaveFailedEvent failed:
                this.saveStatus.Apply(failed);
                log.Add($"Autosave failed ({failed.Code}): {failed.Message}");
                return TuiPollUpdateKind.SaveFailure;
            default:
                return null;
        }
    }

    private readonly record struct GamePollResult(
        ConsoleKeyInfo? Key,
        GameSnapshotResponse? UpdatedSnapshot,
        bool RefreshRequested);

    private static void TrimGameLog(List<string> log)
    {
        while (log.Count > 300)
        {
            log.RemoveAt(0);
        }
    }

    private string KeyLabel(string actionId)
        => Markup.Escape(this.keyBindings.FormatKey(actionId));

    private string ThemeMarkup(string markup)
        => TuiTheme.ApplyHighContrast(markup, this.settings.HighContrast);

    private Style ThemeBorder(Color defaultColor)
        => TuiTheme.BorderStyle(this.settings.HighContrast, defaultColor);

    private static string FormatHotbarSlotLine(IReadOnlyList<HotbarSlotView> views)
        => string.Join(
            "  ",
            views.Select(view => view.State == HotbarSlotState.Available
                ? Markup.Escape(view.Label)
                : $"[grey]{Markup.Escape(view.Label)}[/]"));

    private void RenderGameDashboard(
        GameSnapshotResponse snapshot,
        IReadOnlyList<string> log,
        int logScroll,
        Guid? selectedTargetId,
        GameCharacterDetailResponse? characterDetail)
    {
        var isOverland = snapshot.ViewMode == GameViewMode.Overland;
        var sceneTitle = isOverland
            ? (string.IsNullOrWhiteSpace(this.overlandMap?.WorldName)
                ? (string.IsNullOrWhiteSpace(snapshot.SceneName) ? "Overland Map" : snapshot.SceneName)
                : this.overlandMap!.WorldName)
            : (string.IsNullOrWhiteSpace(snapshot.SceneName) ? "No Scene" : snapshot.SceneName);
        var clock = TimeSpan.FromSeconds(snapshot.ElapsedSeconds).ToString(@"hh\:mm\:ss");
        var combat = snapshot.Combat;
        var currentCombatant = combat?.Combatants.FirstOrDefault(c => c.IsCurrentTurn);
        var consoleWidth = GetConsoleWidth();
        var consoleHeight = GetConsoleWindowHeight();
        var layoutSpec = TuiDisplayPolicy.ComputeDashboard(consoleWidth, consoleHeight, this.settings.CompactLayout);
        var controlledPartyMember = snapshot.ActiveParty.FirstOrDefault(member =>
            this.playerId is { } ownerId && member.OwnerId == ownerId)
            ?? snapshot.ActiveParty.FirstOrDefault();
        var lastKnownMarkers = isOverland
            ? Array.Empty<LastKnownMarker>()
            : this.localVisibilityMemory.Update(snapshot);
        var hotbarCharacterId = characterDetail?.CharacterId ?? controlledPartyMember?.CharacterId;
        var hotbarSlots = hotbarCharacterId is { } hotbarCharacter
            ? HotbarRules.GetSlots(this.settings, hotbarCharacter)
            : HotbarRules.EmptySlots();
        var hotbarDetail = characterDetail is not null &&
                           (hotbarCharacterId is null || characterDetail.CharacterId == hotbarCharacterId)
            ? characterDetail
            : null;
        var hotbarInCombat = snapshot.InCombat && snapshot.Combat is not null;
        var hotbarViews = HotbarRules.BuildSlotViews(hotbarSlots, hotbarDetail, hotbarInCombat);
        var hotbarFooterLine = !isOverland && !layoutSpec.ShowSidePanels
            ? HotbarRules.BuildFooterLine(hotbarSlots, hotbarDetail, hotbarInCombat, Math.Max(10, consoleWidth - 4))
            : null;
        var root = new Layout("Root");
        if (layoutSpec.ShowSidePanels)
        {
            root.SplitRows(
                new Layout("Header").Size(4),
                new Layout("Body"),
                new Layout("CommandBar").Size(3));
            root["Body"].SplitColumns(
                new Layout("Party").Size(layoutSpec.PartyWidth),
                new Layout("Center").SplitRows(
                    new Layout("Viewport"),
                    new Layout("Log").Size(layoutSpec.LogVisibleLines + 3)),
                new Layout("Actions").Size(layoutSpec.ActionsWidth));
        }
        else
        {
            root.SplitRows(
                new Layout("Header").Size(5),
                new Layout("Viewport"),
                new Layout("Log").Size(layoutSpec.LogVisibleLines + 3),
                new Layout("CommandBar").Size(hotbarFooterLine is null ? 3 : 4));
        }

        var viewportLayout = layoutSpec.ShowSidePanels ? root["Center"]["Viewport"] : root["Viewport"];
        var logLayout = layoutSpec.ShowSidePanels ? root["Center"]["Log"] : root["Log"];
        var pendingTravel = snapshot.PendingTravel ?? this.overlandMap?.PendingTravel;
        var pendingReaction = combat?.PendingReaction;
        var reactionHeader = pendingReaction is null
            ? string.Empty
            : this.playerId is { } reactionPlayerId &&
              snapshot.ActiveParty.Any(member => member.CharacterId == pendingReaction.ReactorId && member.OwnerId == reactionPlayerId)
                ? $"  •  [bold yellow]REACTION NEEDED ({Markup.Escape(pendingReaction.ReactorName)})[/]"
                : $"  •  [yellow]Waiting for {Markup.Escape(pendingReaction.ReactorName)} to react[/]";
        var selectedTarget = combat?.Combatants.FirstOrDefault(combatant => combatant.Id == selectedTargetId);
        var targetHeader = selectedTarget is null
            ? (combat is not null ? "  •  [yellow]No target[/]" : string.Empty)
            : $"  •  [bold yellow]Target: {Markup.Escape(selectedTarget.Name)} ({selectedTarget.Hp}/{selectedTarget.MaxHp} HP, AC {selectedTarget.ArmorClass})[/]";
        var overlandX = snapshot.OverlandPosition?.X ?? this.overlandMap?.PartyPosition?.X ?? 0;
        var overlandY = snapshot.OverlandPosition?.Y ?? this.overlandMap?.PartyPosition?.Y ?? 0;
        var currentTile = this.overlandMap?.Tiles?.FirstOrDefault(tile => tile.X == overlandX && tile.Y == overlandY);
        var currentDanger = currentTile?.DangerTier ?? 0;
        var currentTileMiles = this.overlandMap?.TileMiles > 0 ? this.overlandMap.TileMiles : 6.0;
        var homeSite = this.overlandMap?.Sites?.FirstOrDefault(site => site.IsStartingSite);
        var homeDistance = homeSite is null
            ? 0.0
            : Math.Round(Math.Sqrt(Math.Pow(homeSite.X - overlandX, 2) + Math.Pow(homeSite.Y - overlandY, 2)) * currentTileMiles, 1);
        var dangerColor = currentDanger switch
        {
            >= 4 => "bold red",
            >= 3 => "bold orange1",
            >= 2 => "bold yellow",
            _ => "green",
        };
        var dangerText = currentDanger > 0
            ? $"  [{dangerColor}]Danger T{currentDanger}[/]"
            : string.Empty;
        var homeText = homeSite is null
            ? string.Empty
            : $"  Home {Markup.Escape(homeSite.Name)} {homeDistance:0.0} mi";
        var headerText = combat is not null
            ? (this.IsMyCombatTurn(snapshot, out _)
                ? $"[bold red]COMBAT[/]  •  Round {combat.Round}  •  [bold green]YOUR TURN ({Markup.Escape(currentCombatant?.Name ?? "-")})[/]"
                : $"[bold red]COMBAT[/]  •  Round {combat.Round}  •  Current: {Markup.Escape(currentCombatant?.Name ?? "-")}") + reactionHeader + targetHeader
            : isOverland
                ? $"[bold green]OVERLAND[/]  ({overlandX},{overlandY})  {this.overlandMap?.Width ?? 0}x{this.overlandMap?.Height ?? 0} tiles  Pace {OverlandPlayController.FormatPace(this.overlandController.Pace)}" + dangerText + homeText + (pendingTravel is not null ? $"  [bold yellow]Pending -> {Markup.Escape(DescribePendingTravel(pendingTravel))}[/]" : string.Empty)
                : $"Exploration  |  {LocalScenePresenter.BuildSliceIndicator(snapshot)}" + (pendingTravel is not null ? $"  |  [bold yellow]Pending -> {Markup.Escape(DescribePendingTravel(pendingTravel))} [[Enter]][/]" : string.Empty);
        if (snapshot.ActiveServices.Length > 0)
        {
            var serviceText = string.Join(", ", snapshot.ActiveServices.Select(service =>
            {
                var remaining = Math.Max(0, service.RemainingSeconds);
                return $"{service.Name} ({remaining / 3600}h{(remaining % 3600) / 60}m left)";
            }));
            headerText += $"  •  [bold green]Services: {Markup.Escape(serviceText)}[/]";
        }

        if (snapshot.IsTutorialCampaign)
        {
            headerText += "  •  [bold cyan]TUTORIAL[/]";
        }

        if (!string.IsNullOrWhiteSpace(snapshot.Rest?.ActiveRestKind))
        {
            var activeRestLabel = snapshot.Rest!.ActiveRestKind switch
            {
                "ShortRest" => "Short Rest",
                "LongRest" => "Long Rest",
                _ => snapshot.Rest.ActiveRestKind,
            };
            var interruptedNote = snapshot.Rest.ActiveRestInterruptions > 0
                ? $" ({snapshot.Rest.ActiveRestInterruptions} interruption(s))"
                : string.Empty;
            headerText += $"  |  [bold yellow]ACTIVE REST: {Markup.Escape(activeRestLabel)}{interruptedNote}[/]";
        }

        if (!string.IsNullOrWhiteSpace(this.transitionNotice))
        {
            headerText += $"  •  [bold cyan]{Markup.Escape(this.transitionNotice)}[/]";
        }

        var saveStatusMarkup = this.saveStatus.BuildMarkup();
        if (!string.IsNullOrEmpty(saveStatusMarkup))
        {
            headerText += $"  •  {saveStatusMarkup}";
        }

        var trackedHudMarkup = QuestGuidanceExperience.BuildHudMarkup(
            snapshot,
            this.overlandController.Pace,
            narrow: !layoutSpec.ShowSidePanels);
        var netBadgeMarkup = CommunicationExperience.FormatNetMarkup(this.lastLatencyMs, reconnecting: false, lost: this.latencyLost);
        root["Header"].Update(new Panel(this.ThemeMarkup($"[bold yellow]{Markup.Escape(sceneTitle)}[/]    Clock {clock}    {netBadgeMarkup}    {headerText}\n{trackedHudMarkup}"))
        {
            Border = BoxBorder.Rounded,
            BorderStyle = this.ThemeBorder(Color.Grey),
            Expand = true,
        });

        var partyLines = new List<string>();
        var partyStripParts = new List<string>();
        for (var i = 0; i < snapshot.ActiveParty.Length; i++)
        {
            var member = snapshot.ActiveParty[i];
            var color = PartyColors[i % PartyColors.Length];
            var hpColor = TuiTheme.HealthColor(member.CurrentHp, member.MaxHp, this.settings.DisplayOptions);
            var hpSuffix = TuiTheme.HealthStateSuffix(member.CurrentHp, member.MaxHp, member.IsDead, this.settings.ColorBlindSafe);
            var lifeStatus = RestRecoveryExperience.FormatPartyMemberLifeStatus(member, snapshot.InCombat);
            var statusTag = string.IsNullOrWhiteSpace(lifeStatus)
                ? string.Empty
                : member.IsDead
                    ? $" [bold red]({Markup.Escape(lifeStatus)})[/]"
                    : member.IsStable
                        ? $" [bold yellow]({Markup.Escape(lifeStatus)})[/]"
                        : $" [yellow]({Markup.Escape(lifeStatus)})[/]";
            var levelUpTag = member.PendingLevelUps > 0 ? $" [bold green]LEVEL UP! [[{this.KeyLabel(KeyActions.LevelUp)}]][/]" : string.Empty;
            partyLines.Add($"[{color}]@ {Markup.Escape(member.Name)}[/] - {Markup.Escape(member.ClassId)} {member.Level}{statusTag}");
            var tempHpTag = member.TemporaryHp > 0 ? $" (+{member.TemporaryHp} temp)" : string.Empty;
            partyLines.Add($"HP [{hpColor}]{member.CurrentHp}[/]/{member.MaxHp}{tempHpTag}{Markup.Escape(hpSuffix)}   AC {member.ArmorClass}");
            partyStripParts.Add($"{member.Name} {member.CurrentHp}/{member.MaxHp}{hpSuffix}" + (string.IsNullOrWhiteSpace(lifeStatus) ? string.Empty : $" [{lifeStatus}]"));
            var partyStatus = FormatPartyStatusSummary(member, snapshot.InCombat);
            if (!string.IsNullOrWhiteSpace(partyStatus))
            {
                partyLines.Add($"[yellow]Status: {Markup.Escape(partyStatus)}[/]");
            }

            partyLines.Add($"[grey]XP {member.ExperiencePoints}/{member.NextLevelXp}[/]{levelUpTag}");
            partyLines.Add(isOverland
                ? $"[grey]Overland ({snapshot.OverlandPosition?.X ?? this.overlandMap?.PartyPosition?.X ?? 0}, {snapshot.OverlandPosition?.Y ?? this.overlandMap?.PartyPosition?.Y ?? 0})[/]"
                : $"[grey]Position ({member.X}, {member.Y}, Z:{member.Z})[/]");
            if (!this.settings.CompactLayout)
            {
                partyLines.Add(string.Empty);
            }
        }

        var sessionRosterLines = CommunicationExperience.BuildSessionRosterLines(snapshot);
        if (layoutSpec.ShowSidePanels && sessionRosterLines.Count > 0)
        {
            partyLines.Add(string.Empty);
            partyLines.Add("[bold]SESSION[/]");
            foreach (var line in sessionRosterLines)
            {
                partyLines.Add($"[grey]{Markup.Escape(line)}[/]");
            }
        }

        if (layoutSpec.ShowSidePanels)
        {
            root["Party"].Update(new Panel(this.ThemeMarkup(string.Join('\n', partyLines)))
            {
                Header = new PanelHeader("PARTY"),
                Border = BoxBorder.Rounded,
                BorderStyle = this.ThemeBorder(Color.Grey),
                Expand = true,
            });
        }
        else
        {
            var stripText = partyStripParts.Count == 0 ? "No active party members." : string.Join("  |  ", partyStripParts);
            var headerLine = this.ThemeMarkup($"[bold yellow]{Markup.Escape(sceneTitle)}[/]    Clock {clock}    {netBadgeMarkup}    {headerText}");
            root["Header"].Update(new Panel(headerLine + "\n" + this.ThemeMarkup(Markup.Escape(stripText)) + "\n" + trackedHudMarkup)
            {
                Border = BoxBorder.Rounded,
                BorderStyle = this.ThemeBorder(Color.Grey),
                Expand = true,
            });
        }

        LocalSceneSliceView? sliceView = null;
        OverlandViewport? overlandViewport = null;
        var mapLines = new List<string>();
        var mapSideWidth = layoutSpec.ShowSidePanels ? layoutSpec.PartyWidth + layoutSpec.ActionsWidth + 4 : 4;
        var mapReservedRows = layoutSpec.ShowSidePanels ? 3 : 4;
        if (isOverland)
        {
            var overlandCols = Math.Max(20, consoleWidth - mapSideWidth);
            var overlandRows = Math.Max(4, consoleHeight - mapReservedRows - 3 - GameLogVisibleLines - 6);
            if (this.overlandMap is null)
            {
                mapLines.Add("[grey]Overland map unavailable.[/]");
            }
            else
            {
                overlandViewport = OverlandMapView.BuildViewport(
                    this.overlandMap,
                    Math.Max(5, overlandCols / 2),
                    overlandRows,
                    this.overlandController.ViewMode);
                // Pixel-tile modes use readable two-column ASCII spacing; Classic ASCII stays compact (#123).
                mapLines.AddRange(OverlandMapView.RenderMarkupLines(
                    this.overlandMap,
                    overlandCols,
                    overlandRows,
                    this.overlandController.ViewMode,
                    doubleWidth: this.mapRenderMode != MapRenderMode.ClassicAscii));
            }
        }
        else if (snapshot.TerrainRows.Length == 0)
        {
            mapLines.Add("[grey]No active scene.[/]");
        }
        else
        {
            sliceView = LocalScenePresenter.BuildSliceView(snapshot, lastKnownMarkers, selectedTargetId);
            var grid = sliceView.Grid;
            if (this.mapRenderMode != MapRenderMode.ClassicAscii &&
                this.tileRenderers.TryGetValue(this.mapRenderMode, out var pixelRenderer))
            {
                var viewportCols = Math.Max(20, consoleWidth - mapSideWidth);
                var viewportRows = Math.Max(4, consoleHeight - mapReservedRows - 3 - GameLogVisibleLines - 6);
                var focusMember = LocalScenePresenter.GetFocusMember(snapshot, this.playerId);
                var centerX = focusMember?.X ?? (grid.Length > 0 ? grid[0].Length / 2 : 0);
                var centerY = focusMember?.Y ?? (grid.Length / 2);
                mapLines.AddRange(pixelRenderer.RenderGrid(grid, centerX, centerY, viewportCols, viewportRows, sliceView.EnemyTargetAt));
            }
            else
            {
                var viewportCols = Math.Max(10, (consoleWidth - mapSideWidth) / 2);
                var viewportRows = Math.Max(4, consoleHeight - mapReservedRows - 3 - GameLogVisibleLines - 6);
                var focusMember = LocalScenePresenter.GetFocusMember(snapshot, this.playerId);
                var centerX = focusMember?.X ?? (grid.Length > 0 ? grid[0].Length / 2 : 0);
                var centerY = focusMember?.Y ?? (grid.Length / 2);
                var mapWidth = grid.Length > 0 ? grid[0].Length : 0;
                var viewport = LocalMapViewport.Compute(mapWidth, grid.Length, centerX, centerY, viewportCols, viewportRows);
                for (var y = viewport.StartY; y < Math.Min(grid.Length, viewport.StartY + viewport.Height); y++)
                {
                    var line = new System.Text.StringBuilder();
                    for (var x = viewport.StartX; x < Math.Min(grid[y].Length, viewport.StartX + viewport.Width); x++)
                    {
                        var cell = grid[y][x];
                        var isEnemyTarget = sliceView.EnemyTargetAt.Contains((x, y));
                        var background = isEnemyTarget
                            ? "#7a1f1f"
                            : cell == '#' ? "#4b5a68" : "#1b232b";
                        var foreground = cell == '@' && sliceView.PartyColorIndexAt.TryGetValue((x, y), out var partyColorIndex)
                            ? PartyColors[partyColorIndex % PartyColors.Length]
                            : isEnemyTarget
                                ? "bold white"
                                : sliceView.EnemyColorAt.TryGetValue((x, y), out var enemyColor)
                                    ? enemyColor
                                    : cell switch
                                    {
                                        '@' => "bold yellow",
                                        'N' => "bold cyan",
                                        'M' => "bold green",
                                        '>' => "bold yellow",
                                        'D' => "bold red",
                                        '!' => "bold red",
                                        '*' => "bold orange1",
                                        '+' => "yellow",
                                        '$' => "bold gold1",
                                        '?' => "grey",
                                        '\'' => "green",
                                        'x' => "green",
                                        'T' or '^' or ',' => "darkolivegreen3",
                                        '~' => "blue",
                                        ':' => "darkgoldenrod",
                                        '<' or 'H' => "bold cyan",
                                        'L' => "bold orange1",
                                        '-' or '=' => "grey",
                                        'v' => "bold magenta",
                                        _ when cell is >= 'a' and <= 'z' => "bold red",
                                        _ => "grey",
                                    };
                        line.Append(TuiMapMarkup.FormatLocalSceneCell(cell, foreground, background));
                    }

                    mapLines.Add(line.ToString());
                }
            }
        }
        var rendererKey = Markup.Escape(this.keyBindings.FormatKey(KeyActions.CycleMapRenderer));
        var renderModeTag = $"Renderer: {Markup.Escape(this.FormatMapRenderMode())} [[{rendererKey}]]";
        viewportLayout.Update(new Panel(new Align(new Markup(this.ThemeMarkup(string.Join('\n', mapLines))), HorizontalAlignment.Center, VerticalAlignment.Middle))
        {
            Header = new PanelHeader(isOverland
                ? $"OVERLAND MAP ({OverlandPlayController.FormatViewMode(this.overlandController.ViewMode)}{(overlandViewport is not null && overlandViewport.IsOverview ? $" x{overlandViewport.OverviewScale}" : string.Empty)})  -  {OverlandMapView.BuildLegend()}"
                : combat is null
                    ? $"MAP ({renderModeTag})  -  Slice Z={snapshot.ActiveZ}  -  {LocalScenePresenter.BuildSceneLegend()}"
                    : $"MAP ({renderModeTag})  -  Slice Z={snapshot.ActiveZ}  -  @ party  $ loot  a-z enemies  L light  ? last known  |  {LocalScenePresenter.BuildConnectorLegend()}"),
            Border = BoxBorder.Rounded,
            BorderStyle = this.ThemeBorder(Color.Grey),
            Expand = true,
        });

        var logInnerWidth = Math.Max(20, consoleWidth - mapSideWidth);
        var displayLines = new List<(string Plain, string? Color)>();
        foreach (var entry in log)
        {
            var wrapped = WrapText(entry, logInnerWidth);
            if (wrapped.Count == 0)
            {
                displayLines.Add((string.Empty, null));
            }
            else
            {
                displayLines.AddRange(wrapped.Select(line => (line, (string?)null)));
            }
        }

        foreach (var chat in this.chatLog)
        {
            var plain = CommunicationExperience.FormatChatLine(chat, this.playerId ?? Guid.Empty);
            var color = CommunicationExperience.GetChatColor(chat);
            var wrapped = WrapText(plain, logInnerWidth);
            if (wrapped.Count == 0)
            {
                continue;
            }

            displayLines.AddRange(wrapped.Select(line => (line, (string?)color)));
        }

        var visibleLines = new List<string>();
        if (displayLines.Count == 0)
        {
            visibleLines.Add("[grey]No events yet.[/]");
        }
        else
        {
            var maxScroll = Math.Max(0, displayLines.Count - GameLogVisibleLines);
            var offset = Math.Clamp(logScroll, 0, maxScroll);
            var start = Math.Max(0, displayLines.Count - GameLogVisibleLines - offset);
            var slice = displayLines.Skip(start).Take(GameLogVisibleLines).ToList();
            for (var i = slice.Count; i < GameLogVisibleLines; i++)
            {
                visibleLines.Add(string.Empty);
            }

            visibleLines.AddRange(slice.Select(item => item.Color is null
                ? Markup.Escape(item.Plain)
                : $"[{item.Color}]{Markup.Escape(item.Plain)}[/]"));
        }

        var maxScrollValue = Math.Max(0, displayLines.Count - GameLogVisibleLines);
        var clampedScroll = Math.Clamp(logScroll, 0, maxScrollValue);
        var firstShown = displayLines.Count == 0 ? 0 : Math.Max(1, displayLines.Count - GameLogVisibleLines - clampedScroll + 1);
        var lastShown = displayLines.Count == 0 ? 0 : Math.Min(displayLines.Count, firstShown + GameLogVisibleLines - 1);
        var scrollLabel = clampedScroll > 0 ? $"scrolled up {clampedScroll} line(s)" : "showing newest";
        visibleLines.Add($"[grey]Log {firstShown}-{lastShown} of {displayLines.Count}   {scrollLabel}   PgUp/PgDn scroll   End newest[/]");
        logLayout.Update(new Panel(this.ThemeMarkup(string.Join('\n', visibleLines)))
        {
            Header = new PanelHeader(CommunicationExperience.BuildLogHeader(this.unreadChatCount)),
            Border = BoxBorder.Rounded,
            BorderStyle = this.ThemeBorder(Color.Grey),
            Expand = true,
        });

        var actionLines = new List<string>();
        if (!layoutSpec.ShowSidePanels && sessionRosterLines.Count > 0)
        {
            actionLines.Add("[bold]SESSION[/]");
            actionLines.AddRange(sessionRosterLines.Select(line => $"[grey]{Markup.Escape(line)}[/]"));
            actionLines.Add(string.Empty);
        }

        if (snapshot.IsTutorialCampaign && snapshot.TrackedQuest is { } tutorialQuest)
        {
            actionLines.Add("[bold cyan]TUTORIAL STEP[/]");
            actionLines.Add($"[cyan]{Markup.Escape(tutorialQuest.StageName)}[/]");
            if (!string.IsNullOrWhiteSpace(tutorialQuest.ObjectiveText))
            {
                actionLines.Add($"[grey]{Markup.Escape(tutorialQuest.ObjectiveText)}[/]");
            }

            actionLines.Add(string.Empty);
        }

        if (!isOverland && layoutSpec.ShowSidePanels)
        {
            actionLines.Add("[bold]HOTBAR[/]");
            foreach (var hotbarLine in HotbarRules.WrapSlotViews(hotbarViews, Math.Max(10, layoutSpec.ActionsWidth - 4)))
            {
                actionLines.Add(FormatHotbarSlotLine(hotbarLine));
            }

            actionLines.Add(string.Empty);
        }

        string commandText;
        if (isOverland)
        {
            actionLines.Add("[bold green]OVERLAND[/]");
            actionLines.Add(string.Empty);
            if (this.overlandMap is { } map)
            {
                var pos = map.PartyPosition;
                var tile = map.Tiles?.FirstOrDefault(t => t.X == pos?.X && t.Y == pos?.Y);
                if (tile is not null)
                {
                    var road = string.Equals(tile.RoadKind, "None", StringComparison.OrdinalIgnoreCase) ? string.Empty : $"  Road: {tile.RoadKind}";
                    var water = tile.HasBridge ? "  Bridge" : tile.IsWater ? "  Water" : tile.HasRiver ? "  River" : string.Empty;
                    var biomeName = string.IsNullOrWhiteSpace(tile.BiomeName) ? tile.BiomeId : tile.BiomeName;
                    actionLines.Add($"[grey]Tile ({tile.X},{tile.Y}) {Markup.Escape(biomeName)} - Danger {tile.DangerTier}{water}{road}  Elev {tile.Elevation:0.00}[/]");
                }
                else
                {
                    actionLines.Add($"[grey]Tile ({pos?.X ?? 0},{pos?.Y ?? 0}) - unexplored[/]");
                }
            }

            actionLines.Add(string.Empty);
            actionLines.Add($"Map View: {OverlandPlayController.FormatViewMode(this.overlandController.ViewMode)} ({this.KeyLabel(KeyActions.CycleOverlandView)})  |  Inspector: {this.KeyLabel(KeyActions.ToggleInspector)}");
            actionLines.Add($"Move/Explore: arrows/WASD or NumPad 8/2/4/6 + diagonals 7/9/1/3 (NumLock on)  |  Pace: {OverlandPlayController.FormatPace(this.overlandController.Pace)} ({this.KeyLabel(KeyActions.CyclePace)})  |  Rest: {this.KeyLabel(KeyActions.Rest)}");
            actionLines.Add($"Travel to discovered site: {this.KeyLabel(KeyActions.OverlandTravel)}");
            actionLines.Add($"Enter site here: {this.KeyLabel(KeyActions.EnterSite)}  |  Drop into wilderness here: {this.KeyLabel(KeyActions.DropIn)}");
            var currentSite = OverlandPlayController.FindCurrentSite(this.overlandMap);
            if (currentSite is not null)
            {
                actionLines.Add($"  Current site: {Markup.Escape(currentSite.Name)} ({Markup.Escape(currentSite.SiteKind)})");
            }

            if (snapshot.TrackedQuest?.Location is { } trackedLocation &&
                string.Equals(trackedLocation.Kind, "Region", StringComparison.OrdinalIgnoreCase))
            {
                actionLines.Add($"[bold yellow]Quest hunt area: {Markup.Escape(trackedLocation.Name)}[/]");
                actionLines.Add("[grey]Travel wild tiles or explore hostile sites; target monsters appear in travel/site encounters. Camps (C) are safe settlements, not hunt targets.[/]");
            }

            actionLines.Add($"[grey]Diagonal move/explore: NumPad 7/9/1/3 (NumLock on)[/]");

            if (pendingTravel is not null)
            {
                actionLines.Add(string.Empty);
                actionLines.Add($"[bold yellow]INTERRUPTED TRAVEL[/] -> {Markup.Escape(DescribePendingTravel(pendingTravel))}");
                actionLines.Add($"Continue travel: Enter or {this.KeyLabel(KeyActions.ContinueTravel)}");
                actionLines.Add($"Abandon pending travel: {this.KeyLabel(KeyActions.OverlandTravel)} -> Abandon Pending Travel");
            }

            if (this.overlandMap is not null)
            {
                var entries = OverlandMapView.GetSiteEntries(this.overlandMap);
                if (entries.Count > 0)
                {
                    actionLines.Add(string.Empty);
                    actionLines.Add($"[bold yellow]DISCOVERED SITES ({this.KeyLabel(KeyActions.OverlandTravel)})[/]");
                    foreach (var entry in entries)
                    {
                        var marker = entry.IsCurrent ? "*" : " ";
                        var badges = QuestGuidanceExperience.FormatSiteBadges(entry);
                        var badgeText = string.IsNullOrWhiteSpace(badges) ? string.Empty : $"  {Markup.Escape(badges)}";
                        actionLines.Add($" {marker} {OverlandMapView.FormatSiteKindGlyph(entry.SiteKind)} {Markup.Escape(entry.Name)} ({Markup.Escape(entry.SiteKind)}) {entry.DistanceMiles:0.0} mi  T{entry.DangerTier}{badgeText}");
                    }
                }
            }

            actionLines.Add(string.Empty);
            actionLines.Add($"Quests: {this.KeyLabel(KeyActions.Journal)}  |  Factions: {this.KeyLabel(KeyActions.Factions)}  |  Sheet: {this.KeyLabel(KeyActions.CharacterSheet)}  |  Inv: {this.KeyLabel(KeyActions.Inventory)}  |  Chat: {this.KeyLabel(KeyActions.OpenChat)}");
            actionLines.Add($"Save: {this.KeyLabel(KeyActions.Save)}  |  Export: {this.KeyLabel(KeyActions.Export)}  |  Pause: {this.KeyLabel(KeyActions.Pause)}/Esc");
            commandText = $"[bold]Overland[/]: [[WASD/Arrows]] Explore [[{this.KeyLabel(KeyActions.OverlandTravel)}]] Travel [[{this.KeyLabel(KeyActions.EnterSite)}]] Enter Site [[{this.KeyLabel(KeyActions.DropIn)}]] Drop In [[{this.KeyLabel(KeyActions.CyclePace)}]] Pace [[{this.KeyLabel(KeyActions.Rest)}]] Rest [[{this.KeyLabel(KeyActions.CycleOverlandView)}]] View [[Enter]] Continue [[{this.KeyLabel(KeyActions.Journal)}]] Quests [[{this.KeyLabel(KeyActions.Save)}]] Save [[{this.KeyLabel(KeyActions.Export)}]] Export [[{this.KeyLabel(KeyActions.ToggleInspector)}]] Inspect [[{this.KeyLabel(KeyActions.Pause)}]] Pause";
        }
        else if (combat is not null)
        {
            actionLines.Add($"[bold red]COMBAT — ROUND {combat.Round}[/]");
            actionLines.Add(string.Empty);
            actionLines.Add("[bold]INITIATIVE[/]");
            foreach (var combatant in combat.Combatants)
            {
                var turnMarker = combatant.IsCurrentTurn ? ">" : " ";
                var targetMarker = combatant.Id == selectedTargetId ? "*" : " ";
                var marker = combatant.Id == selectedTargetId ? $"*" : " ";
                var hpSuffix = Markup.Escape(TuiTheme.HealthStateSuffix(combatant.Hp, combatant.MaxHp, combatant.IsDead, this.settings.ColorBlindSafe));
                var vitals = combatant.IsDead ? $"[grey]dead[/]{hpSuffix}" : $"{combatant.Hp}/{combatant.MaxHp} HP{hpSuffix}";
                var tags = FormatCombatantStatusSummary(combatant);
                var tagText = string.IsNullOrWhiteSpace(tags) ? string.Empty : $" [yellow]({Markup.Escape(tags)})[/]";
                var targetTag = combatant.Id == selectedTargetId ? " [bold yellow](TARGET)[/]" : string.Empty;
                actionLines.Add($"{turnMarker}{targetMarker} {combatant.Initiative,2} {Markup.Escape(combatant.Name)} ({Markup.Escape(combatant.Team)}) {vitals}{tagText}{targetTag}");
            }

            actionLines.Add(string.Empty);
            if (currentCombatant is not null)
            {
                actionLines.Add($"[bold]ACTIVE[/] {Markup.Escape(currentCombatant.Name)}  Action {currentCombatant.Actions}  |  Bonus {currentCombatant.BonusActions}  |  Reaction {currentCombatant.Reactions}  |  Move {currentCombatant.MovementFeet} ft");
                var activeTags = FormatCombatantStatusSummary(currentCombatant);
                if (!string.IsNullOrWhiteSpace(activeTags))
                {
                    actionLines.Add($"[yellow]Status: {Markup.Escape(activeTags)}[/]");
                }

                if (currentCombatant.ActiveEffects.Any(effect => string.Equals(effect.ConditionId, "prone", StringComparison.OrdinalIgnoreCase) || string.Equals(effect.Name, "Prone", StringComparison.OrdinalIgnoreCase)))
                {
                    actionLines.Add("[bold yellow]Prone: Combat Actions (X) -> Stand Up (costs half Speed movement); moving while Prone crawls at double cost.[/]");
                }
            }

            var controlledParty = snapshot.ActiveParty.FirstOrDefault(member => this.playerId is { } playerId && member.OwnerId == playerId)
                ?? snapshot.ActiveParty.FirstOrDefault();
            var controlledCombatant = controlledParty is null
                ? null
                : combat.Combatants.FirstOrDefault(combatant => combatant.Id == controlledParty.CharacterId);
            var target = combat.Combatants.FirstOrDefault(combatant => combatant.Id == selectedTargetId);
            if (target is not null)
            {
                var targetHpSuffix = Markup.Escape(TuiTheme.HealthStateSuffix(target.Hp, target.MaxHp, target.IsDead, this.settings.ColorBlindSafe));
                var rangeActor = controlledCombatant ?? currentCombatant;
                var distanceTag = rangeActor is null
                    ? string.Empty
                    : $"  |  Distance {CombatTacticalPreview.DistanceFeet(rangeActor, target)} ft";
                var attackRangeTag = rangeActor is null
                    ? string.Empty
                    : $"  |  Your attack range {rangeActor.AttackRangeFeet} ft: {CombatTacticalPreview.DescribeAttackRange(CombatTacticalPreview.DistanceFeet(rangeActor, target), rangeActor.AttackRangeFeet)}";
                actionLines.Add($"[bold]TARGET ({this.KeyLabel(KeyActions.CycleTarget)})[/] {Markup.Escape(target.Name)}  HP {target.Hp}/{target.MaxHp}{targetHpSuffix}  AC {target.ArmorClass}{distanceTag}{attackRangeTag}");
                var targetTags = FormatCombatantStatusSummary(target);
                if (!string.IsNullOrWhiteSpace(targetTags))
                {
                    actionLines.Add($"[yellow]Status: {Markup.Escape(targetTags)}[/]");
                }
            }

            actionLines.Add(string.Empty);
            if (combat.PendingReaction is { } pendingReactionLine)
            {
                actionLines.Add($"[bold yellow]REACTION WINDOW[/] {Markup.Escape(pendingReactionLine.Summary)} — waiting for {Markup.Escape(pendingReactionLine.ReactorName)}");
            }

            if (this.IsMyCombatTurn(snapshot, out var turnOwner))
            {
                var bonusText = combat.AvailableBonusActions.Length == 0
                    ? "none available (class/level features)"
                    : string.Join(", ", combat.AvailableBonusActions.Select(id => id switch
                    {
                        "second-wind" => "Second Wind",
                        "cunning-dash" => "Cunning Action: Dash",
                        "cunning-disengage" => "Cunning Action: Disengage",
                        _ => id,
                    }));
                actionLines.Add($"[bold]BONUS ACTION ({this.KeyLabel(KeyActions.BonusAction)})[/] {Markup.Escape(bonusText)}");
            }
            else
            {
                actionLines.Add($"[grey]Waiting for {Markup.Escape(turnOwner)}'s turn...[/]");
            }
            actionLines.Add(string.Empty);
            actionLines.Add($"Move: arrows/WASD or NumPad 8/2/4/6 + diagonals 7/9/1/3 (NumLock on, {this.KeyLabel(KeyActions.MoveUpLeft)} etc.)");
            actionLines.Add($"Attack target: {this.KeyLabel(KeyActions.Attack)} or Enter");
            actionLines.Add($"Combat actions: {this.KeyLabel(KeyActions.CombatAction)} (Dash/Dodge/Disengage/Hide/Help/Shove/Grapple/Ready/Search/Study/Utilize)");
            actionLines.Add($"Bonus action: {this.KeyLabel(KeyActions.BonusAction)}  |  Cast: {this.KeyLabel(KeyActions.CastSpell)}  |  Spellbook: {this.KeyLabel(KeyActions.Spellbook)}  |  Item: {this.KeyLabel(KeyActions.UseItem)}  |  Class Feature: {this.KeyLabel(KeyActions.ClassFeature)}");
            actionLines.Add($"Cycle target: {this.KeyLabel(KeyActions.CycleTarget)}  |  Tactical Preview: {this.KeyLabel(KeyActions.CombatPreview)}");
            actionLines.Add($"End turn: {this.KeyLabel(KeyActions.EndTurn)}");
            actionLines.Add("Scroll log: PgUp/PgDn/Home/End");
            actionLines.Add($"Pause: {this.KeyLabel(KeyActions.Pause)} / Esc  |  Help: {this.KeyLabel(KeyActions.Help)} / F1  |  Inspector: {this.KeyLabel(KeyActions.ToggleInspector)}  |  Chat: {this.KeyLabel(KeyActions.OpenChat)}");
            commandText = $"[bold]Combat[/]: [[Arrows/WASD]] Move  [[{this.KeyLabel(KeyActions.Attack)}/Enter]] Attack  [[{this.KeyLabel(KeyActions.CastSpell)}]] Cast  [[{this.KeyLabel(KeyActions.UseItem)}]] Item  [[{this.KeyLabel(KeyActions.CombatAction)}]] Actions  [[{this.KeyLabel(KeyActions.BonusAction)}]] Bonus  [[{this.KeyLabel(KeyActions.CycleTarget)}]] Target  [[{this.KeyLabel(KeyActions.EndTurn)}]] End Turn  [[{this.KeyLabel(KeyActions.CombatPreview)}]] Preview  [[{this.KeyLabel(KeyActions.Pause)}]] Pause";
        }
        else
        {
            var localSlice = sliceView ?? LocalScenePresenter.BuildSliceView(snapshot, lastKnownMarkers, selectedTargetId);
            actionLines.Add("[bold yellow]EXPLORATION[/]");
            actionLines.Add(string.Empty);
            actionLines.Add($"Move: arrows/WASD or NumPad 8/2/4/6 + diagonals 7/9/1/3 (NumLock on, {this.KeyLabel(KeyActions.MoveUpLeft)} etc.)");
            actionLines.Add($"Climb/Descend: {this.KeyLabel(KeyActions.ClimbUp)}/{this.KeyLabel(KeyActions.ClimbDown)} (PgUp/PgDn scroll log)");
            actionLines.Add($"Interact with door: {this.KeyLabel(KeyActions.DoorInteraction)}  |  Trap: {this.KeyLabel(KeyActions.TrapInteraction)}  |  Search: {this.KeyLabel(KeyActions.Search)}  |  Hide: {this.KeyLabel(KeyActions.Hide)}");
            actionLines.Add($"Talk/Merchants: {this.KeyLabel(KeyActions.Talk)}  |  Travel: {this.KeyLabel(KeyActions.TravelExit)}  |  Quests: {this.KeyLabel(KeyActions.Journal)}  |  Factions: {this.KeyLabel(KeyActions.Factions)}  |  Chat: {this.KeyLabel(KeyActions.OpenChat)}");
            actionLines.Add($"Cast: {this.KeyLabel(KeyActions.CastSpell)}  |  Spellbook: {this.KeyLabel(KeyActions.Spellbook)}  |  Item: {this.KeyLabel(KeyActions.UseItem)}  |  Rest: {this.KeyLabel(KeyActions.Rest)}  |  Save: {this.KeyLabel(KeyActions.Save)}");
            actionLines.Add($"Class Feature: {this.KeyLabel(KeyActions.ClassFeature)}  |  Pickpocket: {this.KeyLabel(KeyActions.Pickpocket)}");
            actionLines.Add($"Loot: {this.KeyLabel(KeyActions.Loot)}  |  Level Up: {this.KeyLabel(KeyActions.LevelUp)}  |  Sheet: {this.KeyLabel(KeyActions.CharacterSheet)}  |  Inv: {this.KeyLabel(KeyActions.Inventory)}  |  Export: {this.KeyLabel(KeyActions.Export)}");
            actionLines.Add($"Pause: {this.KeyLabel(KeyActions.Pause)} / Esc  |  Help: {this.KeyLabel(KeyActions.Help)} / F1  |  Inspector: {this.KeyLabel(KeyActions.ToggleInspector)}");
            actionLines.Add(string.Empty);
            actionLines.Add($"[grey]{Markup.Escape(snapshot.SceneDescription)}[/]");
            actionLines.Add(string.Empty);
            actionLines.Add($"[grey]{Markup.Escape(LocalScenePresenter.BuildSliceIndicator(snapshot))}[/]");
            actionLines.Add($"[grey]Legend: {Markup.Escape(LocalScenePresenter.BuildSceneLegend())}[/]");

            var connectorHints = LocalScenePresenter.BuildConnectorHints(
                snapshot,
                this.playerId,
                this.KeyLabel(KeyActions.ClimbUp),
                this.KeyLabel(KeyActions.ClimbDown));
            var connectorDirectory = LocalScenePresenter.BuildConnectorDirectory(snapshot);
            if (connectorHints.Count > 0 || connectorDirectory.Count > 0)
            {
                actionLines.Add("[bold cyan]VERTICAL[/]");
                actionLines.AddRange(connectorHints.Select(line => $"  {Markup.Escape(line)}"));
                actionLines.AddRange(connectorDirectory.Take(4).Select(line => $"  [grey]{Markup.Escape(line)}[/]"));
            }

            if (pendingTravel is not null)
            {
                actionLines.Add(string.Empty);
                actionLines.Add($"[bold yellow]INTERRUPTED TRAVEL[/] -> {Markup.Escape(DescribePendingTravel(pendingTravel))}");
                actionLines.Add($"Continue travel: Enter or {this.KeyLabel(KeyActions.ContinueTravel)}");
                actionLines.Add($"Abandon after returning to overland: {this.KeyLabel(KeyActions.OverlandTravel)} -> Abandon Pending Travel");
            }

            if (localSlice.Npcs.Count > 0)
            {
                actionLines.Add(string.Empty);
                actionLines.Add($"[bold cyan]NPCS ({this.KeyLabel(KeyActions.Talk)})[/]");
                foreach (var npc in localSlice.Npcs)
                {
                    var title = string.IsNullOrWhiteSpace(npc.Title) ? string.Empty : $", {npc.Title}";
                    var pos = npc.X >= 0 && npc.Y >= 0 ? $" ({npc.X},{npc.Y},{npc.Z})" : string.Empty;
                    actionLines.Add($"  {Markup.Escape(npc.Name)}{Markup.Escape(title)}{pos} ({Markup.Escape(npc.Attitude)})");
                }
            }

            if (localSlice.Merchants.Count > 0)
            {
                actionLines.Add(string.Empty);
                actionLines.Add($"[bold green]MERCHANTS (talk with {this.KeyLabel(KeyActions.Talk)})[/]");
                foreach (var m in localSlice.Merchants)
                {
                    var pos = m.X >= 0 && m.Y >= 0 ? $" ({m.X},{m.Y},{m.Z})" : string.Empty;
                    actionLines.Add($"  {Markup.Escape(m.Name)}{pos} ({Markup.Escape(m.MerchantType)})");
                }
            }

            if (localSlice.Exits.Count > 0)
            {
                actionLines.Add(string.Empty);
                actionLines.Add($"[bold yellow]EXITS ({this.KeyLabel(KeyActions.TravelExit)})[/]");
                foreach (var ex in localSlice.Exits)
                {
                    var pos = ex.X >= 0 && ex.Y >= 0 ? $" ({ex.X},{ex.Y},{ex.Z})" : string.Empty;
                    actionLines.Add($"  -> {Markup.Escape(ex.TargetSceneName)}{pos}");
                }
            }
            var doorLines = localSlice.Doors
                .Where(door => !(door.Secret && !door.Discovered))
                .Select(door =>
                {
                    var state = DoorInteractionExperience.FormatDoorState(door);
                    return $"  Door {door.DoorId} ({door.X},{door.Y},{door.Z}) - {state}";
                })
                .ToList();
            if (doorLines.Count > 0)
            {
                actionLines.Add(string.Empty);
                actionLines.Add("[bold]DOORS[/]");
                actionLines.AddRange(doorLines.Select(Markup.Escape));
            }

            var trapLines = localSlice.Traps
                .Select(trap =>
                {
                    var state = trap.Disarmed ? "disarmed" : trap.Triggered ? "triggered" : trap.Detected ? $"detected (DC {trap.DisarmDC})" : "hidden";
                    return $"  {trap.Name} ({trap.TrapId}) - {state}";
                })
                .ToList();
            if (trapLines.Count > 0)
            {
                actionLines.Add(string.Empty);
                actionLines.Add("[bold]TRAPS[/]");
                actionLines.AddRange(trapLines.Select(Markup.Escape));
            }

            if (localSlice.Loot.Count > 0)
            {
                actionLines.Add(string.Empty);
                actionLines.Add($"[bold gold1]LOOT ({this.KeyLabel(KeyActions.Loot)})[/]");
                foreach (var drop in localSlice.Loot.Take(4))
                {
                    actionLines.Add($"  {Markup.Escape(drop.Label)} ({drop.X},{drop.Y},{drop.Z})");
                }
            }

            commandText = $"[bold]Explore[/]: [[WASD]] Move [[{this.KeyLabel(KeyActions.Talk)}]] Talk/Shop [[{this.KeyLabel(KeyActions.TravelExit)}]] Travel [[{this.KeyLabel(KeyActions.Journal)}]] Quests [[{this.KeyLabel(KeyActions.Factions)}]] Factions [[{this.KeyLabel(KeyActions.DoorInteraction)}]] Door [[{this.KeyLabel(KeyActions.Search)}]] Search [[{this.KeyLabel(KeyActions.Hide)}]] Hide [[{this.KeyLabel(KeyActions.Rest)}]] Rest [[{this.KeyLabel(KeyActions.CharacterSheet)}]] Sheet [[{this.KeyLabel(KeyActions.Inventory)}]] Inv [[{this.KeyLabel(KeyActions.Save)}]] Save [[{this.KeyLabel(KeyActions.Export)}]] Export [[{this.KeyLabel(KeyActions.Pause)}]] Pause";
        }

        var actionContent = string.Join('\n', this.settings.CompactLayout
            ? actionLines.Where(line => !string.IsNullOrEmpty(line))
            : actionLines);
        if (layoutSpec.ShowSidePanels)
        {
            root["Actions"].Update(new Panel(this.ThemeMarkup(actionContent))
            {
                Header = new PanelHeader("ACTIONS"),
                Border = BoxBorder.Rounded,
                BorderStyle = this.ThemeBorder(Color.Grey),
                Expand = true,
            });
        }

        var commandContent = hotbarFooterLine is null
            ? this.ThemeMarkup(commandText)
            : this.ThemeMarkup(Markup.Escape(hotbarFooterLine)) + "\n" + this.ThemeMarkup(commandText);
        root["CommandBar"].Update(new Panel(commandContent)
        {
            Border = BoxBorder.Rounded,
            BorderStyle = this.ThemeBorder(Color.Grey),
            Expand = true,
        });
        AnsiConsole.Write(root);
        if (snapshot.PendingSharedTimeAction is { } pending)
        {
            this.RenderPendingSharedTimePanel(pending, this.playerId, observer: false);
        }
    }

    private async Task LeaveLobbyAsync()
    {
        if (this.playerId is null || this.currentLobby is null)
        {
            return;
        }

        var response = await this.client.SendAsync(new LeaveLobbyRequest
        {
            PlayerId = this.playerId.Value,
            LobbyId = this.currentLobby.LobbyId,
        });
        if (response is LobbyStateUpdatedEvent updated)
        {
            this.currentLobby = updated.Lobby;
        }
        else
        {
            this.currentLobby = null;
            this.activeGameId = null;
            if (response is not LobbyClosedEvent)
            {
                this.ShowError(response);
            }
        }
    }

    private async Task VaultMenuAsync()
    {
        while (true)
        {
            if (this.playerId is null)
            {
                return;
            }

            ClearScreen();
            var listResponse = await this.client.SendAsync(new ListVaultCharactersRequest { PlayerId = this.playerId.Value });
            if (listResponse is not VaultListResponse vault)
            {
                this.ShowError(listResponse);
                return;
            }

            this.RenderVault(vault.Characters);
            this.RenderPendingNotice();
            var menuChoices = new List<string>
            {
                "Create Character",
                "Copy Character",
                "Restore from Campaign",
                "Audit / Repair Character",
                "Delete Character",
            };
            if (vault.Characters.Any(character => character.IsOrphaned))
            {
                menuChoices.Add("Delete Orphaned Copies/Branches");
            }

            menuChoices.Add("Back");
            var choice = Choose("Character Vault", menuChoices.ToArray());
            if (choice == "Back")
            {
                return;
            }

            if (choice == "Create Character")
            {
                await this.RunCreationWizardAsync();
                continue;
            }

            if (choice == "Restore from Campaign")
            {
                await this.RestoreVaultCharacterFromCampaignAsync();
                continue;
            }

            if (vault.Characters.Length == 0)
            {
                continue;
            }

            if (choice == "Copy Character")
            {
                var source = this.PromptVaultCharacter(vault.Characters, "Choose vault character to copy");
                if (Confirm(VaultPresentationExperience.BuildCopyConfirmText(source)))
                {
                    var copyResponse = await this.client.SendAsync(new CopyVaultCharacterRequest
                    {
                        PlayerId = this.playerId.Value,
                        VaultCharacterId = source.VaultCharacterId,
                    });
                    if (copyResponse is VaultCharacterCopiedEvent copied)
                    {
                        this.pendingNotice = $"[green]Created Vault Copy '{Markup.Escape(copied.Character.Name)}' (L{copied.Character.Level}, v{copied.Character.CurrentVersion}). Original '{Markup.Escape(source.Name)}' is untouched.[/]";
                    }
                    else
                    {
                        this.ShowError(copyResponse);
                    }
                }

                continue;
            }

            if (choice == "Audit / Repair Character")
            {
                var toRepair = this.PromptVaultCharacter(vault.Characters, "Choose vault character to audit/repair");
                await this.RepairVaultCharacterAsync(toRepair.VaultCharacterId);
                continue;
            }

            if (choice == "Delete Orphaned Copies/Branches")
            {
                var orphans = vault.Characters.Where(character => character.IsOrphaned).ToArray();
                if (orphans.Length > 0 && Confirm($"Delete {orphans.Length} orphaned vault copy/branch row(s) with no remaining save? All their Vault versions will be permanently removed."))
                {
                    var deletedCount = 0;
                    foreach (var orphan in orphans)
                    {
                        var deletedEvent = await this.client.SendAsync(new DeleteVaultCharacterRequest
                        {
                            PlayerId = this.playerId.Value,
                            VaultCharacterId = orphan.VaultCharacterId,
                        });
                        if (deletedEvent is VaultCharacterDeletedEvent deletedBranch && deletedBranch.Deleted)
                        {
                            deletedCount++;
                        }
                    }

                    this.pendingNotice = $"[green]Deleted {deletedCount} orphaned vault copy/branch row(s).[/]";
                }

                continue;
            }

            var selected = this.PromptVaultCharacter(vault.Characters, "Choose vault character to delete");
            if (!await this.DeleteVaultCharacterWithConfirmationAsync(selected))
            {
                continue;
            }
        }
    }

    private async Task<bool> DeleteVaultCharacterWithConfirmationAsync(VaultCharacterSummaryMessage selected)
    {
        if (this.playerId is null)
        {
            return false;
        }

        ClearScreen();
        AnsiConsole.Write(new Rule($"[yellow]Delete Vault Character: {Markup.Escape(selected.Name)}[/]").LeftJustified());
        AnsiConsole.Write(new Panel(Markup.Escape(VaultPresentationExperience.BuildDeletePrompt(selected)))
        {
            Header = new PanelHeader("DELETION CONSEQUENCES"),
            Expand = true,
        });
        var choices = selected.IsLinked
            ? new[] { "Delete and Unlink", "Cancel" }
            : new[] { "Delete Permanently", "Cancel" };
        var action = Choose("Delete Vault Character", choices);
        if (action == "Cancel")
        {
            return false;
        }

        var response = await this.client.SendAsync(new DeleteVaultCharacterRequest
        {
            PlayerId = this.playerId.Value,
            VaultCharacterId = selected.VaultCharacterId,
            Unlink = selected.IsLinked,
        });
        if (response is LobbyErrorEvent err && string.Equals(err.Code, "vault_character_in_use", StringComparison.Ordinal))
        {
            AnsiConsole.MarkupLine($"[yellow]{Markup.Escape(err.Message)}[/]");
            var retryAction = Choose("Character is in use", new[] { "Delete and Unlink", "Cancel" });
            if (retryAction != "Delete and Unlink")
            {
                return false;
            }

            response = await this.client.SendAsync(new DeleteVaultCharacterRequest
            {
                PlayerId = this.playerId.Value,
                VaultCharacterId = selected.VaultCharacterId,
                Unlink = true,
            });
        }

        if (response is VaultCharacterDeletedEvent result)
        {
            if (!result.Deleted)
            {
                this.pendingNotice = "[red]Delete failed or character was not found.[/]";
                return false;
            }

            this.pendingNotice = result.UnlinkedCampaignCopies > 0
                ? $"[green]Deleted Vault character and unlinked {result.UnlinkedCampaignCopies} campaign copy point(s). Campaign copies remain playable but no longer sync to the Vault.[/]"
                : "[green]Deleted Vault character and all its versions.[/]";
            return true;
        }

        this.ShowError(response);
        return false;
    }

    private async Task RestoreVaultCharacterFromCampaignAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        var list = await this.client.SendAsync(new ListRecoverableVaultCharactersRequest
        {
            PlayerId = this.playerId.Value,
        });
        if (list is not ListRecoverableVaultCharactersResponse candidates)
        {
            this.ShowError(list);
            return;
        }

        if (candidates.Candidates.Length == 0)
        {
            this.pendingNotice = "[grey]No campaign characters need Vault restoration: every owned campaign character is linked to an existing Vault row.[/]";
            return;
        }

        var labels = candidates.Candidates.Select(VaultPresentationExperience.BuildRecoveryLabel).Append("Cancel").ToArray();
        var index = ChooseIndex("Restore Character to Vault", labels, allowEscape: true);
        if (index < 0 || index >= candidates.Candidates.Length)
        {
            return;
        }

        var candidate = candidates.Candidates[index];
        if (!Confirm(VaultPresentationExperience.BuildRecoveryConfirmText(candidate)))
        {
            return;
        }

        var response = await this.client.SendAsync(new RecoverVaultCharacterRequest
        {
            PlayerId = this.playerId.Value,
            SourceKind = candidate.SourceKind,
            SourceId = candidate.SourceId,
            CampaignCharacterId = candidate.CampaignCharacterId,
        });
        if (response is VaultCharacterRecoveredEvent recovered)
        {
            this.pendingNotice = $"[green]Restored '{Markup.Escape(recovered.Character.Name)}' (L{recovered.Character.Level}) to the Vault as a new Original (v1) and re-linked the campaign copy.[/]";
        }
        else
        {
            this.ShowError(response);
        }
    }

    private async Task<bool> RepairVaultCharacterAsync(Guid vaultCharacterId)
    {
        if (this.playerId is null)
        {
            return false;
        }

        var response = await this.client.SendAsync(new StartCharacterRepairRequest
        {
            PlayerId = this.playerId.Value,
            VaultCharacterId = vaultCharacterId,
        });
        if (response is not CharacterRepairStepResponse current)
        {
            this.ShowError(response);
            return false;
        }

        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule($"[yellow]Repair Character: {Markup.Escape(current.CharacterName)}[/]").LeftJustified());
            if (current.AutoAppliedSummaries.Length > 0)
            {
                AnsiConsole.MarkupLine($"[green]Auto-restored:[/] {Markup.Escape(string.Join(", ", current.AutoAppliedSummaries))}");
            }

            if (current.IsComplete)
            {
                this.pendingNotice = $"[green]{Markup.Escape(current.CharacterName)} is complete and saved to Vault.[/]";
                return true;
            }

            AnsiConsole.MarkupLine($"[dim]{current.RemainingChoices} missing choice(s) remaining.[/]");
            if (!string.IsNullOrWhiteSpace(current.Prompt))
            {
                AnsiConsole.MarkupLine($"[bold]{Markup.Escape(current.Prompt)}[/]");
            }

            string[] selectedIds;
            if (current.MinSelections == 1 && current.MaxSelections == 1)
            {
                var picked = this.PromptOption(current.Options, null);
                if (picked is null)
                {
                    return false;
                }

                selectedIds = new[] { picked.Id };
            }
            else
            {
                var picked = this.PromptMultiOptions(
                    current.Options,
                    null,
                    current.Prompt ?? $"Choose {current.MinSelections} option(s).",
                    current.MinSelections,
                    current.MinSelections,
                    current.MaxSelections);
                if (picked is null)
                {
                    return false;
                }

                selectedIds = picked.ToArray();
            }

            var next = await this.client.SendAsync(new SubmitCharacterRepairChoiceRequest
            {
                PlayerId = this.playerId.Value,
                VaultCharacterId = vaultCharacterId,
                ChoiceKey = current.ChoiceKey ?? string.Empty,
                Ids = selectedIds,
            });
            if (next is CharacterRepairStepResponse nextStep)
            {
                current = nextStep;
                continue;
            }

            this.ShowError(next);
            return false;
        }
    }

    private async Task FriendsMenuAsync()
    {
        while (true)
        {
            if (this.playerId is null)
            {
                return;
            }

            await this.RefreshPendingFriendRequestsAsync();
            ClearScreen();
            AnsiConsole.Write(new Rule("[yellow]Friends[/]").LeftJustified());
            this.RenderPendingFriendRequestIndicator();
            this.RenderPendingNotice();
            var choice = Choose("Friends", new[] { "List Friends", "Send Friend Request", "Respond to Request", "Remove Friend", "Block Player", "Back" });
            if (choice == "Back")
            {
                return;
            }

            if (choice == "Respond to Request")
            {
                if (this.pendingFriendRequests.Length == 0)
                {
                    this.pendingNotice = "[grey]No pending friend requests.[/]";
                    continue;
                }

                var requestLabels = this.pendingFriendRequests
                    .Select(request => $"{request.DisplayName} ({request.FriendTag})")
                    .ToArray();
                var requestDetails = this.pendingFriendRequests
                    .Select(request => $"PlayerId: {request.FromPlayerId}\nReceived: {new DateTime(request.CreatedAtTicks, DateTimeKind.Utc):yyyy-MM-dd HH:mm} UTC")
                    .ToArray();
                var requestIndex = ChooseIndex("Pending Friend Requests", requestLabels, requestDetails);
                var selectedRequest = this.pendingFriendRequests[requestIndex];
                var accept = Confirm($"Accept friend request from {selectedRequest.DisplayName}?");
                var respond = await this.client.SendAsync(new RespondFriendRequestMessage
                {
                    PlayerId = this.playerId.Value,
                    FromPlayerId = selectedRequest.FromPlayerId,
                    Accept = accept,
                });
                if (respond is FriendListUpdatedEvent)
                {
                    this.pendingFriendRequests = this.pendingFriendRequests
                        .Where(request => request.FromPlayerId != selectedRequest.FromPlayerId)
                        .ToArray();
                    this.pendingNotice = accept
                        ? $"[green]Accepted friend request from {Markup.Escape(selectedRequest.DisplayName)}.[/]"
                        : $"[grey]Declined friend request from {Markup.Escape(selectedRequest.DisplayName)}.[/]";
                }
                else
                {
                    this.ShowError(respond);
                }

                continue;
            }

            if (choice == "List Friends")
            {
                var listResponse = await this.client.SendAsync(new ListFriendsRequest { PlayerId = this.playerId.Value });
                if (listResponse is FriendListUpdatedEvent list)
                {
                    this.RenderFriends(list.Friends);
                    Pause();
                }
                else
                {
                    this.ShowError(listResponse);
                }

                continue;
            }

            if (choice == "Send Friend Request")
            {
                var target = await this.PromptSearchProfileAsync();
                if (target is null)
                {
                    continue;
                }

                var sendResponse = await this.client.SendAsync(new SendFriendRequestMessage
                {
                    PlayerId = this.playerId.Value,
                    TargetPlayerId = target.PlayerId,
                });
                if (sendResponse is FriendRequestReceivedEvent received)
                {
                    this.pendingNotice = $"[green]Friend request sent to {Markup.Escape(target.DisplayName)} ({Markup.Escape(target.FriendTag)}).[/]";
                }
                else if (sendResponse is FriendListUpdatedEvent list)
                {
                    this.RenderFriends(list.Friends);
                    Pause();
                }
                else
                {
                    this.ShowError(sendResponse);
                }

                continue;
            }

            if (choice == "Remove Friend")
            {
                var friend = await this.PromptSelectFriendAsync("Remove Friend");
                if (friend is null)
                {
                    continue;
                }

                if (!Confirm($"Remove {friend.DisplayName} ({friend.FriendTag}) from friends?"))
                {
                    continue;
                }

                var removeResponse = await this.client.SendAsync(new RemoveFriendMessage
                {
                    PlayerId = this.playerId.Value,
                    FriendId = friend.PlayerId,
                });
                if (removeResponse is FriendListUpdatedEvent list)
                {
                    this.RenderFriends(list.Friends);
                    Pause();
                }
                else
                {
                    this.ShowError(removeResponse);
                }

                continue;
            }

            var blocked = await this.PromptSelectFriendAsync("Block Player");
            if (blocked is null)
            {
                continue;
            }

            if (!Confirm($"Block {blocked.DisplayName} ({blocked.FriendTag})? This also removes the friendship."))
            {
                continue;
            }

            var blockResponse = await this.client.SendAsync(new BlockPlayerMessage
            {
                PlayerId = this.playerId.Value,
                TargetPlayerId = blocked.PlayerId,
            });
            if (blockResponse is FriendListUpdatedEvent blockedList)
            {
                this.RenderFriends(blockedList.Friends);
                Pause();
            }
            else
            {
                this.ShowError(blockResponse);
            }
        }
    }

    private async Task<ProfileSearchResultMessage?> PromptSearchProfileAsync()
    {
        if (this.playerId is null)
        {
            return null;
        }

        while (true)
        {
            var query = AskText("Search profiles by display name or friend tag (blank to cancel):");
            if (string.IsNullOrWhiteSpace(query))
            {
                return null;
            }

            var response = await this.client.SendAsync(new SearchProfilesRequest
            {
                PlayerId = this.playerId.Value,
                Query = query.Trim(),
            });
            if (response is not ProfileSearchResponse results)
            {
                this.ShowError(response);
                Pause();
                return null;
            }

            if (results.Results.Length == 0)
            {
                AnsiConsole.MarkupLine("[yellow]No matching profiles found. Try another display name or friend tag.[/]");
                continue;
            }

            var labels = results.Results
                .Select(result => $"{result.DisplayName} ({result.FriendTag})")
                .ToArray();
            var picked = ChooseIndex("Matching Profiles", labels, null, true);
            return picked < 0 ? null : results.Results[picked];
        }
    }

    private async Task<FriendProfileMessage?> PromptSelectFriendAsync(string title)
    {
        if (this.playerId is null)
        {
            return null;
        }

        var response = await this.client.SendAsync(new ListFriendsRequest { PlayerId = this.playerId.Value });
        if (response is not FriendListUpdatedEvent list)
        {
            this.ShowError(response);
            Pause();
            return null;
        }

        if (list.Friends.Length == 0)
        {
            AnsiConsole.MarkupLine("[grey]You have no friends in your friends list yet.[/]");
            Pause();
            return null;
        }

        var labels = list.Friends
            .Select(friend => $"{friend.DisplayName} ({friend.FriendTag})")
            .ToArray();
        var picked = ChooseIndex(title, labels, null, true);
        return picked < 0 ? null : list.Friends[picked];
    }

    private async Task SettingsMenuAsync()
    {
        while (true)
        {
            ClearScreen();
            this.ShowSettings();
            var choice = Choose(
                "Settings",
                new[]
                {
                    "Display & Accessibility",
                    "Controls (Keybindings)",
                    "Configure Storage Directories (Data / Saves / Packs)",
                    "Reset All Settings",
                    "Back",
                });
            switch (choice)
            {
                case "Display & Accessibility":
                    this.DisplayAccessibilityMenu();
                    break;
                case "Controls (Keybindings)":
                    this.KeyBindingsMenu();
                    break;
                case "Configure Storage Directories (Data / Saves / Packs)":
                    var dataDir = AskText("Custom Data Directory (blank for OS default)", this.settings.DataDirectory ?? string.Empty).Trim();
                    var savesDir = AskText("Custom Saves Directory (blank for Data/saves)", this.settings.SavesDirectory ?? string.Empty).Trim();
                    var packsDir = AskText("Custom Packs Directory (blank for Data/packs)", this.settings.PacksDirectory ?? string.Empty).Trim();
                    this.settings.DataDirectory = string.IsNullOrWhiteSpace(dataDir) ? null : dataDir;
                    this.settings.SavesDirectory = string.IsNullOrWhiteSpace(savesDir) ? null : savesDir;
                    this.settings.PacksDirectory = string.IsNullOrWhiteSpace(packsDir) ? null : packsDir;
                    this.PersistSettings();
                    AnsiConsole.MarkupLine($"[green]Saved settings to {Markup.Escape(this.settingsStore.Path)}. Restart local server to apply storage directory changes.[/]");
                    Pause();
                    break;
                case "Reset All Settings":
                    var reset = Choose("Reset All Settings", new[] { "Cancel", "Reset All Settings" }, allowEscape: true);
                    if (reset == "Reset All Settings")
                    {
                        this.settings = new ClientSettings();
                        this.keyBindings.ResetAll();
                        this.mapRenderMode = TileRendererCatalog.NormalizeMode(this.settings.MapRenderMode, this.availableMapRenderModes);
                        this.settings.MapRenderMode = this.mapRenderMode;
                        this.PersistSettings();
                        AnsiConsole.MarkupLine("[green]All client settings reset to defaults.[/]");
                        Pause();
                    }

                    break;
                case "Back":
                case "":
                    return;
            }
        }
    }

    private void DisplayAccessibilityMenu()
    {
        while (true)
        {
            ClearScreen();
            this.ShowSettings();
            var width = GetConsoleWidth();
            var height = GetConsoleWindowHeight();
            var layout = TuiDisplayPolicy.ComputeDashboard(width, height, this.settings.CompactLayout);
            var terminalSummary = layout.IsTooSmall
                ? TuiDisplayPolicy.BuildTooSmallNotice(width, height)
                : $"Terminal {width}x{height}: {(layout.IsNarrow ? "narrow layout (side panels hidden)" : "wide layout")}, log rows {layout.LogVisibleLines}";
            AnsiConsole.MarkupLine($"[grey]{Markup.Escape(terminalSummary)}[/]");
            var choice = Choose(
                "Display & Accessibility",
                new[]
                {
                    $"High Contrast: {FormatOnOff(this.settings.HighContrast)}",
                    $"Colorblind-Safe Mode: {FormatOnOff(this.settings.ColorBlindSafe)}",
                    $"Compact Layout: {FormatOnOff(this.settings.CompactLayout)}",
                    $"Map Renderer: {this.FormatMapRenderMode()}",
                    "UI Scale Info (terminal zoom)",
                    "Back",
                },
                allowEscape: true);
            if (choice is "" or "Back")
            {
                return;
            }

            if (choice.StartsWith("High Contrast:", StringComparison.Ordinal))
            {
                this.settings.HighContrast = !this.settings.HighContrast;
                this.PersistSettings();
            }
            else if (choice.StartsWith("Colorblind-Safe Mode:", StringComparison.Ordinal))
            {
                this.settings.ColorBlindSafe = !this.settings.ColorBlindSafe;
                this.PersistSettings();
            }
            else if (choice.StartsWith("Compact Layout:", StringComparison.Ordinal))
            {
                this.settings.CompactLayout = !this.settings.CompactLayout;
                this.PersistSettings();
            }
            else if (choice.StartsWith("Map Renderer:", StringComparison.Ordinal))
            {
                var modeChoices = this.availableMapRenderModes
                    .Select(mode => $"{TileRendererCatalog.FormatDisplayName(mode)} - {TileRendererCatalog.FormatDescription(mode)}")
                    .Append("Back")
                    .ToArray();
                var picked = Choose("Map Renderer", modeChoices, allowEscape: true);
                var pickedIndex = Array.IndexOf(modeChoices, picked);
                if (pickedIndex >= 0 && pickedIndex < this.availableMapRenderModes.Count)
                {
                    var parsed = this.availableMapRenderModes[pickedIndex];
                    this.settings.MapRenderMode = parsed;
                    this.mapRenderMode = parsed;
                    this.PersistSettings();
                }
            }
            else if (choice.StartsWith("UI Scale Info", StringComparison.Ordinal))
            {
                ClearScreen();
                AnsiConsole.Write(new Rule("[bold yellow]UI Scale[/]").LeftJustified());
                AnsiConsole.MarkupLine("[white]In a terminal UI, text scale is controlled by your terminal emulator's font zoom.[/]");
                AnsiConsole.MarkupLine("[grey]Use your terminal's zoom in/out keys (commonly Ctrl+= / Ctrl+-) to adjust size. Compact Layout reduces spacing and log rows in-app.[/]");
                AnsiConsole.MarkupLine("[grey]Narrow terminals below 100 columns hide side panels; below 60x20 the game shows a resize notice until enlarged.[/]");
                Pause();
            }
        }
    }

    private void KeyBindingsMenu()
    {
        while (true)
        {
            ClearScreen();
            this.ShowSettings();
            var labels = KeyActions.All
                .Select(definition => $"{definition.Group} | {definition.Label}: {this.keyBindings.FormatKey(definition.Id)}")
                .ToList();
            labels.Add("Reset All to Defaults");
            labels.Add("Back");
            var picked = ChooseIndex("Controls (Keybindings) - Enter to rebind an action", labels, null, allowEscape: true);
            if (picked < 0 || picked >= KeyActions.All.Count + 1)
            {
                return;
            }

            if (picked == KeyActions.All.Count)
            {
                var confirm = Choose("Reset All Keybindings", new[] { "Cancel", "Reset All to Defaults" }, allowEscape: true);
                if (confirm == "Reset All to Defaults")
                {
                    this.keyBindings.ResetAll();
                    this.PersistSettings();
                    this.pendingNotice = "[green]All keybindings reset to defaults.[/]";
                }

                continue;
            }

            var definition = KeyActions.All[picked];
            ClearScreen();
            AnsiConsole.Write(new Rule($"[bold yellow]Rebind: {Markup.Escape(definition.Label)}[/]").LeftJustified());
            AnsiConsole.MarkupLine($"[grey]Current key: {Markup.Escape(this.keyBindings.FormatKey(definition.Id))}[/]");
            AnsiConsole.MarkupLine("[white]Press a key (Esc cancels, Delete resets this action). If another action uses the key, bindings swap automatically.[/]");
            AnsiConsole.MarkupLine("[grey]Reserved fixed keys cannot be assigned: arrows, Enter, Esc, F1, PgUp/PgDn/Home/End. Digits 0-9 are reserved for the hotbar in gameplay and stay fixed in choice menus; modifier+digit bindings such as Ctrl+1 remain allowed.[/]");
            if (Console.IsInputRedirected || Console.IsOutputRedirected)
            {
                AnsiConsole.MarkupLine("[yellow]Key capture requires an interactive terminal.[/]");
                Pause();
                continue;
            }

            Console.Write("Key: ");
            var captured = Console.ReadKey(intercept: true);
            Console.WriteLine();
            if (captured.Key == ConsoleKey.Escape)
            {
                continue;
            }

            if (captured.Key == ConsoleKey.Delete)
            {
                this.keyBindings.Reset(definition.Id);
                this.PersistSettings();
                this.pendingNotice = $"[green]{Markup.Escape(definition.Label)} reset to {Markup.Escape(this.keyBindings.FormatKey(definition.Id))}.[/]";
                Pause();
                continue;
            }

            var result = this.keyBindings.Bind(definition.Id, captured);
            if (!result.Success)
            {
                AnsiConsole.MarkupLine($"[red]{Markup.Escape(result.Error ?? "Could not bind key.")}[/]");
                Pause();
                continue;
            }

            this.PersistSettings();
            if (result.SwappedActionId is not null)
            {
                var swappedLabel = KeyActions.Find(result.SwappedActionId)?.Label ?? result.SwappedActionId;
                AnsiConsole.MarkupLine($"[green]{Markup.Escape(definition.Label)} bound to {Markup.Escape(result.AssignedKey ?? string.Empty)}; swapped {Markup.Escape(swappedLabel)} to {Markup.Escape(result.SwappedKey ?? string.Empty)}.[/]");
            }
            else
            {
                AnsiConsole.MarkupLine($"[green]{Markup.Escape(definition.Label)} bound to {Markup.Escape(result.AssignedKey ?? string.Empty)}.[/]");
            }

            Pause();
        }
    }

    private void ShowSettings()
    {
        var table = new Table().AddColumn("Setting").AddColumn("Value");
        table.AddRow("Server", $"{this.host}:{this.port}");
        table.AddRow("Display Name", this.displayName ?? string.Empty);
        table.AddRow("Friend Tag", this.friendTag ?? string.Empty);
        table.AddRow("High Contrast", FormatOnOff(this.settings.HighContrast));
        table.AddRow("Colorblind-Safe Mode", FormatOnOff(this.settings.ColorBlindSafe));
        table.AddRow("Compact Layout", FormatOnOff(this.settings.CompactLayout));
        table.AddRow("Map Renderer", this.FormatMapRenderMode());
        table.AddRow("UI Scale", "Use terminal zoom (Compact Layout for density)");
        table.AddRow("Keybindings", $"{this.keyBindings.ToOverridesDictionary().Count} custom override(s)");
        var hotbarCount = this.settings.Hotbars.Values.Sum(slots => slots?.Count(slot => slot is not null) ?? 0);
        table.AddRow("Hotbar Bindings", $"{hotbarCount} assigned slot(s) across characters");
        table.AddRow("Onboarding Hints", this.settings.WelcomeSeen ? "seen" : "pending");
        table.AddRow("Data Directory", this.settings.DataDirectory ?? "(OS default)");
        table.AddRow("Saves Directory", this.settings.SavesDirectory ?? "(Data/saves)");
        table.AddRow("Packs Directory", this.settings.PacksDirectory ?? "(Data/packs)");
        table.AddRow("Settings File", this.settingsStore.Path);
        AnsiConsole.Write(table);
    }

    private static string FormatOnOff(bool value) => value ? "On" : "Off";

    private void PersistSettings()
    {
        TuiTheme.HighContrastActive = this.settings.HighContrast;
        this.settings.KeyBindings = this.keyBindings.ToOverridesDictionary();
        if (!this.settingsStore.TrySave(this.settings, out var error) && !string.IsNullOrWhiteSpace(error))
        {
            this.pendingNotice = $"[yellow]Could not save settings: {Markup.Escape(error)}[/]";
        }
    }

    private void ShowOnboardingPanel(string title, IReadOnlyList<string> lines)
    {
        ClearScreen();
        var content = TuiTheme.ApplyHighContrast(Markup.Escape(string.Join('\n', lines)), this.settings.HighContrast);
        AnsiConsole.Write(new Panel(content)
        {
            Header = new PanelHeader(Markup.Escape(title)),
            Border = BoxBorder.Rounded,
            BorderStyle = TuiTheme.BorderStyle(this.settings.HighContrast, Color.Yellow),
            Expand = true,
        });
        Pause();
    }

    private void ShowHelpOverlay(TuiHelpContext context)
    {
        ClearScreen();
        var lines = TuiHelpSurface.BuildLines(context, this.keyBindings);
        var content = TuiTheme.ApplyHighContrast(Markup.Escape(string.Join('\n', lines)), this.settings.HighContrast);
        AnsiConsole.Write(new Panel(content)
        {
            Header = new PanelHeader("HELP & CONTROLS"),
            Border = BoxBorder.Rounded,
            BorderStyle = TuiTheme.BorderStyle(this.settings.HighContrast, Color.Cyan),
            Expand = true,
        });
        Pause();
    }

    private LobbyRuleOptions PromptRuleVariants(LobbyRuleOptions current)
    {
        while (true)
        {
            ClearScreen();
            AnsiConsole.Write(new Rule("[bold yellow]Rules & Variants[/]").LeftJustified());
            AnsiConsole.MarkupLine("[grey]Variant rules apply to this game setup and can be changed again before starting.[/]");
            AnsiConsole.WriteLine();
            var labels = current.BuildMenuLabels();
            var descriptions = LobbyRuleOptions.BuildMenuDescriptions();
            var picked = ChooseTableOptionIndex("Rules & Variants", labels, descriptions, descriptions, allowEscape: true);
            if (picked < 0 || picked >= 4)
            {
                return current;
            }

            current = current.ToggleMenuIndex(picked);
        }
    }

    private async Task RefreshPendingFriendRequestsAsync()
    {
        if (this.playerId is null)
        {
            return;
        }

        try
        {
            var response = await this.client.SendAsync(new ListPendingFriendRequestsRequest { PlayerId = this.playerId.Value });
            if (response is PendingFriendRequestsResponse pending)
            {
                this.pendingFriendRequests = pending.Requests;
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            // The next request will surface connection problems with a clearer error.
        }
    }

    private void RenderPendingFriendRequestIndicator()
    {
        if (this.pendingFriendRequests.Length == 0)
        {
            return;
        }

        var names = string.Join(", ", this.pendingFriendRequests.Select(request =>
            string.IsNullOrWhiteSpace(request.FriendTag)
                ? request.DisplayName
                : $"{request.DisplayName} ({request.FriendTag})"));
        var noun = this.pendingFriendRequests.Length == 1 ? "request" : "requests";
        AnsiConsole.MarkupLine($"[yellow]You have {this.pendingFriendRequests.Length} pending friend {noun}: {Markup.Escape(names)}[/]");
    }

    private void RenderHeader()
    {
        var title = this.playerId is not null
            ? $"{Markup.Escape(this.displayName ?? "Player")} ({Markup.Escape(this.friendTag ?? string.Empty)}) — {Markup.Escape(this.host)}:{this.port}"
            : "RPG Engine TUI";
        AnsiConsole.Write(new Rule($"[yellow]{title}[/]").LeftJustified());
        this.RenderPendingFriendRequestIndicator();
    }

    private void RenderCreationStep(CreationStepResponse step)
    {
        AnsiConsole.Write(new Rule($"[yellow]Step {step.StepNumber}/9: {Markup.Escape(step.StepName)}[/]").LeftJustified());
        if (!string.IsNullOrWhiteSpace(step.Prompt))
        {
            AnsiConsole.MarkupLine($"[bold]{Markup.Escape(step.Prompt)}[/]");
        }
    }

    private CreationOptionMessage? PromptOption(IReadOnlyList<CreationOptionMessage> options, string? title, bool allowEscape = false)
    {
        if (options.Count == 0)
        {
            throw new InvalidOperationException("No options available.");
        }

        var labels = options.Select(o => o.Label).ToArray();
        var descriptions = options.Select(o => o.Description ?? string.Empty).ToArray();
        var details = options.Select(o =>
            o.Metadata is not null &&
            o.Metadata.TryGetValue("details", out var detail) &&
            !string.IsNullOrWhiteSpace(detail)
                ? detail
                : o.Description ?? string.Empty).ToArray();
        var index = ChooseTableOptionIndex(title, labels, descriptions, details, allowEscape);
        return index >= 0 ? options[index] : null;
    }

    private static int GetStepMetadataInt(CreationStepResponse step, string key, int fallback)
    {
        if (step.Metadata is not null &&
            step.Metadata.TryGetValue(key, out var raw) &&
            int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
        {
            return value;
        }

        return fallback;
    }

    private IReadOnlyList<string>? PromptMultiOptions(
        IReadOnlyList<CreationOptionMessage> options,
        string? title,
        string fallbackPrompt,
        int defaultCount = 0,
        int minCount = 0,
        int maxCount = int.MaxValue,
        bool allowEscape = false)
    {
        if (options.Count == 0)
        {
            return Array.Empty<string>();
        }

        var effectiveMax = Math.Min(maxCount, options.Count);
        var effectiveMin = Math.Min(minCount, effectiveMax);
        if (!Console.IsInputRedirected && !Console.IsOutputRedirected)
        {
            var labels = options.Select(o => o.Label).ToArray();
            var descriptions = options.Select(o => o.Description ?? string.Empty).ToArray();
            var details = options.Select(o =>
                o.Metadata is not null &&
                o.Metadata.TryGetValue("details", out var detail) &&
                !string.IsNullOrWhiteSpace(detail)
                    ? detail
                    : o.Description ?? string.Empty).ToArray();
            var pickedIndices = ChooseMultiTableIndices(title, labels, descriptions, details, effectiveMin, effectiveMax, allowEscape);
            return pickedIndices is null ? null : pickedIndices.Select(i => options[i].Id).ToArray();
        }

        var table = new Table().AddColumn("#").AddColumn("Label").AddColumn("Description");
        for (var i = 0; i < options.Count; i++)
        {
            table.AddRow((i + 1).ToString(CultureInfo.InvariantCulture), Markup.Escape(options[i].Label), Markup.Escape(options[i].Description ?? string.Empty));
        }

        AnsiConsole.Write(table);
        var count = defaultCount > 0 ? Math.Min(defaultCount, effectiveMax) : Math.Min(Math.Min(2, options.Count), effectiveMax);
        if (count < effectiveMin)
        {
            count = effectiveMin;
        }

        var defaultNumbers = string.Join(",", Enumerable.Range(1, count));
        var cleanTitle = fallbackPrompt.TrimEnd('.');
        var instruction = effectiveMin == effectiveMax
            ? $"{cleanTitle}. Enter {effectiveMin} number{(effectiveMin == 1 ? string.Empty : "s")} (comma separated)"
            : effectiveMin > 0
                ? $"{cleanTitle}. Enter {effectiveMin}-{effectiveMax} numbers (comma separated)"
                : $"{cleanTitle}. Enter up to {effectiveMax} numbers (comma separated)";
        while (true)
        {
            var raw = AskText(instruction, defaultNumbers);
            var tokens = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var result = new List<string>();
            var invalid = false;
            foreach (var token in tokens)
            {
                if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) &&
                    index >= 1 &&
                    index <= options.Count)
                {
                    result.Add(options[index - 1].Id);
                    continue;
                }

                var match = options.FirstOrDefault(o => string.Equals(o.Id, token, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                {
                    invalid = true;
                    break;
                }

                result.Add(match.Id);
            }

            if (invalid)
            {
                AnsiConsole.MarkupLine("[red]Invalid choice. Use the listed item numbers.[/]");
                continue;
            }

            if (result.Distinct(StringComparer.OrdinalIgnoreCase).Count() != result.Count)
            {
                AnsiConsole.MarkupLine("[red]Do not choose the same item twice.[/]");
                continue;
            }

            if (result.Count < effectiveMin || result.Count > effectiveMax)
            {
                var message = effectiveMin == effectiveMax
                    ? $"Choose exactly {effectiveMin} item{(effectiveMin == 1 ? string.Empty : "s")}."
                    : $"Choose between {effectiveMin} and {effectiveMax} items.";
                AnsiConsole.MarkupLine($"[red]{message}[/]");
                continue;
            }

            return result;
        }
    }

    private VaultCharacterSummaryMessage PromptVaultCharacter(VaultCharacterSummaryMessage[] characters, string title)
    {
        var labels = characters.Select(VaultPresentationExperience.BuildPromptLabel).ToArray();
        var index = ChooseIndex(title, labels);
        return characters[index];
    }

    private void RenderVault(VaultCharacterSummaryMessage[] characters)
    {
        AnsiConsole.Write(new Rule("[yellow]Character Vault[/]").LeftJustified());
        if (characters.Length == 0)
        {
            AnsiConsole.MarkupLine("[grey]No vault characters yet. Use Create Character.[/]");
            return;
        }

        var table = new Table()
            .AddColumn("Name")
            .AddColumn("Class")
            .AddColumn("Species")
            .AddColumn("Level")
            .AddColumn("Campaign / World")
            .AddColumn("Updated")
            .AddColumn("Status")
            .AddColumn("Version");
        foreach (var character in characters)
        {
            table.AddRow(
                Markup.Escape(character.Name),
                Markup.Escape(character.ClassId),
                Markup.Escape(character.SpeciesId),
                character.Level.ToString(CultureInfo.InvariantCulture),
                Markup.Escape(VaultPresentationExperience.FormatCampaignWorld(character)),
                Markup.Escape(VaultPresentationExperience.FormatUpdated(character)),
                Markup.Escape(VaultPresentationExperience.FormatStatus(character)),
                character.CurrentVersion.ToString(CultureInfo.InvariantCulture));
        }

        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(VaultPresentationExperience.BuildVaultLegend())}[/]");
    }

    private void RenderLobby(LobbyStateMessage lobby, IReadOnlyList<ContentPackSummaryMessage>? installedPacks = null)
    {
        var netBadgeMarkup = CommunicationExperience.FormatNetMarkup(this.lastLatencyMs, reconnecting: false, lost: this.latencyLost);
        AnsiConsole.Write(new Rule($"[yellow]Lobby: {Markup.Escape(lobby.Settings.Name)} ({Markup.Escape(lobby.JoinCode)})[/]").LeftJustified());
        AnsiConsole.MarkupLine($"Status: [green]{(lobby.Status == 0 ? "PreGame" : lobby.Status == 1 ? "InGame" : "Closed")}[/]  {netBadgeMarkup}  LobbyId: {lobby.LobbyId}");
        this.RenderPendingFriendRequestIndicator();
        var table = new Table()
            .Title("[yellow]Players in Lobby[/]")
            .AddColumn("Player")
            .AddColumn("Role")
            .AddColumn("Ready")
            .AddColumn("Host")
            .AddColumn("Status")
            .AddColumn("Character");
        foreach (var member in lobby.Members)
        {
            var staged = !string.IsNullOrWhiteSpace(member.StagedCharacterName)
                ? $"{member.StagedCharacterName} (L{member.StagedCharacterLevel ?? 1} {member.StagedCharacterClassId}, {member.StagedCharacterSpeciesId})"
                : member.StagedCharacterId is null
                    ? "-"
                    : member.StagedCharacterId.Value.ToString()[..8];
            var presence = member.PresenceStatus;
            if (!member.IsOnline && presence == GamePresenceStatus.Online)
            {
                presence = GamePresenceStatus.Disconnected;
            }

            table.AddRow(
                Markup.Escape(member.DisplayName),
                member.Role == 0 ? "Player" : member.Role == 1 ? "Spectator" : "LobbyOnly",
                member.IsReady ? "[green]Yes[/]" : "[grey]No[/]",
                member.IsHost ? "Yes" : "No",
                $"[{CommunicationExperience.GetPresenceColor(presence)}]{Markup.Escape(CommunicationExperience.FormatLobbyMemberStatus(member))}[/]",
                Markup.Escape(staged));
        }

        AnsiConsole.Write(table);
        var pack = WorldCreationValidation.FindPack(installedPacks, lobby.Settings.WorldCreation.CampaignId);
        RenderWorldSetupSummary("World Setup", WorldSetupSummary.Describe(lobby.Settings.WorldCreation, pack));
        AnsiConsole.MarkupLine($"[grey]Rules: {Markup.Escape(LobbyRuleOptions.FromSettings(lobby.Settings).Describe())}[/]");
    }

    private void RenderFriends(FriendProfileMessage[] friends)
    {
        var table = new Table().AddColumn("PlayerId").AddColumn("Name").AddColumn("Friend Tag").AddColumn("Presence");
        foreach (var friend in friends)
        {
            table.AddRow(friend.PlayerId.ToString(), Markup.Escape(friend.DisplayName), Markup.Escape(friend.FriendTag), friend.Presence.ToString(CultureInfo.InvariantCulture));
        }

        AnsiConsole.Write(table);
    }

    private void ShowProfile(CreateProfileResponse profile)
    {
        this.pendingNotice = $"[green]Profile created:[/] {Markup.Escape(profile.DisplayName)} ({Markup.Escape(profile.FriendTag)}) — username [cyan]{Markup.Escape(profile.Username)}[/]";
    }

    private void ShowCreated(CharacterCreatedMessage created)
    {
        var table = new Table().AddColumn("Field").AddColumn("Value");
        table.AddRow("Name", Markup.Escape(created.Name));
        table.AddRow("Class", Markup.Escape(created.ClassId));
        table.AddRow("Species", Markup.Escape(created.SpeciesId));
        table.AddRow("Background", Markup.Escape(created.BackgroundId));
        table.AddRow("Level", created.Level.ToString(CultureInfo.InvariantCulture));
        if (created.AbilityScores.Count > 0)
        {
            var order = new[] { "Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma" };
            table.AddRow("Ability Scores", string.Join(", ", order.Where(a => created.AbilityScores.ContainsKey(a)).Select(a => $"{a} {created.AbilityScores[a]}")));
        }

        table.AddRow("HP", $"{created.CurrentHp}/{created.MaxHp}");
        table.AddRow("AC", created.ArmorClass.ToString(CultureInfo.InvariantCulture));
        table.AddRow("Proficiency", created.ProficiencyBonus.ToString(CultureInfo.InvariantCulture));
        table.AddRow("Equipment", Markup.Escape(FormatGroupedEquipment(created.EquipmentItemIds)));
        table.AddRow("Currency (cp)", created.CurrencyCopper.ToString(CultureInfo.InvariantCulture));
        AnsiConsole.Write(new Panel(table)
        {
            Header = new PanelHeader("Character Created (stored in Character Vault)"),
        });
    }

    private void ShowError(object response)
    {
        this.pendingNotice = response switch
        {
            LobbyErrorEvent error => $"[red]Error ({Markup.Escape(error.Code)}): {Markup.Escape(error.Message)}[/]",
            CreationErrorResponse error => $"[red]Creation error ({Markup.Escape(error.Code)}): {Markup.Escape(error.Message)}[/]",
            SaveFailedEvent failed => $"[red]Save error ({Markup.Escape(failed.Code)}): {Markup.Escape(failed.Message)}[/]",
            _ => $"[red]Unexpected response: {Markup.Escape(response.GetType().Name)}[/]",
        };
    }

    private void RenderPendingNotice()
    {
        if (this.pendingNotice is not null)
        {
            AnsiConsole.MarkupLine(this.ThemeMarkup(this.pendingNotice));
            this.pendingNotice = null;
        }
    }

    private static void ClearScreen()
    {
        if (!Console.IsOutputRedirected)
        {
            RefreshConsoleProfile();
            AnsiConsole.Clear();
        }
    }

    private static void RefreshConsoleProfile()
    {
        try
        {
            if (Console.IsOutputRedirected)
            {
                return;
            }

            AnsiConsole.Profile.Width = Math.Max(1, Console.WindowWidth);
            AnsiConsole.Profile.Height = Math.Max(1, Console.WindowHeight);
        }
        catch (Exception ex) when (ex is IOException or ArgumentOutOfRangeException or PlatformNotSupportedException)
        {
        }
    }

    private static void Pause()
    {
        if (Console.IsInputRedirected)
        {
            return;
        }

        Console.Write("Press Enter to continue...");
        Console.ReadKey(intercept: true);
        Console.WriteLine();
    }

    private static string Choose(string title, IReadOnlyList<string> choices, bool allowEscape = false, IReadOnlySet<int>? disabledIndices = null)
    {
        var index = ChooseIndex(title, choices, null, allowEscape, disabledIndices);
        return index >= 0 ? choices[index] : string.Empty;
    }

    private static int ChooseIndex(
        string title,
        IReadOnlyList<string> choices,
        IReadOnlyList<string>? details = null,
        bool allowEscape = false,
        IReadOnlySet<int>? disabledIndices = null,
        IReadOnlyDictionary<int, string>? disabledReasons = null)
    {
        if (choices.Count == 0)
        {
            return -1;
        }

        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            return ChooseIndexLine(title, choices, details, disabledIndices, disabledReasons);
        }

        return ChooseIndexInteractive(title, choices, details, allowEscape, disabledIndices, disabledReasons);
    }

    private static int ChooseIndexLine(
        string title,
        IReadOnlyList<string> choices,
        IReadOnlyList<string>? details,
        IReadOnlySet<int>? disabledIndices = null,
        IReadOnlyDictionary<int, string>? disabledReasons = null)
    {
        AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(title)}[/]");
        bool IsDisabled(int idx) => disabledIndices?.Contains(idx) == true || disabledReasons?.ContainsKey(idx) == true;
        string GetReason(int idx)
            => disabledReasons is not null && disabledReasons.TryGetValue(idx, out var reason)
                ? reason
                : "unavailable until connected";
        for (var i = 0; i < choices.Count; i++)
        {
            var isDisabled = IsDisabled(i);
            var mutedTag = TuiTheme.HighContrastActive ? "white" : "grey";
            if (isDisabled)
            {
                AnsiConsole.MarkupLine($"  [{mutedTag}]{i + 1}. {Markup.Escape(choices[i])} ({Markup.Escape(GetReason(i))})[/]");
            }
            else
            {
                AnsiConsole.MarkupLine($"  [yellow]{i + 1}[/]. {Markup.Escape(choices[i])}");
            }

            if (details is not null && i < details.Count && !string.IsNullOrWhiteSpace(details[i]))
            {
                foreach (var line in details[i].Replace("\r\n", "\n").Split('\n'))
                {
                    AnsiConsole.MarkupLine($"     [{mutedTag}]{Markup.Escape(line)}[/]");
                }
            }
        }

        while (true)
        {
            Console.Write($"Select 1-{choices.Count} (default 1): ");
            var raw = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(raw))
            {
                for (var i = 0; i < choices.Count; i++)
                {
                    if (!IsDisabled(i))
                    {
                        return i;
                    }
                }

                return 0;
            }

            if (int.TryParse(raw.Trim(), out var index) && index >= 1 && index <= choices.Count)
            {
                if (IsDisabled(index - 1))
                {
                    AnsiConsole.MarkupLine($"[grey]{Markup.Escape(GetReason(index - 1))}[/]");
                    continue;
                }

                return index - 1;
            }

            var exactIndex = -1;
            for (var i = 0; i < choices.Count; i++)
            {
                if (string.Equals(choices[i], raw.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    exactIndex = i;
                    break;
                }
            }

            if (exactIndex >= 0 && !IsDisabled(exactIndex))
            {
                return exactIndex;
            }

            AnsiConsole.MarkupLine("[red]Invalid choice.[/]");
        }
    }

    private static string FormatEquipmentSlot(int slot) => slot switch
    {
        0 => "Armor",
        1 => "MainHand",
        2 => "OffHand",
        3 => "Head",
        4 => "Neck",
        5 => "Cloak",
        6 => "Wrists",
        7 => "Hands",
        8 => "Waist",
        9 => "Legs",
        10 => "Feet",
        11 => "Ring1",
        12 => "Ring2",
        13 => "Container",
        _ => $"Slot {slot}",
    };

    private static string FormatGroupedEquipment(IReadOnlyList<string> itemIds)
    {
        if (itemIds.Count == 0)
        {
            return "None";
        }

        var order = new List<string>();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in itemIds)
        {
            if (counts.TryGetValue(id, out var existing))
            {
                counts[id] = existing + 1;
            }
            else
            {
                counts[id] = 1;
                order.Add(id);
            }
        }

        return string.Join(", ", order.Select(id => counts[id] > 1 ? $"{id} (x{counts[id]})" : id));
    }

    private static int ChooseTableOptionIndex(
        string? title,
        IReadOnlyList<string> labels,
        IReadOnlyList<string> descriptions,
        IReadOnlyList<string>? fullDetails = null,
        bool allowEscape = false,
        IReadOnlyDictionary<int, string>? disabledReasons = null)
    {
        if (labels.Count == 0)
        {
            return -1;
        }

        bool IsDisabled(int idx) => disabledReasons?.ContainsKey(idx) == true;
        if (disabledReasons is not null &&
            labels.Count > 0 &&
            Enumerable.Range(0, labels.Count).All(IsDisabled))
        {
            return -1;
        }

        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            return ChooseIndexLine(title ?? "Select option", labels, fullDetails ?? descriptions, disabledReasons: disabledReasons);
        }

        if (!string.IsNullOrWhiteSpace(title))
        {
            AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(title)}[/]");
        }

        var tableTop = Console.CursorTop;
        var windowHeight = GetConsoleWindowHeight();
        if (tableTop > windowHeight - 8)
        {
            AnsiConsole.Clear();
            if (!string.IsNullOrWhiteSpace(title))
            {
                AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(title)}[/]");
            }

            tableTop = Console.CursorTop;
            windowHeight = GetConsoleWindowHeight();
        }

        var details = fullDetails ?? descriptions;
        var hasDetails = details.Any(d => !string.IsNullOrWhiteSpace(d));
        // 3 border/header lines + 1 bottom border + 1 hint line = 5 overhead lines
        var availableLines = Math.Max(4, windowHeight - tableTop - 5);
        var minDetailLines = hasDetails ? Math.Min(6, Math.Max(2, availableLines / 3)) : 0;
        var visibleCount = Math.Min(labels.Count, Math.Max(1, availableLines - minDetailLines));
        var detailLines = hasDetails ? Math.Max(2, availableLines - visibleCount) : 0;
        var state = new ChoiceSelection(labels.Count);
        var detailScroll = 0;
        if (IsDisabled(state.SelectedIndex))
        {
            for (var i = 0; i < labels.Count; i++)
            {
                if (IsDisabled(i))
                {
                    continue;
                }

                state.MoveFirst();
                for (var step = 0; step < i; step++)
                {
                    state.MoveNext();
                }

                break;
            }
        }

        string GetDisabledReason(int idx)
            => disabledReasons is not null && disabledReasons.TryGetValue(idx, out var reason) ? reason : "unavailable";

        void SkipDisabled()
        {
            if (!IsDisabled(state.SelectedIndex))
            {
                return;
            }

            for (var tries = 0; tries < labels.Count; tries++)
            {
                state.MoveNext();
                if (!IsDisabled(state.SelectedIndex))
                {
                    return;
                }
            }
        }

        void SkipDisabledBackward()
        {
            if (!IsDisabled(state.SelectedIndex))
            {
                return;
            }

            for (var tries = 0; tries < labels.Count; tries++)
            {
                state.MovePrevious();
                if (!IsDisabled(state.SelectedIndex))
                {
                    return;
                }
            }
        }

        var hiddenCursor = false;
        try
        {
            Console.CursorVisible = false;
            hiddenCursor = true;
        }
        catch (IOException)
        {
        }

        try
        {
            while (true)
            {
                var width = GetConsoleWidth();
                var numColWidth = Math.Max(4, labels.Count.ToString(CultureInfo.InvariantCulture).Length + 2);
                var maxLabelLen = labels.Max(l => l.Length);
                var labelColWidth = Math.Clamp(maxLabelLen + 2, 12, Math.Max(12, Math.Min(32, width / 3)));
                var descColWidth = Math.Max(10, width - numColWidth - labelColWidth - 4);
                var totalWidth = numColWidth + labelColWidth + descColWidth + 4;
                if (totalWidth > width)
                {
                    descColWidth = Math.Max(4, descColWidth - (totalWidth - width));
                }

                var topBorder = $"┌{new string('─', numColWidth)}┬{new string('─', labelColWidth)}┬{new string('─', descColWidth)}┐";
                var headerRow = $"│{FitCell(" #", numColWidth)}│{FitCell(" Option", labelColWidth)}│{FitCell(" Description", descColWidth)}│";
                var midBorder = $"├{new string('─', numColWidth)}┼{new string('─', labelColWidth)}┼{new string('─', descColWidth)}┤";
                var botBorder = $"└{new string('─', numColWidth)}┴{new string('─', labelColWidth)}┴{new string('─', descColWidth)}┘";

                Console.SetCursorPosition(0, tableTop);
                Console.Write(FitLine(topBorder, width));
                Console.SetCursorPosition(0, tableTop + 1);
                Console.Write(FitLine(headerRow, width));
                Console.SetCursorPosition(0, tableTop + 2);
                Console.Write(FitLine(midBorder, width));

                var windowStart = visibleCount >= labels.Count
                    ? 0
                    : Math.Clamp(state.SelectedIndex - (visibleCount / 2), 0, labels.Count - visibleCount);

                for (var row = 0; row < visibleCount; row++)
                {
                    var idx = windowStart + row;
                    var disabled = IsDisabled(idx);
                    var selected = idx == state.SelectedIndex && !disabled;
                    var numText = selected
                        ? $">{(idx + 1).ToString(CultureInfo.InvariantCulture).PadLeft(numColWidth - 2)} "
                        : $" {(idx + 1).ToString(CultureInfo.InvariantCulture).PadLeft(numColWidth - 2)} ";
                    var labelText = disabled ? $"{labels[idx]} ({GetDisabledReason(idx)})" : labels[idx];
                    var singleLineDesc = (idx < descriptions.Count ? descriptions[idx] : string.Empty)
                        .Replace("\r\n", " ")
                        .Replace("\n", " ");
                    var line = $"│{FitCell(numText, numColWidth)}│{FitCell(" " + labelText, labelColWidth)}│{FitCell(" " + singleLineDesc, descColWidth)}│";
                    Console.SetCursorPosition(0, tableTop + 3 + row);
                    if (selected)
                    {
                        Console.BackgroundColor = ConsoleColor.DarkYellow;
                        Console.ForegroundColor = ConsoleColor.Black;
                        Console.Write(FitLine(line, width));
                        Console.ResetColor();
                    }
                    else if (disabled)
                    {
                        Console.ForegroundColor = TuiTheme.HighContrastActive ? ConsoleColor.White : ConsoleColor.DarkGray;
                        Console.Write(FitLine(line, width));
                        Console.ResetColor();
                    }
                    else
                    {
                        Console.Write(FitLine(line, width));
                    }
                }

                var botRow = tableTop + 3 + visibleCount;
                Console.SetCursorPosition(0, botRow);
                Console.Write(FitLine(botBorder, width));

                var detailTop = botRow + 1;
                var detailOverflows = false;
                var maxDetailScroll = 0;
                if (detailLines > 0)
                {
                    var detailText = state.SelectedIndex < details.Count ? details[state.SelectedIndex] : string.Empty;
                    var wrapped = WrapText(detailText, Math.Max(1, width - 2));
                    detailOverflows = wrapped.Count > detailLines;
                    maxDetailScroll = Math.Max(0, wrapped.Count - detailLines);
                    detailScroll = Math.Clamp(detailScroll, 0, maxDetailScroll);
                    for (var row = 0; row < detailLines; row++)
                    {
                        var lineIndex = detailScroll + row;
                        var text = lineIndex < wrapped.Count ? " " + wrapped[lineIndex] : string.Empty;
                        Console.SetCursorPosition(0, detailTop + row);
                        Console.ForegroundColor = TuiTheme.HighContrastActive ? ConsoleColor.White : ConsoleColor.Gray;
                        Console.Write(FitLine(text, width));
                        Console.ResetColor();
                    }
                }

                var hintTop = detailTop + detailLines;
                var descScrollHint = detailOverflows ? ", PgUp/PgDn scroll desc" : string.Empty;
                var hint = $"Select 1-{labels.Count} (Up/Down + Enter, type #{descScrollHint}{(allowEscape ? ", Esc back" : string.Empty)}): {state.DigitBuffer}";
                if (visibleCount < labels.Count)
                {
                    hint += $" [{state.SelectedIndex + 1}/{labels.Count}]";
                }

                Console.SetCursorPosition(0, hintTop);
                Console.Write(FitLine(hint, width));

                var key = Console.ReadKey(intercept: true);
                var prevIndex = state.SelectedIndex;
                switch (key.Key)
                {
                    case ConsoleKey.UpArrow:
                        state.MovePrevious();
                        SkipDisabledBackward();
                        break;
                    case ConsoleKey.DownArrow:
                        state.MoveNext();
                        SkipDisabled();
                        break;
                    case ConsoleKey.Home:
                        state.MoveFirst();
                        SkipDisabled();
                        break;
                    case ConsoleKey.End:
                        state.MoveLast();
                        SkipDisabledBackward();
                        break;
                    case ConsoleKey.PageUp:
                        detailScroll = Math.Max(0, detailScroll - Math.Max(1, detailLines - 1));
                        break;
                    case ConsoleKey.PageDown:
                        detailScroll = Math.Min(maxDetailScroll, detailScroll + Math.Max(1, detailLines - 1));
                        break;
                    case ConsoleKey.Backspace:
                        state.Backspace();
                        break;
                    case ConsoleKey.Escape when allowEscape:
                        Console.SetCursorPosition(0, hintTop);
                        Console.Write(new string(' ', width));
                        Console.SetCursorPosition(0, hintTop);
                        return -1;
                    case ConsoleKey.Enter:
                        if (IsDisabled(state.SelectedIndex))
                        {
                            break;
                        }

                        Console.SetCursorPosition(0, hintTop);
                        Console.Write(new string(' ', width));
                        Console.SetCursorPosition(0, hintTop);
                        return state.SelectedIndex;
                    default:
                        if (key.KeyChar is >= '0' and <= '9')
                        {
                            state.AppendDigit(key.KeyChar);
                            SkipDisabled();
                        }

                        break;
                }

                if (state.SelectedIndex != prevIndex)
                {
                    detailScroll = 0;
                }
            }
        }
        finally
        {
            Console.ResetColor();
            if (hiddenCursor)
            {
                try
                {
                    Console.CursorVisible = true;
                }
                catch (IOException)
                {
                }
            }
        }
    }

    private static IReadOnlyList<int>? ChooseMultiTableIndices(
        string? title,
        IReadOnlyList<string> labels,
        IReadOnlyList<string> descriptions,
        IReadOnlyList<string>? fullDetails,
        int minCount,
        int maxCount,
        bool allowEscape = false,
        ICollection<string>? issuedCommands = null,
        IReadOnlyCollection<int>? initialSelection = null)
    {
        if (labels.Count == 0)
        {
            return Array.Empty<int>();
        }

        if (!string.IsNullOrWhiteSpace(title))
        {
            AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(title)}[/]");
        }

        var tableTop = Console.CursorTop;
        var windowHeight = GetConsoleWindowHeight();
        if (tableTop > windowHeight - 8)
        {
            AnsiConsole.Clear();
            if (!string.IsNullOrWhiteSpace(title))
            {
                AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(title)}[/]");
            }

            tableTop = Console.CursorTop;
            windowHeight = GetConsoleWindowHeight();
        }

        var details = fullDetails ?? descriptions;
        var hasDetails = details.Any(d => !string.IsNullOrWhiteSpace(d));
        var availableLines = Math.Max(4, windowHeight - tableTop - 5);
        var minDetailLines = hasDetails ? Math.Min(6, Math.Max(2, availableLines / 3)) : 0;
        var visibleCount = Math.Min(labels.Count, Math.Max(1, availableLines - minDetailLines));
        var detailLines = hasDetails ? Math.Max(2, availableLines - visibleCount) : 0;
        var state = new ChoiceSelection(labels.Count);
        var selectedSet = initialSelection is null ? new HashSet<int>() : new HashSet<int>(initialSelection);
        string? statusError = null;
        var detailScroll = 0;

        var hiddenCursor = false;
        try
        {
            Console.CursorVisible = false;
            hiddenCursor = true;
        }
        catch (IOException)
        {
        }

        try
        {
            while (true)
            {
                var width = GetConsoleWidth();
                var numColWidth = Math.Max(8, labels.Count.ToString(CultureInfo.InvariantCulture).Length + 6);
                var maxLabelLen = labels.Max(l => l.Length);
                var labelColWidth = Math.Clamp(maxLabelLen + 2, 12, Math.Max(12, Math.Min(32, width / 3)));
                var descColWidth = Math.Max(10, width - numColWidth - labelColWidth - 4);
                var totalWidth = numColWidth + labelColWidth + descColWidth + 4;
                if (totalWidth > width)
                {
                    descColWidth = Math.Max(4, descColWidth - (totalWidth - width));
                }

                var topBorder = $"┌{new string('─', numColWidth)}┬{new string('─', labelColWidth)}┬{new string('─', descColWidth)}┐";
                var headerRow = $"│{FitCell(" Pick", numColWidth)}│{FitCell(" Option", labelColWidth)}│{FitCell(" Description", descColWidth)}│";
                var midBorder = $"├{new string('─', numColWidth)}┼{new string('─', labelColWidth)}┼{new string('─', descColWidth)}┤";
                var botBorder = $"└{new string('─', numColWidth)}┴{new string('─', labelColWidth)}┴{new string('─', descColWidth)}┘";

                Console.SetCursorPosition(0, tableTop);
                Console.Write(FitLine(topBorder, width));
                Console.SetCursorPosition(0, tableTop + 1);
                Console.Write(FitLine(headerRow, width));
                Console.SetCursorPosition(0, tableTop + 2);
                Console.Write(FitLine(midBorder, width));

                var windowStart = visibleCount >= labels.Count
                    ? 0
                    : Math.Clamp(state.SelectedIndex - (visibleCount / 2), 0, labels.Count - visibleCount);

                for (var row = 0; row < visibleCount; row++)
                {
                    var idx = windowStart + row;
                    var highlighted = idx == state.SelectedIndex;
                    var picked = selectedSet.Contains(idx);
                    var marker = highlighted ? ">" : " ";
                    var box = picked ? "[x]" : "[ ]";
                    var numText = $"{marker}{box}{(idx + 1).ToString(CultureInfo.InvariantCulture).PadLeft(numColWidth - 5)} ";
                    var singleLineDesc = (idx < descriptions.Count ? descriptions[idx] : string.Empty)
                        .Replace("\r\n", " ")
                        .Replace("\n", " ");
                    var line = $"│{FitCell(numText, numColWidth)}│{FitCell(" " + labels[idx], labelColWidth)}│{FitCell(" " + singleLineDesc, descColWidth)}│";
                    Console.SetCursorPosition(0, tableTop + 3 + row);
                    if (highlighted)
                    {
                        Console.BackgroundColor = ConsoleColor.DarkYellow;
                        Console.ForegroundColor = ConsoleColor.Black;
                        Console.Write(FitLine(line, width));
                        Console.ResetColor();
                    }
                    else if (picked)
                    {
                        Console.ForegroundColor = ConsoleColor.Green;
                        Console.Write(FitLine(line, width));
                        Console.ResetColor();
                    }
                    else
                    {
                        Console.Write(FitLine(line, width));
                    }
                }

                var botRow = tableTop + 3 + visibleCount;
                Console.SetCursorPosition(0, botRow);
                Console.Write(FitLine(botBorder, width));

                var detailTop = botRow + 1;
                var detailOverflows = false;
                var maxDetailScroll = 0;
                if (detailLines > 0)
                {
                    var detailText = state.SelectedIndex < details.Count ? details[state.SelectedIndex] : string.Empty;
                    var wrapped = WrapText(detailText, Math.Max(1, width - 2));
                    detailOverflows = wrapped.Count > detailLines;
                    maxDetailScroll = Math.Max(0, wrapped.Count - detailLines);
                    detailScroll = Math.Clamp(detailScroll, 0, maxDetailScroll);
                    for (var row = 0; row < detailLines; row++)
                    {
                        var lineIndex = detailScroll + row;
                        var text = lineIndex < wrapped.Count ? " " + wrapped[lineIndex] : string.Empty;
                        Console.SetCursorPosition(0, detailTop + row);
                        Console.ForegroundColor = TuiTheme.HighContrastActive ? ConsoleColor.White : ConsoleColor.Gray;
                        Console.Write(FitLine(text, width));
                        Console.ResetColor();
                    }
                }

                var hintTop = detailTop + detailLines;
                var rangeText = minCount == maxCount
                    ? $"{selectedSet.Count}/{minCount}"
                    : minCount == 0
                        ? $"{selectedSet.Count}/{maxCount}"
                        : $"{selectedSet.Count} (need {minCount}-{maxCount})";
                var descScrollHint = detailOverflows ? ", PgUp/PgDn scroll desc" : string.Empty;
                var escHint = allowEscape ? ", Esc back" : string.Empty;
                var commandHint = issuedCommands is not null ? ", /back, /cancel" : string.Empty;
                var hint = statusError is not null
                    ? $"{statusError}  [Selected: {rangeText}]"
                    : $"Selected: {rangeText} - Up/Down move, Space toggle, Enter confirm{descScrollHint}{escHint}{commandHint}";
                if (visibleCount < labels.Count)
                {
                    hint += $" [{state.SelectedIndex + 1}/{labels.Count}]";
                }

                Console.SetCursorPosition(0, hintTop);
                if (statusError is not null)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.Write(FitLine(hint, width));
                    Console.ResetColor();
                }
                else
                {
                    Console.Write(FitLine(hint, width));
                }

                var key = Console.ReadKey(intercept: true);
                var prevIndex = state.SelectedIndex;
                statusError = null;
                if (issuedCommands is not null && key.KeyChar == '/')
                {
                    var command = ReadSlashCommand(hintTop, width);
                    if (string.Equals(command, "/cancel", StringComparison.OrdinalIgnoreCase))
                    {
                        issuedCommands.Add("cancel");
                        return null;
                    }

                    if (string.Equals(command, "/back", StringComparison.OrdinalIgnoreCase))
                    {
                        issuedCommands.Add("back");
                        return null;
                    }

                    continue;
                }

                switch (key.Key)
                {
                    case ConsoleKey.UpArrow:
                        state.MovePrevious();
                        break;
                    case ConsoleKey.DownArrow:
                        state.MoveNext();
                        break;
                    case ConsoleKey.Home:
                        state.MoveFirst();
                        break;
                    case ConsoleKey.End:
                        state.MoveLast();
                        break;
                    case ConsoleKey.PageUp:
                        detailScroll = Math.Max(0, detailScroll - Math.Max(1, detailLines - 1));
                        break;
                    case ConsoleKey.PageDown:
                        detailScroll = Math.Min(maxDetailScroll, detailScroll + Math.Max(1, detailLines - 1));
                        break;
                    case ConsoleKey.Escape when allowEscape:
                        Console.SetCursorPosition(0, hintTop);
                        Console.Write(new string(' ', width));
                        Console.SetCursorPosition(0, hintTop);
                        return null;
                    case ConsoleKey.Spacebar:
                        if (!selectedSet.Remove(state.SelectedIndex))
                        {
                            if (selectedSet.Count < maxCount)
                            {
                                selectedSet.Add(state.SelectedIndex);
                            }
                            else
                            {
                                statusError = $"You can select at most {maxCount}. Uncheck one first.";
                            }
                        }

                        break;
                    case ConsoleKey.Enter:
                        if (selectedSet.Count < minCount)
                        {
                            var remaining = minCount - selectedSet.Count;
                            statusError = $"Press Space to select {remaining} more option{(remaining == 1 ? string.Empty : "s")} before pressing Enter.";
                            break;
                        }

                        Console.SetCursorPosition(0, hintTop);
                        Console.Write(new string(' ', width));
                        Console.SetCursorPosition(0, hintTop);
                        return selectedSet.OrderBy(i => i).ToArray();
                    default:
                        if (key.KeyChar is >= '0' and <= '9')
                        {
                            state.AppendDigit(key.KeyChar);
                        }

                        break;
                }

                if (state.SelectedIndex != prevIndex)
                {
                    detailScroll = 0;
                }
            }
        }
        finally
        {
            Console.ResetColor();
            if (hiddenCursor)
            {
                try
                {
                    Console.CursorVisible = true;
                }
                catch (IOException)
                {
                }
            }
        }
    }

    private static string ReadSlashCommand(int hintTop, int width)
    {
        var builder = new StringBuilder("/");
        Console.SetCursorPosition(0, hintTop);
        Console.Write(FitLine("Command: / (Enter to run, Esc to cancel)", width));
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                return builder.ToString().Trim();
            }

            if (key.Key == ConsoleKey.Escape)
            {
                return string.Empty;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (builder.Length > 1)
                {
                    builder.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar) && builder.Length < 24)
            {
                builder.Append(key.KeyChar);
            }

            Console.SetCursorPosition(0, hintTop);
            Console.Write(FitLine($"Command: {builder} (Enter to run, Esc to cancel)", width));
        }
    }

    private static string FitCell(string text, int width)
    {
        if (width <= 0)
        {
            return string.Empty;
        }

        if (text.Length > width)
        {
            if (width == 1)
            {
                return text[..1];
            }

            var cut = width - 1;
            return text[..cut] + "…";
        }

        return text.PadRight(width);
    }

    private static int ChooseIndexInteractive(
        string title,
        IReadOnlyList<string> choices,
        IReadOnlyList<string>? details,
        bool allowEscape,
        IReadOnlySet<int>? disabledIndices = null,
        IReadOnlyDictionary<int, string>? disabledReasons = null)
    {
        if (!string.IsNullOrWhiteSpace(title))
        {
            AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(title)}[/]");
        }

        var listTop = Console.CursorTop;
        var state = new ChoiceSelection(choices.Count);
        bool IsDisabled(int idx) => disabledIndices?.Contains(idx) == true || disabledReasons?.ContainsKey(idx) == true;
        string GetDisabledLabel(int idx)
            => disabledReasons is not null && disabledReasons.TryGetValue(idx, out var reason) ? reason : "connect first";
        if (IsDisabled(state.SelectedIndex))
        {
            for (var i = 0; i < choices.Count; i++)
            {
                if (!IsDisabled(i))
                {
                    state.MoveFirst();
                    for (var step = 0; step < i; step++)
                    {
                        state.MoveNext();
                    }

                    break;
                }
            }
        }
        var windowHeight = GetConsoleWindowHeight();
        if (listTop > windowHeight - 4)
        {
            AnsiConsole.Clear();
            if (!string.IsNullOrWhiteSpace(title))
            {
                AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(title)}[/]");
            }

            listTop = Console.CursorTop;
            windowHeight = GetConsoleWindowHeight();
        }

        var hasDetails = details is not null && details.Any(d => !string.IsNullOrWhiteSpace(d));
        var contentRows = Math.Max(2, windowHeight - listTop - 2);
        int visibleCount;
        int detailLineCount;
        if (hasDetails)
        {
            visibleCount = Math.Min(choices.Count, Math.Max(1, contentRows / 2));
            detailLineCount = Math.Max(1, contentRows - visibleCount);
        }
        else
        {
            visibleCount = Math.Min(choices.Count, Math.Max(1, contentRows));
            detailLineCount = 0;
        }

        var detailTop = listTop + visibleCount;
        var hintTop = detailTop + detailLineCount;
        var hiddenCursor = false;
        try
        {
            Console.CursorVisible = false;
            hiddenCursor = true;
        }
        catch (IOException)
        {
        }

        try
        {
            while (true)
            {
                var windowStart = visibleCount >= choices.Count
                    ? 0
                    : Math.Clamp(state.SelectedIndex - (visibleCount / 2), 0, choices.Count - visibleCount);
                var width = GetConsoleWidth();
                for (var row = 0; row < visibleCount; row++)
                {
                    var choiceIndex = windowStart + row;
                    var disabled = IsDisabled(choiceIndex);
                    var selected = choiceIndex == state.SelectedIndex && !disabled;
                    var prefix = selected ? "> " : "  ";
                    var labelText = disabled ? $"{choices[choiceIndex]} ({GetDisabledLabel(choiceIndex)})" : choices[choiceIndex];
                    var line = FitLine($"{prefix}{choiceIndex + 1}. {labelText}", width);
                    Console.SetCursorPosition(0, listTop + row);
                    if (selected)
                    {
                        Console.BackgroundColor = ConsoleColor.DarkYellow;
                        Console.ForegroundColor = ConsoleColor.Black;
                        Console.Write(line);
                        Console.ResetColor();
                    }
                    else if (disabled)
                    {
                        Console.ForegroundColor = TuiTheme.HighContrastActive ? ConsoleColor.White : ConsoleColor.DarkGray;
                        Console.Write(line);
                        Console.ResetColor();
                    }
                    else
                    {
                        Console.Write(line);
                    }
                }

                if (hasDetails)
                {
                    Console.SetCursorPosition(0, detailTop);
                    Console.Write(new string('-', width));
                    var bodyHeight = Math.Max(0, detailLineCount - 1);
                    var wrapped = WrapText(details![state.SelectedIndex] ?? string.Empty, Math.Max(1, width - 2));
                    for (var row = 0; row < bodyHeight; row++)
                    {
                        var text = row < wrapped.Count ? " " + wrapped[row] : string.Empty;
                        if (row == bodyHeight - 1 && wrapped.Count > bodyHeight && bodyHeight > 0)
                        {
                            text = " ... (more below)";
                        }

                        Console.SetCursorPosition(0, detailTop + 1 + row);
                        Console.ForegroundColor = TuiTheme.HighContrastActive ? ConsoleColor.White : ConsoleColor.Gray;
                        Console.Write(FitLine(text, width));
                        Console.ResetColor();
                    }
                }

                var hint = $"Select 1-{choices.Count} (Up/Down then Enter, or type number{(allowEscape ? ", Esc back" : string.Empty)}): {state.DigitBuffer}";
                if (visibleCount < choices.Count)
                {
                    hint += $" [{state.SelectedIndex + 1}/{choices.Count}]";
                }

                hint = FitLine(hint, width);
                Console.SetCursorPosition(0, hintTop);
                Console.Write(hint);
                var key = Console.ReadKey(intercept: true);
                switch (key.Key)
                {
                    case ConsoleKey.UpArrow:
                        for (var tries = 0; tries < choices.Count; tries++)
                        {
                            state.MovePrevious();
                            if (!IsDisabled(state.SelectedIndex))
                            {
                                break;
                            }
                        }

                        break;
                    case ConsoleKey.DownArrow:
                        for (var tries = 0; tries < choices.Count; tries++)
                        {
                            state.MoveNext();
                            if (!IsDisabled(state.SelectedIndex))
                            {
                                break;
                            }
                        }

                        break;
                    case ConsoleKey.Home:
                        state.MoveFirst();
                        for (var tries = 0; tries < choices.Count && IsDisabled(state.SelectedIndex); tries++)
                        {
                            state.MoveNext();
                        }

                        break;
                    case ConsoleKey.End:
                        state.MoveLast();
                        for (var tries = 0; tries < choices.Count && IsDisabled(state.SelectedIndex); tries++)
                        {
                            state.MovePrevious();
                        }

                        break;
                    case ConsoleKey.Backspace:
                        state.Backspace();
                        break;
                    case ConsoleKey.Escape when allowEscape:
                        Console.SetCursorPosition(0, hintTop);
                        Console.Write(new string(' ', width));
                        Console.SetCursorPosition(0, hintTop);
                        return -1;
                    case ConsoleKey.Enter:
                        if (IsDisabled(state.SelectedIndex))
                        {
                            break;
                        }

                        Console.SetCursorPosition(0, hintTop);
                        Console.Write(new string(' ', width));
                        Console.SetCursorPosition(0, hintTop);
                        return state.SelectedIndex;
                    default:
                        if (key.KeyChar is >= '0' and <= '9')
                        {
                            var before = state.SelectedIndex;
                            state.AppendDigit(key.KeyChar);
                            if (IsDisabled(state.SelectedIndex))
                            {
                                state.MoveFirst();
                                for (var step = 0; step < before; step++)
                                {
                                    state.MoveNext();
                                }
                            }
                        }

                        break;
                }
            }
        }
        finally
        {
            Console.ResetColor();
            if (hiddenCursor)
            {
                try
                {
                    Console.CursorVisible = true;
                }
                catch (IOException)
                {
                }
            }
        }
    }

    private static string FitLine(string text, int width)
    {
        if (text.Length > width)
        {
            if (width <= 1)
            {
                return text[..width];
            }

            var cut = width - 1;
            return text[..cut] + "…";
        }

        return text.PadRight(width);
    }

    private static List<string> WrapText(string text, int width)
    {
        var lines = new List<string>();
        if (string.IsNullOrWhiteSpace(text) || width <= 0)
        {
            return lines;
        }

        foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(paragraph))
            {
                lines.Add(string.Empty);
                continue;
            }

            var current = new System.Text.StringBuilder();
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var remaining = word;
                while (remaining.Length > width)
                {
                    if (current.Length > 0)
                    {
                        lines.Add(current.ToString());
                        current.Clear();
                    }

                    lines.Add(remaining[..width]);
                    remaining = remaining[width..];
                }

                if (remaining.Length == 0)
                {
                    continue;
                }

                if (current.Length == 0)
                {
                    current.Append(remaining);
                }
                else if (current.Length + 1 + remaining.Length <= width)
                {
                    current.Append(' ');
                    current.Append(remaining);
                }
                else
                {
                    lines.Add(current.ToString());
                    current.Clear();
                    current.Append(remaining);
                }
            }

            if (current.Length > 0)
            {
                lines.Add(current.ToString());
            }
        }

        return lines;
    }

    private static int GetConsoleWidth()
    {
        try
        {
            return Math.Max(20, Console.WindowWidth - 1);
        }
        catch (IOException)
        {
            return 80;
        }
    }

    private static int GetConsoleWindowHeight()
    {
        try
        {
            return Math.Max(4, Console.WindowHeight);
        }
        catch (IOException)
        {
            return 25;
        }
    }

    private static string AskText(string prompt, string? defaultValue = null, bool secret = false)
    {
        Console.Write(defaultValue is null ? $"{prompt} " : $"{prompt} [{defaultValue}]: ");
        if (secret && !Console.IsInputRedirected)
        {
            var builder = new System.Text.StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    break;
                }

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (builder.Length > 0)
                    {
                        builder.Length--;
                    }

                    continue;
                }

                if (!char.IsControl(key.KeyChar))
                {
                    builder.Append(key.KeyChar);
                }
            }

            return builder.ToString();
        }

        var raw = Console.ReadLine();
        return string.IsNullOrWhiteSpace(raw) && defaultValue is not null ? defaultValue : raw ?? string.Empty;
    }

    internal static int AskInt(string prompt, int defaultValue, int min = int.MinValue, int max = int.MaxValue)
    {
        while (true)
        {
            var safeDefault = Math.Clamp(defaultValue, min, max);
            var raw = AskText(prompt, safeDefault.ToString(CultureInfo.InvariantCulture));
            if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                var message = min != int.MinValue && max != int.MaxValue
                    ? $"Enter a whole number between {min} and {max}."
                    : "Enter a whole number.";
                AnsiConsole.MarkupLine($"[red]{message}[/]");
                continue;
            }

            if (value < min || value > max)
            {
                AnsiConsole.MarkupLine($"[red]Enter a number between {min} and {max}.[/]");
                continue;
            }

            return value;
        }
    }

    private static bool Confirm(string prompt)
    {
        var raw = AskText($"{prompt} (y/N)", "n");
        return raw.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase);
    }
}

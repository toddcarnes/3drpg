// <copyright file="TcpGameServer.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Engine.Protocol;

/// <summary>
/// Length-prefixed MessagePack TCP game server dispatching typed requests through GameServerRuntime.
/// </summary>
public sealed class TcpGameServer : IAsyncDisposable
{
    private static readonly string ServerVersion = ProtocolAppVersion.Get(typeof(TcpGameServer).Assembly);
    private readonly GameServerRuntime runtime;
    private readonly ServerOptions options;
    private readonly ConcurrentDictionary<int, ClientConnection> clients = new();
    private TcpListener? listener;
    private CancellationTokenSource? cts;
    private Task? acceptTask;
    private Task? idleMonitorTask;
    private int nextClientId;
    private bool started;
    private bool hasHadClient;
    private long lastClientDisconnectedTicks;

    /// <summary>Raised when the server's idle shutdown timeout elapses after the last client disconnects.</summary>
    public event Action? IdleShutdownTriggered;

    /// <summary>
    /// Initializes a new instance of the <see cref="TcpGameServer"/> class.
    /// </summary>
    /// <param name="runtime">Server runtime handling requests.</param>
    /// <param name="options">Server options (port/bind address).</param>
    public TcpGameServer(GameServerRuntime runtime, ServerOptions options)
    {
        this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        if (this.options.HandshakeTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "HandshakeTimeout must be positive.");
        }

        if (this.options.HandshakeMaxFrameBytes <= 0 || this.options.HandshakeMaxFrameBytes > HandshakeProtocol.MaxFrameBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                $"HandshakeMaxFrameBytes must be between 1 and {HandshakeProtocol.MaxFrameBytes}.");
        }

        if (this.options.MaxFrameBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "MaxFrameBytes must be positive.");
        }

        this.runtime.SessionEventProduced += this.OnSessionEventProduced;
        this.runtime.LobbyStateChanged += this.OnLobbyStateChanged;
    }

    /// <summary>Gets bound port after startup.</summary>
    public int Port { get; private set; }

    /// <summary>Gets whether the server is running.</summary>
    public bool IsRunning => this.started;

    /// <summary>
    /// Starts listening for TCP connections.
    /// </summary>
    /// <param name="cancellationToken">Optional external cancellation token.</param>
    /// <returns>Bound port.</returns>
    public Task<int> StartAsync(CancellationToken cancellationToken = default)
    {
        if (this.started)
        {
            throw new InvalidOperationException("Server is already started.");
        }

        var address = ParseBindAddress(this.options);
        this.listener = new TcpListener(address, this.options.Port);
        this.listener.Start();
        this.Port = ((IPEndPoint)this.listener.LocalEndpoint).Port;
        this.cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        this.started = true;
        this.acceptTask = this.AcceptLoopAsync(this.cts.Token);
        if (this.options.IdleShutdownTimeout > TimeSpan.Zero)
        {
            this.idleMonitorTask = this.IdleMonitorLoopAsync(this.cts.Token);
        }

        return Task.FromResult(this.Port);
    }

    /// <summary>
    /// Stops listening and closes active client connections.
    /// </summary>
    /// <returns>A task representing shutdown.</returns>
    public async Task StopAsync()
    {
        if (!this.started)
        {
            return;
        }

        this.started = false;
        this.cts?.Cancel();
        try
        {
            this.listener?.Stop();
        }
        catch (SocketException)
        {
        }

        foreach (var connection in this.clients.Values)
        {
            try
            {
                connection.Client.Close();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        if (this.acceptTask is not null)
        {
            try
            {
                await this.acceptTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        if (this.idleMonitorTask is not null)
        {
            try
            {
                await this.idleMonitorTask;
            }
            catch (OperationCanceledException)
            {
            }
        }

        foreach (var session in this.runtime.Sessions.Values)
        {
            await session.ShutdownAsync();
        }

        this.runtime.SessionEventProduced -= this.OnSessionEventProduced;
        this.runtime.LobbyStateChanged -= this.OnLobbyStateChanged;
        this.cts?.Dispose();
        this.cts = null;
        this.listener = null;
        this.acceptTask = null;
        this.idleMonitorTask = null;
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await this.StopAsync();
    }

    private static IPAddress ParseBindAddress(ServerOptions options)
        => IPAddress.TryParse(options.BindAddress, out var parsed) ? parsed : IPAddress.Loopback;

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await this.listener!.AcceptTcpClientAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                continue;
            }

            var clientId = Interlocked.Increment(ref this.nextClientId);
            var connection = new ClientConnection(clientId, client, client.GetStream());
            this.clients[clientId] = connection;
            this.hasHadClient = true;
            Interlocked.Exchange(ref this.lastClientDisconnectedTicks, 0);
            _ = Task.Run(async () =>
            {
                try
                {
                    await this.HandleClientAsync(connection, cancellationToken);
                }
                finally
                {
                    this.clients.TryRemove(clientId, out _);
                    if (connection.PlayerId is { } disconnectedPlayerId)
                    {
                        this.runtime.NotifyPlayerDisconnected(disconnectedPlayerId);
                        try
                        {
                            await this.runtime.FlushAutosaveForPlayerAsync(disconnectedPlayerId, CancellationToken.None);
                        }
                        catch (Exception)
                        {
                        }

                        var disc = this.runtime.Lobbies.DisconnectMember(disconnectedPlayerId);
                        if (disc.Success && disc.Lobby is not null)
                        {
                            foreach (var member in disc.Lobby.Members)
                            {
                                var tailored = this.runtime.GetLobbyStateForPlayer(disc.Lobby.LobbyId, member.PlayerId);
                                if (tailored is not null)
                                {
                                    var payload = ProtocolPacketCodec.Pack(new LobbyStateUpdatedEvent { Lobby = tailored }, Guid.Empty);
                                    await this.PushToPlayersAsync(new[] { member.PlayerId }, clientId, payload, CancellationToken.None);
                                }
                            }
                        }
                    }

                    if (this.clients.IsEmpty)
                    {
                        Interlocked.Exchange(ref this.lastClientDisconnectedTicks, DateTime.UtcNow.Ticks);
                    }

                    connection.Dispose();
                }
            });
        }
    }

    private async Task IdleMonitorLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(500, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            var expiredEvents = this.runtime.Lobbies.ExpireDisconnectedMembers();
            foreach (var expired in expiredEvents)
            {
                this.runtime.NotifyLobbyMemberExpired(expired.LobbyId, expired.PlayerId);
                if (expired.Lobby is not null)
                {
                    foreach (var member in expired.Lobby.Members)
                    {
                        var tailored = this.runtime.GetLobbyStateForPlayer(expired.Lobby.LobbyId, member.PlayerId);
                        if (tailored is not null)
                        {
                            var payload = ProtocolPacketCodec.Pack(new LobbyStateUpdatedEvent { Lobby = tailored }, Guid.Empty);
                            await this.PushToPlayersAsync(new[] { member.PlayerId }, -1, payload, cancellationToken);
                        }
                    }
                }
            }

            this.runtime.RefreshPresenceStates();

            var lastTicks = Interlocked.Read(ref this.lastClientDisconnectedTicks);
            if (this.hasHadClient &&
                this.clients.IsEmpty &&
                lastTicks > 0 &&
                (DateTime.UtcNow - new DateTime(lastTicks, DateTimeKind.Utc)) >= this.options.IdleShutdownTimeout)
            {
                this.IdleShutdownTriggered?.Invoke();
                break;
            }
        }
    }

    private async Task HandleClientAsync(ClientConnection connection, CancellationToken cancellationToken)
    {
        if (!await this.TryPerformHandshakeAsync(connection, cancellationToken))
        {
            return;
        }

        var stream = connection.Stream;
        while (!cancellationToken.IsCancellationRequested)
        {
            byte[]? frame;
            try
            {
                frame = await MessageFraming.ReadFrameAsync(stream, this.options.MaxFrameBytes, cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or EndOfStreamException or InvalidDataException or OperationCanceledException or ObjectDisposedException)
            {
                break;
            }

            if (frame is null)
            {
                break;
            }

            Guid requestId = Guid.Empty;
            object? requestMessage = null;
            object? response;
            try
            {
                var (id, _, message) = ProtocolPacketCodec.Unpack(frame);
                requestId = id;
                requestMessage = message;
                this.BindPlayerIdFromRequest(connection, message);
                response = await this.runtime.HandleAsync(message, cancellationToken);
                this.BindPlayerIdFromResponse(connection, response);
            }
            catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException)
            {
                response = new LobbyErrorEvent { Code = "bad_message", Message = ex.Message };
            }
            catch (Exception ex)
            {
                response = new LobbyErrorEvent { Code = "server_error", Message = ex.Message };
            }

            if (response is null)
            {
                continue;
            }

            try
            {
                var responseBytes = ProtocolPacketCodec.Pack(response, requestId);
                await connection.SendFrameAsync(responseBytes, cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
                break;
            }

            if (response is ProfileAuthenticatedResponse authenticated)
            {
                await this.NotifyReconnectedPlayerAsync(authenticated.PlayerId, cancellationToken);
            }

            if (requestMessage is not null)
            {
                await this.BroadcastMutationAsync(connection, requestMessage, response, cancellationToken);
            }
        }
    }

    private async Task<bool> TryPerformHandshakeAsync(ClientConnection connection, CancellationToken cancellationToken)
    {
        byte[]? frame;
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(this.options.HandshakeTimeout);
            frame = await MessageFraming.ReadFrameAsync(connection.Stream, this.options.HandshakeMaxFrameBytes, timeoutCts.Token);
        }
        catch (FrameTooLargeException)
        {
            await this.RejectHandshakeAsync(
                connection,
                HandshakeErrorCodes.HandshakeTooLarge,
                FormattableString.Invariant(
                    $"Handshake frame exceeds the {this.options.HandshakeMaxFrameBytes} byte limit."),
                null,
                cancellationToken);
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            await this.RejectHandshakeAsync(
                connection,
                HandshakeErrorCodes.HandshakeTimeout,
                FormattableString.Invariant(
                    $"Protocol handshake timed out after {this.options.HandshakeTimeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)} seconds."),
                null,
                cancellationToken);
            return false;
        }
        catch (EndOfStreamException)
        {
            await this.RejectHandshakeAsync(
                connection,
                HandshakeErrorCodes.MalformedHandshake,
                "Malformed protocol handshake: connection closed mid-frame.",
                null,
                cancellationToken);
            return false;
        }
        catch (InvalidDataException ex)
        {
            await this.RejectHandshakeAsync(
                connection,
                HandshakeErrorCodes.MalformedHandshake,
                "Malformed protocol handshake: " + HandshakeProtocol.SanitizeForLog(ex.Message, 200),
                null,
                cancellationToken);
            return false;
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            return false;
        }

        if (frame is null)
        {
            return false;
        }

        var decoded = HandshakeCodec.Decode(frame);
        switch (decoded.Status)
        {
            case HandshakeDecodeStatus.HandshakeRequired:
                await this.RejectHandshakeAsync(
                    connection,
                    HandshakeErrorCodes.HandshakeRequired,
                    "Protocol handshake required before normal messages.",
                    null,
                    cancellationToken);
                return false;
            case HandshakeDecodeStatus.TooLarge:
                await this.RejectHandshakeAsync(
                    connection,
                    HandshakeErrorCodes.HandshakeTooLarge,
                    "Handshake frame exceeds the configured handshake cap.",
                    null,
                    cancellationToken);
                return false;
            case HandshakeDecodeStatus.UnsupportedBootstrapVersion:
            {
                var receivedBootstrap = decoded.ReceivedBootstrapVersion?.ToString(CultureInfo.InvariantCulture) ?? "unknown";
                await this.RejectHandshakeAsync(
                    connection,
                    HandshakeErrorCodes.UnsupportedBootstrapVersion,
                    $"Unsupported handshake bootstrap version {receivedBootstrap}; this server supports bootstrap version {HandshakeProtocol.BootstrapVersion}. Update the client and server together.",
                    null,
                    cancellationToken);
                return false;
            }

            case HandshakeDecodeStatus.Malformed:
                await this.RejectHandshakeAsync(
                    connection,
                    HandshakeErrorCodes.MalformedHandshake,
                    decoded.Error ?? "Malformed protocol handshake.",
                    null,
                    cancellationToken);
                return false;
            case HandshakeDecodeStatus.Success:
                break;
            default:
                return false;
        }

        if (decoded.Message is not HandshakeHello hello)
        {
            await this.RejectHandshakeAsync(
                connection,
                HandshakeErrorCodes.MalformedHandshake,
                "Expected a client hello handshake.",
                null,
                cancellationToken);
            return false;
        }

        if (hello.ProtocolRevision != ProtocolVersion.Revision)
        {
            var message = FormattableString.Invariant(
                $"Protocol revision mismatch: server supports revision {ProtocolVersion.Revision}, client sent {hello.ProtocolRevision}. Update the client and server together.");
            await this.RejectHandshakeAsync(
                connection,
                HandshakeErrorCodes.ProtocolRevisionMismatch,
                message,
                hello,
                cancellationToken);
            return false;
        }

        if (!string.Equals(hello.SchemaFingerprint, ProtocolVersion.SchemaFingerprint, StringComparison.Ordinal))
        {
            await this.RejectHandshakeAsync(
                connection,
                HandshakeErrorCodes.ProtocolSchemaMismatch,
                "Protocol schema fingerprint mismatch: Update the client and server together.",
                hello,
                cancellationToken);
            return false;
        }

        var welcome = new HandshakeWelcome
        {
            ProtocolRevision = ProtocolVersion.Revision,
            SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ServerVersion = ServerVersion,
            Limits = new Dictionary<string, long>(StringComparer.Ordinal)
            {
                [HandshakeProtocol.MaxFrameBytesLimitKey] = this.options.MaxFrameBytes,
            },
        };
        try
        {
            await connection.SendFrameAsync(HandshakeCodec.Encode(welcome), cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            return false;
        }

        this.WriteLog(
            $"Handshake accepted: remote={HandshakeProtocol.SanitizeForLog(connection.RemoteEndPoint, 96)} " +
            $"protocolRevision={ProtocolVersion.Revision} schemaFingerprint={ProtocolVersion.SchemaFingerprint} " +
            $"clientKind={hello.ClientKind} clientName=\"{HandshakeProtocol.SanitizeForLog(hello.ClientName, HandshakeProtocol.MaxClientNameLength)}\" " +
            $"clientVersion={hello.ClientVersion} serverVersion={ServerVersion}");
        return true;
    }

    private async Task RejectHandshakeAsync(
        ClientConnection connection,
        string code,
        string message,
        HandshakeHello? hello,
        CancellationToken cancellationToken)
    {
        var rejected = new HandshakeRejected
        {
            Code = code,
            Message = message,
            ServerVersion = ServerVersion,
            ExpectedProtocolRevision = ProtocolVersion.Revision,
            ReceivedProtocolRevision = hello?.ProtocolRevision,
            ExpectedSchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ReceivedSchemaFingerprint = hello?.SchemaFingerprint,
        };
        try
        {
            var payload = HandshakeCodec.Encode(rejected);
            using var sendCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            sendCts.CancelAfter(TimeSpan.FromSeconds(2));
            await connection.SendFrameAsync(payload, sendCts.Token);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException or InvalidOperationException or ArgumentException)
        {
        }

        this.LogHandshakeRejected(connection, code, message, hello);
    }

    private void LogHandshakeRejected(ClientConnection connection, string code, string message, HandshakeHello? hello)
    {
        var receivedRevision = hello?.ProtocolRevision.ToString(CultureInfo.InvariantCulture) ?? "unknown";
        var receivedFingerprint = hello?.SchemaFingerprint ?? "unknown";
        this.WriteLog(
            $"Handshake rejected: remote={HandshakeProtocol.SanitizeForLog(connection.RemoteEndPoint, 96)} code={code} " +
            $"expectedProtocolRevision={ProtocolVersion.Revision} receivedProtocolRevision={receivedRevision} " +
            $"expectedSchemaFingerprint={ProtocolVersion.SchemaFingerprint} receivedSchemaFingerprint={receivedFingerprint} " +
            $"clientKind={hello?.ClientKind ?? "unknown"} clientName=\"{HandshakeProtocol.SanitizeForLog(hello?.ClientName, HandshakeProtocol.MaxClientNameLength)}\" " +
            $"clientVersion={hello?.ClientVersion ?? "unknown"} serverVersion={ServerVersion} " +
            $"message=\"{HandshakeProtocol.SanitizeForLog(message, HandshakeProtocol.MaxRejectionMessageLength)}\"");
    }

    private void WriteLog(string message)
    {
        try
        {
            if (this.options.LogMessage is not null)
            {
                this.options.LogMessage(message);
            }
            else
            {
                Console.WriteLine(message);
            }
        }
        catch (Exception)
        {
        }
    }

    private async Task NotifyReconnectedPlayerAsync(Guid playerId, CancellationToken cancellationToken)
    {
        var reconnect = this.runtime.Lobbies.ReconnectMember(playerId);
        if (!reconnect.Success || reconnect.Lobby is null)
        {
            return;
        }

        foreach (var member in reconnect.Lobby.Members)
        {
            var tailored = this.runtime.GetLobbyStateForPlayer(reconnect.Lobby.LobbyId, member.PlayerId);
            if (tailored is null)
            {
                continue;
            }

            var payload = ProtocolPacketCodec.Pack(new LobbyStateUpdatedEvent { Lobby = tailored }, Guid.Empty);
            await this.PushToPlayersAsync(new[] { member.PlayerId }, -1, payload, cancellationToken);
        }
    }

    private void BindPlayerIdFromRequest(ClientConnection connection, object request)
    {
        var playerIdProp = request.GetType().GetProperty("PlayerId");
        if (playerIdProp is not null && playerIdProp.PropertyType == typeof(Guid))
        {
            var value = (Guid)playerIdProp.GetValue(request)!;
            if (value != Guid.Empty)
            {
                this.SetConnectionPlayerId(connection, value);
            }
        }
    }

    private void BindPlayerIdFromResponse(ClientConnection connection, object? response)
    {
        switch (response)
        {
            case CreateProfileResponse created when created.PlayerId != Guid.Empty:
                this.SetConnectionPlayerId(connection, created.PlayerId);
                break;
            case ProfileAuthenticatedResponse authed when authed.PlayerId != Guid.Empty:
                this.SetConnectionPlayerId(connection, authed.PlayerId);
                break;
        }
    }

    private void SetConnectionPlayerId(ClientConnection connection, Guid playerId)
    {
        if (connection.PlayerId == playerId)
        {
            return;
        }

        if (connection.PlayerId is { } previous && previous != Guid.Empty)
        {
            this.runtime.NotifyPlayerDisconnected(previous);
        }

        connection.PlayerId = playerId;
        this.runtime.NotifyPlayerConnected(playerId);
    }

    private async Task BroadcastMutationAsync(
        ClientConnection sender,
        object request,
        object response,
        CancellationToken cancellationToken)
    {
        switch (response)
        {
            case GameActionResponse action when action.Success && action.Snapshot.GameId != Guid.Empty:
            {
                var playerIds = this.runtime.GetSessionPlayerIds(action.Snapshot.GameId);
                await this.PushTailoredSnapshotAsync(
                    playerIds,
                    sender.ClientId,
                    action.Snapshot,
                    cancellationToken);
                break;
            }

            case GameCharacterManagementResponse management when management.Success && management.Snapshot.GameId != Guid.Empty:
            {
                var playerIds = this.runtime.GetSessionPlayerIds(management.Snapshot.GameId);
                await this.PushTailoredSnapshotAsync(
                    playerIds,
                    sender.ClientId,
                    management.Snapshot,
                    cancellationToken);
                break;
            }

            case LobbyStartedEvent started:
            {
                var memberIds = started.Lobby.Members.Select(m => m.PlayerId).ToArray();
                var payload = ProtocolPacketCodec.Pack(started, Guid.Empty);
                await this.PushToPlayersAsync(memberIds, sender.ClientId, payload, cancellationToken);
                break;
            }

            case LobbyStateUpdatedEvent updated when request is not GetLobbyStateRequest:
            {
                foreach (var member in updated.Lobby.Members)
                {
                    var tailored = this.runtime.GetLobbyStateForPlayer(updated.Lobby.LobbyId, member.PlayerId) ?? updated.Lobby;
                    var payload = ProtocolPacketCodec.Pack(new LobbyStateUpdatedEvent { Lobby = tailored }, Guid.Empty);
                    await this.PushToPlayersAsync(new[] { member.PlayerId }, sender.ClientId, payload, cancellationToken);
                }

                break;
            }

            case LobbyChatMessageEvent chat:
            {
                var lobby = this.runtime.Lobbies.GetLobby(chat.LobbyId);
                if (lobby is not null)
                {
                    foreach (var member in lobby.Members)
                    {
                        var tailored = this.runtime.GetLobbyStateForPlayer(chat.LobbyId, member.PlayerId);
                        if (tailored is not null)
                        {
                            var payload = ProtocolPacketCodec.Pack(new LobbyStateUpdatedEvent { Lobby = tailored }, Guid.Empty);
                            await this.PushToPlayersAsync(new[] { member.PlayerId }, sender.ClientId, payload, cancellationToken);
                        }
                    }
                }

                break;
            }

            case GameChatMessageEvent chat when chat.GameId != Guid.Empty:
            {
                var recipients = this.runtime.GetGameChatRecipientIds(chat.GameId, chat);
                foreach (var recipientId in recipients)
                {
                    var tailored = this.runtime.TailorGameChatMessage(chat.GameId, recipientId, chat);
                    var payload = ProtocolPacketCodec.Pack(tailored, Guid.Empty);
                    await this.PushToPlayersAsync(new[] { recipientId }, sender.ClientId, payload, cancellationToken);
                }

                break;
            }

            case LobbyClosedEvent closed:
            {
                var payload = ProtocolPacketCodec.Pack(closed, Guid.Empty);
                await this.PushToAllExceptAsync(sender.ClientId, payload, cancellationToken);
                break;
            }
        }
    }

    private void OnLobbyStateChanged(Guid lobbyId)
    {
        _ = this.PushLobbyStateAsync(lobbyId);
    }

    private async Task PushLobbyStateAsync(Guid lobbyId)
    {
        try
        {
            var lobby = this.runtime.Lobbies.GetLobby(lobbyId);
            if (lobby is null)
            {
                return;
            }

            var token = this.cts?.Token ?? CancellationToken.None;
            foreach (var member in lobby.Members)
            {
                var tailored = this.runtime.GetLobbyStateForPlayer(lobbyId, member.PlayerId);
                if (tailored is null)
                {
                    continue;
                }

                var payload = ProtocolPacketCodec.Pack(new LobbyStateUpdatedEvent { Lobby = tailored }, Guid.Empty);
                await this.PushToPlayersAsync(new[] { member.PlayerId }, -1, payload, token);
            }
        }
        catch (Exception)
        {
        }
    }

    private void OnSessionEventProduced(Guid gameId, object message)
    {
        var playerIds = this.runtime.GetSessionPlayerIds(gameId);
        if (playerIds.Count == 0)
        {
            return;
        }

        if (message is GameSnapshotResponse snapshot)
        {
            _ = this.PushTailoredSnapshotAsync(playerIds, -1, snapshot, this.cts?.Token ?? CancellationToken.None);
            return;
        }

        byte[] payload;
        try
        {
            payload = ProtocolPacketCodec.Pack(message, Guid.Empty);
        }
        catch (Exception)
        {
            return;
        }

        _ = this.PushSessionEventAsync(playerIds, payload);
    }

    private async Task PushTailoredSnapshotAsync(
        IReadOnlyCollection<Guid> playerIds,
        int excludeClientId,
        GameSnapshotResponse template,
        CancellationToken cancellationToken)
    {
        foreach (var playerId in playerIds)
        {
            var snapshot = this.runtime.BuildGameSnapshotForPlayer(
                template.GameId,
                playerId,
                template.ProjectionMode,
                template.ActiveZ) ?? template;
            var payload = ProtocolPacketCodec.Pack(snapshot, Guid.Empty);
            await this.PushToPlayersAsync(new[] { playerId }, excludeClientId, payload, cancellationToken);
        }
    }

    private async Task PushSessionEventAsync(IReadOnlyCollection<Guid> playerIds, byte[] payload)
    {
        try
        {
            await this.PushToPlayersAsync(playerIds, -1, payload, this.cts?.Token ?? CancellationToken.None);
        }
        catch (Exception)
        {
        }
    }

    private async Task PushToPlayersAsync(
        IReadOnlyCollection<Guid> targetPlayerIds,
        int excludeClientId,
        byte[] frame,
        CancellationToken cancellationToken)
    {
        if (targetPlayerIds.Count == 0)
        {
            return;
        }

        var targets = targetPlayerIds as HashSet<Guid> ?? new HashSet<Guid>(targetPlayerIds);
        foreach (var connection in this.clients.Values)
        {
            if (connection.ClientId == excludeClientId ||
                connection.PlayerId is not { } pid ||
                !targets.Contains(pid))
            {
                continue;
            }

            try
            {
                await connection.SendFrameAsync(frame, cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    private async Task PushToAllExceptAsync(int excludeClientId, byte[] frame, CancellationToken cancellationToken)
    {
        foreach (var connection in this.clients.Values)
        {
            if (connection.ClientId == excludeClientId)
            {
                continue;
            }

            try
            {
                await connection.SendFrameAsync(frame, cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    private sealed class ClientConnection : IDisposable
    {
        private readonly SemaphoreSlim writeLock = new(1, 1);

        public ClientConnection(int clientId, TcpClient client, NetworkStream stream)
        {
            this.ClientId = clientId;
            this.Client = client;
            this.Stream = stream;
            try
            {
                this.RemoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                this.RemoteEndPoint = "unknown";
            }
        }

        public int ClientId { get; }

        public TcpClient Client { get; }

        public NetworkStream Stream { get; }

        public string RemoteEndPoint { get; }

        public Guid? PlayerId { get; set; }

        public async Task SendFrameAsync(byte[] frame, CancellationToken cancellationToken)
        {
            await this.writeLock.WaitAsync(cancellationToken);
            try
            {
                await MessageFraming.WriteFrameAsync(this.Stream, frame, cancellationToken);
            }
            finally
            {
                this.writeLock.Release();
            }
        }

        public void Dispose()
        {
            this.Stream.Dispose();
            this.Client.Dispose();
            this.writeLock.Dispose();
        }
    }
}

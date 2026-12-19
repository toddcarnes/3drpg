// <copyright file="TcpGameServer.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Engine.Protocol;

/// <summary>
/// Length-prefixed MessagePack TCP game server dispatching typed requests through GameServerRuntime.
/// </summary>
public sealed class TcpGameServer : IAsyncDisposable
{
    private readonly GameServerRuntime runtime;
    private readonly ServerOptions options;
    private readonly ConcurrentDictionary<int, TcpClient> clients = new();
    private TcpListener? listener;
    private CancellationTokenSource? cts;
    private Task? acceptTask;
    private int nextClientId;
    private bool started;

    /// <summary>
    /// Initializes a new instance of the <see cref="TcpGameServer"/> class.
    /// </summary>
    /// <param name="runtime">Server runtime handling requests.</param>
    /// <param name="options">Server options (port/bind address).</param>
    public TcpGameServer(GameServerRuntime runtime, ServerOptions options)
    {
        this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        this.options = options ?? throw new ArgumentNullException(nameof(options));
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

        foreach (var client in this.clients.Values)
        {
            try
            {
                client.Close();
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

        foreach (var session in this.runtime.Sessions.Values)
        {
            await session.ShutdownAsync();
        }

        this.cts?.Dispose();
        this.cts = null;
        this.listener = null;
        this.acceptTask = null;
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
            this.clients[clientId] = client;
            _ = Task.Run(async () =>
            {
                try
                {
                    await this.HandleClientAsync(client, cancellationToken);
                }
                finally
                {
                    this.clients.TryRemove(clientId, out _);
                    client.Dispose();
                }
            });
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using var stream = client.GetStream();
        while (!cancellationToken.IsCancellationRequested)
        {
            byte[]? frame;
            try
            {
                frame = await MessageFraming.ReadFrameAsync(stream, MessageFraming.DefaultMaxFrameBytes, cancellationToken);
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
            object? response;
            try
            {
                var (id, _, message) = ProtocolPacketCodec.Unpack(frame);
                requestId = id;
                response = await this.runtime.HandleAsync(message, cancellationToken);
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
                await MessageFraming.WriteFrameAsync(stream, responseBytes, cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
                break;
            }
        }
    }
}

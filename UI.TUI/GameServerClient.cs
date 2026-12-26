// <copyright file="GameServerClient.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Collections.Concurrent;
using System.Net.Sockets;
using Engine.Protocol;

/// <summary>
/// TCP MessagePack client used by the TUI to send typed protocol requests, receive typed responses,
/// and consume unsolicited real-time server-push broadcasts.
/// </summary>
public sealed class GameServerClient : IAsyncDisposable
{
    private readonly SemaphoreSlim writeLock = new(1, 1);
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<object>> pendingRequests = new();
    private readonly ConcurrentQueue<object> pushedMessages = new();
    private readonly TimeSpan defaultRequestTimeout;
    private TcpClient? tcpClient;
    private NetworkStream? stream;
    private CancellationTokenSource? receiveCts;
    private Task? receiveTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameServerClient"/> class.
    /// </summary>
    /// <param name="defaultRequestTimeout">Optional default timeout for requests that do not pass an explicit timeout (defaults to 15 seconds).</param>
    public GameServerClient(TimeSpan? defaultRequestTimeout = null)
    {
        if (defaultRequestTimeout is { } timeout && timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(defaultRequestTimeout), "Default request timeout must be positive.");
        }

        this.defaultRequestTimeout = defaultRequestTimeout ?? TimeSpan.FromSeconds(15);
    }

    /// <summary>Gets whether the client is connected.</summary>
    public bool IsConnected => this.tcpClient?.Connected == true && this.stream is not null;

    /// <summary>Gets remote host.</summary>
    public string Host { get; private set; } = string.Empty;

    /// <summary>Gets remote port.</summary>
    public int Port { get; private set; }

    /// <summary>
    /// Connects to the game server and starts the background receive loop for responses and server pushes.
    /// </summary>
    /// <param name="host">Server host.</param>
    /// <param name="port">Server port.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing connection.</returns>
    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        this.Disconnect();
        this.tcpClient = new TcpClient();
        await this.tcpClient.ConnectAsync(host, port, cancellationToken);
        this.stream = this.tcpClient.GetStream();
        this.Host = host;
        this.Port = port;
        this.receiveCts = new CancellationTokenSource();
        this.receiveTask = Task.Run(() => this.ReceiveLoopAsync(this.stream, this.receiveCts.Token));
    }

    /// <summary>
    /// Sends one typed request and waits for the matching typed response/event.
    /// </summary>
    /// <param name="request">Protocol request DTO.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="timeout">Optional response timeout override (defaults to the client's configured default, 15 seconds unless overridden at construction).</param>
    /// <returns>Deserialized response DTO.</returns>
    public async Task<object> SendAsync(object request, CancellationToken cancellationToken = default, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (this.stream is null)
        {
            throw new InvalidOperationException("Client is not connected.");
        }

        var requestId = Guid.NewGuid();
        var tcs = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        this.pendingRequests[requestId] = tcs;

        using var reg = cancellationToken.Register(() =>
        {
            if (this.pendingRequests.TryRemove(requestId, out var pending))
            {
                pending.TrySetCanceled(cancellationToken);
            }
        });

        try
        {
            var wire = ProtocolPacketCodec.Pack(request, requestId);
            await this.writeLock.WaitAsync(cancellationToken);
            try
            {
                if (this.stream is null)
                {
                    throw new IOException("Client disconnected.");
                }

                await MessageFraming.WriteFrameAsync(this.stream, wire, cancellationToken);
            }
            finally
            {
                this.writeLock.Release();
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout ?? this.defaultRequestTimeout);
            using var timeoutReg = timeoutCts.Token.Register(() =>
            {
                if (this.pendingRequests.TryRemove(requestId, out var pending))
                {
                    pending.TrySetException(new TimeoutException("Timed out waiting for server response."));
                }
            });

            return await tcs.Task;
        }
        catch
        {
            this.pendingRequests.TryRemove(requestId, out _);
            throw;
        }
    }

    /// <summary>
    /// Attempts to dequeue the next unsolicited server-pushed broadcast message.
    /// </summary>
    /// <param name="message">Dequeued broadcast message when available.</param>
    /// <returns>True when a broadcast message was dequeued.</returns>
    public bool TryDequeuePush(out object message)
        => this.pushedMessages.TryDequeue(out message!);

    /// <summary>Disconnects the client.</summary>
    public void Disconnect()
    {
        this.receiveCts?.Cancel();
        this.stream?.Dispose();
        this.tcpClient?.Dispose();
        this.stream = null;
        this.tcpClient = null;
        this.receiveCts?.Dispose();
        this.receiveCts = null;
        this.receiveTask = null;
        this.FailAllPending(new IOException("Client disconnected."));
        while (this.pushedMessages.TryDequeue(out _))
        {
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        this.Disconnect();
        this.writeLock.Dispose();
        return ValueTask.CompletedTask;
    }

    private async Task ReceiveLoopAsync(NetworkStream activeStream, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var frame = await MessageFraming.ReadFrameAsync(activeStream, cancellationToken: cancellationToken);
                if (frame is null)
                {
                    break;
                }

                var (responseId, _, message) = ProtocolPacketCodec.Unpack(frame);
                if (responseId != Guid.Empty && this.pendingRequests.TryRemove(responseId, out var pending))
                {
                    pending.TrySetResult(message);
                }
                else
                {
                    this.pushedMessages.Enqueue(message);
                }
            }
        }
        catch (Exception)
        {
        }
        finally
        {
            this.stream = null;
            this.FailAllPending(new IOException("Server closed the connection."));
        }
    }

    private void FailAllPending(Exception exception)
    {
        foreach (var kvp in this.pendingRequests)
        {
            if (this.pendingRequests.TryRemove(kvp.Key, out var pending))
            {
                pending.TrySetException(exception);
            }
        }
    }
}

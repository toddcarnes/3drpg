// <copyright file="GameServerClient.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Net.Sockets;
using Engine.Protocol;

/// <summary>
/// TCP MessagePack client used by the TUI to send typed protocol requests and receive typed responses.
/// </summary>
public sealed class GameServerClient : IAsyncDisposable
{
    private TcpClient? tcpClient;
    private NetworkStream? stream;

    /// <summary>Gets whether the client is connected.</summary>
    public bool IsConnected => this.tcpClient?.Connected == true && this.stream is not null;

    /// <summary>Gets remote host.</summary>
    public string Host { get; private set; } = string.Empty;

    /// <summary>Gets remote port.</summary>
    public int Port { get; private set; }

    /// <summary>
    /// Connects to the game server.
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
    }

    /// <summary>
    /// Sends one typed request and waits for the typed response/event.
    /// </summary>
    /// <param name="request">Protocol request DTO.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Deserialized response DTO.</returns>
    public async Task<object> SendAsync(object request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (this.stream is null)
        {
            throw new InvalidOperationException("Client is not connected.");
        }

        var requestId = Guid.NewGuid();
        var wire = ProtocolPacketCodec.Pack(request, requestId);
        await MessageFraming.WriteFrameAsync(this.stream, wire, cancellationToken);
        var responseFrame = await MessageFraming.ReadFrameAsync(this.stream, cancellationToken: cancellationToken)
            ?? throw new IOException("Server closed the connection.");
        var (responseId, _, message) = ProtocolPacketCodec.Unpack(responseFrame);
        _ = responseId;
        return message;
    }

    /// <summary>Disconnects the client.</summary>
    public void Disconnect()
    {
        this.stream?.Dispose();
        this.tcpClient?.Dispose();
        this.stream = null;
        this.tcpClient = null;
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        this.Disconnect();
        return ValueTask.CompletedTask;
    }
}

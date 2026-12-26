// <copyright file="HandshakeTestHelpers.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using Engine.Protocol;
using MessagePack;

/// <summary>Raw-socket handshake helpers shared by integration tests.</summary>
internal static class HandshakeTestHelpers
{
    /// <summary>Gets the diagnostic test client version.</summary>
    public static string ClientVersion { get; } = ProtocolAppVersion.Get(typeof(HandshakeTestHelpers).Assembly);

    /// <summary>Creates a valid hello matching the current protocol revision and fingerprint.</summary>
    /// <returns>Fresh hello message.</returns>
    public static HandshakeHello CreateHello() => new()
    {
        ProtocolRevision = ProtocolVersion.Revision,
        SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
        ClientKind = "test",
        ClientName = "3DRPG Integration Tests",
        ClientVersion = ClientVersion,
    };

    /// <summary>Creates a valid welcome matching the current protocol revision and fingerprint.</summary>
    /// <param name="maxFrameBytes">Optional advertised max frame limit.</param>
    /// <returns>Fresh welcome message.</returns>
    public static HandshakeWelcome CreateWelcome(long maxFrameBytes = MessageFraming.DefaultMaxFrameBytes) => new()
    {
        ProtocolRevision = ProtocolVersion.Revision,
        SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
        ServerVersion = "test-server",
        Limits = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            [HandshakeProtocol.MaxFrameBytesLimitKey] = maxFrameBytes,
        },
    };

    /// <summary>Writes a framed handshake message.</summary>
    /// <param name="stream">Target stream.</param>
    /// <param name="message">Handshake message.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the write.</returns>
    public static async Task SendHandshakeAsync(Stream stream, HandshakeMessage message, CancellationToken cancellationToken = default)
        => await MessageFraming.WriteFrameAsync(stream, HandshakeCodec.Encode(message), cancellationToken);

    /// <summary>Reads one raw handshake frame from a stream and returns the decoded message.</summary>
    /// <param name="stream">Source stream.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Decoded handshake message.</returns>
    public static async Task<HandshakeMessage> ReadHandshakeAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        var frame = await MessageFraming.ReadFrameAsync(stream, HandshakeProtocol.MaxFrameBytes, cancellationToken);
        if (frame is null)
        {
            throw new IOException("Connection closed before handshake frame arrived.");
        }

        var decoded = HandshakeCodec.Decode(frame);
        if (decoded.Status != HandshakeDecodeStatus.Success || decoded.Message is null)
        {
            throw new InvalidDataException(decoded.Error ?? $"Handshake decode failed with status {decoded.Status}.");
        }

        return decoded.Message;
    }

    /// <summary>Reads and verifies a client hello from a raw socket.</summary>
    /// <param name="stream">Source stream.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Decoded client hello.</returns>
    public static async Task<HandshakeHello> ReadHelloAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        var message = await ReadHandshakeAsync(stream, cancellationToken);
        return message as HandshakeHello
            ?? throw new InvalidDataException($"Expected hello but received {message.GetType().Name}.");
    }

    /// <summary>Encodes a raw frozen hello map with selectable metadata, for malformed/version test cases.</summary>
    /// <param name="bootstrapVersion">Bootstrap version integer to write.</param>
    /// <param name="clientKind">Client kind token.</param>
    /// <param name="clientName">Client name.</param>
    /// <param name="clientVersion">Client version.</param>
    /// <param name="extraKey">Optional extra unknown top-level key name.</param>
    /// <returns>Unframed handshake map payload.</returns>
    public static byte[] EncodeRawHelloMap(
        int bootstrapVersion = HandshakeProtocol.BootstrapVersion,
        string clientKind = "test",
        string clientName = "3DRPG Integration Tests",
        string clientVersion = "0.1.0",
        string? extraKey = null)
    {
#pragma warning disable SA1129 // MessagePackWriter's parameterless struct constructor allocates its pooled buffer.
        var writer = new MessagePackWriter();
#pragma warning restore SA1129
        try
        {
            writer.WriteMapHeader(extraKey is null ? 8 : 9);
            writer.WriteString("magic");
            writer.WriteString(HandshakeProtocol.Magic);
            writer.WriteString("bootstrap");
            writer.WriteInt32(bootstrapVersion);
            writer.WriteString("kind");
            writer.WriteString(HandshakeProtocol.HelloKind);
            writer.WriteString("protocolRevision");
            writer.WriteInt32(ProtocolVersion.Revision);
            writer.WriteString("schemaFingerprint");
            writer.WriteString(ProtocolVersion.SchemaFingerprint);
            writer.WriteString("clientKind");
            writer.WriteString(clientKind);
            writer.WriteString("clientName");
            writer.WriteString(clientName);
            writer.WriteString("clientVersion");
            writer.WriteString(clientVersion);
            if (extraKey is not null)
            {
                writer.WriteString(extraKey);
                writer.WriteString("ignored");
            }

            return writer.ToArray();
        }
        finally
        {
            writer.Dispose();
        }
    }

    /// <summary>Performs the client side of a raw handshake and returns the server's reply.</summary>
    /// <param name="stream">Connected stream.</param>
    /// <param name="hello">Optional custom hello; defaults to a valid hello.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Server handshake reply.</returns>
    public static async Task<HandshakeMessage> PerformRawClientHandshakeAsync(
        Stream stream,
        HandshakeHello? hello = null,
        CancellationToken cancellationToken = default)
    {
        await SendHandshakeAsync(stream, hello ?? CreateHello(), cancellationToken);
        return await ReadHandshakeAsync(stream, cancellationToken);
    }
}

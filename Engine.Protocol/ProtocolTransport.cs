// <copyright file="ProtocolTransport.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using System.Buffers.Binary;
using System.Reflection;
using MessagePack;

/// <summary>MessagePack wire envelope wrapping typed request/response payloads with correlation id.</summary>
[MessagePackObject]
public sealed class WireMessage
{
    /// <summary>Gets or sets request correlation id.</summary>
    [Key(0)]
    public Guid RequestId { get; set; }

    /// <summary>Gets or sets protocol DTO full type name.</summary>
    [Key(1)]
    public string Type { get; set; } = string.Empty;

    /// <summary>Gets or sets serialized MessagePack DTO payload.</summary>
    [Key(2)]
    public byte[] Payload { get; set; } = Array.Empty<byte>();
}

/// <summary>Thrown when a frame declares a payload length greater than the allowed maximum.</summary>
public sealed class FrameTooLargeException : IOException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FrameTooLargeException"/> class.
    /// </summary>
    /// <param name="declaredLength">Declared payload length.</param>
    /// <param name="maxFrameBytes">Allowed maximum payload length.</param>
    public FrameTooLargeException(int declaredLength, int maxFrameBytes)
        : base($"Invalid frame length {declaredLength}.")
    {
        this.DeclaredLength = declaredLength;
        this.MaxFrameBytes = maxFrameBytes;
    }

    /// <summary>Gets the declared payload length.</summary>
    public int DeclaredLength { get; }

    /// <summary>Gets the allowed maximum payload length.</summary>
    public int MaxFrameBytes { get; }
}

/// <summary>Length-prefixed TCP framing helpers (4-byte big-endian length + payload).</summary>
public static class MessageFraming
{
    /// <summary>Default maximum accepted frame size (68 MiB, allowing 64 MiB content-pack/export payloads plus envelope overhead).</summary>
    public const int DefaultMaxFrameBytes = 68 * 1024 * 1024;

    /// <summary>
    /// Frames a payload with a 4-byte big-endian length prefix.
    /// </summary>
    /// <param name="payload">Message payload bytes.</param>
    /// <returns>Framed bytes.</returns>
    public static byte[] EncodeFrame(ReadOnlySpan<byte> payload)
    {
        var frame = new byte[4 + payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, 4), payload.Length);
        payload.CopyTo(frame.AsSpan(4));
        return frame;
    }

    /// <summary>
    /// Attempts to decode one complete frame from a buffer.
    /// </summary>
    /// <param name="buffer">Buffered bytes.</param>
    /// <param name="maxFrameBytes">Maximum payload size.</param>
    /// <param name="payload">Decoded payload when available.</param>
    /// <param name="consumed">Number of bytes consumed from buffer.</param>
    /// <returns>True when a complete frame was decoded.</returns>
    public static bool TryDecodeFrame(
        ReadOnlySpan<byte> buffer,
        int maxFrameBytes,
        out byte[]? payload,
        out int consumed)
    {
        payload = null;
        consumed = 0;
        if (buffer.Length < 4)
        {
            return false;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(buffer[..4]);
        if (length < 0)
        {
            throw new InvalidDataException($"Invalid frame length {length}.");
        }

        if (length > maxFrameBytes)
        {
            throw new FrameTooLargeException(length, maxFrameBytes);
        }

        if (buffer.Length < 4 + length)
        {
            return false;
        }

        payload = buffer.Slice(4, length).ToArray();
        consumed = 4 + length;
        return true;
    }

    /// <summary>
    /// Reads one length-prefixed frame from a stream; returns null at clean EOF.
    /// </summary>
    /// <param name="stream">Stream to read.</param>
    /// <param name="maxFrameBytes">Maximum payload size.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Payload bytes, or null at EOF.</returns>
    public static async Task<byte[]?> ReadFrameAsync(
        Stream stream,
        int maxFrameBytes = DefaultMaxFrameBytes,
        CancellationToken cancellationToken = default)
    {
        var header = new byte[4];
        var read = await ReadExactAsync(stream, header, cancellationToken);
        if (read == 0)
        {
            return null;
        }

        if (read < 4)
        {
            throw new EndOfStreamException("Connection closed mid-frame header.");
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length < 0)
        {
            throw new InvalidDataException($"Invalid frame length {length}.");
        }

        if (length > maxFrameBytes)
        {
            throw new FrameTooLargeException(length, maxFrameBytes);
        }

        var payload = new byte[length];
        if (length > 0 && await ReadExactAsync(stream, payload, cancellationToken) < length)
        {
            throw new EndOfStreamException("Connection closed mid-frame payload.");
        }

        return payload;
    }

    /// <summary>
    /// Writes one length-prefixed frame to a stream.
    /// </summary>
    /// <param name="stream">Target stream.</param>
    /// <param name="payload">Payload bytes.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the write.</returns>
    public static async Task WriteFrameAsync(
        Stream stream,
        byte[] payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(payload);
        var frame = EncodeFrame(payload);
        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static async Task<int> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken);
            if (read == 0)
            {
                return total;
            }

            total += read;
        }

        return total;
    }
}

/// <summary>Reflection-based registry for typed MessagePack protocol DTO packing/unpacking.</summary>
public static class ProtocolPacketCodec
{
    private static readonly IReadOnlyDictionary<string, Type> TypesByName;
    private static readonly IReadOnlyDictionary<Type, string> NamesByType;

    static ProtocolPacketCodec()
    {
        var types = typeof(ProtocolPacketCodec).Assembly
            .GetTypes()
            .Where(t => t != typeof(WireMessage) && t.GetCustomAttribute<MessagePackObjectAttribute>() is not null)
            .ToArray();
        var byName = new Dictionary<string, Type>(StringComparer.Ordinal);
        var byType = new Dictionary<Type, string>();
        foreach (var type in types)
        {
            var name = type.FullName ?? type.Name;
            byName[name] = type;
            byName[type.Name] = type;
            byType[type] = name;
        }

        TypesByName = byName;
        NamesByType = byType;
    }

    /// <summary>Gets all registered protocol DTO type names.</summary>
    public static IReadOnlyCollection<string> RegisteredTypeNames => NamesByType.Values.ToArray();

    /// <summary>
    /// Serializes a typed message into an unframed wire envelope.
    /// </summary>
    /// <param name="message">Protocol DTO.</param>
    /// <param name="requestId">Correlation id.</param>
    /// <returns>Wire envelope bytes.</returns>
    public static byte[] Pack(object message, Guid requestId = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        var type = message.GetType();
        if (!NamesByType.TryGetValue(type, out var name))
        {
            throw new InvalidOperationException($"Message type '{type.FullName}' is not a registered protocol DTO.");
        }

        var payload = MessagePackSerializer.Serialize(type, message);
        return MessagePackSerializer.Serialize(new WireMessage
        {
            RequestId = requestId,
            Type = name,
            Payload = payload,
        });
    }

    /// <summary>
    /// Unpacks an unframed wire envelope into a typed protocol DTO.
    /// </summary>
    /// <param name="wireBytes">Wire envelope bytes.</param>
    /// <returns>Correlation id, DTO type name, and deserialized DTO.</returns>
    public static (Guid RequestId, string Type, object Message) Unpack(byte[] wireBytes)
    {
        ArgumentNullException.ThrowIfNull(wireBytes);
        var wire = MessagePackSerializer.Deserialize<WireMessage>(wireBytes)
            ?? throw new InvalidDataException("Wire envelope was empty.");
        if (!TypesByName.TryGetValue(wire.Type, out var type))
        {
            throw new InvalidDataException($"Unknown protocol message type '{wire.Type}'.");
        }

        var message = MessagePackSerializer.Deserialize(type, wire.Payload)
            ?? throw new InvalidDataException($"Protocol payload for '{wire.Type}' was empty.");
        return (wire.RequestId, wire.Type, message);
    }
}

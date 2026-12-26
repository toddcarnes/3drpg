// <copyright file="ProtocolHandshake.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Protocol;

using System.Globalization;
using System.Reflection;
using System.Text;
using MessagePack;

/// <summary>Frozen protocol handshake constants, bounds, and helpers.</summary>
public static class HandshakeProtocol
{
    /// <summary>Handshake map magic string.</summary>
    public const string Magic = "3drpg.handshake";

    /// <summary>Current frozen handshake bootstrap version.</summary>
    public const int BootstrapVersion = 1;

    /// <summary>Maximum handshake frame payload size in bytes (64 KiB).</summary>
    public const int MaxFrameBytes = 64 * 1024;

    /// <summary>Handshake message kind for the client first frame.</summary>
    public const string HelloKind = "hello";

    /// <summary>Handshake message kind for an accepted server reply.</summary>
    public const string WelcomeKind = "welcome";

    /// <summary>Handshake message kind for a server rejection.</summary>
    public const string RejectedKind = "rejected";

    /// <summary>Maximum top-level map entries accepted in a handshake frame.</summary>
    public const int MaxMapEntries = 256;

    /// <summary>Maximum client kind token length.</summary>
    public const int MaxClientKindLength = 32;

    /// <summary>Maximum client name length.</summary>
    public const int MaxClientNameLength = 80;

    /// <summary>Maximum client version length.</summary>
    public const int MaxClientVersionLength = 64;

    /// <summary>Maximum server version length.</summary>
    public const int MaxServerVersionLength = 64;

    /// <summary>Maximum rejection message length.</summary>
    public const int MaxRejectionMessageLength = 512;

    /// <summary>Maximum capability token length.</summary>
    public const int MaxCapabilityTokenLength = 128;

    /// <summary>Maximum capability value length.</summary>
    public const int MaxCapabilityValueLength = 256;

    /// <summary>Maximum capabilities map entries.</summary>
    public const int MaxCapabilityEntries = 32;

    /// <summary>Maximum limits map entries.</summary>
    public const int MaxLimitEntries = 32;

    /// <summary>Maximum rejection/error code token length.</summary>
    public const int MaxErrorCodeLength = 64;

    /// <summary>Gets the standard server limit key for the normal post-handshake frame cap.</summary>
    public const string MaxFrameBytesLimitKey = "maxFrameBytes";

    /// <summary>Default time allowed for the first handshake frame.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Returns a bounded, control-character-free string suitable for logs.
    /// </summary>
    /// <param name="value">Untrusted or diagnostic text.</param>
    /// <param name="maxLength">Maximum output length.</param>
    /// <returns>Sanitized text.</returns>
    public static string SanitizeForLog(string? value, int maxLength = 160)
    {
        if (string.IsNullOrEmpty(value) || maxLength <= 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(Math.Min(value.Length, maxLength));
        foreach (var ch in value)
        {
            if (builder.Length >= maxLength)
            {
                break;
            }

            builder.Append(char.IsControl(ch) ? '?' : ch);
        }

        return builder.ToString();
    }

    /// <summary>Determines whether a value is a bounded lowercase token (client kind, capability token, or error code).</summary>
    /// <param name="value">Candidate value.</param>
    /// <param name="maxLength">Maximum length.</param>
    /// <returns>True when valid.</returns>
    internal static bool IsValidToken(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length > maxLength)
        {
            return false;
        }

        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            var valid = ch is >= 'a' and <= 'z'
                or >= '0' and <= '9'
                or '.' or '_' or '-';
            if (!valid || (i == 0 && (ch is '.' or '_' or '-')))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Determines whether a value is a bounded limit name (ASCII letters/digits/dot/underscore/hyphen, e.g. <c>maxFrameBytes</c>).</summary>
    /// <param name="value">Candidate value.</param>
    /// <param name="maxLength">Maximum length.</param>
    /// <returns>True when valid.</returns>
    internal static bool IsValidLimitName(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length > maxLength)
        {
            return false;
        }

        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            var valid = ch is >= 'a' and <= 'z'
                or >= 'A' and <= 'Z'
                or >= '0' and <= '9'
                or '.' or '_' or '-';
            if (!valid || (i == 0 && (ch is '.' or '_' or '-')))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsValidSafeText(string? value, int maxLength, bool allowEmpty = false)
    {
        if (value is null || value.Length > maxLength || (!allowEmpty && value.Length == 0))
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (char.IsControl(ch))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsValidSchemaFingerprint(string? value)
    {
        if (value is null || value.Length != 64)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (!((ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f')))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>Machine-readable protocol handshake rejection and client failure codes.</summary>
public static class HandshakeErrorCodes
{
    /// <summary>Client and server protocol revisions differ.</summary>
    public const string ProtocolRevisionMismatch = "protocol_revision_mismatch";

    /// <summary>Client and server schema fingerprints differ.</summary>
    public const string ProtocolSchemaMismatch = "protocol_schema_mismatch";

    /// <summary>A normal protocol frame arrived before the handshake completed.</summary>
    public const string HandshakeRequired = "handshake_required";

    /// <summary>The first handshake frame was malformed or violated the frozen schema.</summary>
    public const string MalformedHandshake = "malformed_handshake";

    /// <summary>The handshake frame declared a size above the handshake cap.</summary>
    public const string HandshakeTooLarge = "handshake_too_large";

    /// <summary>The first handshake frame did not arrive within the handshake timeout.</summary>
    public const string HandshakeTimeout = "handshake_timeout";

    /// <summary>The peer used an unsupported handshake bootstrap version.</summary>
    public const string UnsupportedBootstrapVersion = "unsupported_bootstrap_version";

    /// <summary>Client-side code when a server responds with normal protocol traffic instead of a handshake.</summary>
    public const string LegacyServerResponse = "legacy_server_response";

    /// <summary>Client-side code for an unsuccessful handshake response or connection close.</summary>
    public const string HandshakeFailed = "handshake_failed";
}

/// <summary>Base type for frozen handshake map messages.</summary>
public abstract class HandshakeMessage
{
    /// <summary>Gets the frozen handshake kind identifier.</summary>
    public abstract string Kind { get; }
}

/// <summary>Client first-frame handshake hello.</summary>
public sealed class HandshakeHello : HandshakeMessage
{
    /// <inheritdoc/>
    public override string Kind => HandshakeProtocol.HelloKind;

    /// <summary>Gets or sets the client's protocol revision.</summary>
    public int ProtocolRevision { get; set; }

    /// <summary>Gets or sets the client's lowercase-hex protocol schema fingerprint.</summary>
    public string SchemaFingerprint { get; set; } = string.Empty;

    /// <summary>Gets or sets the client kind token (for example <c>tui</c>).</summary>
    public string ClientKind { get; set; } = string.Empty;

    /// <summary>Gets or sets the human-readable client name.</summary>
    public string ClientName { get; set; } = string.Empty;

    /// <summary>Gets or sets the diagnostic client application version.</summary>
    public string ClientVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets optional lowercase capability tokens advertised by the client.</summary>
    public Dictionary<string, string> Capabilities { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>Server accepted-reply handshake welcome.</summary>
public sealed class HandshakeWelcome : HandshakeMessage
{
    /// <inheritdoc/>
    public override string Kind => HandshakeProtocol.WelcomeKind;

    /// <summary>Gets or sets the server's protocol revision.</summary>
    public int ProtocolRevision { get; set; }

    /// <summary>Gets or sets the server's lowercase-hex protocol schema fingerprint.</summary>
    public string SchemaFingerprint { get; set; } = string.Empty;

    /// <summary>Gets or sets the diagnostic server application version.</summary>
    public string ServerVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets optional lowercase capability tokens advertised by the server.</summary>
    public Dictionary<string, string> Capabilities { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets optional named integer limits (for example <c>maxFrameBytes</c>).</summary>
    public Dictionary<string, long> Limits { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>Server handshake rejection with machine-readable code, diagnostics, and expected/received values.</summary>
public sealed class HandshakeRejected : HandshakeMessage
{
    /// <inheritdoc/>
    public override string Kind => HandshakeProtocol.RejectedKind;

    /// <summary>Gets or sets the machine-readable rejection code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the human-readable, actionable rejection message.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets the diagnostic server application version.</summary>
    public string ServerVersion { get; set; } = string.Empty;

    /// <summary>Gets or sets the server's expected protocol revision when applicable.</summary>
    public int? ExpectedProtocolRevision { get; set; }

    /// <summary>Gets or sets the client's received protocol revision when applicable.</summary>
    public int? ReceivedProtocolRevision { get; set; }

    /// <summary>Gets or sets the server's expected schema fingerprint when applicable.</summary>
    public string? ExpectedSchemaFingerprint { get; set; }

    /// <summary>Gets or sets the client's received schema fingerprint when applicable.</summary>
    public string? ReceivedSchemaFingerprint { get; set; }
}

/// <summary>Decode status for a first handshake frame.</summary>
public enum HandshakeDecodeStatus
{
    /// <summary>The frame decoded as a valid frozen handshake message.</summary>
    Success,

    /// <summary>The frame is a normal WireMessage array; a handshake is required first.</summary>
    HandshakeRequired,

    /// <summary>The frame was not a structurally valid handshake message.</summary>
    Malformed,

    /// <summary>The frame exceeded the frozen handshake size cap.</summary>
    TooLarge,

    /// <summary>The frame declared a bootstrap version other than the supported v1.</summary>
    UnsupportedBootstrapVersion,
}

/// <summary>Result of decoding a first handshake frame.</summary>
public sealed class HandshakeDecodeResult
{
    private HandshakeDecodeResult(
        HandshakeDecodeStatus status,
        HandshakeMessage? message,
        string? error,
        int? receivedBootstrapVersion)
    {
        this.Status = status;
        this.Message = message;
        this.Error = error;
        this.ReceivedBootstrapVersion = receivedBootstrapVersion;
    }

    /// <summary>Gets decode status.</summary>
    public HandshakeDecodeStatus Status { get; }

    /// <summary>Gets decoded message when <see cref="Status"/> is <see cref="HandshakeDecodeStatus.Success"/>.</summary>
    public HandshakeMessage? Message { get; }

    /// <summary>Gets a safe diagnostic error when decoding failed.</summary>
    public string? Error { get; }

    /// <summary>Gets the received bootstrap version when <see cref="Status"/> is <see cref="HandshakeDecodeStatus.UnsupportedBootstrapVersion"/>.</summary>
    public int? ReceivedBootstrapVersion { get; }

    internal static HandshakeDecodeResult Success(HandshakeMessage message)
        => new(HandshakeDecodeStatus.Success, message, null, null);

    internal static HandshakeDecodeResult Failed(HandshakeDecodeStatus status, string error, int? receivedBootstrapVersion = null)
        => new(status, null, error, receivedBootstrapVersion);
}

/// <summary>Typed client-side handshake rejection/failure with structured server rejection data.</summary>
public sealed class ProtocolHandshakeException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProtocolHandshakeException"/> class.
    /// </summary>
    /// <param name="code">Machine-readable handshake failure/rejection code.</param>
    /// <param name="message">Human-readable actionable error message.</param>
    /// <param name="serverVersion">Optional server application version.</param>
    /// <param name="rejection">Optional structured rejection returned by the server.</param>
    /// <param name="innerException">Optional underlying exception.</param>
    public ProtocolHandshakeException(
        string code,
        string message,
        string? serverVersion = null,
        HandshakeRejected? rejection = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        this.Code = code;
        this.ServerVersion = serverVersion ?? rejection?.ServerVersion;
        this.Rejection = rejection;
    }

    /// <summary>Gets the machine-readable failure/rejection code.</summary>
    public string Code { get; }

    /// <summary>Gets the diagnostic server version when available.</summary>
    public string? ServerVersion { get; }

    /// <summary>Gets the structured server rejection when the server returned one.</summary>
    public HandshakeRejected? Rejection { get; }

    /// <summary>Gets the server's expected protocol revision when available.</summary>
    public int? ExpectedProtocolRevision => this.Rejection?.ExpectedProtocolRevision;

    /// <summary>Gets the received client protocol revision when available.</summary>
    public int? ReceivedProtocolRevision => this.Rejection?.ReceivedProtocolRevision;

    /// <summary>Gets the server's expected schema fingerprint when available.</summary>
    public string? ExpectedSchemaFingerprint => this.Rejection?.ExpectedSchemaFingerprint;

    /// <summary>Gets the received client schema fingerprint when available.</summary>
    public string? ReceivedSchemaFingerprint => this.Rejection?.ReceivedSchemaFingerprint;
}

/// <summary>Hand-written, frozen MessagePack handshake codec outside the evolving DTO catalog.</summary>
public static class HandshakeCodec
{
    private const string MagicKey = "magic";
    private const string BootstrapKey = "bootstrap";
    private const string KindKey = "kind";
    private const string ProtocolRevisionKey = "protocolRevision";
    private const string SchemaFingerprintKey = "schemaFingerprint";
    private const string ClientKindKey = "clientKind";
    private const string ClientNameKey = "clientName";
    private const string ClientVersionKey = "clientVersion";
    private const string ServerVersionKey = "serverVersion";
    private const string CapabilitiesKey = "capabilities";
    private const string LimitsKey = "limits";
    private const string CodeKey = "code";
    private const string MessageKey = "message";
    private const string ExpectedProtocolRevisionKey = "expectedProtocolRevision";
    private const string ReceivedProtocolRevisionKey = "receivedProtocolRevision";
    private const string ExpectedSchemaFingerprintKey = "expectedSchemaFingerprint";
    private const string ReceivedSchemaFingerprintKey = "receivedSchemaFingerprint";

    /// <summary>
    /// Encodes a frozen handshake message as a string-keyed MessagePack map.
    /// </summary>
    /// <param name="message">Hello, welcome, or rejected message.</param>
    /// <returns>Unframed handshake payload bytes.</returns>
    public static byte[] Encode(HandshakeMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
#pragma warning disable SA1129 // MessagePackWriter's parameterless struct constructor allocates its pooled buffer.
        var writer = new MessagePackWriter();
#pragma warning restore SA1129
        try
        {
            switch (message)
            {
                case HandshakeHello hello:
                    WriteHello(ref writer, hello);
                    break;
                case HandshakeWelcome welcome:
                    WriteWelcome(ref writer, welcome);
                    break;
                case HandshakeRejected rejected:
                    WriteRejected(ref writer, rejected);
                    break;
                default:
                    throw new ArgumentException($"Unsupported handshake message type '{message.GetType().FullName}'.", nameof(message));
            }

            var bytes = writer.ToArray();
            if (bytes.Length > HandshakeProtocol.MaxFrameBytes)
            {
                throw new InvalidOperationException($"Encoded handshake exceeds the {HandshakeProtocol.MaxFrameBytes} byte cap.");
            }

            return bytes;
        }
        finally
        {
            writer.Dispose();
        }
    }

    /// <summary>
    /// Decodes a frozen handshake map without using the DTO reflection catalog.
    /// </summary>
    /// <param name="payload">Unframed handshake payload bytes.</param>
    /// <returns>Decode result with typed message or failure status.</returns>
    public static HandshakeDecodeResult Decode(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.Length > HandshakeProtocol.MaxFrameBytes)
        {
            return HandshakeDecodeResult.Failed(
                HandshakeDecodeStatus.TooLarge,
                $"Handshake frame exceeds the {HandshakeProtocol.MaxFrameBytes} byte limit.");
        }

        if (payload.Length == 0)
        {
            return HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Handshake frame was empty.");
        }

        try
        {
            var reader = new MessagePackReader(new ReadOnlyMemory<byte>(payload));
            if (reader.End)
            {
                return HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Handshake frame was empty.");
            }

            if (reader.NextMessagePackType == MessagePackType.Array)
            {
                return HandshakeDecodeResult.Failed(
                    HandshakeDecodeStatus.HandshakeRequired,
                    "A normal protocol message arrived before the handshake.");
            }

            if (reader.NextMessagePackType != MessagePackType.Map)
            {
                return HandshakeDecodeResult.Failed(
                    HandshakeDecodeStatus.Malformed,
                    "Handshake frame must be a string-keyed MessagePack map.");
            }

            var fields = ReadFields(ref reader);
            if (!reader.End)
            {
                return HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Trailing bytes after handshake map.");
            }

            return BuildMessage(fields);
        }
        catch (Exception ex)
        {
            return HandshakeDecodeResult.Failed(
                HandshakeDecodeStatus.Malformed,
                "Malformed handshake payload: " + HandshakeProtocol.SanitizeForLog(ex.Message, 200));
        }
    }

    private static HandshakeDecodeResult BuildMessage(ParsedFields fields)
    {
        if (fields.Magic is null)
        {
            return HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Missing required handshake key 'magic'.");
        }

        if (!string.Equals(fields.Magic, HandshakeProtocol.Magic, StringComparison.Ordinal))
        {
            return HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Invalid handshake magic.");
        }

        if (fields.Bootstrap is null)
        {
            return HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Missing required handshake key 'bootstrap'.");
        }

        if (fields.Bootstrap.Value != HandshakeProtocol.BootstrapVersion)
        {
            return HandshakeDecodeResult.Failed(
                HandshakeDecodeStatus.UnsupportedBootstrapVersion,
                $"Unsupported handshake bootstrap version {fields.Bootstrap.Value}; expected {HandshakeProtocol.BootstrapVersion}.",
                fields.Bootstrap.Value > int.MaxValue ? int.MaxValue : (int)fields.Bootstrap.Value);
        }

        if (fields.Kind is null)
        {
            return HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Missing required handshake key 'kind'.");
        }

        return fields.Kind switch
        {
            HandshakeProtocol.HelloKind => BuildHello(fields),
            HandshakeProtocol.WelcomeKind => BuildWelcome(fields),
            HandshakeProtocol.RejectedKind => BuildRejected(fields),
            _ => HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, "Unknown handshake kind."),
        };
    }

    private static HandshakeDecodeResult BuildHello(ParsedFields fields)
    {
        if (fields.ProtocolRevision is null)
        {
            return Missing(ProtocolRevisionKey);
        }

        if (fields.SchemaFingerprint is null)
        {
            return Missing(SchemaFingerprintKey);
        }

        if (!HandshakeProtocol.IsValidSchemaFingerprint(fields.SchemaFingerprint))
        {
            return Malformed("Handshake key 'schemaFingerprint' must be 64 lowercase hex characters.");
        }

        if (fields.ClientKind is null)
        {
            return Missing(ClientKindKey);
        }

        if (!HandshakeProtocol.IsValidToken(fields.ClientKind, HandshakeProtocol.MaxClientKindLength))
        {
            return Malformed("Handshake key 'clientKind' must be a bounded lowercase token.");
        }

        if (fields.ClientName is null)
        {
            return Missing(ClientNameKey);
        }

        if (!HandshakeProtocol.IsValidSafeText(fields.ClientName, HandshakeProtocol.MaxClientNameLength))
        {
            return Malformed("Handshake key 'clientName' must be non-empty bounded text without control characters.");
        }

        if (fields.ClientVersion is null)
        {
            return Missing(ClientVersionKey);
        }

        if (!HandshakeProtocol.IsValidSafeText(fields.ClientVersion, HandshakeProtocol.MaxClientVersionLength))
        {
            return Malformed("Handshake key 'clientVersion' must be non-empty bounded text without control characters.");
        }

        return HandshakeDecodeResult.Success(new HandshakeHello
        {
            ProtocolRevision = fields.ProtocolRevision.Value,
            SchemaFingerprint = fields.SchemaFingerprint,
            ClientKind = fields.ClientKind,
            ClientName = fields.ClientName,
            ClientVersion = fields.ClientVersion,
            Capabilities = fields.Capabilities ?? new Dictionary<string, string>(StringComparer.Ordinal),
        });
    }

    private static HandshakeDecodeResult BuildWelcome(ParsedFields fields)
    {
        if (fields.ProtocolRevision is null)
        {
            return Missing(ProtocolRevisionKey);
        }

        if (fields.SchemaFingerprint is null)
        {
            return Missing(SchemaFingerprintKey);
        }

        if (!HandshakeProtocol.IsValidSchemaFingerprint(fields.SchemaFingerprint))
        {
            return Malformed("Handshake key 'schemaFingerprint' must be 64 lowercase hex characters.");
        }

        if (fields.ServerVersion is null)
        {
            return Missing(ServerVersionKey);
        }

        if (!HandshakeProtocol.IsValidSafeText(fields.ServerVersion, HandshakeProtocol.MaxServerVersionLength))
        {
            return Malformed("Handshake key 'serverVersion' must be non-empty bounded text without control characters.");
        }

        return HandshakeDecodeResult.Success(new HandshakeWelcome
        {
            ProtocolRevision = fields.ProtocolRevision.Value,
            SchemaFingerprint = fields.SchemaFingerprint,
            ServerVersion = fields.ServerVersion,
            Capabilities = fields.Capabilities ?? new Dictionary<string, string>(StringComparer.Ordinal),
            Limits = fields.Limits ?? new Dictionary<string, long>(StringComparer.Ordinal),
        });
    }

    private static HandshakeDecodeResult BuildRejected(ParsedFields fields)
    {
        if (fields.Code is null)
        {
            return Missing(CodeKey);
        }

        if (!HandshakeProtocol.IsValidToken(fields.Code, HandshakeProtocol.MaxErrorCodeLength))
        {
            return Malformed("Handshake key 'code' must be a bounded lowercase token.");
        }

        if (fields.Message is null)
        {
            return Missing(MessageKey);
        }

        if (!HandshakeProtocol.IsValidSafeText(fields.Message, HandshakeProtocol.MaxRejectionMessageLength))
        {
            return Malformed("Handshake key 'message' must be non-empty bounded text without control characters.");
        }

        if (fields.ServerVersion is null)
        {
            return Missing(ServerVersionKey);
        }

        if (!HandshakeProtocol.IsValidSafeText(fields.ServerVersion, HandshakeProtocol.MaxServerVersionLength))
        {
            return Malformed("Handshake key 'serverVersion' must be non-empty bounded text without control characters.");
        }

        if (fields.ExpectedSchemaFingerprint is not null &&
            !HandshakeProtocol.IsValidSchemaFingerprint(fields.ExpectedSchemaFingerprint))
        {
            return Malformed("Handshake key 'expectedSchemaFingerprint' must be null or 64 lowercase hex characters.");
        }

        if (fields.ReceivedSchemaFingerprint is not null &&
            !HandshakeProtocol.IsValidSchemaFingerprint(fields.ReceivedSchemaFingerprint))
        {
            return Malformed("Handshake key 'receivedSchemaFingerprint' must be null or 64 lowercase hex characters.");
        }

        return HandshakeDecodeResult.Success(new HandshakeRejected
        {
            Code = fields.Code,
            Message = fields.Message,
            ServerVersion = fields.ServerVersion,
            ExpectedProtocolRevision = fields.ExpectedProtocolRevision,
            ReceivedProtocolRevision = fields.ReceivedProtocolRevision,
            ExpectedSchemaFingerprint = fields.ExpectedSchemaFingerprint,
            ReceivedSchemaFingerprint = fields.ReceivedSchemaFingerprint,
        });
    }

    private static HandshakeDecodeResult Missing(string key)
        => Malformed($"Missing required handshake key '{key}'.");

    private static HandshakeDecodeResult Malformed(string message)
        => HandshakeDecodeResult.Failed(HandshakeDecodeStatus.Malformed, message);

    private static ParsedFields ReadFields(ref MessagePackReader reader)
    {
        var fields = new ParsedFields();
        var count = reader.ReadMapHeader();
        if (count < 0 || count > HandshakeProtocol.MaxMapEntries)
        {
            throw new InvalidDataException($"Handshake map has invalid entry count {count}.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            if (reader.NextMessagePackType != MessagePackType.String)
            {
                throw new InvalidDataException("Handshake map keys must be strings.");
            }

            var key = reader.ReadString() ?? throw new InvalidDataException("Handshake map key was empty.");
            if (!seen.Add(key))
            {
                throw new InvalidDataException($"Duplicate handshake key '{HandshakeProtocol.SanitizeForLog(key, 64)}'.");
            }

            switch (key)
            {
                case MagicKey:
                    fields.Magic = ReadRequiredString(ref reader, key);
                    break;
                case BootstrapKey:
                    fields.Bootstrap = ReadRequiredInt64(ref reader, key);
                    break;
                case KindKey:
                    fields.Kind = ReadRequiredString(ref reader, key);
                    break;
                case ProtocolRevisionKey:
                    fields.ProtocolRevision = ReadRequiredInt32(ref reader, key);
                    break;
                case SchemaFingerprintKey:
                    fields.SchemaFingerprint = ReadRequiredString(ref reader, key);
                    break;
                case ClientKindKey:
                    fields.ClientKind = ReadRequiredString(ref reader, key);
                    break;
                case ClientNameKey:
                    fields.ClientName = ReadRequiredString(ref reader, key);
                    break;
                case ClientVersionKey:
                    fields.ClientVersion = ReadRequiredString(ref reader, key);
                    break;
                case ServerVersionKey:
                    fields.ServerVersion = ReadRequiredString(ref reader, key);
                    break;
                case CapabilitiesKey:
                    fields.Capabilities = ReadCapabilities(ref reader);
                    break;
                case LimitsKey:
                    fields.Limits = ReadLimits(ref reader);
                    break;
                case CodeKey:
                    fields.Code = ReadRequiredString(ref reader, key);
                    break;
                case MessageKey:
                    fields.Message = ReadRequiredString(ref reader, key);
                    break;
                case ExpectedProtocolRevisionKey:
                    fields.ExpectedProtocolRevision = ReadNullableInt32(ref reader, key);
                    break;
                case ReceivedProtocolRevisionKey:
                    fields.ReceivedProtocolRevision = ReadNullableInt32(ref reader, key);
                    break;
                case ExpectedSchemaFingerprintKey:
                    fields.ExpectedSchemaFingerprint = ReadNullableString(ref reader, key);
                    break;
                case ReceivedSchemaFingerprintKey:
                    fields.ReceivedSchemaFingerprint = ReadNullableString(ref reader, key);
                    break;
                default:
                    reader.Skip();
                    break;
            }
        }

        return fields;
    }

    private static string ReadRequiredString(ref MessagePackReader reader, string key)
    {
        if (reader.NextMessagePackType != MessagePackType.String)
        {
            throw new InvalidDataException($"Handshake key '{key}' must be a string.");
        }

        return reader.ReadString() ?? throw new InvalidDataException($"Handshake key '{key}' must not be nil.");
    }

    private static string? ReadNullableString(ref MessagePackReader reader, string key)
    {
        if (reader.TryReadNil())
        {
            return null;
        }

        if (reader.NextMessagePackType != MessagePackType.String)
        {
            throw new InvalidDataException($"Handshake key '{key}' must be a string or nil.");
        }

        return reader.ReadString();
    }

    private static int ReadRequiredInt32(ref MessagePackReader reader, string key)
    {
        if (reader.NextMessagePackType != MessagePackType.Integer)
        {
            throw new InvalidDataException($"Handshake key '{key}' must be an integer.");
        }

        return reader.ReadInt32();
    }

    private static long ReadRequiredInt64(ref MessagePackReader reader, string key)
    {
        if (reader.NextMessagePackType != MessagePackType.Integer)
        {
            throw new InvalidDataException($"Handshake key '{key}' must be an integer.");
        }

        return reader.ReadInt64();
    }

    private static int? ReadNullableInt32(ref MessagePackReader reader, string key)
    {
        if (reader.TryReadNil())
        {
            return null;
        }

        if (reader.NextMessagePackType != MessagePackType.Integer)
        {
            throw new InvalidDataException($"Handshake key '{key}' must be an integer or nil.");
        }

        return reader.ReadInt32();
    }

    private static Dictionary<string, string> ReadCapabilities(ref MessagePackReader reader)
    {
        if (reader.NextMessagePackType != MessagePackType.Map)
        {
            throw new InvalidDataException("Handshake key 'capabilities' must be a map.");
        }

        var count = reader.ReadMapHeader();
        if (count < 0 || count > HandshakeProtocol.MaxCapabilityEntries)
        {
            throw new InvalidDataException($"Handshake capabilities map has invalid entry count {count}.");
        }

        var capabilities = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            if (reader.NextMessagePackType != MessagePackType.String)
            {
                throw new InvalidDataException("Capability tokens must be strings.");
            }

            var token = reader.ReadString();
            if (!HandshakeProtocol.IsValidToken(token, HandshakeProtocol.MaxCapabilityTokenLength))
            {
                throw new InvalidDataException("Capability tokens must be bounded lowercase tokens.");
            }

            if (reader.NextMessagePackType != MessagePackType.String)
            {
                throw new InvalidDataException("Capability values must be strings.");
            }

            var value = reader.ReadString() ?? string.Empty;
            if (!HandshakeProtocol.IsValidSafeText(value, HandshakeProtocol.MaxCapabilityValueLength, allowEmpty: true))
            {
                throw new InvalidDataException("Capability values must be bounded text without control characters.");
            }

            if (!capabilities.TryAdd(token!, value))
            {
                throw new InvalidDataException($"Duplicate capability token '{HandshakeProtocol.SanitizeForLog(token, 64)}'.");
            }
        }

        return capabilities;
    }

    private static Dictionary<string, long> ReadLimits(ref MessagePackReader reader)
    {
        if (reader.NextMessagePackType != MessagePackType.Map)
        {
            throw new InvalidDataException("Handshake key 'limits' must be a map.");
        }

        var count = reader.ReadMapHeader();
        if (count < 0 || count > HandshakeProtocol.MaxLimitEntries)
        {
            throw new InvalidDataException($"Handshake limits map has invalid entry count {count}.");
        }

        var limits = new Dictionary<string, long>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            if (reader.NextMessagePackType != MessagePackType.String)
            {
                throw new InvalidDataException("Limit names must be strings.");
            }

            var token = reader.ReadString();
            if (!HandshakeProtocol.IsValidLimitName(token, HandshakeProtocol.MaxCapabilityTokenLength))
            {
                throw new InvalidDataException("Limit names must be bounded identifiers.");
            }

            if (reader.NextMessagePackType != MessagePackType.Integer)
            {
                throw new InvalidDataException("Limit values must be integers.");
            }

            var value = reader.ReadInt64();
            if (!limits.TryAdd(token!, value))
            {
                throw new InvalidDataException($"Duplicate limit name '{HandshakeProtocol.SanitizeForLog(token, 64)}'.");
            }
        }

        return limits;
    }

    private static void WriteHello(ref MessagePackWriter writer, HandshakeHello hello)
    {
        ValidateHello(hello);
        var capabilityCount = hello.Capabilities.Count;
        writer.WriteMapHeader(8 + (capabilityCount > 0 ? 1 : 0));
        WriteCoreHeader(ref writer, HandshakeProtocol.HelloKind);
        writer.WriteString(ProtocolRevisionKey);
        writer.WriteInt32(hello.ProtocolRevision);
        writer.WriteString(SchemaFingerprintKey);
        writer.WriteString(hello.SchemaFingerprint);
        writer.WriteString(ClientKindKey);
        writer.WriteString(hello.ClientKind);
        writer.WriteString(ClientNameKey);
        writer.WriteString(hello.ClientName);
        writer.WriteString(ClientVersionKey);
        writer.WriteString(hello.ClientVersion);
        if (capabilityCount > 0)
        {
            writer.WriteString(CapabilitiesKey);
            WriteCapabilities(ref writer, hello.Capabilities);
        }
    }

    private static void WriteWelcome(ref MessagePackWriter writer, HandshakeWelcome welcome)
    {
        ValidateWelcome(welcome);
        var capabilityCount = welcome.Capabilities.Count;
        var limitCount = welcome.Limits.Count;
        writer.WriteMapHeader(6 + (capabilityCount > 0 ? 1 : 0) + (limitCount > 0 ? 1 : 0));
        WriteCoreHeader(ref writer, HandshakeProtocol.WelcomeKind);
        writer.WriteString(ProtocolRevisionKey);
        writer.WriteInt32(welcome.ProtocolRevision);
        writer.WriteString(SchemaFingerprintKey);
        writer.WriteString(welcome.SchemaFingerprint);
        writer.WriteString(ServerVersionKey);
        writer.WriteString(welcome.ServerVersion);
        if (capabilityCount > 0)
        {
            writer.WriteString(CapabilitiesKey);
            WriteCapabilities(ref writer, welcome.Capabilities);
        }

        if (limitCount > 0)
        {
            writer.WriteString(LimitsKey);
            WriteLimits(ref writer, welcome.Limits);
        }
    }

    private static void WriteRejected(ref MessagePackWriter writer, HandshakeRejected rejected)
    {
        ValidateRejected(rejected);
        writer.WriteMapHeader(10);
        WriteCoreHeader(ref writer, HandshakeProtocol.RejectedKind);
        writer.WriteString(CodeKey);
        writer.WriteString(rejected.Code);
        writer.WriteString(MessageKey);
        writer.WriteString(rejected.Message);
        writer.WriteString(ServerVersionKey);
        writer.WriteString(rejected.ServerVersion);
        writer.WriteString(ExpectedProtocolRevisionKey);
        if (rejected.ExpectedProtocolRevision is { } expectedRevision)
        {
            writer.WriteInt32(expectedRevision);
        }
        else
        {
            writer.WriteNil();
        }

        writer.WriteString(ReceivedProtocolRevisionKey);
        if (rejected.ReceivedProtocolRevision is { } receivedRevision)
        {
            writer.WriteInt32(receivedRevision);
        }
        else
        {
            writer.WriteNil();
        }

        writer.WriteString(ExpectedSchemaFingerprintKey);
        if (rejected.ExpectedSchemaFingerprint is { } expectedFingerprint)
        {
            writer.WriteString(expectedFingerprint);
        }
        else
        {
            writer.WriteNil();
        }

        writer.WriteString(ReceivedSchemaFingerprintKey);
        if (rejected.ReceivedSchemaFingerprint is { } receivedFingerprint)
        {
            writer.WriteString(receivedFingerprint);
        }
        else
        {
            writer.WriteNil();
        }
    }

    private static void WriteCoreHeader(ref MessagePackWriter writer, string kind)
    {
        writer.WriteString(MagicKey);
        writer.WriteString(HandshakeProtocol.Magic);
        writer.WriteString(BootstrapKey);
        writer.WriteInt32(HandshakeProtocol.BootstrapVersion);
        writer.WriteString(KindKey);
        writer.WriteString(kind);
    }

    private static void WriteCapabilities(ref MessagePackWriter writer, Dictionary<string, string> capabilities)
    {
        writer.WriteMapHeader(capabilities.Count);
        foreach (var pair in capabilities.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            writer.WriteString(pair.Key);
            writer.WriteString(pair.Value);
        }
    }

    private static void WriteLimits(ref MessagePackWriter writer, Dictionary<string, long> limits)
    {
        writer.WriteMapHeader(limits.Count);
        foreach (var pair in limits.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            writer.WriteString(pair.Key);
            writer.WriteInt64(pair.Value);
        }
    }

    private static void ValidateHello(HandshakeHello hello)
    {
        if (!HandshakeProtocol.IsValidSchemaFingerprint(hello.SchemaFingerprint))
        {
            throw new ArgumentException("Hello schemaFingerprint must be 64 lowercase hex characters.");
        }

        if (!HandshakeProtocol.IsValidToken(hello.ClientKind, HandshakeProtocol.MaxClientKindLength))
        {
            throw new ArgumentException("Hello clientKind must be a bounded lowercase token.");
        }

        if (!HandshakeProtocol.IsValidSafeText(hello.ClientName, HandshakeProtocol.MaxClientNameLength))
        {
            throw new ArgumentException("Hello clientName must be non-empty bounded text without control characters.");
        }

        if (!HandshakeProtocol.IsValidSafeText(hello.ClientVersion, HandshakeProtocol.MaxClientVersionLength))
        {
            throw new ArgumentException("Hello clientVersion must be non-empty bounded text without control characters.");
        }

        ValidateCapabilities(hello.Capabilities);
    }

    private static void ValidateWelcome(HandshakeWelcome welcome)
    {
        if (!HandshakeProtocol.IsValidSchemaFingerprint(welcome.SchemaFingerprint))
        {
            throw new ArgumentException("Welcome schemaFingerprint must be 64 lowercase hex characters.");
        }

        if (!HandshakeProtocol.IsValidSafeText(welcome.ServerVersion, HandshakeProtocol.MaxServerVersionLength))
        {
            throw new ArgumentException("Welcome serverVersion must be non-empty bounded text without control characters.");
        }

        ValidateCapabilities(welcome.Capabilities);
        if (welcome.Limits.Count > HandshakeProtocol.MaxLimitEntries)
        {
            throw new ArgumentException("Welcome limits exceed the maximum entry count.");
        }

        foreach (var pair in welcome.Limits)
        {
            if (!HandshakeProtocol.IsValidLimitName(pair.Key, HandshakeProtocol.MaxCapabilityTokenLength))
            {
                throw new ArgumentException($"Invalid limit name '{HandshakeProtocol.SanitizeForLog(pair.Key, 64)}'.");
            }
        }
    }

    private static void ValidateCapabilities(Dictionary<string, string> capabilities)
    {
        if (capabilities.Count > HandshakeProtocol.MaxCapabilityEntries)
        {
            throw new ArgumentException("Capabilities exceed the maximum entry count.");
        }

        foreach (var pair in capabilities)
        {
            if (!HandshakeProtocol.IsValidToken(pair.Key, HandshakeProtocol.MaxCapabilityTokenLength))
            {
                throw new ArgumentException($"Invalid capability token '{HandshakeProtocol.SanitizeForLog(pair.Key, 64)}'.");
            }

            if (!HandshakeProtocol.IsValidSafeText(pair.Value, HandshakeProtocol.MaxCapabilityValueLength, allowEmpty: true))
            {
                throw new ArgumentException($"Invalid capability value for '{HandshakeProtocol.SanitizeForLog(pair.Key, 64)}'.");
            }
        }
    }

    private static void ValidateRejected(HandshakeRejected rejected)
    {
        if (!HandshakeProtocol.IsValidToken(rejected.Code, HandshakeProtocol.MaxErrorCodeLength))
        {
            throw new ArgumentException("Rejection code must be a bounded lowercase token.");
        }

        if (!HandshakeProtocol.IsValidSafeText(rejected.Message, HandshakeProtocol.MaxRejectionMessageLength))
        {
            throw new ArgumentException("Rejection message must be non-empty bounded text without control characters.");
        }

        if (!HandshakeProtocol.IsValidSafeText(rejected.ServerVersion, HandshakeProtocol.MaxServerVersionLength))
        {
            throw new ArgumentException("Rejection serverVersion must be non-empty bounded text without control characters.");
        }

        if (rejected.ExpectedSchemaFingerprint is not null &&
            !HandshakeProtocol.IsValidSchemaFingerprint(rejected.ExpectedSchemaFingerprint))
        {
            throw new ArgumentException("Rejection expectedSchemaFingerprint must be null or 64 lowercase hex characters.");
        }

        if (rejected.ReceivedSchemaFingerprint is not null &&
            !HandshakeProtocol.IsValidSchemaFingerprint(rejected.ReceivedSchemaFingerprint))
        {
            throw new ArgumentException("Rejection receivedSchemaFingerprint must be null or 64 lowercase hex characters.");
        }
    }

    private sealed class ParsedFields
    {
        public string? Magic { get; set; }

        public long? Bootstrap { get; set; }

        public string? Kind { get; set; }

        public int? ProtocolRevision { get; set; }

        public string? SchemaFingerprint { get; set; }

        public string? ClientKind { get; set; }

        public string? ClientName { get; set; }

        public string? ClientVersion { get; set; }

        public string? ServerVersion { get; set; }

        public Dictionary<string, string>? Capabilities { get; set; }

        public Dictionary<string, long>? Limits { get; set; }

        public string? Code { get; set; }

        public string? Message { get; set; }

        public int? ExpectedProtocolRevision { get; set; }

        public int? ReceivedProtocolRevision { get; set; }

        public string? ExpectedSchemaFingerprint { get; set; }

        public string? ReceivedSchemaFingerprint { get; set; }
    }
}

/// <summary>Diagnostic application/build version helper (never used for protocol compatibility).</summary>
public static class ProtocolAppVersion
{
    /// <summary>
    /// Reads a bounded diagnostic version string from an assembly's informational version (falling back to assembly version).
    /// </summary>
    /// <param name="assembly">Assembly to inspect.</param>
    /// <returns>Diagnostic version text.</returns>
    public static string Get(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var raw = !string.IsNullOrWhiteSpace(informational)
            ? informational
            : assembly.GetName().Version?.ToString();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "0.0.0";
        }

        var plus = raw.IndexOf('+', StringComparison.Ordinal);
        if (plus > 0)
        {
            raw = raw[..plus];
        }

        raw = HandshakeProtocol.SanitizeForLog(raw.Trim(), HandshakeProtocol.MaxClientVersionLength);
        return raw.Length == 0 ? "0.0.0" : raw;
    }
}

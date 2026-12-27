namespace Engine.Server.Tests;

using System.Text;
using Engine.Core.Domain;
using Engine.Core.Rules;
using Engine.Protocol;
using Engine.Server;
using MessagePack;
using Xunit;

public sealed class ProtocolHandshakeTests
{
    private const string ExpectedFingerprint = "5bc3ee4dadf2deeeffe20e02f120c145baa34928a96903a63811c93db8e46eb6";

    [Fact]
    public void HandshakeCodec_RoundTripsHelloWelcomeAndRejected()
    {
        var hello = new HandshakeHello
        {
            ProtocolRevision = ProtocolVersion.Revision,
            SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ClientKind = "tui",
            ClientName = "3DRPG TUI",
            ClientVersion = "0.1.0",
            Capabilities = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["future.feature"] = "v1",
                ["chat.whisper"] = string.Empty,
            },
        };
        var helloDecoded = HandshakeCodec.Decode(HandshakeCodec.Encode(hello));
        Assert.Equal(HandshakeDecodeStatus.Success, helloDecoded.Status);
        var decodedHello = Assert.IsType<HandshakeHello>(helloDecoded.Message);
        Assert.Equal(hello.ProtocolRevision, decodedHello.ProtocolRevision);
        Assert.Equal(hello.SchemaFingerprint, decodedHello.SchemaFingerprint);
        Assert.Equal(hello.ClientKind, decodedHello.ClientKind);
        Assert.Equal(hello.ClientName, decodedHello.ClientName);
        Assert.Equal(hello.ClientVersion, decodedHello.ClientVersion);
        Assert.Equal("v1", decodedHello.Capabilities["future.feature"]);
        Assert.Equal(string.Empty, decodedHello.Capabilities["chat.whisper"]);

        var welcome = new HandshakeWelcome
        {
            ProtocolRevision = ProtocolVersion.Revision,
            SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ServerVersion = "0.1.0",
            Capabilities = new Dictionary<string, string>(StringComparer.Ordinal) { ["future.feature"] = "yes" },
            Limits = new Dictionary<string, long>(StringComparer.Ordinal)
            {
                [HandshakeProtocol.MaxFrameBytesLimitKey] = MessageFraming.DefaultMaxFrameBytes,
                ["future.limit"] = 42,
            },
        };
        var welcomeDecoded = HandshakeCodec.Decode(HandshakeCodec.Encode(welcome));
        Assert.Equal(HandshakeDecodeStatus.Success, welcomeDecoded.Status);
        var decodedWelcome = Assert.IsType<HandshakeWelcome>(welcomeDecoded.Message);
        Assert.Equal(welcome.ProtocolRevision, decodedWelcome.ProtocolRevision);
        Assert.Equal(welcome.SchemaFingerprint, decodedWelcome.SchemaFingerprint);
        Assert.Equal(welcome.ServerVersion, decodedWelcome.ServerVersion);
        Assert.Equal("yes", decodedWelcome.Capabilities["future.feature"]);
        Assert.Equal(MessageFraming.DefaultMaxFrameBytes, decodedWelcome.Limits[HandshakeProtocol.MaxFrameBytesLimitKey]);
        Assert.Equal(42, decodedWelcome.Limits["future.limit"]);

        var rejected = new HandshakeRejected
        {
            Code = HandshakeErrorCodes.ProtocolRevisionMismatch,
            Message = "Update the client and server together.",
            ServerVersion = "0.1.0",
            ExpectedProtocolRevision = ProtocolVersion.Revision,
            ReceivedProtocolRevision = 99,
            ExpectedSchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ReceivedSchemaFingerprint = new string('0', 64),
        };
        var rejectedDecoded = HandshakeCodec.Decode(HandshakeCodec.Encode(rejected));
        Assert.Equal(HandshakeDecodeStatus.Success, rejectedDecoded.Status);
        var decodedRejected = Assert.IsType<HandshakeRejected>(rejectedDecoded.Message);
        Assert.Equal(rejected.Code, decodedRejected.Code);
        Assert.Equal(rejected.Message, decodedRejected.Message);
        Assert.Equal(rejected.ServerVersion, decodedRejected.ServerVersion);
        Assert.Equal(rejected.ExpectedProtocolRevision, decodedRejected.ExpectedProtocolRevision);
        Assert.Equal(rejected.ReceivedProtocolRevision, decodedRejected.ReceivedProtocolRevision);
        Assert.Equal(rejected.ExpectedSchemaFingerprint, decodedRejected.ExpectedSchemaFingerprint);
        Assert.Equal(rejected.ReceivedSchemaFingerprint, decodedRejected.ReceivedSchemaFingerprint);

        var minimalRejected = new HandshakeRejected
        {
            Code = HandshakeErrorCodes.MalformedHandshake,
            Message = "Malformed.",
            ServerVersion = "0.1.0",
        };
        var minimalDecoded = Assert.IsType<HandshakeRejected>(
            HandshakeCodec.Decode(HandshakeCodec.Encode(minimalRejected)).Message);
        Assert.Null(minimalDecoded.ExpectedProtocolRevision);
        Assert.Null(minimalDecoded.ReceivedProtocolRevision);
        Assert.Null(minimalDecoded.ExpectedSchemaFingerprint);
        Assert.Null(minimalDecoded.ReceivedSchemaFingerprint);
    }

    [Fact]
    public void HandshakeCodec_IgnoresUnknownTopLevelKeysAndCapabilityTokens()
    {
        var payload = EncodeRawMap(
            ("magic", HandshakeProtocol.Magic),
            ("bootstrap", HandshakeProtocol.BootstrapVersion),
            ("kind", HandshakeProtocol.HelloKind),
            ("protocolRevision", ProtocolVersion.Revision),
            ("schemaFingerprint", ProtocolVersion.SchemaFingerprint),
            ("clientKind", "thirdparty"),
            ("clientName", "Independent Client"),
            ("clientVersion", "1.2.3"),
            ("capabilities", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["unknown.future-capability"] = "value",
            }),
            ("futureTopLevel", 12345),
            ("anotherFutureKey", "ignored"));

        var result = HandshakeCodec.Decode(payload);
        Assert.Equal(HandshakeDecodeStatus.Success, result.Status);
        var hello = Assert.IsType<HandshakeHello>(result.Message);
        Assert.Equal("thirdparty", hello.ClientKind);
        Assert.Equal("value", hello.Capabilities["unknown.future-capability"]);
    }

    [Fact]
    public void HandshakeCodec_RejectsMissingRequiredKeysAndWrongTypes()
    {
        var valid = new Dictionary<string, object?>
        {
            ["magic"] = HandshakeProtocol.Magic,
            ["bootstrap"] = HandshakeProtocol.BootstrapVersion,
            ["kind"] = HandshakeProtocol.HelloKind,
            ["protocolRevision"] = ProtocolVersion.Revision,
            ["schemaFingerprint"] = ProtocolVersion.SchemaFingerprint,
            ["clientKind"] = "tui",
            ["clientName"] = "3DRPG TUI",
            ["clientVersion"] = "0.1.0",
        };

        Assert.Equal(HandshakeDecodeStatus.Success, HandshakeCodec.Decode(EncodeDictionary(valid)).Status);

        foreach (var required in new[] { "magic", "bootstrap", "kind", "protocolRevision", "schemaFingerprint", "clientKind", "clientName", "clientVersion" })
        {
            var missing = new Dictionary<string, object?>(valid);
            missing.Remove(required);
            var result = HandshakeCodec.Decode(EncodeDictionary(missing));
            Assert.Equal(HandshakeDecodeStatus.Malformed, result.Status);
            Assert.NotNull(result.Error);
        }

        AssertMalformed(Replace(valid, "magic", "wrong"));
        AssertMalformed(Replace(valid, "protocolRevision", "1"));
        AssertMalformed(Replace(valid, "protocolRevision", 1.5d));
        AssertMalformed(Replace(valid, "schemaFingerprint", new string('A', 64)));
        AssertMalformed(Replace(valid, "schemaFingerprint", new string('a', 63)));
        AssertMalformed(Replace(valid, "clientKind", "TUI"));
        AssertMalformed(Replace(valid, "clientKind", "tui client"));
        AssertMalformed(Replace(valid, "clientName", "bad\nname"));
        AssertMalformed(Replace(valid, "clientName", new string('x', HandshakeProtocol.MaxClientNameLength + 1)));
        AssertMalformed(Replace(valid, "clientVersion", "bad\rversion"));
        AssertMalformed(Replace(valid, "clientVersion", new string('1', HandshakeProtocol.MaxClientVersionLength + 1)));
        AssertMalformed(Replace(valid, "capabilities", "not-a-map"));
        AssertMalformed(Replace(valid, "kind", "unknown"));
        AssertMalformed(Replace(valid, "kind", HandshakeProtocol.WelcomeKind));
        AssertMalformed(Replace(valid, "kind", HandshakeProtocol.RejectedKind));

        var unsupported = new Dictionary<string, object?>(valid)
        {
            ["bootstrap"] = HandshakeProtocol.BootstrapVersion + 1,
        };
        var unsupportedResult = HandshakeCodec.Decode(EncodeDictionary(unsupported));
        Assert.Equal(HandshakeDecodeStatus.UnsupportedBootstrapVersion, unsupportedResult.Status);
        Assert.Equal(HandshakeProtocol.BootstrapVersion + 1, unsupportedResult.ReceivedBootstrapVersion);
    }

    [Fact]
    public async Task HandshakeCodec_RejectsMalformedFramesNormalWireMessagesAndOversizedPayloads()
    {
        var wireMessage = ProtocolPacketCodec.Pack(new PingRequest { PlayerId = Guid.NewGuid(), ClientUtcTicks = 1 }, Guid.NewGuid());
        var required = HandshakeCodec.Decode(wireMessage);
        Assert.Equal(HandshakeDecodeStatus.HandshakeRequired, required.Status);

        Assert.Equal(HandshakeDecodeStatus.Malformed, HandshakeCodec.Decode(Array.Empty<byte>()).Status);
        Assert.Equal(HandshakeDecodeStatus.Malformed, HandshakeCodec.Decode(new byte[] { 0xc0 }).Status);
        Assert.Equal(HandshakeDecodeStatus.Malformed, HandshakeCodec.Decode(new byte[] { 0x01 }).Status);
        Assert.Equal(HandshakeDecodeStatus.Malformed, HandshakeCodec.Decode(new byte[] { 0x81, 0xc0, 0x01 }).Status);

        var duplicated = EncodeRawMap(
            ("magic", HandshakeProtocol.Magic),
            ("magic", HandshakeProtocol.Magic),
            ("bootstrap", HandshakeProtocol.BootstrapVersion));
        Assert.Equal(HandshakeDecodeStatus.Malformed, HandshakeCodec.Decode(duplicated).Status);

        var valid = HandshakeCodec.Encode(new HandshakeHello
        {
            ProtocolRevision = ProtocolVersion.Revision,
            SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ClientKind = "tui",
            ClientName = "3DRPG TUI",
            ClientVersion = "0.1.0",
        });
        var trailing = valid.Concat(new byte[] { 0xc0 }).ToArray();
        Assert.Equal(HandshakeDecodeStatus.Malformed, HandshakeCodec.Decode(trailing).Status);
        Assert.Equal(
            HandshakeDecodeStatus.Malformed,
            HandshakeCodec.Decode(valid[..^1]).Status);

        var oversized = new byte[HandshakeProtocol.MaxFrameBytes + 1];
        Assert.Equal(HandshakeDecodeStatus.TooLarge, HandshakeCodec.Decode(oversized).Status);

        var declaredOversized = new byte[4 + 4];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(
            declaredOversized,
            HandshakeProtocol.MaxFrameBytes + 1);
        Assert.Throws<FrameTooLargeException>(() => MessageFraming.TryDecodeFrame(declaredOversized, HandshakeProtocol.MaxFrameBytes, out _, out _));
        using var stream = new MemoryStream(declaredOversized);
        await Assert.ThrowsAsync<FrameTooLargeException>(() => MessageFraming.ReadFrameAsync(stream, HandshakeProtocol.MaxFrameBytes));
    }

    [Fact]
    public void HandshakeCodec_EnforcesCapabilityAndLimitMapValidation()
    {
        var hello = new HandshakeHello
        {
            ProtocolRevision = ProtocolVersion.Revision,
            SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ClientKind = "tui",
            ClientName = "3DRPG TUI",
            ClientVersion = "0.1.0",
            Capabilities = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["BadToken"] = "x",
            },
        };
        Assert.Throws<ArgumentException>(() => HandshakeCodec.Encode(hello));

        var welcome = new HandshakeWelcome
        {
            ProtocolRevision = ProtocolVersion.Revision,
            SchemaFingerprint = ProtocolVersion.SchemaFingerprint,
            ServerVersion = "0.1.0",
            Limits = new Dictionary<string, long>(StringComparer.Ordinal)
            {
                ["bad limit"] = 1,
            },
        };
        Assert.Throws<ArgumentException>(() => HandshakeCodec.Encode(welcome));

        var badCapabilityValue = EncodeRawMap(
            ("magic", HandshakeProtocol.Magic),
            ("bootstrap", HandshakeProtocol.BootstrapVersion),
            ("kind", HandshakeProtocol.HelloKind),
            ("protocolRevision", ProtocolVersion.Revision),
            ("schemaFingerprint", ProtocolVersion.SchemaFingerprint),
            ("clientKind", "tui"),
            ("clientName", "3DRPG TUI"),
            ("clientVersion", "0.1.0"),
            ("capabilities", new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["future.feature"] = "bad\nvalue",
            }));
        Assert.Equal(HandshakeDecodeStatus.Malformed, HandshakeCodec.Decode(badCapabilityValue).Status);
    }

    [Fact]
    public void ProtocolSchema_FingerprintAndManifest_AreDeterministicAndCoverTheContract()
    {
        var fingerprint = ProtocolVersion.SchemaFingerprint;
        Assert.Matches("^[0-9a-f]{64}$", fingerprint);
        Assert.Equal(ProtocolSchema.Fingerprint, fingerprint);
        Assert.Equal(ProtocolSchema.ComputeFingerprint(GetProtocolDtos(), GetProtocolEnums()), fingerprint);
        Assert.Equal(ProtocolSchema.HashManifest(ProtocolSchema.Manifest), fingerprint);
        Assert.Equal(ProtocolSchema.Manifest, ProtocolSchema.BuildManifest());
        Assert.DoesNotContain("\r", ProtocolSchema.Manifest);

        var manifest = ProtocolSchema.Manifest;
        Assert.StartsWith("3drpg.protocol-schema/1\n", manifest);
        Assert.Contains("dto Engine.Protocol.WireMessage\n", manifest);
        Assert.Contains("dto Engine.Protocol.PingRequest\n", manifest);
        Assert.Contains("enum Engine.Protocol.SceneProjectionMode : System.Int32\n", manifest);
        Assert.Contains("wire-enum CombatActionKind\n", manifest);
        Assert.Contains("value 16 EndTurn\n", manifest);
        Assert.Contains("wire-enum DurationType\n", manifest);

        var registry = ProtocolPacketCodec.RegisteredTypeNames;
        Assert.DoesNotContain("Engine.Protocol.WireMessage", registry);
        Assert.DoesNotContain(registry, name => name.Contains("Handshake", StringComparison.Ordinal));

        Assert.Equal(ExpectedFingerprint, fingerprint);
    }

    [Fact]
    public void ProtocolSchema_FingerprintChangesWhenDtoLayoutOrEnumValuesChange()
    {
        var baseline = ProtocolSchema.ComputeFingerprint(
            new[] { typeof(FixtureDto) },
            new[] { typeof(FixtureEnum) },
            Array.Empty<ProtocolEnumContract>());
        var baselineAgain = ProtocolSchema.ComputeFingerprint(
            new[] { typeof(FixtureDto) },
            new[] { typeof(FixtureEnum) },
            Array.Empty<ProtocolEnumContract>());
        Assert.Equal(baseline, baselineAgain);
        Assert.Matches("^[0-9a-f]{64}$", baseline);

        var changedKeyType = ProtocolSchema.ComputeFingerprint(
            new[] { typeof(FixtureDtoChangedKeyType) },
            new[] { typeof(FixtureEnum) },
            Array.Empty<ProtocolEnumContract>());
        var extraKey = ProtocolSchema.ComputeFingerprint(
            new[] { typeof(FixtureDtoExtraKey) },
            new[] { typeof(FixtureEnum) },
            Array.Empty<ProtocolEnumContract>());
        var changedEnumValue = ProtocolSchema.ComputeFingerprint(
            new[] { typeof(FixtureDto) },
            new[] { typeof(FixtureEnumChangedValue) },
            Array.Empty<ProtocolEnumContract>());
        var changedExternalEnum = ProtocolSchema.ComputeFingerprint(
            new[] { typeof(FixtureDto) },
            new[] { typeof(FixtureEnum) },
            new[] { new ProtocolEnumContract("ExternalEnum", new[] { new ProtocolEnumValue("A", 0), new ProtocolEnumValue("B", 2) }) });

        Assert.NotEqual(baseline, changedKeyType);
        Assert.NotEqual(baseline, extraKey);
        Assert.NotEqual(baseline, changedEnumValue);
        Assert.NotEqual(baseline, changedExternalEnum);
    }

    [Fact]
    public void WireEnumContracts_MatchSourceEnums()
    {
        var expected = new Dictionary<string, Type>(StringComparer.Ordinal)
        {
            ["LobbyRole"] = typeof(LobbyRole),
            ["LobbyVisibility"] = typeof(LobbyVisibility),
            ["LobbyStatus"] = typeof(LobbyStatus),
            ["LobbyChatChannel"] = typeof(LobbyChatChannel),
            ["CreationStep"] = typeof(CreationStep),
            ["CreationChoiceKind"] = typeof(CreationChoiceKind),
            ["AbilityScoreMethod"] = typeof(AbilityScoreMethod),
            ["WorldSize"] = typeof(WorldSize),
            ["EquipmentSlot"] = typeof(EquipmentSlot),
            ["RestKind"] = typeof(RestKind),
            ["CombatPhase"] = typeof(CombatPhase),
            ["CombatActionKind"] = typeof(CombatActionKind),
            ["CombatTriggerKind"] = typeof(CombatTriggerKind),
            ["CombatTriggerSubject"] = typeof(CombatTriggerSubject),
            ["CombatAttackOutcome"] = typeof(CombatAttackOutcome),
            ["PendingReactionKind"] = typeof(PendingReactionKind),
            ["SpellCastSourceKind"] = typeof(SpellCastSourceKind),
            ["DurationType"] = typeof(Engine.Core.Domain.DurationType),
            ["DurationBoundary"] = typeof(DurationBoundary),
        };

        Assert.Equal(expected.Count, ProtocolSchema.WireEnumContracts.Count);
        foreach (var contract in ProtocolSchema.WireEnumContracts)
        {
            Assert.True(expected.TryGetValue(contract.Name, out var enumType), $"Missing enum mapping for {contract.Name}.");
            var actualValues = Enum.GetNames(enumType!)
                .Select(name => new ProtocolEnumValue(name, Convert.ToInt64(Enum.Parse(enumType!, name, ignoreCase: false))))
                .OrderBy(value => value.Value)
                .ThenBy(value => value.Name, StringComparer.Ordinal)
                .ToArray();
            var contractValues = contract.Values
                .OrderBy(value => value.Value)
                .ThenBy(value => value.Name, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(actualValues, contractValues);
        }
    }

    [Fact]
    public void HandshakeHelpers_ReportDiagnosticsSafely()
    {
        Assert.Equal(ProtocolVersion.Revision, 5);
        Assert.Equal("3drpg.handshake", HandshakeProtocol.Magic);
        Assert.Equal(64 * 1024, HandshakeProtocol.MaxFrameBytes);
        Assert.Equal("ab?cd", HandshakeProtocol.SanitizeForLog("ab\ncd", 5));
        Assert.Equal("abc", HandshakeProtocol.SanitizeForLog("abcdef", 3));
        var version = ProtocolAppVersion.Get(typeof(ProtocolHandshakeTests).Assembly);
        Assert.False(string.IsNullOrWhiteSpace(version));
        Assert.True(version.Length <= HandshakeProtocol.MaxClientVersionLength);
        Assert.DoesNotContain(version, ch => char.IsControl(ch));
    }

    private static void AssertMalformed(byte[] payload)
    {
        var result = HandshakeCodec.Decode(payload);
        Assert.Equal(HandshakeDecodeStatus.Malformed, result.Status);
        Assert.NotNull(result.Error);
    }

    private static void AssertMalformed(Dictionary<string, object?> entries)
        => AssertMalformed(EncodeDictionary(entries));

    private static Dictionary<string, object?> Replace(Dictionary<string, object?> source, string key, object? value)
    {
        var copy = new Dictionary<string, object?>(source);
        copy[key] = value;
        return copy;
    }

    private static byte[] EncodeDictionary(Dictionary<string, object?> entries)
        => EncodeRawMap(entries.Select(pair => (pair.Key, pair.Value)).ToArray());

    private static byte[] EncodeRawMap(params (string Key, object? Value)[] entries)
    {
#pragma warning disable SA1129 // MessagePackWriter's parameterless struct constructor allocates its pooled buffer.
        var writer = new MessagePackWriter();
#pragma warning restore SA1129
        try
        {
            writer.WriteMapHeader(entries.Length);
            foreach (var (key, value) in entries)
            {
                writer.WriteString(key);
                WriteRawValue(ref writer, value);
            }

            return writer.ToArray();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private static void WriteRawValue(ref MessagePackWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNil();
                break;
            case string text:
                writer.WriteString(text);
                break;
            case int intValue:
                writer.WriteInt32(intValue);
                break;
            case long longValue:
                writer.WriteInt64(longValue);
                break;
            case double doubleValue:
                writer.WriteDouble(doubleValue);
                break;
            case Dictionary<string, string> stringMap:
                writer.WriteMapHeader(stringMap.Count);
                foreach (var pair in stringMap)
                {
                    writer.WriteString(pair.Key);
                    writer.WriteString(pair.Value);
                }

                break;
            case Dictionary<string, long> longMap:
                writer.WriteMapHeader(longMap.Count);
                foreach (var pair in longMap)
                {
                    writer.WriteString(pair.Key);
                    writer.WriteInt64(pair.Value);
                }

                break;
            default:
                throw new InvalidOperationException($"Unsupported raw value type {value.GetType().FullName}.");
        }
    }

    private static Type[] GetProtocolDtos()
        => typeof(ProtocolVersion).Assembly
            .GetTypes()
            .Where(type => type.GetCustomAttributes(typeof(MessagePackObjectAttribute), inherit: false).Length > 0)
            .ToArray();

    private static Type[] GetProtocolEnums()
        => typeof(ProtocolVersion).Assembly
            .GetTypes()
            .Where(type => type.IsEnum && type.IsPublic)
            .ToArray();
}

[MessagePackObject]
public sealed class FixtureDto
{
    [Key(0)]
    public string Name { get; set; } = string.Empty;

    [Key(1)]
    public int Count { get; set; }
}

[MessagePackObject]
public sealed class FixtureDtoChangedKeyType
{
    [Key(0)]
    public string Name { get; set; } = string.Empty;

    [Key(1)]
    public long Count { get; set; }
}

[MessagePackObject]
public sealed class FixtureDtoExtraKey
{
    [Key(0)]
    public string Name { get; set; } = string.Empty;

    [Key(1)]
    public int Count { get; set; }

    [Key(2)]
    public bool Extra { get; set; }
}

public enum FixtureEnum
{
    Zero = 0,
    One = 1,
}

public enum FixtureEnumChangedValue
{
    Zero = 0,
    One = 2,
}

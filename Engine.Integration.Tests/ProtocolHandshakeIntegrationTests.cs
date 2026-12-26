namespace Engine.Integration.Tests;

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Engine.Core.Content;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using UI.TUI;
using Xunit;

public sealed class ProtocolHandshakeIntegrationTests : IDisposable
{
    private readonly string tempDirectory;

    public ProtocolHandshakeIntegrationTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-handshake-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(this.tempDirectory);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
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
    public async Task MatchingHandshake_ReturnsWelcomeAdvertisesLimitsAndAllowsNormalTraffic()
    {
        var logs = new ConcurrentQueue<string>();
        await using var server = await this.StartServerAsync(new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            LogMessage = logs.Enqueue,
        });
        var port = server.Port;

        using var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", port);
        using var stream = tcp.GetStream();
        await MessageFraming.WriteFrameAsync(stream, EncodeRawHelloWithExtraKeyAndCapabilities());

        var welcome = Assert.IsType<HandshakeWelcome>(await HandshakeTestHelpers.ReadHandshakeAsync(stream));
        Assert.Equal(ProtocolVersion.Revision, welcome.ProtocolRevision);
        Assert.Equal(ProtocolVersion.SchemaFingerprint, welcome.SchemaFingerprint);
        Assert.False(string.IsNullOrWhiteSpace(welcome.ServerVersion));
        Assert.Equal(MessageFraming.DefaultMaxFrameBytes, welcome.Limits[HandshakeProtocol.MaxFrameBytesLimitKey]);

        var requestId = Guid.NewGuid();
        await MessageFraming.WriteFrameAsync(
            stream,
            ProtocolPacketCodec.Pack(new CreateProfileRequest { Username = "HandshakeHero", Password = "secret" }, requestId));
        var responseFrame = await MessageFraming.ReadFrameAsync(stream);
        Assert.NotNull(responseFrame);
        var (responseId, _, responseMessage) = ProtocolPacketCodec.Unpack(responseFrame!);
        Assert.Equal(requestId, responseId);
        Assert.Equal("HandshakeHero", Assert.IsType<CreateProfileResponse>(responseMessage).Username);

        var acceptedLog = await WaitForLogAsync(logs, line => line.Contains("Handshake accepted", StringComparison.Ordinal));
        Assert.Contains($"protocolRevision={ProtocolVersion.Revision}", acceptedLog, StringComparison.Ordinal);
        Assert.Contains($"schemaFingerprint={ProtocolVersion.SchemaFingerprint}", acceptedLog, StringComparison.Ordinal);
        Assert.Contains("clientKind=test", acceptedLog, StringComparison.Ordinal);
        Assert.Contains("clientName=\"3DRPG Integration Tests\"", acceptedLog, StringComparison.Ordinal);
        Assert.Contains("clientVersion=", acceptedLog, StringComparison.Ordinal);
        Assert.Contains("serverVersion=", acceptedLog, StringComparison.Ordinal);
        Assert.Contains("remote=127.0.0.1:", acceptedLog, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", acceptedLog, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", acceptedLog, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MismatchedRevisionAndFingerprint_ReturnStructuredRejectionsAndClose()
    {
        var logs = new ConcurrentQueue<string>();
        await using var server = await this.StartServerAsync(new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            LogMessage = logs.Enqueue,
        });
        var port = server.Port;

        var revisionMismatchHello = HandshakeTestHelpers.CreateHello();
        revisionMismatchHello.ProtocolRevision = ProtocolVersion.Revision + 7;
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            var rejection = Assert.IsType<HandshakeRejected>(
                await HandshakeTestHelpers.PerformRawClientHandshakeAsync(stream, revisionMismatchHello));
            Assert.Equal(HandshakeErrorCodes.ProtocolRevisionMismatch, rejection.Code);
            Assert.Equal(ProtocolVersion.Revision, rejection.ExpectedProtocolRevision);
            Assert.Equal(ProtocolVersion.Revision + 7, rejection.ReceivedProtocolRevision);
            Assert.Equal(ProtocolVersion.SchemaFingerprint, rejection.ExpectedSchemaFingerprint);
            Assert.Equal(ProtocolVersion.SchemaFingerprint, rejection.ReceivedSchemaFingerprint);
            Assert.False(string.IsNullOrWhiteSpace(rejection.ServerVersion));
            Assert.Contains("Update the client and server together", rejection.Message, StringComparison.Ordinal);
            await AssertConnectionClosedAsync(stream);
        }

        var schemaMismatchHello = HandshakeTestHelpers.CreateHello();
        var wrongFingerprint = new string('0', 64);
        Assert.NotEqual(ProtocolVersion.SchemaFingerprint, wrongFingerprint);
        schemaMismatchHello.SchemaFingerprint = wrongFingerprint;
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            var rejection = Assert.IsType<HandshakeRejected>(
                await HandshakeTestHelpers.PerformRawClientHandshakeAsync(stream, schemaMismatchHello));
            Assert.Equal(HandshakeErrorCodes.ProtocolSchemaMismatch, rejection.Code);
            Assert.Equal(ProtocolVersion.Revision, rejection.ExpectedProtocolRevision);
            Assert.Equal(ProtocolVersion.Revision, rejection.ReceivedProtocolRevision);
            Assert.Equal(ProtocolVersion.SchemaFingerprint, rejection.ExpectedSchemaFingerprint);
            Assert.Equal(wrongFingerprint, rejection.ReceivedSchemaFingerprint);
            Assert.False(string.IsNullOrWhiteSpace(rejection.ServerVersion));
            Assert.Contains("Update the client and server together", rejection.Message, StringComparison.Ordinal);
            await AssertConnectionClosedAsync(stream);
        }

        Assert.Contains(logs, line => line.Contains("Handshake rejected", StringComparison.Ordinal) &&
            line.Contains("code=protocol_revision_mismatch", StringComparison.Ordinal));
        Assert.Contains(logs, line => line.Contains("Handshake rejected", StringComparison.Ordinal) &&
            line.Contains("code=protocol_schema_mismatch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PreHandshakeMalformedOversizedAndUnsupportedBootstrapFrames_AreRejectedAndClosed()
    {
        var logs = new ConcurrentQueue<string>();
        await using var server = await this.StartServerAsync(new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            HandshakeTimeout = TimeSpan.FromSeconds(5),
            LogMessage = logs.Enqueue,
        });
        var port = server.Port;

        // Normal WireMessage before handshake.
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            await MessageFraming.WriteFrameAsync(
                stream,
                ProtocolPacketCodec.Pack(new PingRequest { PlayerId = Guid.NewGuid(), ClientUtcTicks = 1 }, Guid.NewGuid()));
            var rejection = await ReadRejectionAsync(stream);
            Assert.Equal(HandshakeErrorCodes.HandshakeRequired, rejection.Code);
            Assert.Equal(ProtocolVersion.Revision, rejection.ExpectedProtocolRevision);
            Assert.Null(rejection.ReceivedProtocolRevision);
            Assert.Equal(ProtocolVersion.SchemaFingerprint, rejection.ExpectedSchemaFingerprint);
            Assert.Null(rejection.ReceivedSchemaFingerprint);
            Assert.False(string.IsNullOrWhiteSpace(rejection.ServerVersion));
            await AssertConnectionClosedAsync(stream);
        }

        // Malformed map and empty frame.
        foreach (var malformedPayload in new[] { new byte[] { 0x80 }, Array.Empty<byte>() })
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            await MessageFraming.WriteFrameAsync(stream, malformedPayload);
            var rejection = await ReadRejectionAsync(stream);
            Assert.Equal(HandshakeErrorCodes.MalformedHandshake, rejection.Code);
            Assert.Equal(ProtocolVersion.Revision, rejection.ExpectedProtocolRevision);
            Assert.Null(rejection.ReceivedProtocolRevision);
            Assert.Equal(ProtocolVersion.SchemaFingerprint, rejection.ExpectedSchemaFingerprint);
            Assert.Null(rejection.ReceivedSchemaFingerprint);
            await AssertConnectionClosedAsync(stream);
        }

        // Invalid metadata (control character) is rejected as malformed, not logged raw.
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            await MessageFraming.WriteFrameAsync(stream, HandshakeTestHelpers.EncodeRawHelloMap(clientName: "bad\nname"));
            var rejection = await ReadRejectionAsync(stream);
            Assert.Equal(HandshakeErrorCodes.MalformedHandshake, rejection.Code);
            await AssertConnectionClosedAsync(stream);
        }

        // Wrong kind direction (welcome sent by client).
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            await HandshakeTestHelpers.SendHandshakeAsync(stream, HandshakeTestHelpers.CreateWelcome());
            var rejection = await ReadRejectionAsync(stream);
            Assert.Equal(HandshakeErrorCodes.MalformedHandshake, rejection.Code);
            Assert.Contains("hello", rejection.Message, StringComparison.OrdinalIgnoreCase);
            await AssertConnectionClosedAsync(stream);
        }

        // Oversized declared handshake length (server rejects from header without reading payload).
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            var header = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(header, HandshakeProtocol.MaxFrameBytes + 1);
            await stream.WriteAsync(header);
            await stream.FlushAsync();
            var rejection = await ReadRejectionAsync(stream);
            Assert.Equal(HandshakeErrorCodes.HandshakeTooLarge, rejection.Code);
            Assert.Equal(ProtocolVersion.Revision, rejection.ExpectedProtocolRevision);
            Assert.Null(rejection.ReceivedProtocolRevision);
            await AssertConnectionClosedAsync(stream);
        }

        // Unsupported bootstrap version.
        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            await MessageFraming.WriteFrameAsync(
                stream,
                HandshakeTestHelpers.EncodeRawHelloMap(bootstrapVersion: HandshakeProtocol.BootstrapVersion + 1));
            var rejection = await ReadRejectionAsync(stream);
            Assert.Equal(HandshakeErrorCodes.UnsupportedBootstrapVersion, rejection.Code);
            Assert.Contains((HandshakeProtocol.BootstrapVersion + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), rejection.Message, StringComparison.Ordinal);
            Assert.Equal(ProtocolVersion.Revision, rejection.ExpectedProtocolRevision);
            Assert.Null(rejection.ReceivedProtocolRevision);
            await AssertConnectionClosedAsync(stream);
        }

        var rejectionLog = await WaitForLogAsync(logs, line => line.Contains("code=handshake_required", StringComparison.Ordinal));
        Assert.Contains("expectedProtocolRevision=", rejectionLog, StringComparison.Ordinal);
        Assert.Contains("message=\"", rejectionLog, StringComparison.Ordinal);
        Assert.Contains(logs, line => line.Contains("code=handshake_too_large", StringComparison.Ordinal));
        Assert.Contains(logs, line => line.Contains("code=unsupported_bootstrap_version", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, line => line.Contains("bad\nname", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, line => line.Contains('\r'));
    }

    [Fact]
    public async Task HandshakeTimeout_RejectsAndClosesWithoutBreakingSubsequentConnections()
    {
        var logs = new ConcurrentQueue<string>();
        await using var server = await this.StartServerAsync(new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            HandshakeTimeout = TimeSpan.FromMilliseconds(200),
            LogMessage = logs.Enqueue,
        });
        var port = server.Port;

        using (var tcp = new TcpClient())
        {
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            var rejection = await ReadRejectionAsync(stream, TimeSpan.FromSeconds(5));
            Assert.Equal(HandshakeErrorCodes.HandshakeTimeout, rejection.Code);
            Assert.Equal(ProtocolVersion.Revision, rejection.ExpectedProtocolRevision);
            Assert.Null(rejection.ReceivedProtocolRevision);
            Assert.Equal(ProtocolVersion.SchemaFingerprint, rejection.ExpectedSchemaFingerprint);
            Assert.Contains("timed out", rejection.Message, StringComparison.OrdinalIgnoreCase);
            await AssertConnectionClosedAsync(stream);
        }

        var timeoutLog = await WaitForLogAsync(logs, line => line.Contains("code=handshake_timeout", StringComparison.Ordinal));
        Assert.Contains("Handshake rejected", timeoutLog, StringComparison.Ordinal);

        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);
        Assert.True(client.IsConnected);
        Assert.NotNull(client.ServerWelcome);
    }

    [Fact]
    public async Task HandshakeGate_IsPerConnectionAndAllowsConcurrentIndependentHandshakes()
    {
        await using var server = await this.StartServerAsync(new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            LogMessage = _ => { },
        });
        var port = server.Port;

        var validTasks = Enumerable.Range(0, 8).Select(async index =>
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            var hello = HandshakeTestHelpers.CreateHello();
            hello.ClientName = $"Concurrent Client {index}";
            await HandshakeTestHelpers.SendHandshakeAsync(stream, hello);
            var welcome = Assert.IsType<HandshakeWelcome>(await HandshakeTestHelpers.ReadHandshakeAsync(stream));
            Assert.Equal(ProtocolVersion.Revision, welcome.ProtocolRevision);
            Assert.Equal(ProtocolVersion.SchemaFingerprint, welcome.SchemaFingerprint);
        });
        var invalidTask = Task.Run(async () =>
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync("127.0.0.1", port);
            using var stream = tcp.GetStream();
            var hello = HandshakeTestHelpers.CreateHello();
            hello.ProtocolRevision = ProtocolVersion.Revision + 1;
            var rejection = Assert.IsType<HandshakeRejected>(
                await HandshakeTestHelpers.PerformRawClientHandshakeAsync(stream, hello));
            Assert.Equal(HandshakeErrorCodes.ProtocolRevisionMismatch, rejection.Code);
            await AssertConnectionClosedAsync(stream);
        });

        await Task.WhenAll(validTasks.Append(invalidTask));

        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);
        Assert.NotNull(client.ServerWelcome);
        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(
            new CreateProfileRequest { Username = "ReconnectHandshake", Password = "secret" }));
        Assert.Equal("ReconnectHandshake", profile.Username);
        client.Disconnect();
        Assert.Null(client.ServerWelcome);
        Assert.False(client.IsConnected);

        await client.ConnectAsync("127.0.0.1", port);
        Assert.True(client.IsConnected);
        Assert.NotNull(client.ServerWelcome);
        var ping = Assert.IsType<PingResponse>(await client.SendAsync(new PingRequest
        {
            PlayerId = profile.PlayerId,
            ClientUtcTicks = DateTime.UtcNow.Ticks,
        }));
        Assert.Equal(profile.PlayerId, ping.PlayerId);
    }

    [Fact]
    public async Task GameServerClient_CompletesHandshakeTransparentlyAndExposesWelcome()
    {
        var logs = new ConcurrentQueue<string>();
        await using var server = await this.StartServerAsync(new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = 0,
            LogMessage = logs.Enqueue,
        });
        var port = server.Port;

        await using var client = TestClient.Create();
        await client.ConnectAsync("127.0.0.1", port);
        Assert.True(client.IsConnected);
        Assert.NotNull(client.ServerWelcome);
        Assert.Equal(ProtocolVersion.Revision, client.ServerWelcome!.ProtocolRevision);
        Assert.Equal(ProtocolVersion.SchemaFingerprint, client.ServerWelcome.SchemaFingerprint);
        Assert.False(string.IsNullOrWhiteSpace(client.ServerWelcome.ServerVersion));
        Assert.Equal(MessageFraming.DefaultMaxFrameBytes, client.ServerWelcome.Limits[HandshakeProtocol.MaxFrameBytesLimitKey]);

        var profile = Assert.IsType<CreateProfileResponse>(await client.SendAsync(
            new CreateProfileRequest { Username = "TuiHandshake", Password = "secret" }));
        Assert.Equal("TuiHandshake", profile.Username);

        var acceptedLog = await WaitForLogAsync(logs, line => line.Contains("Handshake accepted", StringComparison.Ordinal));
        Assert.Contains("clientKind=tui", acceptedLog, StringComparison.Ordinal);
        Assert.Contains("clientName=\"3DRPG TUI\"", acceptedLog, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GameServerClient_SurfacesStructuredServerRejections()
    {
        var rejection = new HandshakeRejected
        {
            Code = HandshakeErrorCodes.ProtocolRevisionMismatch,
            Message = "Protocol revision mismatch: update the client and server together.",
            ServerVersion = "stale-server-0.0.9",
            ExpectedProtocolRevision = ProtocolVersion.Revision + 3,
            ReceivedProtocolRevision = ProtocolVersion.Revision,
            ExpectedSchemaFingerprint = new string('b', 64),
            ReceivedSchemaFingerprint = ProtocolVersion.SchemaFingerprint,
        };
        await RunFakeServerAsync(
            async port =>
            {
                await using var client = TestClient.Create();
                var exception = await Assert.ThrowsAsync<ProtocolHandshakeException>(() => client.ConnectAsync("127.0.0.1", port));
                Assert.Equal(HandshakeErrorCodes.ProtocolRevisionMismatch, exception.Code);
                Assert.Equal(rejection.Message, exception.Message);
                Assert.Equal("stale-server-0.0.9", exception.ServerVersion);
                Assert.Equal(ProtocolVersion.Revision + 3, exception.ExpectedProtocolRevision);
                Assert.Equal(ProtocolVersion.Revision, exception.ReceivedProtocolRevision);
                Assert.Equal(new string('b', 64), exception.ExpectedSchemaFingerprint);
                Assert.Equal(ProtocolVersion.SchemaFingerprint, exception.ReceivedSchemaFingerprint);
                Assert.NotNull(exception.Rejection);
                Assert.False(client.IsConnected);
                Assert.Null(client.ServerWelcome);
            },
            async stream =>
            {
                var hello = await HandshakeTestHelpers.ReadHelloAsync(stream);
                Assert.Equal(ProtocolVersion.Revision, hello.ProtocolRevision);
                Assert.Equal(ProtocolVersion.SchemaFingerprint, hello.SchemaFingerprint);
                Assert.Equal("tui", hello.ClientKind);
                Assert.Equal("3DRPG TUI", hello.ClientName);
                Assert.False(string.IsNullOrWhiteSpace(hello.ClientVersion));
                await HandshakeTestHelpers.SendHandshakeAsync(stream, rejection);
            });

        var wrongFingerprint = new string('c', 64);
        await RunFakeServerAsync(
            async port =>
            {
                await using var client = TestClient.Create();
                var exception = await Assert.ThrowsAsync<ProtocolHandshakeException>(() => client.ConnectAsync("127.0.0.1", port));
                Assert.Equal(HandshakeErrorCodes.ProtocolSchemaMismatch, exception.Code);
                Assert.Equal("client-announced-server", exception.ServerVersion);
                Assert.Equal(ProtocolVersion.Revision, exception.ExpectedProtocolRevision);
                Assert.Equal(ProtocolVersion.Revision, exception.ReceivedProtocolRevision);
                Assert.Equal(ProtocolVersion.SchemaFingerprint, exception.ExpectedSchemaFingerprint);
                Assert.Equal(wrongFingerprint, exception.ReceivedSchemaFingerprint);
                Assert.Contains("Update the client and server together", exception.Message, StringComparison.Ordinal);
                Assert.False(client.IsConnected);
            },
            async stream =>
            {
                await HandshakeTestHelpers.ReadHelloAsync(stream);
                await HandshakeTestHelpers.SendHandshakeAsync(stream, new HandshakeWelcome
                {
                    ProtocolRevision = ProtocolVersion.Revision,
                    SchemaFingerprint = wrongFingerprint,
                    ServerVersion = "client-announced-server",
                });
            });
    }

    [Fact]
    public async Task GameServerClient_DetectsLegacyMalformedClosedAndTimedOutServers()
    {
        // Legacy/pre-handshake server replies with a normal protocol frame instead of a handshake map.
        await RunFakeServerAsync(
            async port =>
            {
                await using var client = TestClient.Create();
                var exception = await Assert.ThrowsAsync<ProtocolHandshakeException>(() => client.ConnectAsync("127.0.0.1", port));
                Assert.Equal(HandshakeErrorCodes.LegacyServerResponse, exception.Code);
                Assert.Contains("older", exception.Message, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("update", exception.Message, StringComparison.OrdinalIgnoreCase);
                Assert.False(client.IsConnected);
                Assert.Null(client.ServerWelcome);
            },
            async stream =>
            {
                await HandshakeTestHelpers.ReadHelloAsync(stream);
                var legacyFrame = ProtocolPacketCodec.Pack(
                    new LobbyErrorEvent { Code = "server_error", Message = "legacy server could not decode handshake map" },
                    Guid.Empty);
                await MessageFraming.WriteFrameAsync(stream, legacyFrame);
            });

        // Server sends a malformed handshake frame.
        await RunFakeServerAsync(
            async port =>
            {
                await using var client = TestClient.Create();
                var exception = await Assert.ThrowsAsync<ProtocolHandshakeException>(() => client.ConnectAsync("127.0.0.1", port));
                Assert.Equal(HandshakeErrorCodes.MalformedHandshake, exception.Code);
                Assert.Contains("older or incompatible", exception.Message, StringComparison.OrdinalIgnoreCase);
                Assert.False(client.IsConnected);
            },
            async stream =>
            {
                await HandshakeTestHelpers.ReadHelloAsync(stream);
                await MessageFraming.WriteFrameAsync(stream, new byte[] { 0x80 });
            });

        // Server accepts TCP but closes before responding to the handshake.
        await RunFakeServerAsync(
            async port =>
            {
                await using var client = TestClient.Create();
                var exception = await Assert.ThrowsAsync<ProtocolHandshakeException>(() => client.ConnectAsync("127.0.0.1", port));
                Assert.Equal(HandshakeErrorCodes.HandshakeFailed, exception.Code);
                Assert.Contains("closed the connection", exception.Message, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("older or incompatible", exception.Message, StringComparison.OrdinalIgnoreCase);
                Assert.False(client.IsConnected);
            },
            async stream =>
            {
                await HandshakeTestHelpers.ReadHelloAsync(stream);
            });

        // Server stalls after receiving hello; client handshake timeout produces actionable error.
        await RunFakeServerAsync(
            async port =>
            {
                await using var client = new GameServerClient(TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(300));
                var exception = await Assert.ThrowsAsync<ProtocolHandshakeException>(() => client.ConnectAsync("127.0.0.1", port));
                Assert.Equal(HandshakeErrorCodes.HandshakeTimeout, exception.Code);
                Assert.Contains("Timed out", exception.Message, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("older or not responding", exception.Message, StringComparison.OrdinalIgnoreCase);
                Assert.False(client.IsConnected);
            },
            async stream =>
            {
                await HandshakeTestHelpers.ReadHelloAsync(stream);
                await Task.Delay(800);
            });
    }

    private static async Task<HandshakeRejected> ReadRejectionAsync(Stream stream, TimeSpan? timeout = null)
    {
        using var cts = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(5));
        var frame = await MessageFraming.ReadFrameAsync(stream, HandshakeProtocol.MaxFrameBytes, cts.Token);
        Assert.NotNull(frame);
        var decoded = HandshakeCodec.Decode(frame!);
        Assert.Equal(HandshakeDecodeStatus.Success, decoded.Status);
        return Assert.IsType<HandshakeRejected>(decoded.Message);
    }

    private static async Task AssertConnectionClosedAsync(Stream stream)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            var next = await MessageFraming.ReadFrameAsync(stream, HandshakeProtocol.MaxFrameBytes, cts.Token);
            Assert.Null(next);
        }
        catch (IOException)
        {
            // Connection reset by peer also counts as closed.
        }
    }

    private static async Task<string> WaitForLogAsync(ConcurrentQueue<string> logs, Func<string, bool> predicate)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var match = logs.FirstOrDefault(predicate);
            if (match is not null)
            {
                return match;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException("Expected handshake log entry was not produced.");
    }

    private static async Task RunFakeServerAsync(
        Func<int, Task> clientAction,
        Func<NetworkStream, Task> handler)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var serverTask = Task.Run(async () =>
        {
            using var accepted = await listener.AcceptTcpClientAsync();
            using var stream = accepted.GetStream();
            await handler(stream);
        });
        await clientAction(port);
        await serverTask;
    }

    private static byte[] EncodeRawHelloWithExtraKeyAndCapabilities()
    {
#pragma warning disable SA1129 // MessagePackWriter's parameterless struct constructor allocates its pooled buffer.
        var writer = new MessagePack.MessagePackWriter();
#pragma warning restore SA1129
        try
        {
            writer.WriteMapHeader(10);
            writer.WriteString("magic");
            writer.WriteString(HandshakeProtocol.Magic);
            writer.WriteString("bootstrap");
            writer.WriteInt32(HandshakeProtocol.BootstrapVersion);
            writer.WriteString("kind");
            writer.WriteString(HandshakeProtocol.HelloKind);
            writer.WriteString("protocolRevision");
            writer.WriteInt32(ProtocolVersion.Revision);
            writer.WriteString("schemaFingerprint");
            writer.WriteString(ProtocolVersion.SchemaFingerprint);
            writer.WriteString("clientKind");
            writer.WriteString("test");
            writer.WriteString("clientName");
            writer.WriteString("3DRPG Integration Tests");
            writer.WriteString("clientVersion");
            writer.WriteString(HandshakeTestHelpers.ClientVersion);
            writer.WriteString("capabilities");
            writer.WriteMapHeader(1);
            writer.WriteString("future.unknown-capability");
            writer.WriteString("value");
            writer.WriteString("futureTopLevelKey");
            writer.WriteInt32(123);
            return writer.ToArray();
        }
        finally
        {
            writer.Dispose();
        }
    }

    private async Task<TcpGameServer> StartServerAsync(ServerOptions options)
    {
        var suffix = Guid.NewGuid().ToString("N");
        var runtime = new GameServerRuntime(
            new JsonContentLoader(Path.Combine(FindRepositoryRoot(), "Content")),
            Path.Combine(this.tempDirectory, "saves-" + suffix),
            Path.Combine(this.tempDirectory, "profiles-" + suffix + ".db"));
        var server = new TcpGameServer(runtime, options);
        await server.StartAsync();
        return server;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }
}

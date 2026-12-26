namespace Engine.Integration.Tests;

using System.Net.Sockets;
using Engine.Core.Content;
using Engine.Protocol;
using Engine.Server;
using Microsoft.Data.Sqlite;
using Xunit;

public sealed class TcpGameServerTests : IDisposable
{
    private readonly string tempDirectory;

    public TcpGameServerTests()
    {
        this.tempDirectory = Path.Combine(Path.GetTempPath(), "3drpg-tcp-" + Guid.NewGuid().ToString("N"));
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
    public async Task TcpGameServer_HandlesFramedTypedRequestsOverOneConnection()
    {
        var repositoryRoot = FindRepositoryRoot();
        var runtime = new GameServerRuntime(
            new JsonContentLoader(Path.Combine(repositoryRoot, "Content")),
            Path.Combine(this.tempDirectory, "saves"),
            Path.Combine(this.tempDirectory, "profiles.db"));
        var options = new ServerOptions { BindAddress = "127.0.0.1", Port = 0 };
        await using var server = new TcpGameServer(runtime, options);
        var port = await server.StartAsync();
        Assert.True(server.IsRunning);
        Assert.True(port > 0);

        using var client = new TcpClient();
        await client.ConnectAsync("127.0.0.1", port);
        using var stream = client.GetStream();
        var welcome = Assert.IsType<HandshakeWelcome>(await HandshakeTestHelpers.PerformRawClientHandshakeAsync(stream));
        Assert.Equal(ProtocolVersion.Revision, welcome.ProtocolRevision);
        Assert.Equal(ProtocolVersion.SchemaFingerprint, welcome.SchemaFingerprint);

        var createRequest = new CreateProfileRequest { Username = "SocketHero", Password = "secret" };
        var requestId = Guid.NewGuid();
        await MessageFraming.WriteFrameAsync(stream, ProtocolPacketCodec.Pack(createRequest, requestId));
        var responseFrame = await MessageFraming.ReadFrameAsync(stream);
        Assert.NotNull(responseFrame);
        var (responseId, _, responseMessage) = ProtocolPacketCodec.Unpack(responseFrame!);
        Assert.Equal(requestId, responseId);
        var profile = Assert.IsType<CreateProfileResponse>(responseMessage);
        Assert.Equal("SocketHero", profile.DisplayName);
        Assert.NotEqual(Guid.Empty, profile.PlayerId);

        var lobbyId = Guid.NewGuid();
        var lobbyRequest = new CreateLobbyRequest
        {
            PlayerId = profile.PlayerId,
            DisplayName = profile.DisplayName,
            Settings = new LobbySettingsMessage { Name = "Wire Table" },
        };
        await MessageFraming.WriteFrameAsync(stream, ProtocolPacketCodec.Pack(lobbyRequest, lobbyId));
        var lobbyFrame = await MessageFraming.ReadFrameAsync(stream);
        Assert.NotNull(lobbyFrame);
        var (lobbyResponseId, _, lobbyResponse) = ProtocolPacketCodec.Unpack(lobbyFrame!);
        Assert.Equal(lobbyId, lobbyResponseId);
        var lobbyUpdated = Assert.IsType<LobbyStateUpdatedEvent>(lobbyResponse);
        Assert.Equal("Wire Table", lobbyUpdated.Lobby.Settings.Name);

        var unsupportedId = Guid.NewGuid();
        await MessageFraming.WriteFrameAsync(stream, ProtocolPacketCodec.Pack(new SaveCompletedEvent { SaveId = "not-a-request" }, unsupportedId));
        var errorFrame = await MessageFraming.ReadFrameAsync(stream);
        var (_, _, errorMessage) = ProtocolPacketCodec.Unpack(errorFrame!);
        var error = Assert.IsType<LobbyErrorEvent>(errorMessage);
        Assert.Equal("unsupported_message", error.Code);

        await server.StopAsync();
        Assert.False(server.IsRunning);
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

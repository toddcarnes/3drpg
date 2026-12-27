namespace Engine.Integration.Tests;

using System.Diagnostics;
using UI.TUI;
using Xunit;

/// <summary>Regression tests for TUI local Engine.Server discovery without repo/build-path assumptions (#173).</summary>
public sealed class LocalServerDiscoveryTests
{
    [Fact]
    public void BuildServerStartInfo_PrefersCoLocatedExecutable_AndOmitsUnspecifiedOverrides()
    {
        using var dir = new TempDirectory();
        var exePath = dir.CreateFile(ServerExecutableName());

        var startInfo = LocalGameServerHost.BuildServerStartInfo(
            dir.Path,
            serverPath: null,
            port: 7777,
            contentPath: null,
            savesPath: null,
            profilesPath: null,
            idleShutdownSeconds: 60);

        Assert.Equal(exePath, startInfo.FileName);
        Assert.Equal(Path.GetFullPath(dir.Path), startInfo.WorkingDirectory);
        Assert.Contains("--port", startInfo.ArgumentList);
        Assert.Contains("7777", startInfo.ArgumentList);
        Assert.DoesNotContain("--content", startInfo.ArgumentList);
        Assert.DoesNotContain("--saves", startInfo.ArgumentList);
        Assert.DoesNotContain("--profiles", startInfo.ArgumentList);
    }

    [Fact]
    public void BuildServerStartInfo_FallsBackToCoLocatedDllViaDotNet()
    {
        using var dir = new TempDirectory();
        var dllPath = dir.CreateFile("Engine.Server.dll");

        var startInfo = LocalGameServerHost.BuildServerStartInfo(
            dir.Path,
            serverPath: null,
            port: 0,
            contentPath: null,
            savesPath: null,
            profilesPath: null,
            idleShutdownSeconds: 15);

        Assert.Equal("dotnet", startInfo.FileName);
        Assert.Equal(Path.GetFullPath(dir.Path), startInfo.WorkingDirectory);
        Assert.Equal(dllPath, startInfo.ArgumentList[0]);
    }

    [Fact]
    public void BuildServerStartInfo_ExplicitPathOverridesCoLocatedServer_AndForwardsExplicitOverrides()
    {
        using var clientDir = new TempDirectory();
        using var serverDir = new TempDirectory();
        clientDir.CreateFile(ServerExecutableName());
        var explicitDll = serverDir.CreateFile("Engine.Server.dll");

        var contentPath = Path.Combine(serverDir.Path, "Content");
        var savesPath = Path.Combine(serverDir.Path, "saves");
        var profilesPath = Path.Combine(serverDir.Path, "profiles.db");

        var startInfo = LocalGameServerHost.BuildServerStartInfo(
            clientDir.Path,
            explicitDll,
            port: 7778,
            contentPath: contentPath,
            savesPath: savesPath,
            profilesPath: profilesPath,
            idleShutdownSeconds: 30);

        Assert.Equal("dotnet", startInfo.FileName);
        Assert.Equal(explicitDll, startInfo.ArgumentList[0]);
        Assert.Equal(Path.GetFullPath(serverDir.Path), startInfo.WorkingDirectory);
        AssertArgumentValue(startInfo, "--content", Path.GetFullPath(contentPath));
        AssertArgumentValue(startInfo, "--saves", Path.GetFullPath(savesPath));
        AssertArgumentValue(startInfo, "--profiles", Path.GetFullPath(profilesPath));
    }

    [Fact]
    public void BuildServerStartInfo_ExplicitDirectoryResolvesServerInside()
    {
        using var clientDir = new TempDirectory();
        using var serverDir = new TempDirectory();
        var exePath = serverDir.CreateFile(ServerExecutableName());

        var startInfo = LocalGameServerHost.BuildServerStartInfo(
            clientDir.Path,
            serverDir.Path,
            port: 7779,
            contentPath: null,
            savesPath: null,
            profilesPath: null,
            idleShutdownSeconds: 60);

        Assert.Equal(exePath, startInfo.FileName);
        Assert.Equal(Path.GetFullPath(serverDir.Path), startInfo.WorkingDirectory);
    }

    [Fact]
    public void BuildServerStartInfo_MissingExplicitPathThrowsActionableError()
    {
        using var dir = new TempDirectory();
        var missingPath = Path.Combine(dir.Path, "missing", "Engine.Server.exe");

        var ex = Assert.Throws<FileNotFoundException>(() => LocalGameServerHost.BuildServerStartInfo(
            dir.Path,
            missingPath,
            port: 7777,
            contentPath: null,
            savesPath: null,
            profilesPath: null,
            idleShutdownSeconds: 60));

        Assert.Contains("--server-path", ex.Message, StringComparison.Ordinal);
        Assert.Contains(Path.GetFullPath(missingPath), ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildServerStartInfo_NoCoLocatedServerThrowsActionableRemoteAndLocalGuidance()
    {
        using var dir = new TempDirectory();

        var ex = Assert.Throws<FileNotFoundException>(() => LocalGameServerHost.BuildServerStartInfo(
            dir.Path,
            serverPath: null,
            port: 7777,
            contentPath: null,
            savesPath: null,
            profilesPath: null,
            idleShutdownSeconds: 60));

        Assert.Contains("next to UI.TUI", ex.Message, StringComparison.Ordinal);
        Assert.Contains("--server-path", ex.Message, StringComparison.Ordinal);
        Assert.Contains(LocalGameServerHost.ServerPathEnvironmentVariable, ex.Message, StringComparison.Ordinal);
        Assert.Contains("--host", ex.Message, StringComparison.Ordinal);
        Assert.Contains("--no-auto-server", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("RPGEngine.slnx", ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.Combine("bin", "Release", "net8.0"), ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveConfiguredServerPath_PrefersCliThenEnvironmentVariable()
    {
        Assert.Equal("C:\\cli\\Engine.Server.exe", LocalGameServerHost.ResolveConfiguredServerPath(
            " C:\\cli\\Engine.Server.exe ",
            "C:\\env\\Engine.Server.exe"));
        Assert.Equal("C:\\env\\Engine.Server.exe", LocalGameServerHost.ResolveConfiguredServerPath(
            null,
            " C:\\env\\Engine.Server.exe "));
        Assert.Equal("C:\\env\\Engine.Server.exe", LocalGameServerHost.ResolveConfiguredServerPath(
            "   ",
            "C:\\env\\Engine.Server.exe"));
        Assert.Null(LocalGameServerHost.ResolveConfiguredServerPath(null, null));
        Assert.Null(LocalGameServerHost.ResolveConfiguredServerPath(" ", "  "));
    }

    [Fact]
    public void MainMenuPolicy_WithoutLocalServerOrConnection_OnlyAllowsJoinRemoteOrSupplyServerPath()
    {
        var menu = TuiMainMenuPolicy.BuildMainMenu(
            isConnectedAndSignedIn: false,
            localServerAvailable: false,
            hasCurrentLobby: false,
            canSetServerPath: true);

        Assert.Contains("Join Co-op Game", menu);
        Assert.Contains("Set Server Path", menu);
        Assert.Contains("Help & Controls", menu);
        Assert.Contains("Settings", menu);
        Assert.Contains("Quit", menu);
        Assert.DoesNotContain("Continue", menu);
        Assert.DoesNotContain("Play Solo", menu);
        Assert.DoesNotContain("Load / Resume Game Save", menu);
        Assert.DoesNotContain("Host Co-op Game", menu);
        Assert.DoesNotContain("Campaigns & Mods", menu);
    }

    [Fact]
    public void MainMenuPolicy_WithoutLocalServerAndAutoStartDisabled_DoesNotOfferServerPath()
    {
        var menu = TuiMainMenuPolicy.BuildMainMenu(
            isConnectedAndSignedIn: false,
            localServerAvailable: false,
            hasCurrentLobby: false,
            canSetServerPath: false);

        Assert.Equal(new[] { "Join Co-op Game", "Help & Controls", "Settings", "Quit" }, menu);
    }

    [Fact]
    public void MainMenuPolicy_WithLocalServerOrRemoteConnection_OffersFullMenu()
    {
        var localMenu = TuiMainMenuPolicy.BuildMainMenu(
            isConnectedAndSignedIn: false,
            localServerAvailable: true,
            hasCurrentLobby: false,
            canSetServerPath: true);

        Assert.Contains("Continue", localMenu);
        Assert.Contains("Play Solo", localMenu);
        Assert.Contains("Host Co-op Game", localMenu);
        Assert.DoesNotContain("Set Server Path", localMenu);

        var connectedMenu = TuiMainMenuPolicy.BuildMainMenu(
            isConnectedAndSignedIn: true,
            localServerAvailable: false,
            hasCurrentLobby: true,
            canSetServerPath: false);

        Assert.Contains("Play Solo", connectedMenu);
        Assert.Contains("Host Co-op Game", connectedMenu);
        Assert.Contains("Return to Current Lobby", connectedMenu);
    }

    private static string ServerExecutableName()
        => OperatingSystem.IsWindows() ? "Engine.Server.exe" : "Engine.Server";

    private static void AssertArgumentValue(ProcessStartInfo startInfo, string option, string expectedValue)
    {
        var index = startInfo.ArgumentList.IndexOf(option);
        Assert.True(index >= 0, $"Expected option '{option}' in argument list.");
        Assert.True(index + 1 < startInfo.ArgumentList.Count, $"Expected value after '{option}' in argument list.");
        Assert.Equal(expectedValue, startInfo.ArgumentList[index + 1]);
    }

    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            this.Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "3drpg-local-server-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(this.Path);
        }

        public string Path { get; }

        public string CreateFile(string fileName)
        {
            var path = System.IO.Path.Combine(this.Path, fileName);
            File.WriteAllBytes(path, Array.Empty<byte>());
            return path;
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(this.Path, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}

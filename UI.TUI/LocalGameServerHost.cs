// <copyright file="LocalGameServerHost.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

/// <summary>
/// Launches a standalone <c>Engine.Server</c> executable as a separate detached OS process when no local
/// server is already listening. The server stays alive independently if this client exits and shuts itself
/// down cleanly after its idle timeout elapses with no connected clients.
/// </summary>
internal sealed class LocalGameServerHost : IAsyncDisposable
{
    /// <summary>Environment variable that points clients at an <c>Engine.Server</c> installation.</summary>
    internal const string ServerPathEnvironmentVariable = "THREEDRPG_SERVER_PATH";

    private readonly int idleShutdownSeconds;
    private string? serverPath;
    private Process? launchedProcess;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalGameServerHost"/> class.
    /// </summary>
    /// <param name="idleShutdownSeconds">Idle timeout in seconds after the last client disconnects.</param>
    /// <param name="serverPath">Optional explicit path to the <c>Engine.Server</c> executable, DLL, or directory containing it.</param>
    public LocalGameServerHost(int idleShutdownSeconds = 60, string? serverPath = null)
    {
        this.idleShutdownSeconds = Math.Max(1, idleShutdownSeconds);
        this.serverPath = ResolveConfiguredServerPath(
            serverPath,
            Environment.GetEnvironmentVariable(ServerPathEnvironmentVariable));
    }

    /// <summary>Gets the configured server path from <c>--server-path</c> or <c>THREEDRPG_SERVER_PATH</c>, if any.</summary>
    internal string? ServerPath => this.serverPath;

    /// <summary>Gets the port the standalone server was launched on.</summary>
    public int Port { get; private set; }

    /// <summary>Gets whether the launched standalone server process is still running.</summary>
    public bool IsRunning
    {
        get
        {
            if (this.launchedProcess is null)
            {
                return false;
            }

            try
            {
                return !this.launchedProcess.HasExited;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Launches the standalone <c>Engine.Server</c> process on the requested port and waits until it accepts TCP connections.
    /// </summary>
    /// <param name="port">Port to bind (if 0, picks a free loopback port).</param>
    /// <param name="contentPath">Optional content directory override forwarded to the server.</param>
    /// <param name="savesPath">Optional saves directory override forwarded to the server.</param>
    /// <param name="profilesPath">Optional profile database path override forwarded to the server.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Bound port.</returns>
    public async Task<int> StartAsync(
        int port,
        string? contentPath = null,
        string? savesPath = null,
        string? profilesPath = null,
        CancellationToken cancellationToken = default)
    {
        if (this.IsRunning)
        {
            throw new InvalidOperationException("Local server is already running.");
        }

        var targetPort = port > 0 ? port : FindFreeLoopbackPort();

        // Only forward explicit overrides. When omitted, Engine.Server resolves its own content location
        // (next to its executable, working directory, or parent directories) and OS-standard data directory.
        var startInfo = BuildServerStartInfo(
            AppContext.BaseDirectory,
            this.serverPath,
            targetPort,
            contentPath,
            savesPath,
            profilesPath,
            this.idleShutdownSeconds);

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to launch standalone Engine.Server process.");
        this.launchedProcess = process;
        this.Port = targetPort;

        await WaitForPortOpenAsync(targetPort, process, cancellationToken);
        return targetPort;
    }

    /// <summary>
    /// Checks whether a local server can be located from the configured path or a co-located binary without launching it.
    /// </summary>
    /// <param name="error">Resolved error message when no usable server is found.</param>
    /// <returns><see langword="true"/> when a local server can be started.</returns>
    internal bool CanLocateLocalServer(out string? error)
    {
        if (this.IsRunning)
        {
            error = null;
            return true;
        }

        return TryResolveServerTarget(AppContext.BaseDirectory, this.serverPath, out error);
    }

    /// <summary>
    /// Validates and stores a user-supplied server path for subsequent local auto-starts.
    /// </summary>
    /// <param name="path">Path to an <c>Engine.Server</c> executable, DLL, or containing directory.</param>
    /// <param name="error">Resolved error message when the path is not usable.</param>
    /// <returns><see langword="true"/> when the path was accepted.</returns>
    internal bool TrySetServerPath(string path, out string? error)
    {
        if (this.IsRunning)
        {
            error = "The local Engine.Server is already running.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "Server path cannot be empty.";
            return false;
        }

        var candidate = path.Trim();
        if (!TryResolveServerTarget(AppContext.BaseDirectory, candidate, out error))
        {
            return false;
        }

        this.serverPath = candidate;
        return true;
    }

    internal static string? ResolveConfiguredServerPath(string? cliServerPath, string? environmentServerPath)
    {
        if (!string.IsNullOrWhiteSpace(cliServerPath))
        {
            return cliServerPath.Trim();
        }

        return string.IsNullOrWhiteSpace(environmentServerPath) ? null : environmentServerPath.Trim();
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        // Intentionally do NOT kill the standalone Engine.Server process so other connected co-op clients
        // stay connected and host privileges can transfer; the server shuts itself down after its idle timeout.
        this.launchedProcess?.Dispose();
        this.launchedProcess = null;
        return ValueTask.CompletedTask;
    }

    internal static ProcessStartInfo BuildServerStartInfo(
        string baseDirectory,
        string? serverPath,
        int port,
        string? contentPath,
        string? savesPath,
        string? profilesPath,
        int idleShutdownSeconds)
    {
        var target = ResolveServerTarget(baseDirectory, serverPath);
        var serverDirectory = Path.GetDirectoryName(target.Path) ?? Path.GetFullPath(baseDirectory);

        var args = new List<string>
        {
            "--bind", "127.0.0.1",
            "--port", port.ToString(CultureInfo.InvariantCulture),
            "--idle-shutdown-seconds", idleShutdownSeconds.ToString(CultureInfo.InvariantCulture),
        };
        if (!string.IsNullOrWhiteSpace(contentPath))
        {
            args.Add("--content");
            args.Add(Path.GetFullPath(contentPath));
        }

        if (!string.IsNullOrWhiteSpace(savesPath))
        {
            args.Add("--saves");
            args.Add(Path.GetFullPath(savesPath));
        }

        if (!string.IsNullOrWhiteSpace(profilesPath))
        {
            args.Add("--profiles");
            args.Add(Path.GetFullPath(profilesPath));
        }

        ProcessStartInfo psi;
        if (target.ViaDotNet)
        {
            psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = serverDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add(target.Path);
        }
        else
        {
            psi = new ProcessStartInfo
            {
                FileName = target.Path,
                WorkingDirectory = serverDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
        }

        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        return psi;
    }

    private static bool TryResolveServerTarget(string baseDirectory, string? serverPath, out string? error)
    {
        try
        {
            _ = ResolveServerTarget(baseDirectory, serverPath);
            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static ServerLaunchTarget ResolveServerTarget(string baseDirectory, string? serverPath)
    {
        var exeName = OperatingSystem.IsWindows() ? "Engine.Server.exe" : "Engine.Server";
        var normalizedBaseDirectory = Path.GetFullPath(baseDirectory);

        if (!string.IsNullOrWhiteSpace(serverPath))
        {
            var explicitPath = Path.GetFullPath(serverPath);
            if (Directory.Exists(explicitPath))
            {
                var directoryExe = Path.Combine(explicitPath, exeName);
                if (File.Exists(directoryExe))
                {
                    return new ServerLaunchTarget(directoryExe, ViaDotNet: false);
                }

                var directoryDll = Path.Combine(explicitPath, "Engine.Server.dll");
                if (File.Exists(directoryDll))
                {
                    return new ServerLaunchTarget(directoryDll, ViaDotNet: true);
                }

                throw new FileNotFoundException(
                    $"No Engine.Server executable ('{exeName}') or 'Engine.Server.dll' found in '{explicitPath}'. " +
                    $"Pass --server-path or set {ServerPathEnvironmentVariable} to the path of Engine.Server or its directory.",
                    explicitPath);
            }

            if (!File.Exists(explicitPath))
            {
                throw new FileNotFoundException(
                    $"Engine.Server path not found: '{explicitPath}'. " +
                    $"Pass --server-path or set {ServerPathEnvironmentVariable} to Engine.Server(.exe), Engine.Server.dll, or the directory containing it.",
                    explicitPath);
            }

            var viaDotNet = string.Equals(Path.GetExtension(explicitPath), ".dll", StringComparison.OrdinalIgnoreCase);
            return new ServerLaunchTarget(explicitPath, viaDotNet);
        }

        var localExe = Path.Combine(normalizedBaseDirectory, exeName);
        if (File.Exists(localExe))
        {
            return new ServerLaunchTarget(localExe, ViaDotNet: false);
        }

        var localDll = Path.Combine(normalizedBaseDirectory, "Engine.Server.dll");
        if (File.Exists(localDll))
        {
            return new ServerLaunchTarget(localDll, ViaDotNet: true);
        }

        throw new FileNotFoundException(
            $"No local Engine.Server found next to UI.TUI ('{normalizedBaseDirectory}'). " +
            $"Looked for '{exeName}' and 'Engine.Server.dll' in the client directory. " +
            $"Pass --server-path <path> or set {ServerPathEnvironmentVariable} to an Engine.Server executable, .dll, or directory; " +
            "start Engine.Server manually; or join a remote server with --host <host> --port <port> --no-auto-server.");
    }

    private static async Task WaitForPortOpenAsync(int port, Process process, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (process.HasExited)
            {
                var stderr = string.Empty;
                try
                {
                    if (process.StartInfo.RedirectStandardError)
                    {
                        stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
                    }
                }
                catch (Exception)
                {
                }

                var detail = string.IsNullOrWhiteSpace(stderr) ? string.Empty : $"\n{stderr.Trim()}";
                throw new InvalidOperationException($"Standalone Engine.Server exited prematurely with code {process.ExitCode}.{detail}");
            }

            try
            {
                using var probe = new TcpClient();
                await probe.ConnectAsync(IPAddress.Loopback, port, cancellationToken);
                return;
            }
            catch (SocketException)
            {
                await Task.Delay(100, cancellationToken);
            }
        }

        throw new TimeoutException($"Timed out waiting for standalone Engine.Server to listen on 127.0.0.1:{port}.");
    }

    private static int FindFreeLoopbackPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private sealed record ServerLaunchTarget(string Path, bool ViaDotNet);
}

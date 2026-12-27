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
/// Launches the standalone <c>Engine.Server</c> executable as a separate detached OS process when no local
/// server is already listening. The server stays alive independently if this client exits and shuts itself
/// down cleanly after its idle timeout elapses with no connected clients.
/// </summary>
internal sealed class LocalGameServerHost : IAsyncDisposable
{
    private readonly int idleShutdownSeconds;
    private Process? launchedProcess;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalGameServerHost"/> class.
    /// </summary>
    /// <param name="idleShutdownSeconds">Idle timeout in seconds after the last client disconnects.</param>
    public LocalGameServerHost(int idleShutdownSeconds = 60)
    {
        this.idleShutdownSeconds = Math.Max(1, idleShutdownSeconds);
    }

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
    /// <param name="contentPath">Optional content directory override.</param>
    /// <param name="savesPath">Optional saves directory override.</param>
    /// <param name="profilesPath">Optional profile database path override.</param>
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
        var root = FindRepositoryRoot();
        var resolvedContent = contentPath is null ? Path.Combine(root, "Content") : Path.GetFullPath(contentPath);

        // Only forward explicit storage overrides. When omitted, Engine.Server resolves the OS-standard
        // data directory (including persisted settings.json) instead of writing into the repository root.
        var resolvedSaves = savesPath is null ? null : Path.GetFullPath(savesPath);
        var resolvedProfiles = profilesPath is null ? null : Path.GetFullPath(profilesPath);

        var startInfo = BuildServerStartInfo(
            root,
            targetPort,
            resolvedContent,
            resolvedSaves,
            resolvedProfiles,
            this.idleShutdownSeconds);

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to launch standalone Engine.Server process.");
        this.launchedProcess = process;
        this.Port = targetPort;

        await WaitForPortOpenAsync(targetPort, process, cancellationToken);
        return targetPort;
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
        string repoRoot,
        int port,
        string contentPath,
        string? savesPath,
        string? profilesPath,
        int idleShutdownSeconds)
    {
        var args = new List<string>
        {
            "--bind", "127.0.0.1",
            "--port", port.ToString(CultureInfo.InvariantCulture),
            "--content", contentPath,
            "--idle-shutdown-seconds", idleShutdownSeconds.ToString(CultureInfo.InvariantCulture),
        };
        if (!string.IsNullOrWhiteSpace(savesPath))
        {
            args.Add("--saves");
            args.Add(savesPath);
        }

        if (!string.IsNullOrWhiteSpace(profilesPath))
        {
            args.Add("--profiles");
            args.Add(profilesPath);
        }

        var exePath = FindServerExecutable(repoRoot);
        if (exePath is not null)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = repoRoot,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            foreach (var arg in args)
            {
                psi.ArgumentList.Add(arg);
            }

            return psi;
        }

        var dllPath = FindServerDll(repoRoot);
        if (dllPath is not null)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = repoRoot,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add(dllPath);
            foreach (var arg in args)
            {
                psi.ArgumentList.Add(arg);
            }

            return psi;
        }

        throw new FileNotFoundException(
            "Could not locate standalone Engine.Server executable. Build Engine.Server first or start it manually.");
    }

    private static string? FindServerExecutable(string repoRoot)
    {
        var exeName = OperatingSystem.IsWindows() ? "Engine.Server.exe" : "Engine.Server";
        var local = Path.Combine(AppContext.BaseDirectory, exeName);
        var localDll = Path.Combine(AppContext.BaseDirectory, "Engine.Server.dll");
        if (File.Exists(local) && File.Exists(localDll))
        {
            return local;
        }

        var candidates = new[]
        {
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Engine.Server", exeName)),
            Path.Combine(repoRoot, "Engine.Server", "bin", "Release", "net8.0", exeName),
            Path.Combine(repoRoot, "Engine.Server", "bin", "Debug", "net8.0", exeName),
        };
        return candidates
            .Where(path => File.Exists(path) &&
                           (File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "Engine.Server.dll")) ||
                            !path.Contains(Path.Combine("bin", "Debug"), StringComparison.OrdinalIgnoreCase) &&
                            !path.Contains(Path.Combine("bin", "Release"), StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private static string? FindServerDll(string repoRoot)
    {
        var local = Path.Combine(AppContext.BaseDirectory, "Engine.Server.dll");
        if (File.Exists(local))
        {
            return local;
        }

        var candidates = new[]
        {
            Path.Combine(repoRoot, "Engine.Server", "bin", "Release", "net8.0", "Engine.Server.dll"),
            Path.Combine(repoRoot, "Engine.Server", "bin", "Debug", "net8.0", "Engine.Server.dll"),
        };
        return candidates
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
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

    private static string FindRepositoryRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "RPGEngine.slnx")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        return Directory.GetCurrentDirectory();
    }
}

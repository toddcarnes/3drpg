// <copyright file="LocalGameServerHost.cs" company="toddcarnes">
// Copyright c 2026
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Engine.Core.Content;
using Engine.Server;

/// <summary>
/// Hosts an in-process loopback game server so the TUI can run without a separately started server.
/// </summary>
internal sealed class LocalGameServerHost : IAsyncDisposable
{
    private TcpGameServer? server;

    /// <summary>Gets the bound port after startup.</summary>
    public int Port { get; private set; }

    /// <summary>Gets whether the embedded server is running.</summary>
    public bool IsRunning => this.server?.IsRunning == true;

    /// <summary>
    /// Starts the embedded loopback server on the requested port.
    /// </summary>
    /// <param name="port">Port to bind (0 for an ephemeral port).</param>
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
        if (this.server is not null && this.server.IsRunning)
        {
            throw new InvalidOperationException("Local server is already running.");
        }

        var root = FindRepositoryRoot();
        var resolvedContent = contentPath is null ? Path.Combine(root, "Content") : Path.GetFullPath(contentPath);
        var resolvedSaves = savesPath is null ? Path.Combine(root, "saves") : Path.GetFullPath(savesPath);
        var resolvedProfiles = profilesPath is null ? Path.Combine(root, "profiles.db") : Path.GetFullPath(profilesPath);
        var options = new ServerOptions
        {
            BindAddress = "127.0.0.1",
            Port = port,
            ContentPath = resolvedContent,
            SavesPath = resolvedSaves,
            ProfileDatabasePath = resolvedProfiles,
        };
        var runtime = new GameServerRuntime(new JsonContentLoader(resolvedContent), resolvedSaves, resolvedProfiles);
        var started = new TcpGameServer(runtime, options);
        try
        {
            this.Port = await started.StartAsync(cancellationToken);
            this.server = started;
            return this.Port;
        }
        catch
        {
            await started.DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (this.server is not null)
        {
            await this.server.DisposeAsync();
            this.server = null;
        }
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

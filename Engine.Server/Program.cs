// <copyright file="Program.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Core.Content;

/// <summary>
/// Entry point for the headless game server.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Main entry point.
    /// </summary>
    /// <param name="args">Command line arguments (-h/--help, --port, --bind, --content, --data-dir, --saves, --packs, --profiles, --idle-shutdown-seconds).</param>
    private static void Main(string[] args)
    {
        var options = new ServerOptions();
        string? cliContent = null;
        string? cliDataDir = null;
        string? cliSaves = null;
        string? cliPacks = null;
        string? cliProfiles = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h":
                case "--help":
                    PrintUsage();
                    return;
                case "--port" when i + 1 < args.Length && int.TryParse(args[i + 1], out var port):
                    options.Port = port;
                    i++;
                    break;
                case "--bind" when i + 1 < args.Length:
                    options.BindAddress = args[++i];
                    break;
                case "--content" when i + 1 < args.Length:
                    cliContent = args[++i];
                    break;
                case "--data-dir" when i + 1 < args.Length:
                    cliDataDir = args[++i];
                    break;
                case "--saves" when i + 1 < args.Length:
                    cliSaves = args[++i];
                    break;
                case "--packs" when i + 1 < args.Length:
                    cliPacks = args[++i];
                    break;
                case "--profiles" when i + 1 < args.Length:
                    cliProfiles = args[++i];
                    break;
                case "--idle-shutdown-seconds" when i + 1 < args.Length && int.TryParse(args[i + 1], out var idleSeconds) && idleSeconds > 0:
                    options.IdleShutdownTimeout = TimeSpan.FromSeconds(idleSeconds);
                    i++;
                    break;
            }
        }

        options.ContentPath = ResolveContentPath(cliContent);
        var storage = ServerStoragePaths.Resolve(cliDataDir, cliSaves, cliPacks, cliProfiles);
        storage.EnsureDirectoriesExist();
        options.DataDirectory = storage.DataDirectory;
        options.SavesPath = storage.SavesDirectory;
        options.PacksPath = storage.PacksDirectory;
        options.ProfileDatabasePath = storage.ProfileDatabasePath;

        GameServerRuntime runtime;
        try
        {
            runtime = new GameServerRuntime(
                new JsonContentLoader(options.ContentPath),
                options.SavesPath,
                options.ProfileDatabasePath,
                storagePaths: storage)
            {
                AutoSaveInterval = options.AutoSaveInterval,
                SharedTimeVoteTimeout = options.SharedTimeVoteTimeout,
            };
        }
        catch (Exception ex) when (ex is InvalidDataException or DirectoryNotFoundException or IOException)
        {
            Console.Error.WriteLine($"Content error: {ex.Message}");
            Environment.ExitCode = 1;
            return;
        }
        var server = new TcpGameServer(runtime, options);
        using var shutdown = new ManualResetEventSlim(false);
        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            shutdown.Set();
        };
        server.IdleShutdownTriggered += () =>
        {
            Console.WriteLine("Idle shutdown timeout reached with no connected clients. Shutting down...");
            shutdown.Set();
        };
        var boundPort = server.StartAsync().GetAwaiter().GetResult();
        Console.WriteLine($"RPG Engine Server listening on {options.BindAddress}:{boundPort}");
        shutdown.Wait();
        server.StopAsync().GetAwaiter().GetResult();
    }

    private static void PrintUsage()
    {
        Console.WriteLine("RPG Engine Headless Server (Engine.Server)");
        Console.WriteLine();
        Console.WriteLine("Usage:");
        Console.WriteLine("  Engine.Server [options]");
        Console.WriteLine();
        Console.WriteLine("Options:");
        Console.WriteLine("  -h, --help                     Show this help message and exit.");
        Console.WriteLine("  --bind <address>               TCP bind address (default: 127.0.0.1; use 0.0.0.0 for LAN/Tailscale).");
        Console.WriteLine("  --port <port>                  TCP port to listen on (default: 7777; 0 for ephemeral).");
        Console.WriteLine("  --content <path>               Built-in Content root override (loose Base/Campaigns/Mods or compiled-only Content/Compiled; auto-detected if omitted).");
        Console.WriteLine("  --data-dir <path>              User data root directory override (default: OS app-data dir).");
        Console.WriteLine("  --saves <path>                 Game saves directory override (default: <data-dir>/saves).");
        Console.WriteLine("  --packs <path>                 User-installed campaigns/mods directory override (default: <data-dir>/packs).");
        Console.WriteLine("  --profiles <path>              profiles.db SQLite file override (default: <data-dir>/profiles.db).");
        Console.WriteLine("  --idle-shutdown-seconds <n>    Shut down automatically after <n> seconds with no clients.");
    }

    private static string ResolveContentPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        // 1. Shipped Content/ directory next to Engine.Server executable (published / release artifact)
        var nextToExe = Path.Combine(AppContext.BaseDirectory, "Content");
        if (Directory.Exists(nextToExe))
        {
            return nextToExe;
        }

        // 2. Content/ directory in current working directory
        var inCwd = Path.Combine(Directory.GetCurrentDirectory(), "Content");
        if (Directory.Exists(inCwd))
        {
            return inCwd;
        }

        // 3. Walk up from executable or working directory (development checkout or compiled-only content root)
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "Content");
                if (Directory.Exists(candidate) &&
                    (File.Exists(Path.Combine(candidate, "Base", "pack.json")) ||
                     Directory.Exists(Path.Combine(candidate, "Schemas")) ||
                     Directory.Exists(Path.Combine(candidate, "Compiled")) ||
                     Directory.GetFiles(candidate, "*" + ContentPackLoader.ArchiveExtension).Length > 0))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }
        }

        return nextToExe;
    }
}

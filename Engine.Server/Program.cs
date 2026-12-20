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
    /// <param name="args">Command line arguments (--port, --bind, --content, --data-dir, --saves, --packs, --profiles).</param>
    private static void Main(string[] args)
    {
        var options = new ServerOptions();
        string? cliDataDir = null;
        string? cliSaves = null;
        string? cliPacks = null;
        string? cliProfiles = null;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--port" when i + 1 < args.Length && int.TryParse(args[i + 1], out var port):
                    options.Port = port;
                    i++;
                    break;
                case "--bind" when i + 1 < args.Length:
                    options.BindAddress = args[++i];
                    break;
                case "--content" when i + 1 < args.Length:
                    options.ContentPath = args[++i];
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

        var storage = ServerStoragePaths.Resolve(cliDataDir, cliSaves, cliPacks, cliProfiles);
        storage.EnsureDirectoriesExist();
        options.DataDirectory = storage.DataDirectory;
        options.SavesPath = storage.SavesDirectory;
        options.PacksPath = storage.PacksDirectory;
        options.ProfileDatabasePath = storage.ProfileDatabasePath;

        var runtime = new GameServerRuntime(
            new JsonContentLoader(options.ContentPath),
            options.SavesPath,
            options.ProfileDatabasePath,
            storagePaths: storage);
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
}

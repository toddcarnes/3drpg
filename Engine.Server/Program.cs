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
    /// <param name="args">Command line arguments (--port, --bind, --content, --saves, --profiles).</param>
    private static void Main(string[] args)
    {
        var options = new ServerOptions();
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
                case "--saves" when i + 1 < args.Length:
                    options.SavesPath = args[++i];
                    break;
                case "--profiles" when i + 1 < args.Length:
                    options.ProfileDatabasePath = args[++i];
                    break;
                case "--idle-shutdown-seconds" when i + 1 < args.Length && int.TryParse(args[i + 1], out var idleSeconds) && idleSeconds > 0:
                    options.IdleShutdownTimeout = TimeSpan.FromSeconds(idleSeconds);
                    i++;
                    break;
            }
        }

        var runtime = new GameServerRuntime(
            new JsonContentLoader(options.ContentPath),
            options.SavesPath,
            options.ProfileDatabasePath);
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

// <copyright file="TuiMainMenuPolicy.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

/// <summary>
/// Builds the main-menu choices based on connection state and whether a local <c>Engine.Server</c> can be started.
/// </summary>
internal static class TuiMainMenuPolicy
{
    /// <summary>
    /// Returns the ordered main-menu labels for the current session state.
    /// </summary>
    /// <param name="isConnectedAndSignedIn">Whether the client is connected and authenticated.</param>
    /// <param name="localServerAvailable">Whether local server auto-start can locate an <c>Engine.Server</c>.</param>
    /// <param name="hasCurrentLobby">Whether the client can return to an active lobby.</param>
    /// <param name="canSetServerPath">Whether the user can supply a local server path from the menu.</param>
    /// <returns>Main-menu labels in display order.</returns>
    internal static List<string> BuildMainMenu(
        bool isConnectedAndSignedIn,
        bool localServerAvailable,
        bool hasCurrentLobby,
        bool canSetServerPath)
    {
        if (!isConnectedAndSignedIn && !localServerAvailable)
        {
            var remoteOnlyMenu = new List<string> { "Join Co-op Game" };
            if (canSetServerPath)
            {
                remoteOnlyMenu.Add("Set Server Path");
            }

            remoteOnlyMenu.AddRange(new[] { "Help & Controls", "Settings", "Quit" });
            return remoteOnlyMenu;
        }

        var mainMenu = new List<string> { "Continue", "Play Solo", "Load / Resume Game Save", "Join Co-op Game", "Host Co-op Game" };
        if (hasCurrentLobby)
        {
            mainMenu.Add("Return to Current Lobby");
        }

        mainMenu.AddRange(new[] { "Character Vault", "Campaigns & Mods", "Friends", "Edit Display Name", "Help & Controls", "Settings", "Quit" });
        return mainMenu;
    }
}

// <copyright file="ISaveManager.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Server;

using Engine.Core.Domain;

/// <summary>
/// Minimal save-manager seam used by server services; SQLite implementation lands with the save/load phase.
/// </summary>
public interface ISaveManager
{
    /// <summary>
    /// Persists the authoritative game state immediately.
    /// </summary>
    /// <param name="state">Game state to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task representing the save.</returns>
    Task SaveAsync(GameState state, CancellationToken cancellationToken = default);
}

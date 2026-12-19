// <copyright file="GameClock.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

/// <summary>
/// Monotonic elapsed-time game clock stored in GameState.
/// </summary>
/// <param name="ElapsedSeconds">Elapsed game time in seconds.</param>
public readonly record struct GameClock(long ElapsedSeconds)
{
    /// <summary>Seconds elapsed per combat round per SRD.</summary>
    public const int SecondsPerCombatRound = 6;

    /// <summary>Gets the zero clock.</summary>
    public static GameClock Zero => new(0);

    /// <summary>Gets elapsed time as a TimeSpan.</summary>
    public TimeSpan Elapsed => TimeSpan.FromSeconds(ElapsedSeconds);

    /// <summary>
    /// Advances the clock by a number of seconds.
    /// </summary>
    /// <param name="seconds">Non-negative number of seconds.</param>
    /// <returns>Advanced clock.</returns>
    public GameClock AdvanceSeconds(long seconds)
    {
        if (seconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "Cannot advance the clock backwards.");
        }

        return new GameClock(ElapsedSeconds + seconds);
    }

    /// <summary>
    /// Advances the clock by combat rounds (6 seconds each).
    /// </summary>
    /// <param name="rounds">Non-negative number of rounds.</param>
    /// <returns>Advanced clock.</returns>
    public GameClock AdvanceRounds(int rounds)
    {
        if (rounds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rounds), "Cannot advance the clock by negative rounds.");
        }

        return AdvanceSeconds((long)rounds * SecondsPerCombatRound);
    }
}
